using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// TEMPORAL REFLUX, the Aether power: the ball goes back in time just before it dies.
//
//   1) A death comes (spike, crush, void...) and the ball holds a charge: short slow motion, LB / RB appear.
//   2) Nothing pressed = the normal death. LB or RB = the game freezes and the charge is spent.
//   3) LB goes back (3 seconds at most), RB goes forward. Jump (A) confirms: the ball lives again from there,
//      with the speed it had. That press never makes it jump.
//
// ONLY THE BALL goes back. The platforms, the broken blocks, the switches and the clock stay as they are.
// A switch hit just before the death stays hit: dying on purpose is a puzzle, not a bug.
//
// CHARGES: an Aether gate gives one, back at every new try (two gates add up).
// Once the power is captured (PowerSave, or Cheat Owned Powers > Aether) every try has one without a gate,
// but only in the scenes of "Captured Works In".
//
// SETUP: Elemento > UI > Build Aether Rewind puts it on the Player prefab and links everything. AetherRewindView draws it.
[DisallowMultipleComponent]
[RequireComponent(typeof(CC_ELEMENTO))]
[AddComponentMenu("Elemento/Player/Aether Rewind")]
public class AetherRewind : MonoBehaviour, IResettable
{
    public enum Phase
    {
        Idle,
        Window,      // slow motion: LB / RB or death
        Rewinding,   // frozen: the player chooses a moment
        Resuming     // the ball is back, short slow motion
    }

    public static AetherRewind Instance { get; private set; }

    // true while the player is between life and death. The menu, the restart button and the other deaths wait.
    public static bool IsOpen => Instance != null && (Instance.Current == Phase.Window || Instance.Current == Phase.Rewinding);

    [Header("Buttons")]
    public InputAction BackAction = new InputAction("Rewind Back", InputActionType.Button);
    public InputAction ForwardAction = new InputAction("Rewind Forward", InputActionType.Button);

    [Header("About to die")]
    [Tooltip("Real seconds of slow motion to press LB or RB. Nothing pressed = the normal death.")]
    [Range(0.05f, 1f)] public float WindowTime = 0.3f;

    [Tooltip("Speed of the level during that time (the ball itself stands still).")]
    [Range(0.01f, 1f)] public float WindowTimeScale = 0.1f;

    [Tooltip("A button pressed this many seconds too early still counts.")]
    [Range(0f, 0.5f)] public float EarlyPress = 0.15f;

    [Header("Rewind")]
    [Tooltip("How far back the ball can go, in seconds.")]
    [Range(0.5f, MaxSeconds)] public float MaxRewind = 3f;

    [Tooltip("Seconds of the past per real second while LB or RB is held.")]
    [Range(0.25f, 4f)] public float ScrubSpeed = 1.5f;

    [Header("Starting again")]
    [Tooltip("Real seconds of slow motion after A.")]
    [Range(0f, 1f)] public float ResumeTime = 0.3f;
    [Range(0.05f, 1f)] public float ResumeTimeScale = 0.4f;

    [Header("Where")]
    [Tooltip("The CAPTURED power (no gate) only works in scenes whose name starts with one of these.")]
    public string[] CapturedWorksIn = { "W5_", "BSOD" };

    [Tooltip("Never here, not even with a gate.")]
    public string[] NeverIn = { "SECRET", "HUB", "W0_" };

    [Header("Sounds")]
    public SfxType WindowSound = SfxType.ChargeGain;
    public SfxType RewindSound = SfxType.GravityFlip;
    public SfxType ConfirmSound = SfxType.DashBoost;
    public SfxType RefusedSound = SfxType.MenuDeny;

    [Header("Test (Editor and development builds only)")]
    [Tooltip("One charge at every try, in any level, without a gate.")]
    public bool TestCharge = false;
    [Tooltip("The charge is never spent.")]
    public bool TestUnlimited = false;

    // ------------------------------------------------------------------
    // READ BY THE VIEW
    // ------------------------------------------------------------------
    public Phase Current { get; private set; } = Phase.Idle;
    public CC_ELEMENTO Player { get; private set; }

    // true in the levels made for this power (the HUD keeps its place there, even with no charge)
    public bool WorksHere => _allowedScene && _capturedScene;

    // the path, 0 = oldest moment we can reach, PathCount - 1 = the death
    public int PathCount { get; private set; }
    public float Cursor { get; private set; }               // where the ball is on the path
    public Vector3 PathCenter(int i) => _pathCenter[i];      // middle of the ball
    public bool PathDeadly(int i) => _pathDeadly[i] || _pathSolid[i];

