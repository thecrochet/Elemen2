using UnityEngine;

// HubAurora: slow curtains of light in the sky around the hub. This script builds the curtains once (one mesh, one draw)
// and tells the shader how bright they are: very dim at the start, brighter with each opened world.
// The movement, the colors and the breathing with the music are in the material (Elemento/Hub/HubAurora).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
[DisallowMultipleComponent]
public class HubAurora : MonoBehaviour
{
    [Range(1, 12)] public int Curtains = 7;
    [Tooltip("Distance from the middle of the hub: between X and Y.")]
    public Vector2 Distance = new Vector2(230f, 350f);
    [Tooltip("Height of the lower edge: between X and Y.")]
    public Vector2 Bottom = new Vector2(20f, 70f);
    [Tooltip("Height of a curtain: between X and Y.")]
    public Vector2 Height = new Vector2(90f, 170f);
    [Tooltip("How much of the circle one curtain covers, in degrees: between X and Y.")]
    public Vector2 Arc = new Vector2(55f, 110f);
    [Tooltip("Another number = another sky.")]
    public int Seed = 87;

    [Header("Light (0 to 1)")]
    [Tooltip("No world opened.")]
    [Range(0f, 1f)] public float DimLight = 0.12f;
    [Tooltip("All the worlds opened.")]
    [Range(0f, 1f)] public float AliveLight = 1f;

    private const int Steps = 64;    // columns per curtain
    private static readonly int LightId = Shader.PropertyToID("_Light");

    private Mesh _mesh;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _block;
    private float _sent = -1f;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _block = new MaterialPropertyBlock();
        _mesh = BuildMesh();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    private void OnDestroy()
    {
        Destroy(_mesh);
    }

    private void LateUpdate()
    {
        float alive = HubLightDirector.Instance != null ? HubLightDirector.Instance.Alive : 0f;
        float light = Mathf.Lerp(DimLight, AliveLight, alive);
        if (HubLightDirector.Instance != null) light *= HubLightDirector.Instance.SkyLight;   // fainter behind the title
        if (Mathf.Approximately(light, _sent)) return;

        _sent = light;
        _block.SetFloat(LightId, light);
        _renderer.SetPropertyBlock(_block);
    }

    private Mesh BuildMesh()
    {
        var random = new System.Random(Seed);
        float Pick(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());

        int perCurtain = (Steps + 1) * 2;
        var vertices = new Vector3[Curtains * perCurtain];
        var uvs = new Vector2[vertices.Length];
        var colors = new Color[vertices.Length];
        var triangles = new int[Curtains * Steps * 6];
        int tri = 0;

        for (int c = 0; c < Curtains; c++)
        {
            // spread all around, so there is always one in view
            float middle = (c + (float)random.NextDouble() * 0.6f) / Curtains * Mathf.PI * 2f;
            float arc = Pick(Arc) * Mathf.Deg2Rad;
            float distance = Pick(Distance);
            float bottom = Pick(Bottom);
            float height = Pick(Height);
            float waves = Mathf.Lerp(2f, 5f, (float)random.NextDouble());
            float seed = (float)random.NextDouble();
            float along = 0f;
            Vector3 last = Vector3.zero;

            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                float angle = middle + (t - 0.5f) * arc;
                float r = distance + Mathf.Sin(t * waves * Mathf.PI * 2f + seed * 10f) * 22f;
                var foot = new Vector3(Mathf.Cos(angle) * r, bottom, Mathf.Sin(angle) * r);
                if (i > 0) along += Vector3.Distance(foot, last);
                last = foot;

                int v = c * perCurtain + i * 2;
                vertices[v] = foot;
                vertices[v + 1] = foot * 1.04f + Vector3.up * height;
                uvs[v] = new Vector2(along, 0f);
                uvs[v + 1] = new Vector2(along, 1f);
                var color = new Color(seed, Mathf.Clamp01(Mathf.Min(t, 1f - t) * 4f), 0f, 1f);   // r = its own number, g = fades at both ends
                colors[v] = colors[v + 1] = color;

                if (i == Steps) continue;
                triangles[tri++] = v; triangles[tri++] = v + 1; triangles[tri++] = v + 2;
                triangles[tri++] = v + 2; triangles[tri++] = v + 1; triangles[tri++] = v + 3;
            }
        }

        var mesh = new Mesh { name = "HubAurora", hideFlags = HideFlags.DontSave };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);   // the shader moves it: never culled by mistake
        return mesh;
    }
}
