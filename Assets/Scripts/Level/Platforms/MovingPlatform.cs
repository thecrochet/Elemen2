using KinematicCharacterController;
using UnityEngine;

// A platform that moves. The character rides on it (the KCC asset carries him).
//
// TWO MODES (pick in the Inspector):
//   - Loop     : goes back and forth forever (the classic moving platform)
//   - Elevator : waits at its start. When the ball STANDS on it, it shakes for "Start Delay",
//                goes to the end once, then (pick "At End"): stays there, comes back when nobody is on it,
//                or works as a shuttle (land on it again after leaving it = it carries you back).
//
// SETUP: put the PhysicsMover component (from the KCC asset) AND this script on the platform.
// The platform needs a normal (non-trigger) Collider. Do NOT put a Rigidbody yourself:
// PhysicsMover adds it.
// For the Elevator feedback, the mesh must be on a CHILD (assign it to "Visual") with NO collider:
// only the mesh shakes and bumps, the collider never does, so the ride stays perfectly smooth.
//
// FAIRNESS: the platform follows the LEVEL CLOCK, like every other saved object:
//   - it only moves while the level clock runs (so it waits for your first input after a respawn)
//   - after a death it goes back to where it was when you reached the last checkpoint
// So every retry shows exactly the same platform timing (pillar 2: instant, consistent retries).
//
// Don't put a checkpoint or a spawn point on a moving platform.
[RequireComponent(typeof(PhysicsMover))]
public class MovingPlatform : MonoBehaviour, IMoverController, IResettable
{
    public enum PlatformMode
    {
        Loop,       // back and forth forever
        Elevator    // moves only when the ball stands on it
    }

    public enum ElevatorEndBehaviour
    {
        StayAtEnd,          // one trip, then it stays at the end (until a death resets it)
        ReturnWhenEmpty,    // comes back to the start once nobody has been on it for "Return Delay"
        ShuttleBothWays     // stays at the end. When the ball LEAVES it (jump or walk off) and lands on it again,
                            // it carries him back to the start (B to A). Same at the start: A to B. Forever.
    }

    // Loop = always moving. Elevator = waits for the ball.
    public PlatformMode Mode = PlatformMode.Loop;

    // Where the platform goes, relative to where you placed it (in world units)
    public Vector3 Travel = new Vector3(6f, 0f, 0f);

    // Speed in units per second
    public float Speed = 4f;

    // Loop: seconds spent waiting at each end
    public float PauseAtEnds = 0.3f;

    // Slow down gently at the ends (off = constant speed, easier to read for precise jumps)
    public bool SmoothEnds = false;

    // Loop: shifts the platform in its cycle (use it to make two platforms go in turns), in seconds
    public float TimeOffset = 0f;

    [Header("Elevator (only used when Mode = Elevator)")]
    // Seconds between landing on it and the departure (the mesh shakes during this time). 0 = leaves right away
    public float StartDelay = 0.25f;

    // What it does once it reaches the end
    public ElevatorEndBehaviour AtEnd = ElevatorEndBehaviour.ReturnWhenEmpty;

    // ReturnWhenEmpty: seconds with nobody on it before it goes back
    public float ReturnDelay = 1f;

    // Speed when coming back (0 = same as Speed)
    public float ReturnSpeed = 0f;

    [Header("Elevator feedback")]
    // The mesh child (no collider on it). Empty = no shake and no bump, sounds still play.
    public Transform Visual;

    // How far the mesh shakes during the Start Delay, in units (0 = no shake)
    public float StartShake = 0.06f;

    // How far the mesh overshoots when it arrives (a little "clunk"), in units (0 = no bump)
    public float ArriveBump = 0.12f;

    // How long the arrival clunk lasts, in seconds
    public float ArriveBumpTime = 0.2f;

    // Bump also when it gets back to the start (ReturnWhenEmpty)
    public bool BumpOnReturn = true;

    // Off = the elevator is silent
    public bool PlaySounds = true;

    // Played when the ball lands on it and the countdown starts
    public SfxType StartSound = SfxType.StompWarn;

    // Played when it reaches the end
    public SfxType ArriveSound = SfxType.StompImpact;

