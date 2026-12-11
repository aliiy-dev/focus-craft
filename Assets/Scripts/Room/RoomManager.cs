using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the player's room from the saved RoomLayout: shell (walls, floor, ceiling), surface materials
/// and colors, every placed piece of furniture, and the light (day / evening / night or the real clock).
/// Build Mode changes the layout through this class, which also saves it.
/// </summary>
[DefaultExecutionOrder(-90)]
public class RoomManager : MonoBehaviour
{
    public static RoomManager Instance { get; private set; }

    [SerializeField] RoomShell shell;
    [SerializeField] Transform itemsRoot;
    [SerializeField] Light sun;
    [SerializeField] Material daySky;
    [SerializeField] Material nightSky;
    [SerializeField] ReflectionProbe probe;
    [SerializeField] Transform player;

    readonly List<PlaceableItem> items = new List<PlaceableItem>();
    readonly Dictionary<string, Material> surfaceCache = new Dictionary<string, Material>();
    Material floorMat, wallMat, ceilingMat;
    int appliedLightPhase = -1;
    float lightCheckTimer;

    public RoomLayout Layout => GameManager.Instance.Data.room;
    public RoomShell Shell => shell;
    public IReadOnlyList<PlaceableItem> Items => items;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (!Layout.initialized)
        {
            RoomPresets.ApplyLayout(Layout, 0);
            GameManager.Instance.Save();
        }
        RebuildAll();
        PlacePlayerSafely();
    }

    void Update()
    {
        // Follow the real clock: re-check the light phase twice a minute
        lightCheckTimer -= Time.unscaledDeltaTime;
        if (lightCheckTimer <= 0f)
        {
            lightCheckTimer = 30f;
            if (CurrentLightPhase() != appliedLightPhase) ApplyLighting();
        }
    }

    // =====================================================================
    //  Building
    // =====================================================================

    public void RebuildAll()
    {
        RebuildShell();
        RebuildItems();
    }

    public void RebuildShell()
    {
        RoomLayout r = Layout;
        floorMat = SurfaceInstance(ref floorMat, r.floor, r.floorTint);
        wallMat = SurfaceInstance(ref wallMat, r.wall, r.wallTint);
        ceilingMat = SurfaceInstance(ref ceilingMat, r.ceiling, r.ceilingTint);
        shell.Build(r, floorMat, wallMat, ceilingMat);
        ApplyAccent();
        ApplyLighting();
    }

    /// <summary>Recolors floor / walls / ceiling without rebuilding geometry.</summary>
    public void RefreshSurfaces()
    {
        RoomLayout r = Layout;
        floorMat = SurfaceInstance(ref floorMat, r.floor, r.floorTint);
        wallMat = SurfaceInstance(ref wallMat, r.wall, r.wallTint);
        ceilingMat = SurfaceInstance(ref ceilingMat, r.ceiling, r.ceilingTint);
        shell.Floor.sharedMaterial = floorMat;
        shell.Ceiling.sharedMaterial = ceilingMat;
        foreach (Renderer w in shell.Walls) w.sharedMaterial = wallMat;
        ApplyAccent();
        RenderProbe();
    }

    Material SurfaceInstance(ref Material current, string id, string tint)
    {
        if (!surfaceCache.TryGetValue(id, out Material source))
        {
            source = Resources.Load<Material>("Surfaces/" + id);
            if (source == null) source = Resources.Load<Material>("Surfaces/plastered_wall_03");
            surfaceCache[id] = source;
        }
        if (current == null || current.name != id)
        {
            if (current != null) Destroy(current);
            current = new Material(source) { name = id };
        }
        current.SetColor("_BaseColor", RoomPresets.ParseColor(tint, Color.white));
        return current;
    }

    void ApplyAccent()
    {
        Color accent = RoomPresets.ParseColor(Layout.accent, new Color(1f, 0.69f, 0.38f));
        bool night = appliedLightPhase == 2;
        foreach (Renderer r in shell.Accents)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", accent);
            block.SetColor("_EmissionColor", accent * (night ? 5f : 2.5f));
            r.SetPropertyBlock(block);
        }
    }

    public void RebuildItems()
    {
        items.Clear();
        for (int i = itemsRoot.childCount - 1; i >= 0; i--) DestroyImmediate(itemsRoot.GetChild(i).gameObject);
        foreach (PlacedItem p in Layout.items) Spawn(p);
        RenderProbe();
    }

    public PlaceableItem Spawn(PlacedItem p)
    {
        FurnitureDef def = FurnitureCatalog.Get(p.id);
        if (def == null) return null;
        var prefab = Resources.Load<GameObject>(def.PrefabPath);
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, itemsRoot);
        go.name = def.name;
        var item = go.GetComponent<PlaceableItem>();
        item.Data = p;
        ApplyTransform(item);
        item.ApplyTint(p.tint);
        if (!string.IsNullOrEmpty(p.extra))
        {
            PhotoFrame photo = go.GetComponent<PhotoFrame>();
            if (photo != null) photo.Show(p.extra);
            CertificateFrame cert = go.GetComponent<CertificateFrame>();
            if (cert != null) cert.Show(p.extra);
        }
        items.Add(item);
        return item;
    }

    /// <summary>Moves an item to where its PlacedItem data says it is.</summary>
    public void ApplyTransform(PlaceableItem item)
    {
        Pose(Layout, item.Def, item.Data, out Vector3 pos, out Quaternion rot);
        item.transform.SetPositionAndRotation(pos, rot);
    }

    /// <summary>World position and rotation of an item from its saved data.</summary>
    public static void Pose(RoomLayout r, FurnitureDef def, PlacedItem p, out Vector3 pos, out Quaternion rot)
    {
        if (def.placement == Placement.Wall && p.wall >= 0)
        {
            pos = RoomGeometry.WallCenter(r, p.wall) + RoomGeometry.WallTangent(p.wall) * p.along + Vector3.up * p.y;
            rot = Quaternion.Euler(0f, RoomGeometry.YawFacing(RoomGeometry.WallInward(p.wall)), 0f);
        }
        else
        {
            float y = def.placement == Placement.Ceiling ? r.height : p.y;
            pos = new Vector3(p.x, y, p.z);
            rot = Quaternion.Euler(0f, p.yaw, 0f);
        }
    }

    // =====================================================================
    //  Changes from Build Mode
    // =====================================================================

    /// <summary>Creates an item that is not part of the room yet (Build Mode preview).</summary>
    public PlaceableItem CreatePreview(PlacedItem p)
    {
        FurnitureDef def = FurnitureCatalog.Get(p.id);
        var prefab = def != null ? Resources.Load<GameObject>(def.PrefabPath) : null;
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, itemsRoot);
        go.name = def.name;
        var item = go.GetComponent<PlaceableItem>();
        item.Data = p;
        item.ApplyTint(p.tint);
        if (!string.IsNullOrEmpty(p.extra))
        {
            PhotoFrame photo = go.GetComponent<PhotoFrame>();
            if (photo != null) photo.Show(p.extra);
            CertificateFrame cert = go.GetComponent<CertificateFrame>();
            if (cert != null) cert.Show(p.extra);
        }
        return item;
    }

    /// <summary>Adds a placed preview to the room for good.</summary>
    public void Register(PlaceableItem item)
    {
        if (string.IsNullOrEmpty(item.Data.uid)) item.Data.uid = Guid.NewGuid().ToString("N");
        Layout.items.Add(item.Data);
        items.Add(item);
        GameManager.Instance.CountPlacedItem();
        Save();
    }

    public PlaceableItem Add(PlacedItem p)
    {
        if (string.IsNullOrEmpty(p.uid)) p.uid = Guid.NewGuid().ToString("N");
        Layout.items.Add(p);
        PlaceableItem item = Spawn(p);
        GameManager.Instance.CountPlacedItem();
        Save();
        return item;
    }

    public void Remove(PlaceableItem item)
    {
        Layout.items.Remove(item.Data);
        items.Remove(item);
        Destroy(item.gameObject);
        Save();
    }

    public void Commit(PlaceableItem item)
    {
        ApplyTransform(item);
        item.ApplyTint(item.Data.tint);
        GameManager.Instance.QuestEvent("place");
        Save();
    }

    /// <summary>Changes the room size and keeps every item inside the new walls.</summary>
    public void Resize(float width, float length, float height)
    {
        RoomLayout r = Layout;
        r.width = Mathf.Clamp(width, 4f, 10f);
        r.length = Mathf.Clamp(length, 4f, 10f);
        r.height = Mathf.Clamp(height, 2.4f, 3.6f);
        RoomGeometry.ClampOpenings(r);
        foreach (PlaceableItem it in items) ClampInside(it);
        RebuildShell();
        foreach (PlaceableItem it in items) ApplyTransform(it);
        RenderProbe();
        Save();
    }

    public void ClampInside(PlaceableItem it)
    {
        RoomLayout r = Layout;
        PlacedItem p = it.Data;
        if (it.Def.placement == Placement.Wall)
        {
            float half = it.HalfSize.x;
            float lim = RoomGeometry.WallLength(r, p.wall) / 2f - half - 0.02f;
            p.along = Mathf.Clamp(p.along, -lim, lim);
            p.y = Mathf.Clamp(p.y, it.Height / 2f + 0.05f, r.height - it.Height / 2f - 0.05f);
            return;
        }
        Vector2 h = RoomGeometry.RotatedHalfExtents(it.HalfSize, p.yaw);
        p.x = Mathf.Clamp(p.x, -r.width / 2f + h.x + 0.02f, r.width / 2f - h.x - 0.02f);
        p.z = Mathf.Clamp(p.z, -r.length / 2f + h.y + 0.02f, r.length / 2f - h.y - 0.02f);
        if (it.Def.placement == Placement.Ceiling) p.y = r.height;
        if (it.Def.placement == Placement.Surface && p.y > r.height - it.Height) p.y = 0f;
    }

    public void ApplyStyle(StylePreset style)
    {
        style.ApplyTo(Layout);
        RefreshSurfaces();
        ApplyLighting();
        Save();
    }

    public void ApplyLayoutTemplate(int template)
    {
        RoomPresets.ApplyLayout(Layout, template);
        RebuildAll();
        PlacePlayerSafely();
        Save();
    }

    public void Save() => GameManager.Instance.Save();

    // =====================================================================
    //  Light: day / evening / night (or the real clock)
    // =====================================================================

    /// <summary>0 = day, 1 = evening, 2 = night.</summary>
    public int CurrentLightPhase()
    {
        switch (Layout.lighting)
        {
            case 1: return 0;
            case 2: return 1;
            case 3: return 2;
        }
        int hour = DateTime.Now.Hour;
        if (hour >= 7 && hour < 17) return 0;
        if (hour >= 17 && hour < 20) return 1;
        return 2;
    }

    public void ApplyLighting()
    {
        int phase = CurrentLightPhase();
        appliedLightPhase = phase;

        Material sky = phase == 2 ? nightSky : daySky;
        RenderSettings.skybox = sky;
        if (phase == 0)
        {
            sun.color = new Color(1f, 0.89f, 0.74f);
            sun.intensity = 2.6f;
            sun.transform.rotation = Quaternion.Euler(32f, 196f, 0f);
            RenderSettings.ambientIntensity = 1f;
        }
        else if (phase == 1)
        {
            sun.color = new Color(1f, 0.58f, 0.32f);
            sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(9f, 230f, 0f);
            RenderSettings.ambientIntensity = 0.6f;
        }
        else
        {
            sun.color = new Color(0.55f, 0.65f, 1f);
            sun.intensity = 0.15f;
            sun.transform.rotation = Quaternion.Euler(40f, 196f, 0f);
            RenderSettings.ambientIntensity = 0.35f;
        }
        foreach (LightItem l in LightItem.All) l.SetNightBoost(phase == 2 ? 1.6f : phase == 1 ? 1.25f : 1f);
        DynamicGI.UpdateEnvironment();
        ApplyAccent();
        RenderProbe();
    }

    void RenderProbe()
    {
        if (probe == null) return;
        probe.size = new Vector3(Layout.width, Layout.height, Layout.length);
        probe.transform.position = new Vector3(0f, Layout.height / 2f, 0f);
        probe.RenderProbe();
    }

    // =====================================================================

    /// <summary>Puts the player on a free spot near the middle of the room (after loading or a template).</summary>
    public void PlacePlayerSafely()
    {
        if (player == null) return;
        RoomLayout r = Layout;
        Collider own = player.GetComponent<Collider>();
        if (own != null) own.enabled = false;
        Physics.SyncTransforms();
        Vector3 best = Vector3.zero;
        for (float radius = 0f; radius < 3f; radius += 0.3f)
        {
            for (int a = 0; a < 12; a++)
            {
                float ang = a * 30f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius - r.length * 0.1f);
                if (Mathf.Abs(p.x) > r.width / 2f - 0.5f || Mathf.Abs(p.z) > r.length / 2f - 0.5f) continue;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.35f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    best = p;
                    radius = 99f;
                    break;
                }
            }
        }
        if (own != null) own.enabled = true;
        var rb = player.GetComponent<Rigidbody>();
        if (rb != null) rb.position = best;
        player.position = best;
    }
}
