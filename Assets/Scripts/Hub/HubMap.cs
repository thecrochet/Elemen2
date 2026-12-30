using System;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// HubMap: ONE in the hub. The map of the travel rings: the hub drawn like a chip, seen from above, far below the real one.
//
//   MODEL     the chips, the blocks, the bridges: a mesh made from HubLayout.asset by Elemento > Hub > Build Travel Map
//   NETWORK   the rings, their traces, the contacts of the CPU: a mesh made here each time the map opens, from the HubRing objects of the scene.
//             A new ring appears by itself, with its trace, on the contact that is on its side.
//
// THE TRIP, when a ball jumps into a lit ring (HubRing calls Open):
//   1) IN       arcs pull the ball to the middle of the ring, it comes apart, the light fills the picture
//   2) CHOOSE   the map. Stick, d-pad, arrows or WASD: the frame jumps to a ring. A / Enter / Space: go. B / Esc: back out of the same ring.
//               Only one other lit ring: no choice, it goes at once
//   3) CURRENT  a flash runs along the traces, through the CPU
//   4) OUT      the other ring throws the ball, its skin comes back during the fall
//
// The game is not frozen: the pause freezes the map too, and goes back to it. The ball has no controls and touches nothing.
// Whatever interrupts it: the ball ends on the floor in front of a ring, and the camera, the controls and the menu are given back.
//
// While it is open its own flat camera draws, and the camera of the game is off: the hub costs nothing then.
// Sizes are in units of the hub. The map itself is ten times smaller (MapScale).
// Made by Elemento > Hub > Build Travel Map.
[DefaultExecutionOrder(60)]   // after RespawnManager and HubVoidFade, before HubRing
[DisallowMultipleComponent]
public class HubMap : MonoBehaviour
{
    public const float MapScale = 0.1f;

    [Serializable]
    public class Contact
    {
        public string Name;
        [Tooltip("On the CPU, from its middle (x, z).")]
        public Vector2 Place;
        [Tooltip("The way its trace leaves the CPU: (1, 0), (-1, 0), (0, 1) or (0, -1).")]
        public Vector2 Way = Vector2.right;
    }

    public static HubMap Instance { get; private set; }

    [Header("Parts (in the prefab)")]
    public Camera View;
    public Renderer Model;
    public MeshFilter Network;
    [Tooltip("Full screen image: the light that fills the picture.")]
    public Image Light;
    [Tooltip("The two keys at the bottom.")]
    public TMP_Text Keys;
    [Tooltip("The arcs that pull the ball to the middle of the ring.")]
    public HubArc[] Arcs = new HubArc[0];
    [Tooltip("The sparks of the current. Nothing the rest of the time.")]
    public ParticleSystem Sparks;

    [Header("Times (seconds)")]
    [Min(0.05f)] public float InTime = 0.35f;
    [Tooltip("The same for every distance.")]
    [Min(0.05f)] public float CurrentTime = 0.5f;
    [Tooltip("The skin of the ball is whole again after this.")]
    [Min(0.05f)] public float OutTime = 0.4f;
    [Tooltip("The controls come back this long after the throw.")]
    [Min(0f)] public float ControlBack = 0.35f;
    [Tooltip("The light goes away in this time, on the map and at the way out.")]
    [Min(0f)] public float LightFade = 0.18f;

    [Header("Choosing")]
    [Tooltip("A ring counts as being in a direction up to this angle (degrees).")]
    [Range(20f, 85f)] public float ChoiceAngle = 80f;
    [Min(0.05f)] public float HoldDelay = 0.35f;
    [Min(0.05f)] public float HoldRepeat = 0.2f;

    [Header("Light and electricity")]
    public Color LightColor = new Color(1f, 0.93f, 0.7f, 1f);
    [Tooltip("Used instead when Flashes is OFF in the Options: a soft dip to dark.")]
    public Color CalmColor = new Color(0.004f, 0.005f, 0.012f, 1f);
    [Tooltip("Bright edge of the ball while it comes apart. 0 when Flashes is OFF.")]
    [Range(0f, 3f)] public float BallEdge = 2f;
    [Tooltip("Length of the tail of the current, compared to the whole way.")]
    [Range(0.02f, 1f)] public float CurrentTail = 0.22f;
    [Tooltip("How far the current jumps aside from its trace (units).")]
    [Min(0f)] public float CurrentJag = 4f;
    [Min(1f)] public float HeadSize = 26f;
    [Min(0)] public int SparksPerTrip = 90;

    [Header("The CPU")]
    [Tooltip("One contact per road. They only exist on the map. A ring takes the one that is most on its side.")]
    public Contact[] Contacts =
    {
        new Contact { Name = "Fire", Place = new Vector2(-20f, 17f), Way = Vector2.left },
        new Contact { Name = "Earth", Place = new Vector2(20f, 17f), Way = Vector2.right },
        new Contact { Name = "Air", Place = new Vector2(-20f, -17f), Way = Vector2.left },
        new Contact { Name = "Water", Place = new Vector2(20f, -17f), Way = Vector2.right },
        new Contact { Name = "Shop", Place = new Vector2(0f, -24f), Way = Vector2.down },
    };
    [Tooltip("The Id of the HubLock of each world, in the order of the shader: a world is dark until its lock is revealed.")]
    public string[] WorldLocks = { "Fire", "Earth", "Air", "Water" };

