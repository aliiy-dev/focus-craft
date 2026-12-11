using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Shared helpers for the scene builder: materials, primitives, colliders, labels,
/// particles, prefab saving and setting private [SerializeField] values.
/// </summary>
public static class BuilderUtil
{
    public const string MaterialFolder = "Assets/Materials";
    public const string PrefabFolder = "Assets/Prefabs";

    static Mesh sphereMesh, quadMesh;
    public static Mesh SphereMesh => sphereMesh != null ? sphereMesh : (sphereMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx"));
    public static Mesh QuadMesh => quadMesh != null ? quadMesh : (quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx"));

    // ------------------------------------------------------------------
    //  Folders
    // ------------------------------------------------------------------

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static void DeleteAsset(string path)
    {
        if (AssetDatabase.IsValidFolder(path) || File.Exists(path)) AssetDatabase.DeleteAsset(path);
    }

    // ------------------------------------------------------------------
    //  Materials
    // ------------------------------------------------------------------

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

    public static Material Lit(string name, Color color, float smoothness = 0.25f, float metallic = 0f,
        Texture2D texture = null, Vector2? tiling = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (texture != null)
        {
            m.SetTexture("_BaseMap", texture);
            if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
        }
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    public static Material Glow(string name, Color color, float intensity, Texture2D texture = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", texture != null ? Color.white : color);
        m.SetFloat("_Smoothness", 0.5f);
        if (texture != null)
        {
            m.SetTexture("_BaseMap", texture);
            m.SetTexture("_EmissionMap", texture);
        }
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    public static Material Unlit(string name, Color color, Texture2D texture = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", color);
        if (texture != null) m.SetTexture("_BaseMap", texture);
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    public static Material Transparent(string name, Color color, Color emission)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.8f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    public static Material Particle(string name, Texture2D texture)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
        m.SetTexture("_BaseMap", texture);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m, $"{MaterialFolder}/{name}.mat");
        return m;
    }

    // ------------------------------------------------------------------
    //  Objects
    // ------------------------------------------------------------------

    public static GameObject Obj(string name, Transform parent, Vector3 position, Vector3 euler = default)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = euler;
        return go;
    }

    public static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material material,
        Vector3 position, Vector3 euler = default, Vector3? scale = null)
    {
        GameObject go = Obj(name, parent, position, euler);
        if (scale.HasValue) go.transform.localScale = scale.Value;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    public static GameObject Box(string name, Transform parent, Vector3 size, float radius, Material material,
        Vector3 position, Vector3 euler = default)
    {
        return MeshObj(name, parent, MeshFactory.RoundedBox(size, radius), material, position, euler);
    }

    public static GameObject Cyl(string name, Transform parent, float bottomRadius, float topRadius, float height,
        Material material, Vector3 position, Vector3 euler = default, int sides = 24)
    {
        return MeshObj(name, parent, MeshFactory.Cylinder(bottomRadius, topRadius, height, sides), material, position, euler);
    }

    public static GameObject Ball(string name, Transform parent, Vector3 scale, Material material, Vector3 position)
    {
        return MeshObj(name, parent, SphereMesh, material, position, Vector3.zero, scale);
    }

    public static GameObject Ico(string name, Transform parent, float radius, Material material, Vector3 position,
        int seed, Vector3? scale = null, int subdivisions = 1, float jitter = 0.25f)
    {
        return MeshObj(name, parent, MeshFactory.LowPolySphere(radius, subdivisions, jitter, seed % 5), material,
            position, new Vector3(0f, seed * 47 % 360, 0f), scale);
    }

    public static GameObject Quad(string name, Transform parent, Vector2 size, Material material, Vector3 position, Vector3 euler = default)
    {
        return MeshObj(name, parent, QuadMesh, material, position, euler, new Vector3(size.x, size.y, 1f));
    }

    public static TextMeshPro Label(string text, Transform parent, Vector3 position, Vector3 euler, float fontSize, Color color, float width = 4f)
    {
        GameObject go = Obj("Label " + text, parent, position, euler);
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(width, 1f);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    public static Light MakeLight(string name, Transform parent, LightType type, Color color, float intensity,
        Vector3 position, Vector3 euler = default, float range = 10f, LightShadows shadows = LightShadows.None)
    {
        GameObject go = Obj(name, parent, position, euler);
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows;
        return l;
    }

    public static void NoShadows(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    /// <summary>Adds a BoxCollider on the root that wraps all child meshes.</summary>
    public static BoxCollider FitBox(GameObject root, bool trigger = false)
    {
        Matrix4x4 toLocal = root.transform.worldToLocalMatrix;
        bool any = false;
        var bounds = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<TMP_Text>() != null) continue;
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = toLocal * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else bounds.Encapsulate(p);
            }
        }
        var col = root.AddComponent<BoxCollider>();
        col.center = bounds.center;
        col.size = bounds.size;
        col.isTrigger = trigger;
        return col;
    }

    // ------------------------------------------------------------------
    //  Particles
    // ------------------------------------------------------------------

    public static ParticleSystem BurstFx(string name, Transform parent, Vector3 position, Material material, Color a, Color b, int count = 40, float radius = 0.5f)
    {
        GameObject go = Obj(name, parent, position);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return ps;
    }

    public static ParticleSystem AmbientFx(string name, Transform parent, Vector3 position, Vector3 boxSize, Material material,
        Color color, float rate, float size, float speed, float lifetime, Vector3 velocity = default)
    {
        GameObject go = Obj(name, parent, position);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.maxParticles = 200;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;
        if (velocity != Vector3.zero)
        {
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = velocity.x;
            vel.y = velocity.y;
            vel.z = velocity.z;
        }
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.3f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return ps;
    }

    // ------------------------------------------------------------------
    //  Prefabs
    // ------------------------------------------------------------------

    public static GameObject SavePrefab(GameObject go, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>Saves a scene object as a prefab and keeps it in the scene as a connected instance.</summary>
    public static GameObject SaveAndPlace(GameObject go, string name, Transform parent, Vector3 position, float yaw)
    {
        // Returns the prefab asset; "go" stays in the scene as a connected instance
        PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"{PrefabFolder}/{name}.prefab", InteractionMode.AutomatedAction);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    public static GameObject Place(GameObject prefab, Transform parent, Vector3 position, float yaw, Vector3? scale = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (scale.HasValue) go.transform.localScale = scale.Value;
        return go;
    }

    // ------------------------------------------------------------------
    //  Setting private [SerializeField] fields
    // ------------------------------------------------------------------

    static SerializedProperty Prop(SerializedObject so, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new Exception($"Field '{field}' not found on {so.targetObject.GetType().Name}");
        return p;
    }

    public static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        Prop(so, field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Set(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        Prop(so, field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Set(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = Prop(so, field);
        if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = value; else p.intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Set(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        Prop(so, field).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Set(Object target, string field, Vector3 value)
    {
        var so = new SerializedObject(target);
        Prop(so, field).vector3Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Set(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = Prop(so, field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
