using Elemento.Audio;
using UnityEngine;
using UnityEngine.VFX;

// DustPlumes: the dead machine draws its music in the dark. On some lonely notes, and on the first beat of some bars,
// a FAR prop lets out a plume of tiny glowing specks: a row of columns, like one moment of a 3D music spectrogram.
// It is the far sister of MusicFlash, which only lights props that are 12 to 40 units away.
//
// WHO DOES WHAT
//   this script = when, which prop, how many specks, what color. It sends ONE event per plume to the graph.
//   VFX_DustPlume (VFX Graph) = everything that moves, on the graphics card. Nothing is created in the scene, no garbage.
//
// AT THE CLIMAX the color goes from Plume Color to the Climax Tint of TutorialLightDirector, and every far prop
// that the light wave passes lets out one plume. When the camera leaves for the title, nothing new starts and the rest fades.
//
// SAFETY: a plume is never a flash. Each speck needs at least 0.25 s to light up, and the part of the screen is shared with
// MusicFlash and ElectricArcs (a quarter at most). Menu option "Flashes" OFF = half the brightness, half the speed.
//
// MORE / LESS: Note Chance and Bar Chance = how often. Specks, Height, Plume Color = how strong.
[DefaultExecutionOrder(-5)]   // after MusicFlash, before TutorialLightDirector (which sends the glow of the prop to the shader)
[RequireComponent(typeof(VisualEffect))]
[DisallowMultipleComponent]
public class DustPlumes : MonoBehaviour
{
    public MusicFlash Flash;
    public TutorialLightDirector Lights;
    [Tooltip("Optional: the ceremony at the end of the level (climax color, plumes with the wave, silence for the title).")]
    public PowerUnlockCeremony Ceremony;

    [Header("How often")]
    [Tooltip("Chance that a lonely note of the music makes a plume.")]
    [Range(0f, 1f)] public float NoteChance = 0.5f;
    [Tooltip("Chance that the first beat of a bar makes a plume.")]
    [Range(0f, 1f)] public float BarChance = 0.25f;
    [Tooltip("No plume before the ball passed this X: the start of the level stays dead. (The lonely notes only join the music at X 110, so before that only the bars make plumes.)")]
    public float FirstPlumeX = 20f;

    [Header("Which props")]
    [Tooltip("Only props farther from the ball than this (depth counts).")]
    [Min(0f)] public float MinDistance = 40f;
    [Tooltip("Bigger things (the floor grids) are never picked.")]
    [Min(1f)] public float MaxPropSize = 70f;
    [Tooltip("At least this part of the plume must be on the screen.")]
    [Range(0.1f, 1f)] public float MinVisible = 0.6f;

    [Header("The plume")]
    [Tooltip("Number of specks: X for a narrow prop, Y for a wide one.")]
    public Vector2Int Specks = new Vector2Int(300, 2000);
    [Tooltip("Life of a speck in seconds, between X and Y. Never under 1: the light must rise softly.")]
    public Vector2 Life = new Vector2(1f, 2.5f);
    [Tooltip("Size of a speck (world units), between X and Y. Never smaller than one pixel on the screen, but then dimmer.")]
    public Vector2 SpeckSize = new Vector2(0.03f, 0.12f);
    [Tooltip("How high the quiet columns (X) and the loud columns (Y) climb above the prop (world units).")]
    public Vector2 Height = new Vector2(6f, 24f);
    [Tooltip("Width of the plume, as a part of the prop's width (left-right and front-back). 1 = as wide as the prop.")]
    [Range(0.1f, 2f)] public float Width = 0.6f;
    [Tooltip("The specks leave one after the other during this time (seconds), so the plume grows.")]
    [Range(0f, 1.5f)] public float Spread = 0.5f;
    [Tooltip("The slow push on the specks: up (Y) and back (Z).")]
    public Vector3 Drift = new Vector3(0f, 0.8f, 2f);
    [Tooltip("The most specks alive at the same time. Must be the same number as Capacity in the Initialize block of the graph.")]
    [Min(1000)] public int Capacity = 20000;

