using UnityEngine;

// Spinning saw hazard that can optionally patrol back and forth along a Travel offset.
[RequireComponent(typeof(Rigidbody))]
public class RotatingSaw : MonoBehaviour, IResettable
{
    public Transform Visual;
    public Vector3 SpinAxis = Vector3.forward;
    public float SpinSpeed = 360f;

    [Header("Travel (Optional)")]
    public Vector3 Travel = Vector3.zero;
    public float Speed = 4f;
    public float PauseAtEnds = 0f;
    public bool SmoothEnds = false;
    public float TimeOffset = 0f;

    private Rigidbody _body;
    private Vector3 _startPosition;
    private float _time;
    private float _committedTime;
    private float _travelTime;
    private float _period;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        if (Visual == null) Visual = transform;
        _startPosition = transform.position;

        float dist = Travel.magnitude;
        _travelTime = (Speed > 0.01f && dist > 0.001f) ? dist / Speed : 0f;
        _period = 2f * (_travelTime + PauseAtEnds);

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
        Visual.Rotate(SpinAxis, SpinSpeed * Time.deltaTime, Space.Self);
    }

    private void FixedUpdate()
    {
        if (_period <= 0.0001f) return;

        // Freeze the patrol timer while the player is dead so cycles reset cleanly
        LevelManager level = LevelManager.Instance;
        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        _body.MovePosition(GetPosition());
    }

    // Ping-pong motion: travel out -> pause -> travel back -> pause
    private Vector3 GetPosition()
    {
        float t = Mathf.Repeat(_time + TimeOffset, _period);
        float progress;

        if (t < _travelTime)
            progress = t / _travelTime;
        else if (t < _travelTime + PauseAtEnds)
            progress = 1f;
        else if (t < 2f * _travelTime + PauseAtEnds)
            progress = 1f - (t - _travelTime - PauseAtEnds) / _travelTime;
        else
            progress = 0f;

        if (SmoothEnds)
            progress = Mathf.SmoothStep(0f, 1f, progress);

        return _startPosition + Travel * progress;
    }

    public void CommitState() => _committedTime = _time;
    public void ResetObject() => _time = _committedTime;
}