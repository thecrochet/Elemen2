using UnityEngine;

// MEMORY LEAK: a drifting jellyfish that swells as it fills with memory, then discharges.
//   CALM     safe colour, small to big. You pass through it. A ground pound on its HEAD (the dome) destroys it.
//   WARNING  it flickers. Still harmless, still poundable.
//   ELECTRIC hazard colour + a ring. Anything inside the ring dies.
//
// Drift: it swings from its start point to start + Drift and back.
// FAIRNESS: position and cycle follow the LEVEL CLOCK; a death brings it back as it was at the checkpoint.
public class MemoryLeak : MonoBehaviour, IResettable
{
    [Header("Drift")]
    public Vector2 Drift = new Vector2(3f, 0f);
    // seconds for a full round trip
    public float DriftPeriod = 6f;
    public float BobAmount = 0.3f;
    public float BobPeriod = 2f;

    [Header("Cycle (seconds)")]
    public float CalmTime = 2.5f;
    public float WarnTime = 0.7f;
    public float ElectricTime = 1.5f;
    public float TimeOffset = 0f;

    [Header("Size")]
    public float SmallScale = 0.8f;
    public float BigScale = 1.5f;
    // body radius at scale 1
    public float BodyRadius = 0.6f;
    // radius of the deadly ring
    public float KillRadius = 1.7f;

    [Header("Ground pound (head only)")]
    public float BounceStrength = 22f;
    // height of the dome above the pivot at scale 1 (filled by the menu). Only a slam from above the dome counts.
    public float HeadHeight = 0.46f;
    // how far above the top of the dome the slam still counts (a slam is fast, so this is generous)
    public float HeadReach = 1.6f;
    // extra width around the dome
    public float HeadMargin = 0.25f;

    [Header("Filled by the menu")]
    public Transform Visual;
    public GameObject Ring;
    public Material CalmMaterial;
    public Material ElectricMaterial;
    // the parts that turn electric-coloured (dome and tentacles). The body cylinder stays calm-coloured.
    public Renderer[] ElectricParts;
    public ParticleSystem BreakEffect;

    // part of the ball's radius that counts, a little forgiving
    private const float BallReach = 0.35f;

    private Renderer[] _bodyRenderers;
    private Vector3 _start;
    private float _time;
    private float _committedTime;
    private bool _dead;
    private bool _committedDead;
    private bool _showsElectric;
    private bool _wasWarning;
    private bool _wasElectric;

    private void Start()
    {
        _start = transform.position;
        _bodyRenderers = Visual != null ? Visual.GetComponentsInChildren<Renderer>() : new Renderer[0];

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Paint(false);
        Show(true);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void FixedUpdate()
    {
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        bool electric = Show(false);

        if (!_dead)
            Touch(electric);
    }

    // Places and draws the jellyfish. Returns true while it is deadly.
    // silent = at the start, after a respawn or when it dies: no sound
    private bool Show(bool silent)
    {
        float swing = 0.5f - 0.5f * Mathf.Cos(_time / Mathf.Max(DriftPeriod, 0.5f) * Mathf.PI * 2f);
        float bob = Mathf.Sin(_time / Mathf.Max(BobPeriod, 0.2f) * Mathf.PI * 2f) * BobAmount;
        transform.position = _start + (Vector3)Drift * swing + Vector3.up * bob;

        float calm = Mathf.Max(CalmTime, 0.1f);
        float cycle = calm + WarnTime + Mathf.Max(ElectricTime, 0.1f);
        float t = Mathf.Repeat(_time + TimeOffset, cycle);

        bool electric = t >= calm + WarnTime;
        bool warning = !electric && t >= calm;

        if (!silent && !_dead)
        {
            if (warning && !_wasWarning) Sfx.PlayAt(SfxType.MemoryLeakWarn, transform.position);
            if (electric && !_wasElectric) Sfx.PlayAt(SfxType.MemoryLeakDischarge, transform.position);
        }

        _wasWarning = warning;
        _wasElectric = electric;

        // it swells while calm, and stays big until the discharge ends
        float scale = Mathf.Lerp(SmallScale, BigScale, Mathf.Clamp01(t / calm));

        if (Visual != null)
            Visual.localScale = Vector3.one * scale;

        bool yellow = electric || (warning && Mathf.Repeat(t, 0.16f) < 0.08f);

        if (yellow != _showsElectric)
            Paint(yellow);

        for (int i = 0; i < _bodyRenderers.Length; i++)
            _bodyRenderers[i].enabled = !_dead;

        if (Ring != null)
        {
            Ring.SetActive(electric && !_dead);
            Ring.transform.localScale = Vector3.one * (KillRadius * (1f + 0.03f * Mathf.Sin(_time * 40f)));
        }

        return electric;
    }

    private void Paint(bool electric)
    {
        _showsElectric = electric;
        Material material = electric ? ElectricMaterial : CalmMaterial;

        if (material == null) return;

        Renderer[] parts = ElectricParts != null && ElectricParts.Length > 0 ? ElectricParts : _bodyRenderers;

        for (int i = 0; i < parts.Length; i++)
            parts[i].sharedMaterial = material;
    }

    private void Touch(bool electric)
    {
        RespawnManager respawn = RespawnManager.Instance;

        if (respawn == null || respawn.Player == null) return;

        CC_ELEMENTO player = respawn.Player;

        if (player.CurrentState == CharacterState.Dead || player.CurrentState == CharacterState.Finished) return;

        Vector3 toBall = player.BallCenterPosition - transform.position;
        toBall.z = 0f;

        if (electric)
        {
            if (toBall.magnitude <= KillRadius + BallReach)
            {
                Sfx.PlayAt(SfxType.HazardHit, transform.position);
                respawn.KillPlayer();
            }

            return;
        }

        float scale = Visual != null ? Visual.localScale.x : 1f;

        // ONLY the head: a slam coming down on the dome, from a ball that is above it.
        // (from below, or beside the body, nothing happens. The head is always the top, so a ball with flipped gravity cannot kill it.)
        float headTop = HeadHeight * scale;
        bool aboveHead = toBall.y >= headTop * 0.5f && toBall.y <= headTop + HeadReach;
        bool overHead = Mathf.Abs(toBall.x) <= BodyRadius * scale + HeadMargin;

        if (player.IsSlamming
            && player.UpDirection.y > 0f
            && aboveHead && overHead
            && player.LaunchFromPad(BounceStrength, BounceStrength))
        {
            _dead = true;
            Sfx.PlayAt(SfxType.BlockBreak, transform.position);

            if (BreakEffect != null)
                BreakEffect.Play(true);

            Show(true);
        }
    }

    public void CommitState()
    {
        _committedTime = _time;
        _committedDead = _dead;
    }

    public void ResetObject()
    {
        _time = _committedTime;
        _dead = _committedDead;
        Show(true);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 start = Application.isPlaying ? _start : transform.position;

        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.8f);
        Gizmos.DrawLine(start, start + (Vector3)Drift);
        Gizmos.DrawWireSphere(start, KillRadius);
        Gizmos.DrawWireSphere(start + (Vector3)Drift, KillRadius);

        // the head: a slam from above inside this box kills it
        float top = HeadHeight * (Visual != null ? Visual.localScale.x : 1f);
        Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.9f);
        Gizmos.DrawWireCube(start + Vector3.up * ((top * 0.5f + top + HeadReach) * 0.5f),
            new Vector3((BodyRadius + HeadMargin) * 2f, top + HeadReach - top * 0.5f, 1f));
    }
#endif
}