    [Header("Light")]
    [Tooltip("Cold cyan-white. Above 1 = it blooms.")]
    [ColorUsage(false, true)] public Color PlumeColor = new Color(1.5f, 2.9f, 3.5f, 1f);
    [Tooltip("Brightness of all the specks, also the living ones.")]
    [Range(0f, 1f)] public float Brightness = 1f;
    [Tooltip("A big soft cloud of light around the specks. 0 = only dry specks.")]
    [Range(0f, 0.03f)] public float Haze = 0.015f;
    [Tooltip("Faint glow of the prop under its plume. 1 = the Flicker Color of TutorialLightDirector. 0 = none.")]
    [Range(0f, 0.3f)] public float PropGlow = 0.05f;
    [Tooltip("Seconds until that glow is gone.")]
    [Min(0.5f)] public float GlowTime = 2f;

    [Header("Climax")]
    [Tooltip("Seconds to go from the Plume Color to the Climax Tint.")]
    [Min(0.01f)] public float ClimaxBlendTime = 1f;
    [Tooltip("The camera is very far then: the specks are this much bigger.")]
    [Range(1f, 6f)] public float ClimaxSpeckScale = 3f;
    [Tooltip("The living plumes fade in this time when the camera leaves for the title (seconds).")]
    [Range(0.2f, 1.5f)] public float TitleFade = 0.8f;

    [Header("Option Flashes OFF")]
    [Range(0f, 1f)] public float SoftBrightness = 0.5f;
    [Tooltip("Speed of the specks, 1 = normal.")]
    [Range(0.1f, 1f)] public float SoftSpeed = 0.5f;

    [Header("Live readout")]
    [Tooltip("Last plume compared to its sound, in milliseconds. Above 0 = the plume was late.")]
    [SerializeField] private float _lastOffsetMs;
    [SerializeField] private int _count;
    public float LastOffsetMs => _lastOffsetMs;
    public int Count => _count;                       // plumes since the start
    public Vector3 LastPlace { get; private set; }    // the middle of the last plume
    public float ScreenShare { get; private set; }    // the part of the screen of the living plumes (MusicFlash counts it too)
    public int Living { get; private set; }           // specks alive, at most (the graph knows the real number)

    // One plume that is still alive
    private struct Plume
    {
        public float TimeLeft;
        public float Share;
        public int Specks;
    }

    private const float GlowRise = 0.35f;     // seconds
    private const float GlowSwitch = 0.25f;   // seconds for the glow to leave a prop when another one takes it

    private static readonly int PlumeEventId = Shader.PropertyToID("OnPlume");
    private static readonly int PositionId = Shader.PropertyToID("position");
    private static readonly int ColorId = Shader.PropertyToID("color");
    private static readonly int StrengthId = Shader.PropertyToID("alpha");
    private static readonly int CountId = Shader.PropertyToID("spawnCount");
    private static readonly int PropSizeId = Shader.PropertyToID("propSize");
    private static readonly int SeedId = Shader.PropertyToID("plumeSeed");

    private static readonly int LifeId = Shader.PropertyToID("Life");
    private static readonly int SpeckSizeId = Shader.PropertyToID("SpeckSize");
    private static readonly int HeightId = Shader.PropertyToID("Height");
    private static readonly int SpreadId = Shader.PropertyToID("Spread");
    private static readonly int DriftId = Shader.PropertyToID("Drift");
    private static readonly int HazeId = Shader.PropertyToID("Haze");
    private static readonly int BrightnessId = Shader.PropertyToID("Brightness");

    // set by PowerOnWave: xyz = where it starts, w = how far it is now / x = it is running
    private static readonly int WaveId = Shader.PropertyToID("_ElementoWave");
    private static readonly int WaveLookId = Shader.PropertyToID("_ElementoWaveLook");

    private VisualEffect _effect;
    private VFXEventAttribute _event;         // created once, filled again for each plume
    private Camera _camera;
    private Transform _ball;
    private MusicFlash.Prop[] _props;         // found once at the start
    private bool[] _reached;                  // the props the light wave already passed
    private int _last = -1;
    private bool _ready;
    private bool _awake;                      // the ball passed First Plume X once

    private readonly Plume[] _plumes = new Plume[64];
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    private bool _climax;
    private float _sinceClimax;
    private float _thinner = 1f;              // at the climax the plumes get fewer specks, so there are enough for all the props
    private float _titleAt = float.MaxValue;  // seconds after the climax
    private float _fade = 1f;

    private int _glowSlot = -1;
    private int _glowProp = -1;               // the prop that glows now
    private int _glowNext = -1;               // the prop of the last plume
    private float _glowAge;
    private float _glow;

