#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Small procedural-mesh toolkit for the briefing room (lamp shades, columns, pedestals,
/// cushions, rings...). Shapes are "lathed": a 2D profile (radius, height) spun around the
/// Y axis. Meshes are saved as assets under Assets/_Team12/Meshes so the scene keeps them;
/// rebuilding overwrites the same asset, so references stay valid.
/// </summary>
public static class Team12MeshKit
{
    const string MeshDir = "Assets/_Team12/Meshes";

    /// <summary>
    /// Surface of revolution. Profile points are (radius, y), listed so the surface's outside
    /// is on the right when walking along the profile (bottom -> top for an outer wall).
    /// Corners sharper than ~35 degrees stay crisp; gentler ones are smoothed.
    /// </summary>
    public static Mesh Lathe(string name, IList<Vector2> profile, int segments = 48)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int n = profile.Count;
        var segN = new Vector2[n - 1];
        float total = 0f;
        for (int i = 0; i < n - 1; i++)
        {
            Vector2 d = profile[i + 1] - profile[i];
            total += d.magnitude;
            segN[i] = d.sqrMagnitude > 1e-12f ? new Vector2(d.y, -d.x).normalized : Vector2.up;
        }
        if (total <= 0f) total = 1f;

        float run = 0f;
        for (int s = 0; s < n - 1; s++)
        {
            Vector2 a = profile[s], b = profile[s + 1];
            float len = (b - a).magnitude;
            if (len < 1e-6f) continue;
            Vector2 na = SmoothNormal(segN, s, s - 1);
            Vector2 nb = SmoothNormal(segN, s, s + 1);
            float va = run / total, vb = (run + len) / total;
            run += len;

            int start = verts.Count;
            for (int j = 0; j <= segments; j++)
            {
                float u = (float)j / segments;
                float th = u * Mathf.PI * 2f;
                float c = Mathf.Cos(th), sn = Mathf.Sin(th);
                verts.Add(new Vector3(a.x * c, a.y, a.x * sn)); norms.Add(new Vector3(na.x * c, na.y, na.x * sn).normalized); uvs.Add(new Vector2(u, va));
                verts.Add(new Vector3(b.x * c, b.y, b.x * sn)); norms.Add(new Vector3(nb.x * c, nb.y, nb.x * sn).normalized); uvs.Add(new Vector2(u, vb));
            }
            for (int j = 0; j < segments; j++)
            {
                int a0 = start + j * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                tris.Add(a0); tris.Add(b0); tris.Add(a1);
                tris.Add(a1); tris.Add(b0); tris.Add(b1);
            }
        }
        return Save(name, verts, norms, uvs, tris);
    }

    static Vector2 SmoothNormal(Vector2[] segN, int self, int other)
    {
        if (other < 0 || other >= segN.Length) return segN[self];
        return Vector2.Angle(segN[self], segN[other]) < 35f ? (segN[self] + segN[other]).normalized : segN[self];
    }

    /// <summary>Ring (donut): major radius R, tube radius r.</summary>
    public static Mesh Torus(string name, float R, float r, int segments = 64, int sides = 16)
    {
        var p = new List<Vector2>();
        for (int i = 0; i <= sides; i++)
        {
            float a = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / sides;
            p.Add(new Vector2(R + r * Mathf.Cos(a), r * Mathf.Sin(a)));
        }
        return Lathe(name, p, segments);
    }

    /// <summary>Profile helper: a quarter circle from angle a0 to a1 (degrees) around (cx, cy).</summary>
    public static void Arc(List<Vector2> p, float cx, float cy, float radius, float a0, float a1, int steps = 8)
    {
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(a0, a1, (float)i / steps) * Mathf.Deg2Rad;
            p.Add(new Vector2(cx + radius * Mathf.Cos(a), cy + radius * Mathf.Sin(a)));
        }
    }

    static Mesh Save(string name, List<Vector3> v, List<Vector3> nrm, List<Vector2> uv, List<int> t)
    {
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/_Team12", "Meshes");
        string path = $"{MeshDir}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(v);
        mesh.SetNormals(nrm);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>Puts a saved mesh in the scene.</summary>
    public static GameObject Place(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, float scale,
                                   Quaternion? rot = null, bool collider = false)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = Vector3.one * scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }
}
#endif
