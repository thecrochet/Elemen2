using UnityEngine;

// HubPulseRing: one ring of light that spreads flat on the ground when its HubLock opens (the slam on the Water pad).
//   - it starts with the Opened event of the lock: also in a Test Shot, never for a lock already open when the scene loads
//   - fast at first, then slower, thinner and weaker: the M_Ceremony_Shockwave material draws it, this script only sends its progress
//   - with a soft light on the ground around it (HubLightDirector), or a light that grows with the ring (Core: one big slab lights up as a wave)
// Put it on a Quad that lies flat (X rotation 90), its scale = the last diameter of the ring. The shared material is never changed.
// No ring running = the renderer is off and costs nothing. No allocation per frame.
[RequireComponent(typeof(MeshRenderer))]
[DisallowMultipleComponent]
public class HubPulseRing : MonoBehaviour
{
    [Tooltip("The ring starts when this lock opens.")]
    public HubLock Lock;
    [Tooltip("Seconds from the pad to the full size.")]
    [Min(0.1f)] public float Seconds = 2.4f;
    [ColorUsage(false, true)] public Color Color = new Color(0.1f, 0.8f, 2.6f);
    [Tooltip("Thickness of the wave (1 = the whole radius).")]
    [Range(0.005f, 0.3f)] public float Width = 0.035f;
    [Range(0f, 4f)] public float Strength = 0.45f;
    [Tooltip("The burst in the middle at the start. Divided by 3 when Flashes are off.")]
    [Range(0f, 6f)] public float Burst = 0f;

    [Header("Light on the ground")]
    [Range(0f, 2f)] public float LightStrength = 0.35f;
    [Min(1f)] public float LightRadius = 16f;
    [Tooltip("The light grows with the ring up to Light Radius, then fades out: for a floor made of one big slab, which can only light up in one go. Off = one soft light that stays the same size.")]
    public bool LightFollowsRing = false;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int WidthId = Shader.PropertyToID("_RingWidth");
    private static readonly int StrengthId = Shader.PropertyToID("_RingStrength");
    private static readonly int BurstId = Shader.PropertyToID("_BurstStrength");
    private static readonly int RaysId = Shader.PropertyToID("_Rays");

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _block;
    private float _time;
    private bool _running;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _renderer.enabled = false;
        _block = new MaterialPropertyBlock();
        if (Lock == null) Debug.LogWarning("HubPulseRing: Lock is missing, the ring never plays.", this);
    }

    private void OnEnable()
    {
        if (Lock != null) Lock.Opened += OnOpened;
    }

    private void OnDisable()
    {
        if (Lock != null) Lock.Opened -= OnOpened;
        if (_running) GrowLight(1f);
        _running = false;
        _renderer.enabled = false;
    }

    private void OnOpened(HubLock hubLock)
    {
        _running = true;
        _time = 0f;
        bool flashes = GameSettings.Flashes;

        _block.SetColor(ColorId, Color);
        _block.SetFloat(WidthId, Width);
        _block.SetFloat(StrengthId, Strength);
        _block.SetFloat(BurstId, Burst * (flashes ? 1f : 0.33f));
        _block.SetFloat(RaysId, 0f);
        Show();
        _renderer.enabled = true;

        if (HubLightDirector.Instance != null && LightStrength > 0f && !LightFollowsRing)
            HubLightDirector.Instance.Flash(HubLightDirector.FlashUse.Arc, transform.position + Vector3.up, LightRadius,
                                            LightStrength * (flashes ? 1f : 0.4f), Seconds * 0.7f, true);
    }

    private void Update()
    {
        if (!_running) return;

        _time += Time.deltaTime;
        if (_time >= Seconds)
        {
            GrowLight(1f);
            _running = false;
            _renderer.enabled = false;
            return;
        }
        Show();
    }

    private void Show()
    {
        _block.SetFloat(ProgressId, Mathf.Clamp01(_time / Seconds));
        _renderer.SetPropertyBlock(_block);
        GrowLight(Mathf.Clamp01(_time / Seconds));
    }

    // Light Follows Ring: same curve as the ring in its shader (fast at first, then slower). progress 1 = off.
    private void GrowLight(float progress)
    {
        HubLightDirector lights = HubLightDirector.Instance;
        if (!LightFollowsRing || lights == null) return;

        float left = 1f - progress;
        float grown = 1f - left * left * left;
        float strength = LightStrength * (GameSettings.Flashes ? 1f : 0.4f) * Mathf.SmoothStep(0f, 1f, progress * 8f) * Mathf.SmoothStep(0f, 1f, left * 2f);
        lights.SetLight(HubLightDirector.FlashUse.Arc, 1, transform.position, LightRadius * grown, strength);
    }
}
