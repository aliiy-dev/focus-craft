using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Command-line helpers:
///   -executeMethod FocusCraftTools.CaptureScenes  renders both scenes to Captures/*.png
///   -executeMethod FocusCraftTools.BuildWindows   builds Builds/Windows/FocusCraft.exe
/// </summary>
public static class FocusCraftTools
{
    [MenuItem("Focus Craft/Capture Scene Screenshots")]
    public static void CaptureScenes()
    {
        Directory.CreateDirectory("Captures");
        Capture("Assets/Scenes/MainScene.unity", "editor_room");
        Capture("Assets/Scenes/BreakRun.unity", "editor_breakrun");
    }

    static void Capture(string scenePath, string name)
    {
        EditorSceneManager.OpenScene(scenePath);
        Camera cam = Camera.main;
        const int w = 1600, h = 900;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        // The first frames can render before shaders and lighting are ready
        for (int i = 0; i < 4; i++) cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine("Captures", name + ".png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Debug.Log("[FocusCraft] Captured " + name);
    }

    /// <summary>Opens the Break Run scene (CLI: start the editor with -executeMethod FocusCraftTools.OpenBreakRun).</summary>
    [MenuItem("Focus Craft/Open Break Run Scene")]
    public static void OpenBreakRun() => EditorSceneManager.OpenScene("Assets/Scenes/BreakRun.unity");

    /// <summary>Test build of the phone game for a computer: Builds/PhoneTest/FocusRun.exe (run it in a tall window).</summary>
    public static void BuildPhoneTest()
    {
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/PhoneRun.unity" },
            locationPathName = "Builds/PhoneTest/FocusRun.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Debug.Log($"[FocusCraft] Phone test build: {report.summary.result}");
    }

    [MenuItem("Focus Craft/Build Windows")]
    public static void BuildWindows()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainScene.unity", "Assets/Scenes/BreakRun.unity" },
            locationPathName = "Builds/Windows/FocusCraft.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[FocusCraft] Build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB");
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>
    /// Builds Builds/Android/FocusCraft-&lt;version&gt;.apk (IL2CPP, ARM64, landscape).
    /// CLI: Unity.exe -batchmode -quit -buildTarget Android -executeMethod FocusCraftTools.BuildAndroid
    /// Signed with Unity's debug key: fine for installing on your own phone. Google Play needs your own
    /// keystore (Player Settings > Publishing Settings) and an .aab instead of an .apk.
    /// </summary>
    [MenuItem("Focus Craft/Build Android APK")]
    public static void BuildAndroid()
    {
        var android = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, "com.focuscraft.game");
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.bundleVersionCode = 4;
        // The phone game is Focus Run, held upright
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        EditorUserBuildSettings.buildAppBundle = false;
        // Plain Activity (as in Zombie Castle): GameActivity showed only part of the screen on Samsung
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        if (!File.Exists("Assets/Scenes/PhoneRun.unity")) PhoneRunBuilder.Build();

        // Only the runner goes to the phone. Everything in a Resources folder is always packed, so the
        // room-only Resources are moved out for the build and back afterwards. The app is called "Focus Run".
        string[] roomResources = { "Furniture", "Surfaces", "SurfaceThumbs", "Thumbs", "Materials" };
        string productName = PlayerSettings.productName;
        PlayerSettings.productName = "Focus Run";
        AssetDatabase.CreateFolder("Assets", "_RoomOnlyDuringPhoneBuild");
        BuildReport report;
        try
        {
            foreach (string r in roomResources)
                if (AssetDatabase.IsValidFolder("Assets/Resources/" + r))
                    AssetDatabase.MoveAsset("Assets/Resources/" + r, "Assets/_RoomOnlyDuringPhoneBuild/" + r);
            Directory.CreateDirectory("Builds/Android");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/PhoneRun.unity" },
                locationPathName = $"Builds/Android/FocusRun-{PlayerSettings.bundleVersion}.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            foreach (string r in roomResources)
                if (AssetDatabase.IsValidFolder("Assets/_RoomOnlyDuringPhoneBuild/" + r))
                    AssetDatabase.MoveAsset("Assets/_RoomOnlyDuringPhoneBuild/" + r, "Assets/Resources/" + r);
            AssetDatabase.DeleteAsset("Assets/_RoomOnlyDuringPhoneBuild");
            PlayerSettings.productName = productName;
        }
        Debug.Log($"[FocusCraft] Android build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB");
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }

    // Break Run (park) assets keep 1024 px on phones: they fill the screen while running
    static readonly string[] ParkAssets =
    {
        "greenwich_park_02", "leafy_grass", "gravel_road", "grass_path_2", "fabric_pattern_07",
        "Television_01", "wooden_crate_02", "painted_wooden_bench", "street_lamp_01", "shrub_02", "fern_02", "planter_box_01", "ceiling_fan",
    };

    /// <summary>
    /// Android only: room (simulator) textures at most 512 px, park textures 1024 px.
    /// A phone screen shows a room texture at a few hundred pixels anyway. The Windows build keeps full size.
    /// </summary>
    static void MobileTextureSizes()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { "Assets/ThirdParty", "Assets/Art" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            int max = System.Array.Exists(ParkAssets, a => path.Contains(a)) ? 1024 : 512;
            TextureImporterPlatformSettings s = importer.GetPlatformTextureSettings("Android");
            if (s.overridden && s.maxTextureSize == max) continue;
            s.overridden = true;
            s.maxTextureSize = max;
            s.format = TextureImporterFormat.Automatic;
            importer.SetPlatformTextureSettings(s);
            importer.SaveAndReimport();
            changed++;
        }
        Debug.Log($"[FocusCraft] Android texture size limit set on {changed} textures");
    }
}

/// <summary>Opens the main room scene when the editor starts with no scene open.</summary>
[InitializeOnLoad]
static class OpenMainSceneOnLoad
{
    static OpenMainSceneOnLoad()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool("FocusCraftOpened", false)) return;
            SessionState.SetBool("FocusCraftOpened", true);
            string active = EditorSceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(active) && File.Exists("Assets/Scenes/MainScene.unity"))
                EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
        };
    }
}
