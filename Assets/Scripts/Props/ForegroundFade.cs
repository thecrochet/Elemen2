using UnityEngine;

// Fades foreground props when the player ball passes behind them.
// Drives _FillAlpha, _EdgeColor, _GlowStrength (M_FG_Silhouette) and _Color (M_FG_Line) via MaterialPropertyBlock.
// Zero allocations per frame.
public class ForegroundFade : MonoBehaviour
{
    private static readonly int FillAlphaId = Shader.PropertyToID("_FillAlpha");
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Fade Distances")]
    [Tooltip("XY distance (world units) from the ball at which the prop reaches MinAlpha.")]
    [SerializeField] private float FadeDistance = 2.5f;

    [Tooltip("XY distance (world units) beyond which the prop is at full opacity.")]
    [SerializeField] private float FadeOuterDistance = 4.5f;

    [Tooltip("Target alpha multiplier when the ball is within FadeDistance.")]
    [Range(0.05f, 1f)]
    [SerializeField] private float MinAlpha = 0.25f;

    [Tooltip("Smoothing speed for alpha transitions (higher = snappier).")]
    [SerializeField] private float FadeSpeed = 12f;

    [Header("Target")]
    [Tooltip("Optional explicit ball transform. If empty, auto-finds CC_ELEMENTO in Awake.")]
    [SerializeField] private Transform Target;

    [Tooltip("Optional explicit renderer list. If empty, caches all child renderers in Awake.")]
    [SerializeField] private Renderer[] Renderers;

    private MaterialPropertyBlock _mpb;
    private bool[] _hasFillAlpha;
    private bool[] _hasEdgeColor;
    private bool[] _hasGlowStrength;
    private bool[] _hasColor;
    private float[] _baseFillAlpha;
    private Color[] _baseEdgeColor;
    private float[] _baseGlowStrength;
    private Color[] _baseColor;
    private float _currentFactor = 1f;
    private float _appliedFactor = -1f;
    private bool _warnedMissingTarget;

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();

        if (Target == null)
        {
            CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
            if (player != null)
            {
                Target = player.transform;
            }
            else if (!_warnedMissingTarget)
            {
                _warnedMissingTarget = true;
                Debug.LogWarning($"[ForegroundFade] No CC_ELEMENTO found in scene for '{name}'. Assign Target or add a player.", this);
            }
        }

        CacheRenderers();
        ApplyFactor(1f);
    }

    private void Update()
    {
        if (Target == null || Renderers == null || Renderers.Length == 0)
            return;

        Vector3 ballPos = Target.position;
        float minSqrDist = float.MaxValue;

        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            // Measure XY distance to the renderer's XY bounds so tall posts fade wherever the ball passes behind them.
            Bounds b = r.bounds;
            float dx = 0f;
            if (ballPos.x < b.min.x) dx = b.min.x - ballPos.x;
            else if (ballPos.x > b.max.x) dx = ballPos.x - b.max.x;

            float dy = 0f;
            if (ballPos.y < b.min.y) dy = b.min.y - ballPos.y;
            else if (ballPos.y > b.max.y) dy = ballPos.y - b.max.y;

            float sqr = dx * dx + dy * dy;
            if (sqr < minSqrDist)
                minSqrDist = sqr;
        }

        float innerSqr = FadeDistance * FadeDistance;
        float outer = Mathf.Max(FadeOuterDistance, FadeDistance + 0.01f);
        float outerSqr = outer * outer;

        float targetFactor;
        if (minSqrDist <= innerSqr)
        {
            targetFactor = MinAlpha;
        }
        else if (minSqrDist >= outerSqr)
        {
            targetFactor = 1f;
        }
        else
        {
            float dist = Mathf.Sqrt(minSqrDist);
            float t = (dist - FadeDistance) / (outer - FadeDistance);
            targetFactor = Mathf.Lerp(MinAlpha, 1f, t);
        }

        _currentFactor = Mathf.MoveTowards(_currentFactor, targetFactor, FadeSpeed * Time.deltaTime);

        if (!Mathf.Approximately(_currentFactor, _appliedFactor))
            ApplyFactor(_currentFactor);
    }

    private void CacheRenderers()
    {
        if (Renderers == null || Renderers.Length == 0)
            Renderers = GetComponentsInChildren<Renderer>(true);

        int count = Renderers != null ? Renderers.Length : 0;
        _hasFillAlpha = new bool[count];
        _hasEdgeColor = new bool[count];
        _hasGlowStrength = new bool[count];
        _hasColor = new bool[count];
        _baseFillAlpha = new float[count];
        _baseEdgeColor = new Color[count];
        _baseGlowStrength = new float[count];
        _baseColor = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;
            Material mat = r.sharedMaterial;
            if (mat == null) continue;

            if (mat.HasProperty(FillAlphaId))
            {
                _hasFillAlpha[i] = true;
                _baseFillAlpha[i] = mat.GetFloat(FillAlphaId);
            }

            if (mat.HasProperty(EdgeColorId))
            {
                _hasEdgeColor[i] = true;
                _baseEdgeColor[i] = mat.GetColor(EdgeColorId);
            }

            if (mat.HasProperty(GlowStrengthId))
            {
                _hasGlowStrength[i] = true;
                _baseGlowStrength[i] = mat.GetFloat(GlowStrengthId);
            }

            if (mat.HasProperty(ColorId))
            {
                _hasColor[i] = true;
                _baseColor[i] = mat.GetColor(ColorId);
            }
        }
    }

    private void ApplyFactor(float factor)
    {
        _appliedFactor = factor;
        if (Renderers == null) return;

        // When at full opacity, clear MaterialPropertyBlock so idle FG props stay SRP Batcher compatible.
        if (factor >= 0.999f)
        {
            for (int i = 0; i < Renderers.Length; i++)
            {
                if (Renderers[i] != null)
                    Renderers[i].SetPropertyBlock(null);
            }
            return;
        }

        for (int i = 0; i < Renderers.Length; i++)
        {
            Renderer r = Renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(_mpb);

            if (_hasFillAlpha[i])
                _mpb.SetFloat(FillAlphaId, _baseFillAlpha[i] * factor);

            if (_hasEdgeColor[i])
            {
                Color c = _baseEdgeColor[i];
                c.r *= factor;
                c.g *= factor;
                c.b *= factor;
                c.a *= factor;
                _mpb.SetColor(EdgeColorId, c);
            }

            if (_hasGlowStrength[i])
                _mpb.SetFloat(GlowStrengthId, _baseGlowStrength[i] * factor);

            if (_hasColor[i])
            {
                Color c = _baseColor[i];
                c.r *= factor;
                c.g *= factor;
                c.b *= factor;
                c.a *= factor;
                _mpb.SetColor(ColorId, c);
            }

            r.SetPropertyBlock(_mpb);
        }
    }
}
