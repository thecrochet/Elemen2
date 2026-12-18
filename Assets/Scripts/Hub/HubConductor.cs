using UnityEngine;

// HubConductor: the look and the sound of one conductor pad (the HubContact on the same object does the work).
//   waiting  = the pad pulses slowly; a rare burst of sparks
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

    [Header("Sounds")]
    public SfxType ChargeSound = SfxType.ChargeGain;
    public SfxType FizzleSound = SfxType.CrackHit;

    private static readonly int ChargeId = Shader.PropertyToID("_Charge");

    private HubContact _contact;
    private MaterialPropertyBlock _block;
    private float _nextSpark;
    private float _nextArc;
    private float _sparkLight;     // the short light of a burst of sparks
    private float _lastFrameCharge = -1f;

    private void Awake()
    {
        _contact = GetComponent<HubContact>();
        _block = new MaterialPropertyBlock();
        _nextSpark = Random.Range(SparkEvery.x, SparkEvery.y);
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

        if (Plate != null && !Mathf.Approximately(charge, _lastFrameCharge))
        {
            Plate.GetPropertyBlock(_block);
            _block.SetFloat(ChargeId, charge);
            Plate.SetPropertyBlock(_block);
        }
        _lastFrameCharge = charge;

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
}
