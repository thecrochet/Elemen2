using UnityEngine;

// Rare far-prop position jitter and brightness flicker (especially for W5 Aether / Tutorial).
// Zero allocations per frame; uses cached MaterialPropertyBlock.
public class GlitchFlicker : MonoBehaviour
{
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Timing")]
    [Tooltip("Minimum idle seconds between glitch bursts.")]
    [SerializeField] private float MinInterval = 4f;

    [Tooltip("Maximum idle seconds between glitch bursts.")]
    [SerializeField] private float MaxInterval = 11f;

    [Tooltip("Duration of each glitch burst in seconds.")]
    [SerializeField] private float GlitchDuration = 0.14f;

    [Header("Intensity")]
    [Tooltip("Maximum local-space XY position jitter during a glitch burst.")]
    [SerializeField] private float PositionJitter = 0.18f;

    [Tooltip("Minimum brightness multiplier during a flicker frame.")]
    [Range(0f, 1f)]
    [SerializeField] private float BrightnessMin = 0.15f;

    [Tooltip("Maximum brightness multiplier during a flicker frame.")]
    [Range(0.5f, 1.5f)]
    [SerializeField] private float BrightnessMax = 1.05f;

    [Tooltip("Optional renderer list. Auto-populated from children in Awake if empty.")]
    [SerializeField] private Renderer[] Renderers;

    private Vector3 _baseLocalPos;
    private MaterialPropertyBlock _mpb;
    private bool[] _hasEdgeColor;
    private bool[] _hasColor;
    private Color[] _baseEdgeColor;
    private Color[] _baseColor;
    private float _nextGlitchTime;
    private float _glitchEndTime;
    private bool _isGlitching;

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _mpb = new MaterialPropertyBlock();

        if (Renderers == null || Renderers.Length == 0)
            Renderers = GetComponentsInChildren<Renderer>(true);

        int count = Renderers != null ? Renderers.Length : 0;
        _hasEdgeColor = new bool[count];
        _hasColor = new bool[count];
        _baseEdgeColor = new Color[count];
        _baseColor = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null || r.sharedMaterial == null) continue;
            Material mat = r.sharedMaterial;

            if (mat.HasProperty(EdgeColorId))
            {
                _hasEdgeColor[i] = true;
                _baseEdgeColor[i] = mat.GetColor(EdgeColorId);
            }

            if (mat.HasProperty(ColorId))
            {
                _hasColor[i] = true;
                _baseColor[i] = mat.GetColor(ColorId);
            }
        }

        ScheduleNext();
    }

    private void Update()
    {
        float now = Time.time;

        if (!_isGlitching)
        {
            if (now >= _nextGlitchTime)
            {
                _isGlitching = true;
                _glitchEndTime = now + Mathf.Max(0.02f, GlitchDuration);
            }
            return;
        }

        if (now >= _glitchEndTime)
        {
            _isGlitching = false;
            transform.localPosition = _baseLocalPos;
            ApplyBrightness(1f);
            ScheduleNext();
            return;
        }

        float jx = Random.Range(-PositionJitter, PositionJitter);
        float jy = Random.Range(-PositionJitter, PositionJitter);
        transform.localPosition = new Vector3(_baseLocalPos.x + jx, _baseLocalPos.y + jy, _baseLocalPos.z);
        ApplyBrightness(Random.Range(BrightnessMin, BrightnessMax));
    }

    private void ScheduleNext()
    {
        float minWait = Mathf.Max(0.2f, MinInterval);
        float maxWait = Mathf.Max(minWait, MaxInterval);
        _nextGlitchTime = Time.time + Random.Range(minWait, maxWait);
    }

    private void ApplyBrightness(float mult)
    {
        if (Renderers == null) return;
        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(_mpb);

            if (_hasEdgeColor[i])
            {
                Color c = _baseEdgeColor[i];
                c.r *= mult;
                c.g *= mult;
                c.b *= mult;
                _mpb.SetColor(EdgeColorId, c);
            }

            if (_hasColor[i])
            {
                Color c = _baseColor[i];
                c.r *= mult;
                c.g *= mult;
                c.b *= mult;
                _mpb.SetColor(ColorId, c);
            }

            r.SetPropertyBlock(_mpb);
        }
    }
}
