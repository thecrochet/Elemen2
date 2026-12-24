using System;
using Elemento.Audio;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// HubUnlockDirector: ONE in the hub. When a HubLock opens during play and a HubUnlockShot belongs to it, it plays that shot:
//   - at once: the controls are off (the ball's actions and the manual restart), the pause and cabinet menus, the mouse camera and the
//     HUD too. The game is NOT paused: effects and music go on.
//   - it waits until the ball stands still on the ground (Max Settle Wait at most), then the camera leaves the gameplay view,
//     follows the shot, and lands exactly on the gameplay view again: a cut with no blend, the controls come back.
//   - the ball is never moved. If it dies or respawns anyway, the shot ends at once and the world is finished (revealed, bridge whole).
//   - two locks at the same moment: the second shot waits for the first.
//   - a shot with an Early Start (Earth) starts at the hit on its landslide, with no wait; its lock opens while it plays.
// Every way out (the end, death, Disable, Destroy, an error) gives everything back and finishes the world.
// Music: the hub track's layer of each world is on once the world is revealed (asked for early by a shot, so it is playing at the reveal).
// A lock with no shot is revealed in the same frame it opens, as before.
// TEST: in Play mode, put a shot in "Test Shot" and use the context menu "Play Test Shot": nothing is saved, the world is put back after.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class HubUnlockDirector : MonoBehaviour
{
    [Serializable]
    public struct LockQuadrant
    {
        public HubLock Lock;
        [Tooltip("The hub track's quadrant: 0 Fire, 1 Earth, 2 Air, 3 Water, 4 Core.")]
        [Range(0, 4)] public int Quadrant;
    }

    public static HubUnlockDirector Instance { get; private set; }

    [Header("Links")]
    public CC_ELEMENTO Player;
    [Tooltip("The gameplay Cinemachine camera of the hub (the CameraRig's).")]
    public CinemachineCamera GameplayCamera;
    [Tooltip("A Cinemachine camera of its own, high priority, no Follow / Look At, its object switched OFF.")]
    public CinemachineCamera ShotCamera;
    [Tooltip("The shots, one per world. Found by themselves if empty.")]
    public HubUnlockShot[] Shots;
    [Tooltip("The card with the world's name.")]
    public HubUnlockText Text;
    [Tooltip("HUD hidden during a shot (the chip counter...).")]
    public Canvas[] HideDuringShot;

    [Header("Start")]
    [Tooltip("Seconds at most to wait for the ball to stand still on the ground before the camera leaves.")]
    [Min(0f)] public float MaxSettleWait = 0.6f;
    [Tooltip("Below this speed (units / second) the ball counts as still.")]
    [Min(0.01f)] public float StillSpeed = 0.4f;
    [Tooltip("A jump of the ball bigger than this (units) in one frame = a respawn: the shot ends.")]
    [Min(0.5f)] public float RespawnJump = 3f;

    [Header("Music")]
    [Tooltip("The hub track. The layers are only touched while the engine plays this track.")]
    public MusicTrackAsset HubTrack;
    public LockQuadrant[] Quadrants;

    [Header("Test (Play mode)")]
    public HubUnlockShot TestShot;
    [Tooltip("-1 = the pad touched last, or the block broken last (or the first route). 0, 1, 2 = that route.")]
    public int TestRoute = -1;
    [Tooltip("Editor / development build: one line at the end of each shot with its longest frame.")]
    public bool LogFrameTimes = true;

    public bool IsPlaying => _state != State.Idle;

    private enum State { Idle, Settling, Playing }

    private State _state = State.Idle;
    private HubUnlockShot _shot;
    private bool _testing;
    private bool _early;            // started before its lock opened (HubUnlockShot > Early Start)
    private int _testCountdown;     // frames before a Test Shot hits its landslide
    private int _route;
    private float _time;
    private float _settle;
    private Vector3 _ballAt;
    private float _longest;
    private int _longestFrame;
    private int _frames;
    private Quaternion _lastRotation;
    private float _fastestTurn;     // degrees per second
    private float _fastestTurnAt;

    // the queue (a lock opened while another shot plays)
    private HubUnlockShot[] _queue;
    private int[] _queueRoute;
    private bool[] _queueTest;
    private int _queued;

    // what was switched off, to give it back
    private InputActionReference[] _actions;
    private bool[] _actionWasOn;
    private InputAction _restart;
    private bool _restartWasOn;
    private CinemachineInputAxisController _axis;
    private bool _axisWasOn;
    private CinemachineVirtualCameraBase.StandbyUpdateMode _standby;
    private PauseMenu[] _pauses;
    private bool[] _pauseWasOn;
    private CabinetMenu[] _cabinets;
    private bool[] _cabinetWasOn;
    private bool[] _hudWasOn;
    private bool _locked;
    private KinematicCharacterMotor _motor;
    private CinemachineBrain _brain;
    private CinemachineBlendDefinition _blend;
    private CinemachineBlenderSettings _customBlends;
    private int _restoreBlendFrames;
    private bool _blendSaved;
    private static bool s_quitting;

    // the music
    private ElementoMusicEngine _engine;
    private float _nextEngineSearch;
    private bool _applied;          // the engine plays: the layers were set
    private bool[] _layerAsked = new bool[5];
    private bool _testLayerWas;
    private int _testQuadrant = -1;
    private HubSocketGlow[] _glows;
    private HubBgQuadrantGlow[] _bgGlows;
    private HubDropHatch[] _hatches;

    // ------------------------------------------------------------------
    // SETUP: everything found and made here, nothing during play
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
        Instance = this;

        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();
        if (Shots == null || Shots.Length == 0)
            Shots = FindObjectsByType<HubUnlockShot>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        _queue = new HubUnlockShot[Mathf.Max(Shots.Length, 1)];
        _queueRoute = new int[_queue.Length];
        _queueTest = new bool[_queue.Length];

        if (Player != null)
        {
            _motor = Player.GetComponent<KinematicCharacterMotor>();
            _actions = new[] { Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
                               Player.RunAction, Player.GravityFlipAction, Player.GlideAction };
            _actionWasOn = new bool[_actions.Length];
        }

        if (GameplayCamera != null) _axis = GameplayCamera.GetComponent<CinemachineInputAxisController>();
        if (ShotCamera != null) ShotCamera.gameObject.SetActive(false);
        _hudWasOn = new bool[HideDuringShot != null ? HideDuringShot.Length : 0];

        _glows = FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _bgGlows = FindObjectsByType<HubBgQuadrantGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _hatches = FindObjectsByType<HubDropHatch>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (Player == null || GameplayCamera == null || ShotCamera == null)
            Debug.LogWarning("HubUnlockDirector: Player, Gameplay Camera or Shot Camera is missing: the worlds open with no shot.", this);
    }

    private void OnEnable()
    {
        foreach (HubUnlockShot shot in Shots)
            if (shot != null && shot.EarlyStart != null) shot.EarlyStart.Started += OnLandslide;

        if (Quadrants == null) return;
        foreach (LockQuadrant q in Quadrants)
            if (q.Lock != null) q.Lock.Revealed += OnRevealed;
    }

    private void Start()
    {
        foreach (HubUnlockShot shot in Shots)
            if (shot != null) shot.Prepare();

        UpdateMusic();
    }

    private void OnDisable()
    {
        foreach (HubUnlockShot shot in Shots)
            if (shot != null && shot.EarlyStart != null) shot.EarlyStart.Started -= OnLandslide;
        if (_testCountdown > 0)
        {
            _testCountdown = 0;
            if (!s_quitting && _testShot != null) EndTest(_testShot);
            _testShot = null;
        }

        if (Quadrants != null)
            foreach (LockQuadrant q in Quadrants)
                if (q.Lock != null) q.Lock.Revealed -= OnRevealed;

        // never leave the game without controls, or a world half open.
        // Quitting (or Stop in the Editor): the open is saved, the world loads lit next time: only the controls (shared by every scene) come back.
        if (_state != State.Idle)
        {
            if (s_quitting) { _state = State.Idle; UnlockEverything(); }
            else EndShot(true);
        }
        _queued = 0;
        RestoreBlends();
    }

    private void OnDestroy()
    {
        if (_state != State.Idle) { _state = State.Idle; UnlockEverything(); }
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // A LOCK OPENS (HubLock.Open)
    // ------------------------------------------------------------------
    // true = a shot takes it (it reveals the world itself). false = reveal now.
    public bool TryPlay(HubLock hubLock)
    {
        if (!isActiveAndEnabled || Player == null || GameplayCamera == null || ShotCamera == null) return false;

        HubUnlockShot shot = ShotOf(hubLock);
        if (shot == null) return false;
        if (_state != State.Idle && _shot == shot) return true;   // an early start: its shot is already playing

        int route = hubLock.IsTesting && TestRoute >= 0 ? TestRoute : shot.FindRoute(hubLock.LastContact, hubLock.LastBlock);
        if (_state == State.Idle) StartShot(shot, route, hubLock.IsTesting);
        else if (_queued < _queue.Length)
        {
            _queue[_queued] = shot;
            _queueRoute[_queued] = route;
            _queueTest[_queued] = hubLock.IsTesting;
            _queued++;
        }
        else return false;

        return true;
    }

    // the keystone of a landslide broke: its shot starts now, the lock opens when the whole pile is down
    private void OnLandslide(HubLandslide landslide)
    {
        if (!isActiveAndEnabled || Player == null || GameplayCamera == null || ShotCamera == null) return;
        if (_state != State.Idle) return;   // another shot plays: this one waits for its lock, in the queue

        foreach (HubUnlockShot shot in Shots)
        {
            if (shot == null || shot.EarlyStart != landslide || !shot.isActiveAndEnabled) continue;
            if (shot.Lock == null || shot.Lock.IsOpen) continue;
            StartShot(shot, shot.FindRoute(null), shot.Lock.IsTesting, true);
            return;
        }
    }

    private HubUnlockShot ShotOf(HubLock hubLock)
    {
        foreach (HubUnlockShot shot in Shots)
            if (shot != null && shot.Lock == hubLock && shot.isActiveAndEnabled) return shot;
        return null;
    }

    private void StartShot(HubUnlockShot shot, int route, bool testing, bool early = false)
    {
        _early = early;
        _fastestTurn = 0f;
        _fastestTurnAt = 0f;
        _shot = shot;
        _route = route;
        _testing = testing;
        _state = State.Settling;
        _settle = 0f;
        _time = 0f;
        _longest = 0f;
        _longestFrame = 0;
        _frames = 0;
        _ballAt = Player.transform.position;

        try
        {
            LockEverything();
            shot.Hold(route, testing);
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            EndShot(true);
        }
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        UpdateMusic();
        if (_restoreBlendFrames > 0 && --_restoreBlendFrames == 0) RestoreBlends();
        if (_testCountdown > 0 && --_testCountdown == 0) TriggerTest();
        if (_state == State.Idle) return;

        try
        {
            Step();
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            EndShot(true);
        }
    }

    private void Step()
    {
        // the ball died or came back somewhere else: end it cleanly
        Vector3 ball = Player.transform.position;
        float jump = RespawnJump;
        if (_early) jump += Player.DashMaxSpeed * Time.deltaTime;   // the ball may still be dashing: that is not a respawn
        if (Player.CurrentState == CharacterState.Dead || (ball - _ballAt).sqrMagnitude > jump * jump)
        {
            EndShot(true);
            return;
        }
        _ballAt = ball;

        if (_state == State.Settling)
        {
            _settle += Time.deltaTime;
            bool still = _motor == null || (_motor.GroundingStatus.IsStableOnGround && _motor.BaseVelocity.sqrMagnitude < StillSpeed * StillSpeed);
            if (!still && !_early && _settle < MaxSettleWait) return;

            _state = State.Playing;
            _time = 0f;
            _shot.Begin(_route, GameplayCamera.State, Player.transform, Text, _testing);
            CameraOn();
        }

        float dt = Time.deltaTime;
        _time += dt;
        _frames++;
        if (_frames > 1 && Time.unscaledDeltaTime > _longest)
        {
            _longest = Time.unscaledDeltaTime;
            _longestFrame = _frames;
        }

        // an early start whose lock never opened (a block that does not fall...): give the game back, nothing is revealed
        if (_early && _time > _shot.OpenTimeout && !_shot.Lock.IsOpen)
        {
            Debug.LogWarning("HubUnlockDirector: the lock of " + _shot.name + " did not open in time, the shot ends.", _shot);
            EndShot(true);
            return;
        }

        // the music: asked for early enough to play at the reveal (never before the lock is open)
        int quadrant = QuadrantOf(_shot.Lock);
        if (quadrant >= 0 && !_layerAsked[quadrant] && _shot.Lock.IsOpen && _time >= _shot.RevealTime - _shot.MusicLead) AskLayer(quadrant, false);

        _shot.Tick(_time, dt);
        _shot.Evaluate(Mathf.Min(_time, _shot.Duration), GameplayCamera.State, out Vector3 position, out Quaternion rotation, out float fov);
        ShotCamera.transform.SetPositionAndRotation(position, rotation);
        ShotCamera.Lens.FieldOfView = fov;

        if (_frames > 1 && dt > 0f)
        {
            float turn = Quaternion.Angle(_lastRotation, rotation) / dt;
            if (turn > _fastestTurn) { _fastestTurn = turn; _fastestTurnAt = _time; }
        }
        _lastRotation = rotation;

        if (_time >= _shot.Duration) EndShot(false);
    }

    // ------------------------------------------------------------------
    // CONTROLS, MENUS, HUD, CAMERA
    // ------------------------------------------------------------------
    private void LockEverything()
    {
        _locked = true;

        for (int i = 0; i < _actions.Length; i++)
        {
            InputAction action = _actions[i] != null ? _actions[i].action : null;
            _actionWasOn[i] = action != null && action.enabled;
            if (_actionWasOn[i]) action.Disable();
        }

        RespawnManager respawn = RespawnManager.Instance;
        _restart = respawn != null && respawn.RestartAction != null ? respawn.RestartAction.action : null;
        _restartWasOn = _restart != null && _restart.enabled;
        if (_restartWasOn) _restart.Disable();

        _axisWasOn = _axis != null && _axis.enabled;
        if (_axis != null) _axis.enabled = false;

        _standby = GameplayCamera.StandbyUpdate;
        GameplayCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;

        // the menus answer Esc / Start: off (found now: the cabinet menu can arrive with the player)
        _pauses = FindObjectsByType<PauseMenu>(FindObjectsSortMode.None);
        _pauseWasOn = new bool[_pauses.Length];
        for (int i = 0; i < _pauses.Length; i++) { _pauseWasOn[i] = _pauses[i].enabled; _pauses[i].enabled = false; }
        _cabinets = FindObjectsByType<CabinetMenu>(FindObjectsSortMode.None);
        _cabinetWasOn = new bool[_cabinets.Length];
        for (int i = 0; i < _cabinets.Length; i++) { _cabinetWasOn[i] = _cabinets[i].enabled; _cabinets[i].enabled = false; }

        for (int i = 0; i < _hudWasOn.Length; i++)
        {
            Canvas hud = HideDuringShot[i];
            _hudWasOn[i] = hud != null && hud.enabled;
            if (hud != null) hud.enabled = false;
        }
    }

    private void UnlockEverything()
    {
        if (!_locked) return;
        _locked = false;

        if (_actions != null)
            for (int i = 0; i < _actions.Length; i++)
            {
                InputAction action = _actions[i] != null ? _actions[i].action : null;
                if (action != null && _actionWasOn[i]) action.Enable();   // a button already held does not count as pressed
            }
        if (_restart != null && _restartWasOn) _restart.Enable();

        if (_axis != null && _axisWasOn) _axis.enabled = true;
        if (GameplayCamera != null) GameplayCamera.StandbyUpdate = _standby;

        if (_pauses != null)
            for (int i = 0; i < _pauses.Length; i++) if (_pauses[i] != null && _pauseWasOn[i]) _pauses[i].enabled = true;
        if (_cabinets != null)
            for (int i = 0; i < _cabinets.Length; i++) if (_cabinets[i] != null && _cabinetWasOn[i]) _cabinets[i].enabled = true;

        for (int i = 0; i < _hudWasOn.Length; i++)
            if (HideDuringShot[i] != null && _hudWasOn[i]) HideDuringShot[i].enabled = true;
    }

    // the shot camera takes over at the exact gameplay view: no blend
    private void CameraOn()
    {
        CameraState state = GameplayCamera.State;
        ShotCamera.OutputChannel = GameplayCamera.OutputChannel;
        ShotCamera.Lens = state.Lens;
        ShotCamera.transform.SetPositionAndRotation(state.GetFinalPosition(), state.GetFinalOrientation());
        CutBlends();
        ShotCamera.gameObject.SetActive(true);
    }

    private void CameraOff()
    {
        if (ShotCamera == null || !ShotCamera.gameObject.activeSelf) return;
        CutBlends();
        ShotCamera.gameObject.SetActive(false);
    }

    private void CutBlends()
    {
        if (_brain == null) _brain = CinemachineCore.FindPotentialTargetBrain(GameplayCamera);
        if (_brain == null) return;

        if (!_blendSaved)
        {
            _blendSaved = true;
            _blend = _brain.DefaultBlend;
            _customBlends = _brain.CustomBlends;
        }
        _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        _brain.CustomBlends = null;
        _restoreBlendFrames = 3;   // the brain has made the cut by then
    }

    private void RestoreBlends()
    {
        _restoreBlendFrames = 0;
        if (!_blendSaved || _brain == null) return;
        _blendSaved = false;
        _brain.DefaultBlend = _blend;
        _brain.CustomBlends = _customBlends;
    }

    // ------------------------------------------------------------------
    // THE END (normal or early)
    // ------------------------------------------------------------------
    private void EndShot(bool early)
    {
        HubUnlockShot shot = _shot;
        bool testing = _testing;
        _state = State.Idle;
        _shot = null;

        // the world is finished whatever happens
        try
        {
            if (shot != null)
            {
                shot.Finish(early);
                int quadrant = QuadrantOf(shot.Lock);
                if (quadrant >= 0 && !_layerAsked[quadrant] && shot.Lock.IsOpen) AskLayer(quadrant, false);
            }
        }
        catch (Exception e) { Debug.LogException(e, this); }

        CameraOff();
        UnlockEverything();
        if (Text != null && early) Text.HideNow();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (LogFrameTimes && shot != null)
            Debug.Log("HubUnlockDirector: shot " + shot.name + (early ? " ended early" : " done") + " at " + _time.ToString("0.00") +
                      " s, " + _frames + " frames, longest frame " + (_longest * 1000f).ToString("0.0") + " ms (frame " + _longestFrame + ")" +
                      ", fastest camera turn " + _fastestTurn.ToString("0") + " deg/s at " + _fastestTurnAt.ToString("0.00") + " s", this);
#endif

        if (testing && shot != null) EndTest(shot);

        // the next one
        if (_queued > 0 && isActiveAndEnabled)
        {
            HubUnlockShot next = _queue[0];
            int route = _queueRoute[0];
            bool test = _queueTest[0];
            for (int i = 1; i < _queued; i++) { _queue[i - 1] = _queue[i]; _queueRoute[i - 1] = _queueRoute[i]; _queueTest[i - 1] = _queueTest[i]; }
            _queued--;
            if (next != null) StartShot(next, route, test);
        }
    }

    // ------------------------------------------------------------------
    // MUSIC
    // ------------------------------------------------------------------
    // The tutorial's music can travel into the hub and replace the engine: look again (every frame until it plays, then once a second).
    private void UpdateMusic()
    {
        if (_applied && Time.unscaledTime < _nextEngineSearch) return;
        _nextEngineSearch = Time.unscaledTime + 1f;

        ElementoMusicEngine engine = ElementoMusicEngine.Instance;
        if (engine == null) engine = FindFirstObjectByType<ElementoMusicEngine>();
        if (engine != _engine)
        {
            _engine = engine;
            _applied = false;
        }

        // a new engine, once it plays: the layers of every world already lit (or asked by a shot), at once (no swell)
        if (_applied || !PlaysHubTrack() || !_engine.IsPlaying) return;
        _applied = true;
        if (Quadrants == null) return;
        foreach (LockQuadrant entry in Quadrants)
        {
            if (entry.Lock == null || entry.Quadrant < 0 || entry.Quadrant >= _layerAsked.Length) continue;
            if (entry.Lock.IsRevealed || _layerAsked[entry.Quadrant]) AskLayer(entry.Quadrant, true);
        }
    }

    private bool PlaysHubTrack()
    {
        return _engine != null && HubTrack != null && _engine.Track == HubTrack;
    }

    // a world lit with no shot (or the shot asked too late): its layer enters on the next bar
    private void OnRevealed(HubLock hubLock)
    {
        int quadrant = QuadrantOf(hubLock);
        if (quadrant >= 0 && !_layerAsked[quadrant]) AskLayer(quadrant, false);
    }

    // the layer of this quadrant: on the next bar (or at once). Remembered for an engine that is not there yet.
    private void AskLayer(int quadrant, bool immediate)
    {
        if (quadrant < 0 || quadrant >= _layerAsked.Length) return;
        _layerAsked[quadrant] = true;
        if (_applied && PlaysHubTrack()) _engine.SetQuadrantActive(quadrant, true, immediate);
    }

    private int QuadrantOf(HubLock hubLock)
    {
        if (Quadrants == null || hubLock == null) return -1;
        foreach (LockQuadrant q in Quadrants)
            if (q.Lock == hubLock) return q.Quadrant;
        return -1;
    }

    // is a layer of this quadrant on (or queued to be on)?
    private bool LayerOn(int quadrant)
    {
        if (!PlaysHubTrack() || _engine.Track.Layers == null) return false;
        for (int i = 0; i < _engine.Track.Layers.Length; i++)
        {
            MusicLayerData layer = _engine.Track.Layers[i];
            if (layer.Role == MusicLayerRole.HubQuadrant && layer.QuadrantIndex == quadrant && _engine.IsLayerActive(i)) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // TEST SHOT (Play mode): nothing saved, everything put back
    // ------------------------------------------------------------------
    [ContextMenu("Play Test Shot")]
    public void PlayTestShot()
    {
        if (!Application.isPlaying) { Debug.LogWarning("HubUnlockDirector: Play Test Shot works in Play mode only.", this); return; }
        if (_state != State.Idle || _testCountdown > 0) { Debug.LogWarning("HubUnlockDirector: a shot is already playing.", this); return; }

        HubUnlockShot shot = TestShot != null ? TestShot : Shots.Length > 0 ? Shots[0] : null;
        if (shot == null || shot.Lock == null) { Debug.LogWarning("HubUnlockDirector: no Test Shot (or it has no Lock).", this); return; }

        HubLock hubLock = shot.Lock;
        _testQuadrant = QuadrantOf(hubLock);
        _testLayerWas = _testQuadrant >= 0 && LayerOn(_testQuadrant);
        if (_testQuadrant >= 0)
        {
            if (PlaysHubTrack()) _engine.SetQuadrantActive(_testQuadrant, false, true);
            _layerAsked[_testQuadrant] = false;
        }

        hubLock.BeginTest();
        SetGlows(hubLock, false);
        if (shot.Build != null) shot.Build.ResetClosed();
        if (shot.Wave != null) shot.Wave.Settle();
        PutHatchesBack(hubLock);

        if (shot.EarlyStart != null)
        {
            // the real start: its keystone is hit. A few frames later: blocks that were switched off must run their Start first.
            _testShot = shot;
            _testCountdown = 3;
            return;
        }

        hubLock.Open();   // not saved: the lock is in its test
        CheckTestStarted(shot);
    }

    private HubUnlockShot _testShot;

    private void TriggerTest()
    {
        HubUnlockShot shot = _testShot;
        _testShot = null;
        if (shot == null || _state != State.Idle) return;   // every block was already broken: the lock opened, its shot plays

        shot.EarlyStart.Trigger();
        CheckTestStarted(shot);
    }

    private void CheckTestStarted(HubUnlockShot shot)
    {
        if (_state == State.Idle)
        {
            Debug.LogWarning("HubUnlockDirector: the test shot did not start.", this);
            EndTest(shot);
        }
    }

    private void EndTest(HubUnlockShot shot)
    {
        HubLock hubLock = shot.Lock;
        hubLock.EndTest();
        shot.EndTest();
        PutHatchesBack(hubLock);
        SetGlows(hubLock, hubLock.IsRevealed);

        if (_testQuadrant >= 0)
        {
            _layerAsked[_testQuadrant] = _testLayerWas;
            if (PlaysHubTrack()) _engine.SetQuadrantActive(_testQuadrant, _testLayerWas, true);
        }
        _testQuadrant = -1;
    }

    private void PutHatchesBack(HubLock hubLock)
    {
        foreach (HubDropHatch hatch in _hatches) if (hatch != null && hatch.Lock == hubLock) hatch.PutBack();
    }

    private void SetGlows(HubLock hubLock, bool lit)
    {
        foreach (HubSocketGlow glow in _glows) if (glow != null && glow.Lock == hubLock) glow.ResetLit(lit);
        foreach (HubBgQuadrantGlow glow in _bgGlows) if (glow != null && glow.Lock == hubLock) glow.ResetLit(lit);
    }
}
