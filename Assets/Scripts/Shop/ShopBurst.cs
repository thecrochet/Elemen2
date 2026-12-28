using System.Collections.Generic;
using UnityEngine;

// The ring and the sparks around the big ball of the skin shop, when a skin is bought or worn.
// One mesh, made once. ShopBurst.shader moves its pieces: this script only says how far they are.
// ShopSynthesis drives it. Made by GameObject > Elemento > Hub > Skin Shop Buying Animation.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
[DisallowMultipleComponent]
public class ShopBurst : MonoBehaviour
{
    [Tooltip("How many sparks. Read once, when the shop opens for the first time.")]
    [Range(0, 80)] public int SparkCount = 40;
    [Tooltip("Another number = other sparks.")]
    public int Seed = 7;
    [Tooltip("Each spark takes one of these colours. Brighter than 1 = it glows.")]
    [ColorUsage(false, true)] public Color[] SparkColors =
    {
        new Color(1.9f, 1.35f, 0.5f), new Color(0.45f, 1.5f, 1.9f), new Color(1.9f, 0.6f, 1.7f), new Color(1.6f, 1.6f, 1.6f)
    };

    private const int RingSteps = 96;

    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int RingId = Shader.PropertyToID("_Ring");
    private static readonly int SparksId = Shader.PropertyToID("_Sparks");
    private static readonly int FloorId = Shader.PropertyToID("_Floor");

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _block;
    private Mesh _mesh;

    public void Prepare()
    {
        if (_mesh != null) return;
        _renderer = GetComponent<MeshRenderer>();
        _renderer.enabled = false;
        _block = new MaterialPropertyBlock();
        _mesh = Make();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    // ring and sparks: 0 = the start, 1 = gone. radius = the ball, in the world. onFloor = the ring lies flat under the ball
    public void Show(float ring, float sparks, float radius, bool onFloor, int sortingOrder)
    {
        Prepare();
        _renderer.enabled = true;
        _renderer.sortingOrder = sortingOrder;
        _block.SetFloat(RingId, ring);
        _block.SetFloat(SparksId, sparks);
        _block.SetFloat(RadiusId, radius);
        Vector3 floor = transform.position - new Vector3(0f, radius, 0f);
        _block.SetVector(FloorId, new Vector4(floor.x, floor.y, floor.z, onFloor ? 1f : 0f));
        _renderer.SetPropertyBlock(_block);
    }

    public void Hide()
    {
        if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
    }

    // x = 0 inside, 1 outside. y = the two sides. z = 0 ring, 1 spark (see the shader)
    private Mesh Make()
    {
        List<Vector3> points = new List<Vector3>();
        List<Vector4> pieces = new List<Vector4>();
        List<Vector4> colours = new List<Vector4>();
        List<int> triangles = new List<int>();

        for (int i = 0; i <= RingSteps; i++)
        {
            Vector4 piece = new Vector4(Mathf.PI * 2f * i / RingSteps, 0f, 0f, 0f);
            points.Add(new Vector3(0f, 0f, 0f));
            points.Add(new Vector3(1f, 0f, 0f));
            for (int side = 0; side < 2; side++)
            {
                pieces.Add(piece);
                colours.Add(Vector4.one);
            }
            if (i < RingSteps) AddSquare(triangles, i * 2);
        }

        // spread all around, never quite regular
        System.Random random = new System.Random(Seed);
        for (int i = 0; i < SparkCount; i++)
        {
            float angle = Mathf.PI * 2f * (i + 0.7f * (float)random.NextDouble()) / SparkCount;
            float big = (float)random.NextDouble();
            Vector4 piece = new Vector4(angle, Mathf.Lerp(0.35f, 1f, (float)random.NextDouble()), Mathf.PI * 2f * big, Mathf.Lerp(0.6f, 1.5f, (float)random.NextDouble()));
            Color colour = SparkColors != null && SparkColors.Length > 0 ? SparkColors[i % SparkColors.Length] : Color.white;

            int first = points.Count;
            for (int corner = 0; corner < 4; corner++)
            {
                points.Add(new Vector3(corner / 2, corner % 2 * 2 - 1, 1f));
                pieces.Add(piece);
                colours.Add(colour);
            }
            AddSquare(triangles, first);
        }

        Mesh mesh = new Mesh { name = "Shop_Burst" };
        mesh.SetVertices(points);
        mesh.SetUVs(0, pieces);
        mesh.SetUVs(1, colours);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20f);   // the shader moves the points: never culled too early
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static void AddSquare(List<int> triangles, int v)
    {
        triangles.Add(v);     triangles.Add(v + 2); triangles.Add(v + 1);
        triangles.Add(v + 1); triangles.Add(v + 2); triangles.Add(v + 3);
    }
}
