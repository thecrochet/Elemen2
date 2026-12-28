using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// MARKETING CAM: film the game with a gamepad while somebody else plays on the keyboard.
//
// START / STOP: hold both sticks down (L3 + R3) for half a second, or press F7 on the keyboard.
//
//   Left stick     move (push a little = slow dolly, push fully = fast)
//   Right stick    look (in Follow Ball: turn around the ball)
//   RT / LT        up / down, faster the more you press
//   RB / LB        speed one step up / one step down (it stays there)
//   D-pad          up / down = zoom,  left / right = tilt
//   Y              next shot: Drone > Follow Ball > Tripod
//   X              slow motion         B   freeze the action (the camera still moves)
//   A              background blur
//   Start          handheld camera: off > soft > strong
//   Select         LIGHT UP: a wave of light runs out from the ball. Everything is lit and visible from very far, in the film only.
//                  In the hub it also shows the worlds that are still closed (never saved).
//   L3 (click)     zoom and tilt back to normal
//   R3 (click)     Drone: back to the ball.  Follow Ball / Tripod: ball back in the middle
//   F9 (keyboard)  this help on / off
//
// HIDE THE HUD: F8 on the keyboard, in BOTH modes (each mode remembers its own choice).
//   Normal game (not filming): the HUD shows until you press F8. Your controller plays as usual.
//   Marketing Cam on: the film has no HUD until you press F8.
//   Hidden: timer, chips, diamonds, power cross, hub counter, race clock, tutorial hints, F3 debug text.
//   Never hidden: menus, shop, level list, cards, screen fades.
//
// TWO VIEWS (Editor only): the film is on Display 1, the normal game and its HUD go to Display 2.
// In a Development Build there is only ONE picture (the film), so it costs the same as the normal game.
// In a final build, all of this compiles to nothing.
//
// It never changes a scene, a save or a setting: everything is put back when you stop.
[DefaultExecutionOrder(1000)]   // after the ball, Cinemachine and HubLightDirector have done their frame
[DisallowMultipleComponent]
public class MarketingCam : MonoBehaviour
{
    public enum ShotMode { Drone, FollowBall, Tripod }
    public enum Directions { FollowTheFilmCamera, KeepTheGameCamera }

    [Header("Setup")]
    [Tooltip("Stays alive when a level loads. One MarketingCam in HUB then also works in the levels you enter from it.")]
    public bool KeepBetweenScenes = true;
    [Tooltip("Editor only. ON = film on Display 1, normal game on Display 2 (open a second Game tab and set it to Display 2). OFF = one picture.")]
    public bool TwoViewsInEditor = true;
    [Tooltip("Only with ONE picture, in the hub: what 'forward' means for the keyboard player.")]
    public Directions PlayerDirections = Directions.FollowTheFilmCamera;
    [Tooltip("The shot you start with.")]
    public ShotMode StartMode = ShotMode.Drone;

    [Header("HUD")]
    [Tooltip("Normal game (Marketing Cam off): start with the HUD hidden. F8 switches it at any time.")]
    public bool HideHudInNormalGame = false;
    [Tooltip("Marketing Cam on: start with the HUD visible in the film. F8 switches it at any time.")]
    public bool ShowHudOnFilm = false;

    [Header("Moving")]
    [Tooltip("Units per second with the left stick fully pushed, at speed step x1. The ball runs at 11 to 16.")]
    [Min(0.1f)] public float MoveSpeed = 12f;
    [Tooltip("RB goes one step to the right in this list, LB one step to the left. Move Speed is multiplied by the number. Filming starts on the step closest to 1.")]
    public float[] SpeedSteps = { 0.1f, 0.2f, 0.35f, 0.6f, 1f, 1.6f, 2.5f, 4f };
    [Tooltip("RT / LT fully pressed: speed up and down, compared to Move Speed (it follows the speed steps too).")]
    [Range(0.1f, 2f)] public float UpDownSpeed = 0.8f;
    [Tooltip("Sticks and triggers. 1 = speed follows exactly how far you push. Higher = more precision when you push only a little.")]
    [Range(1f, 4f)] public float StickPrecision = 2f;
    [Tooltip("Seconds to start and stop moving. Higher = heavier, smoother camera.")]
    [Range(0f, 2f)] public float MoveSmoothing = 0.35f;
    [Tooltip("Drone only. ON = pushing forward goes exactly where you look, also up and down. OFF = the height never changes by itself.")]
    public bool FlyWhereYouLook = false;
    [Range(0f, 0.4f)] public float StickDeadZone = 0.12f;

    [Header("Looking")]
    [Tooltip("Degrees per second with the right stick fully pushed.")]
    [Min(1f)] public float TurnSpeed = 80f;
    [Tooltip("Seconds to start and stop turning.")]
    [Range(0f, 2f)] public float TurnSmoothing = 0.25f;
    public bool InvertLookY = false;

    [Header("Follow Ball and Tripod")]
    [Tooltip("Distance used when the ball was not in the picture at the moment you chose Follow Ball.")]
    [Min(1f)] public float FollowDistance = 12f;
    [Min(0.5f)] public float MinFollowDistance = 2f;
    [Tooltip("Seconds the camera takes to catch up with the ball. 0 = glued to it.")]
    [Range(0f, 1.5f)] public float FollowSmoothing = 0.15f;
    [Tooltip("Tripod: seconds the camera takes to turn toward the ball.")]
    [Range(0f, 1.5f)] public float TripodSmoothing = 0.3f;
    [Tooltip("The middle of the ball, above its feet.")]
    public float BallCenterHeight = 0.5f;

    [Header("Zoom and tilt")]
    [Tooltip("Small = zoomed in and flat. Large = wide and dramatic.")]
    public Vector2 ZoomLimits = new Vector2(8f, 100f);
    [Tooltip("Degrees per second.")]
    [Min(1f)] public float ZoomSpeed = 25f;
    [Tooltip("Degrees per second.")]
    [Min(1f)] public float TiltSpeed = 25f;
    [Range(0f, 90f)] public float MaxTilt = 45f;

    [Header("Slow motion")]
    [Range(0.05f, 0.9f)] public float SlowMotionSpeed = 0.25f;

