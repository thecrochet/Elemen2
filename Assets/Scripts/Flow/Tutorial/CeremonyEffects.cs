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

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ChargeId = Shader.PropertyToID("_Charge");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");

    private Material _arcsMaterial;        // our own copies, so the assets never change
    private Material _shockwaveMaterial;
    private Color _color = Color.white;
    private float _shockwave = -1f;        // seconds since the break, -1 = not playing

    private void Awake()
    {
        if (Arcs != null && Arcs.sharedMaterial != null) _arcsMaterial = Arcs.material;
        if (Shockwave != null && Shockwave.sharedMaterial != null) _shockwaveMaterial = Shockwave.material;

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
            if (Arcs.enabled != on) Arcs.enabled = on;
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

        if (Shell != null) Shell.Play(ball, _color);
        if (BurstParticles != null) BurstParticles.Play(true);

        if (_shockwaveMaterial != null)
        {
            _shockwave = 0f;
            _shockwaveMaterial.SetFloat(ProgressId, 0f);
            Shockwave.enabled = true;
        }
    }

    private void Update()
    {
        if (_shockwave < 0f) return;

        _shockwave += Time.deltaTime;
        _shockwaveMaterial.SetFloat(ProgressId, Mathf.Clamp01(_shockwave / ShockwaveTime));

        if (_shockwave < ShockwaveTime) return;

        _shockwave = -1f;
        Shockwave.enabled = false;
    }
}
