using System;
using System.Collections.Generic;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// HubRace: runs the races of the hub. ONE in the scene, on HUB_RACES (made by Elemento > Hub > Build Races).
//
//   Off -> (card, SEAL) -> Drop -> Ready -> Running -> Shot -> AtomReady -> Won
//                                                  \-> Lost (0.00)
//
// The clock waits for the first input after the landing. All the mini atoms are needed, in any order.
// The last one wins the race: the clock stops for good, the best time is saved, the game freezes and the camera shows the real atom
// being formed at the start (Shot). Then the player goes to touch it, with no time limit and no danger.
// A death puts the ball back at the last atom taken and the clock keeps running.
//
// It also drives the look: the darker hub, the 8 lights of HubLightDirector (they follow the closest missing atoms),
// the light of each mini atom and of each part of the trail (the next 3 are bright).
//
// Everything it borrows (loadout, controls, time, camera, lights, pause menu, portals, checkpoints, return point) is given back by ONE method, Cleanup().
// It is safe to call twice, and it runs whatever ends the race: LEAVE, an error, a scene change, Stop Play.
[DisallowMultipleComponent]
public class HubRace : MonoBehaviour
{
    public static HubRace Instance { get; private set; }

    public enum RaceState { Off, Drop, Ready, Running, Shot, AtomReady, Won, Lost }

    [Serializable]
    public class Track
    {
        public HubRaceData Data;
        [Tooltip("Everything that exists only during the race. Inactive in the scene.")]
        public GameObject Root;
        [Tooltip("The mini atoms, in the order of the data.")]
        public Transform[] Atoms;
        [Tooltip("The real atom, inactive until every mini atom is taken.")]
        public Atom RealAtom;
        [Tooltip("The lights that fly to the middle when every mini atom is taken.")]
        public GameObject Comets;
        [Tooltip("The tall soft light above the real atom.")]
        public GameObject Column;
        [Tooltip("Switched off once every mini atom is taken (Off When Won in the data).")]
        public GameObject[] Dangers = new GameObject[0];
    }

    [Header("Links")]
    [Tooltip("Found by itself if empty.")]
    public CC_ELEMENTO Player;
    public HubRaceHud Hud;
    [Tooltip("Filled by Elemento > Hub > Build Races.")]
    public Track[] Tracks = new Track[0];

    [Header("Feel")]
    [Tooltip("Seconds between the end of the race and the result card (controls off).")]
    [Min(0f)] public float ResultDelay = 0.6f;
    [Tooltip("The result card ignores the buttons this long, so the last jump does not choose RETRY.")]
    [Min(0f)] public float ResultInputDelay = 0.35f;
    [Tooltip("Height of the middle of the real atom above the start point.")]
    public float RealAtomHeight = 1f;
    [Tooltip("The pitch of the sound goes up by this for each mini atom taken (0.02 = 60 % higher at the last one).")]
    [Range(0f, 0.05f)] public float MiniAtomPitch = 0.02f;

    [Header("The race is won: the camera shot (seconds)")]
    public CinemachineCamera ShotCamera;
    [Tooltip("From the ball to the middle.")]
    [Min(0.1f)] public float ShotMove = 0.9f;
    [Tooltip("The camera stays on the real atom.")]
    [Min(0.1f)] public float ShotHold = 1.2f;
    [Tooltip("Back behind the ball, turned toward the atom.")]
    [Min(0.1f)] public float ShotBack = 0.9f;
    [Tooltip("The whole shot is this much shorter when the atom is already owned.")]
    [Range(0.2f, 1f)] public float ShotOwnedScale = 0.5f;
    [Tooltip("Distance from the camera to the real atom.")]
    [Min(1f)] public float ShotDistance = 7f;
    [Tooltip("Height of the camera above the real atom.")]
    public float ShotHeight = 2.2f;
    [Tooltip("The camera goes up this much on its way (part of the distance).")]
    [Range(0f, 0.5f)] public float ShotArc = 0.12f;

    [Header("Lights on the ground (the 8 lights of HubLightDirector)")]
    [Min(1f)] public float AtomLightRadius = 9f;
    [Range(0f, 2f)] public float AtomLight = 0.9f;
    [Tooltip("Seconds for a light to leave an atom, and to come up on the next one.")]
    [Min(0.02f)] public float LightFade = 0.3f;
    [Tooltip("The light of the real atom, once it is there.")]
    [Min(1f)] public float RealAtomLightRadius = 16f;

    [Header("The path: light of the next 3 missing atoms (0 to 1), then all the others")]
    public Vector3 NextLight = new Vector3(1f, 0.7f, 0.5f);
    [Range(0f, 1f)] public float OtherLight = 0.05f;
    [Tooltip("Seconds to go from one light to the other.")]
    [Min(0.02f)] public float PathFade = 0.35f;

    public RaceState State { get; private set; } = RaceState.Off;
    public float TimeLeft { get; private set; }
    public int Taken { get; private set; }
    public bool CardOpen => _card != Card.None;

    private enum Card { None, Offer, Pause, Result }
    private enum Dip { None, Enter, Leave }

    private static readonly string[] OfferOptions = { "SEAL", "CANCEL" };
    private static readonly string[] PauseOptions = { "RESUME", "RETRY", "LEAVE" };
    private static readonly string[] ResultOptions = { "RETRY", "LEAVE" };

    private const float FloorGap = 0.05f;      // the ball stands this far above a floor position
    private const float DropTimeout = 6f;      // safety: never stay without controls

    private Track _track;
    private HubRaceData _data;
    private HubRacePortal _portal;
    private bool[] _taken = new bool[0];