    // Optional: ParticleSystems (Play On Awake OFF, Looping OFF), children of the platform
    public ParticleSystem StartEffect;
    public ParticleSystem ArriveEffect;

    [Header("Direction arrow (Elevator)")]
    // A child of the platform (NOT of Visual) whose shape points to its local RIGHT (+X), no collider.
    // The script turns it to show where the NEXT ride goes. It is aimed from Travel, so it follows
    // any Travel set by the sketcher or in the Inspector. Hidden in Loop mode.
    public Transform DirectionArrow;

    // Degrees per second when the arrow turns around (shuttle). 0 = flips instantly
    public float ArrowTurnSpeed = 900f;

    // StayAtEnd: hide the arrow once the one trip is done (there is no next ride)
    public bool HideArrowWhenDone = true;

    // Optional: the Quad that uses the "Elemento/ElevatorArrow" shader. The script sends it a "Boost":
    // the light wave speeds up while the platform shakes, and calms down during the ride.
    public Renderer ArrowRenderer;

    // How fast the arrow's Boost follows the platform (bigger = snappier)
    public float ArrowBoostResponse = 6f;

    // Boost while the platform is moving (0..1). The shake always goes up to 1.
    [Range(0f, 1f)] public float ArrowBoostWhileMoving = 0.5f;

    private enum ElevatorState
    {
        WaitingAtStart,
        Departing,      // the ball is on it, counting the Start Delay (towards the end)
        GoingOut,
        DepartingBack,  // ShuttleBothWays: the ball is on it at the end, counting the Start Delay (towards the start)
        AtEnd,
        Returning
    }

    private PhysicsMover _mover;
    private Vector3 _startPosition;
    private Quaternion _startRotation;

    // Loop
    private float _time;            // the platform's own clock
    private float _committedTime;   // the "save": the clock at the last checkpoint
    private float _travelTime;      // seconds to go from one end to the other
    private float _period;          // seconds for a full round trip

    // Elevator
    private ElevatorState _state = ElevatorState.WaitingAtStart;
    private float _progress;        // 0 = start, 1 = end
    private float _timer;
    private bool _mustLeaveFirst;   // ShuttleBothWays: the ball arrived ON it, so he must leave it once before the next trip
    private ElevatorState _committedState;
    private float _committedProgress;
    private float _committedTimer;
    private bool _committedMustLeave;

    // Feedback (visual only, never saved)
    private Vector3 _visualStart;
    private float _bumpTimer;       // counts down during the arrival clunk
    private Vector3 _bumpDirection; // the direction the platform was moving when it arrived
    private Vector3 _arrowStart;
    private float _arrowBoost;
    private MaterialPropertyBlock _arrowBlock;
    private static readonly int BoostId = Shader.PropertyToID("_Boost");

