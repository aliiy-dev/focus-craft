using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds box meshes at runtime. Texture coordinates come from world positions divided by the tile size,
///   u = world.a / tile,   v = world.b / tile
/// so neighbouring wall pieces continue the same brick or wood pattern without seams.
/// </summary>
public static class ProcMesh
{
    public static Mesh Box(Vector3 center, Vector3 size, float tile)
    {
        var verts = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var tris = new List<int>(36);
        Vector3 h = size * 0.5f;

        for (int axis = 0; axis < 3; axis++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int ua, va;
                if (axis == 0) { ua = 2; va = 1; }
                else if (axis == 1) { ua = 0; va = 2; }
                else { ua = 0; va = 1; }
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
                        Vector3 w = center + p;
                        uvs.Add(new Vector2(w[ua] / tile, w[va] / tile));
                    }
                }
                AddTri(tris, verts, start, start + 2, start + 1, n);
                AddTri(tris, verts, start + 1, start + 2, start + 3, n);
            }
        }

        var mesh = new Mesh { name = "Box" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    // Front faces in Unity: Cross(b - a, c - a) points outward
    static void AddTri(List<int> tris, List<Vector3> v, int a, int b, int c, Vector3 outward)
    {
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), outward) < 0f)
        {
            int t = b; b = c; c = t;
        }
        tris.Add(a); tris.Add(b); tris.Add(c);
    }

    /// <summary>Creates a child object with a box mesh (and optionally a collider).</summary>
    public static GameObject BoxObject(string name, Transform parent, Vector3 center, Vector3 size, Material material, float tile, bool collider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<MeshFilter>().sharedMesh = Box(center, size, tile);
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (collider) go.AddComponent<BoxCollider>();
        return go;
    }
}
