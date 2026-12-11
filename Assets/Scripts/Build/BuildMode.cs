using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Build Mode: an orbiting top-down camera over the room where the player places, moves, turns,
/// paints and removes furniture. Placement rules (all free):
///   • positions snap to a grid:  p = round(p / g) · g   (g = 25 cm, hold Shift for 5 cm)
///   • furniture stays inside the walls (rotated footprint, see RoomGeometry)
///   • floor furniture may not overlap other floor furniture or block the doorway
///   • wall items may not cover the window or the door
///   • small items go on top of tables and shelves (or on the floor)
/// Walls between the camera and the room are hidden automatically, like in The Sims.
/// </summary>
[DefaultExecutionOrder(-100)]
public class BuildMode : MonoBehaviour
{
    public static BuildMode Instance { get; private set; }

    [SerializeField] Camera buildCamera;
    [SerializeField] Camera playerCamera;
    [SerializeField] LineRenderer selectionBox;

    public bool Active { get; private set; }
    public PlaceableItem Selected { get; private set; }
    public bool IsPlacing => ghost != null;
    public event Action StateChanged;

    float yaw = 35f, pitch = 58f, distance = 10f;
    Vector3 target;
    PlaceableItem ghost;
    bool ghostIsNew;
    PlacedItem ghostBackup;
    bool ghostValid;
    Material ghostOk, ghostBad;
    int furnitureMask, wallMask;
    Vector3 pressPosition;
    PlaceableItem pressItem;
    readonly List<Renderer> hidden = new List<Renderer>();
    readonly List<Collider> hiddenColliders = new List<Collider>();

    RoomManager Room => RoomManager.Instance;

    void Awake()
    {
        Instance = this;
        furnitureMask = LayerMask.GetMask("Furniture");
        wallMask = LayerMask.GetMask("RoomWall");
        ghostOk = Resources.Load<Material>("Materials/GhostValid");
        ghostBad = Resources.Load<Material>("Materials/GhostInvalid");
        buildCamera.enabled = false;
        selectionBox.enabled = false;
    }

    // =====================================================================
    //  Enter / exit
    // =====================================================================

    public void Toggle()
    {
        if (Active) Exit(); else Enter();
    }

    public void Enter()
    {
        if (Active || Room == null) return;
        if (PlayerSeat.Current != null && PlayerSeat.Current.IsSeated) PlayerSeat.Current.StandUp();
        Active = true;
        RoomLayout r = Room.Layout;
        target = new Vector3(0f, 0f, 0f);
        distance = Mathf.Max(r.width, r.length) * 1.15f + 2.5f;
        buildCamera.fieldOfView = playerCamera.fieldOfView;
        buildCamera.enabled = true;
        playerCamera.enabled = false;
        Room.Shell.Ceiling.enabled = false;
        UpdateCamera();
        StateChanged?.Invoke();
    }

    public void Exit()
    {
        if (!Active) return;
        CancelPlacement();
        Deselect();
        Active = false;
        RestoreHidden();
        Room.Shell.Ceiling.enabled = true;
        selectionBox.enabled = false;
        buildCamera.enabled = false;
        playerCamera.enabled = true;
        Room.Save();
        StateChanged?.Invoke();
    }

    // =====================================================================
    //  Frame update
    // =====================================================================

    void Update()
    {
        if (!Active) return;
        bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                      EventSystem.current.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null;

        if (Room.Shell.Ceiling != null) Room.Shell.Ceiling.enabled = false;
        CameraControls(typing);
        Cutaway();
        if (ghost != null) UpdateGhost();
        else HandleSelection();
        if (!typing) HandleKeys();
        UpdateSelectionBox();
    }