    // was an Aether gate ever crossed? (saved: the HUD shows nothing before that, no spoiler)
    private const string FoundKey = "Aether_Found";
    public static bool Found => SaveFile.GetInt(FoundKey, 0) == 1 || PowerSave.Has(PowerUpType.Aether);

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private const float MaxSeconds = 5f;
    private const float JumpInPath = 3f;       // a bigger step than this between two moments is a teleport, not a movement
    private const float ProbeRadius = 0.36f;   // smaller than the ball, so rolling on a floor is not "inside" it
    private const float ReachRadius = 0.44f;   // for the hazards

    // the memory: a ring that overwrites its oldest moment (made once, nothing is created while playing)
    private CC_ELEMENTO.RewindState[] _ring;
    private int _next;
    private int _count;

    // the path of this rewind (oldest first)
    private CC_ELEMENTO.RewindState[] _path;
    private Vector3[] _pathCenter;
    private bool[] _pathDeadly;
    private bool[] _pathSolid;

    private static readonly Collider[] Hits = new Collider[16];

    private readonly List<ElementGate> _gates = new List<ElementGate>(4);        // crossed in this try
    private readonly List<ElementGate> _savedGates = new List<ElementGate>(4);   // crossed before the checkpoint

    private CapsuleCollider _capsule;
    private InputAction _confirm;
    private bool _allowedScene;
    private bool _capturedScene;
    private bool _firstCharge;       // waits one frame: the level's loadout must be ready
    private bool _dying;             // the real death is being called
    private float _timer;
    private float _lastPress = -10f;
    private float _myTimeScale = 1f;
    private float _hazardCheck;      // after a restart: a hazard we are already inside sends no message, so we look ourselves

    private void Awake()
    {
        Instance = this;
        Player = GetComponent<CC_ELEMENTO>();
        _capsule = GetComponent<CapsuleCollider>();

        int size = Mathf.CeilToInt(MaxSeconds / Mathf.Max(Time.fixedDeltaTime, 0.005f)) + 1;
        _ring = new CC_ELEMENTO.RewindState[size];
        _path = new CC_ELEMENTO.RewindState[size];
        _pathCenter = new Vector3[size];
        _pathDeadly = new bool[size];
        _pathSolid = new bool[size];

        string scene = gameObject.scene.name;
        _allowedScene = !StartsWithOne(scene, NeverIn);
        _capturedScene = StartsWithOne(scene, CapturedWorksIn);

        AddUsualButtons();
    }

    // runs in the Editor when the script is added: the buttons are then visible in the Inspector
    private void Reset()
    {
        AddUsualButtons();
    }

    // only if the Inspector lists are empty
    private void AddUsualButtons()
    {
        AddDefaults(BackAction, "<Gamepad>/leftShoulder", "<Keyboard>/q");
        AddDefaults(ForwardAction, "<Gamepad>/rightShoulder", "<Keyboard>/e");
    }

    private static void AddDefaults(InputAction action, string pad, string key)
    {
        if (action.bindings.Count > 0) return;
        action.AddBinding(pad);
        action.AddBinding(key);
    }

    private static bool StartsWithOne(string scene, string[] list)
    {
        if (list == null) return false;

        for (int i = 0; i < list.Length; i++)
            if (!string.IsNullOrEmpty(list[i]) && scene.StartsWith(list[i], System.StringComparison.OrdinalIgnoreCase)) return true;

        return false;
    }

    private void OnEnable()
    {
        BackAction.Enable();
        ForwardAction.Enable();
    }

    private void OnDisable()
    {
        BackAction.Disable();
        ForwardAction.Disable();

        // never leave the game slow or frozen behind us
        if (Current != Phase.Idle)
        {
            Time.timeScale = 1f;
            Current = Phase.Idle;
        }
    }

    private void Start()
    {
        _confirm = Player.JumpAction != null ? Player.JumpAction.action : null;
        _firstCharge = true;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);

