using UnityEngine;

// Blinks child indicator renderers in a pattern (Random, Chase, or BinaryCount).
// SRP Batcher friendly: zero MaterialPropertyBlocks, zero material instances, zero allocations per frame.
// Uses optional DimMaterial sharedMaterial swap or Renderer.enabled toggle.
public class LEDBlink : MonoBehaviour
{
    public enum BlinkPattern
    {
        Random = 0,
        Chase = 1,
        BinaryCount = 2
    }

    [Header("Pattern")]
    [Tooltip("Blink mode across child LED renderers.")]
    [SerializeField] private BlinkPattern Pattern = BlinkPattern.Chase;

    [Tooltip("Seconds between pattern steps.")]
    [SerializeField] private float StepInterval = 0.45f;

    [Tooltip("Probability an LED is lit each step in Random mode.")]
    [Range(0f, 1f)]
    [SerializeField] private float RandomLitChance = 0.4f;

    [Header("SRP Batcher Mode")]
    [Tooltip("Optional shared material used when an LED is dim. If empty, toggles Renderer.enabled instead (100% SRP Batcher compatible).")]
    [SerializeField] private Material DimMaterial;

    [Header("Renderers")]
    [Tooltip("LED renderers to drive. Auto-populated from children in Awake if empty.")]
    [SerializeField] private Renderer[] Renderers;

    private Material[] _litMaterials;
    private float _timer;
    private int _stepIndex;

    private void Awake()
    {
        if (Renderers == null || Renderers.Length == 0)
            Renderers = GetComponentsInChildren<Renderer>(true);

        CacheLitMaterials();
        ApplyStep();
    }

    public void Configure(Renderer[] renderers, BlinkPattern pattern, float stepInterval = 0.45f)
    {
        Renderers = renderers;
        Pattern = pattern;
        StepInterval = stepInterval;
    }

    public void RefreshLitMaterials()
    {
        CacheLitMaterials();
        ApplyStep();
    }

    private void CacheLitMaterials()
    {
        int count = Renderers != null ? Renderers.Length : 0;
        if (_litMaterials == null || _litMaterials.Length != count)
            _litMaterials = new Material[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;
            Material current = r.sharedMaterial;
            if (current != null && current != DimMaterial)
                _litMaterials[i] = current;
        }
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
        if (Renderers == null) return;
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

            if (DimMaterial != null)
            {
                r.enabled = true;
                Material target = lit ? _litMaterials[i] : DimMaterial;
                if (target != null && r.sharedMaterial != target)
                    r.sharedMaterial = target;
            }
            else
            {
                r.enabled = lit;
            }
        }
    }
}
