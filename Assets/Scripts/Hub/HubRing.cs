using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;

// HubRing: one travel ring of the hub. Jump into a lit ring, come out of another one.
//
//   NOT SHOWN  its world is not revealed yet (same rule as the race vortex), or a race is running
//   DEAD       small and grey, nothing catches the ball
//   WAKING     once, when the player is back in the hub after winning the race: the light runs around the ring
//   LIT        gold, with small arcs. It is small from far and grows when the ball comes near (only the look: see Size)
//
// Race empty = always lit (the lobby, the shop). A new ring is only one more object: every ring adds itself to All.
// The catch zone is a distance from the middle, not a collider: a dead or hidden ring has nothing that could trigger.
//
// THE TRIP uses the fade of HubVoidFade. In the dark the ball is held in the middle of the other ring, then it is thrown to "Landing":
// the speed is worked out from the real gravity, so moving Landing by hand is enough to change the throw.
// Made by Elemento > Hub > Build Travel Rings.
[DefaultExecutionOrder(100)]   // after HubRace (hidden in the same frame as the race starts) and HubVoidFade (the ball has just been moved)
[DisallowMultipleComponent]
public class HubRing : MonoBehaviour
{
    public static readonly List<HubRing> All = new List<HubRing>();

    [Header("What it is")]
    [Tooltip("Unique. Used to remember the last ring.")]
    public string Id = "FIRE";
    [Tooltip("The ring of the lobby: every other ring leads to it. Only one.")]
    public bool IsLobby;
    [Tooltip("The race that must be won. Empty = always lit.")]
    public HubRaceData Race;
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
    [Tooltip("Width when the ball is far, and always when the ring is dead (units).")]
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
    [Tooltip("Color of the dark dip during the trip.")]
    public Color TripColor = new Color(1f, 0.82f, 0.25f);

    private enum Power { Dead, Waking, Lit }
    private Power _power;
    private float _wake;             // seconds, below 0 = still waiting
    private bool _shown;
    private bool _raced;             // a race has started: look at the save again when it is over
    private bool _armed = true;      // false = a ball just came out of it
    private bool _hold;              // full size until the ball that came out has landed
    private float _size;
    private float _flash;
    private bool _dirty = true;      // the shaders need new values
    private bool _ready;

    private HubRacePortal[] _portals = new HubRacePortal[0];
    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _motor;
    private Vector3 _lastBall;
    private MaterialPropertyBlock _block;

    private enum Trip { None, Dark, Held }
    private Trip _trip;              // on the ring the ball is going TO
    private System.Action _throw;    // made once: no garbage

    private static string s_lastId = "";   // the last ring taken to the lobby (until the game closes)

    private static readonly int PowerId = Shader.PropertyToID("_Power");
    private static readonly int WakeId = Shader.PropertyToID("_Wake");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int CalmId = Shader.PropertyToID("_Calm");

    private const float MaxStep = 3f;      // the ball moved more than this in one frame: it was teleported, it did not cross the ring

    public Vector3 Middle => transform.position;
    public bool IsLit => _shown && _power == Power.Lit;
    public bool IsShown => _shown;
    public bool IsWaking => _shown && _power == Power.Waking && _wake >= 0f;
    public bool IsArmed => _armed;
    public float CurrentSize => _size;     // width drawn now (units)

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        s_lastId = "";
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (_trip != Trip.None) DropBall();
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
        _throw = Throw;

        // won before (or no race): lit at once, no animation
        _power = Race == null || Race.HasBest ? Power.Lit : Power.Dead;
        _shown = CanShow(Racing());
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
        UpdatePower(dt);
        if (_trip != Trip.None) UpdateArrival();
        Rearm();

        Vector3 ball = _player.BallCenterPosition;
        if (CanCatch() && Crossed(_lastBall, ball)) Leave();
        _lastBall = ball;

        if (!_shown) return;

        _size = GrowSmoothing > 0f ? Mathf.Lerp(_size, WantedSize(), 1f - Mathf.Exp(-dt / GrowSmoothing)) : WantedSize();
        Look.Rotate(0f, Spin * dt, 0f, Space.World);
        DrawSize();