    [Header("Background blur (focused on the ball)")]
    [Range(0.05f, 1f)] public float BlurStrength = 0.5f;
    [Tooltip("Seconds the focus takes to follow the ball.")]
    [Range(0f, 1f)] public float FocusSmoothing = 0.2f;

    [Header("Handheld (Start: off > soft > strong)")]
    [Tooltip("Soft: degrees.")]
    [Range(0f, 6f)] public float HandheldAngle = 1.5f;
    [Tooltip("Soft: world units.")]
    [Range(0f, 1f)] public float HandheldMove = 0.12f;
    [Tooltip("Strong = soft x this.")]
    [Range(1f, 6f)] public float HandheldStrong = 3f;
    [Tooltip("How nervous the hand is.")]
    [Range(0.1f, 5f)] public float HandheldRhythm = 0.8f;

    [Header("Light up (Select)")]
    [Tooltip("Seconds for the wave of light to cross everything, and to come back.")]
    [Min(0.05f)] public float LightWaveTime = 4f;
    [Tooltip("How far the wave goes, in world units.")]
    [Min(10f)] public float LightWaveDistance = 1000f;
    [Tooltip("The bright front of the wave. 0 = no bright front.")]
    [Range(0f, 5f)] public float LightWaveFront = 1.5f;
    [ColorUsage(false, true)] public Color LightWaveColor = new Color(0.55f, 0.9f, 1f, 1f);
    [Tooltip("The whole film gets brighter too. 0 = no change, 1 = twice as bright.")]
    [Range(0f, 3f)] public float LightUpBrightness = 0.5f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

    private const float HoldToToggle = 0.5f;       // seconds of L3 + R3
    private const float FrozenSpeed = 0.0001f;     // not 0: exactly 0 means "a menu is open" everywhere in the game
    private const float CutDistance = 20f;         // the ball moved more than this in one frame: it respawned, so the camera cuts too

    private static readonly int ZoneId = Shader.PropertyToID("_ZoneLight");
    private static readonly int WorldId = Shader.PropertyToID("_ElementoDarkWorld");
    private static readonly int DarkTintId = Shader.PropertyToID("_ElementoDarkTint");
    private static readonly int WaveId = Shader.PropertyToID("_ElementoWave");
    private static readonly int WaveLookId = Shader.PropertyToID("_ElementoWaveLook");
    private static readonly int WaveTintId = Shader.PropertyToID("_ElementoWaveTint");

    private static MarketingCam _instance;

    public bool IsFilming { get; private set; }

    // the scene
    private Camera _gameCamera;
    private CC_ELEMENTO _player;

    // what we create while filming
    private GameObject _rig;
    private Camera _film;
    private Volume _volume;
    private VolumeProfile _profile;
    private DepthOfField _dof;
    private ColorAdjustments _brightness;
    private Text _help;
    private readonly StringBuilder _text = new StringBuilder(512);

    // the gamepads
    private Gamepad _pad;                // the one that films
    private Gamepad _idlePad;            // a fake pad nobody touches: the game sees this one instead
    private readonly List<InputActionAsset> _assets = new List<InputActionAsset>();
    private float _toggleHeld;
    private bool _waitRelease;           // L3 + R3 were used together: ignore them until both are up
    private bool _waitReleaseClicks;     // same, for the simple clicks

    // the camera
    private ShotMode _mode;
    private Vector3 _position;
    private float _yaw, _pitch, _tilt, _zoom, _startZoom;
    private Vector3 _moveVelocity;
    private Vector2 _turnVelocity;
    private float _zoomVelocity, _tiltVelocity;
    private bool _resetLens;

    // the ball
    private Vector3 _ball;               // smoothed
    private Vector3 _ballVelocity;
    private Vector3 _lastRealBall;
    private Vector3 _offset;             // Follow Ball: x = right, y = up, z = distance
    private bool _recenter;
    private Vector2 _aimOffset;          // Tripod: x = yaw, y = pitch
    private float _aimYaw, _aimPitch, _aimYawVelocity, _aimPitchVelocity;

    // extras
    private bool _slow, _frozen, _blur, _hudOnFilm;
    private int _handheld;               // 0 = off, 1 = soft, 2 = strong
    private int _speedStep;
    private float _speedNow = 1f;        // glides to the chosen step
    private float _shakeBlend, _shakeTime, _focus;
    private float _appliedSpeed = 1f;
    private bool _twoViews, _showHelp;

    // the HUD, two views: whole canvases move to Display 2
    private readonly List<Canvas> _canvases = new List<Canvas>();
    private float _nextCanvasScan;
    private bool _canvasesHidden;

    // the HUD, one picture (normal game included): each piece becomes transparent
    private struct HudPiece
    {
        public CanvasGroup Group;
        public float Alpha;              // what it had before
        public bool Added;               // we added the CanvasGroup ourselves
    }

    private readonly List<HudPiece> _hudPieces = new List<HudPiece>();
    private readonly List<DebugOverlay> _debugTexts = new List<DebugOverlay>();
    private bool _normalHudHidden;
    private bool _hudHidden;
    private float _nextHudScan;

    // one picture: 'forward' of the keyboard player
    private CinemachineCamera _directionCamera;
    private CinemachineCamera _playerCamera;

    // the hub lights
    private struct ZoneRenderer
    {
        public HubSocketGlow Glow;
        public Renderer Renderer;
        public bool Hidden;              // switched off by HubSocketGlow while the world is closed
    }

    private readonly List<ZoneRenderer> _zones = new List<ZoneRenderer>();
    private MaterialPropertyBlock _block;
    private HubLightDirector _director;
    private int _savedTestWorlds;
    private bool _lightWorlds;
    private float _light;
    private Vector3 _waveStart;
    private bool _waveLent;              // the shader globals are ours right now (only while the film camera draws)
    private Vector4 _oldWave, _oldWaveLook, _oldWaveTint, _oldDarkTint;