    private void Start()
    {
        _effect = GetComponent<VisualEffect>();
        _camera = CameraView.GameCamera();

        if (Flash == null || Flash.Engine == null || Lights == null || Lights.Player == null || _camera == null || _effect.visualEffectAsset == null)
        {
            Debug.LogWarning("DustPlumes: Flash, Lights, the graph or the game camera is missing, no dust plumes.", this);
            enabled = false;
            return;
        }

        _ball = Lights.Player.transform;
        _event = _effect.CreateVFXEventAttribute();
        _props = MusicFlash.FindProps(MaxPropSize);
        _reached = new bool[_props.Length];
        _glowSlot = Lights.ReserveFlash();
        SendLook();
        _ready = true;
    }

    private void OnEnable()
    {
        if (Flash != null && Flash.Engine != null)
        {
            Flash.Engine.OnLayerHeard += OnLayerHeard;
            Flash.Engine.OnBarHeard += OnBarHeard;
        }
        if (Ceremony != null) Ceremony.OnClimax.AddListener(OnClimax);
    }

    private void OnDisable()
    {
        if (Flash != null && Flash.Engine != null)
        {
            Flash.Engine.OnLayerHeard -= OnLayerHeard;
            Flash.Engine.OnBarHeard -= OnBarHeard;
        }
        if (Ceremony != null) Ceremony.OnClimax.RemoveListener(OnClimax);
        if (_ready) Lights.SetFlash(_glowSlot, Vector3.zero, 0f, Vector3.zero, 0f);   // never leave a light on
    }

    // ------------------------------------------------------------------
    // WHEN
    // ------------------------------------------------------------------
    private void OnLayerHeard(int layer, double heardAt)
    {
        if (layer == Flash.NoteLayer && Random.value < NoteChance) TryPlume(heardAt);
    }

    private void OnBarHeard(double heardAt)
    {
        if (Random.value < BarChance) TryPlume(heardAt);
    }

    private void OnClimax()
    {
        _climax = true;
        _sinceClimax = 0f;

        // the same sum as in PowerUnlockCeremony: what happens between the climax and the move to the title
        float beforeTitle = Ceremony.ClimaxTime + Ceremony.HoldTime;
        if (Ceremony.RevealView != null)
            beforeTitle = Mathf.Max(beforeTitle, Ceremony.RevealDelay + Ceremony.RevealMoveTime + Ceremony.RevealHoldTime);
        _titleAt = Ceremony.Title != null ? beforeTitle : float.MaxValue;

        // almost all the far props answer in the same few seconds: each plume gets its part of what the graph can hold
        float total = 1f;
        for (int i = 0; _ready && i < _props.Length; i++)
        {
            if ((_props[i].Middle - _ball.position).sqrMagnitude >= MinDistance * MinDistance) total += SpecksFor(_props[i]);
        }
        _thinner = Mathf.Min(1f, Capacity * 0.95f / total);
    }

    private bool TitleStarted => _climax && _sinceClimax >= _titleAt - 0.05f;

#if UNITY_EDITOR
    [ContextMenu("Test in Play mode: one plume now")]
    private void TestPlume()
    {
        TryPlume(Flash.Engine.AudioClock);
    }

    [ContextMenu("Test in Play mode: one plume now", true)]
    private bool CanTest()
    {
        return Application.isPlaying && _ready;
    }
#endif

    // ------------------------------------------------------------------
    // WHERE
    // ------------------------------------------------------------------
    // One plume on a random far prop of the screen. False = no prop fits now.
    public bool TryPlume(double heardAt)
    {
        if (!_awake || TitleStarted || Time.timeScale < 0.01f) return false;   // nothing behind the pause menu

        float free = Flash.FreeScreen();
        Vector3 ball = _ball.position;
        int chosen = -1;
        int count = 0;
        float share = 0f;
        MusicFlash.Prop place = default;

        for (int i = 0; i < _props.Length; i++)
        {
            if (i == _last || (_props[i].Middle - ball).sqrMagnitude < MinDistance * MinDistance) continue;

            float size = BestPlace(_props[i], out MusicFlash.Prop box);
            if (size <= 0f || size > free) continue;

            count++;
            if (Random.Range(0, count) != 0) continue;   // all of them have the same chance
            chosen = i;
            place = box;
            share = size;
        }

        if (chosen < 0) return false;

        Send(chosen, place, share, Capacity - Living);
        _lastOffsetMs = (float)((Flash.Engine.AudioClock + Time.unscaledDeltaTime - heardAt) * 1000.0);   // this picture is seen one frame later
        return true;
    }

