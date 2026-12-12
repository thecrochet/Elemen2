using UnityEngine;

// Blends a prop's rendered colours toward the world fog colour based on its Z depth.
// Uses MaterialPropertyBlock so shared materials stay untouched and zero per-frame allocations occur.
[ExecuteAlways]
public class DepthTint : MonoBehaviour
{
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
    private static readonly int GridColorId = Shader.PropertyToID("_GridColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Palette")]
    [Tooltip("Shared world palette asset supplying the world fog colour.")]
    [SerializeField] private PropWorldPalette Palette;

    [Tooltip("World whose fog colour this prop blends toward.")]
    [SerializeField] private PropWorld World = PropWorld.Fire;

    [Tooltip("Override the palette fog colour with CustomFogColor.")]
    [SerializeField] private bool UseCustomFogColor = false;

    [Tooltip("Manual fog colour when UseCustomFogColor is enabled.")]
    [SerializeField] private Color CustomFogColor = new Color(0.02f, 0.02f, 0.03f, 1f);

    [Header("Depth Range")]
    [Tooltip("Maximum blend toward fog colour at FarZ (0 = disabled, 1 = full fog).")]
    [Range(0f, 1f)]
    [SerializeField] private float Strength = 0.65f;

    [Tooltip("World Z where tinting begins (0% tint at or in front of NearZ).")]
    [SerializeField] private float NearZ = 6f;

    [Tooltip("World Z where tinting reaches full Strength.")]
    [SerializeField] private float FarZ = 48f;

    [Tooltip("Optional explicit renderer list. When empty, all child renderers are cached in Awake.")]
    [SerializeField] private Renderer[] Renderers;

    private MaterialPropertyBlock _mpb;
    private bool[] _hasEdgeColor;
    private bool[] _hasFillColor;
    private bool[] _hasGridColor;
    private bool[] _hasColor;
    private Color[] _baseEdgeColor;
    private Color[] _baseFillColor;
    private Color[] _baseGridColor;
    private Color[] _baseColor;
    private float _lastAppliedZ = float.NaN;

    private void Awake()
    {
        CacheRenderers();
        ApplyTint();
    }

    private void OnEnable()
    {
        if (_mpb == null || _baseEdgeColor == null)
            CacheRenderers();
        ApplyTint();
    }

    private void OnDisable()
    {
        ClearBlocks();
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (!Application.isPlaying)
        {
            float z = transform.position.z;
            if (!Mathf.Approximately(z, _lastAppliedZ))
                ApplyTint();
        }
    }

    private void OnValidate()
    {
        CacheRenderers();
        ApplyTint();
    }
#endif

    public void Configure(PropWorldPalette palette, PropWorld world, float strength)
    {
        Palette = palette;
        World = world;
        Strength = Mathf.Clamp01(strength);
        CacheRenderers();
        ApplyTint();
    }

    public void SetWorld(PropWorld world, PropWorldPalette palette = null)
    {
        World = world;
        if (palette != null)
            Palette = palette;
        RefreshFromMaterials();
    }

    public void RefreshFromMaterials()
    {
        CacheRenderers();
        ApplyTint();
    }

    public void ApplyTint()
    {
        if (Renderers == null || Renderers.Length == 0 || _mpb == null)
            return;

        Color fog = UseCustomFogColor
            ? CustomFogColor
            : (Palette != null ? Palette.GetFogColor(World) : CustomFogColor);

        float z = transform.position.z;
        _lastAppliedZ = z;

        float denom = Mathf.Max(0.001f, FarZ - NearZ);
        float depthT = Mathf.Clamp01((z - NearZ) / denom);
        float blend = depthT * Strength;

        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(_mpb);

            if (_hasEdgeColor[i])
            {
                Color c = Color.Lerp(_baseEdgeColor[i], fog, blend);
                c.a = _baseEdgeColor[i].a;
                _mpb.SetColor(EdgeColorId, c);
            }

            if (_hasFillColor[i])
            {
                Color c = Color.Lerp(_baseFillColor[i], fog, blend);
                c.a = _baseFillColor[i].a;
                _mpb.SetColor(FillColorId, c);
            }

            if (_hasGridColor[i])
            {
                Color c = Color.Lerp(_baseGridColor[i], fog, blend);
                c.a = _baseGridColor[i].a;
                _mpb.SetColor(GridColorId, c);
            }

            if (_hasColor[i])
            {
                Color c = Color.Lerp(_baseColor[i], fog, blend);
                c.a = _baseColor[i].a;
                _mpb.SetColor(ColorId, c);
            }

            r.SetPropertyBlock(_mpb);
        }
    }

    private void CacheRenderers()
    {
        if (_mpb == null)
            _mpb = new MaterialPropertyBlock();

        if (Renderers == null || Renderers.Length == 0)
            Renderers = GetComponentsInChildren<Renderer>(true);

        int count = Renderers != null ? Renderers.Length : 0;
        _hasEdgeColor = new bool[count];
        _hasFillColor = new bool[count];
        _hasGridColor = new bool[count];
        _hasColor = new bool[count];
        _baseEdgeColor = new Color[count];
        _baseFillColor = new Color[count];
        _baseGridColor = new Color[count];
        _baseColor = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;
            Material mat = r.sharedMaterial;
            if (mat == null) continue;

            if (mat.HasProperty(EdgeColorId))
            {
                _hasEdgeColor[i] = true;
                _baseEdgeColor[i] = mat.GetColor(EdgeColorId);
            }

            if (mat.HasProperty(FillColorId))
            {
                _hasFillColor[i] = true;
                _baseFillColor[i] = mat.GetColor(FillColorId);
            }

            if (mat.HasProperty(GridColorId))
            {
                _hasGridColor[i] = true;
                _baseGridColor[i] = mat.GetColor(GridColorId);
            }

            if (mat.HasProperty(ColorId))
            {
                _hasColor[i] = true;
                _baseColor[i] = mat.GetColor(ColorId);
            }
        }
    }

    private void ClearBlocks()
    {
        if (Renderers == null) return;
        for (int i = 0; i < Renderers.Length; i++)
        {
            if (Renderers[i] != null)
                Renderers[i].SetPropertyBlock(null);
        }
    }
}
