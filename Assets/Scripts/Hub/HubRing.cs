using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;

// HubRing: one travel ring of the hub. Jump into a lit ring, come out of another one.
//
//   NOT SHOWN  its race is not won yet, or a race is running
//   WAKING     once, when the player is back in the hub after winning the race: it appears and the light runs around it
//   LIT        gold, with small arcs. It is small from far and grows when the ball comes near (only the look: see Size)
//
// THE END OF ITS RACE: HubRace shows it during the race, above the big spark. Born() the first time (then it never wakes up again),
// ComeBack() when it was won before. It cannot catch the ball before the race is over.
//
// Race empty = always lit, or with "After Any Race" (the lobby, the shop): nothing until one hub race is won, then lit, with no animation.
// A new ring is only one more object: every ring adds itself to All.
// The catch zone is a distance from the middle, not a collider: a hidden ring has nothing that could trigger.
//
// THE TRIP belongs to HubMap: a ring only says when a ball jumps in (HubMap.Open), and throws the ball out when asked (ThrowOut), to "Landing":
// the speed is worked out from the real gravity, so moving Landing by hand is enough to change the throw.
// Made by Elemento > Hub > Build Travel Rings.
[DefaultExecutionOrder(100)]   // after HubRace (hidden in the same frame as the race starts), HubVoidFade and HubMap (the ball has just been moved)
[DisallowMultipleComponent]
public class HubRing : MonoBehaviour
{
    public static readonly List<HubRing> All = new List<HubRing>();

    [Header("What it is")]
    [Tooltip("Unique. Used to remember the last ring.")]
    public string Id = "FIRE";
    [Tooltip("The ring of the lobby: every other ring leads to it. Only one.")]
    public bool IsLobby;
    [Tooltip("The race that must be won. Empty = always lit (see After Any Race).")]
    public HubRaceData Race;
    [Tooltip("Only with Race empty: nothing is shown until ONE race of the hub is won, whatever the world (a HubRacePortal in the scene).")]
    public bool AfterAnyRace;
    [Tooltip("Nothing is shown before this lock is revealed. Found by itself (Race > Lock Id) if empty.")]
    public HubLock Lock;

    [Header("Parts (in the prefab)")]
    [Tooltip("What turns and changes size. The rest never moves.")]
    public Transform Look;
    public Renderer Ring;
    public Renderer Arcs;
    [Tooltip("A short burst when the ring wakes up and when a ball goes through. Nothing the rest of the time.")]
    public ParticleSystem Burst;
    [Tooltip("The ball stands here (its feet) before it is thrown. Its blue arrow = where the ball and the camera look.")]
    public Transform Exit;
    [Tooltip("On the floor, at least 3.5 units from the middle: the ball is thrown here, and a later fall comes back here.")]
    public Transform Landing;

    [Header("Size (only the look, the catch zone never changes)")]
    [Tooltip("Width of the ring in its mesh, tube included. Do not change it without a new mesh.")]
    [Min(0.1f)] public float MeshSize = 3.5f;
    [Tooltip("Width when the ball is far (units).")]
    [Min(0.1f)] public float SmallSize = 1.2f;
    [Tooltip("Width when the ball is near (units).")]
    [Min(0.1f)] public float FullSize = 3.5f;
    [Tooltip("It starts to grow when the ball is closer than this to the middle (units).")]
    [Min(0.1f)] public float GrowStart = 12f;
    [Tooltip("It has its full size from here (units).")]
    [Min(0f)] public float GrowEnd = 6f;
    [Tooltip("Seconds the size is late on the ball. Very small: it must be full before a running ball gets there. 0 = no delay.")]
    [Min(0f)] public float GrowSmoothing = 0.05f;