    // the card
    private Card _card;
    private string[] _options;
    private int _selected;
    private int _heldDirection;
    private int _cardFrame;
    private float _cardInputAt;
    private bool _closing;        // time starts again at the end of the frame, so the same press is not also a jump
    private bool _frozen;
    private float _resultLeft;
    private bool _newBest;

    // the dark dip
    private Dip _dip;             // what happens in the dark
    private float _dipTime = -1f;
    private Canvas _dipCanvas;
    private HubVoidFade _voidFade;

    private float _dropTime;
    private bool _inWorld;        // the race has taken the hub over (see EnterWorld)

    // what we switched off, and must give back
    private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    private readonly List<Collider> _hiddenColliders = new List<Collider>();
    private CabinetMenu _menu;
    private RespawnManager _respawn;
    private RespawnManager.ReturnPoint _hubReturn;
    private PowerUpType _hubPower;
    private bool _voidFadeWasOn;
    private InputActionReference[] _actions;
    private bool[] _actionWasOn;
    private bool _controlsOff;

    private KinematicCharacterMotor _motor;
    private static bool s_quitting;

    // the shot
    private float _shotTime;
    private float _shotSpeed;
    private Vector3 _shotFrom, _shotAt;
    private Quaternion _shotFromTurn, _shotAtTurn;
    private Vector3 _shotBackPlace, _shotToward;
    private Quaternion _shotBackTurn;
    private bool _shotCameraOn;
    private CinemachineInputAxisController _axis;
    private bool _axisWasOn;
    private CinemachineVirtualCameraBase.StandbyUpdateMode _standby;
    private CinemachineBrain _brain;
    private CinemachineBlendDefinition _blend;
    private CinemachineBlenderSettings _customBlends;
    private int _blendFrames;     // the normal camera blends come back after this many frames

    // the look
    private const int FloorLights = 8;       // the lights of HubLightDirector
    private const int PathSize = 32;         // the size of the array in HubRaceTrail.shader: change both or none
    private const float LightRefresh = 0.2f;
    private readonly float[] _pathLight = new float[PathSize];
    private readonly float[] _pathTarget = new float[PathSize];
    private readonly int[] _lightAtom = new int[FloorLights];       // the atom each light is on, -1 = none
    private readonly float[] _lightPower = new float[FloorLights];
    private readonly bool[] _lightKeep = new bool[FloorLights];
    private readonly int[] _closest = new int[FloorLights];
    private readonly float[] _closestDistance = new float[FloorLights];
    private Renderer[] _looks = new Renderer[0];
    private MaterialPropertyBlock _block;
    private HubSocketGlow[] _glows = new HubSocketGlow[0];
    private IResettable[] _extras = new IResettable[0];
    private float _nextLights;
    private int _lastTaken;       // the trail starts again from this atom, -1 = none yet
    private int _tick;            // the last second that ticked
    private bool _lookOn;

    private static readonly int PathId = Shader.PropertyToID("_HubRaceLight");
    private static readonly int ShotId = Shader.PropertyToID("_HubRaceShot");
    private static readonly int CentreId = Shader.PropertyToID("_HubRaceCentre");
    private static readonly int BallId = Shader.PropertyToID("_HubRaceBall");
    private static readonly int LightId = Shader.PropertyToID("_Light");
    private static readonly int LightOneId = Shader.PropertyToID("_LightOne");   // the same, for GPU instancing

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
        _voidFade = FindFirstObjectByType<HubVoidFade>();
        if (_voidFade != null && _voidFade.Dip != null) _dipCanvas = _voidFade.Dip.GetComponent<Canvas>();

        if (Player == null || Hud == null || Hud.Card == null)
        {
            Debug.LogWarning("HubRace: no player or no HUD, the races stay closed.", this);
            enabled = false;
            return;
        }

        _motor = Player.GetComponent<KinematicCharacterMotor>();
        _actions = new[] { Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
                           Player.RunAction, Player.GravityFlipAction, Player.GlideAction };
        _actionWasOn = new bool[_actions.Length];
        _block = new MaterialPropertyBlock();
        if (Player.PlayerCamera != null) _axis = Player.PlayerCamera.GetComponent<CinemachineInputAxisController>();
        if (ShotCamera != null) ShotCamera.gameObject.SetActive(false);

