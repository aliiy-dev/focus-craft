using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates the stylized meshes used by the game (rounded boxes, low-poly spheres, tori,
/// cylinders, cones) and saves them as assets under Assets/Art/Meshes.
/// </summary>
public static class MeshFactory
{
    public const string Folder = "Assets/Art/Meshes";

    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    public static void ClearCache() => cache.Clear();

    static string Key(string prefix, params float[] values)
    {
        var parts = new List<string> { prefix };
        foreach (float v in values) parts.Add(v.ToString("0.###").Replace('.', 'p').Replace('-', 'm'));
        return string.Join("_", parts);
    }

    static Mesh Save(string key, List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris)
    {
        var mesh = new Mesh { name = key };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        AssetDatabase.CreateAsset(mesh, $"{Folder}/{key}.asset");
        cache[key] = mesh;
        return mesh;
    }

    // Adds a triangle facing the same way as the given normal (Unity front faces: Cross(b-a, c-a) points outward)
    static void Tri(List<int> tris, List<Vector3> v, int a, int b, int c, Vector3 outward)
    {
        Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (Vector3.Dot(n, outward) < 0f)
        {
            int t = b; b = c; c = t;
        }
        tris.Add(a); tris.Add(b); tris.Add(c);
    }

    // ------------------------------------------------------------------
    //  Rounded box (centered on its pivot)
    // ------------------------------------------------------------------

    public static Mesh RoundedBox(Vector3 size, float radius, int segments = 3)
    {
        string key = Key("RBox", size.x, size.y, size.z, radius);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        Vector3 h = size * 0.5f;
        float r = Mathf.Clamp(radius, 0.002f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
        Vector3 inner = h - Vector3.one * r;
        float[][] coords = { Coords(h.x, r, segments), Coords(h.y, r, segments), Coords(h.z, r, segments) };

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int axis = 0; axis < 3; axis++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                float[] cu = coords[ua], cv = coords[va];
                int start = verts.Count;
                for (int j = 0; j < cv.Length; j++)
                {
                    for (int i = 0; i < cu.Length; i++)
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = sign * h[axis];
                        p[ua] = cu[i];
                        p[va] = cv[j];
                        var c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 n = p - c;
                        if (n.sqrMagnitude < 1e-12f)
                        {
                            n = Vector3.zero;
                            n[axis] = sign;
                        }
                        n.Normalize();
                        verts.Add(c + n * r);
                        normals.Add(n);
                        uvs.Add(new Vector2((cu[i] + h[ua]) / size[ua], (cv[j] + h[va]) / size[va]));
                    }
                }
                int w = cu.Length;
                for (int j = 0; j < cv.Length - 1; j++)
                {
                    for (int i = 0; i < w - 1; i++)
                    {
                        int i0 = start + j * w + i, i1 = i0 + 1, i2 = i0 + w, i3 = i2 + 1;
                        Vector3 o0 = normals[i0] + normals[i1] + normals[i2];
                        Vector3 o1 = normals[i1] + normals[i2] + normals[i3];
                        if ((verts[i0] - verts[i1]).sqrMagnitude > 1e-12f && (verts[i0] - verts[i2]).sqrMagnitude > 1e-12f)
                            Tri(tris, verts, i0, i2, i1, o0);
                        if ((verts[i3] - verts[i1]).sqrMagnitude > 1e-12f && (verts[i3] - verts[i2]).sqrMagnitude > 1e-12f)
                            Tri(tris, verts, i1, i2, i3, o1);
                    }
                }
            }
        }
        return Save(key, verts, normals, uvs, tris);
    }

    // Grid coordinates along one axis: denser near the rounded edges
    static float[] Coords(float h, float r, int seg)
    {
        var list = new List<float>();
        for (int k = 0; k <= seg; k++)
        {
            float phi = 45f * (1f - (float)k / seg) * Mathf.Deg2Rad;
            list.Add(-h + r - r * Mathf.Tan(phi));
        }
        for (int k = seg; k >= 0; k--)
        {
            float phi = 45f * (1f - (float)k / seg) * Mathf.Deg2Rad;
            list.Add(h - r + r * Mathf.Tan(phi));
        }
        return list.ToArray();
    }

    // ------------------------------------------------------------------
    //  Cylinder / tapered cylinder (centered, axis = Y)
    // ------------------------------------------------------------------

    public static Mesh Cylinder(float bottomRadius, float topRadius, float height, int sides = 24)
    {
        string key = Key("Cyl", bottomRadius, topRadius, height, sides);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float hh = height * 0.5f;
        float slope = (bottomRadius - topRadius) / height;

        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 n = (dir + Vector3.up * slope).normalized;
            verts.Add(dir * bottomRadius + Vector3.down * hh); normals.Add(n); uvs.Add(new Vector2(i / (float)sides, 0f));
            verts.Add(dir * topRadius + Vector3.up * hh); normals.Add(n); uvs.Add(new Vector2(i / (float)sides, 1f));
        }
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
            Vector3 o = normals[b0] + normals[b1];
            Tri(tris, verts, b0, t0, b1, o);
            Tri(tris, verts, b1, t0, t1, o);
        }
        Cap(verts, normals, uvs, tris, topRadius, hh, Vector3.up, sides);
        Cap(verts, normals, uvs, tris, bottomRadius, -hh, Vector3.down, sides);
        return Save(key, verts, normals, uvs, tris);
    }

    static void Cap(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float radius, float y, Vector3 n, int sides)
    {
        if (radius <= 0.0001f) return;
        int center = verts.Count;
        verts.Add(new Vector3(0f, y, 0f)); normals.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
            normals.Add(n);
            uvs.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
        }
        for (int i = 0; i < sides; i++) Tri(tris, verts, center, center + 1 + i, center + 2 + i, n);
    }

    // ------------------------------------------------------------------
    //  Low-poly cone (base at y = 0, flat shaded)
    // ------------------------------------------------------------------

    public static Mesh Cone(float radius, float height, int sides = 8)
    {
        string key = Key("Cone", radius, height, sides);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 apex = Vector3.up * height;
        for (int i = 0; i < sides; i++)
        {
            float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
            Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
            Vector3 n = Vector3.Cross(p1 - p0, apex - p0).normalized;
            Vector3 outward = (p0 + p1) * 0.5f + Vector3.up * 0.01f;
            if (Vector3.Dot(n, outward) < 0f) n = -n;
            int s = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(apex);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(new Vector2(0.5f, 1f));
            Tri(tris, verts, s, s + 1, s + 2, n);
        }
        Cap(verts, normals, uvs, tris, radius, 0f, Vector3.down, sides);
        return Save(key, verts, normals, uvs, tris);
    }

    // ------------------------------------------------------------------
    //  Torus (ring lying in the XZ plane)
    // ------------------------------------------------------------------

    public static Mesh Torus(float ringRadius, float tubeRadius, int ringSides = 32, int tubeSides = 12)
    {
        string key = Key("Torus", ringRadius, tubeRadius, ringSides, tubeSides);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i <= ringSides; i++)
        {
            float u = i / (float)ringSides * Mathf.PI * 2f;
            var center = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u)) * ringRadius;
            for (int j = 0; j <= tubeSides; j++)
            {
                float v = j / (float)tubeSides * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(u) * Mathf.Cos(v), Mathf.Sin(v), Mathf.Sin(u) * Mathf.Cos(v));
                verts.Add(center + n * tubeRadius);
                normals.Add(n);
                uvs.Add(new Vector2(i / (float)ringSides, j / (float)tubeSides));
            }
        }
        int stride = tubeSides + 1;
        for (int i = 0; i < ringSides; i++)
        {
            for (int j = 0; j < tubeSides; j++)
            {
                int a = i * stride + j, b = a + stride, c = a + 1, d = b + 1;
                Tri(tris, verts, a, b, c, normals[a] + normals[b] + normals[c]);
                Tri(tris, verts, c, b, d, normals[c] + normals[b] + normals[d]);
            }
        }
        return Save(key, verts, normals, uvs, tris);
    }

    // ------------------------------------------------------------------
    //  Low-poly (faceted) sphere for foliage, clouds and rocks
    // ------------------------------------------------------------------

    public static Mesh LowPolySphere(float radius, int subdivisions, float jitter, int seed)
    {
        string key = Key("Ico", radius, subdivisions, jitter, seed);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var pts = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        var faces = new List<int[]>
        {
            new[] {0, 11, 5}, new[] {0, 5, 1}, new[] {0, 1, 7}, new[] {0, 7, 10}, new[] {0, 10, 11},
            new[] {1, 5, 9}, new[] {5, 11, 4}, new[] {11, 10, 2}, new[] {10, 7, 6}, new[] {7, 1, 8},
            new[] {3, 9, 4}, new[] {3, 4, 2}, new[] {3, 2, 6}, new[] {3, 6, 8}, new[] {3, 8, 9},
            new[] {4, 9, 5}, new[] {2, 4, 11}, new[] {6, 2, 10}, new[] {8, 6, 7}, new[] {9, 8, 1},
        };
        for (int i = 0; i < pts.Count; i++) pts[i] = pts[i].normalized;

        for (int s = 0; s < subdivisions; s++)
        {
            var midCache = new Dictionary<long, int>();
            var next = new List<int[]>();
            foreach (int[] f in faces)
            {
                int a = Mid(pts, midCache, f[0], f[1]);
                int b = Mid(pts, midCache, f[1], f[2]);
                int c = Mid(pts, midCache, f[2], f[0]);
                next.Add(new[] { f[0], a, c });
                next.Add(new[] { f[1], b, a });
                next.Add(new[] { f[2], c, b });
                next.Add(new[] { a, b, c });
            }
            faces = next;
        }

        var rng = new System.Random(seed);
        for (int i = 0; i < pts.Count; i++)
            pts[i] = pts[i] * radius * (1f + ((float)rng.NextDouble() - 0.5f) * jitter);

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        foreach (int[] f in faces)
        {
            Vector3 a = pts[f[0]], b = pts[f[1]], c = pts[f[2]];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 centroid = (a + b + c) / 3f;
            if (Vector3.Dot(n, centroid) < 0f) n = -n;
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            Tri(tris, verts, s, s + 1, s + 2, n);
        }
        return Save(key, verts, normals, uvs, tris);
    }


    // ------------------------------------------------------------------
    //  Box with UVs in world units (for walls and floors with real-world texture scale)
    // ------------------------------------------------------------------

    public static Mesh WorldBox(Vector3 size, float metersPerTile)
    {
        string key = Key("WBox", size.x, size.y, size.z, metersPerTile);
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 h = size * 0.5f;
        for (int axis = 0; axis < 3; axis++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                // Walls (vertical faces) use the vertical axis as V so textures stay upright
                if (axis != 1)
                {
                    ua = axis == 0 ? 2 : 0;
                    va = 1;
                }
                var n = Vector3.zero;
                n[axis] = sign;
                int start = verts.Count;
                for (int j = 0; j < 2; j++)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var p = Vector3.zero;
                        p[axis] = sign * h[axis];
                        p[ua] = (i == 0 ? -1 : 1) * h[ua];
                        p[va] = (j == 0 ? -1 : 1) * h[va];
                        verts.Add(p);
                        normals.Add(n);
                        uvs.Add(new Vector2((p[ua] + h[ua]) / metersPerTile, (p[va] + h[va]) / metersPerTile));
                    }
                }
                Tri(tris, verts, start, start + 2, start + 1, n);
                Tri(tris, verts, start + 1, start + 2, start + 3, n);
            }
        }
        return Save(key, verts, normals, uvs, tris);
    }

    static int Mid(List<Vector3> pts, Dictionary<long, int> midCache, int a, int b)
    {
        long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
        if (midCache.TryGetValue(key, out int idx)) return idx;
        pts.Add(((pts[a] + pts[b]) * 0.5f).normalized);
        midCache[key] = pts.Count - 1;
        return pts.Count - 1;
    }
}
