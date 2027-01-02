using KinematicCharacterController;
using UnityEngine;
using UnityEngine.InputSystem;

// The help items of the shop. All three are used with the D-pad (or the keys 1, 2, 3), by HOLDING the button for a moment.
public enum HelpItem
{
    Checkpoint,   // plants a blue checkpoint where the ball stands. Once per visit of the level, it stays there.
    Shield,       // "Second Half-Life", a switch: absorbs one hit per try
    Reboot        // a switch: once per try, a death puts the ball back on the last solid ground
}

public enum HelpItemState
{
    NotOwned,   // a tiny dot
    Ready,      // cyan
    Active,     // white, double frame: switched on (or planted)
    Used        // grey: comes back at the next try
}

// The logic of the help items. One per level, inside LevelUI.prefab (built by Elemento > UI > Build Help Items).
//
//   A TRY = from a respawn until the next death. The shield and the reboot come back at every new try.
//   HELPED = as soon as an item is on, the run is "helped" (RunIsHelped). Stage 2 will use it: a helped run earns nothing.
//
// It never works in the hub, the tutorial, the bosses and the secret levels.
// RespawnManager asks this script before every death (BlocksDeath) and before every respawn (TryTakeReboot).
[DisallowMultipleComponent]
public class HelpItems : MonoBehaviour
{
    public static HelpItems Instance { get; private set; }

    public enum LevelRule { Automatic, AlwaysAllowed, NeverAllowed }

    [Header("Where")]
    [Tooltip("Automatic = allowed in normal levels. Off in the hub (no LevelManager), the tutorial (Enable Stars off), bosses (a BossSystems object) and secret levels (scene name below).")]
    public LevelRule Allowed = LevelRule.Automatic;

    [Tooltip("A scene whose name starts with this is a secret level.")]
    public string SecretScenePrefix = "SECRET";

    [Header("Buttons (add or change the bindings here)")]
    public InputAction CheckpointButton = new InputAction("Help Checkpoint", InputActionType.Button);
    public InputAction ShieldButton = new InputAction("Help Shield", InputActionType.Button);
    public InputAction RebootButton = new InputAction("Help Reboot", InputActionType.Button);

    [Tooltip("Seconds to hold the button before the item is used.")]
    [Range(0f, 1f)] public float HoldTime = 0.3f;

    [Header("Shield and reboot")]
    [Tooltip("Seconds without damage after the shield breaks.")]
    [Range(0f, 3f)] public float ShieldInvincibleTime = 1f;

    [Tooltip("Seconds without damage after a reboot (a saw may be passing by).")]
    [Range(0f, 3f)] public float RebootInvincibleTime = 0.5f;

    [Header("What counts as solid ground (reboot and planted checkpoint)")]
    [Tooltip("The floor must go on this far on both sides of the ball: never at the very edge.")]
    [Range(0.5f, 2f)] public float EdgeMargin = 0.7f;

    [Tooltip("No hazard closer than this to the ball.")]
    [Range(0f, 4f)] public float HazardMargin = 1.25f;

    [Tooltip("Steeper ground than this is refused, in degrees.")]
    [Range(0f, 45f)] public float MaxSlope = 10f;

    [Header("Looks (filled by the builder)")]
    [Tooltip("The blue ring left by the checkpoint item.")]
    public GameObject PlantedPrefab;

    [Tooltip("The half shell around the ball.")]
    public GameObject ShellPrefab;

    [Tooltip("How fast the shell turns, in degrees per second.")]
    public float ShellSpin = 90f;

    [Header("Sounds (events that already exist in Sfx)")]
    public SfxType PlantSound = SfxType.Checkpoint;
    public SfxType SwitchOnSound = SfxType.ChargeGain;
    public SfxType SwitchOffSound = SfxType.MenuBack;
    public SfxType DenySound = SfxType.MenuDeny;
    public SfxType ShieldBreakSound = SfxType.CrackHit;

    [Header("Testing (Editor only: a build ignores these ticks)")]
    public bool TestOwnCheckpoint = true;
    public bool TestOwnShield = true;
    public bool TestOwnReboot = true;