    // The place a plume takes, when its foot is at this height of the prop (1 = the top, -1 = the bottom)
    private MusicFlash.Prop PlumeBox(in MusicFlash.Prop prop, float height)
    {
        float tall = Height.y * 0.4f;   // half of it: few specks go to the very top
        return new MusicFlash.Prop
        {
            Middle = prop.Middle + new Vector3(0f, prop.HalfSize.y * height + tall, 0f),
            HalfSize = new Vector3(prop.HalfSize.x, tall, prop.HalfSize.z)
        };
    }

    // The far props are often taller than the screen, or half hidden by the level: the plume starts where we see it best.
    // Returns the part of the screen it covers, 0 = it cannot be seen.
    private float BestPlace(in MusicFlash.Prop prop, out MusicFlash.Prop best)
    {
        float bestSeen = 0f;
        float share = 0f;
        best = default;

        for (float height = 0.7f; height > -0.9f; height -= 0.3f)
        {
            MusicFlash.Prop box = PlumeBox(prop, height);
            float size = Flash.ScreenShare(box, MinVisible);
            if (size <= 0f) continue;

            float seen = size * NotHidden(box);
            if (seen <= bestSeen * 1.02f) continue;   // as good = the higher one

            bestSeen = seen;
            share = size;
            best = box;
        }
        return share;
    }

    // The part of a plume that no wall of the level hides: 0.5, 0.75 or 1. Less than half = 0.
    private float NotHidden(in MusicFlash.Prop box)
    {
        Vector3 eye = _camera.transform.position;
        int clear = 0;

        for (int i = 0; i < 4; i++)
        {
            Vector3 point = box.Middle;
            point.x += box.HalfSize.x * (i < 2 ? -0.5f : 0.5f);
            point.y += box.HalfSize.y * (i % 2 == 0 ? -0.5f : 0.5f);
            if (!WallBetween(eye, point)) clear++;
        }
        return clear < 2 ? 0f : clear / 4f;
    }

    // The slopes are big solid shapes that are not drawn (their renderer is off): we see through them, so they do not count.
    private bool WallBetween(Vector3 eye, Vector3 point)
    {
        Vector3 way = point - eye;
        int hits = Physics.RaycastNonAlloc(eye, way, _hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits; i++)
        {
            bool drawn = !_hits[i].collider.TryGetComponent(out MeshRenderer look) || look.enabled;
            if (drawn) return true;
        }
        return false;
    }

    // The light wave of the climax: each far prop it passes lets out one plume
    private void FollowWave()
    {
        if (Shader.GetGlobalVector(WaveLookId).x < 0.5f) return;

        Vector4 wave = Shader.GetGlobalVector(WaveId);
        Vector3 ball = _ball.position;

        for (int i = 0; i < _props.Length; i++)
        {
            if (_reached[i] || Vector3.Distance(_props[i].Middle, wave) > wave.w) continue;
            if ((_props[i].Middle - ball).sqrMagnitude < MinDistance * MinDistance) { _reached[i] = true; continue; }

            // not enough room on the screen or in the graph: this prop waits for the next frames
            MusicFlash.Prop box = PlumeBox(_props[i], 0.7f);
            float share = Flash.ScreenShare(box, 0.01f);
            int room = Capacity - Living;
            if (share > Flash.FreeScreen() || room < 100) continue;

            _reached[i] = true;
            Send(i, box, share, room);
        }
    }

