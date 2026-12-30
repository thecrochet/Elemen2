using UnityEngine;

// REVIEW FLAG (Claude): New Hub runtime script driving distant background quadrant glow from HubLock state.
// Smoothly brightens a Hub background quadrant cluster via MaterialPropertyBlock when its HubLock is revealed (the world lights up).
// Zero-GC at runtime: caches child MeshRenderers and MaterialPropertyBlock in Awake and disables itself once lit.
public class HubBgQuadrantGlow : MonoBehaviour
{
    [Header("Link")]
    [Tooltip("HubLock controlling this quadrant. Stays at LockedMultiplier until Lock.IsRevealed becomes true.")]
    public HubLock Lock;

    [Header("Brightness")]
    [Tooltip("Multiplier applied to BaseEdgeColor while the quadrant lock is closed.")]
    [Range(0f, 2f)] public float LockedMultiplier = 0.55f;

    [Tooltip("Multiplier applied to BaseEdgeColor once the quadrant lock is open.")]
    [Range(0f, 2f)] public float UnlockedMultiplier = 1.0f;

    [Tooltip("Multiplier behind the title screen, for an open quadrant too. It rises to LockedMultiplier with the lobby.")]
    [Range(0f, 2f)] public float TitleMultiplier = 0.05f;

    [Tooltip("Seconds to fade from LockedMultiplier to UnlockedMultiplier when the lock opens.")]
    [Min(0f)] public float FadeDuration = 1.8f;

    [Tooltip("Base HDR _EdgeColor used before applying Locked/Unlocked multiplier.")]
    [ColorUsage(true, true)] public Color BaseEdgeColor = new Color(0.35f, 0.35f, 0.35f, 1f);

    private MeshRenderer[] _renderers;
    private MaterialPropertyBlock _block;
    private int _edgeColorId;
    private bool _lit;
    private float _t;
    private bool _title;      // the title is up, or the lobby is still rising
    private float _sent;

    private void Awake()
    {
        _renderers = GetComponentsInChildren<MeshRenderer>(true);
        _block = new MaterialPropertyBlock();
        _edgeColorId = Shader.PropertyToID("_EdgeColor");

        if (Lock == null)
            Debug.LogWarning($"[HubBgQuadrantGlow] '{name}' has no HubLock assigned; staying at LockedMultiplier.", this);
    }

    private void Start()
    {
        HubLightDirector director = HubLightDirector.Instance;
        _title = director != null && director.TitleLight < 1f;
        if (_title)
        {
            ApplyMultiplier(TitleMultiplier);
            return;
        }

        _lit = Lock != null && Lock.IsRevealed;
        _t = _lit ? 1f : 0f;
        ApplyMultiplier(_lit ? UnlockedMultiplier : LockedMultiplier);

        if (_lit || Lock == null)
            enabled = false;
    }

    private void Update()
    {
        float closed = LockedMultiplier;
        if (_title)
        {
            HubLightDirector director = HubLightDirector.Instance;
            float light = director != null ? director.TitleLight : 1f;
            closed = Mathf.Lerp(TitleMultiplier, LockedMultiplier, light);

            if (Lock == null || !Lock.IsRevealed || (director != null && director.IsHeld(Lock)))
            {
                if (closed != _sent) ApplyMultiplier(closed);
                if (light >= 1f && (Lock == null || !Lock.IsRevealed)) _title = false;
                if (!_title && Lock == null) enabled = false;
                return;
            }
        }

        if (_lit || Lock == null || !Lock.IsRevealed)
            return;

        if (FadeDuration <= 0f)
        {
            _t = 1f;
            _lit = true;
            ApplyMultiplier(UnlockedMultiplier);
            enabled = false;
            return;
        }

        _t = Mathf.Min(1f, _t + Time.deltaTime / FadeDuration);
        float eased = Mathf.SmoothStep(0f, 1f, _t);
        ApplyMultiplier(Mathf.Lerp(closed, UnlockedMultiplier, eased));

        if (_t >= 1f)
        {
            _lit = true;
            enabled = false;
        }
    }

    // Test Shot: back to closed (false) or fully lit (true) at once
    public void ResetLit(bool lit)
    {
        _title = false;
        _lit = lit;
        _t = lit ? 1f : 0f;
        ApplyMultiplier(lit ? UnlockedMultiplier : LockedMultiplier);
        enabled = !lit && Lock != null;
    }

    private void ApplyMultiplier(float multiplier)
    {
        if (_renderers == null || _block == null)
            return;

        _sent = multiplier;
        Color color = BaseEdgeColor * multiplier;
        color.a = BaseEdgeColor.a;
        _block.SetColor(_edgeColorId, color);

        for (int i = 0; i < _renderers.Length; i++)
        {
            MeshRenderer mr = _renderers[i];
            if (mr != null)
                mr.SetPropertyBlock(_block);
        }
    }
}