    [Header("Framing")]
    [Tooltip("Height of the hub shown on the screen (units).")]
    [Min(10f)] public float ViewHeight = 384f;
    [Tooltip("The middle of the picture (x, z). Lower than 0 leaves room for the keys at the bottom.")]
    public Vector2 ViewMiddle = new Vector2(0f, -6f);
    [Tooltip("On a narrow screen the map gets smaller, so this width is always seen (units).")]
    [Min(10f)] public float ViewWidth = 370f;

    [Header("Network sizes (units)")]
    [Min(0.1f)] public float RingRadius = 5.4f;
    [Min(0.1f)] public float LobbyRadius = 7f;
    [Min(0.1f)] public float ContactRadius = 5.2f;
    [Tooltip("Half of the thickness of the circles.")]
    [Min(0.05f)] public float CircleWidth = 1.5f;
    [Tooltip("Half of the thickness of the traces.")]
    [Min(0.05f)] public float TraceWidth = 1.3f;
    [Tooltip("Length of a trace before its first bend.")]
    [Min(0f)] public float FirstPart = 13f;
    [Tooltip("How round the bends are.")]
    [Min(0f)] public float Bend = 12f;
    [Tooltip("A ring that is less than this beside the line of its contact is drawn on that line, so its trace is straight (the shop).")]
    [Min(0f)] public float StraightBelow = 10f;
    [Tooltip("Room around the lines for their soft light.")]
    [Min(0f)] public float Glow = 7f;
    [Tooltip("From the middle of the frame to its side.")]
    [Min(1f)] public float FrameSize = 15f;
    [Tooltip("Size of the ball that waits on its ring.")]
    [Min(1f)] public float BallSize = 11f;
    [Tooltip("Color of the ball that waits on its ring.")]
    public Color BallColor = new Color(0.65f, 0.3f, 1f);

    // a ring on the map, with the way from its middle to the middle of the CPU
    private class Road
    {
        public HubRing Ring;
        public Vector2 Place;       // on the map, in map units
        public int Contact = -1;    // -1 = the lobby: it is in the middle
        public float Length;        // from the ring to the middle of the CPU (0 = the lobby)
        public readonly List<Vector2> Points = new List<Vector2>(32);   // the same way, for the head of the current
    }

    private readonly List<Road> _roads = new List<Road>();
    private readonly List<Vector2> _way = new List<Vector2>(64);
    private readonly Ink _ink = new Ink();
    private Mesh _mesh;
    private MaterialPropertyBlock _block;
    private Renderer _network;
    private HubLock[] _locks;

    private Camera _gameCamera;
    private bool _gameCameraWasOn;

    private enum Beat { None, In, Choose, Current, Out }
    private Beat _beat;
    private float _time;             // in this beat
    private HubRing _from, _to;
    private HubRing _landing;        // where the ball goes if something ends the trip now
    private Vector3 _pulledFrom;
    private float _lightLeft;
    private float _sparksLeft;
    private bool _only;
    private bool _released;          // the buttons that choose were let go once
    private Vector2 _heldDirection;
    private float _nextRepeat;

    private CC_ELEMENTO _player;
    private BallVisuals _visuals;
    private CabinetMenu _menu;
    private GameObject _chips;       // the chip counter: no text on the map but the two keys
    private bool _chipsWereOn;
    private bool _menuOff, _tookRestart;
    private Func<bool> _ignoreRestart;   // made once
    private InputActionReference[] _actions;
    private bool[] _actionWasOn;
    private bool _controlsOff;
    private static bool s_quitting;

    private static readonly int WorldsId = Shader.PropertyToID("_Worlds");
    private static readonly int RouteId = Shader.PropertyToID("_Route");
    private static readonly int FlowId = Shader.PropertyToID("_Flow");
    private static readonly int FrameId = Shader.PropertyToID("_Frame");
    private static readonly int BallId = Shader.PropertyToID("_Ball");
    private static readonly int BallColorId = Shader.PropertyToID("_BallColor");
    private static readonly int HeadId = Shader.PropertyToID("_Head");
    private static readonly int CalmId = Shader.PropertyToID("_Calm");

    public bool IsDrawn { get; private set; }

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
        if (View == null || Model == null || Network == null)
        {
            Debug.LogWarning("HubMap: a part is missing (View, Model or Network). Run Elemento > Hub > Build Travel Map.", this);
            enabled = false;
            return;
        }

        _network = Network.GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
        _mesh = new Mesh { name = "HubMap_Network" };
        _mesh.MarkDynamic();
        Network.sharedMesh = _mesh;

        HubLock[] all = FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _locks = new HubLock[WorldLocks.Length];
        for (int i = 0; i < _locks.Length; i++)
            foreach (HubLock hubLock in all)
                if (hubLock.Id == WorldLocks[i]) _locks[i] = hubLock;

