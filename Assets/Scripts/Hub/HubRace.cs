using System;
using System.Collections.Generic;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// HubRace: runs the races of the hub. ONE in the scene, on HUB_RACES (made by Elemento > Hub > Build Races).
//
//   Off -> (card, SEAL) -> Drop -> Ready -> Running -> AtomReady -> Won
//                                                  \-> Lost (0.00)
//
// The clock waits for the first input after the landing. All the mini atoms are needed, in any order, then the real atom appears at the start.
// A death puts the ball back at the last atom taken and the clock keeps running.
//
// Everything it borrows (loadout, controls, time, pause menu, portals, checkpoints, return point) is given back by ONE method, Cleanup().
// It is safe to call twice, and it runs whatever ends the race: LEAVE, an error, a scene change, Stop Play.
[DisallowMultipleComponent]
public class HubRace : MonoBehaviour
{
    public static HubRace Instance { get; private set; }

    public enum RaceState { Off, Drop, Ready, Running, AtomReady, Won, Lost }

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

        if (Player == null || Hud == null)
        {
            Debug.LogWarning("HubRace: no player or no HUD, the races stay closed.", this);
            enabled = false;
            return;
        }

        _motor = Player.GetComponent<KinematicCharacterMotor>();
        _actions = new[] { Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
                           Player.RunAction, Player.GravityFlipAction, Player.GlideAction };
        _actionWasOn = new bool[_actions.Length];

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
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        try
        {
            if (_card != Card.None) ReadCard();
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
            case RaceState.AtomReady:
                TimeLeft = Mathf.Max(0f, TimeLeft - dt);
                if (State == RaceState.Running) TakeAtoms();
                if (TimeLeft <= 0f) Lose();
                Hud.SetTime(TimeLeft);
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
        float reach = _data.PickupRadius * _data.PickupRadius;

        for (int i = 0; i < _taken.Length; i++)
        {
            if (_taken[i] || (_data.AtomPosition(i) - ball).sqrMagnitude > reach) continue;

            _taken[i] = true;
            Taken++;
            _track.Atoms[i].gameObject.SetActive(false);
            Sfx.Play(SfxType.DiamondCollect);
            Hud.SetCount(Taken, _taken.Length);

            Vector3 back = _data.Atoms[i].ReturnPoint;
            _respawn.SetReturnPoint(back + Vector3.up * FloorGap, Facing(back, Next(i)));
        }

        if (Taken < _taken.Length) return;

        State = RaceState.AtomReady;
        _track.RealAtom.gameObject.SetActive(true);
        _track.RealAtom.Arm(NoteLibrary.IsRecovered(_data.NoteNumber));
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
        _newBest = _data.SaveTime(_data.TimeLimit - TimeLeft);
        End();
    }

    private void Lose()
    {
        State = RaceState.Lost;
        _track.RealAtom.gameObject.SetActive(false);   // too late: it cannot be touched during the delay
        Sfx.Play(SfxType.MenuDeny);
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

        string best = _data.HasBest ? LevelProgress.FormatTime(_data.BestTime) : "--";
        OpenCard(Card.Offer, "", "TIME LIMIT   " + LevelProgress.FormatTime(_data.TimeLimit)
            + "\nATOM   " + (NoteLibrary.IsRecovered(_data.NoteNumber) ? "FOUND" : "MISSING")
            + "\nBEST TIME   " + best, OfferOptions);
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
        NewRun();

        Quaternion facing = StartFacing();
        Vector3 start = _data.StartPoint + Vector3.up * FloorGap;
        _respawn.SetReturnPoint(start, facing);
        _respawn.RespawnAt(start + Vector3.up * _data.DropHeight, facing, true);
        CutCamera();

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

        for (int i = 0; i < _taken.Length; i++)
        {
            _taken[i] = false;
            _track.Atoms[i].position = _data.AtomPosition(i);   // the data can be tuned without a new build
            _track.Atoms[i].gameObject.SetActive(true);
        }

        _track.RealAtom.gameObject.SetActive(false);
        _track.RealAtom.transform.position = _data.StartPoint + Vector3.up * RealAtomHeight;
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
        Safely(Unfreeze);
        Safely(ControlsOn);
        Safely(GiveMenuBack);
        Safely(GiveWorldBack);

        _card = Card.None;
        _closing = false;
        State = RaceState.Off;

        // the scene is going away: nothing left to draw
        if (s_quitting || !gameObject.scene.isLoaded) return;
        if (Hud != null)
        {
            Hud.HideCard();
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
    private void OpenPause()
    {
        OpenCard(Card.Pause, "PAUSED", "", PauseOptions);
    }

    private void OpenResult()
    {
        string best = "BEST TIME   " + (_data.HasBest ? LevelProgress.FormatTime(_data.BestTime) : "--");
        if (State == RaceState.Won)
            OpenCard(Card.Result, "ATOM SECURED", "TIME   " + LevelProgress.FormatTime(_data.TimeLimit - TimeLeft)
                + "\n" + best + (_newBest ? "\nNEW BEST" : ""), ResultOptions);
        else
            OpenCard(Card.Result, "TIME OUT", "ATOMS   " + Taken + " / " + _taken.Length + "\n" + best, ResultOptions);
        _cardInputAt = Time.unscaledTime + ResultInputDelay;
    }

    private void OpenCard(Card card, string header, string body, string[] options)
    {
        _card = card;
        _options = options;
        _selected = 0;
        _heldDirection = 0;
        _cardFrame = Time.frameCount;
        _cardInputAt = 0f;
        _frozen = true;
        Time.timeScale = 0f;
        Hud.ShowCard(_data.RaceName, header, body, options, 0);
        Sfx.Play(SfxType.MenuOpen);
    }

    private void CloseCard(SfxType sound)
    {
        _card = Card.None;
        _closing = true;
        Hud.HideCard();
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
            Hud.Select(_selected);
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
        CinemachineCamera cam = Player.PlayerCamera;
        if (cam == null || cam.Follow == null) return;

        Vector3 target = cam.Follow.position;
        Vector3 look = cam.LookAt != null ? cam.LookAt.position : target;
        Vector3 forward = Vector3.ProjectOnPlane(Player.transform.forward, Vector3.up);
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
