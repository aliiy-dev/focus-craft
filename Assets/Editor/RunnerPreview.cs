using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Renders the Break Run runner in a few outfits to PNG files (works in batch mode, no screen needed).
/// Menu: Focus Craft / Render Runner Preview.   CLI: -executeMethod RunnerPreview.Render
/// Output: Builds/Preview/runner_*.png
/// </summary>
public static class RunnerPreview
{
    [MenuItem("Focus Craft/Render Runner Preview")]
    public static void Render()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Sky Park.mat");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        DynamicGI.UpdateEnvironment();
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 2.2f;
        sun.color = new Color(1f, 0.95f, 0.87f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Path Gravel.mat");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab");
        GameObject runner = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Transform model = runner.transform.Find("Model");
        model.localScale = Vector3.one * 0.85f;
        model.localPosition = new Vector3(0f, 0.85f * 0.85f, 0f);
        model.localRotation = Quaternion.Euler(8f, 0f, 0f);
        Pose(model, "Leg L", 30f); Pose(model, "Leg R", -35f);
        Pose(model, "Leg L/Knee", 70f); Pose(model, "Leg R/Knee", 15f);
        Pose(model, "Arm L", -30f); Pose(model, "Arm R", 30f);
        Pose(model, "Arm L/Elbow", -75f); Pose(model, "Arm R/Elbow", -75f);
        RunnerSkin skin = runner.GetComponent<RunnerSkin>();
        foreach (Renderer r in runner.GetComponentsInChildren<Renderer>())
            if (r.name == "Head" || r.name == "Eye" || r.name == "Shoulders" || r.name == "Thigh" || r.name == "Chest" || r.name == "Hood" || r.name == "Pelvis")
                Debug.Log($"[Measure] {r.name}: size {r.bounds.size.x:0.000} x {r.bounds.size.y:0.000} x {r.bounds.size.z:0.000}  center {r.bounds.center}  mesh {r.GetComponent<MeshFilter>().sharedMesh.name} {r.GetComponent<MeshFilter>().sharedMesh.bounds.size}");

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var rt = new RenderTexture(900, 1100, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        Directory.CreateDirectory("Builds/Preview");

        Vector3[] views = { new Vector3(1.4f, 1.1f, 3.4f), new Vector3(-1.2f, 1.4f, -3.4f) };
        for (int i = 0; i < RunnerSkin.Outfits.Length; i++)
        {
            skin.Apply(i);
            for (int v = 0; v < views.Length; v++)
            {
                cam.transform.position = views[v];
                cam.transform.LookAt(new Vector3(0f, 0.72f, 0f));
                for (int k = 0; k < 3; k++) cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes($"Builds/Preview/runner_{i}_{RunnerSkin.Outfits[i].name}_{(v == 0 ? "front" : "back")}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }
        cam.targetTexture = null;
        rt.Release();
        Debug.Log("[FocusCraft] Runner preview saved to Builds/Preview");
    }

    static void Pose(Transform model, string path, float angle)
    {
        Transform t = model.Find(path);
        if (t != null) t.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }
}
