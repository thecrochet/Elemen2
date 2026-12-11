using UnityEngine;

// Periodic crusher block cycling through Wait -> Warn (shake) -> Slam -> Rest -> Rise.
[RequireComponent(typeof(Rigidbody))]
public class StompBlock : MonoBehaviour, IResettable
{
    public Vector3 SlamDirection = Vector3.down;
    public float Drop = 3f;
    public float WaitTime = 0.8f;
    public float WarnTime = 0.3f;
    public float SlamSpeed = 30f;
    public float RestTime = 0.5f;
    public float RiseSpeed = 6f;
    public float Delay = 0f;

    public Transform Visual;
    public float ShakeAmount = 0.06f;
    public ParticleSystem ImpactEffect;

    private enum Phase { Wait, Warn, Slam, Rest, Rise }

    private Rigidbody _body;
    private Vector3 _startPosition;
    private Vector3 _direction;
    private Vector3 _visualStart;

    private float _time;
    private float _committedTime;
    private float _slamTime;
    private float _riseTime;
    private float _period;

    private bool _warning;
    private bool _shaking;
    private bool _impactPlayed;
    private bool _warnPlayed;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        _startPosition = transform.position;
        _direction = SlamDirection.normalized;
        if (Visual != null) _visualStart = Visual.localPosition;

        _slamTime = Mathf.Max(Drop / Mathf.Max(SlamSpeed, 0.01f), 0.01f);
        _riseTime = Mathf.Max(Drop / Mathf.Max(RiseSpeed, 0.01f), 0.01f);
        _period = WaitTime + WarnTime + _slamTime + RestTime + _riseTime;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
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

        float offset = GetOffset(out Phase phase);
        _body.MovePosition(_startPosition + _direction * offset);

        // Play warning and impact audio/VFX only once per phase entry
        _warning = phase == Phase.Warn;
        if (_warning)
        {
            if (!_warnPlayed)
            {
                _warnPlayed = true;
                Sfx.PlayAt(SfxType.StompWarn, transform.position);
            }
        }
        else _warnPlayed = false;

        if (phase == Phase.Rest)
        {
            if (!_impactPlayed)
            {
                _impactPlayed = true;
                Sfx.PlayAt(SfxType.StompImpact, transform.position);
                if (ImpactEffect != null) ImpactEffect.Play();
            }
        }
        else _impactPlayed = false;
    }

    private void Update()
    {
        if (Visual == null) return;

        if (_warning)
        {
            _shaking = true;
            Visual.localPosition = _visualStart + new Vector3(Random.Range(-1f, 1f), 0f, 0f) * ShakeAmount;
        }
        else if (_shaking)
        {
            _shaking = false;
            Visual.localPosition = _visualStart;
        }
    }

    private float GetOffset(out Phase phase)
    {
        float t = Mathf.Repeat(Mathf.Max(0f, _time - Delay), _period);

        if (t < WaitTime) { phase = Phase.Wait; return 0f; }
        t -= WaitTime;

        if (t < WarnTime) { phase = Phase.Warn; return 0f; }
        t -= WarnTime;

        if (t < _slamTime)
        {
            phase = Phase.Slam;
            // Quadratic ease-in so the slam accelerates downward
            float p = t / _slamTime;
            return Drop * p * p;
        }
        t -= _slamTime;

        if (t < RestTime) { phase = Phase.Rest; return Drop; }
        t -= RestTime;

        phase = Phase.Rise;
        return Drop * (1f - t / _riseTime);
    }

    public void CommitState() => _committedTime = _time;
    public void ResetObject() => _time = _committedTime;
}