        if (_flash > 0f)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt / FlashTime);
            _dirty = true;
        }
        if (Time.timeScale == 0f) _dirty = true;   // a menu is open: the Flashes option may change there
        if (_dirty) DrawLight();
    }

    private void UpdatePower(float dt)
    {
        bool racing = Racing();
        bool shown = CanShow(racing);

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
        }

        if (shown != _shown)
        {
            _shown = shown;
            _dirty = true;
            _size = WantedSize();

            // a new race started in the middle of the animation: it was seen, it does not play twice
            if (!shown && _power == Power.Waking) _power = Power.Lit;
            if (!shown) DrawLight();
        }

        if (_power != Power.Waking || !_shown) return;

        bool waited = _wake < 0f;
        _wake += dt;
        if (_wake < 0f) return;

        _dirty = true;
        if (waited) Sfx.PlayAt(SfxType.CableEnter, Middle);
        if (_wake < WakeTime) return;

        _power = Power.Lit;
        Flash();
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

    private bool CanShow(bool racing)
    {
        return !racing && (Race == null || (Lock != null && Lock.IsRevealed));
    }

    // ------------------------------------------------------------------
    // THE LOOK
    // ------------------------------------------------------------------
    private float WantedSize()
    {
        if (_power == Power.Dead || (_power == Power.Waking && _wake < 0f) || _player == null) return SmallSize;
        if (_hold) return FullSize;

        float far = Mathf.InverseLerp(GrowEnd, Mathf.Max(GrowStart, GrowEnd + 0.01f), Vector3.Distance(_player.BallCenterPosition, Middle));
        return Mathf.Lerp(FullSize, SmallSize, far * far * (3f - 2f * far));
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
        _block.SetFloat(FlashId, flashes ? _flash * _flash * FlashLight : 0f);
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
        if (!IsLit || !_armed || _trip != Trip.None || Time.timeScale == 0f) return false;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.IsRunning) return false;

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

    private void Leave()
    {
        HubRing to = Destination();
        if (to == null || HubVoidFade.Instance == null) return;

        // false = not now (an unlock shot, the title): the ball simply goes through
        if (!HubVoidFade.Instance.TravelTo(to.Exit, to.TripColor, to._throw)) return;

        if (!IsLobby) s_lastId = Id;
        to._trip = Trip.Dark;
        to._armed = false;
        Flash();
        Sfx.PlayAt(SfxType.CableEnter, Middle);
    }

    // Before the map (step R2): a world or the shop leads to the lobby. The lobby leads to the last ring used, or to the shop.
    private HubRing Destination()
    {
        HubRing always = null;
        for (int i = 0; i < All.Count; i++)
        {
            HubRing ring = All[i];
            if (ring == this || !ring.IsLit) continue;
            if (!IsLobby)
            {
                if (ring.IsLobby) return ring;
                continue;
            }
            if (ring.Id == s_lastId) return ring;
            if (ring.Race == null) always = ring;
        }
        return always;
    }

    // ------------------------------------------------------------------
    // COMING OUT (on the ring the ball goes to)
    // ------------------------------------------------------------------
    private void UpdateArrival()
    {
        HubVoidFade fade = HubVoidFade.Instance;
        bool running = fade != null && fade.IsRunning;

        if (_trip == Trip.Dark)
        {
            if (_player.CurrentState == CharacterState.Dead && running) return;   // still leaving the other ring
            if (!running)
            {
                DropBall();   // the trip was cut short
                return;
            }

            // HubVoidFade has just put the ball at Exit, in the dark, with the camera behind it. A later fall comes back to the floor.
            _trip = Trip.Held;
            _hold = true;
            _size = FullSize;
            if (RespawnManager.Instance != null) RespawnManager.Instance.SetReturnPoint(Landing.position, Landing.rotation);
            _player.BeginScriptedExit();
        }

        if (!running)
        {
            DropBall();
            return;
        }
        _player.MoveBallCenterTo(Middle);
    }

    // The fade calls it when the ball starts to come back
    private void Throw()
    {
        if (_trip == Trip.None || _player == null) return;
        _trip = Trip.None;

        _player.Respawn(Exit.position, Exit.rotation, _player.CurrentPower, true);   // it also ends the scripted hold
        _motor.BaseVelocity = ThrowVelocity();
        _lastBall = _player.BallCenterPosition;
        Flash();
        Sfx.PlayAt(SfxType.CableExit, Middle);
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

    // Something ended the trip early: never leave the ball held in the air, or falling into the vortex under the ring
    private void DropBall()
    {
        _trip = Trip.None;
        if (_player == null || Landing == null || !_player.gameObject.scene.isLoaded) return;
        if (_player.CurrentState == CharacterState.Dead) return;   // it did not leave the other ring: HubVoidFade gives it back
        HubTravel.Place(_player, Landing);
    }

    private void Rearm()
    {
        if (_armed || _trip != Trip.None || !_motor.GroundingStatus.IsStableOnGround) return;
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
