using System.Collections.Generic;
using UnityEngine;

// A smoother copy of Unity's sphere, for the two very big balls of the skin shop.
// Every triangle is cut in 4 and the new points are pushed out onto the sphere. The old points stay where they are,
// with their UVs, so a skin looks the same: only the straight edges of the outline go.
public static class ShopSphere
{
    private const float Radius = 0.5f;   // like Unity's sphere

    // times: 1 = 4 x the triangles, 2 = 16 x. The caller destroys the mesh
    public static Mesh Smooth(Mesh source, int times)
    {
        List<Vector3> points = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<Vector4> tangents = new List<Vector4>();
        source.GetVertices(points);
        source.GetUVs(0, uvs);
        source.GetTangents(tangents);
        int[] triangles = source.triangles;

        for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized * Radius;

        for (int turn = 0; turn < times; turn++)
        {
            // one new point per side, shared by the two triangles that touch it.
            // On the UV seam the points are double, so their middles are double too: the seam stays
            Dictionary<long, int> middles = new Dictionary<long, int>();
            int[] cut = new int[triangles.Length * 4];
            int n = 0;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                int ab = Middle(a, b, middles, points, uvs, tangents);
                int bc = Middle(b, c, middles, points, uvs, tangents);
                int ca = Middle(c, a, middles, points, uvs, tangents);

                cut[n++] = a;  cut[n++] = ab; cut[n++] = ca;
                cut[n++] = ab; cut[n++] = b;  cut[n++] = bc;
                cut[n++] = ca; cut[n++] = bc; cut[n++] = c;
                cut[n++] = ab; cut[n++] = bc; cut[n++] = ca;
            }
            triangles = cut;
        }

        Vector3[] normals = new Vector3[points.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = points[i].normalized;

        Mesh mesh = new Mesh { name = "Shop_Sphere" };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static int Middle(int a, int b, Dictionary<long, int> middles, List<Vector3> points, List<Vector2> uvs, List<Vector4> tangents)
    {
        long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        if (middles.TryGetValue(key, out int index)) return index;

        index = points.Count;
        points.Add((points[a] + points[b]).normalized * Radius);
        uvs.Add((uvs[a] + uvs[b]) * 0.5f);

        Vector3 tangent = ((Vector3)tangents[a] + (Vector3)tangents[b]).normalized;
        tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, tangents[a].w));

        middles.Add(key, index);
        return index;
    }
}
