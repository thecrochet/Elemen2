using UnityEngine;

// Rotating hazard arm with an optional independently spinning blade visual.
[RequireComponent(typeof(Rigidbody))]
public class SpinArm : MonoBehaviour, IResettable
{
    public Vector3 SpinAxis = Vector3.forward;
    public float SpinSpeed = 90f;
    public float TimeOffset = 0f;
    public Transform BladeVisual;
    public float BladeSpinSpeed = 360f;

    private Rigidbody _body;
    private Quaternion _startRotation;
    private Vector3 _axis;
    private float _time;
    private float _committedTime;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        _startRotation = transform.rotation;
        _axis = SpinAxis.normalized;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void Update()
    {
        if (BladeVisual != null)
            BladeVisual.Rotate(Vector3.forward, BladeSpinSpeed * Time.deltaTime, Space.Self);
    }

    private void FixedUpdate()
    {
        LevelManager level = LevelManager.Instance;
        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        // Drive rotation from elapsed time so checkpoint resets restore the exact angle
        float angle = SpinSpeed * (_time + TimeOffset);
        _body.MoveRotation(Quaternion.AngleAxis(angle, _axis) * _startRotation);
    }

    public void CommitState() => _committedTime = _time;
    public void ResetObject() => _time = _committedTime;
}