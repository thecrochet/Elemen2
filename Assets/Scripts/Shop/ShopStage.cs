using System;
using System.Collections.Generic;
using UnityEngine;

// The scene of the skin shop while it is open: the big ball on its podium, the next ball that rolls in on the rail,
// the orbits, the beam. ShopTerminal drives it (Open, Choose, Move, Close): it does nothing by itself.
// Everything runs on the time given by the terminal, because the game is frozen (Time.timeScale = 0).
//
// It sits on the ShopKiosk, so the builder never erases the values below.
// Front of the shop = -Z, the rail goes along X.
[DisallowMultipleComponent]
public class ShopStage : MonoBehaviour
{
    [Header("The big ball (units)")]
    [Tooltip("Size of the ball while the shop is open. Closed, it keeps the size and the place it has in the prefab.")]
    [Min(0.5f)] public float BallSize = 4.4f;
    [Tooltip("Height of the podium's top while the shop is open.")]
    [Min(0f)] public float PodiumTop = 2.45f;
    [Tooltip("Thickness of the podium when the shop is closed: almost flat on the gold chip.")]
    [Min(0.01f)] public float PodiumFlat = 0.03f;
    [Tooltip("Width of the light column while the shop is open.")]
    [Min(0.1f)] public float BeamWidth = 4.3f;
    [Tooltip("Strength of the light column while the shop is open. Closed, it keeps the strength of its material.")]
    [Min(0f)] public float BeamStrength = 0.55f;

    [Tooltip("How round the two big balls are: 0 = Unity's sphere, 2 = no straight edges. The player's ball is not touched.")]
    [Range(0, 3)] public int Roundness = 2;

    [Header("The roll")]
    [Tooltip("Seconds for one ball to roll out and the next one to roll in.")]
    [Min(0.1f)] public float RollTime = 0.9f;
    [Tooltip("Units between the two balls, at least. A wide screen uses more, so the next ball always starts out of the picture.")]
    [Min(1f)] public float RollDistance = 9f;
    [Tooltip("A choice made this early in a roll changes the ball that is still out of the picture (0 to 1).")]
    [Range(0f, 0.4f)] public float SwapUntil = 0.2f;
    [Tooltip("A later choice: the roll ends this many times faster, then one roll goes to the last choice.")]
    [Min(1f)] public float HurrySpeed = 3f;

    [Header("Spin (degrees per second)")]
    [Min(0f)] public float AutoSpin = 25f;
    [Tooltip("Right stick, or Q / E.")]
    [Min(0f)] public float ManualSpin = 180f;

    [Header("Orbits")]
    [Tooltip("Size of the orbits around the big ball (1 = their size when the shop is closed).")]
    [Min(0.1f)] public float OrbitSize = 1.18f;
    [Tooltip("Degrees per second. Every second orbit turns the other way.")]
    public float OrbitSpeed = 40f;
    [Tooltip("Seconds to fold away, and to open again.")]
    [Min(0.02f)] public float FoldTime = 0.18f;

    [Header("Links (made by the builder)")]
    public ShopPortal Portal;
    [Tooltip("The second ball. Its Mesh Renderer is off while nothing rolls.")]
    public Renderer RollBall;
    public Transform Podium;
    public Renderer Beam;
    [Tooltip("The 3 gold orbits: the skin is owned.")]
    public Transform GoldOrbits;
    [Tooltip("The 3 broken grey orbits: the skin is not bought.")]
    public Transform GreyOrbits;
    [Tooltip("Everything that would hide the big ball: front pylons, side screens, sign. Only their look goes, they stay solid.")]
    public GameObject[] HideWhileOpen;

    public bool IsOpen { get; private set; }
    public bool IsRolling => _rolling;
    // the skin of the ball that stands (or arrives) on the podium: the number given to Choose
    public int ShownKey => _rolling ? _next.Key : _shown.Key;

    // ---- moved by ShopSynthesis while a skin is bought or worn. At rest they change nothing: Calm() puts them back
    public bool HideBall { get; set; }                  // its picture takes its place
    public Vector3 JumpOffset { get; set; }             // units of the shop
    public Quaternion JumpTurn { get; set; } = Quaternion.identity;
    public float OrbitBoost { get; set; } = 1f;         // times the normal speed of the gold orbits
    public float OrbitDisorder { get; set; }            // degrees away from their place

