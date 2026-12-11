using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Shows the room in the Scene view while editing (outside Play mode). The room is normally built at
/// runtime from the save, so the edit-time scene is empty. The preview objects are marked DontSave:
/// they are never written into MainScene (saving procedural meshes there corrupted the build before).
/// Menu: Focus Craft / Refresh Room Preview.
/// </summary>
[InitializeOnLoad]
static class RoomEditorPreview
{
    const string ShellName = "Room Preview (editor only)";

    static RoomEditorPreview()
    {
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += Refresh;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Clear();
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Refresh;
        };
        EditorApplication.delayCall += Refresh;
    }

    [MenuItem("Focus Craft/Refresh Room Preview")]
    static void Refresh()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Clear();
        RoomManager manager = Object.FindAnyObjectByType<RoomManager>();
        if (manager == null) return;
        var so = new SerializedObject(manager);
        var shellSource = so.FindProperty("shell").objectReferenceValue as RoomShell;
        var itemsRoot = so.FindProperty("itemsRoot").objectReferenceValue as Transform;
        if (shellSource == null || itemsRoot == null) return;

        RoomLayout layout = LoadLayout();

        // A hidden copy of RoomShell builds the walls (the scene's own RoomShell object stays untouched)
        var root = new GameObject(ShellName);
        root.transform.SetParent(shellSource.transform.parent, false);
        root.transform.SetPositionAndRotation(shellSource.transform.position, shellSource.transform.rotation);
        RoomShell shell = root.AddComponent<RoomShell>();
        EditorUtility.CopySerialized(shellSource, shell);
        shell.Build(layout, Surface(layout.floor, layout.floorTint), Surface(layout.wall, layout.wallTint), Surface(layout.ceiling, layout.ceilingTint));

        var items = new GameObject("Furniture").transform;
        items.SetParent(root.transform, false);
        foreach (PlacedItem p in layout.items)
        {
            FurnitureDef def = FurnitureCatalog.Get(p.id);
            GameObject prefab = def != null ? Resources.Load<GameObject>(def.PrefabPath) : null;
            if (prefab == null) continue;
            GameObject go = Object.Instantiate(prefab, items);
            go.name = def.name;
            RoomManager.Pose(layout, def, p, out Vector3 pos, out Quaternion rot);
            go.transform.SetPositionAndRotation(pos, rot);
        }
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;

        // Same daytime light the game uses, so walls are not black in the editor
        var probe = so.FindProperty("probe").objectReferenceValue as ReflectionProbe;
        RenderSettings.ambientIntensity = 1f;
        DynamicGI.UpdateEnvironment();
        if (probe != null)
        {
            probe.size = new Vector3(layout.width, layout.height, layout.length);
            probe.transform.position = new Vector3(0f, layout.height / 2f, 0f);
            probe.RenderProbe();
        }
        SceneView.RepaintAll();
    }

    static void Clear()
    {
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == ShellName && go.scene.IsValid()) Object.DestroyImmediate(go);
    }

    /// <summary>The player's saved room if there is one, otherwise the starting layout.</summary>
    static RoomLayout LoadLayout()
    {
        string path = Path.Combine(Application.persistentDataPath, "focuscraft_save.json");
        try
        {
            if (File.Exists(path))
            {
                GameData data = JsonUtility.FromJson<GameData>(File.ReadAllText(path));
                if (data != null && data.room != null && data.room.initialized) return data.room;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Room preview: could not read the save, showing the default room. " + e.Message);
        }
        var layout = new RoomLayout();
        RoomPresets.ApplyLayout(layout, 0);
        return layout;
    }

    static Material Surface(string id, string tint)
    {
        Material source = Resources.Load<Material>("Surfaces/" + id) ?? Resources.Load<Material>("Surfaces/plastered_wall_03");
        var m = new Material(source) { name = id, hideFlags = HideFlags.DontSave };
        m.SetColor("_BaseColor", RoomPresets.ParseColor(tint, Color.white));
        return m;
    }
}
