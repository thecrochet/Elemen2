using System;
using System.Collections.Generic;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

// HubRace: runs the races of the hub. ONE in the scene, on HUB_RACES (made by Elemento > Hub > Build Races).
//
//   Off -> (card, SEAL) -> Suck -> Arrive -> Ready -> Running -> Shot -> SparkReady -> Won
//                                                            \-> Lost (0.00)
//
// SEAL: the hole sucks the ball in and closes, the dark, a hole opens in the sky of the race, the ball falls to the start.
// In these pictures only the DRAWN ball moves (BallVisuals, as in HubVoidFade): the character stands still, so nothing fights its controller.
// Once the race is won the hole is shut by a hatch (HubRacePortal), SEAL is called BREACH, and LEAVE shuts it again behind the ball.
// The clock waits for the first input after the landing. All the charges are needed, in any order.
// The last one wins the race: the clock stops for good, the best time is saved, the game freezes and the camera shows the big spark
// being formed at the start (Shot). Then the player goes to touch it, with no time limit and no danger.
// The touch: the spark goes through the ball, shoots up, and the travel ring (HubRing) is born above. That is the reward: no story note.
// Race already won: the spark goes into the ball and the ring is back with one flash.
// (An "atom" in the names below is a charge: the names are the ones of the data.)
// A death puts the ball back at the last charge taken and the clock keeps running.
//
// It also drives the look: the darker hub, the 8 lights of HubLightDirector (they follow the closest missing charges),
// and the guide: it always goes on from the LAST charge taken (see AimPath).
//
// Everything it borrows (loadout, controls, time, camera, lights, pause menu, portals, checkpoints, return point) is given back by ONE method, Cleanup().
// It is safe to call twice, and it runs whatever ends the race: LEAVE, an error, a scene change, Stop Play.
[DefaultExecutionOrder(5)]   // after BallVisuals (0): it can draw the ball elsewhere. Before HubLightDirector (10): it asks for lights.
[DisallowMultipleComponent]
public class HubRace : MonoBehaviour
{
    public static HubRace Instance { get; private set; }

    public enum RaceState { Off, Suck, Arrive, Ready, Running, Shot, SparkReady, Won, Lost }

    [Serializable]
    public class Track
    {
        public HubRaceData Data;
        [Tooltip("Everything that exists only during the race. Inactive in the scene.")]
        public GameObject Root;
        [Tooltip("The charges, in the order of the data.")]
        public Transform[] Atoms;
        [Tooltip("The big spark, inactive until every charge is taken. It is only a drawing: HubRace sees the ball touch it.")]
        public Transform Spark;
        [Tooltip("The lightning between the ball and the ring, when the ring is born.")]
        public HubArc[] Arcs = new HubArc[0];
        [Tooltip("The tails of the charges when they fly to the middle.")]
        public GameObject Comets;
        [Tooltip("The tall soft light above the big spark.")]
        public GameObject Column;
        [Tooltip("The hole in the sky the ball comes out of.")]
        public GameObject SkyHole;
        [Tooltip("The sheet of light over the floor: the rings and the wave of the arrival.")]
        public GameObject Wave;
        [Tooltip("Switched off once every charge is taken (Off When Won in the data).")]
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
    [Tooltip("The pitch of the sound goes up by this for each charge taken (0.02 = 60 % higher at the last one).")]
    [FormerlySerializedAs("MiniAtomPitch")][Range(0f, 0.05f)] public float ChargePitch = 0.02f;

    [Header("The big spark, and the ring that is born")]
    [Tooltip("Width of the big spark, in units (the ball is 1).")]
    [Min(0.5f)] public float SparkSize = 1.8f;
    [Tooltip("Height of its middle above the start point.")]
    public float SparkHeight = 1.05f;
    [Tooltip("It is touched when the middle of the ball is closer than this to its middle.")]
    [Min(0.2f)] public float SparkReach = 1.35f;
    [Tooltip("First time: seconds for the spark to go through the ball, shoot up, and for the ring to be complete.")]
    [Min(0.1f)] public float BirthTime = 0.5f;
    [Tooltip("First time: seconds to look at the ring before the result card.")]
    [Min(0f)] public float BirthLook = 0.9f;
    [Tooltip("Race already won: seconds for the spark to go into the ball. The card comes after Result Delay.")]
    [Min(0.05f)] public float AbsorbTime = 0.25f;

    [Header("Sucked in, after SEAL (seconds)")]
    [Tooltip("The edge stretches toward the ball and pulls it.")]
    [Min(0.05f)] public float SuckPull = 0.3f;
    [Tooltip("The ball goes around the hole, faster and faster, lower and lower.")]
    [Min(0.05f)] public float SuckSpin = 0.65f;
    [Tooltip("It drops in.")]
    [Min(0.05f)] public float SuckDrop = 0.2f;
    [Tooltip("The hole closes: circle, eye, line, gone. It ends this long after the drop starts...")]
    [Min(0.05f)] public float SuckClose = 0.35f;
    [Min(0f)] public float SuckTurns = 1.5f;
    [Tooltip("How far the edge is stretched toward the ball (part of the radius).")]
    [Range(0f, 1.5f)] public float SuckEdge = 0.9f;
    [Tooltip("The picture leans in: distance on the ground from the camera to the middle of the hole, and height above it.")]
    public Vector2 SuckCamera = new Vector2(3.4f, 7.5f);
    [Tooltip("How bright the line is when the hole closes. Always 0 when Flashes is OFF in the Options.")]
    [Range(0f, 6f)] public float CloseFlash = 1.6f;

    [Header("The arrival (seconds, about 2.2 in all)")]
    [Tooltip("The hole opens in the sky.")]
    [Min(0.05f)] public float ArriveOpen = 0.45f;
    [Tooltip("The ball falls to the start.")]
    [Min(0.05f)] public float ArriveFall = 0.5f;
    [Tooltip("The camera stays on the impact.")]
    [Min(0f)] public float ArriveLook = 0.4f;
    [Tooltip("The camera slides behind the ball. The controls come back at its end.")]
    [Min(0.05f)] public float ArriveBack = 0.85f;
    [Tooltip("After the first time in a play session, all of it lasts this much (0.5 = half as long).")]
    [Range(0.1f, 1f)] public float ArriveAgain = 0.5f;
    [Tooltip("Where the camera waits, from the start point: right, up, forward (forward = toward atom 1).")]
    public Vector3 ArriveCamera = new Vector3(1.6f, 0.7f, -6f);
    [Min(0.2f)] public float SkyHoleSize = 2.6f;
    [Tooltip("Seconds for the wave to reach the borders.")]
    [Min(0.05f)] public float WaveTime = 0.75f;
    [Tooltip("Light of the front of the wave. A third of it when Flashes is OFF.")]
    [Range(0f, 3f)] public float WaveLight = 1.3f;
    [Tooltip("Light of the whole trail for a moment, once the wave has passed.")]
    [Range(0f, 1f)] public float WaveTrail = 0.6f;
    [Tooltip("Light of the borders when the wave reaches them.")]
    [Range(0f, 2f)] public float WaveBorder = 0.45f;

    [Header("LEAVE: the hole throws the ball out (seconds)")]
    [Min(0.1f)] public float ThrowTime = 0.6f;
    [Tooltip("How high the ball goes on its way.")]
    [Min(0f)] public float ThrowHeight = 1.8f;
    [Tooltip("The first LEAVE after the race is won: the camera turns to the hatch while it is sealed, if the player touches nothing (bigger = faster, 0 = never).")]
    [Min(0f)] public float SealTurn = 3f;

