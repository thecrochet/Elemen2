using UnityEngine;

// Rare far-prop position jitter and visibility/material flicker (especially for W5 Aether / Tutorial).
// SRP Batcher friendly: zero MaterialPropertyBlocks, zero material instances, zero allocations per frame.
public class GlitchFlicker : MonoBehaviour
{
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

    [Tooltip("Probability a renderer blinks off on a glitch frame when no FlickerMaterial is assigned.")]
    [Range(0f, 1f)]
    [SerializeField] private float FlickerOffChance = 0.45f;

    [Tooltip("Optional shared material swapped onto renderers during a glitch frame (stays SRP Batcher compatible).")]
    [SerializeField] private Material FlickerMaterial;

    [Tooltip("Optional renderer list. Auto-populated from children in Awake if empty.")]
    [SerializeField] private Renderer[] Renderers;

    private Vector3 _baseLocalPos;
    private Material[] _baseMaterials;
    private float _nextGlitchTime;
    private float _glitchEndTime;
    private bool _isGlitching;

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;

        if (Renderers == null || Renderers.Length == 0)
            Renderers = GetComponentsInChildren<Renderer>(true);

        CacheBaseMaterials();
        ScheduleNext();
    }

    public void RefreshBaseMaterials()
    {
        CacheBaseMaterials();
    }

    private void CacheBaseMaterials()
    {
        int count = Renderers != null ? Renderers.Length : 0;
        if (_baseMaterials == null || _baseMaterials.Length != count)
            _baseMaterials = new Material[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;
            Material current = r.sharedMaterial;
            if (current != null && current != FlickerMaterial)
                _baseMaterials[i] = current;
        }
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
            RestoreRenderers();
            ScheduleNext();
            return;
        }

        float jx = Random.Range(-PositionJitter, PositionJitter);
        float jy = Random.Range(-PositionJitter, PositionJitter);
        transform.localPosition = new Vector3(_baseLocalPos.x + jx, _baseLocalPos.y + jy, _baseLocalPos.z);
        ApplyGlitchFrame();
    }

    private void ScheduleNext()
    {
        float minWait = Mathf.Max(0.2f, MinInterval);
        float maxWait = Mathf.Max(minWait, MaxInterval);
        _nextGlitchTime = Time.time + Random.Range(minWait, maxWait);
    }

    private void ApplyGlitchFrame()
    {
        if (Renderers == null) return;
        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            bool glitchOn = Random.value < FlickerOffChance;
            if (FlickerMaterial != null)
            {
                r.enabled = true;
                Material target = glitchOn ? FlickerMaterial : _baseMaterials[i];
                if (target != null && r.sharedMaterial != target)
                    r.sharedMaterial = target;
            }
            else
            {
                r.enabled = !glitchOn;
            }
        }
    }

    private void RestoreRenderers()
    {
        if (Renderers == null) return;
        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;
            r.enabled = true;
            if (FlickerMaterial != null && _baseMaterials != null && i < _baseMaterials.Length && _baseMaterials[i] != null)
            {
                if (r.sharedMaterial != _baseMaterials[i])
                    r.sharedMaterial = _baseMaterials[i];
            }
        }
    }
}
