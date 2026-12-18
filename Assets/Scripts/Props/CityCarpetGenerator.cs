using System.Collections.Generic;
using UnityEngine;

// Builds a single merged mesh for the very far procedural machine-city carpet:
// one subdivided circuit-board ground plane plus 1,200-1,800 varied wireframe buildings.
// Designed to be baked in Edit mode (zero runtime generation cost, 1 draw call).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CityCarpetGenerator : MonoBehaviour
{
    [Header("Layout")]
    [Tooltip("Deterministic random seed for building layout and skyline density.")]
    public int Seed = 101;

    [Tooltip("Total width of the city carpet along X (world units).")]
    public float Width = 620f;

    [Tooltip("Total depth of the city carpet along +Z from local Z = 0 (world units).")]
    public float Depth = 340f;

    [Tooltip("Number of procedural buildings merged into the single city mesh.")]
    [Range(200, 2200)]
    public int BuildingCount = 1500;

    [Header("Building Proportions")]
    [Tooltip("Minimum building width/depth footprint (world units).")]
    public float MinFootprint = 2.6f;

    [Tooltip("Maximum building width/depth footprint (world units).")]
    public float MaxFootprint = 10.5f;

    [Tooltip("Minimum building height (world units).")]
    public float MinHeight = 2.5f;

    [Tooltip("Maximum tall spire height (world units).")]
    public float MaxHeight = 26f;

    [Tooltip("Fraction of buildings that become tall landmark spires.")]
    [Range(0.02f, 0.35f)]
    public float TallSpireChance = 0.14f;

    // Generates a new combined Mesh from the current Inspector settings (called in Edit mode / builders).
    public Mesh BuildMesh()
    {
        return CreateCityMesh(Seed, Width, Depth, BuildingCount, MinFootprint, MaxFootprint, MinHeight, MaxHeight, TallSpireChance);
    }

    public static Mesh CreateCityMesh(
        int seed,
        float width,
        float depth,
        int buildingCount,
        float minFootprint,
        float maxFootprint,
        float minHeight,
        float maxHeight,
        float tallSpireChance)
    {
        var rng = new System.Random(seed);
        float NextFloat() => (float)rng.NextDouble();
        float Range(float a, float b) => a + (b - a) * NextFloat();

        int maxVerts = 25 * 17 + buildingCount * 20;
        var verts = new List<Vector3>(maxVerts);
        var normals = new List<Vector3>(maxVerts);
        var uv0 = new List<Vector2>(maxVerts);
        var uv1 = new List<Vector2>(maxVerts);
        var colors = new List<Color>(maxVerts);
        var tris = new List<int>(buildingCount * 30 + 24 * 16 * 6);

        float halfW = width * 0.5f;

        // Smooth edge mask (0 at left/right/front/back borders, 1 across core) so carpet blends into dark void seamlessly
        float EvalEdgeMask(float x, float z)
        {
            float nx = 1f - Mathf.Abs(x) / Mathf.Max(1f, halfW);
            float nzFront = z / Mathf.Max(1f, depth * 0.16f);
            float nzBack = (depth - z) / Mathf.Max(1f, depth * 0.22f);
            float mx = Mathf.Clamp01(nx / 0.18f);
            float mz = Mathf.Clamp01(Mathf.Min(nzFront, nzBack));
            return mx * mz;
        }

        // 1. Subdivided ground circuit plane (Y = 0, Z = 0..depth, X = -halfW..+halfW)
        const int gx = 24;
        const int gz = 16;
        int groundBase = verts.Count;
        for (int iz = 0; iz <= gz; iz++)
        {
            float tz = (float)iz / gz;
            float z = tz * depth;
            for (int ix = 0; ix <= gx; ix++)
            {
                float tx = (float)ix / gx;
                float x = (tx - 0.5f) * width;
                verts.Add(new Vector3(x, 0f, z));
                normals.Add(Vector3.up);
                uv0.Add(new Vector2(tx, tz));
                uv1.Add(new Vector2(width, depth));
                float mask = EvalEdgeMask(x, z);
                colors.Add(new Color(0.5f, 1.0f, mask, 0f));
            }
        }
        int stride = gx + 1;
        for (int iz = 0; iz < gz; iz++)
        {
            for (int ix = 0; ix < gx; ix++)
            {
                int i0 = groundBase + iz * stride + ix;
                int i1 = i0 + 1;
                int i2 = i0 + stride;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }

        // Helper to emit one quad face (clockwise winding for Unity front-face)
        void AddQuad(
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 n, float faceW, float faceH,
            float bHash, float surfType, float edgeMask, float normH)
        {
            int idx = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            uv0.Add(new Vector2(0f, 0f));
            uv0.Add(new Vector2(1f, 0f));
            uv0.Add(new Vector2(1f, 1f));
            uv0.Add(new Vector2(0f, 1f));
            var dims = new Vector2(faceW, faceH);
            uv1.Add(dims); uv1.Add(dims); uv1.Add(dims); uv1.Add(dims);
            var c = new Color(bHash, surfType, edgeMask, normH);
            colors.Add(c); colors.Add(c); colors.Add(c); colors.Add(c);

            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        // 2. Procedural clusters of downtown hubs so skyline has organic dense districts and avenues
        int districtCount = 7;
        var districtX = new float[districtCount];
        var districtZ = new float[districtCount];
        for (int d = 0; d < districtCount; d++)
        {
            districtX[d] = Range(-halfW * 0.72f, halfW * 0.72f);
            districtZ[d] = Range(depth * 0.14f, depth * 0.82f);
        }

        // 3. Emit varied wireframe buildings (4 side walls + roof = 20 verts, 10 tris per building)
        for (int b = 0; b < buildingCount; b++)
        {
            // Keep buildings slightly inset from outer fade edge; bias density slightly toward mid-near Z for crispness
            float tz = Mathf.Pow(NextFloat(), 0.88f);
            float z = Mathf.Lerp(depth * 0.04f, depth * 0.94f, tz);
            float x = Range(-halfW * 0.92f, halfW * 0.92f);

            // Snap loosely to a subtle city-block street grid so avenues read cleanly from afar
            float blockSnap = 3.5f;
            x = Mathf.Round(x / blockSnap) * blockSnap + Range(-0.6f, 0.6f);
            z = Mathf.Round(z / blockSnap) * blockSnap + Range(-0.6f, 0.6f);

            // District height boost
            float boost = 0f;
            for (int d = 0; d < districtCount; d++)
            {
                float dx = (x - districtX[d]) / 55f;
                float dz = (z - districtZ[d]) / 45f;
                float influence = Mathf.Exp(-(dx * dx + dz * dz));
                if (influence > boost) boost = influence;
            }

            bool isSpire = NextFloat() < (tallSpireChance * (0.65f + boost * 1.1f));
            float bw = isSpire ? Range(minFootprint * 0.85f, maxFootprint * 0.65f) : Range(minFootprint, maxFootprint);
            float bd = isSpire ? Range(minFootprint * 0.85f, maxFootprint * 0.65f) : Range(minFootprint, maxFootprint);
            float hBase = isSpire
                ? Range(maxHeight * 0.55f, maxHeight * (0.95f + boost * 0.35f))
                : Range(minHeight, maxHeight * (0.38f + boost * 0.35f));

            // Slightly reduce heights right near front edge so nothing pokes awkwardly into route plane
            float frontTaper = Mathf.Clamp01(z / Mathf.Max(1f, depth * 0.18f));
            float bh = Mathf.Max(minHeight, hBase * Mathf.Lerp(0.45f, 1.0f, frontTaper));

            float hw = bw * 0.5f;
            float hd = bd * 0.5f;
            float bHash = NextFloat();
            float normH = Mathf.Clamp01(bh / Mathf.Max(1f, maxHeight));
            float mask = EvalEdgeMask(x, z);

            Vector3 b00 = new Vector3(x - hw, 0f, z - hd);
            Vector3 b10 = new Vector3(x + hw, 0f, z - hd);
            Vector3 b11 = new Vector3(x + hw, 0f, z + hd);
            Vector3 b01 = new Vector3(x - hw, 0f, z + hd);

            Vector3 t00 = new Vector3(x - hw, bh, z - hd);
            Vector3 t10 = new Vector3(x + hw, bh, z - hd);
            Vector3 t11 = new Vector3(x + hw, bh, z + hd);
            Vector3 t01 = new Vector3(x - hw, bh, z + hd);

            // Front (-Z, facing camera)
            AddQuad(b00, b10, t10, t00, Vector3.back, bw, bh, bHash, 0.0f, mask, normH);
            // Left (-X)
            AddQuad(b01, b00, t00, t01, Vector3.left, bd, bh, bHash, 0.0f, mask, normH);
            // Right (+X)
            AddQuad(b10, b11, t11, t10, Vector3.right, bd, bh, bHash, 0.0f, mask, normH);
            // Back (+Z)
            AddQuad(b11, b01, t01, t11, Vector3.forward, bw, bh, bHash, 0.0f, mask, normH);
            // Roof (+Y)
            AddQuad(t00, t10, t11, t01, Vector3.up, bw, bd, bHash, 0.5f, mask, normH);
        }

        var mesh = new Mesh();
        mesh.name = $"CityCarpet_Seed{seed}";
        if (verts.Count > 65000)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
