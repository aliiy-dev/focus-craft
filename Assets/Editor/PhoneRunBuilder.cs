using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static BuilderUtil;

/// <summary>
/// Builds the phone game scene (Assets/Scenes/PhoneRun.unity): Focus Run, an endless runner held upright,
/// in a bright stylized city street (rounded shapes and flat colors, no photo textures, so the app stays small).
/// Reuses the runner, coin, shield, gate, roller and phone prefabs from FocusCraftBuilder.
/// Menu: Focus Craft / Build Phone Run Scene.   CLI: -executeMethod PhoneRunBuilder.Build
/// </summary>
public static class PhoneRunBuilder
{
    const string Root = "Assets/PhoneRun";
    const string MatFolder = Root + "/Materials";
    const string PrefabFolderPR = Root + "/Prefabs";
    const string ScenePath = "Assets/Scenes/PhoneRun.unity";
    const float Lane = RunnerPlayer.LaneWidth;

    static Material asphalt, lineWhite, curb, sidewalk, grass, trunk, leafA, leafB, leafC, lampPost, lampGlow;
    static Material[] facades, busPaint;
    static Material glassDark, tire, chrome, headlight, red, white, orange, wood, woodDark, signRed, signText, magnetRed, shoeBlue, gold;

    [MenuItem("Focus Craft/Build Phone Run Scene")]
    public static void Build()
    {
        if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        AssetDatabase.CreateFolder("Assets", "PhoneRun");
        AssetDatabase.CreateFolder(Root, "Materials");
        AssetDatabase.CreateFolder(Root, "Prefabs");
        AssetDatabase.CreateFolder(Root, "Textures");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Materials();

        GameObject segment = BuildSegment();
        GameObject barrier = BuildBarrier();
        GameObject[] buses = { BuildBus(0), BuildBus(1), BuildBus(2) };
        GameObject gantry = BuildGantry();
        GameObject crate = BuildCrate();
        GameObject magnet = BuildMagnet();
        GameObject sneakers = BuildSneakers();
        GameObject doubler = BuildDoubler();

        GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");
        GameObject runnerPrefab = Prefab("Runner");
        if (runnerPrefab == null) throw new System.Exception("Run FocusCraftBuilder.BuildAll first (Runner prefab missing)");

        // Light, sky and colour: bright, warm and soft like a cartoon city morning
        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "PR Sky" };
        sky.SetFloat("_SunSize", 0.05f);
        sky.SetFloat("_AtmosphereThickness", 0.75f);
        sky.SetColor("_SkyTint", Hex("#7FC4FF"));
        sky.SetColor("_GroundColor", Hex("#BFE3F2"));
        sky.SetFloat("_Exposure", 1.25f);
        AssetDatabase.CreateAsset(sky, $"{MatFolder}/PR Sky.mat");
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#CFE6FF");
        RenderSettings.ambientEquatorColor = Hex("#F2E3CF");
        RenderSettings.ambientGroundColor = Hex("#9DB07A");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Hex("#CDEBFA");
        RenderSettings.fogStartDistance = 55f;
        RenderSettings.fogEndDistance = 140f;
        Light sun = MakeLight("Sun", null, LightType.Directional, Hex("#FFF2DD"), 1.7f, Vector3.up * 10f, new Vector3(50f, -30f, 0f), 10f, LightShadows.Soft);
        sun.shadowStrength = 0.55f;
        RenderSettings.sun = sun;
        Volume();

