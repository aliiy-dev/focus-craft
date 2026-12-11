using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static BuilderUtil;

/// <summary>
/// Generates the game content from the Poly Haven models/textures plus a few procedural parts:
/// materials, prefabs, the first-person room (MainScene) and the park run (BreakRun).
/// Menu: Focus Craft > Rebuild Everything.   CLI: -executeMethod FocusCraftBuilder.BuildAll
/// Run PolyHavenImporter.PrepareAll once before this.
/// </summary>
public static class FocusCraftBuilder
{
    const string MainScenePath = "Assets/Scenes/MainScene.unity";
    const string BreakRunScenePath = "Assets/Scenes/BreakRun.unity";
    const string PH = PolyHavenImporter.Root;

    // Room size (inside):  x -3..3,  z -2.5..2.5,  height 2.8
    const float RX = 3f, RZ = 2.5f, RH = 2.8f, WallT = 0.15f;

    static Material[] themeFloors, themeWalls;
    static Material ceiling, trimWhite, glass, doorWood, cork, metalDark, brass, hologram, priceBg, gold, led, rugMat;
    static Material screen, phoneScreen, phoneBody, lampShade, bulb, neonPink, neonCyan, ceramic, coffee, fxAdd, banner;
    static Material grass, gravel, pathEdge, skyDay, skyNight, skyPark, white, noteYellow, notePink, noteBlue, noteGreen, pinRed;
    static VolumeProfile roomProfile, parkProfile;
    static PhysicsMaterial noFriction;
    static Texture2D appIcon;