    void CameraControls(bool typing)
    {
        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * 4f;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, 20f, 88f);
        }
        if (!PointerOverUI())
        {
            float wheel = Input.mouseScrollDelta.y;
            distance = Mathf.Clamp(distance * (1f - wheel * 0.1f), 2.5f, 22f);
        }
        if (!typing)
        {
            float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
            Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
            target += (flat * Vector3.right * h + flat * Vector3.forward * v) * (4f * Time.unscaledDeltaTime);
            RoomLayout r = Room.Layout;
            target.x = Mathf.Clamp(target.x, -r.width / 2f, r.width / 2f);
            target.z = Mathf.Clamp(target.z, -r.length / 2f, r.length / 2f);
        }
        UpdateCamera();
    }

    void UpdateCamera()
    {
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        buildCamera.transform.SetPositionAndRotation(target + Vector3.up * 0.8f + rot * new Vector3(0f, 0f, -distance), rot);
    }

    /// <summary>Hides each wall whose inward normal points the same way the camera looks (it stands between camera and room).</summary>
    void Cutaway()
    {
        RestoreHidden();
        Vector3 f = buildCamera.transform.forward;
        f.y = 0f;
        f.Normalize();
        RoomShell shell = Room.Shell;
        RoomLayout r = Room.Layout;
        for (int w = 0; w < 4; w++)
        {
            if (Vector3.Dot(RoomGeometry.WallInward(w), f) < 0.3f) continue;
            HideUnder(shell.WallGroups[w]);
            if (r.windowWall == w) HideUnder(shell.WindowRoot);
            if (r.doorWall == w) HideUnder(shell.DoorRoot);
            foreach (PlaceableItem it in Room.Items)
                if (it != ghost && it.Def.placement == Placement.Wall && it.Data.wall == w) HideUnder(it.transform);
        }
    }

    void HideUnder(Transform t)
    {
        if (t == null) return;
        foreach (Renderer rd in t.GetComponentsInChildren<Renderer>())
        {
            if (!rd.enabled) continue;
            rd.enabled = false;
            hidden.Add(rd);
        }
        // Hidden walls must not catch the mouse ray either
        foreach (Collider c in t.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            c.enabled = false;
            hiddenColliders.Add(c);
        }
    }

    void RestoreHidden()
    {
        foreach (Renderer rd in hidden) if (rd != null) rd.enabled = true;
        hidden.Clear();
        foreach (Collider c in hiddenColliders) if (c != null) c.enabled = true;
        hiddenColliders.Clear();
    }

    static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    Ray MouseRay => buildCamera.ScreenPointToRay(Input.mousePosition);

    // =====================================================================
    //  Selecting and keys
    // =====================================================================

    void HandleSelection()
    {
        if (Input.GetMouseButtonDown(0) && !PointerOverUI())
        {
            pressPosition = Input.mousePosition;
            pressItem = null;
            if (Physics.Raycast(MouseRay, out RaycastHit hit, 100f, furnitureMask, QueryTriggerInteraction.Collide))
                pressItem = hit.collider.GetComponentInParent<PlaceableItem>();
            if (pressItem != null) Select(pressItem); else Deselect();
        }
        if (Input.GetMouseButton(0) && pressItem != null && pressItem == Selected &&
            (Input.mousePosition - pressPosition).magnitude > 8f)
        {
            BeginMove(pressItem);
            pressItem = null;
        }
        if (Input.GetMouseButtonUp(0)) pressItem = null;
    }

    void HandleKeys()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (ghost != null) CancelPlacement();
            else if (Selected != null) Deselect();
            else Exit();
            return;
        }
        if (Input.GetKeyDown(KeyCode.R)) Rotate(90f);
        if (Input.GetKeyDown(KeyCode.Q)) Rotate(-15f);
        if (Input.GetKeyDown(KeyCode.E)) Rotate(15f);
        if (ghost == null && Selected != null)
        {
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) DeleteSelected();
            if (Input.GetKeyDown(KeyCode.G)) BeginMove(Selected);
            if (Input.GetKeyDown(KeyCode.C)) DuplicateSelected();
        }
    }

    public void Select(PlaceableItem item)
    {
        Selected = item;
        StateChanged?.Invoke();
    }

    public void Deselect()
    {
        if (Selected == null) return;
        Selected = null;
        StateChanged?.Invoke();
    }

    void UpdateSelectionBox()
    {
        PlaceableItem show = ghost != null ? ghost : Selected;
        selectionBox.enabled = show != null;
        if (show == null) return;
        BoxCollider b = show.Footprint;
        Vector3 c = b.center, e = b.size * 0.5f;
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var local = new Vector3(c.x + ((i & 1) == 0 ? -e.x : e.x), c.y + ((i & 2) == 0 ? -e.y : e.y), c.z + ((i & 4) == 0 ? -e.z : e.z));
            corners[i] = show.transform.TransformPoint(local);
        }
        int[] path = { 0, 1, 3, 2, 0, 4, 5, 1, 5, 7, 3, 7, 6, 2, 6, 4 };
        selectionBox.positionCount = path.Length;
        for (int i = 0; i < path.Length; i++) selectionBox.SetPosition(i, corners[path[i]]);
        Color col = ghost != null && !ghostValid ? new Color(1f, 0.3f, 0.3f) : new Color(0.3f, 1f, 0.75f);
        selectionBox.startColor = selectionBox.endColor = col;
    }

    // =====================================================================
    //  Placing and moving
    // =====================================================================

    /// <summary>Starts placing a new item from the catalog; it follows the mouse until clicked.</summary>
    public void BeginPlace(string catalogId, string extra = "", string tint = "", float yawStart = 0f)
    {
        CancelPlacement();
        Deselect();
        var data = new PlacedItem { id = catalogId, extra = extra, tint = tint, yaw = yawStart };
        PlaceableItem item = Room.CreatePreview(data);
        if (item == null) return;
        ghost = item;
        ghostIsNew = true;
        ghost.SetGhost(ghostOk);
        ghostValid = true;
        StateChanged?.Invoke();
    }

    public void BeginMove(PlaceableItem item)
    {
        if (item == null) return;
        CancelPlacement();
        ghost = item;
        ghostIsNew = false;
        ghostBackup = item.Data.Clone();
        ghost.SetGhost(ghostOk);
        ghostValid = true;
        StateChanged?.Invoke();
    }

    public void CancelPlacement()
    {
        if (ghost == null) return;
        if (ghostIsNew)
        {
            Destroy(ghost.gameObject);
        }
        else
        {
            CopyInto(ghostBackup, ghost.Data);
            ghost.ClearGhost();
            Room.ApplyTransform(ghost);
        }
        ghost = null;
        StateChanged?.Invoke();
    }

    static void CopyInto(PlacedItem from, PlacedItem to)
    {
        to.x = from.x; to.y = from.y; to.z = from.z; to.yaw = from.yaw;
        to.wall = from.wall; to.along = from.along; to.tint = from.tint; to.extra = from.extra;
    }

    void UpdateGhost()
    {
        if (!PointerOverUI())
        {
            bool ok = Place(ghost, MouseRay);
            if (ok != ghostValid)
            {
                ghostValid = ok;
                ghost.SetGhost(ok ? ghostOk : ghostBad);
            }
        }
        if (Input.GetMouseButtonUp(0) && !PointerOverUI() && Input.GetMouseButton(0) == false) TryConfirm();
        else if (Input.GetMouseButtonDown(0) && !PointerOverUI() && ghostIsNew) TryConfirm();
    }

    void TryConfirm()
    {
        if (ghost == null) return;
        if (!ghostValid)
        {
            SoundFX.Error();
            return;
        }
        PlaceableItem placed = ghost;
        bool isNew = ghostIsNew;
        ghost = null;
        placed.ClearGhost();
        if (isNew) Room.Register(placed);
        Room.Commit(placed);
        SoundFX.Click();
        Select(placed);
    }

    public void Rotate(float degrees)
    {
        PlaceableItem it = ghost != null ? ghost : Selected;
        if (it == null || it.Def.placement == Placement.Wall) return;
        it.Data.yaw = Mathf.Repeat(it.Data.yaw + degrees, 360f);
        if (ghost == null)
        {
            Room.ClampInside(it);
            Room.Commit(it);
        }
        else Room.ApplyTransform(it);
    }

    public void Paint(string hex)
    {
        if (Selected == null) return;
        Selected.Data.tint = hex;
        Selected.ApplyTint(hex);
        GameManager.Instance.QuestEvent("place");
        Room.Save();
    }

    public void DeleteSelected()
    {
        if (Selected == null) return;
        PlaceableItem it = Selected;
        Deselect();
        Room.Remove(it);
        SoundFX.Click();
    }

    public void DuplicateSelected()
    {
        if (Selected == null) return;
        PlacedItem d = Selected.Data;
        BeginPlace(d.id, d.extra, d.tint, d.yaw);
    }

    // =====================================================================
    //  Placement math
    // =====================================================================

    static bool RayPlane(Ray ray, float height, out Vector3 point)
    {
        point = Vector3.zero;
        if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
        float t = (height - ray.origin.y) / ray.direction.y;
        if (t < 0f) return false;
        point = ray.origin + ray.direction * t;
        return true;
    }

    /// <summary>Moves the item to the mouse position following its placement rules; returns whether that spot is allowed.</summary>
    bool Place(PlaceableItem it, Ray ray)
    {
        RoomLayout r = Room.Layout;
        PlacedItem p = it.Data;
        bool fine = Input.GetKey(KeyCode.LeftShift);
        float grid = fine ? 0.05f : 0.25f;

        switch (it.Def.placement)
        {
            case Placement.Wall:
            {
                if (!Physics.Raycast(ray, out RaycastHit hit, 100f, wallMask)) return false;
                WallSurface ws = hit.collider.GetComponent<WallSurface>();
                if (ws == null) return false;
                p.wall = ws.wall;
                p.along = RoomGeometry.Snap(Vector3.Dot(hit.point - RoomGeometry.WallCenter(r, p.wall), RoomGeometry.WallTangent(p.wall)), fine ? 0.02f : 0.1f);
                p.y = RoomGeometry.Snap(hit.point.y, fine ? 0.02f : 0.05f);
                Room.ClampInside(it);
                Room.ApplyTransform(it);
                return !CoversOpening(r, it) && !OverlapsOthers(it);
            }
            case Placement.Ceiling:
            {
                if (!RayPlane(ray, r.height, out Vector3 point)) return false;
                p.x = RoomGeometry.Snap(point.x, grid);
                p.z = RoomGeometry.Snap(point.z, grid);
                Room.ClampInside(it);
                Room.ApplyTransform(it);
                return !OverlapsOthers(it);
            }
            case Placement.Surface:
            {
                Vector3 point;
                p.y = 0f;
                if (Physics.Raycast(ray, out RaycastHit hit, 100f, furnitureMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.7f)
                {
                    point = hit.point;
                    p.y = hit.point.y;
                }
                else if (!RayPlane(ray, 0f, out point)) return false;
                p.x = RoomGeometry.Snap(point.x, 0.05f);
                p.z = RoomGeometry.Snap(point.z, 0.05f);
                Room.ClampInside(it);
                Room.ApplyTransform(it);
                return true;
            }
            default:
            {
                if (!RayPlane(ray, 0f, out Vector3 point)) return false;
                p.x = RoomGeometry.Snap(point.x, grid);
                p.z = RoomGeometry.Snap(point.z, grid);
                p.y = 0f;
                Room.ClampInside(it);
                Room.ApplyTransform(it);
                if (it.Def.flat) return true;
                return !OverlapsOthers(it) && !BlocksDoor(r, it);
            }
        }
    }

    /// <summary>Checks the item's box against other furniture of the same kind (floor vs floor, wall vs wall...).</summary>
    bool OverlapsOthers(PlaceableItem it)
    {
        BoxCollider fp = it.Footprint;
        Vector3 center = it.transform.TransformPoint(fp.center);
        Vector3 half = Vector3.Scale(fp.size * 0.5f, it.transform.lossyScale) * 0.94f;
        foreach (Collider c in Physics.OverlapBox(center, half, it.transform.rotation, furnitureMask, QueryTriggerInteraction.Collide))
        {
            PlaceableItem other = c.GetComponentInParent<PlaceableItem>();
            if (other == null || other == it || other.Def.flat) continue;
            if (other.Def.placement == Placement.Surface || it.Def.placement == Placement.Surface) continue;
            if ((other.Def.placement == Placement.Ceiling) != (it.Def.placement == Placement.Ceiling)) continue;
            return true;
        }
        return false;
    }

    /// <summary>Wall items may not cover the window or the door: compares the two rectangles on the wall.</summary>
    static bool CoversOpening(RoomLayout r, PlaceableItem it)
    {
        PlacedItem p = it.Data;
        float half = it.HalfSize.x, hh = it.Height / 2f;
        bool Hits(Vector4 o) =>
            p.along + half > o.x - o.y && p.along - half < o.x + o.y && p.y + hh > o.z && p.y - hh < o.w;
        if (p.wall == r.windowWall && Hits(RoomGeometry.WindowOpening(r))) return true;
        if (p.wall == r.doorWall && Hits(RoomGeometry.DoorOpening(r))) return true;
        return false;
    }

    /// <summary>Keeps a 1.1 m × 0.9 m area in front of the door free.</summary>
    static bool BlocksDoor(RoomLayout r, PlaceableItem it)
    {
        Vector4 d = RoomGeometry.DoorOpening(r);
        Vector3 doorCenter = RoomGeometry.WallCenter(r, r.doorWall) + RoomGeometry.WallTangent(r.doorWall) * d.x
                             + RoomGeometry.WallInward(r.doorWall) * 0.45f;
        Vector3 t = RoomGeometry.WallTangent(r.doorWall);
        var zoneHalf = new Vector2(Mathf.Abs(t.x) > 0.5f ? 0.55f : 0.45f, Mathf.Abs(t.x) > 0.5f ? 0.45f : 0.55f);
        Vector2 h = RoomGeometry.RotatedHalfExtents(it.HalfSize, it.Data.yaw);
        return Mathf.Abs(it.Data.x - doorCenter.x) < h.x + zoneHalf.x && Mathf.Abs(it.Data.z - doorCenter.z) < h.y + zoneHalf.y;
    }
}