        foreach (Track track in Tracks)
            if (track.RealAtom != null) track.RealAtom.Taken += Win;
    }

    private void OnEnable()
    {
        if (Player != null && Hud != null) Instance = this;
        foreach (Track track in Tracks)
            if (track.Root != null) track.Root.SetActive(false);
    }

    private void OnDisable()
    {
        Cleanup();
        RestoreBlends();
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        try
        {
            if (_blendFrames > 0 && --_blendFrames == 0) RestoreBlends();

            if (_card != Card.None) ReadCard();
            else if (State == RaceState.Shot) TickShot(Mathf.Min(Time.unscaledDeltaTime, 0.05f));   // the game is frozen: its own clock
            else if (!_closing) Tick(Time.deltaTime);
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Cleanup();
        }
    }

    private void LateUpdate()
    {
        if (_lookOn) UpdateLook(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        if (!_closing) return;
        _closing = false;
        Unfreeze();
        if (!_inWorld && _dip == Dip.None) GiveMenuBack();   // CANCEL
    }

    private void Tick(float dt)
    {
        if (Time.timeScale == 0f) return;
        UpdateDip(dt);
        if (!_inWorld || _dip != Dip.None) return;

        if (State != RaceState.Won && State != RaceState.Lost && PausePressed())
        {
            OpenPause();
            return;
        }

        switch (State)
        {
            case RaceState.Drop:
                _dropTime += dt;
                if (_dropTime > 0.1f && Player.CurrentState != CharacterState.Dead && _motor.GroundingStatus.IsStableOnGround)
                {
                    ControlsOn();
                    State = RaceState.Ready;
                }
                else if (_dropTime > DropTimeout) Retry();
                break;

            case RaceState.Ready:
                if (FirstInput()) State = RaceState.Running;
                break;

            case RaceState.Running:
                TimeLeft = Mathf.Max(0f, TimeLeft - dt);
                Hud.SetTime(TimeLeft);
                TakeAtoms();
                if (State != RaceState.Running) break;   // the last atom: won, even at 0.00
                if (TimeLeft <= 0f) Lose();
                else Tick10();
                break;

            case RaceState.Won:
            case RaceState.Lost:
                _resultLeft -= dt;
                if (_resultLeft <= 0f) OpenResult();
                break;
        }
    }

    private bool FirstInput()
    {
        if (Player.JumpAction.action.WasPressedThisFrame()) return true;
        if (Player.MoveAction.action.ReadValue<Vector2>().sqrMagnitude > Player.StickDeadZone * Player.StickDeadZone) return true;

        // whatever moved the ball: the clock never waits while it is on its way
        Vector3 away = _motor.TransientPosition - _data.StartPoint;
        return away.x * away.x + away.z * away.z > 1f;
    }

    private static bool PausePressed()
    {
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
    }

    // ------------------------------------------------------------------
    // THE ATOMS
    // ------------------------------------------------------------------
    private void TakeAtoms()
    {
        if (Player.CurrentState == CharacterState.Dead) return;

        Vector3 ball = Player.BallCenterPosition;
        for (int i = 0; i < _taken.Length; i++)
        {
            float reach = _data.ReachOf(i);
            if (_taken[i] || (_data.AtomPosition(i) - ball).sqrMagnitude > reach * reach) continue;

            _taken[i] = true;
            _lastTaken = i;
            Taken++;
            _track.Atoms[i].gameObject.SetActive(false);
            Sfx.Play(SfxType.MiniAtom, 1f + MiniAtomPitch * (Taken - 1));
            Hud.SetCount(Taken, _taken.Length);
            AimPath();

            Vector3 back = _data.Atoms[i].ReturnPoint;
            _respawn.SetReturnPoint(back + Vector3.up * FloorGap, Facing(back, Next(i)));
        }

        if (Taken < _taken.Length) return;

        // the race is won: this is the run time
        _newBest = _data.SaveTime(_data.TimeLimit - TimeLeft);
        BeginShot();
    }

    // the last 10 seconds
    private void Tick10()
    {
        int second = Mathf.CeilToInt(TimeLeft);
        if (second > 10 || second == _tick) return;
        _tick = second;
        Sfx.Play(SfxType.RaceTick);
    }

    // the floor position of the next missing atom on the trail after this one (none left: the start, where the real atom is)
    private Vector3 Next(int index)
    {
        for (int step = 1; step <= _taken.Length; step++)
        {
            int i = (index + step) % _taken.Length;
            if (!_taken[i]) return _data.Atoms[i].Position;
        }
        return _data.StartPoint;
    }

    private static Quaternion Facing(Vector3 from, Vector3 to)
    {
        Vector3 flat = Vector3.ProjectOnPlane(to - from, Vector3.up);
        return flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : Quaternion.identity;
    }

    private Quaternion StartFacing()
    {
        return _data.Atoms.Length > 0 ? Facing(_data.StartPoint, _data.Atoms[0].Position) : Quaternion.identity;
    }

    private void Win()
    {
        if (State != RaceState.AtomReady) return;
        State = RaceState.Won;
        Shader.SetGlobalVector(ShotId, Vector4.zero);   // the column goes out with the atom
        End();
    }

    private void Lose()
    {
        State = RaceState.Lost;
        Sfx.Play(SfxType.RaceLose);
        End();
    }

    private void End()
    {
        _resultLeft = ResultDelay;
        ControlsOff();
    }

    // ------------------------------------------------------------------
    // ENTER, RETRY, LEAVE
    // ------------------------------------------------------------------
    // Called by HubRacePortal when the ball rolls over it
    public void OpenOffer(HubRacePortal portal)
    {
        if (!CanOpen()) return;

        _track = Array.Find(Tracks, track => track.Data == portal.Data);
        if (_track == null || _track.Root == null || _track.RealAtom == null || _track.Atoms == null
            || _track.Atoms.Length != portal.Data.Atoms.Length)
        {
            Debug.LogWarning("HubRace: " + portal.Data.name + " is not built. Run Elemento > Hub > Build Races.", this);
            return;
        }

        _portal = portal;
        _data = portal.Data;
        Hud.SetColor(_data.Color);
        _motor.BaseVelocity = Vector3.zero;   // it does not keep rolling when the card closes
        TakeMenu();

        OpenCard(Card.Offer, "", new[] { "TIME LIMIT", "ATOM", "BEST TIME" },
            new[] { LevelProgress.FormatTime(_data.TimeLimit), AtomWord(), BestWord() }, OfferOptions, "ENTER / A = SEAL      ESC / B = CANCEL");
    }

    private bool CanOpen()
    {
        if (!isActiveAndEnabled || State != RaceState.Off || _inWorld || _dip != Dip.None || _card != Card.None || _closing) return false;
        if (Time.timeScale == 0f || RespawnManager.Instance == null || Player.CurrentState != CharacterState.Default) return false;
        if (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) return false;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.IsRunning) return false;
        if (LevelSelectTerminal.Instance != null && LevelSelectTerminal.Instance.IsOpen) return false;
        return TitleScreen.Current == null;
    }

    // In the dark: the hub becomes the race
    private void EnterWorld()
    {
        _inWorld = true;
        _respawn = RespawnManager.Instance;

        // what the player did in the hub so far is kept, like at a checkpoint: a death in the race must not undo it
        _respawn.CommitAll();
        _hubReturn = _respawn.GetReturnPoint();
        _respawn.RestartOverride = OnRestart;

        // the void fade of the hub sleeps: a death is a normal, fast one (its dark image is still ours to use)
        _voidFadeWasOn = _voidFade != null && _voidFade.enabled;
        if (_voidFadeWasOn) _voidFade.enabled = false;

        _hubPower = Player.CurrentPower;
        Player.SetLoadout(_data.AllowedPowers, false, false);
        if (_hubPower != PowerUpType.None) Player.SetPower(PowerUpType.None);

        HideHubThings();
        _portal.Hidden = true;
        _track.Root.SetActive(true);
        LookOn();
        NewRun();

        Quaternion facing = StartFacing();
        Vector3 start = _data.StartPoint + Vector3.up * FloorGap;
        _respawn.SetReturnPoint(start, facing);
        _respawn.RespawnAt(start + Vector3.up * _data.DropHeight, facing, true);
        CutCamera();

        Sfx.Play(SfxType.RaceEnter);
        _dropTime = 0f;
        State = RaceState.Drop;
        Hud.ShowRun(true);
    }

    private void NewRun()
    {
        if (_taken.Length != _data.Atoms.Length) _taken = new bool[_data.Atoms.Length];
        Taken = 0;
        TimeLeft = _data.TimeLimit;
        _newBest = false;
        _lastTaken = -1;
        _tick = 0;

        for (int i = 0; i < _taken.Length; i++)
        {
            _taken[i] = false;
            _track.Atoms[i].position = _data.AtomPosition(i);   // the data can be tuned without a new build
            _track.Atoms[i].gameObject.SetActive(true);
        }

        foreach (GameObject danger in _track.Dangers)
            if (danger != null) danger.SetActive(true);   // before RespawnAt, which puts them back as new

        _track.RealAtom.gameObject.SetActive(false);
        _track.RealAtom.transform.position = Middle;
        _track.RealAtom.transform.localScale = Vector3.one;
        ShowShotLights(false);
        AimPath();
        Hud.SetTime(TimeLeft);
        Hud.SetCount(0, _taken.Length);
    }

    // The Restart button. true = we took care of it.
    private bool OnRestart()
    {
        bool racing = State != RaceState.Off && State != RaceState.Drop;
        if (racing && _card == Card.None && _dip == Dip.None) Retry();
        return true;
    }

    // Everything as new, at once, without the drop
    private void Retry()
    {
        NewRun();
        Quaternion facing = StartFacing();
        Vector3 start = _data.StartPoint + Vector3.up * FloorGap;
        _respawn.RespawnAt(start, facing, false);   // also puts the extras back as new
        _respawn.SetReturnPoint(start, facing);
        CutCamera();
        ControlsOn();
        State = RaceState.Ready;
    }

    private void Leave()
    {
        ControlsOff();
        StartDip(Dip.Leave);
    }

    // In the dark: the race becomes the hub
    private void LeaveWorld()
    {
        Vector3 place = _portal.LeavePoint != null ? _portal.LeavePoint.position : _data.StartPoint + Vector3.back * 4f;
        Quaternion facing = _portal.LeavePoint != null ? _portal.LeavePoint.rotation : Quaternion.identity;
        _respawn.RespawnAt(place + Vector3.up * FloorGap, facing, true);   // the extras are still on: they go back as new
        CutCamera();
        Cleanup();
    }

    // ------------------------------------------------------------------
    // CLEANUP: gives back everything we borrowed. Safe to call twice, safe at any moment.
    // ------------------------------------------------------------------
    private void Cleanup()
    {
        // each step on its own: a broken one must never keep the controls, the time or the menu
        Safely(ShotCameraOff);
        Safely(Unfreeze);
        Safely(ControlsOn);
        Safely(LookOff);
        Safely(GiveMenuBack);
        Safely(GiveWorldBack);

        _card = Card.None;
        _closing = false;
        State = RaceState.Off;

        // the scene is going away: nothing left to draw
        if (s_quitting || !gameObject.scene.isLoaded) return;
        if (Hud != null)
        {
            if (Hud.Card != null) Hud.Card.Hide();
            Hud.ShowRun(false);
        }

        if (_dip != Dip.Leave) EndDip();   // LEAVE: the light still has to come back
        _dip = Dip.None;
    }

    private void GiveWorldBack()
    {
        if (!_inWorld) return;
        _inWorld = false;

        if (_respawn != null) _respawn.RestartOverride = null;
        if (s_quitting || !gameObject.scene.isLoaded) return;

        // the dangers go back to their starting point: they begin the next race the same way
        foreach (IResettable extra in _extras)
            if (extra as Component != null) extra.ResetObject();
        _extras = new IResettable[0];

        if (_track.RealAtom != null) _track.RealAtom.gameObject.SetActive(false);
        if (_track.Root != null) _track.Root.SetActive(false);
        ShowHubThings();
        if (_portal != null) _portal.Hidden = false;
        if (_respawn != null) _respawn.SetReturnPoint(_hubReturn);
        if (_voidFade != null && _voidFadeWasOn) _voidFade.enabled = true;

        if (Player == null) return;
        if (Player.CurrentPower != _hubPower) Player.SetPower(_hubPower);
        GravityShaft.Reapply(Player);
    }

    private void Safely(Action step)
    {
        try { step(); }
        catch (Exception e) { Debug.LogException(e, this); }
    }

    // Portals, checkpoints, collectibles: we switch off what draws and what touches, and remember only what WAS on.
    // (The objects stay active: switching a HubPortal on again would replay its ignite.)
    private void HideHubThings()
    {
        _hiddenRenderers.Clear();
        _hiddenColliders.Clear();
        Hide(FindObjectsByType<HubPortal>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<StarGate>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<Checkpoint>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<Diamond>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<Atom>(FindObjectsSortMode.None));
    }

    private void Hide(Component[] things)
    {
        foreach (Component thing in things)
        {
            foreach (Renderer item in thing.GetComponentsInChildren<Renderer>())
            {
                if (!item.enabled) continue;
                item.enabled = false;
                _hiddenRenderers.Add(item);
            }
            foreach (Collider item in thing.GetComponentsInChildren<Collider>())
            {
                if (!item.enabled) continue;
                item.enabled = false;
                _hiddenColliders.Add(item);
            }
        }
    }

    private void ShowHubThings()
    {
        foreach (Renderer item in _hiddenRenderers) if (item != null) item.enabled = true;
        foreach (Collider item in _hiddenColliders) if (item != null) item.enabled = true;
        _hiddenRenderers.Clear();
        _hiddenColliders.Clear();
    }

    // ------------------------------------------------------------------
    // THE CARD (the same way as LevelSelectTerminal: the game is frozen, the pause menu is off)
    // ------------------------------------------------------------------
    private string AtomWord() => NoteLibrary.IsRecovered(_data.NoteNumber) ? "FOUND" : "MISSING";
    private string BestWord() => _data.HasBest ? LevelProgress.FormatTime(_data.BestTime) : "--";

    private void OpenPause()
    {
        OpenCard(Card.Pause, "PAUSED", new[] { "TIME LEFT", "ATOMS", "BEST TIME" },
            new[] { LevelProgress.FormatTime(TimeLeft), Taken + " / " + _taken.Length, BestWord() }, PauseOptions,
            "ENTER / A = SELECT      ESC / B = RESUME");
    }

    private void OpenResult()
    {
        const string keys = "ENTER / A = SELECT      ESC / B = LEAVE";
        if (State == RaceState.Won)
            OpenCard(Card.Result, "ATOM SECURED", new[] { "TIME", "BEST TIME", "ATOM" },
                new[] { LevelProgress.FormatTime(_data.TimeLimit - TimeLeft), BestWord() + (_newBest ? "   <size=60%>NEW BEST</size>" : ""), AtomWord() },
                ResultOptions, keys);
        else
            OpenCard(Card.Result, "TIME OUT", new[] { "ATOMS", "BEST TIME", "ATOM" },
                new[] { Taken + " / " + _taken.Length, BestWord(), AtomWord() }, ResultOptions, keys);
        _cardInputAt = Time.unscaledTime + ResultInputDelay;
    }

    private void OpenCard(Card card, string header, string[] labels, string[] values, string[] options, string keys)
    {
        _card = card;
        _options = options;
        _selected = 0;
        _heldDirection = 0;
        _cardFrame = Time.frameCount;
        _cardInputAt = 0f;
        _frozen = true;
        Time.timeScale = 0f;
        Hud.Card.Show("RACE // " + _data.Id, _data.RaceName, header, labels, values, NoteLibrary.IsRecovered(_data.NoteNumber), options, keys);
        Sfx.Play(SfxType.MenuOpen);
    }

    private void CloseCard(SfxType sound)
    {
        _card = Card.None;
        _closing = true;
        Hud.Card.Hide();
        Sfx.Play(sound);
    }

    private void ReadCard()
    {
        if (Time.frameCount == _cardFrame || Time.unscaledTime < _cardInputAt) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool back = (keys != null && keys.escapeKey.wasPressedThisFrame)
                    || (pad != null && (pad.buttonEast.wasPressedThisFrame || (_card == Card.Pause && pad.startButton.wasPressedThisFrame)));
        bool confirm = (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
                       || (pad != null && pad.buttonSouth.wasPressedThisFrame);

        if (back)
        {
            // CANCEL and LEAVE are the last button, RESUME is the first one
            Choose(_options[_card == Card.Pause ? 0 : _options.Length - 1]);
            return;
        }
        if (confirm)
        {
            Choose(_options[_selected]);
            return;
        }

        int direction = 0;
        if (keys != null)
        {
            if (keys.upArrowKey.isPressed || keys.wKey.isPressed || keys.leftArrowKey.isPressed || keys.aKey.isPressed) direction = -1;
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed || keys.rightArrowKey.isPressed || keys.dKey.isPressed) direction = 1;
        }
        if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (pad.dpad.up.isPressed || pad.dpad.left.isPressed || stick.y > 0.5f || stick.x < -0.5f) direction = -1;
            if (pad.dpad.down.isPressed || pad.dpad.right.isPressed || stick.y < -0.5f || stick.x > 0.5f) direction = 1;
        }

        if (direction != 0 && direction != _heldDirection)
        {
            _selected = (_selected + direction + _options.Length) % _options.Length;
            Hud.Card.Select(_selected);
            Sfx.Play(SfxType.MenuMove);
        }
        _heldDirection = direction;
    }

    private void Choose(string option)
    {
        bool back = option == "CANCEL" || option == "RESUME";
        CloseCard(back ? SfxType.MenuClose : SfxType.MenuConfirm);

        if (option == "SEAL")
        {
            ControlsOff();
            StartDip(Dip.Enter);
        }
        else if (option == "RETRY") Retry();
        else if (option == "LEAVE") Leave();
    }

    private void Unfreeze()
    {
        if (!_frozen) return;
        _frozen = false;
        Time.timeScale = 1f;
    }

    // the pause menu must not also answer to Escape / Start
    private void TakeMenu()
    {
        if (_menu != null) return;
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null && _menu.enabled) _menu.enabled = false;
        else _menu = null;
    }

    private void GiveMenuBack()
    {
        if (_menu != null) _menu.enabled = true;
        _menu = null;
    }

    // ------------------------------------------------------------------
    // CONTROLS (the same way as HubVoidFade: a button already held does not count as pressed when they come back)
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
    // THE DARK DIP (the image and the times of HubVoidFade)
    // ------------------------------------------------------------------
    private void StartDip(Dip dip)
    {
        _dip = dip;
        _dipTime = 0f;
    }

    private void UpdateDip(float dt)
    {
        if (_dipTime < 0f) return;
        _dipTime += dt;

        float dipIn = _voidFade != null ? _voidFade.DipIn : 0f;
        if (_dip != Dip.None && _dipTime >= dipIn)
        {
            if (_dip == Dip.Enter) EnterWorld();
            else LeaveWorld();
            _dip = Dip.None;
        }
        if (_voidFade == null)
        {
            _dipTime = -1f;
            return;
        }

        float back = _dipTime - dipIn - _voidFade.DipHold;
        float dark = back <= 0f ? Mathf.Clamp01(_dipTime / dipIn) : 1f - Mathf.Clamp01(back / _voidFade.DipOut);
        ShowDip(_voidFade.DipDarkness * Mathf.SmoothStep(0f, 1f, dark));
        if (back >= _voidFade.DipOut) EndDip();
    }

    private void EndDip()
    {
        if (_dipTime >= 0f) ShowDip(0f);
        _dipTime = -1f;
    }

    private void ShowDip(float alpha)
    {
        if (_voidFade == null || _voidFade.Dip == null) return;
        _voidFade.Dip.alpha = alpha;
        if (_dipCanvas != null && _dipCanvas.enabled != alpha > 0f) _dipCanvas.enabled = alpha > 0f;
    }

    // ------------------------------------------------------------------
    // CAMERA: jumps behind the ball, looking where it looks (the same cut as HubVoidFade)
    // ------------------------------------------------------------------
    private void CutCamera()
    {
        CutCamera(Player.transform.forward);
    }

    private void CutCamera(Vector3 toward)
    {
        CinemachineCamera cam = Player.PlayerCamera;
        if (cam == null || cam.Follow == null) return;

        Vector3 target = cam.Follow.position;
        Vector3 look = cam.LookAt != null ? cam.LookAt.position : target;
        Vector3 forward = Vector3.ProjectOnPlane(toward, Vector3.up);
        forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;

        float distance = 11f, height = 3.5f;
        if (cam.TryGetComponent(out CinemachineOrbitalFollow orbit) && orbit.OrbitStyle == CinemachineOrbitalFollow.OrbitStyles.ThreeRing)
        {
            distance = orbit.Orbits.Center.Radius;
            height = Mathf.Abs(orbit.Orbits.Center.Height);
        }

        Vector3 place = target - forward * distance + Vector3.up * height;
        cam.ForceCameraPosition(place, Quaternion.LookRotation(look - place, Vector3.up));

        // and at once, with no damping left from the place before (or the view sinks a little, or stays turned the wrong way)
        cam.PreviousStateIsValid = false;
        cam.InternalUpdateCameraState(Vector3.up, -1f);
    }

    // ------------------------------------------------------------------
    // THE SHOT: every mini atom is taken. The game is frozen (the ball too, even in the air), so everything here runs on its own clock.
    // ------------------------------------------------------------------
    private Vector3 Middle => _data.StartPoint + Vector3.up * RealAtomHeight;

    private void BeginShot()
    {
        State = RaceState.Shot;
        ControlsOff();
        _frozen = true;
        Time.timeScale = 0f;

        foreach (GameObject danger in _track.Dangers)
            if (danger != null) danger.SetActive(false);

        bool owned = NoteLibrary.IsRecovered(_data.NoteNumber);
        _track.RealAtom.gameObject.SetActive(true);
        _track.RealAtom.Arm(owned);
        _track.RealAtom.transform.localScale = Vector3.zero;
        ShowShotLights(true);
        Sfx.Play(SfxType.RaceWin);

        _shotTime = 0f;
        _shotSpeed = owned ? 1f / Mathf.Max(ShotOwnedScale, 0.05f) : 1f;
        ShotCameraOn();
    }

    private void ShotCameraOn()
    {
        CinemachineCamera cam = Player.PlayerCamera;
        if (ShotCamera == null || cam == null) return;

        // it takes over at the exact view of the game
        CameraState state = cam.State;
        _shotFrom = state.GetFinalPosition();
        _shotFromTurn = state.GetFinalOrientation();

        // in front of the real atom, on the side the camera comes from
        Vector3 side = Vector3.ProjectOnPlane(_shotFrom - Middle, Vector3.up);
        side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back;
        _shotAt = Middle + side * ShotDistance + Vector3.up * ShotHeight;
        _shotAtTurn = Quaternion.LookRotation(Middle - _shotAt, Vector3.up);

        _axisWasOn = _axis != null && _axis.enabled;
        if (_axisWasOn) _axis.enabled = false;
        _standby = cam.StandbyUpdate;
        cam.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;

        ShotCamera.OutputChannel = cam.OutputChannel;
        ShotCamera.Lens = state.Lens;
        ShotCamera.transform.SetPositionAndRotation(_shotFrom, _shotFromTurn);
        CutBlends();
        ShotCamera.gameObject.SetActive(true);
        _shotCameraOn = true;

        // where the shot ends: behind the ball, turned toward the atom. We read this view now, and aim the game camera again
        // when the time runs (EndShot): with a stopped time its orbit adds the same turn at every update and drifts away.
        _shotToward = Vector3.ProjectOnPlane(Middle - Player.BallCenterPosition, Vector3.up);
        if (_shotToward.sqrMagnitude < 1f) _shotToward = _shotFromTurn * Vector3.forward;
        CutCamera(_shotToward);
        state = cam.State;
        _shotBackPlace = state.GetFinalPosition();
        _shotBackTurn = state.GetFinalOrientation();
    }

    private void ShotCameraOff()
    {
        if (!_shotCameraOn) return;
        _shotCameraOn = false;

        if (_axisWasOn && _axis != null) _axis.enabled = true;
        if (Player != null && Player.PlayerCamera != null) Player.PlayerCamera.StandbyUpdate = _standby;
        if (ShotCamera == null) return;
        CutBlends();
        ShotCamera.gameObject.SetActive(false);
    }

    // the same way as HubUnlockDirector: no blend when a camera takes over
    private void CutBlends()
    {
        if (_brain == null) _brain = CinemachineCore.FindPotentialTargetBrain(Player.PlayerCamera);
        if (_brain == null) return;

        if (_blendFrames == 0)
        {
            _blend = _brain.DefaultBlend;
            _customBlends = _brain.CustomBlends;
        }
        _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        _brain.CustomBlends = null;
        _blendFrames = 4;   // the brain has made the cut by then
    }

    private void RestoreBlends()
    {
        if (_brain != null && _brain.CustomBlends == null && _brain.DefaultBlend.Style == CinemachineBlendDefinition.Styles.Cut
            && _blend.Style != CinemachineBlendDefinition.Styles.Cut)
        {
            _brain.DefaultBlend = _blend;
            _brain.CustomBlends = _customBlends;
        }
        _blendFrames = 0;
    }

    private void TickShot(float dt)
    {
        if (!_frozen)
        {
            EndShot();
            return;
        }

        _shotTime += dt * _shotSpeed;
        float holdEnd = ShotMove + ShotHold;

        if (_shotCameraOn)
        {
            Vector3 place;
            Quaternion turn;
            if (_shotTime < holdEnd)
            {
                Travel(_shotFrom, _shotFromTurn, _shotAt, _shotAtTurn, _shotTime / ShotMove, out place, out turn);
            }
            else
            {
                Travel(_shotAt, _shotAtTurn, _shotBackPlace, _shotBackTurn, (_shotTime - holdEnd) / ShotBack, out place, out turn);
            }
            ShotCamera.transform.SetPositionAndRotation(place, turn);
        }

        // the lights arrive while the camera holds, the atom grows out of them
        float formed = ShotMove + ShotHold * 0.35f;
        Transform atom = _track.RealAtom.transform;
        float grown = Mathf.Clamp01((_shotTime - formed * 0.85f) / 0.35f);
        atom.localScale = Vector3.one * (grown * (1f + 0.35f * Mathf.Sin(grown * Mathf.PI)));
        Shader.SetGlobalVector(ShotId, new Vector4(Mathf.Clamp01(_shotTime / formed), grown, 0f, 0f));

        // its electrons run on the game clock, which is stopped
        Transform[] pivots = _track.RealAtom.ElectronPivots;
        for (int i = 0; pivots != null && i < pivots.Length; i++)
            if (pivots[i] != null) pivots[i].Rotate(0f, 0f, _track.RealAtom.ElectronSpeed * (1f + 0.25f * i) * dt, Space.Self);

        if (_shotTime >= holdEnd + ShotBack) Unfreeze();   // EndShot on the next frame: the first one where the time runs
    }

    private void Travel(Vector3 from, Quaternion fromTurn, Vector3 to, Quaternion toTurn, float t, out Vector3 place, out Quaternion turn)
    {
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        place = Vector3.Lerp(from, to, k) + Vector3.up * (Vector3.Distance(from, to) * ShotArc * Mathf.Sin(k * Mathf.PI));
        turn = Quaternion.Slerp(fromTurn, toTurn, k);
    }

    private void EndShot()
    {
        if (_shotCameraOn) CutCamera(_shotToward);
        ShotCameraOff();
        _track.RealAtom.transform.localScale = Vector3.one;
        Shader.SetGlobalVector(ShotId, new Vector4(1f, 1f, 0f, 0f));
        if (_track.Comets != null) _track.Comets.SetActive(false);
        State = RaceState.AtomReady;
        ControlsOn();
    }

    private void ShowShotLights(bool shown)
    {
        Shader.SetGlobalVector(ShotId, Vector4.zero);
        Shader.SetGlobalVector(CentreId, Middle);
        if (_track.Comets != null) _track.Comets.SetActive(shown);
        if (_track.Column != null) _track.Column.SetActive(shown);
    }

    // ------------------------------------------------------------------
    // THE LOOK: a darker hub, the lights on the ground, the path
    // ------------------------------------------------------------------
    private void LookOn()
    {
        _lookOn = true;
        _glows = Array.FindAll(FindObjectsByType<HubSocketGlow>(FindObjectsSortMode.None), glow => glow.Lock != null && glow.Lock.Id == _data.LockId);
        foreach (HubSocketGlow glow in _glows) glow.InRace = true;
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.SetRace(true);

        _extras = _track.Root.GetComponentsInChildren<IResettable>(true);
        _looks = new Renderer[_track.Atoms.Length];
        for (int i = 0; i < _looks.Length; i++) _looks[i] = _track.Atoms[i].GetComponent<Renderer>();
        for (int i = 0; i < FloorLights; i++)
        {
            _lightAtom[i] = -1;
            _lightPower[i] = 0f;
        }
        for (int i = 0; i < PathSize; i++) _pathLight[i] = -1f;   // all of them are sent on the first frame
        _nextLights = 0f;
    }

    private void LookOff()
    {
        if (!_lookOn) return;
        _lookOn = false;
        foreach (HubSocketGlow glow in _glows)
            if (glow != null) glow.InRace = false;
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.SetRace(false);
        Shader.SetGlobalVector(ShotId, Vector4.zero);
    }

    // which atoms (and which parts of the trail) are bright: the next 3 missing ones after the last one taken
    private void AimPath()
    {
        int count = _taken.Length;
        for (int i = 0; i < PathSize; i++) _pathTarget[i] = i < count && !_taken[i] ? OtherLight : 0f;

        int next = 0;
        for (int step = 1; step <= count && next < 3; step++)
        {
            int i = (_lastTaken + step) % count;
            if (!_taken[i]) _pathTarget[i] = NextLight[next++];
        }
    }

    private void UpdateLook(float dt)
    {
        Shader.SetGlobalVector(BallId, Player.BallCenterPosition);
        UpdatePath(dt);
        if (Time.timeScale > 0f || State == RaceState.Shot) UpdateFloorLights(dt);
    }

    // sent only while something changes
    private void UpdatePath(float dt)
    {
        bool changed = false;
        for (int i = 0; i < PathSize; i++)
        {
            if (_pathLight[i] == _pathTarget[i]) continue;
            changed = true;
            _pathLight[i] = _pathLight[i] < 0f ? _pathTarget[i] : Mathf.MoveTowards(_pathLight[i], _pathTarget[i], dt / PathFade);
            if (i >= _looks.Length || _looks[i] == null) continue;

            _block.SetFloat(LightId, _pathLight[i]);
            _block.SetFloat(LightOneId, _pathLight[i]);
            _looks[i].SetPropertyBlock(_block);
        }
        if (changed) Shader.SetGlobalFloatArray(PathId, _pathLight);
    }

    // the 8 lights go to the closest missing atoms. A light never jumps: it fades out on one atom, then comes up on another.
    private void UpdateFloorLights(float dt)
    {
        HubLightDirector director = HubLightDirector.Instance;
        if (director == null) return;

        bool atomThere = State == RaceState.Shot || State == RaceState.AtomReady;
        if (atomThere)
        {
            for (int i = 0; i < FloorLights; i++) _lightKeep[i] = false;
        }
        else if (Time.unscaledTime >= _nextLights)
        {
            _nextLights = Time.unscaledTime + LightRefresh;
            FindClosest();
        }

        float step = AtomLight * dt / LightFade;
        for (int i = 0; i < FloorLights; i++)
        {
            int atom = _lightAtom[i];
            bool keep = _lightKeep[i] && atom >= 0 && !_taken[atom];
            _lightPower[i] = Mathf.MoveTowards(_lightPower[i], keep ? AtomLight : 0f, step);

            if (_lightPower[i] <= 0f && !keep && !atomThere)
            {
                _lightAtom[i] = atom = FreeAtom();
                _lightKeep[i] = atom >= 0;
            }
            Vector3 place = atom >= 0 ? _data.AtomPosition(atom) : Middle;
            director.SetRaceLight(i, place, AtomLightRadius, _lightPower[i]);
        }

        // the real atom has the first light for itself, once the old ones are out
        if (!atomThere) return;
        float grown = _track.RealAtom.transform.localScale.x;
        if (grown > 0f) director.SetRaceLight(0, Middle, RealAtomLightRadius, AtomLight * Mathf.Min(grown, 1f));
    }

    // fills _closest with the closest missing atoms, and says which lights are still on one of them
    private void FindClosest()
    {
        for (int k = 0; k < FloorLights; k++)
        {
            _closest[k] = -1;
            _closestDistance[k] = float.MaxValue;
        }

        Vector3 ball = Player.BallCenterPosition;
        for (int i = 0; i < _taken.Length; i++)
        {
            if (_taken[i]) continue;
            float distance = (_data.AtomPosition(i) - ball).sqrMagnitude;
            int k = FloorLights - 1;
            if (distance >= _closestDistance[k]) continue;
            for (; k > 0 && _closestDistance[k - 1] > distance; k--)
            {
                _closest[k] = _closest[k - 1];
                _closestDistance[k] = _closestDistance[k - 1];
            }
            _closest[k] = i;
            _closestDistance[k] = distance;
        }

        for (int i = 0; i < FloorLights; i++)
            _lightKeep[i] = _lightAtom[i] >= 0 && Array.IndexOf(_closest, _lightAtom[i]) >= 0;
    }

    // one of the closest atoms that has no light yet
    private int FreeAtom()
    {
        for (int k = 0; k < FloorLights; k++)
        {
            int atom = _closest[k];
            if (atom >= 0 && !_taken[atom] && Array.IndexOf(_lightAtom, atom) < 0) return atom;
        }
        return -1;
    }

#if UNITY_EDITOR
    // the trail and the zone, while HUB_RACES is selected
    private void OnDrawGizmosSelected()
    {
        foreach (Track track in Tracks)
            if (track.Data != null) DrawGizmos(track.Data);
    }

    public static void DrawGizmos(HubRaceData data)
    {
        Gizmos.color = data.Color;
        Gizmos.DrawWireCube(data.Bounds.center, data.Bounds.size);
        Vector3 last = data.StartPoint + Vector3.up * data.AtomHeight;
        Vector3 start = last;
        Gizmos.color = Color.white;
        for (int i = 0; i < data.Atoms.Length; i++)
        {
            Vector3 atom = data.AtomPosition(i);
            Gizmos.DrawLine(last, atom);
            Gizmos.DrawWireSphere(atom, 0.4f);
            last = atom;
        }
        Gizmos.DrawLine(last, start);
    }
#endif
}