    [MenuItem("Focus Craft/Rebuild Everything")]
    public static void BuildAll()
    {
        CleanGenerated();
        ConfigureProject();
        CreateArt();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildSurfaceLibrary();
        BuildRuntimeMaterials();
        BuildFurniturePrefabs();
        RenderThumbnails();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject player = BuildPlayer();
        BuildMainScene(player);
        BuildBreakRunScene();
        EnsureAdsSettings();
        PhoneRunBuilder.Build();   // the phone scene reuses prefabs made above

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainScenePath, true),
            new EditorBuildSettingsScene(BreakRunScenePath, true),
        };
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(MainScenePath);
        Debug.Log("[FocusCraft] Rebuild finished.");
    }

    // =====================================================================
    //  Project setup
    // =====================================================================

    static void CleanGenerated()
    {
        DeleteAsset("Assets/Art");
        DeleteAsset("Assets/Materials");
        DeleteAsset("Assets/Prefabs");
        DeleteAsset("Assets/Resources/UI");
        DeleteAsset(FurnitureFolder);
        DeleteAsset(ThumbFolder);
        DeleteAsset(SurfaceFolder);
        DeleteAsset(SurfaceThumbFolder);
        DeleteAsset(RuntimeMaterialFolder);
        DeleteAsset("Assets/Settings/RoomVolume.asset");
        DeleteAsset("Assets/Settings/OutdoorVolume.asset");
        DeleteAsset("Assets/Settings/ParkVolume.asset");
        DeleteAsset("Assets/Settings/NoFriction.physicMaterial");
        DeleteAsset(MainScenePath);
        DeleteAsset(BreakRunScenePath);
        MeshFactory.ClearCache();

        EnsureFolder(MeshFactory.Folder);
        EnsureFolder(TextureFactory.Folder);
        EnsureFolder(TextureFactory.UIFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);
        EnsureFolder("Assets/Scenes");
        EnsureFolder(FurnitureFolder);
        EnsureFolder(ThumbFolder);
        EnsureFolder(SurfaceFolder);
        EnsureFolder(SurfaceThumbFolder);
        EnsureFolder(RuntimeMaterialFolder);
    }

    static void ConfigureProject()
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");
        foreach (string tag in new[] { "Hit", "LockedItem", "UnlockedItem" })
        {
            bool exists = false;
            for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) exists = true;
            if (exists) continue;
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        }
        SerializedProperty layers = tagManager.FindProperty("layers");
        string[] wanted = { "Furniture", "RoomWall" };
        for (int i = 0; i < wanted.Length; i++)
        {
            SerializedProperty slot = layers.GetArrayElementAtIndex(8 + i);
            if (string.IsNullOrEmpty(slot.stringValue)) slot.stringValue = wanted[i];
        }
        tagManager.ApplyModifiedPropertiesWithoutUndo();

        PlayerSettings.companyName = "FocusCraft Studio";
        PlayerSettings.productName = "Focus Craft";
        PlayerSettings.bundleVersion = "0.3.0";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.focuscraft.game");
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;

        for (int i = 0; i < QualitySettings.count; i++)
        {
            if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset urp)
            {
                urp.msaaSampleCount = 4;
                urp.shadowDistance = 30f;
                urp.supportsHDR = true;
                EditorUtility.SetDirty(urp);
            }
        }
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset def)
        {
            def.msaaSampleCount = 4;
            def.shadowDistance = 30f;
            EditorUtility.SetDirty(def);
        }
    }

    // =====================================================================
    //  Materials
    // =====================================================================

    /// <summary>A PBR material from a Poly Haven texture set (diffuse, normal, roughness, AO).</summary>
    /// <summary>
    /// Copy of a diffuse texture scaled so its average brightness is `target`:  c' = c · target / mean.
    /// Paint colors then look like the chosen color instead of being darkened by a grey photo texture.
    /// </summary>
    static Texture2D NormalizedAlbedo(string asset, string diffPath, float target)
    {
        string outPath = $"{TextureFactory.Folder}/{asset}_albedo.png";
        var src = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
        int w = Mathf.Min(src.width, 2048), h = Mathf.Min(src.height, 2048);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        Color[] px = tex.GetPixels();
        double sum = 0;
        foreach (Color c in px) sum += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        float k = target / Mathf.Max(0.05f, (float)(sum / px.Length));
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            // keep the texture's light/dark detail but remove its color cast
            float v = Mathf.Clamp01(l * k);
            px[i] = new Color(Mathf.Lerp(v, Mathf.Clamp01(c.r * k), 0.25f), Mathf.Lerp(v, Mathf.Clamp01(c.g * k), 0.25f), Mathf.Lerp(v, Mathf.Clamp01(c.b * k), 0.25f));
        }
        tex.SetPixels(px);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    static Material Surface(string name, string asset, Color tint, float smoothnessScale = 1f, float normalize = 0f)
    {
        string folder = $"{PH}/Textures/{asset}";
        string Find(string map) => Directory.GetFiles(folder).Select(f => f.Replace('\\', '/'))
            .FirstOrDefault(f => Path.GetFileName(f).StartsWith(asset + "_" + map) && !f.EndsWith(".meta"));

        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", tint);
        string diff = Find("diff");
        if (diff != null) m.SetTexture("_BaseMap", normalize > 0f ? NormalizedAlbedo(asset, diff, normalize) : AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
        string nor = Find("nor_gl");
        if (nor != null)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
            m.EnableKeyword("_NORMALMAP");
        }
        Texture2D packed = PolyHavenImporter.PackMetallicSmoothness(asset, Find("rough"), null, null);
        if (packed != null)
        {
            m.SetTexture("_MetallicGlossMap", packed);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smoothnessScale);
        }
        string ao = Find("ao");
        if (ao != null)
        {
            m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ao));
            m.EnableKeyword("_OCCLUSIONMAP");
        }
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    static Material Skybox(string name, string hdri, float exposure, float rotation)
    {
        var m = new Material(Shader.Find("Skybox/Cubemap")) { name = name };
        m.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>($"{PH}/HDRI/{hdri}_2k.hdr"));
        m.SetFloat("_Exposure", exposure);
        m.SetFloat("_Rotation", rotation);
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    static void CreateArt()
    {
        appIcon = TextureFactory.AppIcon();
        TextureFactory.UIRounded();
        TextureFactory.UICircle();
        Texture2D tCode = TextureFactory.CodeScreen();
        Texture2D tPhone = TextureFactory.PhoneScreen();
        Texture2D tDot = TextureFactory.SoftDot();
        Texture2D tCork = TextureFactory.Cork();

        // Theme floors and walls follow ThemeManager.Themes order: cozy, minimal, nature, retro, cyber
        themeFloors = new[]
        {
            Surface("Floor Cozy", "herringbone_parquet", Color.white),
            Surface("Floor Minimal", "marble_tiles", Color.white),
            Surface("Floor Nature", "laminate_floor_02", Color.white),
            Surface("Floor Retro", "rectangular_parquet", Color.white),
            Surface("Floor Cyber", "concrete_floor_painted", new Color(0.55f, 0.5f, 0.65f)),
        };
        themeWalls = new[]
        {
            Surface("Wall Cozy", "painted_plaster_wall", Hex("#F7E9D7"), 0.6f),
            Surface("Wall Minimal", "plastered_wall_03", Color.white, 0.6f),
            Surface("Wall Nature", "beige_wall_001", Hex("#CFE0C2"), 0.6f),
            Surface("Wall Retro", "brick_wall_08", Color.white, 0.8f),
            Surface("Wall Cyber", "concrete_block_wall", Hex("#6E6290"), 0.8f),
        };
        ceiling = Surface("Ceiling", "plastered_wall_03", Hex("#F4F2EE"), 0.5f);
        doorWood = Surface("Door Wood", "wood_cabinet_worn_long", Hex("#E8D8C8"));
        rugMat = Surface("Rug Fabric", "fabric_pattern_07", Color.white, 0.3f);
        grass = Surface("Green", "leafy_grass", Hex("#A9C97E"));           // docx: the ground material is called "Green"
        gravel = Surface("Path Gravel", "gravel_road", Color.white);
        pathEdge = Surface("Path Edge", "grass_path_2", Color.white);

        trimWhite = Lit("Painted Trim", Hex("#F3F1EC"), 0.45f);
        white = Lit("White Ceramic", Hex("#F7F5F0"), 0.8f);
        ceramic = Lit("Mug", Hex("#E9E4DC"), 0.85f);
        coffee = Lit("Coffee", Hex("#3D2314"), 0.9f);
        noteYellow = Lit("Note Yellow", Hex("#FFE27A"), 0.1f);
        notePink = Lit("Note Pink", Hex("#FFB3C7"), 0.1f);
        noteBlue = Lit("Note Blue", Hex("#A9D8FF"), 0.1f);
        noteGreen = Lit("Note Green", Hex("#B9F0A8"), 0.1f);
        pinRed = Lit("Pin", Hex("#D93A3A"), 0.7f);
        metalDark = Lit("Metal Dark", Hex("#2A2C31"), 0.65f, 0.9f);
        brass = Lit("Brass", Hex("#C9A04A"), 0.8f, 1f);
        gold = Lit("Gold", Hex("#FFC93C"), 0.75f, 0.9f);
        cork = Lit("Cork", Color.white, 0.1f, 0f, tCork);
        glass = Transparent("Window Glass", new Color(0.85f, 0.92f, 1f, 0.07f), Color.black);
        glass.SetFloat("_Smoothness", 0.97f);
        hologram = Transparent("Hologram", new Color(0.4f, 0.8f, 1f, 0.2f), new Color(0.12f, 0.45f, 0.85f));
        priceBg = Lit("Price Tag", Hex("#16192A"), 0.6f);
        led = Glow("LED Cove", Hex("#FFB060"), 2.5f);
        lampShade = Lit("Lamp Shade", Hex("#2A2C31"), 0.5f, 0.7f);
        bulb = Glow("Bulb", Hex("#FFD9A0"), 6f);
        neonPink = Glow("Neon Pink", Hex("#FF3FA4"), 6f);
        neonCyan = Glow("Neon Cyan", Hex("#3FE8FF"), 6f);
        screen = Glow("Code Screen", Color.white, 1.1f, tCode);
        phoneScreen = Glow("Phone Screen", Color.white, 1.4f, tPhone);
        phoneBody = Lit("Phone Body", Hex("#16171C"), 0.92f, 0.6f);
        banner = Lit("Banner", Hex("#E85D3A"), 0.2f);
        fxAdd = Particle("FX Additive", tDot);

        skyDay = Skybox("Sky Day", "rolling_hills", 1.0f, 200f);
        skyNight = Skybox("Sky Night", "cobblestone_street_night", 0.9f, 0f);
        skyPark = Skybox("Sky Park", "greenwich_park_02", 1.0f, 0f);

        roomProfile = MakeProfile("RoomVolume", 0.35f, 4f, 6f, 0.35f);
        parkProfile = MakeProfile("ParkVolume", 0.1f, 0f, 8f, 0.25f);

        noFriction = new PhysicsMaterial("NoFriction")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
        };
        AssetDatabase.CreateAsset(noFriction, "Assets/Settings/NoFriction.physicMaterial");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Any);
    }

    static VolumeProfile MakeProfile(string name, float exposure, float temperature, float saturation, float bloomIntensity)
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, $"Assets/Settings/{name}.asset");
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(1.1f);
        bloom.scatter.Override(0.7f);
        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(exposure);
        color.contrast.Override(6f);
        color.saturation.Override(saturation);
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.2f);
        vignette.smoothness.Override(0.45f);
        var balance = profile.Add<WhiteBalance>(true);
        balance.temperature.Override(temperature);
        foreach (VolumeComponent c in profile.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        EditorUtility.SetDirty(profile);
        return profile;
    }

    static void MakeVolume(VolumeProfile profile)
    {
        var v = new GameObject("Post Processing").AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
    }

    // =====================================================================
    //  Helpers for Poly Haven models
    // =====================================================================

    /// <summary>Places a Poly Haven model inside a wrapper, so the model keeps its own import rotation/scale.</summary>
    static GameObject Model(string id, Transform parent, Vector3 position, float yaw, float scale = 1f, string name = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/Models/{id}/{id}_1k.fbx");
        if (prefab == null) throw new System.Exception("Missing model " + id);
        GameObject wrapper = Obj(name ?? id, parent, position, new Vector3(0f, yaw, 0f));
        wrapper.transform.localScale = Vector3.one * scale;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(wrapper.transform, false);
        return wrapper;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    static void MarkStatic(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
    }

    static GameObject WBox(string name, Transform parent, Vector3 size, Material m, Vector3 pos, float tile = 2f, bool collider = true)
    {
        GameObject go = MeshObj(name, parent, MeshFactory.WorldBox(size, tile), m, pos);
        if (collider) go.AddComponent<BoxCollider>();
        return go;
    }

    // =====================================================================
    //  Player (first person)
    // =====================================================================

    static GameObject BuildPlayer()
    {
        var root = new GameObject("Player") { tag = "Player" };
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.875f, 0f);
        capsule.height = 1.75f;
        capsule.radius = 0.28f;
        capsule.sharedMaterial = noFriction;
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 70f;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var mover = root.AddComponent<Mover>();

        GameObject head = Obj("Head", root.transform, new Vector3(0f, 1.62f, 0f));
        head.tag = "MainCamera";
        var cam = head.AddComponent<Camera>();
        cam.fieldOfView = 72f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 300f;
        cam.clearFlags = CameraClearFlags.Skybox;
        head.AddComponent<AudioListener>();
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        var look = head.AddComponent<MouseLook>();
        Set(look, "body", root.transform);
        Set(look, "mover", mover);

        var seat = root.AddComponent<PlayerSeat>();
        Set(seat, "head", head.transform);
        var interactor = root.AddComponent<PlayerInteractor>();
        Set(interactor, "playerCamera", cam);
        return SavePrefab(root, "Player");
    }

    // =====================================================================
    //  FURNITURE PREFABS (Resources/Furniture) - one per catalog item
    // =====================================================================

    const string FurnitureFolder = "Assets/Resources/Furniture";
    const string ThumbFolder = "Assets/Resources/Thumbs";
    const string SurfaceFolder = "Assets/Resources/Surfaces";
    const string SurfaceThumbFolder = "Assets/Resources/SurfaceThumbs";
    const string RuntimeMaterialFolder = "Assets/Resources/Materials";

    static void BuildSurfaceLibrary()
    {
        var all = new HashSet<string>();
        foreach (SurfaceDef d in RoomPresets.Floors) all.Add(d.id);
        foreach (SurfaceDef d in RoomPresets.Walls) all.Add(d.id);
        foreach (SurfaceDef d in RoomPresets.Ceilings) all.Add(d.id);
        foreach (string id in all)
        {
            bool paintable = id.Contains("plaster") || id == "beige_wall_001";
            Material m = Surface("Surface " + id, id, Color.white, id.Contains("plaster") || id.Contains("wall") ? 0.6f : 1f, paintable ? 0.86f : 0f);
            AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(m), $"{SurfaceFolder}/{id}.mat");
            SurfaceThumb(id);
        }
    }

    static void SurfaceThumb(string id)
    {
        string diff = Directory.GetFiles($"{PH}/Textures/{id}").Select(f => f.Replace('\\', '/'))
            .FirstOrDefault(f => Path.GetFileName(f).StartsWith(id + "_diff") && !f.EndsWith(".meta"));
        if (diff == null) return;
        var src = AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
        RenderTexture rt = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt, new Vector2(0.5f, 0.5f), Vector2.zero);
        RenderTexture.active = rt;
        var tex = new Texture2D(128, 128, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        SaveSprite($"{SurfaceThumbFolder}/{id}.png", tex);
    }

    static void SaveSprite(string path, Texture2D tex)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
    }

    static void BuildRuntimeMaterials()
    {
        Material ok = Transparent("GhostValid", new Color(0.35f, 1f, 0.7f, 0.35f), new Color(0.1f, 0.6f, 0.35f));
        Material bad = Transparent("GhostInvalid", new Color(1f, 0.3f, 0.3f, 0.4f), new Color(0.7f, 0.1f, 0.1f));
        var line = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "SelectionLine" };
        line.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(line, $"{MaterialFolder}/SelectionLine.mat");
        AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(ok), $"{RuntimeMaterialFolder}/GhostValid.mat");
        AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(bad), $"{RuntimeMaterialFolder}/GhostInvalid.mat");
    }

    static Bounds LocalBounds(GameObject root)
    {
        Matrix4x4 toLocal = root.transform.worldToLocalMatrix;
        bool any = false;
        var bounds = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<TMPro.TMP_Text>() != null) continue;
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = toLocal * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        return bounds;
    }

    static void SetLayer(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    /// <summary>
    /// Wraps content so the pivot follows the placement rule (floor: bottom center, wall: back center,
    /// ceiling: top center), adds the footprint collider and PlaceableItem, and saves the prefab.
    /// </summary>
    static void SaveFurniture(string id, GameObject content)
    {
        FurnitureDef def = FurnitureCatalog.Get(id);
        var root = new GameObject(id);
        content.transform.SetParent(root.transform, false);
        Bounds b = LocalBounds(root);
        Vector3 offset = new Vector3(-b.center.x, 0f, def.placement == Placement.Wall ? -b.min.z : -b.center.z);
        switch (def.placement)
        {
            case Placement.Wall: offset.y = -b.center.y; break;
            case Placement.Ceiling: offset.y = -b.max.y; break;
            default: offset.y = -b.min.y; break;
        }
        content.transform.localPosition += offset;
        BoxCollider col = FitBox(root);
        if (def.flat) col.size = new Vector3(col.size.x, Mathf.Max(col.size.y, 0.02f), col.size.z);

        // Move behaviours that need the root (interactions, lights, frames) from content to root
        foreach (MonoBehaviour mb in content.GetComponents<MonoBehaviour>())
        {
            var copy = root.AddComponent(mb.GetType());
            EditorUtility.CopySerialized(mb, copy);
            Object.DestroyImmediate(mb);
        }
        var item = root.AddComponent<PlaceableItem>();
        Set(item, "catalogId", id);
        SetLayer(root, LayerMask.NameToLayer("Furniture"));
        PrefabUtility.SaveAsPrefabAsset(root, $"{FurnitureFolder}/{id}.prefab");
        Object.DestroyImmediate(root);
    }

    static GameObject ModelContent(string model, float yaw = 0f, float scale = 1f)
    {
        GameObject c = Model(model, null, Vector3.zero, yaw, scale, "Content");
        return c;
    }

    static LightItem AddLight(GameObject content, Light[] lights, Renderer[] glow, string prompt)
    {
        var li = content.AddComponent<LightItem>();
        Set(li, "lights", lights.Cast<Object>().ToArray());
        Set(li, "glowRenderers", glow.Cast<Object>().ToArray());
        var st = content.AddComponent<Interactable>();
        Set(st, "station", (int)StationType.Light);
        Set(st, "prompt", prompt);
        return li;
    }

    static void BuildFurniturePrefabs()
    {
        // ---- Work ----
        GameObject desk = ModelContent("metal_office_desk");
        GameObject seat = Obj("Seat Point", desk.transform, new Vector3(0f, -0.4f, 0.95f), new Vector3(0f, 180f, 0f));
        var deskStation = desk.AddComponent<Interactable>();
        Set(deskStation, "station", (int)StationType.Focus);
        Set(deskStation, "prompt", "Sit down and focus");
        Set(deskStation, "seatPoint", seat.transform);
        SaveFurniture("desk", desk);

        SaveFurniture("office_chair", ModelContent("mid_century_lounge_chair", 0f, 0.9f));

        GameObject laptop = ModelContent("classic_laptop");
        MakeLight("Screen Glow", laptop.transform, LightType.Point, Hex("#BFD6FF"), 0.35f, new Vector3(0f, 0.3f, -0.3f), default, 1.2f);
        SaveFurniture("laptop", laptop);

        GameObject lamp = new GameObject("Content");
        Cyl("Base", lamp.transform, 0.08f, 0.075f, 0.02f, metalDark, new Vector3(0f, 0.01f, 0f), default, 24);
        Cyl("Stem", lamp.transform, 0.008f, 0.008f, 0.42f, metalDark, new Vector3(0f, 0.22f, 0f), default, 10);
        Cyl("Arm", lamp.transform, 0.008f, 0.008f, 0.3f, metalDark, new Vector3(0f, 0.43f, -0.13f), new Vector3(70f, 0f, 0f), 10);
        Cyl("Shade", lamp.transform, 0.075f, 0.03f, 0.1f, lampShade, new Vector3(0f, 0.42f, -0.27f), new Vector3(180f, 0f, 0f), 24);
        GameObject lampBulb = Ball("Bulb", lamp.transform, Vector3.one * 0.04f, bulb, new Vector3(0f, 0.38f, -0.27f));
        Light deskLight = MakeLight("Desk Light", lamp.transform, LightType.Spot, Hex("#FFD2A0"), 2.2f, new Vector3(0f, 0.37f, -0.27f), new Vector3(90f, 0f, 0f), 2.5f, LightShadows.Soft);
        deskLight.spotAngle = 95f;
        AddLight(lamp, new[] { deskLight }, new[] { lampBulb.GetComponent<Renderer>() }, "Turn the light on/off");
        SaveFurniture("desk_lamp", lamp);

        SaveFurniture("stationery", ModelContent("stationery_supplies"));

        GameObject mug = new GameObject("Content");
        Cyl("Body", mug.transform, 0.042f, 0.045f, 0.1f, ceramic, new Vector3(0f, 0.05f, 0f), default, 24);
        Cyl("Coffee", mug.transform, 0.039f, 0.039f, 0.004f, coffee, new Vector3(0f, 0.092f, 0f), default, 24);
        MeshObj("Handle", mug.transform, MeshFactory.Torus(0.028f, 0.007f, 16, 6), ceramic, new Vector3(0.048f, 0.05f, 0f), new Vector3(90f, 0f, 0f));
        SaveFurniture("mug", mug);

        GameObject chalk = ModelContent("standing_chalkboard_01");
        var mathStation = chalk.AddComponent<Interactable>();
        Set(mathStation, "station", (int)StationType.Math);
        Set(mathStation, "prompt", "Solve algebra problems");
        SaveFurniture("chalkboard", chalk);

        GameObject board = new GameObject("Content");
        WBox("Frame", board.transform, new Vector3(1.24f, 0.84f, 0.03f), doorWood, new Vector3(0f, 0f, 0.015f), 1f, false);
        Box("Cork", board.transform, new Vector3(1.16f, 0.76f, 0.012f), 0.004f, cork, new Vector3(0f, 0f, 0.033f));
        Material[] notes = { noteYellow, notePink, noteBlue, noteGreen };
        var rng = new System.Random(4);
        for (int i = 0; i < 7; i++)
        {
            float x = -0.42f + (i % 4) * 0.28f + (float)rng.NextDouble() * 0.04f;
            float y = 0.07f - (i / 4) * 0.3f + (float)rng.NextDouble() * 0.04f;
            float a = ((float)rng.NextDouble() - 0.5f) * 10f;
            Box("Note", board.transform, new Vector3(0.12f, 0.12f, 0.002f), 0.002f, notes[i % 4], new Vector3(x, y, 0.041f), new Vector3(0f, 0f, a));
            Ball("Pin", board.transform, Vector3.one * 0.014f, pinRed, new Vector3(x, y + 0.045f, 0.046f));
        }
        Label("TODAY", board.transform, new Vector3(0f, 0.33f, 0.042f), new Vector3(0f, 180f, 0f), 0.9f, Hex("#3A2A1A"), 0.6f);
        var boardStation = board.AddComponent<Interactable>();
        Set(boardStation, "station", (int)StationType.Tasks);
        Set(boardStation, "prompt", "Open today's tasks");
        SaveFurniture("task_board", board);

        // ---- Seating, tables, storage ----
        SaveFurniture("sofa", ModelContent("sofa_02"));
        SaveFurniture("armchair", ModelContent("modern_arm_chair_01"));
        SaveFurniture("bench", ModelContent("painted_wooden_bench"));
        SaveFurniture("coffee_table", ModelContent("modern_coffee_table_01", 0f, 0.95f));
        SaveFurniture("crate", ModelContent("wooden_crate_02"));
        SaveFurniture("shelves", ModelContent("wooden_display_shelves_01"));
        SaveFurniture("cabinet", ModelContent("drawer_cabinet"));

        // ---- Bedroom ----
        GameObject bed = ModelContent("vintage_day_bed");
        var sleep = bed.AddComponent<Interactable>();
        Set(sleep, "station", (int)StationType.Sleep);
        Set(sleep, "prompt", "Lie down and rest");
        SaveFurniture("day_bed", bed);
        SaveFurniture("pillows", ModelContent("throw_pillows_01", 0f, 0.8f));
        GameObject rug = new GameObject("Content");
        WBox("Rug", rug.transform, new Vector3(2.6f, 0.008f, 1.7f), rugMat, new Vector3(0f, 0.004f, 0f), 1.3f, false);
        SaveFurniture("rug", rug);

        // ---- Lighting ----
        GameObject ceilingLamp = ModelContent("modern_ceiling_lamp_01", 0f, 0.7f);
        Light roomLight = MakeLight("Lamp Light", ceilingLamp.transform, LightType.Point, Hex("#FFC98F"), 1.6f, new Vector3(0f, 0.42f, 0f), default, 7f, LightShadows.Soft);
        roomLight.shadowStrength = 0.7f;
        AddLight(ceilingLamp, new[] { roomLight }, new Renderer[0], "Turn the light on/off");
        SaveFurniture("ceiling_lamp", ceilingLamp);

        GameObject fan = ModelContent("ceiling_fan", 0f, 0.9f);
        Transform blades = FindDeep(fan.transform, "ceiling_fan_blades");
        GameObject pivot = Obj("Blade Pivot", fan.transform, Vector3.zero);
        blades.SetParent(pivot.transform, true);
        Set(pivot.AddComponent<Spinner>(), "yAngle", 220f);
        SaveFurniture("ceiling_fan", fan);

        GameObject neon = new GameObject("Content");
        Box("Backplate", neon.transform, new Vector3(1.1f, 0.4f, 0.02f), 0.02f, glass, new Vector3(0f, 0f, 0.01f));
        Label("stay focused", neon.transform, new Vector3(0.08f, 0f, 0.03f), new Vector3(0f, 180f, 0f), 2.4f, Hex("#FFD6EE"), 1.1f);
        MeshObj("Ring", neon.transform, MeshFactory.Torus(0.11f, 0.01f, 32, 8), neonPink, new Vector3(-0.42f, 0f, 0.03f), new Vector3(90f, 0f, 0f));
        Box("Bolt", neon.transform, new Vector3(0.025f, 0.12f, 0.01f), 0.006f, neonCyan, new Vector3(-0.42f, 0.02f, 0.035f), new Vector3(0f, 0f, -25f));
        Light neonLight = MakeLight("Neon Glow", neon.transform, LightType.Point, Hex("#FF3FA4"), 1.2f, new Vector3(0f, 0f, 0.4f), default, 2.5f);
        AddLight(neon, new[] { neonLight }, new Renderer[0], "Turn the neon on/off");
        SaveFurniture("neon", neon);

        // ---- Plants ----
        GameObject plant = ModelContent("potted_plant_02", 20f, 1.25f);
        var focusPlant = plant.AddComponent<FocusPlant>();
        Set(focusPlant, "leaves", FindDeep(plant.transform, "potted_plant_02_leaves"));
        Set(focusPlant, "growFx", BurstFx("Grow FX", plant.transform, new Vector3(0f, 0.8f, 0f), fxAdd, Hex("#9BFF7A"), Hex("#FFE27A"), 40, 0.4f));
        SaveFurniture("focus_plant", plant);

        GameObject planter = ModelContent("planter_box_01", 0f, 0.8f);
        GameObject fern = Model("fern_02", planter.transform, new Vector3(0f, 0.36f, 0f), 0f, 0.5f, "Ferns");
        foreach (Transform t in fern.GetComponentsInChildren<Transform>(true))
            if (t.name == "fern_02_a" || t.name == "fern_02_c" || t.name == "fern_02_d") t.gameObject.SetActive(false);
        SaveFurniture("planter", planter);
        SaveFurniture("small_plant", ModelContent("potted_plant_04"));

        // ---- Decor ----
        SaveFurniture("tv", ModelContent("television_02"));
        SaveFurniture("boombox", ModelContent("boombox", 180f, 0.55f));
        SaveFurniture("duck", ModelContent("rubber_duck_toy", 0f, 0.6f));

        // ---- Wall ----
        GameObject clock = ModelContent("wall_clock");
        Transform hour = Obj("Hour Hand", clock.transform, new Vector3(0f, 0f, 0.035f)).transform;
        Box("Hand", hour, new Vector3(0.012f, 0.07f, 0.003f), 0.004f, metalDark, new Vector3(0f, 0.028f, 0f));
        Transform minute = Obj("Minute Hand", clock.transform, new Vector3(0f, 0f, 0.04f)).transform;
        Box("Hand", minute, new Vector3(0.008f, 0.11f, 0.003f), 0.003f, metalDark, new Vector3(0f, 0.045f, 0f));
        var wc = clock.AddComponent<WallClock>();
        Set(wc, "hourHand", hour);
        Set(wc, "minuteHand", minute);
        SaveFurniture("wall_clock", clock);
        SaveFurniture("dartboard", ModelContent("dartboard"));
        SaveFurniture("picture", ModelContent("hanging_picture_frame_01", 180f));

        // ---- Memories: your photo and achievement certificates ----
        GameObject photo = new GameObject("Content");
        Box("Frame", photo.transform, new Vector3(0.52f, 0.68f, 0.03f), 0.01f, doorWood, new Vector3(0f, 0f, 0.015f));
        Box("Mat", photo.transform, new Vector3(0.48f, 0.64f, 0.005f), 0.003f, white, new Vector3(0f, 0f, 0.032f));
        GameObject picture = Quad("Picture", photo.transform, new Vector2(0.42f, 0.56f), white, new Vector3(0f, 0f, 0.036f), new Vector3(0f, 180f, 0f));
        var pf = photo.AddComponent<PhotoFrame>();
        Set(pf, "picture", picture.GetComponent<Renderer>());
        Set(pf, "frameAspect", 0.75f);
        SaveFurniture("photo_frame", photo);

        GameObject cert = new GameObject("Content");
        Box("Frame", cert.transform, new Vector3(0.62f, 0.46f, 0.03f), 0.01f, metalDark, new Vector3(0f, 0f, 0.015f));
        Box("Paper", cert.transform, new Vector3(0.56f, 0.4f, 0.005f), 0.003f, white, new Vector3(0f, 0f, 0.032f));
        Label("CERTIFICATE", cert.transform, new Vector3(0f, 0.13f, 0.037f), new Vector3(0f, 180f, 0f), 0.45f, Hex("#8A6A2A"), 0.5f);
        TMPro.TextMeshPro title = Label("Title", cert.transform, new Vector3(0f, 0.04f, 0.037f), new Vector3(0f, 180f, 0f), 0.9f, Hex("#23242B"), 0.52f);
        TMPro.TextMeshPro detail = Label("Detail", cert.transform, new Vector3(0f, -0.07f, 0.037f), new Vector3(0f, 180f, 0f), 0.4f, Hex("#555555"), 0.5f);
        detail.fontStyle = TMPro.FontStyles.Normal;
        detail.textWrappingMode = TMPro.TextWrappingModes.Normal;
        detail.rectTransform.sizeDelta = new Vector2(0.5f, 0.12f);
        Cyl("Seal", cert.transform, 0.045f, 0.045f, 0.006f, gold, new Vector3(0.21f, -0.13f, 0.037f), new Vector3(90f, 0f, 0f), 24);
        var cf = cert.AddComponent<CertificateFrame>();
        Set(cf, "title", title);
        Set(cf, "detail", detail);
        SaveFurniture("certificate", cert);
    }

    /// <summary>Renders a small picture of every furniture prefab for the Build Mode catalog.</summary>
    static void RenderThumbnails()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.75f, 0.78f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.58f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.32f);
        MakeLight("Key", null, LightType.Directional, Color.white, 1.6f, Vector3.zero, new Vector3(40f, 150f, 0f));
        MakeLight("Fill", null, LightType.Directional, new Color(0.8f, 0.85f, 1f), 0.6f, Vector3.zero, new Vector3(20f, -60f, 0f));
        var camGo = new GameObject("Thumb Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.01f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        const int size = 256;
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;

        foreach (FurnitureDef def in FurnitureCatalog.All)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FurnitureFolder}/{def.id}.prefab");
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var renderers = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
            if (renderers.Length == 0) { Object.DestroyImmediate(go); continue; }
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            float radius = b.extents.magnitude;
            Vector3 dir = def.placement == Placement.Wall ? new Vector3(0.25f, 0.1f, 1f) : def.placement == Placement.Ceiling ? new Vector3(0.6f, -0.5f, 1f) : new Vector3(0.7f, 0.55f, 1f);
            cam.transform.position = b.center + dir.normalized * radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            cam.transform.LookAt(b.center);
            for (int i = 0; i < 3; i++) cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            SaveSprite($"{ThumbFolder}/{def.id}.png", tex);
            Object.DestroyImmediate(go);
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
    }

    // =====================================================================
    //  MAIN SCENE: the room (built at runtime from the saved design)
    // =====================================================================

    static void BuildMainScene(GameObject playerPrefab)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = skyDay;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.fog = false;
        MakeVolume(roomProfile);

        Transform lighting = new GameObject("Lighting").transform;
        Light sun = MakeLight("Sun", lighting, LightType.Directional, Hex("#FFE2B8"), 2.6f, new Vector3(0f, 10f, 0f), new Vector3(32f, 196f, 0f), 10f, LightShadows.Soft);
        sun.shadowStrength = 0.92f;
        RenderSettings.sun = sun;

        var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
        probe.transform.position = new Vector3(0f, 1.4f, 0f);
        probe.size = new Vector3(6f, 2.8f, 5f);
        probe.boxProjection = true;
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
        probe.resolution = 256;

        // Room shell and furniture root (filled from the saved design when the game starts)
        var shellGo = new GameObject("Room");
        var shell = shellGo.AddComponent<RoomShell>();
        Set(shell, "trimMaterial", trimWhite);
        Set(shell, "glassMaterial", glass);
        Set(shell, "doorMaterial", doorWood);
        Set(shell, "metalMaterial", metalDark);
        Set(shell, "brassMaterial", brass);
        Set(shell, "ledMaterial", led);
        Transform furniture = new GameObject("Furniture").transform;

        GameObject player = Place(playerPrefab, null, new Vector3(-1.4f, 0f, -0.9f), 35f);
        player.name = "Player";
        Camera playerCam = player.GetComponentInChildren<Camera>();

        // Build Mode camera and selection outline
        var bcGo = new GameObject("Build Camera");
        var bc = bcGo.AddComponent<Camera>();
        bc.fieldOfView = 50f;
        bc.nearClipPlane = 0.1f;
        bc.farClipPlane = 200f;
        bc.clearFlags = CameraClearFlags.Skybox;
        UniversalAdditionalCameraData bcData = bc.GetUniversalAdditionalCameraData();
        bcData.renderPostProcessing = true;
        bcData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        bc.enabled = false;
        var lineGo = new GameObject("Selection Box");
        var line = lineGo.AddComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/SelectionLine.mat");
        line.widthMultiplier = 0.025f;
        line.useWorldSpace = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.enabled = false;

        var systems = new GameObject("Systems");
        var room = systems.AddComponent<RoomManager>();
        Set(room, "shell", shell);
        Set(room, "itemsRoot", furniture);
        Set(room, "sun", sun);
        Set(room, "daySky", skyDay);
        Set(room, "nightSky", skyNight);
        Set(room, "probe", probe);
        Set(room, "player", player.transform);
        var build = systems.AddComponent<BuildMode>();
        Set(build, "buildCamera", bc);
        Set(build, "playerCamera", playerCam);
        Set(build, "selectionBox", line);
        systems.AddComponent<UIManager>();
        systems.AddComponent<DeskMode>();
        systems.AddComponent<RoomPhoto>();

        AmbientFx("Dust in Sunlight", null, new Vector3(0f, 1.3f, 1.2f), new Vector3(2f, 1.8f, 2f), fxAdd,
            new Color(1f, 0.92f, 0.75f, 0.22f), 5f, 0.012f, 0.03f, 9f);

        DynamicGI.UpdateEnvironment();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), MainScenePath);
    }

    // =====================================================================
    //  BREAK RUN: endless three-lane run through the park (docx "Obstacle Dodge")
    // =====================================================================

    const float Lane = RunnerPlayer.LaneWidth;
    static Material runHoodie, runPants, runSkin, runPack, runShoe, runHair, laneLine, kerb, warnRed, gatePanel, gateFrame;

    static void RunnerMaterials()
    {
        runHoodie = Cloth("Runner Hoodie", Hex("#F28C38"), new Vector2(5f, 5f), 0.9f, 0.18f);
        runPants = Cloth("Runner Pants", Hex("#2E3550"), new Vector2(7f, 7f), 0.8f, 0.22f);
        runSkin = Lit("Runner Skin", Hex("#E2AE8A"), 0.42f);
        runPack = Cloth("Runner Backpack", Hex("#2BB3A6"), new Vector2(3f, 3f), 0.6f, 0.35f);
        runShoe = Lit("Runner Shoe", Hex("#F4F1EA"), 0.38f);
        runHair = Lit("Runner Hair", Hex("#3B2A22"), 0.55f);
        laneLine = Lit("Lane Line", Hex("#E9E3D3"), 0.2f);
        kerb = Lit("Kerb Stone", Hex("#B7B1A6"), 0.25f);
        warnRed = Glow("Warning Red", Hex("#FF3B3B"), 4f);
        gatePanel = Glow("Gate Panel", Hex("#1E9FB0"), 1.6f);
        gateFrame = Lit("Gate Frame", Hex("#20242E"), 0.6f, 0.8f);
    }

    /// <summary>Fabric: Poly Haven woven-cloth normal and roughness maps, tinted by the outfit color.</summary>
    static Material Cloth(string name, Color color, Vector2 tiling, float bump, float smoothness)
    {
        string folder = $"{PH}/Textures/fabric_pattern_07";
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/fabric_pattern_07_nor_gl_2k.jpg");
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetTextureScale("_BumpMap", tiling);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/fabric_pattern_07_ao_2k.jpg");
        if (ao != null)
        {
            m.SetTexture("_OcclusionMap", ao);
            m.EnableKeyword("_OCCLUSIONMAP");
        }
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    static Mesh capsuleMesh;

    /// <summary>A smooth limb: Unity's capsule stretched to a total length (caps included) and radius.</summary>
    static GameObject Capsule(string name, Transform parent, float radius, float length, Material m, Vector3 center, Vector3 euler = default)
    {
        if (capsuleMesh == null) capsuleMesh = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
        return MeshObj(name, parent, capsuleMesh, m, center, euler, new Vector3(radius, length * 0.25f, radius));
    }

    /// <summary>An ellipsoid with the given full size in metres (the built-in sphere mesh is 2 m across).</summary>
    static GameObject Sph(string name, Transform parent, Vector3 size, Material m, Vector3 center, Vector3 euler = default)
    {
        return MeshObj(name, parent, SphereMesh, m, center, euler, size * 0.5f);
    }

    static RunObstacle Obstacle(GameObject root, ObstacleKind kind, string display, bool moving, GameObject hitRoot = null)
    {
        var o = root.AddComponent<RunObstacle>();
        Renderer[] hit = (hitRoot != null ? hitRoot : root).GetComponentsInChildren<Renderer>(true)
            .Where(r => !(r is ParticleSystemRenderer) && r.GetComponent<TMPro.TMP_Text>() == null).ToArray();
        o.Setup(kind, display, moving, hit);
        return o;
    }

    static float TopOf(BoxCollider c) => c.center.y + c.size.y * 0.5f;

    // ---- docx prefabs (now lane obstacles)

    static GameObject BuildTvWall(out bool low)
    {
        var root = new GameObject("Wall");
        Model("wooden_crate_02", root.transform, new Vector3(-0.6f, 0f, 0f), 0f);
        Model("wooden_crate_02", root.transform, new Vector3(0.6f, 0f, 0f), 0f);
        Model("Television_01", root.transform, new Vector3(-0.7f, 0.46f, 0f), 180f, 1.15f);
        Model("Television_01", root.transform, new Vector3(0.05f, 0.46f, 0f), 180f, 1.15f);
        Model("Television_01", root.transform, new Vector3(0.75f, 0.46f, 0f), 180f, 1.15f);
        BoxCollider c = FitBox(root);
        low = TopOf(c) <= 1.2f;
        Debug.Log($"[FocusCraft] TV wall top = {TopOf(c):0.00} m -> {(low ? "jump over" : "change lane")}");
        root.AddComponent<ObjectHit>();
        Obstacle(root, low ? ObstacleKind.Low : ObstacleKind.Block, "a wall of TVs", false);
        return SavePrefab(root, "Wall");
    }

    static GameObject BuildCrateTower()
    {
        var root = new GameObject("Small building");
        Model("wooden_crate_02", root.transform, new Vector3(-0.42f, 0f, 0f), 0f);
        Model("wooden_crate_02", root.transform, new Vector3(0.42f, 0f, 0f), 90f);
        for (int level = 1; level < 4; level++)
            Model("wooden_crate_02", root.transform, new Vector3(level % 2 == 0 ? -0.2f : 0.2f, level * 0.46f, 0f), level * 90f);
        Model("Television_01", root.transform, new Vector3(0f, 1.84f, 0f), 180f, 1.1f);
        BoxCollider c = FitBox(root);
        Debug.Log($"[FocusCraft] Crate tower top = {TopOf(c):0.00} m");
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Block, "a tower of chores", false);
        return SavePrefab(root, "Small building");
    }

    /// <summary>Spinning Thing: a striped roller turning across one lane at shin height. Jump over it.</summary>
    static GameObject BuildSpinningRoller()
    {
        var root = new GameObject("Spinning Thing");
        for (int side = -1; side <= 1; side += 2)
        {
            Box("Stand", root.transform, new Vector3(0.12f, 0.62f, 0.3f), 0.03f, metalDark, new Vector3(side * 1.02f, 0.31f, 0f));
            Cyl("Cap", root.transform, 0.08f, 0.08f, 0.06f, brass, new Vector3(side * 0.98f, 0.42f, 0f), new Vector3(0f, 0f, 90f), 16);
        }
        GameObject pivot = Obj("Roller", root.transform, new Vector3(0f, 0.42f, 0f));
        Cyl("Drum", pivot.transform, 0.26f, 0.26f, 1.9f, banner, Vector3.zero, new Vector3(0f, 0f, 90f), 28);
        for (int i = -3; i <= 3; i++)
            Cyl("Stripe", pivot.transform, 0.27f, 0.27f, 0.11f, trimWhite, new Vector3(i * 0.26f, 0f, 0f), new Vector3(0f, 0f, 90f), 28);
        for (int k = 0; k < 4; k++)
        {
            float a = k * 90f;
            Box("Paddle", pivot.transform, new Vector3(1.86f, 0.05f, 0.12f), 0.02f, metalDark,
                Quaternion.Euler(a, 0f, 0f) * new Vector3(0f, 0.3f, 0f), new Vector3(a, 0f, 0f));
        }
        Set(pivot.AddComponent<Spinner>(), "xAngle", -420f);
        Set(pivot.GetComponent<Spinner>(), "yAngle", 0f);
        FitBox(root);
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Low, "a spinning roller", true);
        return SavePrefab(root, "Spinning Thing");
    }

    /// <summary>An arch over the track with one spinning ceiling fan per lane (unused fans are switched off). Roll under.</summary>
    static GameObject BuildFanArch()
    {
        var root = new GameObject("Fan Arch");
        for (int side = -1; side <= 1; side += 2)
            Box("Post", root.transform, new Vector3(0.22f, 4.5f, 0.22f), 0.04f, gateFrame, new Vector3(side * 4.35f, 2.25f, 0f));
        Box("Beam", root.transform, new Vector3(8.9f, 0.24f, 0.26f), 0.05f, gateFrame, new Vector3(0f, 4.35f, 0f));
        for (int l = 0; l < 3; l++)
        {
            GameObject fanRoot = Obj("Fan " + l, root.transform, new Vector3((l - 1) * Lane, 0f, 0f));
            Cyl("Rod", fanRoot.transform, 0.03f, 0.03f, 2.4f, metalDark, new Vector3(0f, 3.16f, 0f), default, 12);
            GameObject fan = Model("ceiling_fan", fanRoot.transform, new Vector3(0f, 1.97f, 0f), 0f, 1.4f, "Fan");
            Transform blades = FindDeep(fan.transform, "ceiling_fan_blades");
            GameObject pivot = Obj("Blades", fanRoot.transform, new Vector3(0f, 1.97f, 0f));
            if (blades != null) blades.SetParent(pivot.transform, true);
            Set(pivot.AddComponent<Spinner>(), "yAngle", l % 2 == 0 ? 260f : -260f);
            fanRoot.AddComponent<ObjectHit>();
            Obstacle(fanRoot, ObstacleKind.High, "a spinning fan", true);
            if (l == 0)
            {
                Bounds b = fan.GetComponentInChildren<Renderer>().bounds;
                foreach (Renderer r in fan.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Debug.Log($"[FocusCraft] Fan bottom = {b.min.y:0.00} m, top = {b.max.y:0.00} m, width = {b.size.x:0.00} m");
            }
        }
        return SavePrefab(root, "Fan Arch");
    }

    static GameObject BuildDroppingCrate()
    {
        GameObject root = Model("wooden_crate_02", null, Vector3.zero, 0f, 1.25f, "Dropping Object");
        FitBox(root);
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 15f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        root.AddComponent<Dropper>();
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Falling, "a falling crate", true);
        return SavePrefab(root, "Dropping Object");
    }

    static GameObject BuildPhoneProjectile()
    {
        var root = new GameObject("Projectile");
        GameObject body = Obj("Phone", root.transform, Vector3.zero);
        body.transform.localScale = Vector3.one * 2.6f;
        Box("Case", body.transform, new Vector3(0.16f, 0.32f, 0.018f), 0.02f, phoneBody, Vector3.zero);
        Quad("Screen", body.transform, new Vector2(0.145f, 0.3f), phoneScreen, new Vector3(0f, 0f, -0.0095f));
        Quad("Screen Back", body.transform, new Vector2(0.145f, 0.3f), phoneScreen, new Vector3(0f, 0f, 0.0095f), new Vector3(0f, 180f, 0f));
        Ball("Badge", body.transform, Vector3.one * 0.07f, warnRed, new Vector3(0.075f, 0.155f, -0.012f));
        root.AddComponent<BoxCollider>().size = new Vector3(0.45f, 0.86f, 0.1f);
        Set(root.AddComponent<FlyAtPlayer>(), "speed", 9f);
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Projectile, "a flying phone", true);
        return SavePrefab(root, "Projectile");
    }

    static GameObject BuildPlanterPrefab()
    {
        GameObject root = Model("planter_box_01", null, Vector3.zero, 0f, 1f, "Fern Planter");
        Model("fern_02", root.transform, new Vector3(0.45f, 0.36f, -0.45f), 0f, 0.42f, "Fern");
        return SavePrefab(root, "Fern Planter");
    }

    /// <summary>A bright billboard that blocks one lane. Hitting it asks: watch an ad to go on, or start over.</summary>
    static GameObject BuildAdBoard()
    {
        var root = new GameObject("Ad Board");
        Material adYellow = Glow("Ad Yellow", Hex("#FFC93C"), 1.2f);
        Box("Base", root.transform, new Vector3(1.9f, 0.32f, 0.5f), 0.06f, metalDark, new Vector3(0f, 0.16f, 0f));
        for (int side = -1; side <= 1; side += 2)
            Box("Leg", root.transform, new Vector3(0.12f, 0.5f, 0.12f), 0.03f, metalDark, new Vector3(side * 0.8f, 0.55f, 0f));
        Box("Board", root.transform, new Vector3(2.05f, 1.9f, 0.16f), 0.08f, adYellow, new Vector3(0f, 1.7f, 0f));
        Box("Frame", root.transform, new Vector3(2.15f, 0.08f, 0.2f), 0.03f, gateFrame, new Vector3(0f, 2.66f, 0f));
        Label("AD", root.transform, new Vector3(0f, 1.95f, -0.09f), Vector3.zero, 16f, Hex("#16171C"), 2f);
        Label("Watch or restart", root.transform, new Vector3(0f, 1.2f, -0.09f), Vector3.zero, 3.4f, Hex("#16171C"), 2f);
        Label("AD", root.transform, new Vector3(0f, 1.95f, 0.09f), new Vector3(0f, 180f, 0f), 16f, Hex("#16171C"), 2f);
        FitBox(root);
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.AdBoard, "an ad", false);
        return SavePrefab(root, "Ad Board");
    }

    /// <summary>Creates Resources/AdsSettings once; never overwrites the Game IDs typed in later.</summary>
    static void EnsureAdsSettings()
    {
        const string path = "Assets/Resources/AdsSettings.asset";
        if (AssetDatabase.LoadAssetAtPath<AdsSettings>(path) != null) return;
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AdsSettings>(), path);
        AssetDatabase.SaveAssets();
    }

    // ---- pickups and markers

    static GameObject BuildCoin()
    {
        var root = new GameObject("Coin");
        Cyl("Face", root.transform, 0.3f, 0.3f, 0.06f, gold, Vector3.zero, new Vector3(90f, 0f, 0f), 28);
        Cyl("Rim", root.transform, 0.2f, 0.2f, 0.075f, brass, Vector3.zero, new Vector3(90f, 0f, 0f), 24);
        Set(root.AddComponent<Spinner>(), "yAngle", 220f);
        NoShadows(root);
        return SavePrefab(root, "Coin");
    }

    static GameObject BuildShieldPickup()
    {
        var root = new GameObject("Focus Shield");
        Ico("Core", root.transform, 0.3f, neonCyan, Vector3.zero, 3, null, 1, 0.1f);
        Ball("Bubble", root.transform, Vector3.one * 1.1f, hologram, Vector3.zero);
        Set(root.AddComponent<Spinner>(), "yAngle", 120f);
        NoShadows(root);
        return SavePrefab(root, "Focus Shield");
    }

    static GameObject BuildDropWarning()
    {
        var root = new GameObject("Drop Warning");
        Cyl("Ring", root.transform, 0.62f, 0.62f, 0.01f, warnRed, Vector3.zero, default, 32);
        Cyl("Inner", root.transform, 0.45f, 0.45f, 0.012f, gravel, Vector3.zero, default, 32);
        Box("Cross A", root.transform, new Vector3(0.7f, 0.014f, 0.09f), 0.01f, warnRed, Vector3.zero, new Vector3(0f, 45f, 0f));
        Box("Cross B", root.transform, new Vector3(0.7f, 0.014f, 0.09f), 0.01f, warnRed, Vector3.zero, new Vector3(0f, -45f, 0f));
        NoShadows(root);
        return SavePrefab(root, "Drop Warning");
    }

    static GameObject BuildFocusGate()
    {
        var root = new GameObject("Focus Gate");
        for (int side = -1; side <= 1; side += 2)
            Box("Post", root.transform, new Vector3(0.3f, 5.1f, 0.3f), 0.05f, gateFrame, new Vector3(side * 4.4f, 2.55f, 0f));
        Box("Beam", root.transform, new Vector3(9.1f, 0.9f, 0.3f), 0.08f, gateFrame, new Vector3(0f, 4.7f, 0f));
        TMPro.TextMeshPro question = Label("3x + 4 = 19", root.transform, new Vector3(0f, 4.7f, -0.17f), Vector3.zero, 7f, Color.white, 8.6f);
        Box("Line", root.transform, new Vector3(7.8f, 0.012f, 0.18f), 0.005f, neonCyan, new Vector3(0f, 0.02f, 0f));
        var answers = new Object[3];
        var panels = new Object[3];
        for (int l = 0; l < 3; l++)
        {
            float x = (l - 1) * Lane;
            GameObject panel = Box("Panel " + l, root.transform, new Vector3(2.1f, 0.8f, 0.08f), 0.06f, gatePanel, new Vector3(x, 3.6f, 0f));
            panels[l] = panel.GetComponent<Renderer>();
            answers[l] = Label("x = 5", root.transform, new Vector3(x, 3.6f, -0.06f), Vector3.zero, 6f, Color.white, 2f);
        }
        NoShadows(root);
        var gate = root.AddComponent<MathGate>();
        Set(gate, "question", question);
        Set(gate, "answers", answers);
        Set(gate, "panels", panels);
        return SavePrefab(root, "Focus Gate");
    }

    // ---- the park, one 30 m piece at a time

    static GameObject BuildRunSegment(GameObject planterPrefab)
    {
        const float L = 30f;
        var root = new GameObject("Run Segment");
        WBox("Grass", root.transform, new Vector3(90f, 0.1f, L), grass, new Vector3(0f, -0.05f, L / 2f), 3f);
        WBox("Path", root.transform, new Vector3(7.8f, 0.02f, L), gravel, new Vector3(0f, 0.01f, L / 2f), 2.5f, false);
        for (int side = -1; side <= 1; side += 2)
        {
            Box("Lane Line", root.transform, new Vector3(0.07f, 0.012f, L), 0.005f, laneLine, new Vector3(side * Lane / 2f, 0.024f, L / 2f));
            WBox("Edge", root.transform, new Vector3(0.6f, 0.015f, L), pathEdge, new Vector3(side * 4.2f, 0.008f, L / 2f), 2f, false);
            Box("Kerb", root.transform, new Vector3(0.22f, 0.14f, L), 0.04f, kerb, new Vector3(side * 3.98f, 0.07f, L / 2f));
            for (float z = 1.5f; z < L; z += 3f)
            {
                if (((int)(z / 3f) + (side > 0 ? 1 : 0)) % 2 == 0)
                    Place(planterPrefab, root.transform, new Vector3(side * 4.95f, 0f, z), side < 0 ? 90f : -90f);
                else
                    Model("shrub_02", root.transform, new Vector3(side * 5.0f, 0f, z), z * 37f, 0.9f);
            }
        }
        Model("street_lamp_01", root.transform, new Vector3(-5.7f, 0f, 7.5f), 90f);
        Model("street_lamp_01", root.transform, new Vector3(5.7f, 0f, 22.5f), -90f);
        Model("painted_wooden_bench", root.transform, new Vector3(6.4f, 0f, 12f), -90f);
        Model("painted_wooden_bench", root.transform, new Vector3(-6.4f, 0f, 26f), 90f);
        var rng = new System.Random(3);
        for (int i = 0; i < 10; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            Model(i % 3 == 0 ? "shrub_02" : "fern_02", root.transform,
                new Vector3(side * (7.5f + (float)rng.NextDouble() * 14f), 0f, (float)rng.NextDouble() * L),
                (float)rng.NextDouble() * 360f, 0.8f + (float)rng.NextDouble() * 0.7f);
        }
        return SavePrefab(root, "Run Segment");
    }

    // ---- the runner

    static GameObject BuildRunner()
    {
        var root = new GameObject("Runner") { tag = "Player" };
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, RunnerPlayer.StandHeight / 2f, 0f);
        capsule.height = RunnerPlayer.StandHeight;
        capsule.radius = 0.27f;
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        root.AddComponent<Scorer>();

        // Built at full size (1.78 m); RunnerPlayer shows it at 85 %. Every part hangs off "Model",
        // whose pivot is the middle of the body, so a roll spins it in place.
        var hoodie = new List<Renderer>();
        var pants = new List<Renderer>();
        var shoes = new List<Renderer>();
        var hair = new List<Renderer>();
        var accent = new List<Renderer>();
        var skinParts = new List<Renderer>();
        Renderer R(GameObject go, List<Renderer> group) { Renderer r = go.GetComponent<Renderer>(); group.Add(r); return r; }

        GameObject model = Obj("Model", root.transform, new Vector3(0f, 0.85f, 0f));
        Transform m = model.transform;

        Material eye = Lit("Runner Eye", Hex("#1E1A18"), 0.85f);
        Material lips = Lit("Runner Lips", Hex("#B5675E"), 0.4f);

        // Legs: hip -> thigh, knee joint -> shin, jogger cuff, sneaker (smooth capsules, no ball joints)
        R(Capsule("Pelvis", m, 0.078f, 0.3f, runPants, new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0f, 90f)), pants);
        GameObject legL = Obj("Leg L", m, new Vector3(-0.092f, 0.05f, 0f));
        GameObject legR = Obj("Leg R", m, new Vector3(0.092f, 0.05f, 0f));
        var knees = new Transform[2];
        int k = 0;
        foreach (GameObject leg in new[] { legL, legR })
        {
            Transform t = leg.transform;
            R(Capsule("Thigh", t, 0.064f, 0.52f, runPants, new Vector3(0f, -0.2f, 0f)), pants);
            Transform knee = Obj("Knee", t, new Vector3(0f, -0.44f, 0f)).transform;
            knees[k++] = knee;
            R(Capsule("Shin", knee, 0.049f, 0.46f, runPants, new Vector3(0f, -0.17f, 0f)), pants);
            R(Cyl("Cuff", knee, 0.053f, 0.05f, 0.05f, runPants, new Vector3(0f, -0.35f, 0f), default, 18), pants);
            R(Cyl("Sock", knee, 0.044f, 0.044f, 0.04f, runShoe, new Vector3(0f, -0.385f, 0f), default, 14), shoes);
            R(Box("Sneaker", knee, new Vector3(0.11f, 0.08f, 0.23f), 0.038f, runShoe, new Vector3(0f, -0.405f, 0.035f)), shoes);
            R(Sph("Toe", knee, new Vector3(0.108f, 0.07f, 0.09f), runShoe, new Vector3(0f, -0.418f, 0.115f)), shoes);
            Box("Sole", knee, new Vector3(0.116f, 0.03f, 0.245f), 0.012f, trimWhite, new Vector3(0f, -0.445f, 0.045f));
            R(Box("Laces", knee, new Vector3(0.048f, 0.01f, 0.1f), 0.004f, runPack, new Vector3(0f, -0.363f, 0.065f)), accent);
            R(Box("Stripe", knee, new Vector3(0.113f, 0.018f, 0.11f), 0.006f, runPack, new Vector3(0f, -0.415f, 0.0f)), accent);
        }

        // Hoodie: shoulders as one smooth bar, chest wider than the waist, hood on the back, drawstrings
        R(Capsule("Shoulders", m, 0.058f, 0.42f, runHoodie, new Vector3(0f, 0.535f, -0.005f), new Vector3(0f, 0f, 90f)), hoodie);
        R(Box("Chest", m, new Vector3(0.32f, 0.26f, 0.185f), 0.06f, runHoodie, new Vector3(0f, 0.42f, 0f)), hoodie);
        R(Box("Belly", m, new Vector3(0.28f, 0.23f, 0.165f), 0.055f, runHoodie, new Vector3(0f, 0.21f, 0.005f)), hoodie);
        R(Box("Hem", m, new Vector3(0.29f, 0.05f, 0.17f), 0.02f, runHoodie, new Vector3(0f, 0.095f, 0.005f)), hoodie);
        R(Box("Pocket", m, new Vector3(0.18f, 0.09f, 0.015f), 0.015f, runHoodie, new Vector3(0f, 0.18f, 0.088f)), hoodie);
        R(Sph("Hood", m, new Vector3(0.21f, 0.1f, 0.11f), runHoodie, new Vector3(0f, 0.59f, -0.09f)), hoodie);
        R(Capsule("Collar", m, 0.028f, 0.17f, runHoodie, new Vector3(0f, 0.6f, 0.025f), new Vector3(0f, 0f, 90f)), hoodie);
        for (int side = -1; side <= 1; side += 2)
        {
            R(Cyl("Drawstring", m, 0.005f, 0.005f, 0.13f, runShoe, new Vector3(side * 0.033f, 0.52f, 0.095f), default, 6), shoes);
            R(Sph("Tip", m, Vector3.one * 0.016f, runPack, new Vector3(side * 0.033f, 0.45f, 0.095f)), accent);
        }

        // Backpack with straps and a front pocket
        R(Box("Backpack", m, new Vector3(0.25f, 0.3f, 0.1f), 0.04f, runPack, new Vector3(0f, 0.37f, -0.142f)), accent);
        R(Box("Pack Pocket", m, new Vector3(0.19f, 0.11f, 0.03f), 0.018f, runPants, new Vector3(0f, 0.28f, -0.2f)), pants);
        R(Box("Pack Handle", m, new Vector3(0.1f, 0.025f, 0.025f), 0.01f, runPants, new Vector3(0f, 0.53f, -0.142f)), pants);
        for (int side = -1; side <= 1; side += 2)
            R(Box("Strap", m, new Vector3(0.03f, 0.34f, 0.016f), 0.007f, runPants, new Vector3(side * 0.085f, 0.39f, 0.095f)), pants);

        // Head: realistic size, a face, layered hair, headphones
        R(Cyl("Neck", m, 0.043f, 0.047f, 0.1f, runSkin, new Vector3(0f, 0.63f, 0.005f), default, 14), skinParts);
        R(Sph("Head", m, new Vector3(0.195f, 0.235f, 0.21f), runSkin, new Vector3(0f, 0.765f, 0.01f)), skinParts);
        R(Sph("Nose", m, new Vector3(0.026f, 0.04f, 0.035f), runSkin, new Vector3(0f, 0.752f, 0.118f)), skinParts);
        for (int side = -1; side <= 1; side += 2)
        {
            R(Sph("Ear", m, new Vector3(0.028f, 0.052f, 0.038f), runSkin, new Vector3(side * 0.097f, 0.762f, 0.005f)), skinParts);
            Sph("Eye", m, new Vector3(0.024f, 0.028f, 0.012f), eye, new Vector3(side * 0.037f, 0.778f, 0.112f));
            R(Box("Brow", m, new Vector3(0.042f, 0.01f, 0.012f), 0.003f, runHair, new Vector3(side * 0.039f, 0.803f, 0.11f), new Vector3(0f, 0f, side * -8f)), hair);
        }
        Box("Mouth", m, new Vector3(0.036f, 0.008f, 0.01f), 0.003f, lips, new Vector3(0f, 0.718f, 0.108f));
        R(Sph("Hair Cap", m, new Vector3(0.214f, 0.18f, 0.232f), runHair, new Vector3(0f, 0.812f, -0.004f)), hair);
        R(Sph("Hair Back", m, new Vector3(0.2f, 0.17f, 0.14f), runHair, new Vector3(0f, 0.77f, -0.058f)), hair);
        R(Sph("Fringe", m, new Vector3(0.18f, 0.06f, 0.1f), runHair, new Vector3(0.015f, 0.858f, 0.07f), new Vector3(0f, 0f, -6f)), hair);
        R(Box("Headphone Band", m, new Vector3(0.19f, 0.02f, 0.034f), 0.01f, runPack, new Vector3(0f, 0.9f, -0.01f)), accent);
        for (int side = -1; side <= 1; side += 2)
        {
            R(Cyl("Ear Cup", m, 0.044f, 0.044f, 0.036f, runPants, new Vector3(side * 0.112f, 0.765f, -0.005f), new Vector3(0f, 0f, 90f), 18), pants);
            R(Cyl("Ear Ring", m, 0.028f, 0.028f, 0.04f, runPack, new Vector3(side * 0.114f, 0.765f, -0.005f), new Vector3(0f, 0f, 90f), 14), accent);
            R(Box("Band Side", m, new Vector3(0.012f, 0.11f, 0.028f), 0.005f, runPack, new Vector3(side * 0.106f, 0.84f, -0.01f), new Vector3(0f, 0f, side * 12f)), accent);
        }

        // Arms: shoulder -> upper arm, elbow joint -> forearm, cuff, hand
        GameObject armL = Obj("Arm L", m, new Vector3(-0.19f, 0.53f, 0f));
        GameObject armR = Obj("Arm R", m, new Vector3(0.19f, 0.53f, 0f));
        var elbows = new Transform[2];
        k = 0;
        foreach (GameObject arm in new[] { armL, armR })
        {
            Transform t = arm.transform;
            R(Capsule("Upper Arm", t, 0.044f, 0.36f, runHoodie, new Vector3(0f, -0.13f, 0f)), hoodie);
            Transform elbow = Obj("Elbow", t, new Vector3(0f, -0.27f, 0f)).transform;
            elbows[k++] = elbow;
            R(Capsule("Forearm", elbow, 0.038f, 0.3f, runHoodie, new Vector3(0f, -0.1f, 0f)), hoodie);
            R(Cyl("Cuff", elbow, 0.039f, 0.041f, 0.04f, runHoodie, new Vector3(0f, -0.225f, 0f), default, 14), hoodie);
            R(Sph("Hand", elbow, new Vector3(0.058f, 0.08f, 0.048f), runSkin, new Vector3(0f, -0.272f, 0.004f)), skinParts);
            R(Sph("Thumb", elbow, new Vector3(0.022f, 0.036f, 0.022f), runSkin, new Vector3(0f, -0.262f, 0.03f)), skinParts);
        }

        var runner = root.AddComponent<RunnerPlayer>();
        Set(runner, "model", m);
        Set(runner, "legL", legL.transform);
        Set(runner, "legR", legR.transform);
        Set(runner, "armL", armL.transform);
        Set(runner, "armR", armR.transform);
        Set(runner, "kneeL", knees[0]);
        Set(runner, "kneeR", knees[1]);
        Set(runner, "elbowL", elbows[0]);
        Set(runner, "elbowR", elbows[1]);
        root.AddComponent<RunnerSkin>().Setup(hoodie.ToArray(), pants.ToArray(), shoes.ToArray(), hair.ToArray(), accent.ToArray(), skinParts.ToArray());
        return SavePrefab(root, "Runner");
    }

    static void BuildBreakRunScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunnerMaterials();

        GameObject wallPrefab = BuildTvWall(out bool wallIsLow);
        GameObject towerPrefab = BuildCrateTower();
        GameObject rollerPrefab = BuildSpinningRoller();
        GameObject fanPrefab = BuildFanArch();
        GameObject dropperPrefab = BuildDroppingCrate();
        GameObject projectilePrefab = BuildPhoneProjectile();
        GameObject planterPrefab = BuildPlanterPrefab();
        GameObject coinPrefab = BuildCoin();
        GameObject shieldPrefab = BuildShieldPickup();
        GameObject warningPrefab = BuildDropWarning();
        GameObject gatePrefab = BuildFocusGate();
        GameObject adBoardPrefab = BuildAdBoard();
        GameObject segmentPrefab = BuildRunSegment(planterPrefab);
        GameObject runnerPrefab = BuildRunner();

        RenderSettings.skybox = skyPark;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Hex("#B9C7C9");
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 145f;
        MakeVolume(parkProfile);
        Transform lighting = new GameObject("Lighting").transform;
        Light sun = MakeLight("Sun", lighting, LightType.Directional, Hex("#FFF1DC"), 2.2f, Vector3.up * 10f, new Vector3(48f, -35f, 0f), 10f, LightShadows.Soft);
        sun.shadowStrength = 0.8f;
        RenderSettings.sun = sun;

        // Runner (docx Part 4: the player, now on rails with jump and roll)
        GameObject runner = Place(runnerPrefab, null, Vector3.zero, 0f);
        runner.name = "Dodgy The Runner";

        var camGo = new GameObject("Chase Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 2.9f, -5.6f);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 220f;
        camGo.AddComponent<AudioListener>();
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var chase = camGo.AddComponent<RunnerCamera>();

        // Track: scenery, obstacles (docx Part 5), pickups and Focus Gates
        var trackGo = new GameObject("Track");
        var track = trackGo.AddComponent<RunnerTrack>();
        Set(track, "segmentPrefab", segmentPrefab);
        Set(track, "blockPrefabs", wallIsLow ? new Object[] { towerPrefab } : new Object[] { towerPrefab, wallPrefab });
        Set(track, "lowPrefabs", wallIsLow ? new Object[] { wallPrefab, rollerPrefab } : new Object[] { rollerPrefab });
        Set(track, "fanArchPrefab", fanPrefab);
        Set(track, "dropperPrefab", dropperPrefab);
        Set(track, "projectilePrefab", projectilePrefab);
        Set(track, "warningPrefab", warningPrefab);
        Set(track, "coinPrefab", coinPrefab);
        Set(track, "shieldPrefab", shieldPrefab);
        Set(track, "gatePrefab", gatePrefab);
        Set(track, "adBoardPrefab", adBoardPrefab);

        var systems = new GameObject("Systems");
        var manager = systems.AddComponent<BreakRunManager>();
        Set(manager, "track", track);
        Set(manager, "chaseCamera", chase);

        DynamicGI.UpdateEnvironment();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), BreakRunScenePath);
    }
}
