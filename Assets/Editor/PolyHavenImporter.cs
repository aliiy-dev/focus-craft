using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Prepares the downloaded Poly Haven assets for URP:
///  - texture import settings (normal maps, linear masks, HDRI cubemaps)
///  - one URP/Lit material per model material with base, normal and metallic-smoothness maps
///    (smoothness = 1 - roughness, packed into the alpha channel as URP expects)
///  - foliage gets alpha clipping and two-sided rendering
/// CLI: -executeMethod PolyHavenImporter.PrepareAll
/// </summary>
public static class PolyHavenImporter
{
    public const string Root = "Assets/ThirdParty/PolyHaven";
    public const string MaterialFolder = Root + "/Materials";
    public const string PackedFolder = Root + "/Packed";

    [MenuItem("Focus Craft/Prepare Poly Haven Assets")]
    public static void PrepareAll()
    {
        BuilderUtil.EnsureFolder(MaterialFolder);
        BuilderUtil.EnsureFolder(PackedFolder);
        ConfigureTextures();
        ConfigureModels();
        BuildModelMaterials();
        AssetDatabase.SaveAssets();
        Debug.Log("[FocusCraft] Poly Haven assets prepared.");
    }

    // ------------------------------------------------------------------
    //  Textures
    // ------------------------------------------------------------------

    static bool IsNormal(string path) => Path.GetFileName(path).Contains("_nor_gl");
    static bool IsMask(string path)
    {
        string f = Path.GetFileName(path);
        return f.Contains("_rough") || f.Contains("_metal") || f.Contains("_ao_") || f.Contains("_arm_") || f.Contains("_disp");
    }