    // ------------------------------------------------------------------
    // INFO FOR THE HUD
    // ------------------------------------------------------------------
    // false in the hub, the tutorial, the bosses and the secret levels
    public bool IsAllowed { get; private set; }

    // true = an item is on, or was used in this try, or a checkpoint is planted
    public bool RunIsHelped => _planted || _helpedThisTry || _shieldOn || _rebootOn;

    // 0 to 1 while a button is held
    public float HoldProgress(HelpItem item) => _holding == (int)item && HoldTime > 0f ? Mathf.Clamp01(_holdTimer / HoldTime) : 0f;

    // the item was refused (bad ground...): the HUD icon shakes
    public event System.Action<HelpItem> Denied;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private LevelManager _level;
    private RespawnManager _respawn;
    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _motor;

    private bool _planted;
    private bool _shieldOn, _shieldUsed;
    private bool _rebootOn, _rebootUsed;
    private bool _helpedThisTry;

    private int _holding = -1;      // which item is being held (-1 = none)
    private float _holdTimer;
    private bool _waitRelease;      // the hold is done: the button must go up before the next one

    private float _invincibleTimer;

    private bool _hasGround;        // the last solid ground
    private Vector3 _ground;
    private float _nextGroundCheck;
    private Collider _checkedGround;
    private bool _checkedGroundIsFixed;

    private GameObject _shell;
    private LineRenderer[] _shellLines;

    // created once, so nothing is allocated while playing
    private readonly Collider[] _near = new Collider[24];

    private const float GroundCheckStep = 0.1f;

    // ------------------------------------------------------------------
    // START
    // ------------------------------------------------------------------
    private void Awake()
    {
        Instance = this;

        // a component added by hand has no binding yet
        AddDefaults(CheckpointButton, "<Gamepad>/dpad/down", "<Keyboard>/1");
        AddDefaults(ShieldButton, "<Gamepad>/dpad/left", "<Keyboard>/2");
        AddDefaults(RebootButton, "<Gamepad>/dpad/right", "<Keyboard>/3");
    }

    public static void AddDefaults(InputAction action, string pad, string key)
    {
        if (action.bindings.Count > 0) return;
        action.AddBinding(pad);
        action.AddBinding(key);
    }

    private void OnEnable()
    {
        CheckpointButton.Enable();
        ShieldButton.Enable();
        RebootButton.Enable();
    }

    private void OnDisable()
    {
        CheckpointButton.Disable();
        ShieldButton.Disable();
        RebootButton.Disable();
    }

    private void Start()
    {
        _level = LevelManager.Instance;
        _respawn = RespawnManager.Instance;
        _player = _respawn != null ? _respawn.Player : null;

        IsAllowed = _player != null && CheckAllowed();
        if (!IsAllowed) return;

        _motor = _player.GetComponent<KinematicCharacterMotor>();
        _respawn.NewTry += OnNewTry;

        if (ShellPrefab != null)
        {
            _shell = Instantiate(ShellPrefab);
            _shellLines = _shell.GetComponentsInChildren<LineRenderer>(true);
            _shell.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_respawn != null) _respawn.NewTry -= OnNewTry;
        if (Instance == this) Instance = null;
    }