    [Header("The race is won: the camera shot (seconds)")]
    public CinemachineCamera ShotCamera;
    [Tooltip("From the ball to the middle.")]
    [Min(0.1f)] public float ShotMove = 0.9f;
    [Tooltip("The camera stays on the big spark.")]
    [Min(0.1f)] public float ShotHold = 1.2f;
    [Tooltip("Back behind the ball, turned toward the spark.")]
    [Min(0.1f)] public float ShotBack = 0.9f;
    [Tooltip("The whole shot is this much shorter when the race was already won.")]
    [Range(0.2f, 1f)] public float ShotOwnedScale = 0.5f;
    [Tooltip("Distance from the camera to the big spark.")]
    [Min(1f)] public float ShotDistance = 7f;
    [Tooltip("Height of the camera above the big spark.")]
    public float ShotHeight = 2.2f;
    [Tooltip("The camera goes up this much on its way (part of the distance).")]
    [Range(0f, 0.5f)] public float ShotArc = 0.12f;

    [Header("Lights on the ground (the 8 lights of HubLightDirector)")]
    [Min(1f)] public float AtomLightRadius = 9f;
    [Range(0f, 2f)] public float AtomLight = 0.9f;
    [Tooltip("Light on the ground around the atoms that are close but are not one of the next 3 (part of Atom Light).")]
    [Range(0f, 1f)] public float OtherAtomLight = 0.3f;
    [Tooltip("Seconds for a light to leave an atom, and to come up on the next one.")]
    [Min(0.02f)] public float LightFade = 0.3f;
    [Tooltip("The light of the big spark, once it is there.")]
    [FormerlySerializedAs("RealAtomLightRadius")][Min(1f)] public float SparkLightRadius = 16f;

    [Header("The guide (0 to 1)")]
    [Tooltip("The next 3 missing atoms after the last one taken.")]
    public Vector3 NextLight = new Vector3(1f, 0.7f, 0.5f);
    [Tooltip("The other missing atoms, and the parts of the trail after the next atom that still lead to one.")]
    [Range(0f, 1f)] public float OtherLight = 0.05f;
    [Tooltip("Seconds to go from one light to the other.")]
    [Min(0.02f)] public float PathFade = 0.35f;

    [Header("The guide: short, and more and more nervous")]
    [Tooltip("The line is only drawn this close to the ball (units), plus a short piece in front of the next charge. 0 = the whole line, as before.")]
    [Min(0f)] public float GuideLength = 16f;
    [Tooltip("The same when there is almost no time left.")]
    [Min(0f)] public float GuideLengthLate = 9f;
    [Tooltip("Seconds left on the clock: the color starts to change at X and is completely red at Y.")]
    public Vector2 GuideHurry = new Vector2(30f, 10f);
    [Tooltip("Color with a lot of time left.")]
    [ColorUsage(false, true)] public Color GuideCalm = new Color(2.2f, 1.6f, 0.25f);
    [Tooltip("Color when there is almost no time left.")]
    [ColorUsage(false, true)] public Color GuideLate = new Color(3f, 0.14f, 0.08f);
    [Tooltip("The pulses run this much faster when it is red (units per second, added to the speed of the material).")]
    [Min(0f)] public float GuideLateSpeed = 20f;
    [Tooltip("Last 10 seconds: the line beats with the tick of the clock. 0 = no beat. Off when Flashes is OFF in the Options.")]
    [Range(0f, 3f)] public float GuideBeat = 1.2f;

    public RaceState State { get; private set; } = RaceState.Off;
    public float TimeLeft { get; private set; }
    public int Taken { get; private set; }
    public bool CardOpen => _card != Card.None;

    private enum Card { None, Offer, Pause, Result }
    private enum Dip { None, Enter, Leave }

    private static readonly string[] OfferOptions = { "SEAL", "CANCEL" };
    private static readonly string[] BreachOptions = { "BREACH", "CANCEL" };
    private static readonly string[] PauseOptions = { "RESUME", "RETRY", "LEAVE" };
    private static readonly string[] ResultOptions = { "RETRY", "LEAVE" };

    private const float FloorGap = 0.05f;      // the ball stands this far above a floor position
    private const float LandTimeout = 2f;      // safety: never stay without controls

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

    // the end of the race
    private HubRing _ring;           // the travel ring this race gives (null = none in the scene)
    private bool _first;             // the ring is not born yet: the long ending
    private float _grown;            // the big spark: 0 = not there, 1 = formed
    private float _wonTime;
    private bool _born;

    // the dark dip
    private Dip _dip;             // what happens in the dark
    private float _dipTime = -1f;
    private Canvas _dipCanvas;
    private HubVoidFade _voidFade;

    // the suck-in, the arrival, the throw
    private enum Picture { None, Suck, Arrive, Throw }
    private Picture _picture;
    private float _pictureTime;
    private float _pictureSpeed = 1f;
    private bool _breach;                // the suck-in waits until the hatch is torn open
    private float _turnLeft;             // seconds the camera may still turn to the hatch
    private InputAction _look;
    private Vector3 _pictureFrom;        // where the drawn ball was
    private bool _landed, _soft;         // soft = Flashes OFF
    private float _landWait;
    private bool _tookRestart;
    private static readonly HashSet<string> s_arrived = new HashSet<string>();   // the races already seen in this play session
    private BallVisuals _visuals;
    private bool _ballTaken;             // we draw the ball
    private Vector3 _ballScale, _ballPlace, _ballWay;
    private Quaternion _ballTurn;
    private float _ballSize, _ballStretch;
    private float _ballFloor;            // the hole is in this floor: a ball lower than it is drawn through the hole
    private HubRaceHole _sky;
    private GameObject _skyObject;

    private bool _inWorld;        // the race has taken the hub over (see EnterWorld)

    // what we switched off, and must give back
    private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    private readonly List<Collider> _hiddenColliders = new List<Collider>();
    private readonly List<GameObject> _hiddenObjects = new List<GameObject>();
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
    private readonly float[] _pathLight = new float[PathSize];      // each part of the trail. Part i leads to atom i, the last part back to the start.
    private readonly float[] _pathTarget = new float[PathSize];
    private readonly float[] _miniLight = new float[PathSize];      // each mini atom
    private readonly float[] _miniTarget = new float[PathSize];
    private readonly int[] _next = { -1, -1, -1 };                  // the next 3 missing atoms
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
    private float _guideShut;     // 0 = the whole line (the arrival), 1 = only the short piece
    private float _guideRun;      // how far the pulses have run more than usual
    private int _lastTaken;       // the trail starts again from this atom, -1 = none yet
    private int _tick;            // the last second that ticked
    private bool _lookOn;
    private float _clock;         // the arcs of the charges: it also runs during the shot, when the game is frozen