    static void ConfigureTextures()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(PackedFolder)) continue;
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                bool hdri = path.Contains("/HDRI/");
                if (hdri)
                {
                    imp.textureShape = TextureImporterShape.TextureCube;
                    imp.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                    imp.maxTextureSize = 2048;
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                }
                else if (IsNormal(path))
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.maxTextureSize = 2048;
                }
                else if (IsMask(path))
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = false;
                    imp.isReadable = true;
                    imp.maxTextureSize = 2048;
                }
                else
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.maxTextureSize = 2048;
                    imp.alphaIsTransparency = imp.DoesSourceTextureHaveAlpha();
                }
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
    }

    // ------------------------------------------------------------------
    //  Models
    // ------------------------------------------------------------------

    public static IEnumerable<string> ModelPaths()
    {
        return AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models" }).Select(AssetDatabase.GUIDToAssetPath);
    }

    static void ConfigureModels()
    {
        foreach (string path in ModelPaths())
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.generateSecondaryUV = true;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.SaveAndReimport();
        }
    }

    static void BuildModelMaterials()
    {
        foreach (string path in ModelPaths())
        {
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            string[] textures = AssetDatabase.FindAssets("t:Texture", new[] { folder + "/textures" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);

            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is Material embedded)) continue;
                Texture baseTex = embedded.HasProperty("_BaseMap") ? embedded.GetTexture("_BaseMap") : null;
                string prefix = baseTex != null ? Prefix(AssetDatabase.GetAssetPath(baseTex)) : GuessPrefix(textures, embedded.name);
                Material mat = MakeMaterial(embedded.name, prefix, textures, embedded);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), mat);
            }
            imp.SaveAndReimport();
        }
    }

    // "folder/textures/chess_set_board_diff_1k.jpg" -> "chess_set_board"
    static string Prefix(string texturePath)
    {
        string f = Path.GetFileNameWithoutExtension(texturePath);
        int i = f.IndexOf("_diff");
        return i > 0 ? f.Substring(0, i) : f;
    }

    static string GuessPrefix(string[] textures, string materialName)
    {
        string diff = textures.FirstOrDefault(t => t.Contains("_diff") && Path.GetFileName(t).ToLower().Contains(materialName.ToLower()))
                      ?? textures.FirstOrDefault(t => t.Contains("_diff"));
        return diff != null ? Prefix(diff) : null;
    }

    static string Find(string[] textures, string prefix, string map)
    {
        if (prefix == null) return null;
        return textures.FirstOrDefault(t => Path.GetFileName(t).StartsWith(prefix + "_" + map));
    }

    static Material MakeMaterial(string name, string prefix, string[] textures, Material embedded)
    {
        string safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
        string matPath = $"{MaterialFolder}/{safe}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", Color.white);

        string diff = Find(textures, prefix, "diff");
        string nor = Find(textures, prefix, "nor_gl");
        string rough = Find(textures, prefix, "rough");
        string metal = Find(textures, prefix, "metal");
        string arm = Find(textures, prefix, "arm");

        if (diff != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
        else if (embedded.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", embedded.GetColor("_BaseColor"));

        if (nor != null)
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
        }

        Texture2D packed = PackMetallicSmoothness(prefix, rough, metal, arm);
        if (packed != null)
        {
            mat.SetTexture("_MetallicGlossMap", packed);
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_Metallic", 1f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetFloat("_Metallic", 0f);
        }

        // Foliage, frames with holes etc.: alpha-tested and visible from both sides
        string lower = (prefix ?? name).ToLower();
        bool foliage = lower.Contains("plant") || lower.Contains("shrub") || lower.Contains("fern") || lower.Contains("leaf") || lower.Contains("leaves");
        bool alpha = foliage && diff != null && ((TextureImporter)AssetImporter.GetAtPath(diff)).DoesSourceTextureHaveAlpha();
        if (!alpha)
        {
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 2f);
            mat.renderQueue = -1;
        }
        if (alpha)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// URP "metallic" workflow wants R = metallic, A = smoothness.  smoothness = 1 - roughness.
    /// The "arm" map packs AO (R), roughness (G), metallic (B).
    /// </summary>
    public static Texture2D PackMetallicSmoothness(string prefix, string roughPath, string metalPath, string armPath)
    {
        if (prefix == null || (roughPath == null && armPath == null)) return null;
        string outPath = $"{PackedFolder}/{prefix}_ms.png";
        if (File.Exists(outPath)) return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);

        Texture2D rough = roughPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath) : null;
        Texture2D metal = metalPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(metalPath) : null;
        Texture2D arm = armPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(armPath) : null;
        Texture2D size = rough != null ? rough : arm;
        int w = size.width, h = size.height;

        Color[] r = rough != null ? Readable(rough, w, h) : null;
        Color[] m = metal != null ? Readable(metal, w, h) : null;
        Color[] a = arm != null ? Readable(arm, w, h) : null;
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            float roughness = r != null ? r[i].r : a[i].g;
            float metallic = m != null ? m[i].r : a != null ? a[i].b : 0f;
            px[i] = new Color(metallic, 0f, 0f, 1f - roughness);
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
        tex.SetPixels(px);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(outPath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
        imp.sRGBTexture = false;
        imp.alphaIsTransparency = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    // Reads a texture's pixels at a given size (works for any import format)
    static Color[] Readable(Texture2D src, int w, int h)
    {
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        Graphics.Blit(src, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        Color[] px = tex.GetPixels();
        Object.DestroyImmediate(tex);
        return px;
    }

    // ------------------------------------------------------------------
    //  Probe: logs every model's size and renders a front view, so placement can be planned
    // ------------------------------------------------------------------

    [MenuItem("Focus Craft/Probe Poly Haven Models")]
    public static void ProbeModels()
    {
        Directory.CreateDirectory("Captures/probe");
        var report = new StringBuilder();
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects);
        Camera cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.8f, 0.82f, 0.86f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.6f);

        foreach (string path in ModelPaths())
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject go = Object.Instantiate(prefab);
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            int tris = go.GetComponentsInChildren<MeshFilter>().Count(); int skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>().Length; string mats = string.Join(",", renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + (m.IsKeywordEnabled("_ALPHATEST_ON") ? "(clip)" : "")).Distinct());
            report.AppendLine($"{prefab.name}\tsize={b.size}\tcenter={b.center}\tminY={b.min.y:0.00}\ttris={tris}\tchildren={go.transform.childCount}\trootRot={go.transform.rotation.eulerAngles}");

            float radius = b.extents.magnitude;
            cam.transform.position = b.center + new Vector3(0f, radius * 0.35f, -radius * 2.4f);
            cam.transform.LookAt(b.center);
            var rt = new RenderTexture(320, 320, 24);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(320, 320, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 320, 320), 0, 0);
            File.WriteAllBytes($"Captures/probe/{prefab.name}.png", tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
        File.WriteAllText("Captures/probe/report.txt", report.ToString());
        Debug.Log("[FocusCraft] Probe written.");
    }
}

public static class PolyHavenHierarchyDump
{
    public static void Dump()
    {
        var sb = new System.Text.StringBuilder();
        foreach (string name in new[] { "wall_clock", "ceiling_fan", "potted_plant_02", "potted_plant_04", "metal_office_desk", "classic_laptop", "modern_ceiling_lamp_01", "fern_02", "chess_set", "television_02", "Television_01", "throw_pillows_01", "sofa_02", "street_lamp_01" })
        {
            string path = System.Linq.Enumerable.First(PolyHavenImporter.ModelPaths(), p => System.IO.Path.GetFileName(p).StartsWith(name + "_1k"));
            var go = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
            sb.AppendLine("== " + name);
            Walk(go.transform, 0, sb);
        }
        System.IO.File.WriteAllText("Captures/probe/hierarchy.txt", sb.ToString());
    }

    static void Walk(UnityEngine.Transform t, int depth, System.Text.StringBuilder sb)
    {
        var r = t.GetComponent<UnityEngine.Renderer>();
        sb.AppendLine(new string(' ', depth * 2) + t.name + "  pos=" + t.localPosition + " rot=" + t.localEulerAngles + " scale=" + t.localScale + (r != null ? "  [" + r.bounds.size + "]" : ""));
        foreach (UnityEngine.Transform c in t) Walk(c, depth + 1, sb);
    }
}