    // ------------------------------------------------------------------
    // LIFE
    // ------------------------------------------------------------------
    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            // coming back to a scene that has its own: the first one is still here
            Destroy(gameObject);
            return;
        }

        _instance = this;
        _block = new MaterialPropertyBlock();
        _normalHudHidden = HideHudInNormalGame;

        if (KeepBetweenScenes)
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        StopFilming();
        ShowHud();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void OnSceneChanged(Scene from, Scene to)
    {
        StopFilming();
        _nextHudScan = 0f;   // the new scene has its own HUD: find it before its first picture
    }

    private void LateUpdate()
    {
        CheckToggle();
        CheckHudKey();
        UpdateHud();
        if (!IsFilming) return;

        // the game camera is gone, or the gamepad was unplugged
        if (_gameCamera == null || _pad == null || !_pad.added)
        {
            StopFilming();
            return;
        }

        // The camera works in REAL time, so it keeps its speed in slow motion.
        // Unity Recorder at a constant frame rate has its own clock: use that one, or the moves would be uneven.
        float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
        dt = Mathf.Min(dt, 0.1f);

        ReadButtons();
        ApplyGameSpeed();
        FollowTheBall(dt);
        MoveCamera(dt);
        PlaceCamera(dt);
        UpdateBlur(dt);
        UpdateWorldLight(dt);
        if (_twoViews) UpdateCanvases();
    }

    // ------------------------------------------------------------------
    // START AND STOP
    // ------------------------------------------------------------------
    private void CheckToggle()
    {
        Keyboard keyboard = Keyboard.current;
        bool key = keyboard != null && keyboard.f7Key.wasPressedThisFrame;

        // which pad holds both sticks down? While filming, only the filming pad counts.
        Gamepad holding = null;
        if (IsFilming)
        {
            if (BothSticks(_pad)) holding = _pad;
        }
        else
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count && holding == null; i++)
            {
                if (BothSticks(pads[i])) holding = pads[i];
            }
        }

        if (holding == null) _toggleHeld = 0f;
        else if (!_waitRelease) _toggleHeld += Time.unscaledDeltaTime;

        bool held = _toggleHeld >= HoldToToggle;
        if (held)
        {
            _toggleHeld = 0f;
            _waitRelease = true;
        }

        if (key || held)
        {
            if (IsFilming) StopFilming();
            else StartFilming(holding != null ? holding : Gamepad.current);
        }

        // not filming any more (or not yet): forget the hold once the sticks are released
        if (!IsFilming && holding == null) _waitRelease = false;
    }

    private static bool BothSticks(Gamepad pad)
    {
        return pad != null && pad.added && pad.leftStickButton.isPressed && pad.rightStickButton.isPressed;
    }

    private void StartFilming(Gamepad pad)
    {
        if (pad == null)
        {
            Debug.LogWarning("MarketingCam: no gamepad found. Plug one in and press any button on it.", this);
            return;
        }

        CinemachineBrain brain = FindFirstObjectByType<CinemachineBrain>();
        _gameCamera = brain != null ? brain.OutputCamera : null;
        if (_gameCamera == null)
        {
            Debug.LogWarning("MarketingCam: no Cinemachine camera in this scene.", this);
            return;
        }

        _player = FindFirstObjectByType<CC_ELEMENTO>();
        _pad = pad;
        _twoViews = Application.isEditor && TwoViewsInEditor;
        _showHelp = _twoViews;          // on Display 2 it bothers nobody
        IsFilming = true;

        CreateRig();
        StartFromGameCamera();
        TakeThePad();

        _slow = _frozen = _blur = false;
        _handheld = 0;
        _speedStep = NormalStep();
        _speedNow = StepValue();
        _hudOnFilm = ShowHudOnFilm;
        _shakeBlend = 0f;
        _appliedSpeed = 1f;
        _canvasesHidden = false;
        _nextCanvasScan = 0f;

        if (_twoViews)
        {
            _gameCamera.targetDisplay = 1;
            Debug.Log("MarketingCam: filming on Display 1. The normal game is on Display 2 (second Game tab > Display 2).", this);
        }
        else
        {
            // the game camera keeps thinking (Cinemachine) but draws nothing: only one picture to pay for
            _gameCamera.enabled = false;
            TakeDirections();
        }

        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;

        SetMode(_player != null ? StartMode : ShotMode.Drone);
    }

    private void StopFilming()
    {
        if (!IsFilming) return;
        IsFilming = false;

        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;

        ReturnWave();

        // the speed of the game, unless a menu changed it
        if (Mathf.Approximately(Time.timeScale, _appliedSpeed)) Time.timeScale = 1f;
        _appliedSpeed = 1f;

        // the hub lights, at once
        if (_director != null)
        {
            _light = 0f;
            ApplyZones();
            _director.TestOpenedWorlds = _savedTestWorlds;
        }
        _director = null;
        _zones.Clear();
        _lightWorlds = false;
        _light = 0f;

        // the HUD
        for (int i = 0; i < _canvases.Count; i++)
        {
            if (_canvases[i] != null) _canvases[i].targetDisplay = 0;
        }
        _canvases.Clear();

        // the directions of the player
        if (_player != null && _directionCamera != null && _player.PlayerCamera == _directionCamera)
            _player.PlayerCamera = _playerCamera;
        _directionCamera = null;
        _playerCamera = null;

        // the game camera
        if (_gameCamera != null)
        {
            _gameCamera.enabled = true;
            if (_twoViews) _gameCamera.targetDisplay = 0;
        }
        _gameCamera = null;

        GiveThePadBack();

        if (_rig != null) Destroy(_rig);
        if (_profile != null) Destroy(_profile);
        _rig = null;
        _film = null;
        _profile = null;
        _player = null;
    }

    private void CreateRig()
    {
        _rig = new GameObject("MarketingCam_Rig");
        _rig.transform.SetParent(transform, false);

        // the camera: same look as the game camera
        GameObject cameraObject = new GameObject("Film");
        cameraObject.transform.SetParent(_rig.transform, false);
        _film = cameraObject.AddComponent<Camera>();
        _film.CopyFrom(_gameCamera);
        _film.usePhysicalProperties = false;
        _film.ResetProjectionMatrix();
        _film.orthographic = false;
        _film.targetDisplay = 0;
        _film.enabled = true;

        UniversalAdditionalCameraData from = _gameCamera.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData to = _film.GetUniversalAdditionalCameraData();
        to.renderPostProcessing = from.renderPostProcessing;
        to.antialiasing = from.antialiasing;
        to.antialiasingQuality = from.antialiasingQuality;
        to.renderShadows = from.renderShadows;
        to.volumeLayerMask = from.volumeLayerMask;
        to.stopNaN = from.stopNaN;
        to.dithering = from.dithering;

        // Its own depth of field. The weight is 0 except while the film camera draws (OnBeginCamera),
        // so the player's picture is never blurred. "Off" also cancels the blur of the level, made for the side view.
        GameObject volumeObject = new GameObject("Film Volume");
        volumeObject.transform.SetParent(_rig.transform, false);
        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _dof = _profile.Add<DepthOfField>(true);
        _dof.mode.value = DepthOfFieldMode.Off;
        _dof.aperture.value = 1f;
        _brightness = _profile.Add<ColorAdjustments>(false);
        _volume = volumeObject.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 1000f;
        _volume.weight = 0f;
        _volume.sharedProfile = _profile;

        // the help: on Display 2 with two views, on the film (hidden until F9) with one
        GameObject canvasObject = new GameObject("Help");
        canvasObject.transform.SetParent(_rig.transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        canvas.targetDisplay = _twoViews ? 1 : 0;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject textObject = new GameObject("Text");
        textObject.transform.SetParent(canvasObject.transform, false);
        _help = textObject.AddComponent<Text>();
        _help.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _help.fontSize = 22;
        _help.color = new Color(0.6f, 0.95f, 1f, 1f);
        _help.alignment = TextAnchor.LowerLeft;
        _help.horizontalOverflow = HorizontalWrapMode.Overflow;
        _help.verticalOverflow = VerticalWrapMode.Overflow;
        _help.raycastTarget = false;
        RectTransform rect = _help.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30f, 30f);
        rect.offsetMax = new Vector2(-30f, -30f);
    }

    // The film starts (and the drone comes back) exactly on the picture the player sees
    private void StartFromGameCamera()
    {
        Transform view = _gameCamera.transform;
        _position = view.position;
        TakeAngles(view.rotation);

        // The game camera is "physical": its field of view is not what the screen shows. Its matrix is.
        _startZoom = _gameCamera.orthographic
            ? 40f
            : 2f * Mathf.Atan(1f / _gameCamera.projectionMatrix.m11) * Mathf.Rad2Deg;
        _startZoom = Mathf.Clamp(_startZoom, ZoomLimits.x, ZoomLimits.y);
        _zoom = _startZoom;
        _tilt = 0f;

        StopMoving();

        _ball = RealBall();
        _lastRealBall = _ball;
        _ballVelocity = Vector3.zero;
        _focus = Mathf.Max(0.5f, Vector3.Distance(_position, _ball));
    }

    private void StopMoving()
    {
        _moveVelocity = Vector3.zero;
        _turnVelocity = Vector2.zero;
        _zoomVelocity = 0f;
        _tiltVelocity = 0f;
        _resetLens = false;
    }

    private void TakeAngles(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        AnglesOf(forward, out _yaw, out _pitch);
    }

    private static void AnglesOf(Vector3 direction, out float yaw, out float pitch)
    {
        float flat = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
        yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg;
    }

    // ------------------------------------------------------------------
    // THE GAMEPAD BELONGS TO THE CAMERA
    // ------------------------------------------------------------------
    // Two ways lead from a gamepad to the game, and both are closed here:
    //   1) the Input Actions (move, jump, menus...): they may use every device EXCEPT the filming pad
    //   2) scripts that read "Gamepad.current": they get a fake pad that nobody touches
    private void TakeThePad()
    {
        _idlePad = InputSystem.AddDevice<Gamepad>("MarketingCam_IdlePad");

        var allowed = new List<InputDevice>();
        foreach (InputDevice device in InputSystem.devices)
        {
            if (device != _pad && device != _idlePad) allowed.Add(device);
        }
        InputDevice[] devices = allowed.ToArray();

        _assets.Clear();
        foreach (InputActionAsset asset in Resources.FindObjectsOfTypeAll<InputActionAsset>())
        {
            if (asset.devices.HasValue) continue;   // somebody else already chose its devices
            asset.devices = devices;
            _assets.Add(asset);
        }

        InputSystem.onAfterUpdate += ShowIdlePad;
        ShowIdlePad();
        ButtonPrompt.SetDevice(false);              // the signs show the keys of the keyboard
    }

    private void ShowIdlePad()
    {
        if (_idlePad != null && _idlePad.added) _idlePad.MakeCurrent();
    }

    private void GiveThePadBack()
    {
        InputSystem.onAfterUpdate -= ShowIdlePad;

        foreach (InputActionAsset asset in _assets)
        {
            if (asset != null) asset.devices = null;
        }
        _assets.Clear();

        if (_idlePad != null && _idlePad.added) InputSystem.RemoveDevice(_idlePad);
        _idlePad = null;

        if (_pad != null && _pad.added) _pad.MakeCurrent();
        _pad = null;
    }

    private void ReadButtons()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f9Key.wasPressedThisFrame) { _showHelp = !_showHelp; WriteHelp(); }
        }

        bool changed = true;
        if (_pad.buttonNorth.wasPressedThisFrame) SetMode((ShotMode)(((int)_mode + 1) % 3));
        else if (_pad.buttonWest.wasPressedThisFrame) _slow = !_slow;
        else if (_pad.buttonEast.wasPressedThisFrame) _frozen = !_frozen;
        else if (_pad.buttonSouth.wasPressedThisFrame) _blur = !_blur;
        else if (_pad.startButton.wasPressedThisFrame) _handheld = (_handheld + 1) % 3;
        else if (_pad.selectButton.wasPressedThisFrame) ToggleWorldLight();
        else if (_pad.rightShoulder.wasPressedThisFrame) ChangeSpeed(1);
        else if (_pad.leftShoulder.wasPressedThisFrame) ChangeSpeed(-1);
        else changed = false;

        // a click on one stick counts when it is RELEASED, and only if the other one was not down (that is start / stop)
        bool left = _pad.leftStickButton.isPressed;
        bool right = _pad.rightStickButton.isPressed;
        if (left && right) _waitReleaseClicks = true;

        if (!_waitReleaseClicks && !_waitRelease)
        {
            if (_pad.leftStickButton.wasReleasedThisFrame) _resetLens = true;
            if (_pad.rightStickButton.wasReleasedThisFrame) Recenter();
        }

        if (!left && !right)
        {
            _waitReleaseClicks = false;
            _waitRelease = false;
        }

        if (changed) WriteHelp();
    }

    // The dead zone, then the curve: 0 to 1, keeps the direction of the stick
    private Vector2 Shape(Vector2 stick)
    {
        float push = stick.magnitude;
        if (push <= StickDeadZone) return Vector2.zero;

        float amount = Mathf.Clamp01((push - StickDeadZone) / (1f - StickDeadZone));
        return stick / push * Mathf.Pow(amount, StickPrecision);
    }

    // The same for a trigger: 0 to 1
    private float Shape(float press)
    {
        float amount = Mathf.Clamp01((press - 0.05f) / 0.95f);
        return Mathf.Pow(amount, StickPrecision);
    }

    // ------------------------------------------------------------------
    // SPEED STEPS (RB / LB)
    // ------------------------------------------------------------------
    private void ChangeSpeed(int direction)
    {
        int last = SpeedSteps != null ? SpeedSteps.Length - 1 : 0;
        _speedStep = Mathf.Clamp(_speedStep + direction, 0, Mathf.Max(0, last));
    }

    private float StepValue()
    {
        if (SpeedSteps == null || SpeedSteps.Length == 0) return 1f;
        return Mathf.Max(0.01f, SpeedSteps[Mathf.Clamp(_speedStep, 0, SpeedSteps.Length - 1)]);
    }

    private int NormalStep()
    {
        int best = 0;
        for (int i = 1; SpeedSteps != null && i < SpeedSteps.Length; i++)
        {
            if (Mathf.Abs(SpeedSteps[i] - 1f) < Mathf.Abs(SpeedSteps[best] - 1f)) best = i;
        }
        return best;
    }

    // ------------------------------------------------------------------
    // THE SHOTS
    // ------------------------------------------------------------------
    private void SetMode(ShotMode mode)
    {
        if (_player == null) mode = ShotMode.Drone;

        // no jump in the picture: every shot starts from where the camera is
        if (mode == ShotMode.FollowBall)
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 seen = Quaternion.Inverse(rotation) * (_ball - _position);   // the ball, seen by the camera

            _offset = new Vector3(-seen.x, -seen.y, seen.z);
            if (!InPicture(seen)) _offset = new Vector3(0f, 0f, FollowDistance);   // it was not in the picture: go to it
        }
        else if (mode == ShotMode.Tripod)
        {
            // the camera turns smoothly toward the ball
            _aimOffset = Vector2.zero;
            _aimYaw = _yaw;
            _aimPitch = _pitch;
            _aimYawVelocity = 0f;
            _aimPitchVelocity = 0f;
        }

        _mode = mode;
        _recenter = false;
        _moveVelocity = Vector3.zero;
        _turnVelocity = Vector2.zero;
        WriteHelp();
    }

    private bool InPicture(Vector3 seen)
    {
        if (seen.z < MinFollowDistance) return false;
        float halfHeight = seen.z * Mathf.Tan(_zoom * 0.5f * Mathf.Deg2Rad);
        return Mathf.Abs(seen.y) < halfHeight && Mathf.Abs(seen.x) < halfHeight * _film.aspect;
    }

    private void Recenter()
    {
        if (_mode == ShotMode.Drone) StartFromGameCamera();
        else _recenter = true;
    }

    private Vector3 RealBall()
    {
        if (_player == null) return _position + Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward * FollowDistance;
        return _player.transform.position + _player.transform.up * BallCenterHeight;
    }

    private void FollowTheBall(float dt)
    {
        Vector3 real = RealBall();

        if ((real - _lastRealBall).sqrMagnitude > CutDistance * CutDistance)
        {
            // it respawned: cut with it instead of flying across the level
            _ball = real;
            _ballVelocity = Vector3.zero;
        }
        else if (FollowSmoothing <= 0f)
        {
            _ball = real;
        }
        else
        {
            _ball = Vector3.SmoothDamp(_ball, real, ref _ballVelocity, FollowSmoothing, Mathf.Infinity, dt);
        }

        _lastRealBall = real;
    }

    private void MoveCamera(float dt)
    {
        Vector2 move = Shape(_pad.leftStick.ReadUnprocessedValue());
        Vector2 look = Shape(_pad.rightStick.ReadUnprocessedValue());
        float height = (Shape(_pad.rightTrigger.ReadValue()) - Shape(_pad.leftTrigger.ReadValue())) * UpDownSpeed;

        // a new speed step comes in smoothly: no jerk in the film. The slow steps also calm the turning, the fast ones do not speed it up.
        _speedNow = Ease(_speedNow, StepValue(), 0.4f, dt);
        float speed = MoveSpeed * _speedNow;
        float turn = TurnSpeed * Mathf.Clamp(Mathf.Sqrt(_speedNow), 0.3f, 1f) * Mathf.Clamp(_zoom / 40f, 0.2f, 1f);

        // zoom and tilt
        Vector2 cross = _pad.dpad.ReadValue();
        _zoomVelocity = Ease(_zoomVelocity, -cross.y * ZoomSpeed, TurnSmoothing, dt);
        _tiltVelocity = Ease(_tiltVelocity, -cross.x * TiltSpeed, TurnSmoothing, dt);
        if (cross != Vector2.zero) _resetLens = false;
        if (_resetLens)
        {
            _zoom = Ease(_zoom, _startZoom, 0.3f, dt);
            _tilt = Ease(_tilt, 0f, 0.3f, dt);
            if (Mathf.Abs(_zoom - _startZoom) < 0.01f && Mathf.Abs(_tilt) < 0.01f) _resetLens = false;
        }
        _zoom = Mathf.Clamp(_zoom + _zoomVelocity * dt, ZoomLimits.x, ZoomLimits.y);
        _tilt = Mathf.Clamp(_tilt + _tiltVelocity * dt, -MaxTilt, MaxTilt);

        // turning (degrees per second)
        Vector2 wantedTurn = new Vector2(look.x, InvertLookY ? look.y : -look.y) * turn;
        _turnVelocity.x = Ease(_turnVelocity.x, wantedTurn.x, TurnSmoothing, dt);
        _turnVelocity.y = Ease(_turnVelocity.y, wantedTurn.y, TurnSmoothing, dt);

        if (_mode == ShotMode.FollowBall) MoveAroundBall(move, height, speed, dt);
        else MoveFreely(move, height, speed, dt);
    }

    // DRONE and TRIPOD: the left stick moves the camera in the world
    private void MoveFreely(Vector2 move, float height, float speed, float dt)
    {
        bool drone = _mode == ShotMode.Drone;

        if (drone)
        {
            _yaw += _turnVelocity.x * dt;
            _pitch = Mathf.Clamp(_pitch + _turnVelocity.y * dt, -89f, 89f);
        }

        Quaternion heading = Quaternion.Euler(drone && FlyWhereYouLook ? _pitch : 0f, _yaw, 0f);
        Vector3 wanted = heading * new Vector3(move.x, 0f, move.y) + Vector3.up * height;
        _moveVelocity = Ease(_moveVelocity, wanted * speed, MoveSmoothing, dt);
        _position += _moveVelocity * dt;

        if (drone) return;

        // TRIPOD: always turns toward the ball. The right stick moves the ball in the picture.
        if (_recenter)
        {
            _aimOffset = Vector2.Lerp(_aimOffset, Vector2.zero, Blend(0.3f, dt));
            if (_aimOffset.sqrMagnitude < 0.0001f || _turnVelocity.sqrMagnitude > 1f) _recenter = false;
        }
        _aimOffset.x = Mathf.Clamp(_aimOffset.x + _turnVelocity.x * dt, -60f, 60f);
        _aimOffset.y = Mathf.Clamp(_aimOffset.y + _turnVelocity.y * dt, -60f, 60f);

        Vector3 toBall = _ball - _position;
        if (toBall.sqrMagnitude > 0.01f)
        {
            AnglesOf(toBall, out float yaw, out float pitch);
            _aimYaw = Mathf.SmoothDampAngle(_aimYaw, yaw, ref _aimYawVelocity, TripodSmoothing, Mathf.Infinity, dt);
            _aimPitch = Mathf.SmoothDampAngle(_aimPitch, pitch, ref _aimPitchVelocity, TripodSmoothing, Mathf.Infinity, dt);
        }

        _yaw = _aimYaw + _aimOffset.x;
        _pitch = Mathf.Clamp(_aimPitch + _aimOffset.y, -89f, 89f);
    }

    // FOLLOW BALL: the right stick turns around the ball, the left stick goes closer / away and slides the picture
    private void MoveAroundBall(Vector2 move, float height, float speed, float dt)
    {
        _yaw += _turnVelocity.x * dt;
        _pitch = Mathf.Clamp(_pitch + _turnVelocity.y * dt, -89f, 89f);

        Vector3 wanted = new Vector3(move.x, height, -move.y) * speed;
        _moveVelocity = Ease(_moveVelocity, wanted, MoveSmoothing, dt);
        _offset += _moveVelocity * dt;
        _offset.z = Mathf.Max(_offset.z, MinFollowDistance);

        if (_recenter)
        {
            Vector3 middle = new Vector3(0f, 0f, _offset.z);
            _offset = Vector3.Lerp(_offset, middle, Blend(0.3f, dt));
            if ((_offset - middle).sqrMagnitude < 0.0001f || wanted.x != 0f || wanted.y != 0f) _recenter = false;
        }

        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        _position = _ball + rotation * new Vector3(_offset.x, _offset.y, -_offset.z);
    }

    // the same smoothing at any frame rate
    private static float Blend(float seconds, float dt)
    {
        return seconds <= 0f ? 1f : 1f - Mathf.Exp(-dt * 3f / seconds);
    }

    private static float Ease(float from, float to, float seconds, float dt)
    {
        return Mathf.Lerp(from, to, Blend(seconds, dt));
    }

    private static Vector3 Ease(Vector3 from, Vector3 to, float seconds, float dt)
    {
        return Vector3.Lerp(from, to, Blend(seconds, dt));
    }

    private void PlaceCamera(float dt)
    {
        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, _tilt);
        Vector3 position = _position;

        // handheld: slow random waves, never the same twice
        float wanted = _handheld == 0 ? 0f : _handheld == 1 ? 1f : HandheldStrong;
        _shakeBlend = Mathf.MoveTowards(_shakeBlend, wanted, dt * 3f);
        if (_shakeBlend > 0f)
        {
            _shakeTime += dt * HandheldRhythm;
            float angle = HandheldAngle * _shakeBlend * Mathf.Clamp(_zoom / 40f, 0.25f, 1f);   // zoomed in, it would look much stronger
            float distance = HandheldMove * _shakeBlend;
            position += rotation * new Vector3(Wave(0f), Wave(10f), 0f) * distance;
            rotation *= Quaternion.Euler(Wave(20f) * angle, Wave(30f) * angle, Wave(40f) * angle * 0.5f);
        }

        _film.transform.SetPositionAndRotation(position, rotation);
        _film.fieldOfView = _zoom;

        if (_directionCamera != null) _directionCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    private float Wave(float seed)
    {
        float big = Mathf.PerlinNoise(_shakeTime, seed) - 0.5f;
        float small = Mathf.PerlinNoise(_shakeTime * 3.1f, seed + 5f) - 0.5f;
        return big * 2f + small * 0.6f;
    }

    // ------------------------------------------------------------------
    // SLOW MOTION AND FREEZE
    // ------------------------------------------------------------------
    // Menus stop the game with Time.timeScale = 0 and put 1 when they close. So: we only touch the speed when it is 1
    // or the value we gave ourselves. Any other value belongs to somebody else.
    private void ApplyGameSpeed()
    {
        float wanted = _frozen ? FrozenSpeed : _slow ? SlowMotionSpeed : 1f;
        float now = Time.timeScale;
        if (now == 0f) return;

        if (Mathf.Approximately(now, 1f) || Mathf.Approximately(now, _appliedSpeed))
        {
            if (now != wanted) Time.timeScale = wanted;
            _appliedSpeed = wanted;
        }
    }

    // ------------------------------------------------------------------
    // BLUR
    // ------------------------------------------------------------------
    private void UpdateBlur(float dt)
    {
        _dof.mode.value = _blur ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off;
        if (!_blur) return;

        // how far the ball is IN FRONT of the camera (that is what the lens measures)
        float distance = Mathf.Max(0.5f, Vector3.Dot(_ball - _position, _film.transform.forward));
        _focus = Ease(_focus, distance, FocusSmoothing, dt);
        _dof.focusDistance.value = _focus;

        // URP: blur = focal length squared / (1000 x aperture x distance). Turned around, the blur stays the same at any distance.
        _dof.focalLength.value = Mathf.Clamp(Mathf.Sqrt(BlurStrength * 1000f * _focus), 1f, 300f);
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        bool film = camera == _film;
        if (_volume != null) _volume.weight = film ? 1f : 0f;
        if (film) LendWave();
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (_volume != null) _volume.weight = 0f;
        ReturnWave();
    }

    // ------------------------------------------------------------------
    // LIGHT UP (the save and the locks are never touched)
    // ------------------------------------------------------------------
    // The neon shaders melt into black with the distance, so a wide shot stays dark even when a world is lit.
    // They also know the "light wave" of the celebrations (PowerOnWave): what it has crossed is fully lit and ignores the distance.
    // We lend them a wave of our own, ONLY while the film camera draws: the player's picture and the materials do not change.
    private void LendWave()
    {
        if (_light <= 0f || _waveLent) return;

        _oldWaveLook = Shader.GetGlobalVector(WaveLookId);
        if (_oldWaveLook.x > 0.5f) return;   // a real celebration is playing its own wave: leave it alone

        _oldWave = Shader.GetGlobalVector(WaveId);
        _oldWaveTint = Shader.GetGlobalVector(WaveTintId);
        _oldDarkTint = Shader.GetGlobalVector(DarkTintId);
        _waveLent = true;

        // slow at first (you see it leave the ball), then faster and faster
        float reach = LightWaveDistance * _light * _light;
        Color color = LightWaveColor;
        Shader.SetGlobalVector(WaveId, new Vector4(_waveStart.x, _waveStart.y, _waveStart.z, reach));
        Shader.SetGlobalVector(WaveLookId, new Vector4(1f, 6f, LightWaveFront, 1f));
        // at the end there is no front left, everything is simply lit
        float front = _light < 1f && LightWaveFront > 0f ? 1f : 0f;
        Shader.SetGlobalVector(WaveTintId, new Vector4(color.r * front, color.g * front, color.b * front, 0f));
        // white: every object keeps its own color
        Shader.SetGlobalVector(DarkTintId, new Vector4(1f, 1f, 1f, 0f));
    }

    private void ReturnWave()
    {
        if (!_waveLent) return;
        _waveLent = false;

        Shader.SetGlobalVector(WaveId, _oldWave);
        Shader.SetGlobalVector(WaveLookId, _oldWaveLook);
        Shader.SetGlobalVector(WaveTintId, _oldWaveTint);
        Shader.SetGlobalVector(DarkTintId, _oldDarkTint);
    }

    private void ToggleWorldLight()
    {
        _lightWorlds = !_lightWorlds;
        if (!_lightWorlds) return;

        if (_light <= 0f) _waveStart = _ball;
        if (_director == null && HubLightDirector.Instance != null) CollectZones();
    }

    private void CollectZones()
    {
        _director = HubLightDirector.Instance;
        _savedTestWorlds = _director.TestOpenedWorlds;
        _zones.Clear();

        // HubSocketGlow keeps what it switched off in a private list. If that name ever changes, those few objects just stay hidden.
        FieldInfo hiddenField = typeof(HubSocketGlow).GetField("_hidden", BindingFlags.Instance | BindingFlags.NonPublic);

        foreach (HubSocketGlow glow in FindObjectsByType<HubSocketGlow>(FindObjectsSortMode.None))
        {
            if (glow.Lit > 0f || glow.Roots == null) continue;   // already open

            foreach (Transform root in glow.Roots)
            {
                if (root == null) continue;
                foreach (Renderer item in root.GetComponentsInChildren<Renderer>(true))
                {
                    Material material = item.sharedMaterial;
                    if (material != null && material.HasProperty(ZoneId))
                        _zones.Add(new ZoneRenderer { Glow = glow, Renderer = item });
                }
            }

            if (hiddenField != null && hiddenField.GetValue(glow) is List<Renderer> hidden)
            {
                foreach (Renderer item in hidden)
                    _zones.Add(new ZoneRenderer { Glow = glow, Renderer = item, Hidden = true });
            }
        }
    }

    private void UpdateWorldLight(float dt)
    {
        float before = _light;
        _light = Mathf.MoveTowards(_light, _lightWorlds ? 1f : 0f, dt / Mathf.Max(0.05f, LightWaveTime));

        _brightness.postExposure.overrideState = _light > 0f;
        _brightness.postExposure.value = LightUpBrightness * _light;

        // only in the hub from here
        if (_director == null) return;

        // the aurora and the motes of the lobby follow this number (it is the director's own test field)
        _director.TestOpenedWorlds = _lightWorlds ? _director.Locks.Length : _savedTestWorlds;
        if (_light != before) ApplyZones();

        // the lobby: the director wrote its value a moment ago, we write ours on top
        float lobby = Mathf.Lerp(_director.LobbyLight, _director.LobbyLightAlive, Mathf.Max(_director.Alive, _light));
        Shader.SetGlobalVector(WorldId, new Vector4(lobby, _director.FaintOutline, 0f, lobby));

        if (!_lightWorlds && _light <= 0f)
        {
            _director = null;
            _zones.Clear();
        }
    }

    private void ApplyZones()
    {
        float smooth = Mathf.SmoothStep(0f, 1f, _light);

        for (int i = 0; i < _zones.Count; i++)
        {
            ZoneRenderer zone = _zones[i];
            if (zone.Renderer == null || zone.Glow == null) continue;
            if (zone.Glow.Lit > 0f) continue;   // the player really opened this world meanwhile: its own script lights it

            if (zone.Hidden)
            {
                zone.Renderer.enabled = _light > 0.5f;
                continue;
            }

            zone.Renderer.GetPropertyBlock(_block);
            _block.SetFloat(ZoneId, Mathf.Lerp(zone.Glow.ClosedLight, zone.Glow.OpenLight, smooth));
            zone.Renderer.SetPropertyBlock(_block);
        }
    }

    // ------------------------------------------------------------------
    // THE HUD
    // ------------------------------------------------------------------
    // F8 works all the time. Each mode has its own choice.
    private void CheckHudKey()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.f8Key.wasPressedThisFrame) return;

        if (IsFilming) _hudOnFilm = !_hudOnFilm;
        else _normalHudHidden = !_normalHudHidden;

        _nextHudScan = 0f;
        _nextCanvasScan = 0f;
    }

    // ONE PICTURE (the normal game, or the film in a build): only the HUD pieces become transparent.
    // We never switch their objects or canvases on or off: the shop, the races and the cards do that themselves.
    private void UpdateHud()
    {
        // with two views the player keeps the HUD on Display 2
        bool hide = IsFilming ? !_twoViews && !_hudOnFilm : _normalHudHidden;

        if (!hide)
        {
            ShowHud();
            return;
        }

        // some pieces appear later: look again every second
        if (_hudHidden && Time.unscaledTime < _nextHudScan) return;
        _nextHudScan = Time.unscaledTime + 1f;
        _hudHidden = true;

        // levels: everything inside the "HUD" object. The end card and the fade are beside it, they stay.
        foreach (LevelHUD hud in FindObjectsByType<LevelHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Transform pieces = hud.transform.Find("HUD");
            if (pieces != null) HidePiece(pieces.gameObject);
        }

        // the hub
        foreach (HubStarCounter counter in FindObjectsByType<HubStarCounter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            HidePiece(counter.gameObject);
        foreach (HubRaceHud race in FindObjectsByType<HubRaceHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (race.RunPanel != null) HidePiece(race.RunPanel);
        }

        // the tutorial
        foreach (CalloutPrompt prompt in FindObjectsByType<CalloutPrompt>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            HidePiece(prompt.gameObject);

        // the debug text (F3)
        foreach (DebugOverlay overlay in FindObjectsByType<DebugOverlay>(FindObjectsSortMode.None))
        {
            if (!overlay.enabled) continue;
            overlay.enabled = false;
            _debugTexts.Add(overlay);
        }
    }

    private void HidePiece(GameObject piece)
    {
        bool added = !piece.TryGetComponent(out CanvasGroup group);
        if (added) group = piece.AddComponent<CanvasGroup>();

        for (int i = 0; i < _hudPieces.Count; i++)
        {
            if (_hudPieces[i].Group == group)
            {
                group.alpha = 0f;
                return;
            }
        }

        _hudPieces.Add(new HudPiece { Group = group, Alpha = group.alpha, Added = added });
        group.alpha = 0f;
    }

    private void ShowHud()
    {
        if (!_hudHidden) return;
        _hudHidden = false;

        for (int i = 0; i < _hudPieces.Count; i++)
        {
            HudPiece piece = _hudPieces[i];
            if (piece.Group == null) continue;   // its scene is gone

            piece.Group.alpha = piece.Alpha;
            if (piece.Added) Destroy(piece.Group);
        }
        _hudPieces.Clear();

        for (int i = 0; i < _debugTexts.Count; i++)
        {
            if (_debugTexts[i] != null) _debugTexts[i].enabled = true;
        }
        _debugTexts.Clear();
    }

    // TWO VIEWS: the HUD and the menus move to Display 2, with the player
    private void UpdateCanvases()
    {
        bool hide = !_hudOnFilm;

        // some canvases appear later (cards, prompts): look again every second
        if (Time.unscaledTime >= _nextCanvasScan)
        {
            _nextCanvasScan = Time.unscaledTime + 1f;
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (canvas.targetDisplay != 0 || canvas.transform.IsChildOf(transform)) continue;
                if (_canvases.Contains(canvas)) continue;

                _canvases.Add(canvas);
                if (_canvasesHidden) canvas.targetDisplay = 1;
            }
        }

        if (hide == _canvasesHidden) return;

        _canvasesHidden = hide;
        for (int i = 0; i < _canvases.Count; i++)
        {
            if (_canvases[i] != null) _canvases[i].targetDisplay = hide ? 1 : 0;
        }
    }

    private void WriteHelp()
    {
        if (_help == null) return;

        _help.enabled = _showHelp;
        if (!_showHelp) return;

        _text.Clear();
        _text.Append("MARKETING CAM   shot: ").Append(_mode.ToString());
        if (_slow) _text.Append("   SLOW MOTION");
        if (_frozen) _text.Append("   FROZEN");
        if (_blur) _text.Append("   BLUR");
        if (_handheld == 1) _text.Append("   HANDHELD SOFT");
        if (_handheld == 2) _text.Append("   HANDHELD STRONG");
        if (_lightWorlds) _text.Append("   LIGHT UP");
        _text.Append("   speed x").Append(StepValue().ToString("0.##"));
        _text.Append("\nLeft stick move   Right stick look   RT / LT up / down   RB / LB speed + / -   D-pad zoom / tilt");
        _text.Append("\nY next shot   X slow motion   B freeze   A blur   Start handheld (soft, strong)   Select light up");
        _text.Append("\nL3 reset zoom and tilt   R3 back to the ball   Hold L3 + R3 (or F7) stop   F8 HUD in the film   F9 hide this");
        _help.text = _text.ToString();
    }

    // ------------------------------------------------------------------
    // ONE PICTURE: FORWARD FOLLOWS THE FILM
    // ------------------------------------------------------------------
    // In 3D the ball moves relative to CC_ELEMENTO.PlayerCamera. We lend it a camera that turns with the film.
    // Its priority is the lowest possible: it never takes the screen.
    private void TakeDirections()
    {
        if (PlayerDirections != Directions.FollowTheFilmCamera) return;
        if (_player == null || _player.IsSideScroller || _player.PlayerCamera == null) return;

        GameObject lent = new GameObject("Directions");
        lent.transform.SetParent(_rig.transform, false);
        lent.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        lent.SetActive(false);
        _directionCamera = lent.AddComponent<CinemachineCamera>();
        _directionCamera.Priority = -100000;
        _directionCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
        lent.SetActive(true);

        _playerCamera = _player.PlayerCamera;
        _player.PlayerCamera = _directionCamera;
    }
#endif
}