    private static readonly int PathId = Shader.PropertyToID("_HubRaceLight");
    private static readonly int ShotId = Shader.PropertyToID("_HubRaceShot");
    private static readonly int CentreId = Shader.PropertyToID("_HubRaceCentre");
    private static readonly int BallId = Shader.PropertyToID("_HubRaceBall");
    private static readonly int WaveId = Shader.PropertyToID("_HubRaceWave");
    private static readonly int RingsId = Shader.PropertyToID("_HubRacePull");
    private static readonly int BorderId = Shader.PropertyToID("_HubRaceBorder");
    private static readonly int ClockId = Shader.PropertyToID("_HubRaceClock");
    private static readonly int GuideId = Shader.PropertyToID("_HubRaceGuide");
    private static readonly int GuideNextId = Shader.PropertyToID("_HubRaceGuideNext");
    private static readonly int GuideColorId = Shader.PropertyToID("_HubRaceGuideColor");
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
        s_arrived.Clear();
        GuideOff();
        PictureLightsOff();   // shader globals survive "Enter Play Mode without domain reload"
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
        _visuals = Player.GetComponent<BallVisuals>();
        _actions = new[] { Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
                           Player.RunAction, Player.GravityFlipAction, Player.GlideAction };
        _actionWasOn = new bool[_actions.Length];
        _block = new MaterialPropertyBlock();
        if (Player.PlayerCamera != null) _axis = Player.PlayerCamera.GetComponent<CinemachineInputAxisController>();
        if (_axis != null)
            foreach (var controller in _axis.Controllers)
                if (_look == null && controller.Input != null && controller.Input.InputAction != null) _look = controller.Input.InputAction.action;
        if (ShotCamera != null) ShotCamera.gameObject.SetActive(false);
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
        if (_ballTaken) DrawBall();
        if (_sky != null) _sky.Draw();
        if (_lookOn) UpdateLook(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        if (!_closing) return;
        _closing = false;
        Unfreeze();
        if (State == RaceState.Off && _dip == Dip.None) GiveMenuBack();   // CANCEL (not SEAL: the race keeps it until its end)
    }