    // ------------------------------------------------------------------
    // ONE PLUME
    // ------------------------------------------------------------------
    private void Send(int index, in MusicFlash.Prop box, float share, int room)
    {
        int slot = 0;
        for (int i = 1; i < _plumes.Length; i++)
        {
            if (_plumes[i].TimeLeft < _plumes[slot].TimeLeft) slot = i;
        }

        MusicFlash.Prop prop = _props[index];
        int specks = Mathf.Min(Mathf.RoundToInt(SpecksFor(prop) * _thinner), room);

        Color dark = PlumeColor;
        Color lit = Lights.ClimaxTint * Lights.ClimaxBrightness;
        Color color = _climax ? Color.Lerp(dark, lit, _sinceClimax / ClimaxBlendTime) : dark;

        SendLook();
        _event.SetVector3(PositionId, box.Middle + Vector3.down * box.HalfSize.y);   // its foot
        _event.SetVector3(PropSizeId, new Vector3(prop.HalfSize.x * 2f * Width, prop.HalfSize.y * 2f, prop.HalfSize.z * 2f * Width));   // the graph spreads the specks over X and Z of this
        _event.SetVector3(ColorId, new Vector3(color.r, color.g, color.b));
        _event.SetFloat(StrengthId, 1f);
        _event.SetFloat(SeedId, Random.value);
        _event.SetFloat(CountId, specks);
        _effect.SendEvent(PlumeEventId, _event);

        _plumes[slot] = new Plume { TimeLeft = Mathf.Max(Life.x, Life.y) + Spread, Share = share, Specks = specks };
        Living += specks;
        ScreenShare += share;

        _last = index;
        _glowNext = index;
        _glowAge = 0f;
        LastPlace = box.Middle;
        _count++;
    }

    // A wide prop gets more specks
    private float SpecksFor(in MusicFlash.Prop prop)
    {
        return Mathf.Lerp(Specks.x, Specks.y, Mathf.InverseLerp(6f, 18f, prop.HalfSize.x * 2f));
    }

    // The numbers of the Inspector go to the graph, so they can be tuned while the game runs
    private void SendLook()
    {
        float bigger = _climax ? Mathf.Lerp(1f, ClimaxSpeckScale, _sinceClimax / ClimaxBlendTime) : 1f;
        _effect.SetVector2(LifeId, new Vector2(Mathf.Max(1f, Life.x), Mathf.Max(1f, Life.y)));   // under 1 s the light would rise too fast
        _effect.SetVector2(SpeckSizeId, SpeckSize * bigger);
        _effect.SetVector2(HeightId, Height);
        _effect.SetFloat(SpreadId, Spread);
        _effect.SetVector3(DriftId, Drift);
        _effect.SetFloat(HazeId, Haze);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        if (!_ready) return;
        if (_ball.position.x >= FirstPlumeX) _awake = true;

        bool soft = !GameSettings.Flashes;
        float speed = soft ? SoftSpeed : 1f;
        float dt = Time.deltaTime * speed;       // the time of the plumes

        if (_climax) _sinceClimax += Time.deltaTime;
        if (TitleStarted) _fade = Mathf.MoveTowards(_fade, 0f, Time.deltaTime / TitleFade);
        else if (_climax) FollowWave();

        _effect.playRate = speed;
        _effect.SetFloat(BrightnessId, Brightness * _fade * (soft ? SoftBrightness : 1f));

        CountLiving(dt);
        Glow(dt, soft ? SoftBrightness : 1f);
    }

    private void CountLiving(float dt)
    {
        int specks = 0;
        float share = 0f;

        for (int i = 0; i < _plumes.Length; i++)
        {
            if (_plumes[i].TimeLeft <= 0f) continue;
            _plumes[i].TimeLeft -= dt;
            if (_plumes[i].TimeLeft <= 0f) continue;
            specks += _plumes[i].Specks;
            share += _plumes[i].Share;
        }
        Living = specks;
        ScreenShare = share;
    }

    // The far prop glows faintly under its plume. There is one light: it leaves the old prop softly before it goes to the new one.
    private void Glow(float dt, float strength)
    {
        if (_glowNext < 0) return;

        _glowAge += dt;
        float wanted = 0f;
        if (_glowProp == _glowNext)
        {
            float down = Mathf.Clamp01(1f - (_glowAge - GlowRise) / GlowTime);
            wanted = Mathf.Clamp01(_glowAge / GlowRise) * down * down;
        }

        _glow = Mathf.MoveTowards(_glow, wanted, dt / GlowSwitch);
        if (_glow <= 0f && _glowProp != _glowNext)
        {
            _glowProp = _glowNext;
            _glowAge = 0f;
        }

        if (_glowProp < 0) return;
        MusicFlash.Prop prop = _props[_glowProp];
        Lights.SetFlash(_glowSlot, prop.Middle, 0f, prop.HalfSize * Flash.PropRadius, PropGlow * _glow * _fade * strength);
    }
}