    // the ball on the podium, as it is after Move
    public Transform BigBall => _front.Transform;
    public Material BallLook => _shown.Look;
    public float Clock => _clock;

    // the big ball on its podium (world)
    public Vector3 BallPlace => transform.TransformPoint(new Vector3(_home.x, PodiumTop + BallSize * 0.5f, _home.z));

    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int FlickerId = Shader.PropertyToID("_Flicker");

    private struct Skin
    {
        public int Key;         // which skin
        public int Place;       // its place in the list: a bigger one comes from the right
        public Material Look;
        public bool Owned;
    }

    private struct Ball
    {
        public Renderer Renderer;
        public Transform Transform;
        public float Yaw;
        public float X;         // along the rail, 0 = on the podium
    }

    private Ball _front, _back;
    private Skin _shown, _next, _last;
    private bool _rolling, _hurry, _waiting;
    private float _roll;        // 0 to 1, in time
    private int _way;           // -1 = the balls move to the left (down the list)
    private float _distance;
    private float _fold = 1f;   // 0 = the orbits are folded away
    private bool _goldShown = true;

    private bool _loose;             // the gold orbits left their place
    private float _looseTurn;
    private Quaternion[] _straight;  // their exact place

    private bool _closing;
    private bool _changing;     // the ball goes back to the worn skin during the flight back
    private Material _closeLook;

    private Vector3 _home;      // the closed look, read from the prefab
    private float _homeSize, _podiumBase;
    private Vector3 _beamSize;
    private float _beamStrength;
    private float _clock;
    private MaterialPropertyBlock _block;
    private Renderer[] _gold = Array.Empty<Renderer>();
    private Renderer[] _grey = Array.Empty<Renderer>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private Mesh _sphere;       // the smooth ball, shared by the two
    private bool _ready;

    private void Awake()
    {
        Prepare();
    }

    private void Prepare()
    {
        if (_ready) return;
        _ready = true;
        _block = new MaterialPropertyBlock();

        if (Portal != null && Portal.DisplayBall != null)
        {
            _front.Renderer = Portal.DisplayBall;
            _front.Transform = _front.Renderer.transform;
            _home = _front.Transform.localPosition;
            _homeSize = _front.Transform.localScale.x;
        }
        if (RollBall != null)
        {
            _back.Renderer = RollBall;
            _back.Transform = RollBall.transform;
            RollBall.enabled = false;
        }
        RoundBalls();
        if (Podium != null)
        {
            _podiumBase = Podium.localPosition.y;
            SetPodium(0f);
        }
        if (Beam != null)
        {
            _beamSize = Beam.transform.localScale;
            _beamStrength = Beam.sharedMaterial.GetFloat(StrengthId);
        }
        if (GoldOrbits != null)
        {
            _gold = GoldOrbits.GetComponentsInChildren<Renderer>(true);
            _straight = new Quaternion[GoldOrbits.childCount];
        }
        if (GreyOrbits != null) _grey = GreyOrbits.GetComponentsInChildren<Renderer>(true);
        ShowOrbits(true);

        if (_front.Renderer == null || _back.Renderer == null)
            Debug.LogWarning("ShopStage: Portal, its Display Ball or Roll Ball is missing. Run GameObject > Elemento > Hub > Skin Shop.", this);
    }

    private void RoundBalls()
    {
        if (Roundness < 1 || _front.Renderer == null || _back.Renderer == null) return;
        if (!_front.Renderer.TryGetComponent(out MeshFilter front) || !_back.Renderer.TryGetComponent(out MeshFilter back)) return;
        if (front.sharedMesh == null || !front.sharedMesh.isReadable) return;

        _sphere = ShopSphere.Smooth(front.sharedMesh, Roundness);
        front.sharedMesh = _sphere;
        back.sharedMesh = _sphere;
    }

    private void OnDestroy()
    {
        if (_sphere != null) Destroy(_sphere);
    }

