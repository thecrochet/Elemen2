using System;
using System.Collections.Generic;
using UnityEngine;

// The scene of the skin shop while it is open: the big ball on its podium, the next ball that rolls in on the rail,
// the missing pieces of a skin that is not bought (ShopFlaws), the beam. ShopTerminal drives it (Open, Choose, Move, Close): it does nothing by itself.
// Everything runs on the time given by the terminal, because the game is frozen (Time.timeScale = 0).
//
// It sits on the ShopKiosk, so the builder never erases the values below.
// Front of the shop = -Z, the rail goes along X.
// The gold orbits belong to the ball OUTSIDE (ShopPortal turns them): they fold away while the shop is open.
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

    [Header("Not bought: the missing pieces")]
    [Tooltip("How far the loose squares float above their place (ball radius = 1).")]
    [Range(0f, 0.3f)] public float LooseNear = 0.035f;
    [Tooltip("The 6 squares that are further away.")]
    [Range(0f, 0.6f)] public float LooseFar = 0.15f;
    [Tooltip("How much they go up and down (part of the distance above).")]
    [Range(0f, 1f)] public float LooseWave = 0.35f;
    [Tooltip("Some holes blink: times per second. Never with the option Flashes off.")]
    [Range(0f, 3f)] public float BlinkSpeed = 0.22f;
    [Tooltip("Seconds between two short glitches (about). 0 = never. Never with the option Flashes off.")]
    [Min(0f)] public float GlitchEvery = 1.1f;
    [Tooltip("How long one glitch lasts.")]
    [Range(0.02f, 0.5f)] public float GlitchTime = 0.1f;
    [Tooltip("Degrees the pieces jump.")]
    [Range(0f, 30f)] public float GlitchJump = 5f;
    [Tooltip("Units the ball shivers.")]
    [Range(0f, 0.2f)] public float GlitchShiver = 0.025f;

    [Header("The gold orbits of the ball outside")]
    [Tooltip("Seconds to fold away when the shop opens, and to come back when it closes.")]
    [Min(0.02f)] public float FoldTime = 0.18f;

    [Header("Links (made by the builder)")]
    public ShopPortal Portal;
    [Tooltip("The second ball. Its Mesh Renderer is off while nothing rolls.")]
    public Renderer RollBall;
    public Transform Podium;
    public Renderer Beam;
    [Tooltip("The 3 gold orbits.")]
    public Transform GoldOrbits;
    [Tooltip("The material of the holes (ShopPieces shader).")]
    public Material PiecesLook;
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
    public bool Still { get; set; }                     // nothing moves, not even the picture on the ball

    // the ball on the podium, as it is after Move
    public Transform BigBall => _front.Transform;
    public Material BallLook => _shown.Look;
    public ShopFlaws Flaws => _front.Flaws;
    public float Clock => _clock;

    // the big ball on its podium (world)
    public Vector3 BallPlace => transform.TransformPoint(new Vector3(_home.x, PodiumTop + BallSize * 0.5f, _home.z));

    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");

    private struct Skin
    {
        public int Key;         // which skin
        public string Id;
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
        public ShopFlaws Flaws;
    }

    private Ball _front, _back;
    private Skin _shown, _next, _last;
    private bool _rolling, _hurry, _waiting;
    private float _roll;        // 0 to 1, in time
    private int _way;           // -1 = the balls move to the left (down the list)
    private float _distance;
    private float _fold = 1f;   // 0 = the orbits are folded away

    private readonly Dictionary<int, ShopCells> _cells = new Dictionary<int, ShopCells>();   // the holes of each skin already seen
    private bool _goldShown = true;
    private readonly Dictionary<Material, Material> _afterBeam = new Dictionary<Material, Material>();
    private bool _flashes;
    private float _nextGlitch;
    private Vector3 _shiver;

    private bool _closing;
    private bool _changing;     // the ball goes back to the worn skin during the flight back
    private Material _closeLook;

    private Vector3 _home;      // the closed look, read from the prefab
    private float _homeSize, _podiumBase;
    private Vector3 _beamSize;
    private float _beamStrength;
    private float _clock;
    private MaterialPropertyBlock _block, _holesBlock;
    private Renderer[] _gold = Array.Empty<Renderer>();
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
        _holesBlock = new MaterialPropertyBlock();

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
        if (PiecesLook != null)
        {
            if (_front.Transform != null) _front.Flaws = new ShopFlaws(_front.Transform, PiecesLook);
            if (_back.Transform != null) _back.Flaws = new ShopFlaws(_back.Transform, PiecesLook);
        }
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
        if (GoldOrbits != null) _gold = GoldOrbits.GetComponentsInChildren<Renderer>(true);
        ShowOrbits(true);

        if (_front.Renderer == null || _back.Renderer == null)
            Debug.LogWarning("ShopStage: Portal, its Display Ball or Roll Ball is missing. Run GameObject > Elemento > Hub > Skin Shop.", this);
        if (PiecesLook == null)
            Debug.LogWarning("ShopStage: Pieces Look is missing, skins that are not bought look whole. Run GameObject > Elemento > Hub > Skin Shop Buying Animation.", this);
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
        foreach (ShopCells cells in _cells.Values) cells.Destroy();
        foreach (Material copy in _afterBeam.Values) Destroy(copy);
    }

    private void OnDisable()
    {
        if (Portal != null && Portal.Shop != null) Portal.Shop.GiveBack(true);
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    public void Open(int key, string id, int place, Material look, bool owned)
    {
        Prepare();
        IsOpen = true;
        _flashes = GameSettings.Flashes;
        _nextGlitch = _clock + GlitchEvery;
        _closing = _changing = false;
        _rolling = _waiting = _hurry = false;
        _fold = 1f;
        _shown = new Skin { Key = key, Id = id, Place = place, Look = look, Owned = owned };

        if (_front.Transform != null) _front.Yaw = _front.Transform.localEulerAngles.y;
        Dress(ref _front, _shown);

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
        if (!_changing && _front.Flaws != null) _front.Flaws.Dress(null, null);   // bought a moment ago: it is whole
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
        if (_front.Flaws != null) _front.Flaws.Dress(null, null);
        if (_back.Flaws != null) _back.Flaws.Dress(null, null);
        _front.X = 0f;
        _fold = 1f;
        ShowOrbits(true);
        Pose(0f, 1f);
        SendClock(0f);
    }

    // ------------------------------------------------------------------
    // CHOOSE A SKIN
    // ------------------------------------------------------------------
    public void Choose(int key, string id, int place, Material look, bool owned)
    {
        if (!IsOpen || _closing) return;
        Skin wanted = new Skin { Key = key, Id = id, Place = place, Look = look, Owned = owned };

        if (!_rolling)
        {
            if (key != _shown.Key)
            {
                StartRoll(wanted);
                return;
            }
            // the same ball: it was bought, or its place in the list changed
            bool changed = _shown.Owned != owned;
            _shown = wanted;
            if (changed) Dress(ref _front, wanted);
            return;
        }

        int way = place > _shown.Place ? -1 : 1;
        if (key == _next.Key)
        {
            bool changed = _next.Owned != owned;
            _next = wanted;
            _waiting = _hurry = false;
            if (changed) Dress(ref _back, wanted);
        }
        else if (_roll < SwapUntil && way == _way && key != _shown.Key)
        {
            _next = wanted;                           // still out of the picture: nobody sees the change
            _waiting = _hurry = false;
            Dress(ref _back, wanted);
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
            Dress(ref _front, wanted);
            return;
        }

        _next = wanted;
        _way = wanted.Place > _shown.Place ? -1 : 1;
        _roll = 0f;
        _rolling = true;
        _hurry = _waiting = false;
        _back.Yaw = 0f;                               // it arrives with its front to the player
        _back.X = -_way * _distance;
        Dress(ref _back, wanted);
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
        if (_back.Flaws != null) _back.Flaws.Dress(null, null);
        _shown = _next;
    }

    private void Dress(ref Ball ball, Skin skin)
    {
        if (ball.Renderer == null) return;
        ball.Renderer.enabled = skin.Look != null;
        if (skin.Look == null) return;
        Material look = AfterBeam(skin.Look);
        ball.Renderer.sharedMaterial = look;
        if (ball.Flaws != null) ball.Flaws.Dress(skin.Owned ? null : CellsOf(skin), look);
    }

    // The tree and the snowman are opaque: Unity draws them before the beam, which then washes out their colours.
    // Here they wear a copy that is drawn after it, like all the other skins
    private Material AfterBeam(Material look)
    {
        const int transparent = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (look.renderQueue >= transparent) return look;
        if (_afterBeam.TryGetValue(look, out Material copy)) return copy;
        copy = new Material(look) { name = look.name + " (after the beam)", renderQueue = transparent };
        _afterBeam.Add(look, copy);
        return copy;
    }

    // made the first time the skin is shown, then kept. Which holes: "Hole Pattern" of the skin, in the Skin Catalog
    private ShopCells CellsOf(Skin skin)
    {
        if (_cells.TryGetValue(skin.Key, out ShopCells cells)) return cells;
        SkinCatalog catalog = Portal != null && Portal.Shop != null ? Portal.Shop.Catalog : null;
        int pattern = catalog != null && skin.Key >= 0 && skin.Key < catalog.Count ? catalog.Skins[skin.Key].HolePattern : 0;
        cells = new ShopCells(skin.Id, pattern);
        _cells.Add(skin.Key, cells);
        return cells;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    // amount = 0 closed, 1 open. spin = -1 to 1, by hand. outOfPicture = how far the next ball must start
    public void Move(float dt, float amount, float spin, float outOfPicture)
    {
        if (!IsOpen) return;
        if (Still) dt = 0f;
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

        FoldOrbits(dt, amount);
        MoveFlaws();

        float size = 1f;
        if (_changing)
        {
            // the flight back: it shrinks to nothing, changes skin, and grows again
            size = Mathf.Abs(amount * 2f - 1f);
            if (amount < 0.5f && _front.Renderer != null && _front.Renderer.sharedMaterial != _closeLook)
            {
                _front.Renderer.enabled = true;
                _front.Renderer.sharedMaterial = _closeLook;
                if (_front.Flaws != null) _front.Flaws.Dress(null, null);
            }
        }

        Pose(amount, size);
        SendClock(amount);
    }

    // away while the shop is open. On the way back they open again as the ball gets small
    private void FoldOrbits(float dt, float amount)
    {
        bool away = !(_closing && amount < 0.6f);
        _fold = Mathf.MoveTowards(_fold, away ? 0f : 1f, dt / Mathf.Max(FoldTime, 0.02f));
        if (_goldShown != _fold > 0f) ShowOrbits(_fold > 0f);
        if (_fold > 0f) Turn(GoldOrbits, dt);
    }

    // the loose squares float. From time to time, a very short glitch
    private void MoveFlaws()
    {
        bool glitch = _flashes && GlitchEvery > 0f && _clock >= _nextGlitch;
        if (glitch && _clock >= _nextGlitch + GlitchTime)
        {
            glitch = false;
            _nextGlitch = _clock + GlitchEvery * (0.6f + 0.8f * Mathf.PerlinNoise(_clock * 3.7f, 0.5f));
        }
        if (HideBall) glitch = false;

        int beat = glitch ? Mathf.FloorToInt(_clock * 20f) : 0;   // it jumps twice in one glitch
        bool flawed = _front.Flaws != null && _front.Flaws.Cells != null;
        _shiver = glitch && flawed && !_rolling ? new Vector3(Mathf.Sin(beat * 12.9f), Mathf.Sin(beat * 7.3f) * 0.5f, 0f) * GlitchShiver : Vector3.zero;

        MoveFlaws(_front.Flaws, glitch, beat);
        if (_rolling) MoveFlaws(_back.Flaws, glitch, beat + 3);
    }

    private void MoveFlaws(ShopFlaws flaws, bool glitch, int beat)
    {
        if (flaws != null) flaws.Move(_clock, LooseNear, LooseFar, LooseWave, glitch ? GlitchJump : 0f, beat);
    }

    // everything ShopSynthesis moves is back to normal. Safe to call twice
    public void Calm()
    {
        HideBall = false;
        JumpOffset = Vector3.zero;
        JumpTurn = Quaternion.identity;
        _shiver = Vector3.zero;
        Still = false;
        Free(_front);
        Free(_back);
    }

    private static void Free(Ball ball)
    {
        if (ball.Renderer != null) ball.Renderer.forceRenderingOff = false;
        if (ball.Flaws != null) ball.Flaws.Hide(false, false, 0);
    }

    private void Turn(Transform orbits, float dt)
    {
        if (orbits == null) return;
        float speed = Portal != null ? Portal.OrbitSpeed : 30f;
        for (int i = 0; i < orbits.childCount; i++)
            orbits.GetChild(i).Rotate(0f, (i % 2 == 0 ? speed : -speed) * dt, 0f, Space.Self);
    }

    private void ShowOrbits(bool on)
    {
        _goldShown = on;
        foreach (Renderer renderer in _gold) renderer.enabled = on;
    }

    private void Pose(float amount, float size)
    {
        float diameter = Mathf.Lerp(_homeSize, BallSize, amount);
        Vector3 middle = Vector3.Lerp(_home, new Vector3(_home.x, PodiumTop + BallSize * 0.5f, _home.z), amount);

        Place(_front, middle, diameter, size);
        if (_front.Transform != null)
        {
            _front.Renderer.forceRenderingOff = HideBall;
            _front.Transform.localPosition += _shiver;
            if (JumpOffset != Vector3.zero)
            {
                _front.Transform.localPosition += JumpOffset;
                _front.Transform.localRotation = JumpTurn * _front.Transform.localRotation;
            }
        }
        if (_rolling) Place(_back, middle, diameter, size);

        SetOrbits(GoldOrbits, middle, Mathf.Max(Mathf.SmoothStep(0f, 1f, _fold), 0.001f));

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

        SendClock(_front.Flaws);
        if (_rolling) SendClock(_back.Flaws);

        if (Beam == null) return;
        _block.SetFloat(StrengthId, Mathf.Lerp(_beamStrength, BeamStrength, amount));
        Beam.SetPropertyBlock(_block);
    }

    private void SendClock(ShopFlaws flaws)
    {
        if (flaws != null) flaws.SendClock(_block, _holesBlock, _clock, _flashes ? 1f : 0f, BlinkSpeed);
    }
}
