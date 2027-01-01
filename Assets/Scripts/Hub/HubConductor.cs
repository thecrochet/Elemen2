using UnityEngine;

// HubConductor: the look and the sound of one conductor pad (the HubContact on the same object does the work).
//   waiting  = electricity jumps around it all the time and the pad glitches: "touch me"; a rare burst of sparks
//   charged  = small arcs, a light, a sound, and the cable lights up; its light then drains back like a fuse
//   too late = sparks + sound, dark again
//   open     = lit for ever
[RequireComponent(typeof(HubContact))]
[DisallowMultipleComponent]
public class HubConductor : MonoBehaviour
{
    public HubCable Cable;
    [Tooltip("The Quad with the M_Hub_ConductorPad material.")]
    public Renderer Plate;
    public HubArc Arc;
    [Tooltip("A spark effect (Looping OFF, Play On Awake OFF).")]
    public ParticleSystem Sparks;

    [Tooltip("0 for one pad, 1 for the other: its place in the lights of HubLightDirector.")]
    [Range(0, 1)] public int LightIndex;
    [Min(0.5f)] public float LightRadius = 11f;
    [Range(0f, 2f)] public float LightStrength = 0.8f;
    [Tooltip("Half the size of the pad: the small arcs end on its border.")]
    [Min(0.2f)] public float PadRadius = 1.6f;

    [Header("Waiting: rare sparks")]
    [Tooltip("Seconds between two bursts: between X and Y.")]
    public Vector2 SparkEvery = new Vector2(6f, 14f);
    public Vector2Int SparkCount = new Vector2Int(4, 8);

    [Header("Waiting: electricity around the pad (before it is touched)")]
    [Tooltip("How many arcs can be on at the same time. 0 = none. (Copies of Arc, made when the game starts.)")]
    [Range(0, 6)] public int IdleArcs = 3;
    [Tooltip("Seconds between two arcs: between X and Y. Smaller = more nervous.")]
    public Vector2 IdleArcEvery = new Vector2(0.1f, 0.45f);
    [Tooltip("How high the arcs climb above the pad (units). The ball is 1.")]
    [Min(0.2f)] public float IdleArcHeight = 2.2f;
    [Tooltip("Thickness of these arcs.")]
    [Min(0.01f)] public float IdleArcWidth = 0.4f;
    [Tooltip("Light on the ground at each arc.")]
    [Range(0f, 2f)] public float IdleArcLight = 0.35f;
    [Tooltip("How much the drawing of the pad jumps and breaks. 0 = calm, as before.")]
    [Range(0f, 1f)] public float IdleGlitch = 1f;

    [Header("Sounds")]
    public SfxType ChargeSound = SfxType.ChargeGain;
    public SfxType FizzleSound = SfxType.CrackHit;

    private static readonly int ChargeId = Shader.PropertyToID("_Charge");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");

    private HubContact _contact;
    private MaterialPropertyBlock _block;
    private float _nextSpark;
    private float _nextArc;
    private float _sparkLight;     // the short light of a burst of sparks
    private float _lastFrameCharge = -1f;
    private float _lastGlitch = -1f;
    private HubArc[] _idleArcs = new HubArc[0];
    private float _nextIdleArc;

    private void Awake()
    {
        _contact = GetComponent<HubContact>();
        _block = new MaterialPropertyBlock();
        _nextSpark = Random.Range(SparkEvery.x, SparkEvery.y);

        if (Arc == null) return;
        _idleArcs = new HubArc[IdleArcs];
        for (int i = 0; i < _idleArcs.Length; i++)
        {
            _idleArcs[i] = Instantiate(Arc, Arc.transform.parent);
            _idleArcs[i].name = "IdleArc_" + (i + 1);
        }
    }

    private void OnEnable()
    {
        _contact.Charged.AddListener(OnCharged);
        _contact.Discharged.AddListener(OnDischarged);
    }

    private void OnDisable()
    {
        _contact.Charged.RemoveListener(OnCharged);
        _contact.Discharged.RemoveListener(OnDischarged);
        if (HubLightDirector.Instance != null)
            HubLightDirector.Instance.SetLight(HubLightDirector.FlashUse.Conductor, LightIndex, transform.position, 1f, 0f);
    }