    private void Tick(float dt)
    {
        if (Time.timeScale == 0f) return;
        float slow = Mathf.Min(dt, 0.05f);   // a slow frame (the world changes in the dark) never eats a part of a picture
        if (_picture == Picture.Suck) TickSuck(slow);
        UpdateDip(slow);
        if (_picture == Picture.Throw) TickThrow(slow);
        if (_turnLeft > 0f) TurnToHatch(slow);
        if (!_inWorld || _dip != Dip.None) return;

        if (State != RaceState.Won && State != RaceState.Lost && PausePressed())
        {
            OpenPause();
            return;
        }

        switch (State)
        {
            case RaceState.Arrive:
                TickArrive(slow);
                break;

            case RaceState.Ready:
                if (FirstInput()) State = RaceState.Running;
                break;

            case RaceState.Running:
                TimeLeft = Mathf.Max(0f, TimeLeft - dt);
                Hud.SetTime(TimeLeft);
                TakeAtoms();
                if (State != RaceState.Running) break;   // the last charge: won, even at 0.00
                if (TimeLeft <= 0f) Lose();
                else Tick10();
                break;

            case RaceState.SparkReady:
                if (Player.CurrentState != CharacterState.Dead && (Player.BallCenterPosition - Middle).sqrMagnitude < SparkReach * SparkReach) Win();
                break;

            case RaceState.Won:
            case RaceState.Lost:
                if (State == RaceState.Won) TickWon(slow);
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
    // THE CHARGES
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
            Sfx.Play(SfxType.MiniAtom, 1f + ChargePitch * (Taken - 1));
            Hud.SetCount(Taken, _taken.Length);
            AimPath();

            Vector3 back = _data.Atoms[i].ReturnPoint;
            _respawn.SetReturnPoint(back + Vector3.up * FloorGap, Facing(back, Next(i)));
        }

        if (Taken < _taken.Length) return;

        // the race is won: this is the run time. A ring that was never born (won, then RETRY before the touch) still has its long ending.
        _ring = HubRing.Of(_data);
        _first = _ring != null ? !_ring.IsWon : !_data.HasBest;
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

    // the floor position of the next missing atom on the trail after this one (none left: the start, where the big spark is)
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

    // the ball touches the big spark
    private void Win()
    {
        State = RaceState.Won;
        _wonTime = 0f;
        _born = false;
        End();
        if (_first)
        {
            _resultLeft = BirthTime + BirthLook;
            Sfx.Play(SfxType.CableExit);
        }
        else if (_ring != null) _ring.ComeBack();
    }

    private void TickWon(float dt)
    {
        _wonTime += dt;
        float time = _first ? BirthTime : AbsorbTime, t = Mathf.Clamp01(_wonTime / time);
        Vector3 ball = Player.BallCenterPosition;

        if (!_first || _ring == null)
        {
            // into the ball
            DrawSpark(Vector3.Lerp(Middle, ball, Smooth(t * 1.4f)), 1f - Smooth(t));
        }
        else
        {
            // through the ball, then up: the lightning goes first, the ring opens when it arrives
            Vector3 top = _ring.Middle;
            float hit = Mathf.Clamp01(t / 0.25f), up = Mathf.Clamp01((t - 0.2f) / 0.4f);
            DrawSpark(Vector3.Lerp(Vector3.Lerp(Middle, ball, hit), top, up * up), Mathf.Lerp(1f, 0.45f, hit) * (1f - Smooth((up - 0.6f) / 0.4f)));

            if (!_born && t >= 0.2f)
            {
                _born = true;
                _ring.Born(BirthTime * 0.8f);
                for (int i = 0; i < _track.Arcs.Length; i++)
                    if (_track.Arcs[i] != null) _track.Arcs[i].Strike(ball, ArcEnd(top, i), BirthTime * 1.3f);
            }
            else if (_born)
                for (int i = 0; i < _track.Arcs.Length; i++)
                    if (_track.Arcs[i] != null) _track.Arcs[i].Move(ball, ArcEnd(top, i));
        }

        // the column goes out, what is left of the light belongs to the ring
        Shader.SetGlobalVector(ShotId, new Vector4(1f, 1f - Smooth(t), 0f, 0f));
        _grown = Mathf.Lerp(1f, _first ? 0.7f : 0.4f, t);
    }

    // on the axis the ring turns around, so the lightning always ends on its tube: twice at the bottom, once at the top
    private static Vector3 ArcEnd(Vector3 ring, int index)
    {
        return ring + new Vector3(index == 1 ? 0.3f : index == 2 ? -0.2f : 0f, index == 0 ? 1.3f : -1.35f, 0f);
    }

    private void DrawSpark(Vector3 place, float size)
    {
        if (_track.Spark == null) return;
        bool shown = size > 0.01f;
        if (_track.Spark.gameObject.activeSelf != shown) _track.Spark.gameObject.SetActive(shown);
        _track.Spark.position = place;
        _track.Spark.localScale = Vector3.one * (SparkSize * size);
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
    // (its edge: the ball stops there)
    public void OpenOffer(HubRacePortal portal)
    {
        if (!CanOpen()) return;

        _track = Array.Find(Tracks, track => track.Data == portal.Data);
        if (_track == null || _track.Root == null || _track.Spark == null || _track.Atoms == null
            || _track.Atoms.Length != portal.Data.Atoms.Length)
        {
            Debug.LogWarning("HubRace: " + portal.Data.name + " is not built. Run Elemento > Hub > Build Races.", this);
            return;
        }

        _portal = portal;
        _data = portal.Data;
        Hud.SetColor(_data.Color);
        if (!portal.Sealed) portal.Hole.Near = 1f;
        _motor.BaseVelocity = Vector3.zero;   // it does not keep rolling when the card closes
        TakeMenu();

        OpenCard(Card.Offer, "", new[] { "TIME LIMIT", "RING", "BEST TIME" },
            new[] { LevelProgress.FormatTime(_data.TimeLimit), RingWord(), BestWord() }, portal.Sealed ? BreachOptions : OfferOptions,
            portal.Sealed ? "ENTER / A = BREACH      ESC / B = CANCEL" : "ENTER / A = SEAL      ESC / B = CANCEL");
    }

    private bool CanOpen()
    {
        if (!isActiveAndEnabled || State != RaceState.Off || _picture != Picture.None || _inWorld || _dip != Dip.None || _card != Card.None || _closing) return false;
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

        // what the player did in the hub so far is kept, like at a checkpoint: a death in the race must not undo it
        _respawn.CommitAll();
        _hubReturn = _respawn.GetReturnPoint();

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
        _respawn.RespawnAt(start, facing, true);
        CutCamera();
        BeginArrive();
    }

    private void NewRun()
    {
        if (_taken.Length != _data.Atoms.Length) _taken = new bool[_data.Atoms.Length];
        Taken = 0;
        TimeLeft = _data.TimeLimit;
        _newBest = false;
        _lastTaken = -1;
        _tick = 0;
        _guideRun = 0f;

        for (int i = 0; i < _taken.Length; i++)
        {
            _taken[i] = false;
            _track.Atoms[i].position = _data.AtomPosition(i);   // the data can be tuned without a new build
            _track.Atoms[i].localScale = Vector3.one;           // the end of the race makes them smaller
            _track.Atoms[i].gameObject.SetActive(true);
        }

        foreach (GameObject danger in _track.Dangers)
            if (danger != null) danger.SetActive(true);   // before RespawnAt, which puts them back as new

        EndingOff();
        if (_ring != null) _ring.HideInRace();   // RETRY from the result card
        ShowShotLights(false);
        AimPath();
        Hud.SetTime(TimeLeft);
        Hud.SetCount(0, _taken.Length);
    }

    private void EndingOff()
    {
        _grown = 0f;
        if (_track.Spark != null) _track.Spark.gameObject.SetActive(false);
        foreach (HubArc arc in _track.Arcs)
            if (arc != null) arc.Stop();
    }

    // The Restart button. true = we took care of it.
    private bool OnRestart()
    {
        bool racing = State != RaceState.Off && State != RaceState.Suck && State != RaceState.Arrive;
        if (racing && _card == Card.None && _dip == Dip.None) Retry();
        return true;
    }

    // Everything as new, at once, without the arrival
    private void Retry()
    {
        EndPicture();
        NewRun();
        Quaternion facing = StartFacing();
        Vector3 start = _data.StartPoint + Vector3.up * FloorGap;
        _respawn.RespawnAt(start, facing, false);   // also puts the extras back as new
        _respawn.SetReturnPoint(start, facing);
        CutCamera();
        ControlsOn();
        State = RaceState.Ready;
        Hud.ShowRun(true);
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
        HubRacePortal portal = _portal;
        Cleanup();
        BeginThrow(portal);
    }

    // ------------------------------------------------------------------
    // CLEANUP: gives back everything we borrowed. Safe to call twice, safe at any moment.
    // ------------------------------------------------------------------
    private void Cleanup()
    {
        // each step on its own: a broken one must never keep the controls, the time or the menu
        Safely(EndPicture);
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
        if (_tookRestart && _respawn != null) _respawn.RestartOverride = null;
        _tookRestart = false;
        if (!_inWorld) return;
        _inWorld = false;

        if (s_quitting || !gameObject.scene.isLoaded) return;

        // the dangers go back to their starting point: they begin the next race the same way
        foreach (IResettable extra in _extras)
            if (extra as Component != null) extra.ResetObject();
        _extras = new IResettable[0];

        EndingOff();
        _ring = null;   // it stays above the hatch by itself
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
        _hiddenObjects.Clear();
        Hide(FindObjectsByType<HubPortal>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<StarGate>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<Checkpoint>(FindObjectsSortMode.None));
        Hide(FindObjectsByType<Atom>(FindObjectsSortMode.None));
        HideDiamonds();
    }

    // The diamonds, and the blocks built around one: the whole object goes off. Each return of the ball resets every object of the hub,
    // and these two would switch their renderers and colliders on again in the middle of the race.
    private void HideDiamonds()
    {
        Diamond[] diamonds = FindObjectsByType<Diamond>(FindObjectsSortMode.None);

        foreach (DestructibleObject block in FindObjectsByType<DestructibleObject>(FindObjectsSortMode.None))
            if (HoldsOne(block, diamonds)) SwitchOff(block.gameObject);

        foreach (Diamond diamond in diamonds) SwitchOff(diamond.gameObject);
    }

    // is there a diamond inside this block? (what it draws, not its colliders: a broken block has none)
    private static bool HoldsOne(DestructibleObject block, Diamond[] diamonds)
    {
        foreach (Renderer look in block.GetComponentsInChildren<Renderer>())
        {
            if (look is ParticleSystemRenderer) continue;
            foreach (Diamond diamond in diamonds)
                if (look.bounds.Contains(diamond.transform.position)) return true;
        }
        return false;
    }

    private void SwitchOff(GameObject thing)
    {
        thing.SetActive(false);
        _hiddenObjects.Add(thing);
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
        foreach (GameObject item in _hiddenObjects) if (item != null) item.SetActive(true);
        _hiddenRenderers.Clear();
        _hiddenColliders.Clear();
        _hiddenObjects.Clear();
    }

    // ------------------------------------------------------------------
    // THE CARD (the same way as LevelSelectTerminal: the game is frozen, the pause menu is off)
    // ------------------------------------------------------------------
    private string RingWord() => _data.HasBest ? "ONLINE" : "OFFLINE";
    private string BestWord() => _data.HasBest ? LevelProgress.FormatTime(_data.BestTime) : "--";

    private void OpenPause()
    {
        OpenCard(Card.Pause, "PAUSED", new[] { "TIME LEFT", "CHARGES", "BEST TIME" },
            new[] { LevelProgress.FormatTime(TimeLeft), Taken + " / " + _taken.Length, BestWord() }, PauseOptions,
            "ENTER / A = SELECT      ESC / B = RESUME");
    }

    private void OpenResult()
    {
        const string keys = "ENTER / A = SELECT      ESC / B = LEAVE";
        if (State == RaceState.Won)
            OpenCard(Card.Result, "RING ONLINE", new[] { "TIME", "BEST TIME", "RING" },
                new[] { LevelProgress.FormatTime(_data.TimeLimit - TimeLeft), BestWord() + (_newBest ? "   <size=60%>NEW BEST</size>" : ""), RingWord() },
                ResultOptions, keys);
        else
            OpenCard(Card.Result, "TIME OUT", new[] { "CHARGES", "BEST TIME", "RING" },
                new[] { Taken + " / " + _taken.Length, BestWord(), RingWord() }, ResultOptions, keys);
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
        Hud.Card.Show("RACE // " + (_data.World != null ? _data.World.Title : _data.Id), _data.RaceName, header, labels, values, _data.HasBest, options, keys);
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

        if (option == "SEAL" || option == "BREACH")
        {
            ControlsOff();
            BeginSuck();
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

        float dipIn = _voidFade != null ? DipIn : 0f;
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
        ShowDip((State == RaceState.Off ? _voidFade.DipDarkness : 1f) * Mathf.SmoothStep(0f, 1f, dark));
        if (back >= _voidFade.DipOut) EndDip();
    }

    // the dark of SEAL is the end of the flash. Flashes OFF: a slower, soft one.
    private float DipIn => _picture == Picture.Suck && _soft ? SuckClose : _voidFade.DipIn;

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
    // THE SHOT: every charge is taken. The game is frozen (the ball too, even in the air), so everything here runs on its own clock.
    // ------------------------------------------------------------------
    private Vector3 Middle => _data.StartPoint + Vector3.up * SparkHeight;

    private void BeginShot()
    {
        State = RaceState.Shot;
        ControlsOff();
        _frozen = true;
        Time.timeScale = 0f;

        foreach (GameObject danger in _track.Dangers)
            if (danger != null) danger.SetActive(false);

        // all the charges are back for a moment, to fly in
        for (int i = 0; i < _taken.Length; i++) _miniTarget[i] = 0.7f;
        if (_track.Column != null && _track.Column.TryGetComponent(out Renderer column)) column.sortingOrder = -1;   // behind the spark
        ShowShotLights(true);
        Sfx.Play(SfxType.RaceWin);

        _shotTime = 0f;
        _shotSpeed = _first ? 1f : 1f / Mathf.Max(ShotOwnedScale, 0.05f);
        ShotCameraOn();
    }

    // the charges at the head of the comets: the same way as Comet() in HubRaceTrail.shader (change both or none)
    private void FlyCharges(float shot)
    {
        Vector3 eye = ShotCamera != null ? ShotCamera.transform.position : Middle;
        for (int i = 0; i < _taken.Length; i++)
        {
            float id = i / (float)_taken.Length;
            float t = Mathf.Clamp01(shot * 1.45f - id * 0.25f), k = t * t * (3f - 2f * t), hump = 4f * k * (1f - k), a = id * 40f + k * 5f;
            GameObject charge = _track.Atoms[i].gameObject;
            bool shown = t > 0f && t < 1f;
            if (charge.activeSelf != shown) charge.SetActive(shown);
            if (!shown) continue;

            Vector3 place = Vector3.Lerp(_data.AtomPosition(i), Middle, k);
            place.y += hump * (4f + 5f * Mathf.Repeat(id * 7.31f, 1f));
            place += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (hump * 2.5f);
            _track.Atoms[i].position = place;
            // smaller on arrival, so they do not pile up, and never a huge one against the camera
            _track.Atoms[i].localScale = Vector3.one * (Mathf.Lerp(1f, 0.45f, k) * Smooth((Vector3.Distance(place, eye) - 1.5f) / 7f));
        }
    }

    // our camera takes over, at the exact view of the game. false = there is no camera
    private bool TakeCamera()
    {
        CinemachineCamera cam = Player.PlayerCamera;
        if (ShotCamera == null || cam == null) return false;
        if (_shotCameraOn) return true;

        CameraState state = cam.State;
        _shotFrom = state.GetFinalPosition();
        _shotFromTurn = state.GetFinalOrientation();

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
        return true;
    }

    // the view of the game camera once it is behind the ball, looking this way
    private void ReadBackView(Vector3 toward)
    {
        CutCamera(toward);
        CameraState state = Player.PlayerCamera.State;
        _shotBackPlace = state.GetFinalPosition();
        _shotBackTurn = state.GetFinalOrientation();
    }

    private void ShotCameraOn()
    {
        if (!TakeCamera()) return;

        // in front of the big spark, on the side the camera comes from
        Vector3 side = Vector3.ProjectOnPlane(_shotFrom - Middle, Vector3.up);
        side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back;
        _shotAt = Middle + side * ShotDistance + Vector3.up * ShotHeight;
        _shotAtTurn = Quaternion.LookRotation(Middle - _shotAt, Vector3.up);

        // where the shot ends: behind the ball, turned toward the spark. We read this view now, and aim the game camera again
        // when the time runs (EndShot): with a stopped time its orbit adds the same turn at every update and drifts away.
        _shotToward = Vector3.ProjectOnPlane(Middle - Player.BallCenterPosition, Vector3.up);
        if (_shotToward.sqrMagnitude < 1f) _shotToward = _shotFromTurn * Vector3.forward;
        ReadBackView(_shotToward);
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

        // the charges arrive while the camera holds, the big spark grows out of them
        float formed = ShotMove + ShotHold * 0.35f, shot = Mathf.Clamp01(_shotTime / formed);
        FlyCharges(shot);
        _grown = Mathf.Clamp01((_shotTime - formed * 0.85f) / 0.35f);
        DrawSpark(Middle, _grown * (1f + 0.35f * Mathf.Sin(_grown * Mathf.PI)));
        Shader.SetGlobalVector(ShotId, new Vector4(shot, _grown, 0f, 0f));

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
        FlyCharges(1f);   // none is left behind
        _grown = 1f;
        DrawSpark(Middle, 1f);
        Shader.SetGlobalVector(ShotId, new Vector4(1f, 1f, 0f, 0f));
        if (_track.Comets != null) _track.Comets.SetActive(false);
        State = RaceState.SparkReady;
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
    // THE DRAWN BALL: in the 3 pictures below the character stands still, only its picture moves (the same way as HubVoidFade)
    // ------------------------------------------------------------------
    private void TakeBall()
    {
        if (_ballTaken || _visuals == null || _visuals.BallMesh == null) return;
        _ballTaken = true;
        _ballScale = _visuals.BallMesh.localScale;
        _ballTurn = _visuals.BallMesh.rotation;
        _ballPlace = _visuals.BallMesh.position;
        _ballWay = Vector3.zero;
        _ballSize = _ballStretch = 1f;
        _visuals.BeginFade(true, 0f);
        Vfx.StopLoops();   // the small sparks around the ball
    }

    // whole again, on its character
    private void GiveBall()
    {
        if (!_ballTaken) return;
        _ballTaken = false;
        if (_visuals != null) _visuals.EndFade();
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f;
        if (Player != null) Vfx.SetPower(Player.CurrentPower);
    }

    // size = 1 is the real ball. stretch = how long it is along its way (it gets thinner).
    private void MoveBall(Vector3 place, float size, float stretch)
    {
        Vector3 way = place - _ballPlace;
        if (way.sqrMagnitude > 1e-6f) _ballWay = way.normalized;
        _ballPlace = place;
        _ballSize = size;
        _ballStretch = Mathf.Max(stretch, 0.2f);
    }

    // after BallVisuals (see the execution order)
    private void DrawBall()
    {
        Transform ball = _visuals.BallMesh;
        float size = _ballSize;
        if (size <= 0.12f)
        {
            _visuals.BallRenderer.enabled = false;   // BallVisuals switches it on again at each frame
            return;
        }

        // Lower than the floor: the real floor would hide it. We draw it smaller and closer on the same line from the eye,
        // just above the floor: the picture is exactly the same, and it is seen through the hole.
        Vector3 place = _ballPlace;
        float radius = _visuals.BallRadius * size, floor = _ballFloor + 0.08f;
        if (place.y - radius < floor)
        {
            Vector3 eye = _shotCameraOn ? ShotCamera.transform.position : Player.PlayerCamera.State.GetFinalPosition();
            float k = Mathf.Clamp01((eye.y - floor) / Mathf.Max(eye.y - place.y + radius, 0.01f));
            place = eye + (place - eye) * k;
            size *= k;
        }

        float thin = 1f / Mathf.Sqrt(_ballStretch);
        ball.position = place;
        ball.rotation = _ballWay.sqrMagnitude > 0.5f
            ? Quaternion.Slerp(_ballTurn, Quaternion.LookRotation(_ballWay), Mathf.Clamp01(Mathf.Abs(_ballStretch - 1f) * 4f)) : _ballTurn;
        ball.localScale = Vector3.Scale(_ballScale, new Vector3(thin, thin, _ballStretch)) * size;
    }

    // Ends the picture that runs, whatever it is, at any moment. Safe to call twice.
    private void EndPicture()
    {
        Picture picture = _picture;
        _picture = Picture.None;
        GiveBall();
        PictureLightsOff();
        if (_portal != null)
        {
            _portal.Scripted = false;
            // the ball is out (or the throw was cut): the hatch shuts by itself, the player is free
            if (picture == Picture.Throw && _portal.Shut()) _turnLeft = _portal.SealTime;
        }
        if (_skyObject != null) _skyObject.SetActive(false);
        _sky = null;
        if (_track != null && _track.Wave != null) _track.Wave.SetActive(false);
        if (picture == Picture.Arrive)
        {
            ShowShotLights(false);
            ShotCameraOff();
        }
    }

    private static void PictureLightsOff()
    {
        Shader.SetGlobalVector(WaveId, Vector4.zero);
        Shader.SetGlobalVector(RingsId, Vector4.zero);
        Shader.SetGlobalFloat(BorderId, 0f);
    }

    private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

    // The camera of the game turns softly to the hatch. The first touch of the player ends it.
    // (Its horizontal axis is a turn to add, it goes back to 0 at each frame: Lazy Follow.)
    private void TurnToHatch(float dt)
    {
        _turnLeft -= dt;
        bool touched = Player.MoveAction.action.ReadValue<Vector2>().sqrMagnitude > 0.01f
            || Player.JumpAction.action.IsPressed() || (_look != null && _look.ReadValue<Vector2>().sqrMagnitude > 0.01f);
        if (touched || _portal == null || _picture != Picture.None || State != RaceState.Off
            || !Player.PlayerCamera.TryGetComponent(out CinemachineOrbitalFollow orbit))
        {
            _turnLeft = 0f;
            return;
        }

        CameraState view = Player.PlayerCamera.State;
        Vector3 ahead = Vector3.ProjectOnPlane(view.GetFinalOrientation() * Vector3.forward, Vector3.up);
        Vector3 hatch = Vector3.ProjectOnPlane(_portal.transform.position - view.GetFinalPosition(), Vector3.up);
        orbit.HorizontalAxis.Value += Vector3.SignedAngle(ahead, hatch, Vector3.up) * (1f - Mathf.Exp(-SealTurn * dt));
    }

    // ------------------------------------------------------------------
    // SUCKED IN (after SEAL or BREACH)
    // ------------------------------------------------------------------
    private void BeginSuck()
    {
        State = RaceState.Suck;
        _picture = Picture.Suck;
        _breach = _portal.Sealed;
        _pictureTime = _breach ? -_portal.BreachTime : 0f;   // below 0: the hatch is torn open, the rest waits
        _soft = !GameSettings.Flashes;
        _respawn = RespawnManager.Instance;
        _respawn.RestartOverride = OnRestart;   // the Restart button must not bring the ball back in the middle of it
        _tookRestart = true;

        TakeBall();
        _pictureFrom = Player.BallCenterPosition;
        _ballFloor = _portal.transform.position.y;
        _portal.Scripted = true;
        _portal.Hole.Flash = _soft ? 0f : CloseFlash;
        Sfx.Play(_breach ? SfxType.RaceBreach : SfxType.RaceSuck);

        if (!TakeCamera()) return;
        Vector3 middle = _portal.transform.position;
        Vector3 side = Vector3.ProjectOnPlane(_shotFrom - middle, Vector3.up);
        side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back;
        _shotAt = middle + side * SuckCamera.x + Vector3.up * SuckCamera.y;
        _shotAtTurn = Quaternion.LookRotation(middle - _shotAt, Vector3.up);
    }

    private void TickSuck(float dt)
    {
        _pictureTime += dt;
        float t = _pictureTime;
        float drop = SuckPull + SuckSpin, end = drop + SuckClose;
        if (_breach)
        {
            _portal.Tear(1f + t / _portal.BreachTime);
            if (t >= 0f)
            {
                _breach = false;
                Sfx.Play(SfxType.RaceSuck);
            }
        }
        HubRaceHole hole = _portal.Hole;
        Vector3 middle = _portal.transform.position;

        Vector3 out0 = Vector3.ProjectOnPlane(_pictureFrom - middle, Vector3.up);
        float from = out0.magnitude, edge = _portal.NearSize;
        out0 = from > 0.05f ? out0 / from : Vector3.back;

        // the hole: its edge reaches for the ball, lets go, then it closes
        float reach = Smooth(t / SuckPull) * (1f - Smooth((t - SuckPull) / (SuckSpin * 0.5f)));
        hole.PullToward = out0;
        hole.Pull = SuckEdge * reach;
        hole.Near = 1f;
        hole.Radius = Mathf.Lerp(hole.Radius, edge, 1f - Mathf.Exp(-12f * dt));
        hole.Open = 1f - Mathf.Clamp01((t - drop) / SuckClose);
        float fast = Mathf.Clamp01(t / drop);
        hole.Turn(Mathf.Lerp(_portal.Spin.y, _portal.Spin.y * 5f, fast * fast) * dt, Mathf.Lerp(_portal.Flow.y, _portal.Flow.y * 3f, fast) * dt);

        // the ball: to the edge, around and down, then in
        float rest = Player.BallCenterPosition.y - middle.y;
        float around = Mathf.Clamp01((t - SuckPull) / SuckSpin), fall = Mathf.Clamp01((t - drop) / SuckDrop);
        float turned = SuckTurns * 360f * around * Mathf.Lerp(0.35f, 1f, around);
        float radius = t < SuckPull ? Mathf.Lerp(from, edge, Smooth(t / SuckPull)) : Mathf.Lerp(edge, edge * 0.3f, around) * (1f - fall);
        float height = Mathf.Lerp(rest, -1.4f, around * around) - 4f * fall * fall;
        float size = Mathf.Lerp(1f, 0.55f, around) * (1f - fall);
        float stretch = 1f + 0.25f * Smooth(t / SuckPull) + 0.9f * around + 0.8f * fall;
        MoveBall(middle + Quaternion.AngleAxis(turned, Vector3.up) * out0 * radius + Vector3.up * height, size, stretch);
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f - Smooth(around);

        if (_shotCameraOn)
        {
            float k = Smooth(t / drop);
            ShotCamera.transform.SetPositionAndRotation(Vector3.Lerp(_shotFrom, _shotAt, k), Quaternion.Slerp(_shotFromTurn, _shotAtTurn, k));
        }

        // the dark is complete just when the line is gone
        if (_dip == Dip.None && _dipTime < 0f && t >= end - (_voidFade != null ? DipIn : 0f)) StartDip(Dip.Enter);
    }

    // ------------------------------------------------------------------
    // THE ARRIVAL. The character already stands on the start, the ball is only drawn.
    // ------------------------------------------------------------------
    private void BeginArrive()
    {
        EndPicture();   // the one of the suck-in
        State = RaceState.Arrive;
        _picture = Picture.Arrive;
        _pictureTime = 0f;
        _pictureSpeed = s_arrived.Add(_data.Id) ? 1f : 1f / Mathf.Max(ArriveAgain, 0.1f);
        _soft = !GameSettings.Flashes;
        _landed = false;
        _landWait = 0f;

        TakeBall();
        if (_ballTaken) _visuals.FadeComeBack(true);   // the skin it has in the race
        _ballFloor = _data.StartPoint.y - 10f;
        _ballPlace = SkyPlace;
        MoveBall(SkyPlace, 0f, 1f);
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 0f;

        _skyObject = _track.SkyHole;
        if (_skyObject != null)
        {
            _skyObject.transform.position = SkyPlace;
            _skyObject.SetActive(true);
            _sky = new HubRaceHole(_skyObject.GetComponent<Renderer>()) { Open = 0f, Radius = SkyHoleSize, Near = 1f };
        }
        if (_track.Wave != null) _track.Wave.SetActive(true);
        ShowShotLights(false);
        if (_track.Column != null) _track.Column.SetActive(true);
        Shader.SetGlobalVector(WaveId, new Vector4(-10f, 0f, 0f, 1f));   // the trail waits for the wave

        if (TakeCamera())
        {
            Quaternion ahead = StartFacing();
            ReadBackView(ahead * Vector3.forward);
            _shotAt = _data.StartPoint + ahead * ArriveCamera;
            AimArrive(0f);
        }
        Sfx.Play(SfxType.RaceEnter);
    }

    private Vector3 SkyPlace => _data.StartPoint + Vector3.up * _data.DropHeight;

    private void TickArrive(float dt)
    {
        _pictureTime += dt * _pictureSpeed;
        float t = _pictureTime;
        float land = ArriveOpen + ArriveFall, end = land + ArriveLook + ArriveBack;

        // the sky opens, and closes behind the ball
        float fall = Mathf.Clamp01((t - ArriveOpen) / ArriveFall);
        if (_sky != null)
        {
            _sky.Open = t < land ? Smooth(t / ArriveOpen) : 1f - Mathf.Clamp01((t - land) / 0.35f);
            _sky.Turn(160f * dt * _pictureSpeed, 2f * dt * _pictureSpeed);
        }

        // the ball: a streak that gets faster
        Vector3 stand = Player.BallCenterPosition;
        if (!_landed)
        {
            Vector3 place = Vector3.Lerp(SkyPlace, stand, fall * fall);
            MoveBall(place, t < ArriveOpen * 0.9f ? 0f : Mathf.Lerp(0.8f, 1f, fall), 1f + 5f * Mathf.Sqrt(fall) * (1f - fall * fall * fall * fall));
        }
        else
        {
            // flat for a moment, then round
            float squash = 1f - Mathf.Clamp01((t - land) / 0.22f);
            _ballWay = Vector3.up;
            _ballPlace = stand + Vector3.down * (0.16f * squash);
            _ballStretch = 1f - 0.35f * squash;
            _ballSize = 1f;
        }

        // the start calls it: rings that close, and a beam
        float call = Smooth(t / land) * (_landed ? 1f - Mathf.Clamp01((t - land) / 0.15f) : 1f);
        Shader.SetGlobalVector(RingsId, new Vector4(t * t * 1.6f, call * 0.9f, 13f, 0f));
        Shader.SetGlobalVector(ShotId, new Vector4(0f, call * 0.7f, 0f, 0f));

        if (!_landed && t >= land)
        {
            _landed = true;
            Sfx.Play(SfxType.RaceLand);
        }

        // the wave, the trail behind it, then the borders
        float wave = Mathf.Clamp01((t - land) / WaveTime), last = Smooth((end - t) / 0.4f);
        float radius = 76f * wave * (1.6f - 0.6f * wave);
        float front = _landed ? WaveLight * (1f - Smooth((wave - 0.75f) / 0.25f)) * (_soft ? 0.33f : 1f) : 0f;
        Shader.SetGlobalVector(WaveId, new Vector4(_landed ? radius : -10f, front, WaveTrail * last, 1f));
        float border = Mathf.Clamp01((t - land - WaveTime * 0.45f) / Mathf.Max(end - land - WaveTime * 0.45f, 0.1f));
        Shader.SetGlobalFloat(BorderId, WaveBorder * Mathf.Sin(border * Mathf.PI));

        HubLightDirector director = HubLightDirector.Instance;
        if (director != null)
        {
            director.HaloScale = _landed ? Smooth((t - land) / 0.25f) : 0f;
            for (int i = 1; i < FloorLights; i++) director.SetRaceLight(i, Middle, 1f, 0f);
            director.SetRaceLight(0, Middle, 14f + radius, _landed ? 0.9f * (1f - wave) * (_soft ? 0.4f : 1f) : 0.35f * call);
        }

        AimArrive(t);
        if (t < end) return;

        // the end. The character has been standing here all the time.
        if (Player.CurrentState != CharacterState.Dead && _motor.GroundingStatus.IsStableOnGround)
        {
            CutCamera(StartFacing() * Vector3.forward);
            EndPicture();
            State = RaceState.Ready;
            Hud.ShowRun(true);
            ControlsOn();
        }
        else if ((_landWait += dt) > LandTimeout) Retry();
    }

    // low on the ground, looking up at the hole, then down with the ball, then behind it
    private void AimArrive(float t)
    {
        if (!_shotCameraOn) return;
        float land = ArriveOpen + ArriveFall;
        Vector3 flat = Vector3.ProjectOnPlane(_data.StartPoint - _shotAt, Vector3.up);
        float away = Mathf.Max(flat.magnitude, 0.5f);

        float High(float y) => Mathf.Atan2(y - _shotAt.y, away) * Mathf.Rad2Deg;
        float top = High(SkyPlace.y), low = High(_data.StartPoint.y + 1f), ball = High(_ballPlace.y);

        // it starts to come down a little before the ball and stops a little after it: never a hard turn, and the ball stays in the picture
        float own = Mathf.Lerp(top, low, Smooth((t - ArriveOpen * 0.8f) / (ArriveFall + 0.25f)));
        float pitch = t < ArriveOpen * 0.8f ? top : Mathf.Clamp(own, ball - 20f, ball + 20f);
        Quaternion turn = Quaternion.LookRotation(flat) * Quaternion.Euler(-pitch, 0f, 0f);

        float back = Smooth((t - land - ArriveLook) / ArriveBack);
        ShotCamera.transform.SetPositionAndRotation(Vector3.Lerp(_shotAt, _shotBackPlace, back), Quaternion.Slerp(turn, _shotBackTurn, back));
    }

    // ------------------------------------------------------------------
    // LEAVE: back in the hub, the hole opens again and throws the ball out beside it. The character already stands there.
    // ------------------------------------------------------------------
    private void BeginThrow(HubRacePortal portal)
    {
        if (portal == null || portal.Hole == null || _visuals == null) return;
        ControlsOff();
        TakeBall();
        _picture = Picture.Throw;
        _pictureTime = 0f;
        _pictureFrom = portal.transform.position + Vector3.down * 0.6f;
        _ballFloor = portal.transform.position.y;
        portal.Scripted = true;
        portal.Hole.Open = portal.Hole.Pull = portal.Hole.Flash = 0f;
        portal.Tear(1f);
        MoveBall(_pictureFrom, 0f, 1f);
    }

    private void TickThrow(float dt)
    {
        _pictureTime += dt;
        float t = Mathf.Clamp01(_pictureTime / ThrowTime);
        HubRaceHole hole = _portal.Hole;
        hole.Radius = _portal.NearSize;
        hole.Near = 1f - t;
        hole.Open = Smooth(t / 0.4f);
        hole.Turn(_portal.Spin.y * dt, _portal.Flow.y * dt);

        float k = Mathf.Clamp01((t - 0.15f) / 0.85f);
        Vector3 place = Vector3.Lerp(_pictureFrom, Player.BallCenterPosition, k) + Vector3.up * (ThrowHeight * 4f * k * (1f - k));
        MoveBall(place, Smooth(k / 0.3f), 1f + 0.35f * Mathf.Sin(k * Mathf.PI));
        if (t < 1f) return;

        EndPicture();
        ControlsOn();
    }

    // ------------------------------------------------------------------
    // THE LOOK: a darker hub, the lights on the ground, the path
    // ------------------------------------------------------------------
    private void LookOn()
    {
        _lookOn = true;
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.SetRace(true, _track.Root.transform.Find("Blocks"));
        _glows = FindObjectsByType<HubSocketGlow>(FindObjectsSortMode.None);   // every world
        foreach (HubSocketGlow glow in _glows) glow.InRace = true;

        _extras = _track.Root.GetComponentsInChildren<IResettable>(true);
        _looks = new Renderer[_track.Atoms.Length];
        for (int i = 0; i < _looks.Length; i++) _looks[i] = _track.Atoms[i].GetComponent<Renderer>();
        for (int i = 0; i < FloorLights; i++)
        {
            _lightAtom[i] = -1;
            _lightPower[i] = 0f;
        }
        for (int i = 0; i < PathSize; i++) _pathLight[i] = _miniLight[i] = -1f;   // all of them are sent on the first frame
        _nextLights = 0f;
        _guideShut = _guideRun = 0f;
    }

    private void LookOff()
    {
        if (!_lookOn) return;
        _lookOn = false;
        GuideOff();
        foreach (HubSocketGlow glow in _glows)
            if (glow != null) glow.InRace = false;
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.SetRace(false);
        Shader.SetGlobalVector(ShotId, Vector4.zero);
    }

    // THE GUIDE. It follows the trail forward from the LAST atom taken, over the atoms already taken, and from the last atom of the trail to the first:
    //   - to the next missing atom: the line and the arrows are bright
    //   - from there to the last missing one: faint
    //   - what is left leads to nothing: out
    // The next 3 missing atoms are bright, the others are faint.
    private void AimPath()
    {
        for (int i = 0; i < PathSize; i++) _pathTarget[i] = _miniTarget[i] = 0f;
        for (int i = 0; i < _next.Length; i++) _next[i] = -1;

        int count = _taken.Length, left = count - Taken, found = 0;
        for (int step = 1; step <= count && left > 0; step++)
        {
            int i = (_lastTaken + step) % count;
            float light = found == 0 ? 1f : OtherLight;
            if (i == 0 && _lastTaken >= 0) _pathTarget[count] = light;   // around the end: the part back to the start, then the first one
            _pathTarget[i] = light;
            if (_taken[i]) continue;

            _miniTarget[i] = found < _next.Length ? NextLight[found] : OtherLight;
            if (found < _next.Length) _next[found] = i;
            found++;
            left--;
        }
    }

    private void UpdateLook(float dt)
    {
        if (Time.timeScale > 0f || State == RaceState.Shot) _clock = Mathf.Repeat(_clock + dt, 600f);
        Shader.SetGlobalVector(ClockId, new Vector4(_clock, GameSettings.Flashes ? 0f : 1f, 0f, 0f));
        Shader.SetGlobalVector(BallId, Player.BallCenterPosition);
        UpdatePath(dt);
        UpdateGuide(dt);
        UpdateMinis(dt);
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
        }
        if (changed) Shader.SetGlobalFloatArray(PathId, _pathLight);
    }

    // The guide is short (around the ball, and in front of the next charge), and it goes from yellow to red with the clock.
    private void UpdateGuide(float dt)
    {
        float hurry = Mathf.InverseLerp(GuideHurry.x, GuideHurry.y, TimeLeft);   // 0 = calm, 1 = red

        // the wave of the arrival shows the whole trail once, then it closes on the ball
        _guideShut = State == RaceState.Arrive ? 0f : Mathf.MoveTowards(_guideShut, 1f, dt / 0.8f);
        const float whole = 160f;
        float length = Mathf.Max(Mathf.Lerp(GuideLength, GuideLengthLate, hurry), 1f);
        length = GuideLength <= 0f ? 10000f : whole * Mathf.Pow(length / whole, _guideShut);

        if (State == RaceState.Running) _guideRun += GuideLateSpeed * hurry * dt;

        float light = 1f + 0.4f * hurry;
        if (State == RaceState.Running && TimeLeft < 10f && GameSettings.Flashes)
            light += GuideBeat * Mathf.Exp(-5f * (1f - Mathf.Repeat(TimeLeft, 1f)));   // a new second = a new beat, then it fades

        Vector3 next = _next[0] >= 0 ? _data.AtomPosition(_next[0]) : Player.BallCenterPosition;
        Color color = Color.Lerp(GuideCalm, GuideLate, hurry);
        Shader.SetGlobalVector(GuideId, new Vector4(length, _guideRun, light, 1f));
        Shader.SetGlobalVector(GuideNextId, next);
        Shader.SetGlobalVector(GuideColorId, new Vector4(color.r, color.g, color.b, 1f));
    }

    private static void GuideOff()
    {
        Shader.SetGlobalVector(GuideId, Vector4.zero);
    }

    private void UpdateMinis(float dt)
    {
        for (int i = 0; i < _looks.Length; i++)
        {
            if (_miniLight[i] == _miniTarget[i] || _looks[i] == null) continue;
            _miniLight[i] = _miniLight[i] < 0f ? _miniTarget[i] : Mathf.MoveTowards(_miniLight[i], _miniTarget[i], dt / PathFade);

            _block.SetFloat(LightId, _miniLight[i]);
            _block.SetFloat(LightOneId, _miniLight[i]);
            _looks[i].SetPropertyBlock(_block);
        }
    }

    // the 8 lights go to the next 3 atoms and to the closest missing ones. A light never jumps: it fades out on one atom, then comes up on another.
    private void UpdateFloorLights(float dt)
    {
        HubLightDirector director = HubLightDirector.Instance;
        if (director == null) return;

        if (State == RaceState.Arrive) return;   // dark: only the light of the wave (see TickArrive)

        bool sparkThere = State == RaceState.Shot || State == RaceState.SparkReady || State == RaceState.Won;
        if (sparkThere)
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
            _lightPower[i] = Mathf.MoveTowards(_lightPower[i], keep ? PowerOn(atom) : 0f, step);

            if (_lightPower[i] <= 0f && !keep && !sparkThere)
            {
                _lightAtom[i] = atom = FreeAtom();
                _lightKeep[i] = atom >= 0;
            }
            Vector3 place = atom >= 0 ? _data.AtomPosition(atom) : Middle;
            director.SetRaceLight(i, place, AtomLightRadius, _lightPower[i]);
        }

        // the big spark has the first light for itself, once the old ones are out
        if (sparkThere && _grown > 0f) director.SetRaceLight(0, Middle, SparkLightRadius, AtomLight * _grown);
    }

    private float PowerOn(int atom) => NextRank(atom) >= 0 ? AtomLight : AtomLight * OtherAtomLight;

    // 0, 1 or 2 for the next 3 atoms, -1 for the others
    private int NextRank(int atom)
    {
        for (int i = 0; i < _next.Length; i++)
            if (_next[i] == atom) return i;
        return -1;
    }

    // fills _closest with the next 3 atoms, then the closest missing ones, and says which lights are still on one of them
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
            int next = NextRank(i);
            float distance = next >= 0 ? next - 3f : (_data.AtomPosition(i) - ball).sqrMagnitude;   // the next 3 always have theirs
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
