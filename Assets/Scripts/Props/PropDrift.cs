using UnityEngine;

// Slow bobbing or upward drift for floating background cubes and data pyramids. Zero allocations per frame.
public class PropDrift : MonoBehaviour
{
    public enum DriftMode
    {
        SineBob = 0,
        UpwardWrap = 1
    }

    [Header("Motion")]
    [Tooltip("SineBob oscillates around the start position; UpwardWrap drifts steadily along Axis and wraps.")]
    [SerializeField] private DriftMode Mode = DriftMode.SineBob;

    [Tooltip("Direction of motion in local space.")]
    [SerializeField] private Vector3 Axis = Vector3.up;

    [Tooltip("Half-amplitude (SineBob) or travel span (UpwardWrap) in world units.")]
    [SerializeField] private float Range = 0.6f;

    [Tooltip("Speed in radians/sec (SineBob) or units/sec (UpwardWrap).")]
    [SerializeField] private float Speed = 0.5f;

    [Tooltip("Phase offset in radians. Negative value derives a deterministic phase from start position.")]
    [SerializeField] private float PhaseOffset = -1f;

    private Vector3 _startLocalPos;
    private Vector3 _normalizedAxis;
    private float _phase;
    private float _wrapProgress;

    private void Awake()
    {
        _startLocalPos = transform.localPosition;
        _normalizedAxis = Axis.sqrMagnitude > 0.0001f ? Axis.normalized : Vector3.up;
        _phase = PhaseOffset >= 0f
            ? PhaseOffset
            : (_startLocalPos.x * 0.37f + _startLocalPos.y * 0.23f + _startLocalPos.z * 0.17f);
    }

    public void Configure(Vector3 axis, float range, float speed, DriftMode mode = DriftMode.SineBob)
    {
        Axis = axis;
        Range = range;
        Speed = speed;
        Mode = mode;
        _normalizedAxis = Axis.sqrMagnitude > 0.0001f ? Axis.normalized : Vector3.up;
    }

    private void Update()
    {
        if (Mode == DriftMode.SineBob)
        {
            float offset = Mathf.Sin(Time.time * Speed + _phase) * Range;
            transform.localPosition = _startLocalPos + _normalizedAxis * offset;
        }
        else
        {
            float span = Mathf.Max(0.01f, Range);
            _wrapProgress = (_wrapProgress + Speed * Time.deltaTime) % span;
            float centered = _wrapProgress - span * 0.5f;
            transform.localPosition = _startLocalPos + _normalizedAxis * centered;
        }
    }
}