        if (Instance == this)
            Instance = null;
    }

    // ------------------------------------------------------------------
    // CHARGES
    // ------------------------------------------------------------------
    // Called by an Aether gate. false = this gate already gave its charge in this try.
    public bool CrossGate(ElementGate gate)
    {
        if (!_allowedScene || _gates.Contains(gate)) return false;

        _gates.Add(gate);
        Player.SetAetherCharges(Player.AetherCharges + 1);

        if (SaveFile.GetInt(FoundKey, 0) != 1)
        {
            SaveFile.SetInt(FoundKey, 1);
            SaveFile.Save();
        }

        return true;
    }

    private void Refill()
    {
        int charges = _gates.Count;
        if (_capturedScene && Player.OwnsPower(PowerUpType.Aether)) charges++;
        if (!_allowedScene) charges = 0;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (TestCharge && charges == 0) charges = 1;
#endif

        Player.SetAetherCharges(charges);
    }

    // SAVE: the gates crossed before the checkpoint
    public void CommitState()
    {
        _savedGates.Clear();
        _savedGates.AddRange(_gates);
    }

    // LOAD: a new try. The charges are back, the memory is empty (the ball must not go back to its last life).
    public void ResetObject()
    {
        EndSlowMotion();

        _gates.Clear();
        _gates.AddRange(_savedGates);
        _count = 0;
        _hazardCheck = 0f;
        Refill();
    }

    // ------------------------------------------------------------------
    // MEMORY
    // ------------------------------------------------------------------
    private void FixedUpdate()
    {
        if (Current == Phase.Window || Current == Phase.Rewinding) return;

        CharacterState state = Player.CurrentState;
        if (state == CharacterState.Dead || state == CharacterState.Finished) return;

        CheckHazardAfterRestart();
        if (IsOpen || Player.CurrentState == CharacterState.Dead) return;

        // nothing to remember without a charge
        if (Player.AetherCharges <= 0)
        {
            _count = 0;
            return;
        }

        Player.CaptureRewind(ref _ring[_next]);

        // a teleport, a portal: the past behind it is closed
        if (_count > 0)
        {
            int last = (_next - 1 + _ring.Length) % _ring.Length;
            if ((_ring[_next].Position - _ring[last].Position).sqrMagnitude > JumpInPath * JumpInPath)
                _count = 0;
        }

        _next = (_next + 1) % _ring.Length;
        _count = Mathf.Min(_count + 1, _ring.Length);
    }

    // The ball was put back inside a spike: the spike heard nothing (the ball never "entered" it), so we kill it here
    private void CheckHazardAfterRestart()
    {
        if (_hazardCheck <= 0f) return;
        _hazardCheck -= Time.fixedDeltaTime;

        if (IsDeadly(Player.BallCenterPosition) && RespawnManager.Instance != null)
        {
            _hazardCheck = 0f;
            RespawnManager.Instance.KillPlayer();
        }
    }

    // ------------------------------------------------------------------
    // ABOUT TO DIE (called by RespawnManager.KillPlayer)
    // ------------------------------------------------------------------
    // true = the death waits (or is already waiting)
    public bool TakeDeath()
    {
        if (_dying) return false;
        if (IsOpen) return true;

        if (!CanRewind())
        {
            EndSlowMotion();
            return false;
        }

        Current = Phase.Window;
        _timer = WindowTime;
        SetTimeScale(WindowTimeScale);
        Player.HoldForRewind(true);
        Sfx.Play(WindowSound);
        return true;
    }

    private bool CanRewind()
    {
        if (!isActiveAndEnabled || Player.AetherCharges <= 0 || _count < 5) return false;
        if (Player.CurrentState == CharacterState.Dead || Player.CurrentState == CharacterState.Finished) return false;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Elemento.TrailerTools.TrailerReplayManager.IsReplaying) return false;
