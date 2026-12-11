using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Marks a wall piece with the wall it belongs to (used by Build Mode to hang things).</summary>
public class WallSurface : MonoBehaviour
{
    public int wall;
}

/// <summary>
/// Builds the room's floor, ceiling and four walls (with window and door openings) from a RoomLayout.
/// A wall with openings is cut into pieces: full-height pieces between openings plus a piece
/// below and above every opening.
/// </summary>
public class RoomShell : MonoBehaviour
{
    [SerializeField] Material trimMaterial;
    [SerializeField] Material glassMaterial;
    [SerializeField] Material doorMaterial;
    [SerializeField] Material metalMaterial;
    [SerializeField] Material brassMaterial;
    [SerializeField] Material ledMaterial;

    public Renderer Floor { get; private set; }
    public Renderer Ceiling { get; private set; }
    public readonly List<Renderer> Walls = new List<Renderer>();
    public readonly List<Renderer> Accents = new List<Renderer>();
    public readonly Transform[] WallGroups = new Transform[4];
    public Transform WindowRoot { get; private set; }
    public Transform DoorRoot { get; private set; }

    const float T = RoomGeometry.WallThickness;

    public void Build(RoomLayout r, Material floorMat, Material wallMat, Material ceilingMat)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            DestroyImmediate(child);
        }
        Walls.Clear();
        Accents.Clear();
        RoomGeometry.ClampOpenings(r);

        float W = r.width, L = r.length, H = r.height;
        Floor = ProcMesh.BoxObject("Floor", transform, new Vector3(0f, -0.05f, 0f), new Vector3(W + 2 * T, 0.1f, L + 2 * T), floorMat, 2f, true).GetComponent<Renderer>();
        Ceiling = ProcMesh.BoxObject("Ceiling", transform, new Vector3(0f, H + 0.05f, 0f), new Vector3(W + 2 * T, 0.1f, L + 2 * T), ceilingMat, 3f, true).GetComponent<Renderer>();

        for (int w = 0; w < 4; w++)
        {
            var group = new GameObject(RoomGeometry.WallName(w) + " Wall").transform;
            group.SetParent(transform, false);
            WallGroups[w] = group;
            BuildWall(r, w, group, wallMat);
        }
        BuildWindow(r);
        BuildDoor(r);
    }

    // ------------------------------------------------------------------

    void BuildWall(RoomLayout r, int w, Transform group, Material wallMat)
    {
        float len = RoomGeometry.WallLength(r, w);
        float H = r.height;
        var openings = new List<Vector4>();
        if (r.windowWall == w) openings.Add(RoomGeometry.WindowOpening(r));
        if (r.doorWall == w) openings.Add(RoomGeometry.DoorOpening(r));
        openings.Sort((a, b) => a.x.CompareTo(b.x));

        // The wall runs from -len/2 (+T at corners so walls overlap and leave no gaps) to +len/2
        float cursor = -len / 2f - T;
        foreach (Vector4 o in openings)
        {
            float a = o.x - o.y, b = o.x + o.y;
            Piece(r, w, group, wallMat, cursor, a, 0f, H);
            if (o.z > 0.001f) Piece(r, w, group, wallMat, a, b, 0f, o.z);
            Piece(r, w, group, wallMat, a, b, o.w, H);
            cursor = b;
        }
        Piece(r, w, group, wallMat, cursor, len / 2f + T, 0f, H);

        // Trim: baseboard (skipping the door), crown molding and an LED strip under the ceiling
        Vector3 c = RoomGeometry.WallCenter(r, w);
        Vector3 t = RoomGeometry.WallTangent(w);
        Vector3 n = RoomGeometry.WallInward(w);
        float baseStart = -len / 2f;
        if (r.doorWall == w)
        {
            Vector4 d = RoomGeometry.DoorOpening(r);
            Strip(group, c, t, n, baseStart, d.x - d.y, 0.045f, 0.09f, 0.02f, trimMaterial, "Baseboard");
            baseStart = d.x + d.y;
        }
        Strip(group, c, t, n, baseStart, len / 2f, 0.045f, 0.09f, 0.02f, trimMaterial, "Baseboard");
        Strip(group, c, t, n, -len / 2f, len / 2f, H - 0.03f, 0.06f, 0.05f, trimMaterial, "Crown");
        GameObject led = Strip(group, c, t, n, -len / 2f + 0.1f, len / 2f - 0.1f, H - 0.075f, 0.015f, 0.015f, ledMaterial, "LED", 0.06f);
        Accents.Add(led.GetComponent<Renderer>());
    }

    void Piece(RoomLayout r, int w, Transform group, Material mat, float a, float b, float y0, float y1)
    {
        if (b - a < 0.01f || y1 - y0 < 0.01f) return;
        Vector3 c = RoomGeometry.WallCenter(r, w);
        Vector3 t = RoomGeometry.WallTangent(w);
        Vector3 n = RoomGeometry.WallInward(w);
        Vector3 center = c + t * ((a + b) / 2f) - n * (T / 2f) + Vector3.up * ((y0 + y1) / 2f);
        Vector3 size = w % 2 == 0 ? new Vector3(b - a, y1 - y0, T) : new Vector3(T, y1 - y0, b - a);
        GameObject go = ProcMesh.BoxObject("Wall", group, center, size, mat, 2.5f, true);
        go.AddComponent<WallSurface>().wall = w;
        go.layer = LayerMask.NameToLayer("RoomWall") >= 0 ? LayerMask.NameToLayer("RoomWall") : 0;
        Walls.Add(go.GetComponent<Renderer>());
    }

    GameObject Strip(Transform group, Vector3 c, Vector3 t, Vector3 n, float a, float b, float y, float height, float depth, Material mat, string name, float inset = 0f)
    {
        Vector3 center = c + t * ((a + b) / 2f) + n * (depth / 2f + inset) + Vector3.up * y;
        bool alongX = Mathf.Abs(t.x) > 0.5f;
        Vector3 size = alongX ? new Vector3(b - a, height, depth) : new Vector3(depth, height, b - a);
        GameObject go = ProcMesh.BoxObject(name, group, center, size, mat, 1f, false);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ------------------------------------------------------------------

    /// <summary>A frame object placed in the middle of an opening, facing into the room (local +Z = inward).</summary>
    Transform OpeningFrame(RoomLayout r, int w, float along, string name)
    {
        var frame = new GameObject(name).transform;
        frame.SetParent(transform, false);
        frame.position = RoomGeometry.WallCenter(r, w) + RoomGeometry.WallTangent(w) * along;
        frame.rotation = Quaternion.Euler(0f, RoomGeometry.YawFacing(RoomGeometry.WallInward(w)), 0f);
        return frame;
    }

    static GameObject LocalBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Box(Vector3.zero, size, 1f);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<BoxCollider>();
        return go;
    }

    void BuildWindow(RoomLayout r)
    {
        Vector4 o = RoomGeometry.WindowOpening(r);
        Transform f = OpeningFrame(r, r.windowWall, o.x, "Window");
        WindowRoot = f;
        float w = o.y * 2f, b = o.z, top = o.w, h = top - b, mid = (b + top) / 2f, z = -T / 2f;
        LocalBox("Jamb L", f, new Vector3(-o.y + 0.03f, mid, z), new Vector3(0.06f, h, T + 0.04f), trimMaterial, true);
        LocalBox("Jamb R", f, new Vector3(o.y - 0.03f, mid, z), new Vector3(0.06f, h, T + 0.04f), trimMaterial, true);
        LocalBox("Head", f, new Vector3(0f, top - 0.03f, z), new Vector3(w, 0.06f, T + 0.04f), trimMaterial, true);
        LocalBox("Sill", f, new Vector3(0f, b + 0.02f, z + 0.07f), new Vector3(w + 0.16f, 0.04f, T + 0.18f), trimMaterial, true);
        LocalBox("Mullion V", f, new Vector3(0f, mid, z), new Vector3(0.04f, h, 0.05f), trimMaterial);
        LocalBox("Mullion H", f, new Vector3(0f, mid + 0.2f, z), new Vector3(w, 0.04f, 0.05f), trimMaterial);

        var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glass.name = "Glass";
        if (Application.isPlaying) Destroy(glass.GetComponent<Collider>()); else DestroyImmediate(glass.GetComponent<Collider>());
        glass.transform.SetParent(f, false);
        glass.transform.localPosition = new Vector3(0f, mid, z - 0.01f);
        glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        glass.transform.localScale = new Vector3(w, h, 1f);
        var gr = glass.GetComponent<MeshRenderer>();
        gr.sharedMaterial = glassMaterial;
        gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Invisible blocker so the player cannot walk out through the window
        var block = new GameObject("Window Blocker").AddComponent<BoxCollider>();
        block.transform.SetParent(f, false);
        block.center = new Vector3(0f, mid, z);
        block.size = new Vector3(w, h, T);
    }

    void BuildDoor(RoomLayout r)
    {
        Vector4 o = RoomGeometry.DoorOpening(r);
        Transform f = OpeningFrame(r, r.doorWall, o.x, "Door");
        DoorRoot = f;
        LocalBox("Frame L", f, new Vector3(-0.5f, 1.05f, 0.03f), new Vector3(0.07f, 2.1f, 0.06f), trimMaterial);
        LocalBox("Frame R", f, new Vector3(0.5f, 1.05f, 0.03f), new Vector3(0.07f, 2.1f, 0.06f), trimMaterial);
        LocalBox("Frame Top", f, new Vector3(0f, 2.115f, 0.03f), new Vector3(1.07f, 0.07f, 0.06f), trimMaterial);
        LocalBox("Leaf", f, new Vector3(0f, 1.04f, -0.02f), new Vector3(0.93f, 2.08f, 0.04f), doorMaterial);
        LocalBox("Handle", f, new Vector3(0.33f, 1.0f, 0.02f), new Vector3(0.12f, 0.018f, 0.025f), brassMaterial);
        LocalBox("Sign", f, new Vector3(0f, 1.62f, 0.005f), new Vector3(0.36f, 0.1f, 0.01f), metalMaterial);

        var label = new GameObject("Label");
        label.transform.SetParent(f, false);
        label.transform.localPosition = new Vector3(0f, 1.62f, 0.012f);
        label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var tmp = label.AddComponent<TextMeshPro>();
        tmp.text = "BREAK RUN";
        tmp.fontSize = 0.7f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.76f, 0.48f);
        tmp.rectTransform.sizeDelta = new Vector2(0.34f, 0.1f);

        var col = f.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.05f, 0f);
        col.size = new Vector3(1.05f, 2.15f, 0.12f);
        var station = f.gameObject.AddComponent<Interactable>();
        station.Configure(StationType.BreakRun, "Take a Break Run");
    }
}