        _ignoreRestart = () => true;   // the Restart button does nothing during a trip
        _menu = FindFirstObjectByType<CabinetMenu>(FindObjectsInactive.Include);
        HubStarCounter counter = FindFirstObjectByType<HubStarCounter>();
        if (counter != null) _chips = counter.gameObject;
        _player = FindFirstObjectByType<CC_ELEMENTO>();
        if (_player != null)
        {
            _visuals = _player.GetComponent<BallVisuals>();
            _actions = new[] { _player.MoveAction, _player.JumpAction, _player.DashAction, _player.GroundPoundAction,
                               _player.RunAction, _player.GravityFlipAction, _player.GlideAction };
            _actionWasOn = new bool[_actions.Length];
        }

        if (Keys != null) Keys.enabled = false;
        ShowLight(0f);
        Hide();
    }

    private void OnEnable()
    {
        if (View != null) Instance = this;
    }

    private void OnDisable()
    {
        Cancel();
        Hide();
        if (Instance == this) Instance = null;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    // ------------------------------------------------------------------
    // THE TRIP
    // ------------------------------------------------------------------
    public bool IsOpen => _beat != Beat.None;

    // A ring has caught the ball. false = not now, or nowhere to go: the ball simply goes through
    public bool Open(HubRing ring)
    {
        if (IsOpen || !isActiveAndEnabled || _player == null || _visuals == null || Busy()) return false;
        if (_player.IsGravityFlipped || _player.CurrentState == CharacterState.Dead || First(ring) == null) return false;

        _from = ring;
        _to = null;
        _landing = ring;
        _beat = Beat.In;
        _time = 0f;
        _pulledFrom = _player.BallCenterPosition;

        try
        {
            ControlsOff();
            if (_menu != null && _menu.enabled)
            {
                _menu.enabled = false;   // Esc belongs to the map
                _menuOff = true;
            }
            if (RespawnManager.Instance != null)
            {
                RespawnManager.Instance.RestartOverride = _ignoreRestart;
                _tookRestart = true;
            }

            _visuals.BeginFade(false, GameSettings.Flashes ? BallEdge : 0f);
            _player.Die(true);   // only to hold it still, as in HubVoidFade: no sound, no burst, and RespawnManager does not know
            _player.BeginScriptedExit();
            ring.TakeIn();
            for (int i = 0; i < Arcs.Length; i++)
                if (Arcs[i] != null) Arcs[i].Strike(Rim(ring, i), _pulledFrom, InTime);
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Cancel();
        }
        return true;
    }

    private static bool Busy()
    {
        return (HubVoidFade.Instance != null && HubVoidFade.Instance.IsRunning)
            || (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying)
            || (LevelSelectTerminal.Instance != null && LevelSelectTerminal.Instance.IsOpen)
            || TitleScreen.Current != null;
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Time.timeScale == 0f)
        {
            _released = false;   // the press that closes the menu must not choose too
            return;
        }

        try
        {
            // back from an auto-pause: the menu is off again
            if (_menuOff && _menu != null && _menu.enabled && !_menu.IsPaused) _menu.enabled = false;

            _time += Time.deltaTime;
            if (_beat == Beat.In) UpdateIn();
            else if (_beat == Beat.Choose) UpdateChoose();
            else if (_beat == Beat.Current) UpdateCurrent();
            else UpdateOut();
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            Cancel();
        }
    }

    // 1. IN: arcs pull the ball to the middle, it comes apart, the light fills the picture
    private void UpdateIn()
    {
        float t = Mathf.Clamp01(_time / InTime);
        _player.MoveBallCenterTo(Vector3.Lerp(_pulledFrom, _from.Middle, 1f - (1f - t) * (1f - t)));
        SetFade(Mathf.InverseLerp(0.25f, 0.9f, t));
        for (int i = 0; i < Arcs.Length; i++)
            if (Arcs[i] != null) Arcs[i].Move(Rim(_from, i), _player.BallCenterPosition);
        ShowLight(Mathf.InverseLerp(0.5f, 1f, t));
        if (t < 1f) return;

        _to = Likely();
        Show(_from, _to);
        _released = false;
        _heldDirection = Vector2.zero;
        _lightLeft = 1f;
        _only = OnlyOne();
        if (_only) StartCurrent();
        else
        {
            _beat = Beat.Choose;
            _time = 0f;
            if (Keys != null) Keys.enabled = true;
        }
    }

    // 2. MAP: the ball waits on its ring
    private void UpdateChoose()
    {
        FadeLight();
        _player.MoveBallCenterTo(_from.Middle);

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        // every button that chooses must be let go once: the jump into the ring does not count
        if (!_released)
        {
            _released = !AnyHeld(keys, pad);
            if (!_released) return;
        }

        if ((keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
        {
            Sfx.Play(SfxType.MenuBack);
            _to = _from;
            StartOut();
            return;
        }

        if ((keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
            || (pad != null && pad.buttonSouth.wasPressedThisFrame))
        {
            Sfx.Play(SfxType.MenuConfirm);
            StartCurrent();
            return;
        }

        Vector2 direction = Direction(keys, pad);
        if (direction.sqrMagnitude < 0.25f)
        {
            _heldDirection = Vector2.zero;
            return;
        }

        // a press moves at once, holding repeats after a short wait
        direction.Normalize();
        bool newPress = Vector2.Dot(direction, _heldDirection) < 0.8f;
        if (!newPress && Time.time < _nextRepeat) return;
        _heldDirection = direction;
        _nextRepeat = Time.time + (newPress ? HoldDelay : HoldRepeat);

        HubRing next = Toward(_from, _to, direction);
        if (next == null) return;
        _to = next;
        Choose(_from, _to);
        Sfx.Play(SfxType.MenuMove);
    }

    private static bool AnyHeld(Keyboard keys, Gamepad pad)
    {
        return (keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed || keys.spaceKey.isPressed || keys.escapeKey.isPressed))
            || (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed));
    }

    private static Vector2 Direction(Keyboard keys, Gamepad pad)
    {
        Vector2 way = Vector2.zero;
        if (pad != null)
        {
            way = pad.dpad.ReadValue();
            if (way.sqrMagnitude < 0.25f) way = pad.leftStick.ReadValue();
        }
        if (keys == null || way.sqrMagnitude >= 0.25f) return way;

        way = Vector2.zero;
        if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) way.x -= 1f;
        if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) way.x += 1f;
        if (keys.downArrowKey.isPressed || keys.sKey.isPressed) way.y -= 1f;
        if (keys.upArrowKey.isPressed || keys.wKey.isPressed) way.y += 1f;
        return way;
    }

    // 3. CURRENT: a flash along the traces, always in the same time
    private void StartCurrent()
    {
        _beat = Beat.Current;
        _time = 0f;
        _sparksLeft = 0f;
        _landing = _to;
        _from.Remember();
        if (Keys != null) Keys.enabled = false;
        _block.SetVector(BallId, Vector4.zero);
        _block.SetVector(FrameId, Vector4.zero);
    }

    private void UpdateCurrent()
    {
        float t = Mathf.Clamp01(_time / CurrentTime);
        _player.MoveBallCenterTo(_from.Middle);

        // it gets there a little before the end, then its light fills the picture
        Road from = Find(_from), to = Find(_to);
        float length = from.Length + to.Length, head = length * Mathf.Clamp01(t / 0.85f);
        Vector2 at = PointAt(from, to, head);
        bool flashes = GameSettings.Flashes;
        _block.SetVector(FlowId, new Vector4(head, Mathf.Max(length * CurrentTail, 0.1f), 1f, flashes ? CurrentJag * MapScale : 0f));
        _block.SetVector(HeadId, new Vector4(at.x, at.y, HeadSize * MapScale, flashes ? 1f : 0.4f));
        Send();

        if (Sparks != null && flashes && t < 0.85f)
        {
            _sparksLeft += SparksPerTrip * Time.deltaTime / (CurrentTime * 0.85f);
            int count = Mathf.FloorToInt(_sparksLeft);
            _sparksLeft -= count;
            if (count > 0)
            {
                Sparks.transform.localPosition = new Vector3(at.x, 0.5f, at.y);
                Sparks.Emit(count);
            }
        }

        FadeLight();
        float fill = Mathf.InverseLerp(0.8f, 1f, t);
        if (fill > _lightLeft) ShowLight(fill);
        if (t >= 1f) StartOut();
    }

    // 4. OUT: the ring throws the ball, its skin comes back during the fall
    private void StartOut()
    {
        _beat = Beat.Out;
        _time = 0f;
        _landing = _to;
        if (Keys != null) Keys.enabled = false;
        Hide();

        _visuals.FadeComeBack(false);
        SetFade(1f);
        _to.ThrowOut();
        CutCamera();
        _lightLeft = 1f;
        ShowLight(1f);
    }

    private void UpdateOut()
    {
        SetFade(1f - Mathf.Clamp01(_time / OutTime));
        FadeLight();
        if (_time >= ControlBack) ControlsOn();
        if (_time < OutTime || _time < ControlBack || _lightLeft > 0f) return;

        _beat = Beat.None;
        GiveBack();
    }

    // Something ended the trip early (scene change, script disabled, error). The ball ends on the floor in front of a ring, whatever the beat.
    public void Cancel()
    {
        if (!IsOpen) return;
        bool thrown = _beat == Beat.Out;
        _beat = Beat.None;

        // each step on its own: a broken one must never leave the ball hidden or without controls
        Safely(Hide);
        if (!thrown && !s_quitting && _player != null && _player.gameObject.scene.isLoaded && _landing != null)
        {
            Safely(_landing.PutOnFloor);
            Safely(CutCamera);
        }
        GiveBack();
    }

    private void GiveBack()
    {
        Safely(() => { if (_visuals != null) _visuals.EndFade(); });
        Safely(() => { if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f; });
        Safely(() => { foreach (HubArc arc in Arcs) if (arc != null) arc.Stop(); });
        Safely(() => { if (_player != null) Vfx.SetPower(_player.CurrentPower); });
        _lightLeft = 0f;
        Safely(() => ShowLight(0f));
        if (Keys != null) Keys.enabled = false;
        ControlsOn();

        if (_tookRestart && RespawnManager.Instance != null) RespawnManager.Instance.RestartOverride = null;
        _tookRestart = false;
        if (_menuOff && _menu != null) _menu.enabled = true;
        _menuOff = false;
    }

    private void Safely(Action step)
    {
        try { step(); }
        catch (Exception e) { Debug.LogException(e, this); }
    }

    // Called by AutoPause: the menu may open over the map. false = no trip now
    public bool LetMenuOpen()
    {
        if (!IsOpen) return false;
        if (_menuOff && _menu != null) _menu.enabled = true;
        return true;
    }

    // ------------------------------------------------------------------
    // WHERE TO
    // ------------------------------------------------------------------
    private static HubRing First(HubRing not)
    {
        for (int i = 0; i < HubRing.All.Count; i++)
            if (HubRing.All[i] != not && HubRing.All[i].IsLit) return HubRing.All[i];
        return null;
    }

    private bool OnlyOne()
    {
        return _roads.Count <= 2;
    }

    // from a world or the shop: the lobby. From the lobby: the last ring he left.
    // (the rings that are lit now: _roads is still the one of the trip before)
    private HubRing Likely()
    {
        for (int i = 0; i < HubRing.All.Count; i++)
        {
            HubRing ring = HubRing.All[i];
            if (ring != _from && ring.IsLit && (_from.IsLobby ? ring.Id == HubRing.LastId : ring.IsLobby)) return ring;
        }
        return First(_from);
    }

    // The nearest ring in this direction on the map, seen from the one in the frame. null = there is none.
    // The ring he came in is never one: B is the way back to it.
    public HubRing Toward(HubRing here, HubRing framed, Vector2 direction)
    {
        Road start = Find(framed);
        if (start == null) return null;

        HubRing best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < _roads.Count; i++)
        {
            Road road = _roads[i];
            if (road.Ring == here || road == start) continue;

            Vector2 way = road.Place - start.Place;
            float angle = Vector2.Angle(way, direction);
            if (angle > ChoiceAngle) continue;

            // a ring straight ahead wins over a closer one on the side
            float score = way.magnitude * (1f + angle * angle / 3500f);
            if (score >= bestScore) continue;
            bestScore = score;
            best = road.Ring;
        }
        return best;
    }

    // ------------------------------------------------------------------
    // THE BALL, THE LIGHT, THE CAMERA, THE CONTROLS
    // ------------------------------------------------------------------
    private void SetFade(float amount)
    {
        _visuals.SetFade(amount, Vector3.zero);
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f - amount;
    }

    // a point of the tube, on its real size
    private static Vector3 Rim(HubRing ring, int index)
    {
        float angle = index * 2.2f + 0.6f, radius = ring.CurrentSize * 0.41f;
        Transform look = ring.Look;
        return ring.Middle + (look.right * Mathf.Cos(angle) + look.up * Mathf.Sin(angle)) * radius;
    }

    private void FadeLight()
    {
        if (_lightLeft <= 0f) return;
        _lightLeft = Mathf.Max(0f, _lightLeft - Time.deltaTime / Mathf.Max(LightFade, 0.01f));
        ShowLight(_lightLeft);
    }

    // Flashes off: the picture dips to dark instead
    private void ShowLight(float alpha)
    {
        if (Light == null) return;
        Color color = GameSettings.Flashes ? LightColor : CalmColor;
        color.a = Mathf.SmoothStep(0f, 1f, alpha) * color.a;
        Light.color = color;
        if (Light.enabled != alpha > 0f) Light.enabled = alpha > 0f;
    }

    // behind the ball, at once (the same cut as HubRace)
    private void CutCamera()
    {
        CinemachineCamera cam = _player.PlayerCamera;
        if (cam == null || cam.Follow == null) return;

        Vector3 target = cam.Follow.position, look = cam.LookAt != null ? cam.LookAt.position : target;
        Vector3 forward = Vector3.ProjectOnPlane(_player.transform.forward, Vector3.up);
        forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;

        float distance = 11f, height = 3.5f;
        if (cam.TryGetComponent(out CinemachineOrbitalFollow orbit) && orbit.OrbitStyle == CinemachineOrbitalFollow.OrbitStyles.ThreeRing)
        {
            distance = orbit.Orbits.Center.Radius;
            height = Mathf.Abs(orbit.Orbits.Center.Height);
        }

        Vector3 place = target - forward * distance + Vector3.up * height;
        cam.ForceCameraPosition(place, Quaternion.LookRotation(look - place, Vector3.up));
        cam.PreviousStateIsValid = false;
        cam.InternalUpdateCameraState(Vector3.up, -1f);
    }

    // a button already held does not count as pressed when they come back (the same way as HubVoidFade)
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
    // DRAWING
    // ------------------------------------------------------------------
    // Opens the picture: from here on only the map is drawn
    public void Show(HubRing here, HubRing chosen)
    {
        if (!isActiveAndEnabled) return;

        BuildNetwork();
        Vector4 worlds = Vector4.zero;
        for (int i = 0; i < _locks.Length && i < 4; i++) worlds[i] = _locks[i] != null && _locks[i].IsRevealed ? 1f : 0f;
        _block.SetVector(WorldsId, worlds);
        _block.SetFloat(CalmId, GameSettings.Flashes ? 0f : 1f);
        _block.SetVector(FlowId, new Vector4(0f, 1f, 0f, 0f));
        _block.SetVector(HeadId, Vector4.zero);

        Road from = Find(here);
        _block.SetVector(BallId, from != null ? new Vector4(from.Place.x, from.Place.y, BallSize * MapScale, 1f) : Vector4.zero);
        _block.SetColor(BallColorId, BallColor);
        Choose(here, chosen);

        Frame();
        if (!IsDrawn)
        {
            _gameCamera = FindGameCamera();
            _gameCameraWasOn = _gameCamera != null && _gameCamera.enabled;
            if (_gameCameraWasOn) _gameCamera.enabled = false;
            _chipsWereOn = _chips != null && _chips.activeSelf;
            if (_chipsWereOn) _chips.SetActive(false);
        }
        IsDrawn = true;
        Model.enabled = _network.enabled = View.enabled = true;
    }

    // the frame jumps to this ring and the whole way to it brightens
    private void Choose(HubRing here, HubRing chosen)
    {
        int from = _roads.IndexOf(Find(here)), to = _roads.IndexOf(Find(chosen));
        bool on = from >= 0 && to >= 0 && from != to;
        _block.SetVector(RouteId, on ? new Vector4(from, to, _roads[from].Length + _roads[to].Length, 1f) : new Vector4(-1f, -1f, 1f, 0f));
        _block.SetVector(FrameId, to >= 0 ? new Vector4(_roads[to].Place.x, _roads[to].Place.y, FrameSize * MapScale, 1f) : Vector4.zero);
        Send();
    }

    private void Send()
    {
        Model.SetPropertyBlock(_block);
        _network.SetPropertyBlock(_block);
    }

    public void Hide()
    {
        if (View != null) View.enabled = false;
        if (Model != null) Model.enabled = false;
        if (_network != null) _network.enabled = false;
        if (!IsDrawn) return;

        IsDrawn = false;
        if (_gameCameraWasOn && _gameCamera != null) _gameCamera.enabled = true;
        _gameCameraWasOn = false;
        if (_chipsWereOn && _chips != null) _chips.SetActive(true);
        _chipsWereOn = false;
    }

    // north is up, always. The whole hub is seen on a wide and on a narrow screen
    private void Frame()
    {
        View.orthographicSize = Mathf.Max(ViewHeight, ViewWidth / Mathf.Max(View.aspect, 0.1f)) * 0.5f * MapScale;
        View.transform.localPosition = new Vector3(ViewMiddle.x * MapScale, View.transform.localPosition.y, ViewMiddle.y * MapScale);
    }

    private static Camera FindGameCamera()
    {
        CinemachineBrain brain = FindFirstObjectByType<CinemachineBrain>();
        return brain != null ? brain.GetComponent<Camera>() : null;
    }

    private Road Find(HubRing ring)
    {
        for (int i = 0; i < _roads.Count; i++)
            if (_roads[i].Ring == ring) return _roads[i];
        return null;
    }

    // ------------------------------------------------------------------
    // THE NETWORK
    // ------------------------------------------------------------------
    // Only lit rings are on it: a ring that is not won shows nothing but its grey contact
    private void BuildNetwork()
    {
        _roads.Clear();
        _ink.Clear();

        for (int i = 0; i < HubRing.All.Count; i++)
        {
            HubRing ring = HubRing.All[i];
            if (!ring.IsLit) continue;

            Vector3 middle = ring.Middle;
            var road = new Road { Ring = ring, Place = ring.IsLobby ? Vector2.zero : new Vector2(middle.x, middle.z) * MapScale };
            if (!ring.IsLobby)
            {
                road.Contact = ContactFor(road.Place);
                road.Place = Straighten(road.Place, Contacts[road.Contact]);
            }
            _roads.Add(road);
        }

        float glow = Glow * MapScale, trace = TraceWidth * MapScale, circle = CircleWidth * MapScale;

        // the traces first, then the circles over their ends, then the electricity
        for (int i = 0; i < _roads.Count; i++)
        {
            Road road = _roads[i];
            if (road.Contact < 0) continue;
            Way(road.Place, Contacts[road.Contact]);
            road.Points.AddRange(_way);
            road.Points.Add(Vector2.zero);

            // it stops on the circles, their middle stays empty
            float ring = RingRadius * MapScale, contact = ContactRadius * MapScale;
            Shorten(0, 1, ring);
            Shorten(_way.Count - 1, _way.Count - 2, contact);
            float end = _ink.Strip(Ink.Kind.Trace, _way, ring, trace, glow, Color.white, i);
            road.Length = end + contact + Contacts[road.Contact].Place.magnitude * MapScale;
        }

        int lobby = -1;
        for (int i = 0; i < _roads.Count; i++)
        {
            if (_roads[i].Contact < 0) lobby = i;
            else _ink.Circle(_roads[i].Place, RingRadius * MapScale, circle, glow, 1f, i);
        }

        for (int c = 0; c < Contacts.Length; c++)
        {
            int road = -1;
            for (int i = 0; i < _roads.Count; i++)
                if (_roads[i].Contact == c) road = i;
            _ink.Circle(Contacts[c].Place * MapScale, ContactRadius * MapScale, circle, glow, road >= 0 ? 1f : 0f, road);
        }
        _ink.Circle(Vector2.zero, LobbyRadius * MapScale, circle * 1.15f, glow, 1f, lobby);

        for (int i = 0; i < _roads.Count; i++)
        {
            Road road = _roads[i];
            if (road.Contact >= 0) _ink.Link(Contacts[road.Contact].Place * MapScale, Vector2.zero, road.Length, i);
        }

        _ink.Mark(Ink.Kind.Ball, 0f);
        _ink.Mark(Ink.Kind.Frame, 0.85f * MapScale);
        _ink.Mark(Ink.Kind.Head, 0f);
        _ink.Write(_mesh);
    }

    // almost in front of its contact: on its line, so the trace has no small bend
    private Vector2 Straighten(Vector2 place, Contact contact)
    {
        Vector2 along = contact.Way.normalized, side = new Vector2(-along.y, along.x);
        float aside = Vector2.Dot(place - contact.Place * MapScale, side);
        return Mathf.Abs(aside) < StraightBelow * MapScale ? place - side * aside : place;
    }

    // a place on the whole way, from the middle of the first ring
    private static Vector2 PointAt(Road from, Road to, float along)
    {
        return along <= from.Length ? PointOn(from, along) : PointOn(to, from.Length + to.Length - along);
    }

    private static Vector2 PointOn(Road road, float along)
    {
        for (int i = 1; i < road.Points.Count; i++)
        {
            float part = Vector2.Distance(road.Points[i - 1], road.Points[i]);
            if (along <= part) return Vector2.Lerp(road.Points[i - 1], road.Points[i], along / Mathf.Max(part, 0.0001f));
            along -= part;
        }
        return Vector2.zero;
    }

    // the contact that is most on the side of this ring
    private int ContactFor(Vector2 place)
    {
        int best = -1;
        float angle = float.MaxValue;
        for (int i = 0; i < Contacts.Length; i++)
        {
            float to = Vector2.Angle(place, Contacts[i].Place);
            if (to >= angle) continue;
            angle = to;
            best = i;
        }
        return best;
    }

    // From the ring to its contact: straight, 45 degrees, straight, with round bends (fills _way, in map units)
    private void Way(Vector2 ring, Contact contact)
    {
        Vector2 start = contact.Place * MapScale, along = contact.Way.normalized;
        Vector2 side = new Vector2(-along.y, along.x);
        Vector2 left = ring - start;
        float forward = Vector2.Dot(left, along), aside = Vector2.Dot(left, side);

        float first = Mathf.Min(FirstPart * MapScale, Mathf.Max(forward, 0f));
        float slant = Mathf.Min(Mathf.Abs(aside), Mathf.Max(forward - first, 0f));
        Vector2 a = start + along * first;
        Vector2 b = a + (along + side * Mathf.Sign(aside)) * slant;

        _way.Clear();
        _way.Add(ring);
        Round(ring, b, a);
        Round(b, a, start);
        AddToWay(start);
    }

    private void Shorten(int end, int next, float by)
    {
        Vector2 way = _way[next] - _way[end];
        _way[end] += way.normalized * Mathf.Min(by, way.magnitude * 0.9f);
    }

    // two points at the same place would break the joints of the line
    private void AddToWay(Vector2 point)
    {
        if (_way.Count == 0 || (_way[_way.Count - 1] - point).sqrMagnitude > 0.0001f) _way.Add(point);
    }

    private void Round(Vector2 before, Vector2 corner, Vector2 after)
    {
        float cut = Mathf.Min(Bend * MapScale, Vector2.Distance(before, corner) * 0.5f, Vector2.Distance(corner, after) * 0.5f);
        if (cut < 0.02f)
        {
            AddToWay(corner);
            return;
        }

        Vector2 from = corner + (before - corner).normalized * cut, to = corner + (after - corner).normalized * cut;
        const int Steps = 8;
        for (int i = 0; i <= Steps; i++)
        {
            float t = i / (float)Steps;
            AddToWay(Vector2.Lerp(Vector2.Lerp(from, corner, t), Vector2.Lerp(corner, to, t), t));
        }
    }

    // ------------------------------------------------------------------
    // INK: writes the meshes of the map, in the format of HubMap.shader (the builder uses it too). Map units, x = east, y = north.
    // ------------------------------------------------------------------
    public class Ink
    {
        // the same numbers as in HubMap.shader
        public enum Kind { Line, Trace, Link, Fill, Halo, Circle, Frame, Ball, Head }

        private readonly List<Vector3> _points = new List<Vector3>(2048);
        private readonly List<Vector3> _outward = new List<Vector3>(2048);
        private readonly List<Color> _colors = new List<Color>(2048);
        private readonly List<Vector4> _sizes = new List<Vector4>(2048);
        private readonly List<Vector4> _kinds = new List<Vector4>(2048);
        private readonly List<int> _triangles = new List<int>(4096);

        public int TriangleCount => _triangles.Count / 3;

        public void Clear()
        {
            _points.Clear();
            _outward.Clear();
            _colors.Clear();
            _sizes.Clear();
            _kinds.Clear();
            _triangles.Clear();
        }

        public void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = _points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(_points);
            mesh.SetNormals(_outward);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _sizes);
            mesh.SetUVs(1, _kinds);
            mesh.SetTriangles(_triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(200f, 2f, 200f));   // the shader moves the corners
        }

        private void Add(Vector2 point, Vector2 outward, Color color, Vector4 size, Vector4 kind)
        {
            _points.Add(new Vector3(point.x, 0f, point.y));
            _outward.Add(new Vector3(outward.x, 0f, outward.y));
            _colors.Add(color);
            _sizes.Add(size);
            _kinds.Add(kind);
        }

        private void Quad(int first)
        {
            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first + 2);
            _triangles.Add(first + 1);
            _triangles.Add(first + 3);
        }

        // a line that turns, with joined corners. Gives back the place along it at its end
        public float Strip(Kind kind, List<Vector2> way, float start, float halfWidth, float glow, Color color, int owner, bool closed = false)
        {
            int count = way.Count, first = _points.Count, last = closed ? count : count - 1;
            float along = start;
            var info = new Vector4((float)kind, owner, 1f, 0f);

            for (int i = 0; i <= last; i++)
            {
                Vector2 here = way[i % count];
                bool hasBefore = closed || i > 0, hasAfter = closed || i < count - 1;
                Vector2 before = hasBefore ? (here - way[(i - 1 + count) % count]).normalized : Vector2.zero;
                Vector2 after = hasAfter ? (way[(i + 1) % count] - here).normalized : Vector2.zero;
                if (!hasBefore) before = after;
                if (!hasAfter) after = before;

                Vector2 a = new Vector2(-before.y, before.x), b = new Vector2(-after.y, after.x);
                Vector2 outward = (a + b).normalized;
                outward /= Mathf.Max(Vector2.Dot(outward, b), 0.4f);

                if (i > 0) along += Vector2.Distance(here, way[i - 1]);
                Add(here, outward, color, new Vector4(-1f, halfWidth, along, glow), info);
                Add(here, outward, color, new Vector4(1f, halfWidth, along, glow), info);
                if (i > 0) Quad(first + (i - 1) * 2);
            }
            return along;
        }

        // the electricity between two circles of the CPU. It is straight at both ends
        public void Link(Vector2 from, Vector2 to, float end, int road)
        {
            const int Steps = 12;
            int first = _points.Count;
            float length = Vector2.Distance(from, to);
            Vector2 forward = (to - from) / Mathf.Max(length, 0.001f), outward = new Vector2(-forward.y, forward.x);
            var info = new Vector4((float)Kind.Link, road, 1f, 0f);

            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                Vector2 here = Vector2.Lerp(from, to, t);
                float along = end - length * (1f - t);
                Color ends = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1f - t) * 6f));
                Add(here, outward, ends, new Vector4(-1f, 0.1f, along, 1.5f), info);
                Add(here, outward, ends, new Vector4(1f, 0.1f, along, 1.5f), info);
                if (i > 0) Quad(first + (i - 1) * 2);
            }
        }

        // a flat shape with straight sides (its corners in order)
        public void Fill(List<Vector2> corners, Color color, int world)
        {
            int first = _points.Count;
            var info = new Vector4((float)Kind.Fill, world, 1f, 0f);
            for (int i = 0; i < corners.Count; i++)
            {
                Add(corners[i], Vector2.zero, color, Vector4.zero, info);
                if (i < 2) continue;
                _triangles.Add(first);
                _triangles.Add(first + i);
                _triangles.Add(first + i - 1);
            }
        }

        public void Line(Vector2 from, Vector2 to, float halfWidth, float glow, Color color, int world)
        {
            Vector2 forward = (to - from).normalized, outward = new Vector2(-forward.y, forward.x);
            int first = _points.Count;
            var info = new Vector4((float)Kind.Line, world, 1f, 0f);
            float length = Vector2.Distance(from, to);
            Add(from, outward, color, new Vector4(-1f, halfWidth, 0f, glow), info);
            Add(from, outward, color, new Vector4(1f, halfWidth, 0f, glow), info);
            Add(to, outward, color, new Vector4(-1f, halfWidth, length, glow), info);
            Add(to, outward, color, new Vector4(1f, halfWidth, length, glow), info);
            Quad(first);
        }

        public void Halo(Vector2 middle, Vector2 halfSize, float reach, Color color, int world)
        {
            Shape(middle, new Vector4(halfSize.x, halfSize.y, 0f, reach), color, new Vector4((float)Kind.Halo, world, 1f, 0f));
        }

        public void Circle(Vector2 middle, float radius, float halfWidth, float glow, float lit, int road)
        {
            Shape(middle, new Vector4(radius, radius, halfWidth, glow), Color.white, new Vector4((float)Kind.Circle, road, lit, 0f));
        }

        // the ball, the frame, the head of the current: the shader puts them in place
        public void Mark(Kind kind, float halfWidth)
        {
            Shape(Vector2.zero, new Vector4(0f, 0f, 0f, halfWidth), Color.white, new Vector4((float)kind, -9f, 1f, halfWidth));
        }

        private void Shape(Vector2 middle, Vector4 size, Color color, Vector4 kind)
        {
            int first = _points.Count;
            Add(middle, new Vector2(-1f, -1f), color, size, kind);
            Add(middle, new Vector2(-1f, 1f), color, size, kind);
            Add(middle, new Vector2(1f, -1f), color, size, kind);
            Add(middle, new Vector2(1f, 1f), color, size, kind);
            Quad(first);
        }
    }
}
