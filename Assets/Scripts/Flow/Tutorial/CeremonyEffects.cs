using UnityEngine;

// CeremonyEffects: the visual effects of ONE power's celebration, on a prefab (CeremonyFX_Base, CeremonyFX_Fire...).
// PowerUnlockCeremony creates it when the scene loads (so nothing is created during the ceremony) and tells it what to do:
//   MoveTo(ball) and SetCharge(0..1) every frame of the charge, then Break(ball) once.
// Every slot is optional: an empty one is skipped.
public class CeremonyEffects : MonoBehaviour
{
    [Header("Charge")]
    [Tooltip("A quad with the CeremonyArcs shader.")]
    public Renderer Arcs;
    [Tooltip("Particles that run during the charge (looping ON: the script stops them).")]
    public ParticleSystem ChargeParticles;

    [Header("Break free")]
    [Tooltip("The broken shell that flies off.")]
    public ShellShatter Shell;
    [Tooltip("A quad with the CeremonyShockwave shader.")]
    public Renderer Shockwave;
    [Min(0.05f)] public float ShockwaveTime = 1.3f;
    [Tooltip("One burst (looping OFF).")]
    public ParticleSystem BurstParticles;

    [Header("Option Flashes OFF")]
    [Tooltip("Flashes OFF: new places per second for the arcs during the charge (ON uses the material: 16).")]
    [Range(1f, 40f)] public float ArcRateFlashesOff = 2f;
    [Tooltip("Flashes OFF: no shockwave and no burst at the break, only a soft glow around the ball that grows and fades once. Its seconds.")]
    [Min(0.1f)] public float SoftGlowTime = 1f;
    [Tooltip("Flashes OFF: strength of that soft glow (the shockwave's Burst Strength at its peak).")]
    [Range(0f, 6f)] public float SoftGlowStrength = 0.12f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ChargeId = Shader.PropertyToID("_Charge");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int RateId = Shader.PropertyToID("_Rate");
    private static readonly int RingStrengthId = Shader.PropertyToID("_RingStrength");
    private static readonly int BurstStrengthId = Shader.PropertyToID("_BurstStrength");
    private static readonly int RaysId = Shader.PropertyToID("_Rays");
    private const float SoftGlowProgress = 0.3f;   // the shockwave frozen at this point: a small round glow, no ring

    private Material _arcsMaterial;        // our own copies, so the assets never change
    private Material _shockwaveMaterial;
    private Color _color = Color.white;
    private float _shockwave = -1f;        // seconds since the break, -1 = not playing
    private bool _soft;                    // true = this break plays the soft glow (Flashes OFF)
    private float _arcRate, _ringStrength, _burstStrength, _rays;   // the material values, for Flashes ON

    private void Awake()
    {
        if (Arcs != null && Arcs.sharedMaterial != null)
        {
            _arcsMaterial = Arcs.material;
            _arcRate = _arcsMaterial.GetFloat(RateId);
        }

        if (Shockwave != null && Shockwave.sharedMaterial != null)
        {
            _shockwaveMaterial = Shockwave.material;
            _ringStrength = _shockwaveMaterial.GetFloat(RingStrengthId);
            _burstStrength = _shockwaveMaterial.GetFloat(BurstStrengthId);
            _rays = _shockwaveMaterial.GetFloat(RaysId);
        }

        if (Arcs != null) Arcs.enabled = false;
        if (Shockwave != null) Shockwave.enabled = false;
    }

    private void OnDestroy()
    {
        if (_arcsMaterial != null) Destroy(_arcsMaterial);
        if (_shockwaveMaterial != null) Destroy(_shockwaveMaterial);
    }

    public void SetColor(Color color)
    {
        _color = color;
        if (_arcsMaterial != null) _arcsMaterial.SetColor(ColorId, color);
        if (_shockwaveMaterial != null) _shockwaveMaterial.SetColor(ColorId, color);
    }

    public void MoveTo(Vector3 ball)
    {
        transform.position = ball;
    }

    // 0 = off, 1 = full power
    public void SetCharge(float charge)
    {
        bool on = charge > 0f;

        if (_arcsMaterial != null)
        {
            if (Arcs.enabled != on)
            {
                Arcs.enabled = on;
                // menu option Flashes OFF: the arcs jump much less often (read once, when they appear)
                if (on) _arcsMaterial.SetFloat(RateId, GameSettings.Flashes ? _arcRate : ArcRateFlashesOff);
            }

            if (on) _arcsMaterial.SetFloat(ChargeId, charge);
        }

        if (ChargeParticles != null && ChargeParticles.isEmitting != on)
        {
            if (on) ChargeParticles.Play(true);
            else ChargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    public void Break(Vector3 ball)
    {
        SetCharge(0f);
        MoveTo(ball);

        // menu option Flashes OFF: no shockwave and no burst of sparks (they made the screen almost all white).
        // The shell still flies off; the shockwave quad only shows a soft glow that grows and fades once.
        _soft = !GameSettings.Flashes;

        if (Shell != null) Shell.Play(ball, _color);
        if (BurstParticles != null && !_soft) BurstParticles.Play(true);

        if (_shockwaveMaterial != null)
        {
            _shockwave = 0f;
            _shockwaveMaterial.SetFloat(RingStrengthId, _soft ? 0f : _ringStrength);
            _shockwaveMaterial.SetFloat(RaysId, _soft ? 0f : _rays);
            _shockwaveMaterial.SetFloat(BurstStrengthId, _soft ? 0f : _burstStrength);
            _shockwaveMaterial.SetFloat(ProgressId, _soft ? SoftGlowProgress : 0f);
            Shockwave.enabled = true;
        }
    }

    private void Update()
    {
        if (_shockwave < 0f) return;

        _shockwave += Time.deltaTime;
        float length = _soft ? SoftGlowTime : ShockwaveTime;
        float k = Mathf.Clamp01(_shockwave / length);

        if (_soft)
        {
            // one smooth rise and fall (a sine bump): 2 changes of brightness in total, nothing sharp
            float bump = Mathf.Sin(k * Mathf.PI);
            _shockwaveMaterial.SetFloat(BurstStrengthId, SoftGlowStrength * bump * bump);
        }
        else
        {
            _shockwaveMaterial.SetFloat(ProgressId, k);
        }

        if (_shockwave < length) return;

        _shockwave = -1f;
        Shockwave.enabled = false;
    }
}