    private void OnDisable()
    {
        if (Portal != null && Portal.Shop != null) Portal.Shop.GiveBack(true);
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    public void Open(int key, int place, Material look, bool owned)
    {
        Prepare();
        IsOpen = true;
        _closing = _changing = false;
        _rolling = _waiting = _hurry = false;
        _fold = 1f;
        _shown = new Skin { Key = key, Place = place, Look = look, Owned = owned };

        if (_front.Transform != null) _front.Yaw = _front.Transform.localEulerAngles.y;
        Dress(ref _front, look);
        ShowOrbits(owned);

        _hidden.Clear();
        if (HideWhileOpen == null) return;
        foreach (GameObject part in HideWhileOpen)
        {
            if (part == null) continue;
            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                _hidden.Add(renderer);
            }
        }
    }

    // the flight back starts: the ball goes back to the skin the player wears
    public void Close(Material worn)
    {
        Calm();
        _closing = true;
        _closeLook = worn;
        if (_rolling) Land();
        _waiting = false;
        _changing = worn != null && _shown.Look != worn;
    }

    // everything exactly as before the shop opened. Safe to call at any moment, also twice
    public void GiveBack(Material worn)
    {
        if (!IsOpen) return;
        IsOpen = false;
        Calm();
        _closing = _changing = _rolling = _waiting = false;

        foreach (Renderer renderer in _hidden)
            if (renderer != null) renderer.forceRenderingOff = false;
        _hidden.Clear();

        // the ball outside is always the Display Ball
        if (Portal != null && _front.Renderer != Portal.DisplayBall) (_front, _back) = (_back, _front);
        if (_back.Renderer != null) _back.Renderer.enabled = false;
        if (_front.Renderer != null)
        {
            _front.Renderer.enabled = true;
            if (worn != null) _front.Renderer.sharedMaterial = worn;
        }
        _front.X = 0f;
        _fold = 1f;
        ShowOrbits(true);
        Pose(0f, 1f);
        SendClock(0f);
    }

    // ------------------------------------------------------------------
    // CHOOSE A SKIN
    // ------------------------------------------------------------------
    public void Choose(int key, int place, Material look, bool owned)
    {
        if (!IsOpen || _closing) return;
        Skin wanted = new Skin { Key = key, Place = place, Look = look, Owned = owned };

        if (!_rolling)
        {
            if (key == _shown.Key) _shown = wanted;   // the same ball: it was bought, or its place in the list changed
            else StartRoll(wanted);
            return;
        }

        int way = place > _shown.Place ? -1 : 1;
        if (key == _next.Key)
        {
            _next = wanted;
            _waiting = _hurry = false;
        }
        else if (_roll < SwapUntil && way == _way && key != _shown.Key)
        {
            _next = wanted;                           // still out of the picture: nobody sees the change
            _waiting = _hurry = false;
            Dress(ref _back, look);
        }
        else
        {
            _last = wanted;                           // no queue: only the last choice is kept
            _waiting = _hurry = true;
        }
    }

    private void StartRoll(Skin wanted)
    {
        if (_back.Renderer == null || _front.Renderer == null)
        {
            _shown = wanted;
            Dress(ref _front, wanted.Look);
            return;
        }

        _next = wanted;
        _way = wanted.Place > _shown.Place ? -1 : 1;
        _roll = 0f;
        _rolling = true;
        _hurry = _waiting = false;
        _back.Yaw = 0f;                               // it arrives with its front to the player
        _back.X = -_way * _distance;
        Dress(ref _back, wanted.Look);
        _back.Renderer.enabled = true;
    }

    // the ball that is asked for arrives as soon as possible (it is being bought)
    public void HurryUp()
    {
        if (_rolling) _hurry = true;
    }

    private void Land()
    {
        _rolling = _hurry = false;
        (_front, _back) = (_back, _front);
        _front.X = 0f;
        _back.Renderer.enabled = false;
        _shown = _next;
    }

