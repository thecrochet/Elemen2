using UnityEngine;
using KinematicCharacterController;

// Moving platform driven by KCC's PhysicsMover so the player stays anchored while riding it.
[RequireComponent(typeof(PhysicsMover))]
public class MovingPlatform : MonoBehaviour, IMoverController, IResettable
{
    public Vector3 Travel = new Vector3(6f, 0f, 0f);
    public float Speed = 3f;
    public float PauseAtEnds = 0.5f;
    public bool SmoothEnds = true;
    public float TimeOffset = 0f;

    private PhysicsMover _mover;
    private Vector3 _startPosition;
    private float _time;
    private float _committedTime;
    private float _travelTime;
    private float _period;

    private void Awake()
    {
        _mover = GetComponent<PhysicsMover>();
        _mover.MoverController = this;
    }

    private void Start()
    {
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

    public void UpdateMovement(out Vector3 goalPosition, out Quaternion goalRotation, float deltaTime)
    {
        goalRotation = transform.rotation;
        if (_period <= 0.0001f)
        {
            goalPosition = _startPosition;
            return;
        }

        LevelManager level = LevelManager.Instance;
        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += deltaTime;

        // Ping-pong along Travel with optional end pauses and smooth easing
        float t = Mathf.Repeat(_time + TimeOffset, _period);
        float progress;

        if (t < _travelTime) progress = t / _travelTime;
        else if (t < _travelTime + PauseAtEnds) progress = 1f;
        else if (t < 2f * _travelTime + PauseAtEnds) progress = 1f - (t - _travelTime - PauseAtEnds) / _travelTime;
        else progress = 0f;

        if (SmoothEnds) progress = Mathf.SmoothStep(0f, 1f, progress);
        goalPosition = _startPosition + Travel * progress;
    }

    public void CommitState() => _committedTime = _time;
    public void ResetObject() => _time = _committedTime;
}