    private bool CheckAllowed()
    {
        if (_level == null || Allowed == LevelRule.NeverAllowed) return false;
        if (Allowed == LevelRule.AlwaysAllowed) return true;

        if (!_level.EnableStars) return false;                              // tutorial
        if (GameObject.Find("BossSystems") != null) return false;           // boss
        string scene = gameObject.scene.name;
        return string.IsNullOrEmpty(SecretScenePrefix) || !scene.StartsWith(SecretScenePrefix, System.StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------
    // OWNED / STATE
    // ------------------------------------------------------------------
    // Stage 2 adds the shop here. Until then nobody owns an item in a build.
    public bool Owns(HelpItem item)
    {
#if UNITY_EDITOR
        switch (item)
        {
            case HelpItem.Checkpoint: return TestOwnCheckpoint;
            case HelpItem.Shield: return TestOwnShield;
            default: return TestOwnReboot;
        }
#else
        return false;
#endif
    }

    public HelpItemState StateOf(HelpItem item)
    {
        if (!Owns(item)) return HelpItemState.NotOwned;

        switch (item)
        {
            case HelpItem.Checkpoint:
                return _planted ? HelpItemState.Active : HelpItemState.Ready;
            case HelpItem.Shield:
                return !_shieldOn ? HelpItemState.Ready : _shieldUsed ? HelpItemState.Used : HelpItemState.Active;
            default:
                return !_rebootOn ? HelpItemState.Ready : _rebootUsed ? HelpItemState.Used : HelpItemState.Active;
        }
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!IsAllowed || Time.timeScale == 0f) return;   // menu open: nothing moves

        if (_level.IsFinished || _player.CurrentState == CharacterState.Dead)
        {
            ReleaseHold();
            return;
        }

        UpdateHold();

        if (_invincibleTimer > 0f)
        {
            _invincibleTimer -= Time.deltaTime;

            // Hazards only kill when the ball ENTERS them. If it is still inside one now, it must die.
            if (_invincibleTimer <= 0f && TouchesHazard(_player.BallCenterPosition, 0.45f))
                _respawn.KillPlayer(DeathCause.Hazard);
        }
    }

    private void UpdateHold()
    {
        int pressed = CheckpointButton.IsPressed() ? (int)HelpItem.Checkpoint
                    : ShieldButton.IsPressed() ? (int)HelpItem.Shield
                    : RebootButton.IsPressed() ? (int)HelpItem.Reboot : -1;

        if (pressed < 0)
        {
            ReleaseHold();
            return;
        }

        if (_waitRelease) return;

        if (pressed != _holding)
        {
            // an item not owned, or a checkpoint already planted: the ring does not even start
            if (!Owns((HelpItem)pressed) || (pressed == (int)HelpItem.Checkpoint && _planted)) return;

            _holding = pressed;
            _holdTimer = 0f;
        }

        _holdTimer += Time.deltaTime;
        if (_holdTimer < HoldTime) return;

        HelpItem item = (HelpItem)_holding;
        _holding = -1;
        _waitRelease = true;
        Use(item);
    }

    private void ReleaseHold()
    {
        _holding = -1;
        _holdTimer = 0f;
        _waitRelease = false;
    }

    private void Use(HelpItem item)
    {
        if (item == HelpItem.Checkpoint)
        {
            Plant();
            return;
        }

        bool on;
        if (item == HelpItem.Shield) on = _shieldOn = !_shieldOn;
        else on = _rebootOn = !_rebootOn;

        // switched off in the middle of a try: this try stays a helped one, the next one is clean
        if (on) _helpedThisTry = true;

        Sfx.Play(on ? SwitchOnSound : SwitchOffSound);
    }

    private void Plant()
    {
        if (!FindSolidGround(out Vector3 ground) || !_respawn.SetPlantedCheckpoint(ground + Vector3.up * 0.1f))
        {
            Sfx.Play(DenySound);
            if (Denied != null) Denied(HelpItem.Checkpoint);
            return;
        }

        _planted = true;
        Sfx.Play(PlantSound);

        if (PlantedPrefab != null)
            Instantiate(PlantedPrefab, ground, Quaternion.identity);
    }

    // ------------------------------------------------------------------
    // CALLED BY THE RESPAWN MANAGER
    // ------------------------------------------------------------------
    // true = the ball does not die. The shield only stops hazards: never the void, never a crush.
    public bool BlocksDeath(DeathCause cause)
    {
        if (!IsAllowed || cause != DeathCause.Hazard) return false;
        if (_invincibleTimer > 0f) return true;
        if (!_shieldOn || _shieldUsed) return false;

        _shieldUsed = true;
        _invincibleTimer = Mathf.Max(ShieldInvincibleTime, 0.02f);
        Sfx.Play(ShieldBreakSound);
        return true;
    }

    // true = come back at "position", and the level goes on as it was (nothing is reset, the clock keeps running)
    public bool TryTakeReboot(out Vector3 position)
    {
        position = _ground + Vector3.up * 0.1f;
        if (!IsAllowed || !_rebootOn || _rebootUsed || !_hasGround) return false;

        _rebootUsed = true;
        _invincibleTimer = RebootInvincibleTime;
        return true;
    }

    // a real respawn (start of the level or checkpoint): the shield and the reboot come back
    private void OnNewTry()
    {
        _shieldUsed = false;
        _rebootUsed = false;
        _helpedThisTry = false;
        _invincibleTimer = 0f;
        _hasGround = false;
        _checkedGround = null;
        ReleaseHold();
    }

    // ------------------------------------------------------------------
    // SOLID GROUND
    // ------------------------------------------------------------------
    private void FixedUpdate()
    {
        if (!IsAllowed || !_rebootOn || Time.time < _nextGroundCheck) return;
        _nextGroundCheck = Time.time + GroundCheckStep;

        if (FindSolidGround(out Vector3 ground))
        {
            _ground = ground;
            _hasGround = true;
        }
    }

    // Is the ball standing on ground that will still be there, and still be safe, in a few seconds?
    private bool FindSolidGround(out Vector3 ground)
    {
        ground = _motor.TransientPosition;

        if (_player.CurrentState != CharacterState.Default || _player.IsGravityFlipped) return false;
        if (!_motor.GroundingStatus.IsStableOnGround) return false;
        if (Vector3.Angle(Vector3.up, _motor.GroundingStatus.GroundNormal) > MaxSlope) return false;

        // looked up only when the ground changes
        Collider under = _motor.GroundingStatus.GroundCollider;
        if (under == null) return false;

        if (under != _checkedGround)
        {
            _checkedGround = under;
            _checkedGroundIsFixed = IsFixed(under);
        }

        if (!_checkedGroundIsFixed) return false;

        // never at the edge, never next to a hazard
        return HasFloor(ground, EdgeMargin) && HasFloor(ground, -EdgeMargin)
            && !TouchesHazard(ground + Vector3.up * 0.5f, HazardMargin);
    }

    // Fixed = not moved by physics, and nothing that breaks, falls or resets (all of those are IResettable)
    private static bool IsFixed(Collider ground)
    {
        return ground.attachedRigidbody == null
            && ground.GetComponentInParent<IResettable>() == null
            && ground.GetComponentInParent<Hazard>() == null;
    }

    private static bool HasFloor(Vector3 position, float side)
    {
        Vector3 beside = position + new Vector3(side, 0.5f, 0f);

        // a wall on that side: the ball cannot roll off there
        if (Physics.CheckSphere(beside, 0.05f, ~0, QueryTriggerInteraction.Ignore)) return true;

        return Physics.Raycast(beside, Vector3.down, out RaycastHit hit, 0.8f, ~0, QueryTriggerInteraction.Ignore)
            && IsFixed(hit.collider);
    }

    private bool TouchesHazard(Vector3 center, float radius)
    {
        if (radius <= 0f) return false;
        int count = Physics.OverlapSphereNonAlloc(center, radius, _near, ~0, QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
            if (_near[i].TryGetComponent(out Hazard hazard) && hazard.isActiveAndEnabled) return true;

        return false;
    }

    // ------------------------------------------------------------------
    // THE SHELL
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        if (_shell == null) return;

        bool alive = !_level.IsFinished && _player.CurrentState != CharacterState.Dead;
        bool safe = _invincibleTimer > 0f;
        bool show = alive && (safe || (_shieldOn && !_shieldUsed));

        if (_shell.activeSelf != show) _shell.SetActive(show);
        if (!show) return;

        _shell.transform.position = _player.BallCenterPosition;
        _shell.transform.Rotate(0f, 0f, ShellSpin * Time.deltaTime);

        // invincible: the shell blinks (it stays steady when the player turned the flashes off)
        bool visible = !safe || !GameSettings.Flashes || Mathf.Repeat(Time.time * 8f, 1f) < 0.5f;

        for (int i = 0; i < _shellLines.Length; i++)
            _shellLines[i].enabled = visible;
    }
}