    private static void Dress(ref Ball ball, Material look)
    {
        if (ball.Renderer == null) return;
        ball.Renderer.enabled = look != null;
        if (look != null) ball.Renderer.sharedMaterial = look;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    // amount = 0 closed, 1 open. spin = -1 to 1, by hand. outOfPicture = how far the next ball must start
    public void Move(float dt, float amount, float spin, float outOfPicture)
    {
        if (!IsOpen) return;
        _clock += dt;
        _distance = Mathf.Max(RollDistance, Mathf.Max(outOfPicture, BallSize * 1.2f));

        if (_rolling)
        {
            _roll = Mathf.Min(1f, _roll + dt * (_hurry ? HurrySpeed : 1f) / Mathf.Max(RollTime, 0.1f));

            // one train: the same distance between the two balls from the start to the end
            float moved = Mathf.SmoothStep(0f, 1f, _roll) * _distance;
            _front.X = _way * moved;
            _back.X = _way * (moved - _distance);

            if (_roll >= 1f)
            {
                Land();
                if (_waiting)
                {
                    _waiting = false;
                    if (_last.Key != _shown.Key) StartRoll(_last);
                    else _shown = _last;
                }
            }
        }
        else
        {
            _front.Yaw = Mathf.Repeat(_front.Yaw + (Mathf.Abs(spin) > 0.01f ? spin * ManualSpin : AutoSpin) * dt, 360f);
        }

        MoveOrbits(dt);

        float size = 1f;
        if (_changing)
        {
            // the flight back: it shrinks to nothing, changes skin, and grows again
            size = Mathf.Abs(amount * 2f - 1f);
            if (amount < 0.5f && _front.Renderer != null && _front.Renderer.sharedMaterial != _closeLook)
                Dress(ref _front, _closeLook);
        }

        Pose(amount, size);
        SendClock(amount);
    }

    private void MoveOrbits(float dt)
    {
        bool away = _rolling && _roll < 0.75f;
        bool gold = _closing || (_rolling ? _next.Owned : _shown.Owned);
        if (gold != _goldShown) away = true;                       // fold first, then change
        _fold = Mathf.MoveTowards(_fold, away ? 0f : 1f, dt / Mathf.Max(FoldTime, 0.02f));
        if (_fold <= 0f && gold != _goldShown) ShowOrbits(gold);

        if (OrbitDisorder != 0f || OrbitBoost != 1f || _loose) TurnLoose(dt);
        else Turn(GoldOrbits, dt);
        Turn(GreyOrbits, dt * 0.5f);
    }

    // the gold orbits of a ball that is not stable yet: fast, and out of their place.
    // Always computed from their exact place, so they come back to it
    private void TurnLoose(float dt)
    {
        if (GoldOrbits == null) return;
        if (!_loose)
        {
            _loose = true;
            _looseTurn = 0f;
            for (int i = 0; i < _straight.Length; i++) _straight[i] = GoldOrbits.GetChild(i).localRotation;
        }

        _looseTurn += OrbitSpeed * OrbitBoost * dt;
        for (int i = 0; i < _straight.Length; i++)
        {
            Quaternion away = Quaternion.Euler(
                Mathf.Sin(_clock * (5.3f + i * 1.9f) + i * 2.1f) * OrbitDisorder,
                Mathf.Sin(_clock * (3.7f + i * 1.3f) + i * 4.2f) * OrbitDisorder,
                Mathf.Sin(_clock * (6.1f - i * 1.1f) + i * 1.3f) * OrbitDisorder);
            GoldOrbits.GetChild(i).localRotation = away * _straight[i] * Quaternion.AngleAxis(i % 2 == 0 ? _looseTurn : -_looseTurn, Vector3.up);
        }
    }

    // everything ShopSynthesis moves is back to normal. Safe to call twice
    public void Calm()
    {
        HideBall = false;
        JumpOffset = Vector3.zero;
        JumpTurn = Quaternion.identity;
        OrbitBoost = 1f;
        OrbitDisorder = 0f;
        if (_front.Renderer != null) _front.Renderer.forceRenderingOff = false;
        if (_back.Renderer != null) _back.Renderer.forceRenderingOff = false;

        if (!_loose) return;
        _loose = false;
        for (int i = 0; i < _straight.Length; i++)
            GoldOrbits.GetChild(i).localRotation = _straight[i] * Quaternion.AngleAxis(i % 2 == 0 ? _looseTurn : -_looseTurn, Vector3.up);
    }

    private void Turn(Transform orbits, float dt)
    {
        if (orbits == null) return;
        for (int i = 0; i < orbits.childCount; i++)
            orbits.GetChild(i).Rotate(0f, (i % 2 == 0 ? OrbitSpeed : -OrbitSpeed) * dt, 0f, Space.Self);
    }

    private void ShowOrbits(bool gold)
    {
        _goldShown = gold;
        foreach (Renderer renderer in _gold) renderer.enabled = gold;
        foreach (Renderer renderer in _grey) renderer.enabled = !gold;
    }

    private void Pose(float amount, float size)
    {
        float diameter = Mathf.Lerp(_homeSize, BallSize, amount);
        Vector3 middle = Vector3.Lerp(_home, new Vector3(_home.x, PodiumTop + BallSize * 0.5f, _home.z), amount);

        Place(_front, middle, diameter, size);
        if (_front.Transform != null)
        {
            _front.Renderer.forceRenderingOff = HideBall;
            if (JumpOffset != Vector3.zero)
            {
                _front.Transform.localPosition += JumpOffset;
                _front.Transform.localRotation = JumpTurn * _front.Transform.localRotation;
            }
        }
        if (_rolling) Place(_back, middle, diameter, size);

        float orbits = Mathf.Max(Mathf.Lerp(1f, OrbitSize, amount) * Mathf.SmoothStep(0f, 1f, _fold), 0.001f);
        SetOrbits(GoldOrbits, middle, orbits);
        SetOrbits(GreyOrbits, middle, orbits);

        SetPodium(amount);
        if (Beam != null)
        {
            float width = Mathf.Lerp(_beamSize.x, BeamWidth, amount);
            Beam.transform.localScale = new Vector3(width, _beamSize.y, width);
        }
    }

    // it really rolls: the turn is the distance divided by the radius. At X = 0 it is upright, whatever the distance was
    private static void Place(Ball ball, Vector3 middle, float diameter, float size)
    {
        if (ball.Transform == null) return;
        float turn = -ball.X / Mathf.Max(diameter * 0.5f, 0.01f) * Mathf.Rad2Deg;
        ball.Transform.localPosition = middle + new Vector3(ball.X, 0f, 0f);
        ball.Transform.localRotation = Quaternion.AngleAxis(turn, Vector3.forward) * Quaternion.AngleAxis(ball.Yaw, Vector3.up);
        ball.Transform.localScale = Vector3.one * Mathf.Max(diameter * size, 0.001f);
    }

    private static void SetOrbits(Transform orbits, Vector3 middle, float size)
    {
        if (orbits == null) return;
        orbits.localPosition = middle;
        orbits.localScale = Vector3.one * size;
    }

    // the podium is 1 unit high in the prefab: its scale is its height
    private void SetPodium(float amount)
    {
        if (Podium == null) return;
        float height = Mathf.Lerp(PodiumFlat, Mathf.Max(PodiumTop - _podiumBase, PodiumFlat), amount);
        Podium.localScale = new Vector3(1f, height, 1f);
    }

    // Unity's shader clock stops with the game: the shop sends its own. It is kept after closing, so nothing jumps
    private void SendClock(float amount)
    {
        _block.Clear();
        _block.SetFloat(ExtraTimeId, _clock);
        if (_front.Renderer != null) _front.Renderer.SetPropertyBlock(_block);
        if (_back.Renderer != null) _back.Renderer.SetPropertyBlock(_block);

        if (!_goldShown)
        {
            _block.SetFloat(FlickerId, GameSettings.Flashes ? 1f : 0f);
            foreach (Renderer renderer in _grey) renderer.SetPropertyBlock(_block);
        }

        if (Beam == null) return;
        _block.SetFloat(StrengthId, Mathf.Lerp(_beamStrength, BeamStrength, amount));
        Beam.SetPropertyBlock(_block);
    }
}