    [Header("Look")]
    [Tooltip("It turns on itself: degrees per second.")]
    public float Spin = 40f;
    [Tooltip("Flash when a ball goes through and when the ring wakes up. Always 0 when Flashes is OFF in the Options.")]
    [Range(0f, 3f)] public float FlashLight = 1.2f;
    [Min(0.05f)] public float FlashTime = 0.35f;
    [Tooltip("While it holds a ball or charges: it turns this many times faster.")]
    [Min(1f)] public float ChargeSpin = 9f;
    [Tooltip("While it holds a ball or charges: its light rises by this much.")]
    [Range(0f, 3f)] public float ChargeLight = 0.9f;

    [Header("Waking up (once)")]
    [Tooltip("Seconds after the ball is back on the floor.")]
    [Min(0f)] public float WakeDelay = 0.8f;
    [Tooltip("Seconds for the light to run around the ring.")]
    [Min(0.1f)] public float WakeTime = 1f;

    [Header("Catching the ball")]
    [Tooltip("The middle of the ball must be this close to the middle of the ring (units).")]
    [Min(0.1f)] public float CatchRadius = 1.3f;
    [Tooltip("After a ball came out: it must have landed AND be this far from the middle before the ring can catch again (units).")]
    [Min(0.5f)] public float RearmDistance = 3f;

    [Header("Coming out")]
    [Tooltip("Speed upward of the throw. More = a higher and longer flight. The rest is worked out from Landing.")]
    [Min(0f)] public float ThrowUp = 0f;

    private enum Power { Dead, Waking, Lit }
    private Power _power;
    private float _wake;             // seconds, below 0 = still waiting
    private bool _shown;
    private bool _racing;
    private bool _inRace;            // HubRace shows it: the race has just been won
    private float _wakeSpeed = 1f;   // it is born faster than it wakes up
    private bool _raced;             // a race has started: look at the save again when it is over
    private bool _armed = true;      // false = a ball just came out of it
    private bool _hold;              // full size until the ball that came out has landed
    private float _size;
    private float _flash;
    private float _charge;           // asked by HubMap, 0 to 1
    private float _charged;          // what is drawn: a little late, so it calms down softly
    private bool _dirty = true;      // the shaders need new values
    private bool _ready;

    private HubRacePortal[] _portals = new HubRacePortal[0];
    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _motor;
    private Vector3 _lastBall;
    private MaterialPropertyBlock _block;

    // the last ring he left that is not the lobby (until the game closes)
    public static string LastId { get; private set; } = "";

    private static readonly int PowerId = Shader.PropertyToID("_Power");
    private static readonly int WakeId = Shader.PropertyToID("_Wake");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int CalmId = Shader.PropertyToID("_Calm");

    private const float MaxStep = 3f;      // the ball moved more than this in one frame: it was teleported, it did not cross the ring

    public Vector3 Middle => transform.position;
    public bool IsLit => _shown && _power == Power.Lit;
    public bool IsShown => _shown;
    public bool IsWaking => _shown && _power == Power.Waking && _wake >= 0f;
    public bool IsWon => _power == Power.Lit;    // it was born, or woke up, or was won before
    public bool IsArmed => _armed;
    public float CurrentSize => _size;     // width drawn now (units)

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        LastId = "";
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        if (Look == null || Ring == null || Arcs == null || Exit == null || Landing == null)
        {
            Debug.LogWarning("HubRing '" + name + "': a part is missing (Look, Ring, Arcs, Exit or Landing).", this);
            enabled = false;
            return;
        }

        if (Race != null && Lock == null)
        {
            foreach (HubLock hubLock in FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hubLock.Id == Race.LockId) Lock = hubLock;

            if (Lock == null) Debug.LogWarning("HubRing '" + name + "': no HubLock with the Id '" + Race.LockId + "', the ring stays hidden.", this);
        }

        _portals = FindObjectsByType<HubRacePortal>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _player = FindFirstObjectByType<CC_ELEMENTO>();
        if (_player != null)
        {
            _motor = _player.GetComponent<KinematicCharacterMotor>();
            _lastBall = _player.BallCenterPosition;
        }

        _block = new MaterialPropertyBlock();

