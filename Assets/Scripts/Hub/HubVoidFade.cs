using System;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// HubVoidFade: ONE in the hub. Falling into the void is not a death there: the ball comes apart softly while it sinks,
// the picture dips to dark, and the ball comes back together at its return point (the last Checkpoint, or the spawn).
// Levels have no HubVoidFade: RespawnManager does there exactly what it always did.
//
//   1) DISSOLVE  the ball breaks into small squares from the bottom up, its halo dims, the camera slows down softly
//   2) TRAVEL    the picture dips to dark. In the dark the ball goes back, and the camera jumps behind it
//   3) REFORM    motes gather, the squares close from the bottom up, the controls come back before the end
//
// It starts when the ball falls over the void and nothing can save it any more (see CanStillLand), or past Fade Line Y.
// Whatever interrupts it (disabled, error, scene change): the return is finished, the ball is whole, the controls are back.
[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
public class HubVoidFade : MonoBehaviour
{
    public static HubVoidFade Instance { get; private set; }

    [Header("Links")]
    [Tooltip("Found by itself if empty.")]
    public CC_ELEMENTO Player;
    [Tooltip("The full screen dark image (its canvas is only on during the dip).")]
    public CanvasGroup Dip;
    [Tooltip("The squares that drift up while the ball comes apart.")]
    public ParticleSystem DissolveEffect;
    [Tooltip("The squares that gather at the return point.")]
    public ParticleSystem ReformEffect;

    [Header("When it starts")]
    [Tooltip("Seconds of free fall over the void before the ball comes apart.")]
    [Min(0f)] public float VoidTime = 0.35f;
    [Tooltip("The ball must be at least this far below the last ground it touched (units).")]
    [Min(0f)] public float VoidDepth = 12f;
    [Tooltip("Safety line: below this height it always starts. Under the lowest floor (-39), out of reach of a double jump (3.2).")]
    public float FadeLineY = -43f;
    [Tooltip("The same line for an upside down ball, above every ceiling (the highest is at 60).")]
    public float FadeLineTopY = 64f;
    [Tooltip("Extra distance (units) counted when we check if the player can still reach a floor. Bigger = it starts later, but never steals a save.")]
    [Min(0f)] public float ReachMargin = 3f;
    [Tooltip("The same, for a floor that moves.")]
    [Min(0f)] public float MovingFloorMargin = 8f;

    [Header("1. Dissolve")]
    [Min(0.05f)] public float DissolveTime = 0.7f;
    [Tooltip("How softly the ball stops falling (seconds). It sinks by about its fall speed (28) x this: 0.15 = 4 units.")]
    [Range(0.02f, 0.5f)] public float SinkEase = 0.15f;

    [Header("2. Travel")]
    [Tooltip("Seconds between the last square of the ball and the first one coming back.")]
    [Min(0.02f)] public float TravelTime = 0.3f;
    [Tooltip("How dark the picture gets. 1 = full black.")]
    [Range(0f, 0.95f)] public float DipDarkness = 0.8f;
    [Tooltip("Seconds to get dark. The ball and the camera jump at the end of it.")]
    [Min(0.02f)] public float DipIn = 0.15f;
    [Tooltip("Seconds it stays dark after the jump.")]
    [Min(0f)] public float DipHold = 0.05f;
    [Tooltip("Seconds for the light to come back.")]
    [Min(0.02f)] public float DipOut = 0.25f;

    [Header("3. Reform")]
    [Min(0.05f)] public float ReformTime = 0.6f;
    [Tooltip("The controls come back this long after the reform starts (before the ball is whole).")]
    [Min(0f)] public float ControlBack = 0.35f;

    [Header("Camera")]
    [Tooltip("How much of the ball's soft sinking the camera follows. 0 = it stops with the character, 1 = it sinks with the ball.")]
    [Range(0f, 1f)] public float CameraSinkShare = 0.6f;
    [Tooltip("ON: the camera comes back behind the ball. OFF: it keeps the direction it was looking in.")]
    public bool CameraBehindBall = true;

    [Header("Look")]
    [Tooltip("Bright edge of the squares, in the ball's own color (0 = none). Always 0 when Flashes is OFF in the Options.")]
    [Range(0f, 3f)] public float EdgeGlow = 0.8f;
    [Tooltip("Color of the squares when the skin has no rim color.")]
    public Color FallbackColor = new Color(1f, 0.9f, 0.3f, 1f);
    [Tooltip("Skins whose shader cannot dissolve: the ball shrinks softly instead.")]
    public Shader[] ShrinkInstead = new Shader[0];

    [Header("Sound (2D, follows the SFX volume of the Options. Empty = silent)")]
    [Tooltip("SFX_VoidDissolve_01: a soft airy crumble, about 0.7 s.")]
    public AudioClip DissolveClip;
    [Range(0f, 1f)] public float DissolveVolume = 0.7f;
    [Tooltip("SFX_VoidReform_01: the same idea reversed, about 0.6 s.")]
    public AudioClip ReformClip;
    [Range(0f, 1f)] public float ReformVolume = 0.7f;

    private enum Beat { None, Dissolve, Travel, Reform }

    public bool IsRunning => _beat != Beat.None;

    // 0 = whole, 1 = gone (for tests and screenshots)
    public float Amount { get; private set; }

    private static readonly int RimId = Shader.PropertyToID("_RimColor");
    private static readonly int RimGlowId = Shader.PropertyToID("_RimGlowColor");
    private const float HalfBall = 0.5f;

    private Beat _beat;
    private float _time;            // in this beat
    private float _dipTime = -1f;   // since the dip started (-1 = no dip)
    private bool _returned;         // the character is back at its return point
    private bool _ownsRespawn;      // RespawnManager is waiting for us

    private KinematicCharacterMotor _motor;
    private BallVisuals _visuals;
    private AudioSource _audio;
    private Canvas _dipCanvas;

    // the fall
    private Vector3 _lastGround;
    private Vector3 _lastPosition;
    private float _fallTime;
    private float _nextReachTest;
    private readonly Collider[] _near = new Collider[1024];   // the hub has about 370 solid blocks
    private Vector3 _fallVelocity;

    // the camera's targets (children of the character)
    private Transform _follow, _lookAt;
    private Vector3 _followHome, _lookAtHome;
    private bool _cameraMoved;

    // the controls
    private InputActionReference[] _actions;
    private bool[] _actionWasOn;
    private bool _controlsOff;
    private static bool s_quitting;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        s_quitting = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting()
    {
        s_quitting = true;
    }

    private void Awake()
    {
        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();

        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;

        if (Dip != null)
        {
            _dipCanvas = Dip.GetComponent<Canvas>();
            ShowDip(0f);
        }

        if (Player == null)
        {
            Debug.LogWarning("HubVoidFade: no player, the void kills as in a level.", this);
            enabled = false;
            return;
        }

        _motor = Player.GetComponent<KinematicCharacterMotor>();
        _visuals = Player.GetComponent<BallVisuals>();
        _actions = new[] { Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
                           Player.RunAction, Player.GravityFlipAction, Player.GlideAction };
        _actionWasOn = new bool[_actions.Length];
        _lastGround = _lastPosition = Player.transform.position;
    }

    private void OnEnable()
    {
        if (Player != null) Instance = this;
    }

    private void OnDisable()
    {
        Cancel();
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // CALLED BY RespawnManager
    // ------------------------------------------------------------------
    // Past the kill line. false = not now (an unlock shot, the title): the normal death.
    public bool TakeFall()
    {
        if (!IsRunning) TryStart();
        return IsRunning;
    }

    // The Restart button. false = the normal restart.
    public bool TakeRestart()
    {
        if (_beat == Beat.Travel || _beat == Beat.Reform) return true;   // already on its way back
        if (!IsRunning && (Busy() || Player.CurrentState == CharacterState.Dead)) return false;

        try
        {
            if (!IsRunning) Begin();
            Amount = 1f;
            _visuals?.SetFade(1f, Vector3.zero);
            _dipTime = DipIn;   // no wait: the picture is dark at once, then the light comes back
            ComeBack();
            StartReform();
            ShowDip(DipDarkness);
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Cancel();
        }
        return true;
    }

    // Ends the fade now, whatever the beat. The return is always finished first, then everything is given back.
    public void Cancel()
    {
        if (_beat == Beat.None) return;
        _beat = Beat.None;
        Amount = 0f;
        _fallTime = 0f;

        // each step on its own: a broken one must never leave the ball dead, hidden or without controls
        Safely(FinishReturn);
        Safely(EndVisuals);
        Safely(CameraHome);
        Safely(EndExtras);
        ControlsOn();
    }

    private void Safely(Action step)
    {
        try { step(); }
        catch (Exception e) { Debug.LogException(e, this); }
    }

    private void FinishReturn()
    {
        if (!_ownsRespawn) return;
        _ownsRespawn = false;

        // quitting, or the player is unloaded with this scene: there is nothing left to bring back
        if (s_quitting || Player == null || !Player.gameObject.scene.isLoaded) return;

        CameraHome();
        RespawnManager respawn = RespawnManager.Instance;
        if (respawn != null) respawn.FinishQuietFall();
        if (Player.CurrentState == CharacterState.Dead)
            Player.Respawn(_lastGround, Quaternion.identity, Player.CurrentPower, true);   // no manager left: the last ground
        CutCamera();
    }

    private void EndVisuals()
    {
        if (_visuals != null) _visuals.EndFade();
    }

    private void EndExtras()
    {
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f;
        if (DissolveEffect != null) DissolveEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (ReformEffect != null) ReformEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        _dipTime = -1f;
        ShowDip(0f);
        _lastGround = _lastPosition = Player != null ? Player.transform.position : Vector3.zero;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (Time.timeScale == 0f) return;

        try
        {
            if (IsRunning) Step(Time.deltaTime);
            else WatchFall(Time.deltaTime);
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Cancel();
        }
    }

    private void Step(float dt)
    {
        _time += dt;
        _audio.volume = SfxVolume();
        UpdateDip(dt);

        if (_beat == Beat.Dissolve)
        {
            Amount = Mathf.Clamp01(_time / DissolveTime);

            // the speed of the fall dies away softly (only what we draw: the character has stopped)
            Vector3 sink = _fallVelocity * (SinkEase * (1f - Mathf.Exp(-_time / SinkEase)));
            _visuals?.SetFade(Amount, sink);
            MoveCamera(sink * CameraSinkShare);
            if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f - Mathf.SmoothStep(0f, 1f, Amount);
            if (DissolveEffect != null && _visuals != null) DissolveEffect.transform.position = _visuals.DrawnCenter;

            if (_time < DissolveTime) return;
            _beat = Beat.Travel;
            _time = 0f;
            _dipTime = 0f;
            if (DissolveEffect != null) DissolveEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        else if (_beat == Beat.Travel)
        {
            if (!_returned && _dipTime >= DipIn) ComeBack();
            if (_returned && _time >= TravelTime) StartReform();
        }
        else
        {
            Amount = 1f - Mathf.Clamp01(_time / ReformTime);
            _visuals?.SetFade(Amount, Vector3.zero);
            if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = Mathf.SmoothStep(0f, 1f, 1f - Amount);

            if (_controlsOff && _time >= ControlBack && !ShotPlaying())
            {
                Vfx.SetPower(Player.CurrentPower);   // the small sparks around the ball
                ControlsOn();
            }

            if (_time >= ReformTime && !_controlsOff && _dipTime < 0f) Cancel();   // the normal end: all is already back
        }
    }

    // ------------------------------------------------------------------
    // THE BEATS
    // ------------------------------------------------------------------
    private static bool ShotPlaying()
    {
        return HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying;
    }

    private static bool Busy()
    {
        return ShotPlaying() || TitleScreen.Current != null
            || (LevelSelectTerminal.Instance != null && LevelSelectTerminal.Instance.IsOpen);
    }

    private void TryStart()
    {
        if (Busy() || RespawnManager.Instance == null || Player.CurrentState == CharacterState.Dead) return;

        _fallVelocity = Vector3.ClampMagnitude(_motor.BaseVelocity, Player.GroundPoundSpeed);
        if (!RespawnManager.Instance.BeginQuietFall()) return;

        _ownsRespawn = true;
        Begin();
        _beat = Beat.Dissolve;
        PlayClip(DissolveClip, DissolveVolume);

        if (DissolveEffect != null && _visuals != null)
        {
            // "up" for the ball: the squares drift away from its gravity
            DissolveEffect.transform.SetPositionAndRotation(_visuals.DrawnCenter, Quaternion.FromToRotation(Vector3.up, Player.transform.up));
            Play(DissolveEffect, _visuals.WornMaterial);
        }
    }

    // everything both ways in share (a fall, a restart)
    private void Begin()
    {
        _beat = Beat.Dissolve;
        _time = 0f;
        _dipTime = -1f;
        _returned = false;
        Amount = 0f;

        ControlsOff();
        FindCameraTargets();
        if (_visuals != null)
            _visuals.BeginFade(Shrinks(_visuals.WornMaterial), GameSettings.Flashes ? EdgeGlow : 0f);
    }

    // In the dark: the character goes back, the camera jumps
    private void ComeBack()
    {
        _returned = true;
        _ownsRespawn = false;
        Amount = 1f;
        CameraHome();

        RespawnManager.Instance.FinishQuietFall();
        Vfx.StopLoops();   // the small sparks wait for the ball

        if (_visuals != null)
        {
            _visuals.FadeComeBack(Shrinks(_visuals.ReturnMaterial));
            _visuals.SetFade(1f, Vector3.zero);
        }

        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 0f;
        CutCamera();

        if (ReformEffect != null)
        {
            ReformEffect.transform.position = Player.BallCenterPosition;
            Play(ReformEffect, _visuals != null ? _visuals.WornMaterial : null);
        }
    }

    private void StartReform()
    {
        _beat = Beat.Reform;
        _time = 0f;
        PlayClip(ReformClip, ReformVolume);
    }

    private bool Shrinks(Material skin)
    {
        if (skin == null) return true;
        for (int i = 0; i < ShrinkInstead.Length; i++)
            if (ShrinkInstead[i] == skin.shader) return true;
        return false;
    }

    private void Play(ParticleSystem effect, Material skin)
    {
        Color color = FallbackColor;
        if (skin != null && skin.HasProperty(RimId)) color = skin.GetColor(RimId);
        else if (skin != null && skin.HasProperty(RimGlowId)) color = skin.GetColor(RimGlowId);

        // HDR to a plain color: the glow is in the particle material
        color /= Mathf.Max(1f, color.maxColorComponent);
        color.a = 1f;

        ParticleSystem.MainModule main = effect.main;
        main.startColor = color;
        effect.Play(true);
    }

    // ------------------------------------------------------------------
    // IS THE BALL LOST? (only looked at while it falls)
    // ------------------------------------------------------------------
    private void WatchFall(float dt)
    {
        Vector3 position = Player.transform.position;
        Vector3 moved = position - _lastPosition;
        _lastPosition = position;

        // solid ground, or a teleport: the fall starts again from here
        if (_motor.GroundingStatus.IsStableOnGround || moved.sqrMagnitude > 9f && moved.magnitude > 100f * dt)
        {
            _lastGround = position;
            _fallTime = 0f;
            return;
        }

        bool flipped = Player.IsGravityFlipped;
        if (flipped ? position.y > FadeLineTopY : position.y < FadeLineY)
        {
            TryStart();
            return;
        }

        if (!FreeFall(position))
        {
            _fallTime = 0f;
            return;
        }

        _fallTime += dt;
        if (_fallTime < VoidTime || Time.time < _nextReachTest) return;

        _nextReachTest = Time.time + 0.05f;
        if (!CanStillLand(position)) TryStart();
    }

    private bool FreeFall(Vector3 position)
    {
        CharacterState state = Player.CurrentState;
        if (state != CharacterState.Default && state != CharacterState.GroundPound) return false;   // dash, cable, hold zone...
        if (Player.IsGliding || Player.IsClimbing) return false;

        Vector3 up = Player.UpDirection;
        if (Vector3.Dot(_motor.BaseVelocity, up) > -1f) return false;
        if (Vector3.Dot(_lastGround - position, up) < VoidDepth) return false;

        Vector3 center = Player.BallCenterPosition;
        for (int i = 0; i < WaterZone.All.Count; i++)
            if (WaterZone.All[i].Contains(center)) return false;
        for (int i = 0; i < AirCurrent.All.Count; i++)
            if (AirCurrent.All[i].IsBlowing && AirCurrent.All[i].Contains(center)) return false;

        return true;
    }

    // Can the player still reach something solid with what the ball has left: steering, dash, double jump, glide, wall jump?
    // It asks the physics NOW, so a bridge that was built, a floor that appeared and a moving platform count, and a broken block does not.
    // When in doubt: yes (the fade then waits for Fade Line Y).
    private bool CanStillLand(Vector3 position)
    {
        float up = Player.IsGravityFlipped ? -1f : 1f;
        float ball = position.y * up;   // heights are measured along the ball's own up
        float bottom = up > 0f ? FadeLineY : -FadeLineTopY;

        bool glide = Player.OwnsPower(PowerUpType.Air) || Player.HasDoubleJumpPower;
        bool airJump = Player.AirJumpReady;
        bool wallJump = Player.HasWallJumpPower;

        float gravity = Mathf.Max(Player.Gravity.magnitude, 1f);
        float rise = airJump ? Player.JumpStrength * Player.JumpStrength / (2f * gravity) + 0.3f : 0f;
        float highest = ball + rise;
        if (highest <= bottom) return false;

        float side = Vector3.ProjectOnPlane(_motor.BaseVelocity, Vector3.up).magnitude;
        side = Mathf.Max(side, Player.MaxAirSpeed);
        float fallSpeed = glide ? Mathf.Max(Player.GlideFallSpeed, 0.5f) : Mathf.Max(Player.MaxFallSpeed * 0.8f, 1f);
        float free = ReachMargin + HalfBall + (Player.DashReady ? Player.DashSpeed * Player.DashDuration * 1.5f : 0f) + (airJump ? side * 0.6f : 0f);

        // every active solid around, from the highest point the ball can reach down to the fade line
        float reach = free + MovingFloorMargin + side * (highest - bottom) / fallSpeed;
        Vector3 middle = new Vector3(position.x, (highest + bottom) * 0.5f * up, position.z);
        int count = Physics.OverlapBoxNonAlloc(middle, new Vector3(reach, (highest - bottom) * 0.5f, reach), _near,
            Quaternion.identity, _motor.CollidableLayers, QueryTriggerInteraction.Ignore);
        if (count >= _near.Length) return true;

        for (int i = 0; i < count; i++)
        {
            Collider solid = _near[i];
            Rigidbody body = solid.attachedRigidbody;
            if (solid.transform.IsChildOf(Player.transform)) continue;

            Bounds bounds = solid.bounds;
            float top = up > 0f ? bounds.max.y : -bounds.min.y;
            float low = up > 0f ? bounds.min.y : -bounds.max.y;

            // higher than we can get: only its side can help (wall jump)
            if (top > highest + 0.1f && !wallJump) continue;
            float drop = Mathf.Max(0f, highest - (top > highest + 0.1f ? Mathf.Max(low, bottom) : top));

            float x = Mathf.Max(0f, Mathf.Abs(position.x - bounds.center.x) - bounds.extents.x);
            float z = Mathf.Max(0f, Mathf.Abs(position.z - bounds.center.z) - bounds.extents.z);
            float range = free + side * drop / fallSpeed + (body != null ? MovingFloorMargin : 0f);

            if (x * x + z * z <= range * range) return true;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // CAMERA
    // ------------------------------------------------------------------
    private void FindCameraTargets()
    {
        _follow = _lookAt = null;
        CinemachineCamera cam = Player.PlayerCamera;
        if (cam == null) return;

        // only the empty children made for the camera, never the character itself
        if (cam.Follow != null && cam.Follow != Player.transform && cam.Follow.IsChildOf(Player.transform)) _follow = cam.Follow;
        if (cam.LookAt != null && cam.LookAt != Player.transform && cam.LookAt.IsChildOf(Player.transform)) _lookAt = cam.LookAt;
        if (_follow != null) _followHome = _follow.localPosition;
        if (_lookAt != null) _lookAtHome = _lookAt.localPosition;
    }

    private void MoveCamera(Vector3 offset)
    {
        _cameraMoved = true;
        Vector3 local = Player.transform.InverseTransformVector(offset);
        if (_follow != null) _follow.localPosition = _followHome + local;
        if (_lookAt != null && _lookAt != _follow) _lookAt.localPosition = _lookAtHome + local;
    }

    private void CameraHome()
    {
        if (!_cameraMoved) return;
        _cameraMoved = false;
        if (_follow != null) _follow.localPosition = _followHome;
        if (_lookAt != null) _lookAt.localPosition = _lookAtHome;
    }

    // The gameplay camera follows a child of the ball, so the warp of CC_ELEMENTO.Respawn does not reach it: cut here
    private void CutCamera()
    {
        CinemachineCamera cam = Player != null ? Player.PlayerCamera : null;
        if (cam == null || cam.Follow == null) return;

        Vector3 target = cam.Follow.position;
        Vector3 look = cam.LookAt != null ? cam.LookAt.position : target;
        Vector3 forward = CameraBehindBall ? Player.transform.forward : cam.State.GetFinalOrientation() * Vector3.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up);
        forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;

        float distance = 11f, height = 3.5f;
        if (cam.TryGetComponent(out CinemachineOrbitalFollow orbit) && orbit.OrbitStyle == CinemachineOrbitalFollow.OrbitStyles.ThreeRing)
        {
            distance = orbit.Orbits.Center.Radius;
            height = Mathf.Abs(orbit.Orbits.Center.Height);
        }

        Vector3 place = target - forward * distance + Vector3.up * height;
        cam.ForceCameraPosition(place, Quaternion.LookRotation(look - place, Vector3.up));
    }

    // ------------------------------------------------------------------
    // THE DARK DIP
    // ------------------------------------------------------------------
    private void UpdateDip(float dt)
    {
        if (_dipTime < 0f) return;
        _dipTime += dt;

        float back = _dipTime - DipIn - DipHold;
        float dark = back <= 0f ? Mathf.Clamp01(_dipTime / DipIn) : 1f - Mathf.Clamp01(back / DipOut);
        ShowDip(DipDarkness * Mathf.SmoothStep(0f, 1f, dark));
        if (back >= DipOut) _dipTime = -1f;
    }

    private void ShowDip(float alpha)
    {
        if (Dip == null) return;
        Dip.alpha = alpha;
        if (_dipCanvas != null && _dipCanvas.enabled != alpha > 0f) _dipCanvas.enabled = alpha > 0f;
    }

    // ------------------------------------------------------------------
    // CONTROLS (the same way as HubUnlockDirector: a button already held does not count as pressed when they come back)
    // ------------------------------------------------------------------
    private void ControlsOff()
    {
        if (_controlsOff) return;
        _controlsOff = true;

        for (int i = 0; i < _actions.Length; i++)
        {
            InputAction action = _actions[i] != null ? _actions[i].action : null;
            _actionWasOn[i] = action != null && action.enabled;
            if (_actionWasOn[i]) action.Disable();
        }
    }

    private void ControlsOn()
    {
        if (!_controlsOff) return;
        _controlsOff = false;

        for (int i = 0; i < _actions.Length; i++)
        {
            InputAction action = _actions[i] != null ? _actions[i].action : null;
            if (action != null && _actionWasOn[i]) action.Enable();
        }
    }

    // ------------------------------------------------------------------
    // SOUND
    // ------------------------------------------------------------------
    private static float SfxVolume()
    {
        float master = Sfx.Instance != null ? Sfx.Instance.MasterVolume : 1f;
        return master * GameSettings.SfxVolume / GameSettings.MaxVolume;
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        if (clip == null) return;
        _audio.volume = SfxVolume();
        _audio.PlayOneShot(clip, volume);
    }
}
