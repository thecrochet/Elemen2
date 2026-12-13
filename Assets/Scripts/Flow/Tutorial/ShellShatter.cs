using System.Collections.Generic;
using UnityEngine;

// ShellShatter: the broken shell of the ball, flying off in pieces (a callback to the cube of the intro).
// At the start it cuts a sphere into pieces, once. Then it only writes one number per frame, the "Age":
// the shader (ShellShatter.shader) moves every piece from it. One draw call, no physics, no garbage.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ShellShatter : MonoBehaviour
{
    [Tooltip("How many pieces.")]
    [Range(6, 60)] public int Pieces = 26;

    [Tooltip("Radius of the ball (world units).")]
    public float Radius = 0.52f;

    [Tooltip("Another number = other pieces.")]
    public int Seed = 7;

    private static readonly int AgeId = Shader.PropertyToID("_Age");
    private static readonly int LifeId = Shader.PropertyToID("_Life");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private const int Cuts = 10;            // squares along one side of the cube that becomes the sphere
    private const float EdgeWidth = 0.1f;   // width of the glowing border (the sphere has a radius of 1 here)

    private MeshRenderer _renderer;
    private Material _material;    // our own copy, so the asset never changes
    private Mesh _mesh;
    private float _age;
    private float _life;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _renderer.enabled = false;

        if (_renderer.sharedMaterial == null)
        {
            Debug.LogWarning("ShellShatter: no material, the shell will not be seen.", this);
            enabled = false;
            return;
        }

        _material = _renderer.material;
        _life = _material.GetFloat(LifeId);
        _mesh = BuildMesh();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
        enabled = false;   // nothing to do until Play
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
        if (_mesh != null) Destroy(_mesh);
    }

    public void Play(Vector3 center, Color edgeColor)
    {
        if (_material == null) return;

        transform.position = center;
        _age = 0f;
        _material.SetColor(ColorId, edgeColor);
        _material.SetFloat(AgeId, 0f);
        _renderer.enabled = true;
        enabled = true;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        _material.SetFloat(AgeId, _age);

        if (_age < _life) return;

        _renderer.enabled = false;
        enabled = false;
    }

    // ------------------------------------------------------------------
    // THE MESH (built once, in Awake)
    // ------------------------------------------------------------------
    private Mesh BuildMesh()
    {
        var random = new System.Random(Seed);

        // 1) one point per piece, spread evenly over the sphere, then moved a bit so the pieces are all different
        var middles = new Vector3[Pieces];
        for (int i = 0; i < Pieces; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / Pieces;
            float ring = Mathf.Sqrt(1f - y * y);
            float angle = i * 2.39996f;
            Vector3 p = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
            middles[i] = (p + RandomVector(random) * 0.3f).normalized;
        }

        // 2) a sphere made from a cube. Each triangle is cut with a straight line where two pieces meet, like real glass.
        var corners = new List<Vector3>();
        var owners = new List<int>();    // one per triangle
        Vector3[] sides = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        var shape = new List<Vector3>(12);
        var cut = new List<Vector3>(12);

        foreach (Vector3 side in sides)
        {
            Vector3 u = new Vector3(side.y, side.z, side.x);
            Vector3 v = Vector3.Cross(side, u);

            for (int x = 0; x < Cuts; x++)
            {
                for (int y = 0; y < Cuts; y++)
                {
                    Vector3 a = OnSphere(side, u, v, x, y);
                    Vector3 b = OnSphere(side, u, v, x + 1, y);
                    Vector3 c = OnSphere(side, u, v, x + 1, y + 1);
                    Vector3 d = OnSphere(side, u, v, x, y + 1);
                    AddTriangle(corners, owners, middles, shape, cut, a, b, c);
                    AddTriangle(corners, owners, middles, shape, cut, a, c, d);
                }
            }
        }

        // 3) how close each corner is to the border of its piece: 1 = on the border (it glows)
        var edge = new float[corners.Count];
        for (int i = 0; i < corners.Count; i++)
            edge[i] = 1f - Mathf.Clamp01(ToBorder(corners[i], middles, owners[i / 3]) / EdgeWidth);

        // 4) the numbers the shader needs, on every corner
        var pieceRandom = new float[Pieces];
        var pieceAxis = new Vector3[Pieces];
        for (int i = 0; i < Pieces; i++)
        {
            pieceRandom[i] = (float)random.NextDouble();
            pieceAxis[i] = RandomVector(random).normalized;
        }

        var positions = new List<Vector3>(corners.Count);
        var edges = new List<Vector2>(corners.Count);
        var centers = new List<Vector3>(corners.Count);
        var axes = new List<Vector3>(corners.Count);
        var triangles = new int[corners.Count];

        for (int i = 0; i < corners.Count; i++)
        {
            int owner = owners[i / 3];
            positions.Add(corners[i] * Radius);
            edges.Add(new Vector2(edge[i], pieceRandom[owner]));
            centers.Add(middles[owner] * Radius);
            axes.Add(pieceAxis[owner]);
            triangles[i] = i;
        }

        var mesh = new Mesh { name = "ShellShatter (built)", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(positions);
        mesh.SetUVs(0, edges);
        mesh.SetUVs(1, centers);
        mesh.SetUVs(2, axes);
        mesh.SetTriangles(triangles, 0);

        // the shader moves the pieces far away: a big box, so Unity never hides them too early
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static Vector3 OnSphere(Vector3 side, Vector3 u, Vector3 v, int x, int y)
    {
        return (side + u * (2f * x / Cuts - 1f) + v * (2f * y / Cuts - 1f)).normalized;
    }

    // Gives a triangle to its piece. If several pieces share it, it is cut and each one gets its part.
    private static void AddTriangle(List<Vector3> corners, List<int> owners, Vector3[] middles, List<Vector3> shape, List<Vector3> cut,
        Vector3 a, Vector3 b, Vector3 c)
    {
        for (int piece = 0; piece < middles.Length; piece++)
        {
            shape.Clear();
            shape.Add(a);
            shape.Add(b);
            shape.Add(c);

            for (int other = 0; other < middles.Length && shape.Count > 2; other++)
            {
                if (other == piece) continue;

                // keep only the side that is closer to "piece" than to "other"
                Vector3 toPiece = middles[piece] - middles[other];
                cut.Clear();

                for (int i = 0; i < shape.Count; i++)
                {
                    Vector3 p = shape[i];
                    Vector3 q = shape[(i + 1) % shape.Count];
                    float dp = Vector3.Dot(p, toPiece);
                    float dq = Vector3.Dot(q, toPiece);

                    if (dp >= 0f) cut.Add(p);
                    if ((dp > 0f && dq < 0f) || (dp < 0f && dq > 0f)) cut.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
                }

                shape.Clear();
                shape.AddRange(cut);
            }

            for (int i = 2; i < shape.Count; i++)
            {
                corners.Add(shape[0]);
                corners.Add(shape[i - 1]);
                corners.Add(shape[i]);
                owners.Add(piece);
            }
        }
    }

    // Distance from a point of a piece to the closest line between two pieces
    private static float ToBorder(Vector3 p, Vector3[] middles, int piece)
    {
        float closest = float.MaxValue;
        for (int other = 0; other < middles.Length; other++)
        {
            if (other == piece) continue;
            closest = Mathf.Min(closest, Vector3.Dot(p, (middles[piece] - middles[other]).normalized));
        }
        return closest;
    }

    private static Vector3 RandomVector(System.Random random)
    {
        return new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 2f;
    }
}