#endif
        return true;
    }

    private void LetDie()
    {
        EndSlowMotion();
        Player.HoldForRewind(false);

        _dying = true;
        if (RespawnManager.Instance != null) RespawnManager.Instance.KillPlayer();
        _dying = false;
    }

    private void Update()
    {
        if (_firstCharge)
        {
            _firstCharge = false;
            Refill();
        }

        if (BackAction.WasPressedThisFrame() || ForwardAction.WasPressedThisFrame())
            _lastPress = Time.unscaledTime;

        // a long frame must not eat the whole window
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        switch (Current)
        {
            case Phase.Window:
                if (_lastPress >= Time.unscaledTime - (WindowTime - _timer) - EarlyPress)
                {
                    BeginRewind();
                    break;
                }

                _timer -= dt;
                if (_timer <= 0f) LetDie();
                break;

            case Phase.Rewinding:
                // somebody else gave the time back: it stays frozen until the player has chosen
                if (Time.timeScale != 0f) SetTimeScale(0f);
                Scrub(dt);
                break;

            case Phase.Resuming:
                // a menu opened in the slow motion: it owns the time now
                if (!Mathf.Approximately(Time.timeScale, _myTimeScale))
                {
                    Current = Phase.Idle;
                    break;
                }

                _timer -= dt;
                if (_timer <= 0f) EndSlowMotion();
                break;
        }
    }

    // ------------------------------------------------------------------
    // THE REWIND
    // ------------------------------------------------------------------
    private void BeginRewind()
    {
        _lastPress = -10f;
        BuildPath();

        // every moment is inside a wall now (a big block closed the way): there is no way out
        if (!HasFreeSpot())
        {
            LetDie();
            return;
        }

        Current = Phase.Rewinding;
        SetTimeScale(0f);
        Cursor = PathCount - 1;
        Sfx.Play(RewindSound);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (TestUnlimited) return;
#endif
        Player.SetAetherCharges(Player.AetherCharges - 1);
    }

    private void BuildPath()
    {
        int wanted = Mathf.CeilToInt(MaxRewind / Time.fixedDeltaTime) + 1;
        PathCount = Mathf.Min(_count, wanted);

        int first = (_next - PathCount + _ring.Length * 2) % _ring.Length;

        for (int i = 0; i < PathCount; i++)
        {
            _path[i] = _ring[(first + i) % _ring.Length];
            _pathCenter[i] = _path[i].Position + _path[i].Rotation * _capsule.center;

            // the level stands still during the rewind, so looking once is enough
            _pathDeadly[i] = IsDeadly(_pathCenter[i]) || IsOutOfLevel(_path[i].Position.y);
            _pathSolid[i] = IsSolid(_pathCenter[i]);
        }
    }

    private bool HasFreeSpot()
    {
        for (int i = 0; i < PathCount; i++)
            if (!_pathSolid[i]) return true;
        return false;
    }

    private void Scrub(float dt)
    {
        float way = (ForwardAction.IsPressed() ? 1f : 0f) - (BackAction.IsPressed() ? 1f : 0f);

        if (way != 0f)
            Cursor = Mathf.Clamp(Cursor + way * ScrubSpeed * dt / Time.fixedDeltaTime, 0f, PathCount - 1);

        // between two moments, so the ball slides instead of stepping
        int a = Mathf.FloorToInt(Cursor);
        int b = Mathf.Min(a + 1, PathCount - 1);
        Player.ShowRewind(Vector3.Lerp(_path[a].Position, _path[b].Position, Cursor - a), _path[a].Rotation);

        if (_confirm == null || !_confirm.WasPressedThisFrame()) return;

        int spot = Mathf.RoundToInt(Cursor);

        if (_pathSolid[spot])
        {
            Sfx.Play(RefusedSound);
            return;
        }

        Confirm(spot);
    }

    private void Confirm(int spot)
    {
        Player.RestoreRewind(in _path[spot]);

        _count = 0;              // a second rewind starts from here
        _hazardCheck = 0.3f;
        Sfx.Play(ConfirmSound);

        Current = Phase.Resuming;
        _timer = ResumeTime;
        SetTimeScale(ResumeTimeScale);
    }

    // ------------------------------------------------------------------
    // TIME
    // ------------------------------------------------------------------
    private void SetTimeScale(float scale)
    {
        _myTimeScale = scale;
        Time.timeScale = scale;
    }

    private void EndSlowMotion()
    {
        if (Current == Phase.Idle) return;

        Current = Phase.Idle;
        SetTimeScale(1f);
    }

    // ------------------------------------------------------------------
    // WHAT IS AT THIS PLACE?
    // ------------------------------------------------------------------
    private bool IsOutOfLevel(float y)
    {
        RespawnManager respawn = RespawnManager.Instance;
        return respawn != null && (y < respawn.KillY || y > respawn.KillTopY);
    }

    private bool IsDeadly(Vector3 center)
    {
        int count = Physics.OverlapSphereNonAlloc(center, ReachRadius, Hits, ~0, QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            if (Hits[i] == _capsule) continue;

            Hazard hazard = Hits[i].GetComponentInParent<Hazard>();
            if (hazard != null && hazard.isActiveAndEnabled) return true;
        }

        return false;
    }

    private bool IsSolid(Vector3 center)
    {
        int layer = gameObject.layer;
        int count = Physics.OverlapSphereNonAlloc(center, ProbeRadius, Hits, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider c = Hits[i];
            if (c == _capsule || c.transform.IsChildOf(transform)) continue;
            if (Physics.GetIgnoreLayerCollision(layer, c.gameObject.layer)) continue;

            // loose objects are pushed away, one-way platforms let the ball through
            Rigidbody body = c.attachedRigidbody;
            if (body != null && !body.isKinematic) continue;
            if (c.TryGetComponent(out OneWayPlatform _)) continue;

            return true;
        }

        return false;
    }
}