        GameObject runner = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab);
        runner.name = "Runner";
        Set(runner.GetComponent<RunnerPlayer>(), "maxSpeed", 30f);

        var camGo = new GameObject("Chase Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 4.4f, -6.4f);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 160f;
        camGo.AddComponent<AudioListener>();
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        var chase = camGo.AddComponent<RunnerCamera>();

        var track = new GameObject("Track").AddComponent<RunnerTrack>();
        Set(track, "segmentPrefab", segment);
        Set(track, "segmentLength", 30f);
        Set(track, "blockPrefabs", buses.Cast<Object>().ToArray());
        Set(track, "lowPrefabs", new Object[] { barrier, Prefab("Spinning Thing") });
        Set(track, "fanArchPrefab", gantry);
        Set(track, "dropperPrefab", crate);
        Set(track, "projectilePrefab", Prefab("Projectile"));
        Set(track, "warningPrefab", Prefab("Drop Warning"));
        Set(track, "coinPrefab", Prefab("Coin"));
        Set(track, "shieldPrefab", Prefab("Focus Shield"));
        Set(track, "gatePrefab", Prefab("Focus Gate"));
        Set(track, "powerUpPrefabs", new Object[] { magnet, sneakers, doubler });

        var manager = new GameObject("Systems").AddComponent<PhoneRunManager>();
        Set(manager, "track", track);
        Set(manager, "chaseCamera", chase);

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        Debug.Log("[FocusCraft] Phone Run scene built");
    }

    // ---------------------------------------------------------------- materials

    static Material Mat(string name, string hex, float smooth = 0.3f, float metal = 0f, Texture2D tex = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", Hex(hex));
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        AssetDatabase.CreateAsset(m, $"{MatFolder}/{name}.mat");
        return m;
    }

    static Material GlowMat(string name, string hex, float intensity)
    {
        Material m = Mat(name, hex, 0.5f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Hex(hex) * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    /// <summary>A 64 px facade tile: light wall with one rounded window (tinted per building by the material colour).</summary>
    static Texture2D FacadeTexture()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGB24, true);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool window = x > 16 && x < 48 && y > 14 && y < 52;
                bool frame = window && (x < 19 || x > 45 || y < 17 || y > 49);
                bool shine = window && x - y > 4 && x - y < 12;
                Color c = Color.white;
                if (window) c = shine ? new Color(0.78f, 0.88f, 0.95f) : new Color(0.32f, 0.45f, 0.62f);
                if (frame) c = new Color(0.95f, 0.95f, 0.95f);
                px[y * n + x] = c;
            }
        tex.SetPixels(px);
        string path = Root + "/Textures/Facade.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.maxTextureSize = 64;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Materials()
    {
        asphalt = Mat("PR Asphalt", "#4A505E", 0.25f);
        lineWhite = Mat("PR Line", "#F7F4EA", 0.2f);
        curb = Mat("PR Curb", "#D9DCE3", 0.3f);
        sidewalk = Mat("PR Sidewalk", "#F0D9B5", 0.2f);
        grass = Mat("PR Grass", "#7BC96F", 0.15f);
        trunk = Mat("PR Trunk", "#8A5A3C", 0.2f);
        leafA = Mat("PR Leaf A", "#58B368", 0.25f);
        leafB = Mat("PR Leaf B", "#7DD87A", 0.25f);
        leafC = Mat("PR Leaf C", "#F4A259", 0.25f);
        lampPost = Mat("PR Lamp Post", "#3B4252", 0.5f, 0.4f);
        lampGlow = GlowMat("PR Lamp Glow", "#FFE7A3", 1.6f);
        Texture2D facade = FacadeTexture();
        facades = new[]
        {
            Mat("PR Facade Coral", "#FF8A65", 0.2f, 0f, facade), Mat("PR Facade Teal", "#4FC3C7", 0.2f, 0f, facade),
            Mat("PR Facade Sun", "#FFD166", 0.2f, 0f, facade), Mat("PR Facade Lilac", "#B39DDB", 0.2f, 0f, facade),
            Mat("PR Facade Mint", "#8BD3A3", 0.2f, 0f, facade),
        };
        busPaint = new[] { Mat("PR Bus Yellow", "#FFC93C", 0.55f), Mat("PR Bus Red", "#EF5350", 0.55f), Mat("PR Bus Blue", "#42A5F5", 0.55f) };
        glassDark = Mat("PR Glass", "#2F3E55", 0.9f);
        tire = Mat("PR Tire", "#262A33", 0.2f);
        chrome = Mat("PR Chrome", "#D7DEE8", 0.8f, 0.8f);
        headlight = GlowMat("PR Headlight", "#FFF6C8", 2f);
        red = Mat("PR Red", "#E53935", 0.4f);
        white = Mat("PR White", "#FAFAFA", 0.4f);
        orange = GlowMat("PR Beacon", "#FF9F1C", 2.5f);
        wood = Mat("PR Wood", "#D9A066", 0.25f);
        woodDark = Mat("PR Wood Dark", "#A8743F", 0.25f);
        signRed = Mat("PR Sign", "#E84A5F", 0.45f);
        signText = Mat("PR Sign Frame", "#2E3440", 0.5f, 0.3f);
        magnetRed = Mat("PR Magnet", "#E53935", 0.6f);
        shoeBlue = Mat("PR Shoe", "#2EC4B6", 0.5f);
        gold = GlowMat("PR Gold", "#FFC93C", 0.8f);
    }

    static void Volume()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Root + "/PhoneRunVolume.asset");
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.Neutral);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.5f);
        bloom.threshold.Override(1.05f);
        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.15f);
        color.contrast.Override(8f);
        color.saturation.Override(18f);
        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.15f);
        foreach (VolumeComponent c in profile.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        var v = new GameObject("Post Processing").AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
    }

    // ---------------------------------------------------------------- helpers

    static GameObject RBox(string name, Transform p, Vector3 size, float radius, Material m, Vector3 pos, Vector3 euler = default) =>
        MeshObj(name, p, MeshFactory.RoundedBox(size, radius), m, pos, euler);

    static GameObject CylO(string name, Transform p, float r0, float r1, float h, Material m, Vector3 pos, Vector3 euler = default, int sides = 20) =>
        MeshObj(name, p, MeshFactory.Cylinder(r0, r1, h, sides), m, pos, euler);

    static GameObject Sph(string name, Transform p, Vector3 size, Material m, Vector3 pos) =>
        MeshObj(name, p, SphereMesh, m, pos, Vector3.zero, size * 0.5f);   // the built-in sphere is 2 m across

    static GameObject Save(GameObject go, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolderPR}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static RunObstacle Obstacle(GameObject root, ObstacleKind kind, string display, bool moving, GameObject hitRoot = null)
    {
        var o = root.AddComponent<RunObstacle>();
        Renderer[] hit = (hitRoot != null ? hitRoot : root).GetComponentsInChildren<Renderer>(true)
            .Where(r => r.GetComponent<TMPro.TMP_Text>() == null).ToArray();
        o.Setup(kind, display, moving, hit);
        return o;
    }

    // ---------------------------------------------------------------- the street, 30 m at a time

    static GameObject BuildSegment()
    {
        const float L = 30f;
        var root = new GameObject("PR Street");
        GameObject road = MeshObj("Road", root.transform, MeshFactory.WorldBox(new Vector3(8.2f, 0.2f, L), 4f), asphalt, new Vector3(0f, -0.1f, L / 2f));
        road.AddComponent<BoxCollider>();   // falling crates land on it
        for (int side = -1; side <= 1; side += 2)
        {
            for (float z = 1f; z < L; z += 5f)
                RBox("Dash", root.transform, new Vector3(0.14f, 0.02f, 2.6f), 0.01f, lineWhite, new Vector3(side * Lane / 2f, 0.01f, z + 1.3f));
            RBox("Curb", root.transform, new Vector3(0.5f, 0.24f, L), 0.1f, curb, new Vector3(side * 4.35f, 0.12f, L / 2f));
            RBox("Sidewalk", root.transform, new Vector3(3.2f, 0.18f, L), 0.06f, sidewalk, new Vector3(side * 6.2f, 0.09f, L / 2f));
            RBox("Grass", root.transform, new Vector3(4f, 0.12f, L), 0.04f, grass, new Vector3(side * 9.8f, 0.06f, L / 2f));

            // Trees: a trunk with soft round crowns
            for (float z = 4f; z < L; z += 10f)
            {
                float zz = z + (side > 0 ? 5f : 0f);
                Transform tree = Obj("Tree", root.transform, new Vector3(side * 6.9f, 0.18f, zz)).transform;
                CylO("Trunk", tree, 0.16f, 0.12f, 1.6f, trunk, new Vector3(0f, 0.8f, 0f), default, 10);
                Material leaf = ((int)zz % 3) == 0 ? leafC : ((int)zz % 2) == 0 ? leafA : leafB;
                Sph("Crown", tree, new Vector3(1.9f, 1.7f, 1.9f), leaf, new Vector3(0f, 2.2f, 0f));
                Sph("Crown Top", tree, new Vector3(1.3f, 1.2f, 1.3f), leaf, new Vector3(0.2f, 2.9f, -0.1f));
            }
            // Street lamps
            Transform lamp = Obj("Lamp", root.transform, new Vector3(side * 4.75f, 0.18f, side > 0 ? 22f : 8f)).transform;
            CylO("Post", lamp, 0.07f, 0.05f, 3.6f, lampPost, new Vector3(0f, 1.8f, 0f), default, 10);
            RBox("Arm", lamp, new Vector3(0.7f, 0.08f, 0.08f), 0.03f, lampPost, new Vector3(-side * 0.3f, 3.55f, 0f));
            Sph("Light", lamp, new Vector3(0.32f, 0.22f, 0.32f), lampGlow, new Vector3(-side * 0.6f, 3.45f, 0f));

            // Buildings behind the grass: rounded pastel blocks with windows
            for (int b = 0; b < 2; b++)
            {
                float h = 7f + ((b * 7 + (side > 0 ? 3 : 0)) % 4) * 2.5f;
                float depth = 13f;
                Material m = facades[(b * 2 + (side > 0 ? 1 : 0)) % facades.Length];
                GameObject bld = MeshObj("Building", root.transform, MeshFactory.WorldBox(new Vector3(7f, h, depth), 3f), m,
                    new Vector3(side * 15.5f, h / 2f, 7.5f + b * 15f));
                RBox("Roof", bld.transform, new Vector3(7.4f, 0.4f, depth + 0.4f), 0.15f, curb, new Vector3(0f, h / 2f + 0.2f, 0f));
            }
        }
        NoShadowsExceptTrees(root);
        return Save(root, "PR Street");
    }

    static void NoShadowsExceptTrees(GameObject root)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            if (r.name != "Crown" && r.name != "Trunk" && r.name != "Post")
                r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- obstacles

    /// <summary>Striped road barrier, under 1 m: jump over it.</summary>
    static GameObject BuildBarrier()
    {
        var root = new GameObject("PR Barrier");
        for (int side = -1; side <= 1; side += 2)
        {
            RBox("Leg", root.transform, new Vector3(0.12f, 0.85f, 0.12f), 0.04f, signText, new Vector3(side * 0.85f, 0.42f, 0f));
            RBox("Foot", root.transform, new Vector3(0.18f, 0.06f, 0.6f), 0.03f, signText, new Vector3(side * 0.85f, 0.03f, 0f));
        }
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < 5; i++)
                RBox("Stripe", root.transform, new Vector3(0.38f, 0.22f, 0.1f), 0.04f, (i + row) % 2 == 0 ? red : white,
                    new Vector3(-0.78f + i * 0.39f, 0.5f + row * 0.27f, 0f));
        Sph("Beacon", root.transform, new Vector3(0.16f, 0.16f, 0.16f), orange, new Vector3(0.85f, 0.92f, 0f));
        FitBox(root);
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Low, "a road barrier", false);
        return Save(root, "PR Barrier");
    }

    /// <summary>A parked city bus, too tall to jump: change lane.</summary>
    static GameObject BuildBus(int variant)
    {
        var root = new GameObject("PR Bus " + variant);
        Material paint = busPaint[variant];
        RBox("Body", root.transform, new Vector3(2.1f, 2.3f, 5.6f), 0.35f, paint, new Vector3(0f, 1.45f, 0f));
        RBox("Window Band L", root.transform, new Vector3(0.04f, 0.7f, 4.6f), 0.02f, glassDark, new Vector3(-1.05f, 1.95f, 0.2f));
        RBox("Window Band R", root.transform, new Vector3(0.04f, 0.7f, 4.6f), 0.02f, glassDark, new Vector3(1.05f, 1.95f, 0.2f));
        RBox("Windshield", root.transform, new Vector3(1.8f, 0.9f, 0.04f), 0.08f, glassDark, new Vector3(0f, 1.9f, -2.8f));
        RBox("Bumper", root.transform, new Vector3(2.0f, 0.25f, 0.2f), 0.08f, chrome, new Vector3(0f, 0.55f, -2.82f));
        for (int side = -1; side <= 1; side += 2)
        {
            Sph("Headlight", root.transform, new Vector3(0.26f, 0.2f, 0.08f), headlight, new Vector3(side * 0.7f, 0.85f, -2.82f));
            for (int a = -1; a <= 1; a += 2)
                CylO("Wheel", root.transform, 0.38f, 0.38f, 0.3f, tire, new Vector3(side * 0.95f, 0.38f, a * 1.8f), new Vector3(0f, 0f, 90f), 20);
        }
        RBox("Roof Sign", root.transform, new Vector3(1.2f, 0.25f, 0.5f), 0.08f, white, new Vector3(0f, 2.72f, -2.3f));
        FitBox(root);
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Block, "a bus", false);
        return Save(root, "PR Bus " + variant);
    }

    /// <summary>An overhead gantry with a hanging "SLIDE" sign per lane (unused lanes are switched off): roll under.</summary>
    static GameObject BuildGantry()
    {
        var root = new GameObject("PR Gantry");
        for (int side = -1; side <= 1; side += 2)
            RBox("Post", root.transform, new Vector3(0.24f, 4.6f, 0.24f), 0.08f, signText, new Vector3(side * 4.5f, 2.3f, 0f));
        RBox("Beam", root.transform, new Vector3(9.2f, 0.3f, 0.3f), 0.1f, signText, new Vector3(0f, 4.45f, 0f));
        for (int l = 0; l < 3; l++)
        {
            GameObject sign = Obj("Fan " + l, root.transform, new Vector3((l - 1) * Lane, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
                CylO("Chain", sign.transform, 0.025f, 0.025f, 2.6f, chrome, new Vector3(s * 0.7f, 3.15f, 0f), default, 8);
            RBox("Board", sign.transform, new Vector3(2.0f, 0.62f, 0.12f), 0.12f, signRed, new Vector3(0f, 1.55f, 0f));   // bottom 1.24 m: a standing runner (1.45 m) hits, a rolling one (0.65 m) passes
            Label("SLIDE", sign.transform, new Vector3(0f, 1.55f, -0.07f), Vector3.zero, 4.2f, Color.white, 2f);
            sign.AddComponent<ObjectHit>();
            Obstacle(sign, ObstacleKind.High, "a hanging sign", false);
        }
        return Save(root, "PR Gantry");
    }

    /// <summary>Docx "Dropping Object": a wooden crate that drops onto a lane (red circle first).</summary>
    static GameObject BuildCrate()
    {
        var root = new GameObject("PR Crate");
        RBox("Box", root.transform, new Vector3(0.95f, 0.95f, 0.95f), 0.08f, wood, new Vector3(0f, 0.475f, 0f));
        for (int i = -1; i <= 1; i += 2)
        {
            RBox("Plank", root.transform, new Vector3(0.98f, 0.12f, 0.98f), 0.03f, woodDark, new Vector3(0f, 0.475f + i * 0.3f, 0f));
            RBox("Edge", root.transform, new Vector3(0.12f, 0.98f, 0.98f), 0.03f, woodDark, new Vector3(i * 0.44f, 0.475f, 0f));
        }
        FitBox(root);
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 15f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        root.AddComponent<Dropper>();
        root.AddComponent<ObjectHit>();
        Obstacle(root, ObstacleKind.Falling, "a falling crate", true);
        return Save(root, "PR Crate");
    }

    // ---------------------------------------------------------------- power-ups

    static GameObject Pickup(GameObject root, PowerKind kind, string name)
    {
        Set(root.AddComponent<Spinner>(), "yAngle", 150f);
        root.AddComponent<RunPickup>().Setup(kind);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        return Save(root, name);
    }

    static GameObject BuildMagnet()
    {
        var root = new GameObject("PR Magnet");
        MeshObj("Ring", root.transform, MeshFactory.Torus(0.32f, 0.11f), magnetRed, Vector3.zero, new Vector3(90f, 0f, 0f));
        for (int s = -1; s <= 1; s += 2)
            CylO("Tip", root.transform, 0.115f, 0.115f, 0.16f, chrome, new Vector3(s * 0.32f, -0.3f, 0f), default, 14);
        RBox("Gap", root.transform, new Vector3(0.5f, 0.3f, 0.3f), 0.05f, lampGlow, new Vector3(0f, -0.3f, 0f));
        return Pickup(root, PowerKind.Magnet, "PR Magnet");
    }

    static GameObject BuildSneakers()
    {
        var root = new GameObject("PR Sneakers");
        RBox("Shoe", root.transform, new Vector3(0.3f, 0.3f, 0.7f), 0.12f, shoeBlue, new Vector3(0f, 0f, 0f));
        RBox("Sole", root.transform, new Vector3(0.34f, 0.1f, 0.76f), 0.04f, white, new Vector3(0f, -0.18f, 0.02f));
        for (int s = -1; s <= 1; s += 2)
            RBox("Wing", root.transform, new Vector3(0.05f, 0.28f, 0.4f), 0.05f, gold, new Vector3(s * 0.2f, 0.12f, -0.1f), new Vector3(-25f, 0f, 0f));
        return Pickup(root, PowerKind.Sneakers, "PR Sneakers");
    }

    static GameObject BuildDoubler()
    {
        var root = new GameObject("PR Doubler");
        CylO("Disc", root.transform, 0.42f, 0.42f, 0.1f, gold, Vector3.zero, new Vector3(90f, 0f, 0f), 28);
        Label("x2", root.transform, new Vector3(0f, 0f, -0.06f), Vector3.zero, 4.5f, Hex("#5A3B00"), 1f);
        Label("x2", root.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0f, 180f, 0f), 4.5f, Hex("#5A3B00"), 1f);
        return Pickup(root, PowerKind.Doubler, "PR Doubler");
    }
}
