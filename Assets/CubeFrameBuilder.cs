using System.Collections.Generic;
using UnityEngine;

/// Builds an extruded "Q" frame panel and a cube (three separated faces) entirely from code.
/// Add to an empty GameObject. Works in edit mode (right-click component > Rebuild) and play mode.
[ExecuteAlways]
public class CubeFrameBuilder : MonoBehaviour
{
    [Header("Size")]
    public float frameSize = 2f;       // outer width/height of the frame
    public float depth = 0.15f;        // extrusion thickness
    [Range(0f, 0.3f)] public float faceGap = 0.08f; // gap between cube faces

    [Header("Look")]
    public Material frameMaterial;
    public Material cubeMaterial;

    [Header("Animation")]
    public float spinSpeed = 30f;      // degrees/sec around Y (play mode only)

    Transform cubeRoot;

    // ---------------------------------------------------------------
    // Frame outline (from your screenshot), grid 0..10, y up, CCW.
    // The diagonal slit connects the hole to the outside, so this is
    // one simple polygon (no hole handling needed).
    // ---------------------------------------------------------------
    static readonly Vector2[] FramePoly =
    {
        new Vector2(0f, 0f),
        new Vector2(9f, 0f),
        new Vector2(6.5f, 2.5f),
        new Vector2(2.5f, 2.5f),
        new Vector2(2.5f, 7.5f),
        new Vector2(7.5f, 7.5f),
        new Vector2(7.5f, 3.5f),
        new Vector2(10f, 1f),
        new Vector2(10f, 10f),
        new Vector2(0f, 10f),
    };

    // Cube faces as rhombi on a unit hexagon (isometric view). Replace/trace these
    // points to match the exact Unity-logo cutouts; any simple polygon works.
    static readonly Vector2[][] CubeFaces =
    {
        // top
        new[] { new Vector2(0f, 1f), new Vector2(-0.866f, 0.5f), new Vector2(0f, 0f), new Vector2(0.866f, 0.5f) },
        // left
        new[] { new Vector2(-0.866f, 0.5f), new Vector2(-0.866f, -0.5f), new Vector2(0f, -1f), new Vector2(0f, 0f) },
        // right
        new[] { new Vector2(0f, 0f), new Vector2(0f, -1f), new Vector2(0.866f, -0.5f), new Vector2(0.866f, 0.5f) },
    };

    void OnEnable() => Rebuild();

    [ContextMenu("Rebuild")]
    public void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }

        // Frame: normalise 0..10 grid to frameSize, centred on origin
        float k = frameSize / 10f;
        var framePts = new Vector2[FramePoly.Length];
        for (int i = 0; i < framePts.Length; i++)
            framePts[i] = (FramePoly[i] - new Vector2(5f, 5f)) * k;
        MakePiece("Frame", Extrude(framePts, depth), frameMaterial, transform);

        // Cube: sized to sit inside the 5x5 hole (about 80% of it)
        float R = 0.231f * frameSize;
        cubeRoot = new GameObject("Cube").transform;
        cubeRoot.SetParent(transform, false);

        for (int f = 0; f < CubeFaces.Length; f++)
        {
            Vector2[] face = CubeFaces[f];
            Vector2 centroid = Vector2.zero;
            foreach (var p in face) centroid += p;
            centroid /= face.Length;

            var pts = new Vector2[face.Length];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = (centroid + (face[i] - centroid) * (1f - faceGap)) * R;

            MakePiece("Face" + f, ExtrudeKeepOrigin(pts, depth), cubeMaterial, cubeRoot);
        }
    }

    void Update()
    {
        if (Application.isPlaying && cubeRoot != null)
            cubeRoot.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
    }

    // ---------------------------------------------------------------
    // Mesh helpers
    // ---------------------------------------------------------------
    static void MakePiece(string name, Mesh mesh, Material mat, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat != null ? mat : DefaultMaterial();
    }

    static Material DefaultMaterial()
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        return new Material(sh);
    }

    /// Extrude and centre the polygon on its bounding box (used for the frame).
    static Mesh Extrude(Vector2[] pts, float depth)
    {
        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        Vector2 c = (min + max) * 0.5f;
        var shifted = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) shifted[i] = pts[i] - c;
        return ExtrudeKeepOrigin(shifted, depth);
    }

    /// Extrude without re-centring (keeps faces positioned relative to each other).
    static Mesh ExtrudeKeepOrigin(Vector2[] pts, float depth)
    {
        if (SignedArea(pts) < 0f) System.Array.Reverse(pts); // ensure CCW

        int n = pts.Length;
        float z0 = -depth * 0.5f, z1 = depth * 0.5f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        List<int> cap = Triangulate(pts);

        // Front cap (faces -Z, toward a camera looking down +Z): reversed winding
        int baseF = verts.Count;
        for (int i = 0; i < n; i++) { verts.Add(new Vector3(pts[i].x, pts[i].y, z0)); uvs.Add(pts[i]); }
        for (int t = 0; t < cap.Count; t += 3)
        {
            tris.Add(baseF + cap[t]);
            tris.Add(baseF + cap[t + 2]);
            tris.Add(baseF + cap[t + 1]);
        }

        // Back cap (faces +Z)
        int baseB = verts.Count;
        for (int i = 0; i < n; i++) { verts.Add(new Vector3(pts[i].x, pts[i].y, z1)); uvs.Add(pts[i]); }
        for (int t = 0; t < cap.Count; t += 3)
        {
            tris.Add(baseB + cap[t]);
            tris.Add(baseB + cap[t + 1]);
            tris.Add(baseB + cap[t + 2]);
        }

        // Side walls: own vertices per edge so shading stays flat
        for (int i = 0; i < n; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % n];
            int s = verts.Count;
            verts.Add(new Vector3(a.x, a.y, z0));
            verts.Add(new Vector3(b.x, b.y, z0));
            verts.Add(new Vector3(b.x, b.y, z1));
            verts.Add(new Vector3(a.x, a.y, z1));
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }

        var mesh = new Mesh { name = "Extruded" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------------------------------------------------------
    // Ear-clipping triangulation for simple (possibly concave) CCW polygons
    // ---------------------------------------------------------------
    static List<int> Triangulate(Vector2[] p)
    {
        var result = new List<int>();
        var V = new List<int>();
        for (int i = 0; i < p.Length; i++) V.Add(i);

        int guard = 0;
        while (V.Count > 3 && guard++ < 10000)
        {
            bool clipped = false;
            for (int i = 0; i < V.Count; i++)
            {
                int a = V[(i + V.Count - 1) % V.Count];
                int b = V[i];
                int c = V[(i + 1) % V.Count];

                if (Cross(p[b] - p[a], p[c] - p[b]) <= 1e-6f) continue; // reflex or degenerate

                bool ear = true;
                foreach (int v in V)
                {
                    if (v == a || v == b || v == c) continue;
                    if (PointInTriangle(p[v], p[a], p[b], p[c])) { ear = false; break; }
                }
                if (!ear) continue;

                result.Add(a); result.Add(b); result.Add(c);
                V.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break; // malformed polygon
        }
        if (V.Count == 3) { result.Add(V[0]); result.Add(V[1]); result.Add(V[2]); }
        return result;
    }

    static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

    static float SignedArea(Vector2[] p)
    {
        float a = 0f;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 u = p[i], v = p[(i + 1) % p.Length];
            a += u.x * v.y - v.x * u.y;
        }
        return a * 0.5f;
    }

    static bool PointInTriangle(Vector2 pt, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(b - a, pt - a);
        float d2 = Cross(c - b, pt - b);
        float d3 = Cross(a - c, pt - c);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }
}