    private void OnCharged()
    {
        // the scene just opened with the bridge already saved: silent
        if (Time.timeSinceLevelLoad < 0.2f) return;

        Sfx.PlayAt(ChargeSound, transform.position);
        Burst(2);
    }

    private void OnDischarged()
    {
        Sfx.PlayAt(FizzleSound, transform.position);
        Burst(2);
    }

    private void Burst(int times)
    {
        if (Sparks != null)
            Sparks.Emit(Random.Range(SparkCount.x, SparkCount.y + 1) * times);

        _sparkLight = GameSettings.Flashes ? 0.5f : 0.15f;
    }

    private void Update()
    {
        float charge = _contact.Charge;

        if (Cable != null) Cable.Fill = charge;

        // nothing behind the title screen: the hub must stay asleep there
        bool waiting = charge <= 0f && TitleScreen.Current == null;
        float glitch = !waiting ? 0f : GameSettings.Flashes ? IdleGlitch : IdleGlitch * 0.25f;

        if (Plate != null && (!Mathf.Approximately(charge, _lastFrameCharge) || glitch != _lastGlitch))
        {
            Plate.GetPropertyBlock(_block);
            _block.SetFloat(ChargeId, charge);
            _block.SetFloat(GlitchId, glitch);
            Plate.SetPropertyBlock(_block);
        }
        _lastFrameCharge = charge;
        _lastGlitch = glitch;

        if (charge > 0f)
        {
            _nextArc -= Time.deltaTime;
            if (_nextArc <= 0f && Arc != null)
            {
                // from the middle to the border of the pad
                float angle = Random.value * Mathf.PI * 2f;
                Vector3 edge = transform.TransformPoint(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * PadRadius);
                Arc.Strike(transform.position + transform.up * 0.15f, edge + transform.up * 0.05f, 0.35f);
                _nextArc = Random.Range(0.5f, 1.1f);
            }
        }
        else
        {
            if (waiting) IdleElectricity();

            _nextSpark -= Time.deltaTime;
            if (_nextSpark <= 0f)
            {
                _nextSpark = Random.Range(SparkEvery.x, SparkEvery.y);
                Burst(1);
            }
        }

        // the light: steady while charged (weaker near the end), a short one for the sparks
        _sparkLight = Mathf.MoveTowards(_sparkLight, 0f, Time.deltaTime * 1.5f);
        float power = charge > 0f ? LightStrength * Mathf.Lerp(0.5f, 1f, charge) : 0f;

        if (HubLightDirector.Instance != null)
            HubLightDirector.Instance.SetLight(HubLightDirector.FlashUse.Conductor, LightIndex,
                transform.position + transform.up, LightRadius, Mathf.Max(power, _sparkLight));
    }

    // one more arc: most of them climb from the border and lean over the pad, the others run along the border
    private void IdleElectricity()
    {
        _nextIdleArc -= Time.deltaTime;
        if (_nextIdleArc > 0f) return;

        bool calm = !GameSettings.Flashes;
        _nextIdleArc = Random.Range(IdleArcEvery.x, IdleArcEvery.y) * (calm ? 4f : 1f);

        HubArc free = null;
        for (int i = 0; i < _idleArcs.Length && free == null; i++)
            if (_idleArcs[i] != null && !_idleArcs[i].IsOn) free = _idleArcs[i];
        if (free == null) return;

        float angle = Random.value * Mathf.PI * 2f;
        Vector3 from = Around(angle, PadRadius * 1.15f, 0.05f);
        Vector3 to = Random.value < 0.65f
            ? Around(angle + Random.Range(-0.7f, 0.7f), PadRadius * Random.Range(0.4f, 1.2f), Random.Range(0.45f, 1f) * IdleArcHeight)
            : Around(angle + Random.Range(1f, 2f) * (Random.value < 0.5f ? -1f : 1f), PadRadius * 1.15f, 0.05f);

        free.Width = IdleArcWidth;
        free.Strike(from, to, calm ? 0.7f : Random.Range(0.12f, 0.3f));
        _sparkLight = Mathf.Max(_sparkLight, calm ? IdleArcLight * 0.4f : IdleArcLight);
    }

    private Vector3 Around(float angle, float radius, float height)
    {
        return transform.TransformPoint(new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius));
    }
}