    private void Start()
    {
        _mover = GetComponent<PhysicsMover>();
        _startPosition = transform.position;
        _startRotation = transform.rotation;

        float distance = Travel.magnitude;
        _travelTime = (Speed > 0.01f && distance > 0.001f) ? distance / Speed : 0f;
        _period = 2f * (_travelTime + PauseAtEnds);

        if (Visual != null)
            _visualStart = Visual.localPosition;

        if (DirectionArrow != null)
        {
            _arrowStart = DirectionArrow.localPosition;
            SnapArrow();
        }

        // tell the mover that this script decides its movement
        _mover.MoverController = this;

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Called by the KCC asset on every simulation step: "where should the platform be now?"
    public void UpdateMovement(out Vector3 goalPosition, out Quaternion goalRotation, float deltaTime)
    {
        goalRotation = _startRotation;

        // the platform only moves while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;
        bool clockRuns = level == null || level.IsClockRunning || level.IsFinished;

        float progress = Mode == PlatformMode.Elevator
            ? StepElevator(clockRuns ? deltaTime : 0f)
            : StepLoop(clockRuns ? deltaTime : 0f);

        if (SmoothEnds)
            progress = Mathf.SmoothStep(0f, 1f, progress);

        goalPosition = _startPosition + Travel * progress;
    }

    // ---------- LOOP ----------
    private float StepLoop(float deltaTime)
    {
        _time += deltaTime;

        if (_period <= 0.0001f)
            return 0f;

        // where are we in the round trip?
        float t = Mathf.Repeat(_time + TimeOffset, _period);

        if (t < _travelTime)
            return t / _travelTime;                                     // going to the end
        if (t < _travelTime + PauseAtEnds)
            return 1f;                                                  // waiting at the end
        if (t < 2f * _travelTime + PauseAtEnds)
            return 1f - (t - _travelTime - PauseAtEnds) / _travelTime;  // coming back
        return 0f;                                                      // waiting at the start
    }

    // ---------- ELEVATOR ----------
    private float StepElevator(float deltaTime)
    {
        if (deltaTime <= 0f)
            return _progress;

        float distance = Travel.magnitude;
        if (distance < 0.001f || Speed <= 0.01f)
            return _progress;

        bool ridden = IsRidden();

        // ShuttleBothWays: jumping or stepping off once "re-arms" the elevator
        if (!ridden)
            _mustLeaveFirst = false;

        bool boarded = ridden && !_mustLeaveFirst;
        bool shuttle = AtEnd == ElevatorEndBehaviour.ShuttleBothWays;

        float outStep = Speed / distance * deltaTime;
        float backSpeed = ReturnSpeed > 0.01f ? ReturnSpeed : Speed;
        float backStep = backSpeed / distance * deltaTime;

        switch (_state)
        {
            case ElevatorState.WaitingAtStart:
                if (boarded)
                {
                    _state = ElevatorState.Departing;
                    _timer = StartDelay;
                    OnStart();
                }
                break;

            case ElevatorState.Departing:
                // the ball jumped off before the departure: wait again
                if (!ridden)
                {
                    _state = ElevatorState.WaitingAtStart;
                    break;
                }

                _timer -= deltaTime;
                if (_timer <= 0f)
                    _state = ElevatorState.GoingOut;
                break;

            case ElevatorState.GoingOut:
                // once it leaves, it finishes the trip even if the ball jumps off
                _progress += outStep;
                if (_progress >= 1f)
                {
                    _progress = 1f;
                    _state = ElevatorState.AtEnd;
                    _timer = ReturnDelay;
                    _mustLeaveFirst = ridden;   // arrived with the ball on it: he must leave before the ride back
                    OnArrive(Travel, true);
                }
                break;

            case ElevatorState.AtEnd:
                if (AtEnd == ElevatorEndBehaviour.StayAtEnd)
                    break;

                if (shuttle)
                {
                    // waits at the end until the ball lands on it again
                    if (boarded)
                    {
                        _state = ElevatorState.DepartingBack;
                        _timer = StartDelay;
                        OnStart();
                    }
                    break;
                }

                // counts only while nobody is on it
                if (ridden)
                {
                    _timer = ReturnDelay;
                    break;
                }

                _timer -= deltaTime;
                if (_timer <= 0f)
                    _state = ElevatorState.Returning;
                break;

            case ElevatorState.DepartingBack:
                // the ball jumped off before the departure: wait again at the end
                if (!ridden)
                {
                    _state = ElevatorState.AtEnd;
                    break;
                }

                _timer -= deltaTime;
                if (_timer <= 0f)
                    _state = ElevatorState.Returning;
                break;

            case ElevatorState.Returning:
                // ReturnWhenEmpty only: the ball lands on it while it comes back empty,
                // so it turns around and goes out again (a shuttle is already carrying him back)
                if (!shuttle && ridden)
                {
                    _state = ElevatorState.GoingOut;
                    OnStart();
                    break;
                }

                _progress -= backStep;
                if (_progress <= 0f)
                {
                    _progress = 0f;
                    _state = ElevatorState.WaitingAtStart;

                    if (shuttle)
                    {
                        _mustLeaveFirst = ridden;   // arrived with the ball on it: he must leave before the next ride
                        OnArrive(-Travel, true);    // a real ride: clunk + sound
                    }
                    else if (BumpOnReturn)
                    {
                        OnArrive(-Travel, false);   // empty return: clunk only
                    }
                }
                break;
        }

        return _progress;
    }

    // True when a character is standing on this platform (the KCC tells us what it is attached to)
    private bool IsRidden()
    {
        Rigidbody body = _mover.Rigidbody;
        var motors = KinematicCharacterSystem.CharacterMotors;

        for (int i = 0; i < motors.Count; i++)
        {
            if (motors[i].AttachedRigidbody == body)
                return true;
        }

        return false;
    }

    // ---------- FEEDBACK ----------
    // where the platform is right now (the transform can lag one step behind the mover)
    private Vector3 CurrentPosition => _startPosition + Travel * _progress;

    private void OnStart()
    {
        if (PlaySounds)
            Sfx.PlayAt(StartSound, CurrentPosition);

        if (StartEffect != null)
            StartEffect.Play();
    }

    private void OnArrive(Vector3 direction, bool withSound)
    {
        _bumpTimer = ArriveBumpTime;
        _bumpDirection = direction.normalized;

        if (withSound && PlaySounds)
            Sfx.PlayAt(ArriveSound, CurrentPosition);

        if (withSound && ArriveEffect != null)
            ArriveEffect.Play();
    }

    // Moves ONLY the mesh child and the arrow, after everything else: the collider and the ride are never affected
    private void LateUpdate()
    {
        if (Mode != PlatformMode.Elevator)
            return;

        // game paused: freeze the mesh where it is
        if (Time.deltaTime <= 0f)
            return;

        Vector3 offset = FeedbackOffset();

        if (Visual != null)
            Visual.localPosition = _visualStart + offset;

        if (DirectionArrow != null)
        {
            // the arrow shakes and clunks with the platform, and turns towards the next ride
            DirectionArrow.localPosition = _arrowStart + offset;

            Quaternion target = ArrowRotation();
            DirectionArrow.localRotation = ArrowTurnSpeed > 0f
                ? Quaternion.RotateTowards(DirectionArrow.localRotation, target, ArrowTurnSpeed * Time.deltaTime)
                : target;

            SetArrowVisible(ArrowShouldShow());
        }

        if (ArrowRenderer != null)
        {
            _arrowBoost = Mathf.MoveTowards(_arrowBoost, ArrowBoostTarget(), ArrowBoostResponse * Time.deltaTime);
            SendArrowBoost();
        }
    }

    // ---------- DIRECTION ARROW ----------
    // 0 = waiting, up to 1 while it shakes before leaving, "ArrowBoostWhileMoving" during the ride
    private float ArrowBoostTarget()
    {
        switch (_state)
        {
            case ElevatorState.Departing:
            case ElevatorState.DepartingBack:
                return StartDelay > 0.01f ? Mathf.Lerp(0.5f, 1f, 1f - Mathf.Clamp01(_timer / StartDelay)) : 1f;
            case ElevatorState.GoingOut:
            case ElevatorState.Returning:
                return ArrowBoostWhileMoving;
            default:
                return 0f;
        }
    }

    // MaterialPropertyBlock: each platform has its own Boost without copying the material (no garbage)
    private void SendArrowBoost()
    {
        if (_arrowBlock == null)
            _arrowBlock = new MaterialPropertyBlock();

        ArrowRenderer.GetPropertyBlock(_arrowBlock);
        _arrowBlock.SetFloat(BoostId, _arrowBoost);
        ArrowRenderer.SetPropertyBlock(_arrowBlock);
    }
    // Where the NEXT ride will take the ball
    private Vector3 NextRideDirection()
    {
        bool shuttle = AtEnd == ElevatorEndBehaviour.ShuttleBothWays;

        switch (_state)
        {
            case ElevatorState.AtEnd:
            case ElevatorState.DepartingBack:
            case ElevatorState.Returning:
                return shuttle ? -Travel : Travel;
            default:
                return Travel;
        }
    }

    private bool ArrowShouldShow()
    {
        if (Mode != PlatformMode.Elevator)
            return false;

        bool done = AtEnd == ElevatorEndBehaviour.StayAtEnd && _state == ElevatorState.AtEnd;
        return !(done && HideArrowWhenDone);
    }

    // The arrow's shape points to its local +X: turn it around its local Z (the axis facing the camera)
    private Quaternion ArrowRotation()
    {
        Vector3 dir = Application.isPlaying ? NextRideDirection() : Travel;
        Transform space = DirectionArrow.parent != null ? DirectionArrow.parent : DirectionArrow;
        Vector3 local = space.InverseTransformDirection(dir);

        if (new Vector2(local.x, local.y).sqrMagnitude < 0.0001f)
            return DirectionArrow.localRotation;

        float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        return Quaternion.Euler(0f, 0f, angle);
    }

    private void SnapArrow()
    {
        if (DirectionArrow == null) return;

        DirectionArrow.localRotation = ArrowRotation();
        SetArrowVisible(ArrowShouldShow());
    }

    private void SetArrowVisible(bool visible)
    {
        if (DirectionArrow.gameObject.activeSelf != visible)
            DirectionArrow.gameObject.SetActive(visible);
    }

    // The shake (Start Delay) + the clunk (arrival), in the platform's local space
    private Vector3 FeedbackOffset()
    {
        Vector3 offset = Vector3.zero;

        // SHAKE: grows stronger as the departure gets closer
        bool departing = _state == ElevatorState.Departing || _state == ElevatorState.DepartingBack;
        if (departing && StartShake > 0f)
        {
            float closeness = StartDelay > 0.01f ? 1f - Mathf.Clamp01(_timer / StartDelay) : 1f;
            float amount = StartShake * Mathf.Lerp(0.4f, 1f, closeness);
            offset += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * amount;
        }

        // CLUNK: a little overshoot past the end, then it settles back
        if (_bumpTimer > 0f)
        {
            _bumpTimer -= Time.deltaTime;

            if (ArriveBumpTime > 0.01f && ArriveBump > 0f)
            {
                float t = 1f - Mathf.Clamp01(_bumpTimer / ArriveBumpTime);   // 0 = just arrived, 1 = settled
                float curve = Mathf.Sin(t * Mathf.PI) * (1f - t);
                offset += transform.InverseTransformDirection(_bumpDirection) * (ArriveBump * curve * 2f);
            }
        }

        return offset;
    }

    // SAVE: at the level start and at each checkpoint
    public void CommitState()
    {
        _committedTime = _time;
        _committedState = _state;
        _committedProgress = _progress;
        _committedTimer = _timer;
        _committedMustLeave = _mustLeaveFirst;
    }

    // LOAD: after a death, the platform goes back to its saved moment
    public void ResetObject()
    {
        _time = _committedTime;
        _state = _committedState;
        _progress = _committedProgress;
        _timer = _committedTimer;
        _mustLeaveFirst = _committedMustLeave;

        // the feedback is only visual: clear it
        _bumpTimer = 0f;
        if (Visual != null)
            Visual.localPosition = _visualStart;

        if (DirectionArrow != null)
        {
            DirectionArrow.localPosition = _arrowStart;
            SnapArrow();
        }

        if (ArrowRenderer != null)
        {
            _arrowBoost = 0f;
            SendArrowBoost();
        }
    }

#if UNITY_EDITOR
    // Edit mode: the arrow follows Travel right away (Inspector, sketcher, Undo)
    private void OnValidate()
    {
        if (Application.isPlaying || DirectionArrow == null)
            return;

        DirectionArrow.localRotation = ArrowRotation();
    }
#endif

#if UNITY_EDITOR
    // Scene view (select the platform): the path, both end points, the end footprint and the trip time
    private void OnDrawGizmosSelected()
    {
        Vector3 start = Application.isPlaying ? _startPosition : transform.position;
        Vector3 end = start + Travel;

        Gizmos.color = Mode == PlatformMode.Elevator
            ? new Color(1f, 0.75f, 0.1f, 0.9f)      // orange = elevator
            : new Color(0.2f, 0.9f, 1f, 0.9f);      // cyan = loop
        Gizmos.DrawLine(start, end);
        Gizmos.DrawWireSphere(start, 0.25f);
        Gizmos.DrawWireSphere(end, 0.25f);

        // where the platform ends up (a box the size of its collider)
        Collider body = GetComponentInChildren<Collider>();

        if (body != null)
            Gizmos.DrawWireCube(body.bounds.center + (start - transform.position) + Travel, body.bounds.size);

        float trip = Speed > 0.01f ? Travel.magnitude / Speed : 0f;
        string label = (Mode == PlatformMode.Elevator ? "ELEVATOR, " : "")
            + "travel " + Travel.magnitude.ToString("0.0") + " u, " + trip.ToString("0.0") + " s one way";
        UnityEditor.Handles.Label(end + Vector3.up * 0.6f, label);
    }
#endif
}