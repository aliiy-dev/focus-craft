using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Builds the shared metro environment for the desktop and phone runners.</summary>
public sealed class MetroScenery : System.IDisposable
{
    enum Paint { Track, Stone, Cream, Teal, Coral, Blue, Gold, Glass, Steel, Leaf, Mint, Light }
    static readonly string[] Colors = {
        "344F65", "7695A4", "FFF0C7", "169E9A", "F06952", "526BB5",
        "FFC04F", "244765", "B1D3DA", "3E9461", "80CA69", "D3FFFF"
    };
    static readonly Paint[] Facades = { Paint.Coral, Paint.Gold, Paint.Teal, Paint.Blue, Paint.Cream };
    readonly Material[] materials;
    readonly List<Mesh> meshes = new List<Mesh>();
    readonly GameObject[] trains = new GameObject[3];
    readonly Transform owner;
    readonly Mesh cube;
    readonly Mesh sphere;

    public MetroScenery(Transform owner)
    {
        this.owner = owner;
        cube = PrimitiveMesh(PrimitiveType.Cube);
        sphere = PrimitiveMesh(PrimitiveType.Sphere);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        materials = new Material[Colors.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            ColorUtility.TryParseHtmlString("#" + Colors[i], out Color color);
            Material material = new Material(shader) { name = "Metro " + (Paint)i };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", i == (int)Paint.Glass ? 0.72f : 0.22f);
            if (i == (int)Paint.Light || i == (int)Paint.Gold)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color.linear * (i == (int)Paint.Light ? 1.35f : 0.25f));
            }
            materials[i] = material;
        }

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color32(174, 214, 255, 255);
        RenderSettings.ambientEquatorColor = new Color32(174, 182, 206, 255);
        RenderSettings.ambientGroundColor = new Color32(103, 121, 145, 255);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color32(146, 208, 239, 255);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 142f;
        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = RenderSettings.fogColor;
        }
        Light sun = RenderSettings.sun;
        if (sun != null)
        {
            sun.color = new Color32(255, 228, 184, 255);
            sun.intensity = 1.55f;
            sun.shadowStrength = 0.7f;
            sun.transform.rotation = Quaternion.Euler(42f, -36f, 0f);
        }
    }

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        primitive.SetActive(false);
        Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(primitive);
        return mesh;
    }

    public void BuildSegment(Transform segment, float length, int index)
    {
        foreach (Renderer renderer in segment.GetComponentsInChildren<Renderer>())
            renderer.enabled = false;

        var art = new Batch(this);
        float mid = length * 0.5f;
        art.Box(Paint.Track, 0, -0.13f, mid, 8.4f, 0.26f, length);
        for (int lane = -1; lane <= 1; lane++)
        {
            float x = lane * RunnerPlayer.LaneWidth;
            art.Box(Paint.Glass, x, 0.006f, mid, 1.48f, 0.012f, length);
            for (float z = 0.6f; z < length - 0.3f; z += 1.2f)
                art.Box(Paint.Stone, x, 0.023f, z, 1.55f, 0.026f, 0.19f);
            for (int rail = -1; rail <= 1; rail += 2)
                art.Box(Paint.Steel, x + rail * 0.53f, 0.046f, mid, 0.077f, 0.063f, length);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            art.Box(Paint.Stone, side * 6.5f, -0.05f, mid, 5f, 0.5f, length);
            art.Box(Paint.Cream, side * 4.06f, 0.19f, mid, 0.24f, 0.34f, length);
            art.Box(Paint.Gold, side * 4.29f, 0.219f, mid, 0.16f, 0.038f, length);
            art.Box(Paint.Track, side * 8.75f, 0.21f, mid, 0.10f, 0.03f, length);
            for (float z = 0.5f; z < length; z += 1.5f)
                art.Box(Paint.Cream, side * 5.65f, 0.204f, z, 2.1f, 0.014f, 0.035f);

            for (int block = 0; block < 3; block++)
            {
                float width = length / 3f;
                float z = (block + 0.5f) * width;
                int seed = index * 17 + block * 11 + (side + 1) * 7;
                BuildFacade(art, side, z, width - 0.35f, seed);
                if ((block + index + side + 1) % 2 == 0)
                    BuildTree(art, side * 7.25f, z + width * 0.32f);
                else
                    BuildLamp(art, side, z + width * 0.32f);
            }
        }

        if (index % 3 == 1)
            BuildCanopy(art, mid);
        art.Finish(segment, "Metro street", true);
    }

    static void BuildFacade(Batch art, int side, float z, float depth, int seed)
    {
        Paint wall = Facades[seed % Facades.Length];
        Paint accent = Facades[(seed + 2) % Facades.Length];
        float h = 6.8f + seed % 5 * 1.1f;
        float front = side * 8.85f;
        float x = side * 11.85f;
        art.Box(wall, x, h * 0.5f, z, 6f, h, depth);
        art.Box(Paint.Cream, x, h, z, 6.36f, 0.27f, depth + 0.23f);
        art.Box(accent, x, h + 0.3f, z, 6.15f, 0.35f, depth);
        art.Box(Paint.Cream, front, 2.7f, z, 0.31f, 0.19f, depth);
        art.Box(Paint.Glass, front, 1.28f, z, 0.1f, 2.0f, depth * 0.72f);
        art.Box(accent, front - side * 0.33f, 2.52f, z, 0.92f, 0.18f, depth * 0.74f);
        for (int stripe = -3; stripe <= 3; stripe += 2)
            art.Box(Paint.Cream, front - side * 0.36f, 2.62f, z + stripe * depth * 0.093f, 0.94f, 0.04f, depth * 0.09f);
        for (int column = -1; column <= 1; column++)
        {
            float wz = z + column * depth * 0.27f;
            art.Box(Paint.Steel, front - side * 0.07f, 1.24f, wz, 0.07f, 2.03f, 0.09f);
            for (float y = 3.9f; y < h - 0.95f; y += 1.77f)
            {
                art.Box(Paint.Cream, front, y, wz, 0.18f, 1.37f, 1.48f);
                art.Box(Paint.Glass, front - side * 0.10f, y + 0.035f, wz, 0.07f, 1.14f, 1.21f);
                art.Box(Paint.Steel, front - side * 0.15f, y + 0.07f, wz, 0.06f, 0.07f, 1.23f);
                art.Box(accent, front - side * 0.15f, y - 0.68f, wz, 0.35f, 0.12f, 1.55f);
            }
        }
        float tower = 9f + seed % 7 * 1.75f;
        art.Box(seed % 2 == 0 ? Paint.Blue : Paint.Teal, side * 18.6f, tower * 0.5f, z, 5.3f, tower, depth * 0.8f);
        art.Box(Paint.Steel, side * 18.6f, tower + 0.08f, z, 5.45f, 0.18f, depth * 0.82f);
    }

    static void BuildTree(Batch art, float x, float z)
    {
        art.Box(Paint.Cream, x, 0.37f, z, 1.44f, 0.33f, 1.44f);
        art.Box(Paint.Track, x, 1.25f, z, 0.24f, 1.55f, 0.24f);
        art.Round(Paint.Leaf, x, 2.42f, z, 1.64f, 1.65f, 1.62f);
        art.Round(Paint.Mint, x - 0.32f, 2.95f, z + 0.19f, 1.24f, 1.32f, 1.24f);
    }

    static void BuildLamp(Batch art, int side, float z)
    {
        float x = side * 5.06f;
        art.Box(Paint.Glass, x, 1.85f, z, 0.13f, 3.3f, 0.13f);
        art.Box(Paint.Glass, x - side * 0.26f, 3.51f, z, 0.66f, 0.16f, 0.23f);
        art.Box(Paint.Light, x - side * 0.43f, 3.41f, z, 0.33f, 0.07f, 0.23f);
        art.Box(Paint.Teal, x + side * 0.33f, 2.66f, z, 0.62f, 0.88f, 0.075f);
        art.Box(Paint.Gold, x + side * 0.33f, 2.4f, z, 0.62f, 0.08f, 0.085f);
    }

    static void BuildCanopy(Batch art, float z)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            art.Box(Paint.Teal, side * 4.9f, 2.9f, z, 0.52f, 5.8f, 0.72f);
            art.Box(Paint.Cream, side * 4.9f, 0.67f, z, 0.68f, 1.0f, 0.9f);
        }
        art.Box(Paint.Teal, 0, 5.7f, z, 10.5f, 0.77f, 1.38f);
        art.Box(Paint.Cream, 0, 6.1f, z, 10.8f, 0.18f, 1.5f);
        art.Box(Paint.Glass, 0, 5.65f, z - 0.72f, 3.4f, 0.49f, 0.12f);
        for (int i = -4; i <= 4; i++)
            art.Box(Paint.Light, i * 0.34f, 5.65f, z - 0.79f, 0.25f, 0.065f, 0.04f);
    }

    public RunObstacle SpawnTrain(int variant, Vector3 position, Transform parent)
    {
        if (trains[variant] == null) trains[variant] = BuildTrain(variant);
        GameObject train = Object.Instantiate(trains[variant], position, Quaternion.identity, parent);
        train.name = "Metro train";
        train.SetActive(true);
        return train.GetComponent<RunObstacle>();
    }

    GameObject BuildTrain(int variant)
    {
        var template = new GameObject("Metro train template");
        template.SetActive(false);
        template.transform.SetParent(owner, false);
        Paint body = Facades[variant];
        var art = new Batch(this);
        art.Box(Paint.Glass, 0, 0.36f, 0, 1.70f, 0.57f, 6.4f);
        art.Box(body, 0, 1.63f, 0, 1.95f, 2.13f, 6.5f);
        art.Box(Paint.Cream, 0, 2.76f, 0, 1.83f, 0.24f, 6.34f);
        art.Box(Paint.Glass, 0, 2.11f, -3.27f, 1.63f, 0.78f, 0.09f);
        art.Box(Paint.Steel, 0, 2.11f, -3.33f, 0.055f, 0.78f, 0.045f);
        art.Box(Paint.Gold, 0, 1.51f, -3.29f, 1.89f, 0.15f, 0.11f);
        art.Box(Paint.Glass, 0, 0.67f, -3.30f, 1.88f, 0.21f, 0.21f);
        for (int side = -1; side <= 1; side += 2)
        {
            art.Box(Paint.Light, side * 0.65f, 1.18f, -3.31f, 0.32f, 0.22f, 0.15f);
            art.Box(Paint.Gold, side * 0.98f, 1.51f, 0, 0.045f, 0.15f, 6.45f);
            art.Box(Paint.Steel, side * 0.98f, 1.56f, 0, 0.06f, 1.8f, 1.12f);
            art.Box(Paint.Glass, side * 1.03f, 2.05f, 0, 0.05f, 0.63f, 0.82f);
            for (int window = -1; window <= 1; window += 2)
                art.Box(Paint.Glass, side * 0.98f, 2.05f, window * 1.92f, 0.06f, 0.67f, 1.68f);
        }
        Renderer[] renderers = art.Finish(template.transform, "Metro carriage", true);
        template.AddComponent<RunObstacle>().Setup(ObstacleKind.Block, "a metro train", false, renderers);
        return template;
    }

    public void Dispose()
    {
        foreach (Mesh mesh in meshes) Object.Destroy(mesh);
        foreach (Material material in materials) Object.Destroy(material);
    }

    sealed class Batch
    {
        readonly MetroScenery city;
        readonly List<CombineInstance>[] parts = new List<CombineInstance>[Colors.Length];

        public Batch(MetroScenery city) => this.city = city;

        public void Box(Paint paint, float x, float y, float z, float w, float h, float d)
            => Add(city.cube, paint, x, y, z, w, h, d);

        public void Round(Paint paint, float x, float y, float z, float w, float h, float d)
            => Add(city.sphere, paint, x, y, z, w, h, d);

        void Add(Mesh source, Paint paint, float x, float y, float z, float w, float h, float d)
        {
            int index = (int)paint;
            parts[index] ??= new List<CombineInstance>();
            parts[index].Add(new CombineInstance
            {
                mesh = source,
                transform = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.identity, new Vector3(w, h, d))
            });
        }

        public Renderer[] Finish(Transform parent, string name, bool shadows)
        {
            var renderers = new List<Renderer>();
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                var mesh = new Mesh { name = name + " " + (Paint)i };
                mesh.CombineMeshes(parts[i].ToArray());
                city.meshes.Add(mesh);
                var child = new GameObject(mesh.name);
                child.transform.SetParent(parent, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = city.materials[i];
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderers.Add(renderer);
            }
            return renderers.ToArray();
        }
    }
}