        // won before (or nothing to win): lit at once, no animation
        bool won = Race != null ? Race.HasBest : !AfterAnyRace || AnyRaceWon();
        _power = won ? Power.Lit : Power.Dead;
        _shown = Allowed(Racing()) && CanShow();
        _size = WantedSize();
        _ready = true;
        DrawSize();
        DrawLight();
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_ready || _player == null) return;

        float dt = Time.deltaTime;
        _racing = Racing();
        UpdatePower(dt, _racing);
        Rearm();

        Vector3 ball = _player.BallCenterPosition;
        if (CanCatch() && Crossed(_lastBall, ball) && HubMap.Instance != null) HubMap.Instance.Open(this);   // not now = the ball goes through
        _lastBall = ball;

        if (!_shown) return;

        _size = GrowSmoothing > 0f ? Mathf.Lerp(_size, WantedSize(), 1f - Mathf.Exp(-dt / GrowSmoothing)) : WantedSize();
        if (_charged != _charge)
        {
            _charged = Mathf.MoveTowards(_charged, _charge, dt * 4f);
            _dirty = true;
        }
        Look.Rotate(0f, Spin * Mathf.Lerp(1f, ChargeSpin, _charged) * dt, 0f, Space.World);
        DrawSize();

        if (_flash > 0f)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt / FlashTime);
            _dirty = true;
        }
        if (Time.timeScale == 0f) _dirty = true;   // a menu is open: the Flashes option may change there
        if (_dirty) DrawLight();
    }

    private void UpdatePower(float dt, bool racing)
    {
        if (!racing) _inRace = false;

        if (racing) _raced = true;
        else if (_raced)
        {
            // back in the hub, the ball is on the floor. The save is only read here, never every frame.
            _raced = false;
            if (_power == Power.Dead && Race != null && Race.HasBest)
            {
                _power = Power.Waking;
                _wake = -WakeDelay;
            }
            // far from the finish of the race: lit at once, nothing to see
            else if (_power == Power.Dead && Race == null && AnyRaceWon()) _power = Power.Lit;
        }

        bool allowed = Allowed(racing);
        bool appears = false;
        if (_power == Power.Waking)
        {
            if (allowed)
            {
                appears = _wake < 0f;
                _wake += dt * _wakeSpeed;
                appears &= _wake >= 0f;
            }
            // a new race started in the middle of the animation: it was seen, it does not play twice. Before it: it plays after that race
            else
            {
                _power = _wake >= 0f ? Power.Lit : Power.Dead;
                _wakeSpeed = 1f;
            }
        }

        bool shown = allowed && CanShow();
        if (shown != _shown)
        {
            _shown = shown;
            _dirty = true;
            _size = appears ? 0f : WantedSize();   // the new ring grows out of nothing
            if (!shown) DrawLight();
        }

        if (_power != Power.Waking || !_shown) return;

        _dirty = true;
        if (appears) Sfx.PlayAt(SfxType.CableEnter, Middle);
        if (_wake < WakeTime) return;

        _power = Power.Lit;
        _wakeSpeed = 1f;
        Flash();
    }

    // ------------------------------------------------------------------
    // THE END OF ITS RACE (HubRace calls these)
    // ------------------------------------------------------------------
    public static HubRing Of(HubRaceData race)
    {
        for (int i = 0; i < All.Count; i++)
            if (race != null && All[i].Race == race) return All[i];
        return null;
    }

    // Won for the first time: it grows out of nothing, the light runs around it, then it is lit for good
    public void Born(float seconds)
    {
        if (!_ready) return;
        _inRace = true;
        _power = Power.Waking;
        _wake = -0.0001f;   // it appears at its next update
        _wakeSpeed = WakeTime / Mathf.Max(seconds, 0.05f);
    }

    // Won before: complete at once, with one flash
    public void ComeBack()
    {
        if (!_ready) return;
        _inRace = true;
        _power = Power.Lit;
        TakeIn();
    }

    // RETRY
    public void HideInRace()
    {
        _inRace = false;
    }

    // From the suck-in until the ball thrown out by LEAVE has landed (the race is already Off then, but its portal is still moved by it)
    private bool Racing()
    {
        HubRace race = HubRace.Instance;
        if (race != null && race.State != HubRace.RaceState.Off) return true;

        for (int i = 0; i < _portals.Length; i++)
            if (_portals[i] != null && _portals[i].Scripted) return true;

        return false;
    }

    // reads the save: only at the start and when a race is over, never every frame
    private bool AnyRaceWon()
    {
        for (int i = 0; i < _portals.Length; i++)
            if (_portals[i] != null && _portals[i].Data != null && _portals[i].Data.HasBest) return true;

        return false;
    }

    private bool Allowed(bool racing)
    {
        return (!racing || _inRace) && (Race == null || (Lock != null && Lock.IsRevealed));
    }

    // nothing at all in the world before the race is won
    private bool CanShow()
    {
        return _power == Power.Lit || (_power == Power.Waking && _wake >= 0f);
    }

    // ------------------------------------------------------------------
    // THE LOOK
    // ------------------------------------------------------------------
    private float WantedSize()
    {
        if (_player == null) return SmallSize;
        if (_hold) return FullSize;

        float far = Mathf.InverseLerp(GrowEnd, Mathf.Max(GrowStart, GrowEnd + 0.01f), Vector3.Distance(_player.BallCenterPosition, Middle));
        float size = Mathf.Lerp(FullSize, SmallSize, far * far * (3f - 2f * far));
        return _inRace && _power == Power.Waking ? size * Mathf.SmoothStep(0.1f, 1f, _wake / WakeTime * 1.5f) : size;   // born: it opens
    }

    private void DrawSize()
    {
        float scale = _size / MeshSize;
        Look.localScale = new Vector3(scale, scale, scale);
    }

    private void DrawLight()
    {
        _dirty = false;
        bool waking = _power == Power.Waking && _wake >= 0f;
        bool on = _power == Power.Lit || waking;

        Ring.enabled = _shown;
        Arcs.enabled = _shown && on;
        if (!_shown) return;

        // it starts softly, then runs
        float t = waking ? Mathf.Clamp01(_wake / WakeTime) : 1f;
        bool flashes = GameSettings.Flashes;

        _block.SetFloat(PowerId, on ? 1f : 0f);
        _block.SetFloat(WakeId, t * t * (3f - 2f * t));
        _block.SetFloat(FlashId, flashes ? Mathf.Max(_flash * _flash * FlashLight, _charged * _charged * ChargeLight)
                                          : _charged * ChargeLight * 0.3f);   // Flashes OFF: a slow and small rise
        _block.SetFloat(CalmId, flashes ? 0f : 1f);
        Ring.SetPropertyBlock(_block);
        Arcs.SetPropertyBlock(_block);
    }

    private void Flash()
    {
        _flash = 1f;
        _dirty = true;
        if (Burst != null) Burst.Play(true);
    }

    // ------------------------------------------------------------------
    // GOING IN
    // ------------------------------------------------------------------
    private bool CanCatch()
    {
        if (!IsLit || _racing || !_armed || Time.timeScale == 0f) return false;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.IsRunning) return false;
        if (HubMap.Instance != null && HubMap.Instance.IsOpen) return false;

        CharacterState state = _player.CurrentState;
        return state == CharacterState.Default || state == CharacterState.Dashing || state == CharacterState.GroundPound;
    }

    // The way of the ball since the last frame passes through the catch zone (a dash moves half a unit per frame)
    private bool Crossed(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.sqrMagnitude;
        if (length > MaxStep * MaxStep || length < 0.000001f) return (to - Middle).sqrMagnitude < CatchRadius * CatchRadius;

        Vector3 closest = from + way * Mathf.Clamp01(Vector3.Dot(Middle - from, way) / length);
        return (closest - Middle).sqrMagnitude < CatchRadius * CatchRadius;
    }

    // HubMap calls it when the ring has caught the ball
    public void TakeIn()
    {
        Flash();
        Sfx.PlayAt(SfxType.CableEnter, Middle);
    }

    // How much it is charged, from 0 to 1 (HubMap, every frame of the way in and of the way out)
    public void SetCharge(float amount)
    {
        _charge = Mathf.Clamp01(amount);
    }

    // The ball has really left through this ring
    public void Remember()
    {
        if (!IsLobby) LastId = Id;
    }

    // ------------------------------------------------------------------
    // COMING OUT (HubMap calls it)
    // ------------------------------------------------------------------
    // A ball will come out: the ring has its full size at once (the light still hides the picture)
    public void Expect()
    {
        _armed = false;
        _size = FullSize;
        _dirty = true;
    }

    // The ball is there: flash, sparks and sound
    public void Discharge()
    {
        Flash();
        Sfx.PlayAt(SfxType.CableExit, Middle);
    }

    public bool HasLanded => _motor != null && _motor.GroundingStatus.IsStableOnGround;

    // What was done so far is kept, and a later fall comes back to the floor in front of this ring
    public void ThrowOut()
    {
        _armed = false;
        _hold = true;
        _size = FullSize;
        _dirty = true;

        HubTravel.Place(_player, Exit);
        if (RespawnManager.Instance != null) RespawnManager.Instance.SetReturnPoint(Landing.position, Landing.rotation);
        _motor.BaseVelocity = ThrowVelocity();
        _lastBall = _player.BallCenterPosition;
    }

    // Something ended the trip early: straight on the floor, never in the air over the vortex
    public void PutOnFloor()
    {
        _armed = false;
        HubTravel.Place(_player, Landing);
        _lastBall = _player.BallCenterPosition;
    }

    // The speed that brings the ball from Exit to Landing. The controls are off: Jump counts as released on the way up.
    private Vector3 ThrowVelocity()
    {
        float gravity = Mathf.Max(_player.Gravity.magnitude, 1f);
        float rising = gravity * _player.JumpCutMultiplier, falling = gravity * _player.FallGravityMultiplier;
        float drop = Mathf.Max(Exit.position.y - Landing.position.y + ThrowUp * ThrowUp / (2f * rising), 0.01f);
        float time = ThrowUp / rising + Mathf.Sqrt(2f * drop / falling);

        return Vector3.ProjectOnPlane(Landing.position - Exit.position, Vector3.up) / time + Vector3.up * ThrowUp;
    }

    // Seconds from the throw to the floor, with the top speed of a fall
    public float FlightTime
    {
        get
        {
            if (_player == null) return 0f;
            float gravity = Mathf.Max(_player.Gravity.magnitude, 1f);
            float rising = gravity * _player.JumpCutMultiplier, falling = gravity * _player.FallGravityMultiplier;
            float drop = Mathf.Max(Exit.position.y - Landing.position.y + ThrowUp * ThrowUp / (2f * rising), 0.01f);
            float fast = _player.MaxFallSpeed, before = fast * fast / (2f * falling);   // the way down until the top speed
            float fall = drop <= before ? Mathf.Sqrt(2f * drop / falling) : fast / falling + (drop - before) / fast;
            return ThrowUp / rising + fall;
        }
    }

    private void Rearm()
    {
        if (_armed || !_motor.GroundingStatus.IsStableOnGround) return;
        _hold = false;
        if ((_player.BallCenterPosition - Middle).sqrMagnitude > RearmDistance * RearmDistance) _armed = true;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.82f, 0.25f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, CatchRadius);
        if (Landing == null) return;
        Gizmos.DrawLine(transform.position, Landing.position + Vector3.up * 0.5f);
        Gizmos.DrawWireSphere(Landing.position + Vector3.up * 0.5f, 0.5f);
    }
#endif
}
