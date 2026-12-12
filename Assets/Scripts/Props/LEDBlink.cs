using UnityEngine;

// Blinks child indicator renderers in a pattern (Random, Chase, or BinaryCount).
// Zero allocations per frame; uses cached MaterialPropertyBlock.
public class LEDBlink : MonoBehaviour
{
    public enum BlinkPattern
    {
        Random = 0,
        Chase = 1,
        BinaryCount = 2
    }

    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Pattern")]
    [Tooltip("Blink mode across child LED renderers.")]
    [SerializeField] private BlinkPattern Pattern = BlinkPattern.Chase;

    [Tooltip("Seconds between pattern steps.")]
    [SerializeField] private float StepInterval = 0.45f;

    [Tooltip("Brightness multiplier when an LED is off.")]
    [Range(0f, 1f)]
    [SerializeField] private float DimMultiplier = 0.15f;

    [Tooltip("Brightness multiplier when an LED is on (keep prop HDR below 1.15).")]
    [Range(0.1f, 2f)]
    [SerializeField] private float LitMultiplier = 1f;

    [Tooltip("Probability an LED is lit each step in Random mode.")]
    [Range(0f, 1f)]
    [SerializeField] private float RandomLitChance = 0.4f;

    [Header("Renderers")]
    [Tooltip("LED renderers to drive. Auto-populated from children in Awake if empty.")]
    [SerializeField] private Renderer[] Renderers;

    private MaterialPropertyBlock _mpb;
    private bool[] _hasEdgeColor;
    private bool[] _hasColor;
    private Color[] _baseEdgeColor;
    private Color[] _baseColor;
    private float _timer;
    private int _stepIndex;

    private void Awake()
    {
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

        ApplyStep();
    }

    public void Configure(Renderer[] renderers, BlinkPattern pattern, float stepInterval = 0.45f)
    {
        Renderers = renderers;
        Pattern = pattern;
        StepInterval = stepInterval;
    }

    private void Update()
    {
        if (Renderers == null || Renderers.Length == 0)
            return;

        _timer += Time.deltaTime;
        float interval = Mathf.Max(0.05f, StepInterval);
        if (_timer < interval)
            return;

        _timer -= interval;
        _stepIndex++;
        ApplyStep();
    }

    private void ApplyStep()
    {
        int count = Renderers.Length;
        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            bool lit;
            switch (Pattern)
            {
                case BlinkPattern.Chase:
                    lit = (_stepIndex % count) == i;
                    break;
                case BlinkPattern.BinaryCount:
                    lit = ((_stepIndex >> i) & 1) == 1;
                    break;
                default:
                    lit = Random.value < RandomLitChance;
                    break;
            }

            float mult = lit ? LitMultiplier : DimMultiplier;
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
