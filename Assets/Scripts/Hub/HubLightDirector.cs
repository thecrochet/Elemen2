using System;
using System.Collections.Generic;
using Elemento.Audio;
using UnityEngine;

// HubLightDirector: makes the hub dark, and brings it back to life one world at a time. One per scene, ONLY in HUB.unity.
// It drives the same dark mode of the NeonGrid shader as TutorialLightDirector (which stays tutorial-only: it follows a route).
//
// What lights the hub:
//   1) the LOBBY LIGHT: low at the start, a little higher with every opened world. It lights everything that has no light of its own.
//   2) the ZONES: each world chip has its own light, sent by its HubSocketGlow (0 until its HubLock opens).
//   3) the HALO around the ball: always on.
//   4) 8 short lights, shared out like this: music 3, conductor pads 2, electric arcs 2, burst when a world opens 1.
//
// THE REVEAL: behind the title the hub already has its real light, as the save says, but a MASK in NeonGrid and Lava covers it: only
// a faint light is left. When the player goes in, a circle of light leaves the ball and uncovers everything: the grid of the floors
// first, then the blocks. Only the circle changes, so the light never dips or jumps. Nothing is saved, HubLock is never touched.
// TitleScreen gives the time of the long version (SetRevealTime). RevealShort() = the short one. With no reveal the mask is off.
// TO TUNE IT: in Play mode, context menu "Test reveal (long)" / "Test reveal (short)".
//
// TO TEST: press Play, then move "Test Opened Worlds" (0 to 5). -1 = the real number.
[DefaultExecutionOrder(10)]   // its LateUpdate runs after the scripts that ask for light
[DisallowMultipleComponent]
public class HubLightDirector : MonoBehaviour
{
    // Who uses which of the 8 lights of NeonGrid.shader
    public enum FlashUse { Music, Conductor, Arc, Burst }

    private const int FlashCount = 8;   // the size of the arrays in NeonGrid.shader: change both or none
    private static readonly int[] FirstSlot = { 0, 3, 5, 7 };
    private static readonly int[] SlotCount = { 3, 2, 2, 1 };

    public static HubLightDirector Instance { get; private set; }

    [Tooltip("The ball. Found by itself if empty.")]
    public CC_ELEMENTO Player;
    [Tooltip("The 5 locks. Found by themselves if empty.")]
    public HubLock[] Locks;

    [Header("Lobby (world light, 0 to 1)")]
    [Tooltip("No world opened yet: only a dim glow.")]
    [Range(0f, 1f)] public float LobbyLight = 0.06f;
    [Tooltip("All the worlds opened.")]
    [Range(0f, 1f)] public float LobbyLightAlive = 0.9f;
    [Tooltip("Seconds for the lobby and the sky to follow when a world opens.")]
    [Min(0.1f)] public float RiseTime = 3f;

    [Header("Behind the title and the menus (the faint hub)")]
    [Tooltip("While the title screen is up, the hub is lit at least this much (0 to 1, same scale as 'Alive'). Never saved. 0 = off: the hub is dark.")]
    [Range(0f, 1f)] public float TitleMinimumAlive = 0f;
    [Tooltip("Seconds to fall back to the real light once the player gets control (only with a Title Minimum Alive).")]
    [Min(0.05f)] public float TitleFadeBack = 1f;
    [Tooltip("How much of Lobby Light stays behind the title.")]
    [Range(0f, 1f)] public float TitleLobby = 0.17f;
    [Tooltip("The faint grid of the floors is multiplied by this when the camera is close to the ball (it grows during the way down). Seen from close the same grid looks darker: this keeps the floor at one level. The blocks do not change.")]
    [Range(1f, 20f)] public float FaintUpClose = 12f;
    [Tooltip("The same for the 5 worlds, opened or not (they are far away, so they need more than the lobby).")]
    [Range(0f, 3f)] public float TitleWorlds = 0.3f;
    [Tooltip("How much of the aurora and of the floating specks stays behind the title.")]
    [Range(0f, 1f)] public float TitleSky = 0.25f;
    [Tooltip("How much of the background props stays behind the title (the glow of the horizon, the dust, the pillars).")]
    [Range(0f, 1f)] public float TitleBackground = 0.05f;

    [Header("The reveal: a circle of light leaves the ball")]
    [Tooltip("Seconds after an entry is chosen. The camera should be close to the ball (TitleScreen > Low Point Time).")]
    [Min(0f)] public float RevealBurstTime = 1.15f;
    [Tooltip("Seconds for the circle to reach the last blocks.")]
    [Min(0.1f)] public float RevealLength = 2.45f;
    [Tooltip("How far the circle goes (world units). It must pass the farthest props, or they appear all at once at the end.")]
    [Min(10f)] public float RevealReach = 480f;
    [Tooltip("1 = steady speed. 2 = slow at first, then faster and faster.")]
    [Range(1f, 4f)] public float RevealSpeedUp = 2.2f;
    [Tooltip("The blocks light up this far behind the grid of the floors (world units).")]
    [Min(0f)] public float BlockDelay = 20f;
    [Tooltip("Softness of the edge of the circle (world units).")]
    [Min(0.05f)] public float RevealEdge = 3f;
    [Tooltip("Length of the bright front (world units).")]
    [Min(0.1f)] public float FrontLength = 14f;
    [Tooltip("Strength of the bright front. Always 0 with Flashes off.")]
    [Range(0f, 12f)] public float FrontStrength = 5f;
    [ColorUsage(false, true)] public Color FrontColor = new Color(0.561f, 0.89f, 1f, 1f);
    [Tooltip("A closed world is seen this much while the front passes, then it is dark again. Always 0 with Flashes off.")]
    [Range(0f, 1f)] public float Glimpse = 0.12f;
    [Tooltip("The bright front on the blocks, compared to the front on the grid. Keep it low: the ring must stay the brightest.")]
    [Range(0f, 1f)] public float FrontOnBlocks = 0.2f;

    [Header("The reveal: the burst")]
    [Tooltip("Strength of the flash at the burst: on the ball, on the floor around it and in its halo. Always 0 with Flashes off.")]
    [Range(0f, 3f)] public float BurstFlash = 1f;
    [ColorUsage(false, true)] public Color BurstColor = new Color(1f, 0.82f, 0.4f, 1f);
    [Tooltip("The flash is almost gone after this time (seconds).")]
    [Min(0.05f)] public float BurstFlashTime = 0.35f;
    [Tooltip("How far the flash lights the floor (world units).")]
    [Min(0.1f)] public float BurstFlashRadius = 7f;

    [Header("The reveal: the ring on the floor")]
    [Tooltip("Brightness of the ring at the edge of the circle (Front Color). 0 = no ring. Always 0 with Flashes off.")]
    [Range(0f, 12f)] public float RingStrength = 4f;
    [Tooltip("Half the thickness of its line at the ball (world units).")]
    [Min(0.01f)] public float RingWidth = 0.065f;
    [Tooltip("It gets thicker by this much per unit travelled, so it stays visible far away.")]
    [Range(0f, 0.1f)] public float RingGrow = 0.012f;
    [Tooltip("The size of the circle at the burst (world units). Bigger than the ball, or the ring starts hidden under it.")]
    [Min(0f)] public float RingStart = 0.9f;

    [Header("Before the burst: the small glow around the ball")]
    [Tooltip("World units. The floor farther than this stays as faint as behind the menu.")]
    [Min(0.1f)] public float SmallGlowRadius = 2.2f;
    [Range(0f, 1f)] public float SmallGlowStrength = 0.4f;

    [Header("The short reveal (back from a level)")]
    [Tooltip("Seconds for the circle to reach the last blocks.")]
    [Min(0.1f)] public float ShortRevealLength = 0.85f;
    [Tooltip("It waits for smooth frames after the load, but never longer than this (real seconds).")]
    [Min(0f)] public float ShortMaxWait = 1.5f;

    [Header("The sound of the burst (Power On Wave)")]
    [Range(0f, 1f)] public float RevealVolume = 0.35f;
    [Tooltip("Back from a level.")]
    [Range(0f, 1f)] public float ShortRevealVolume = 0.2f;

    [Header("In the dark")]
    [Tooltip("Outlines of a world that is still closed. 0 = invisible, 0.01 = a silhouette you can guess, 1 = the normal look.")]
    [Range(0f, 0.3f)] public float FaintOutline = 0.01f;

    [Header("Halo around the ball (world units)")]
    [Min(0f)] public float HaloInner = 3f;
    [Min(0.1f)] public float HaloOuter = 9f;
    [Range(0f, 2f)] public float HaloStrength = 0.8f;
    public float BallCenterHeight = 0.5f;

    [Header("A world lights up (its lock is revealed)")]
    [Tooltip("A burst of light: around the ball, or on the world when its unlock shot shows it.")]
    [Range(0f, 2f)] public float BurstStrength = 0.7f;
    [Tooltip("Radius around the ball (no shot).")]
    [Min(1f)] public float BurstRadius = 30f;
    [Tooltip("Radius on the world, when an unlock shot shows it (the shot's Focus).")]
    [Min(1f)] public float WorldBurstRadius = 45f;
    [Min(0.1f)] public float BurstTime = 2.5f;

    [Header("Music: soft glimmers on the lobby floor, at the start of some bars")]
    [Range(0f, 1f)] public float GlimmerChance = 0.7f;
    [Range(0f, 1f)] public float GlimmerStrength = 0.35f;
    [Min(0.5f)] public float GlimmerRadius = 7f;
    [Tooltip("Seconds. They swell and fade, they never flash.")]
    [Min(0.5f)] public float GlimmerTime = 1.8f;
    [Tooltip("Distance from the middle of the lobby: between X and Y.")]
    public Vector2 GlimmerDistance = new Vector2(10f, 24f);

    [Header("Hub race")]
    [Tooltip("HOW DARK A RACE IS. The only value to change, and you can move it while you play.\n" +
             "During a race everything is multiplied by it: the platforms, the other worlds, the background props, the glow of the horizon, the sky.\n" +
             "0 = black, 0.08 = thin faint outlines, 0.25 = the first version, 1 = the normal hub.\n" +
             "Never dimmed: the ball and its halo, lava, fire jets, atoms, the trail, the borders.")]
    [Range(0f, 1f)] public float RaceDim = 0.08f;
    [Tooltip("The background props. Found by itself (HUB_BG_PROPS) if empty.")]
    public Transform Background;

    [Header("Test")]
    [Range(-1, 5)] public int TestOpenedWorlds = -1;

    // 0 = no world opened, 1 = all of them. Moves slowly. The aurora and the motes follow it.
    // (the real value, or the title minimum while the title screen is up)
    public float Alive { get; private set; }

    // The ball's halo is multiplied by this: 1 = normal, 0 = off. HubVoidFade dims it while the ball is dissolved.
    public float HaloScale { get; set; } = 1f;

    private float _realAlive;     // what the opened worlds give
    private float _titleFloor;    // 0 = no title, TitleMinimumAlive = title screen up

    // ---- the reveal ----
    private enum Stage { Unknown, Covered, Running, Lit }

    // what the mask cannot dim (portals, rings, signs, shafts, diamonds...): not drawn until the circle reaches it
    private struct Hidden
    {
        public Renderer Renderer;
        public float Distance;    // on the ground, from the ball
    }

    private Stage _stage;
    private bool _short;                 // the short version waits for smooth frames by itself
    private float _waited;
    private int _smoothFrames;
    private float _revealClock;          // seconds since the shot started
    private int _clockFrame = -1;        // the frame in which TitleScreen gave the time
    private float _radius;
    private Vector3 _center;
    private Action _revealDone;
    private readonly List<Hidden> _hidden = new List<Hidden>();
    private int _nextHidden;
    private bool _burstHeard;

    private const float SmoothFrame = 1f / 30f;    // same rule as TitleReveal: 3 frames in a row shorter than this

    // the halo of the ball while the hub is covered: 0 = the ball is not there yet. TitleScreen raises it with the ball.
    public float BallLight { get; set; }

    // true while the circle runs, or is about to (nothing should open over it)
    public bool IsRevealing => _stage == Stage.Running || (_stage == Stage.Covered && _short);

    // the flash of the burst right now: 0 = none, Burst Flash at its start. TitleScreen flashes the ball with it.
    public float BurstLight
    {
        get
        {
            float since = _revealClock - (_short ? 0f : RevealBurstTime);
            if (_stage != Stage.Running || since < 0f || !GameSettings.Flashes) return 0f;
            return BurstFlash * Mathf.Exp(-3f * since / BurstFlashTime);
        }
    }

    // 0 = the hub is covered, 1 = all of it is uncovered. For what is everywhere: the sky, the far props.
    public float Uncovered
    {
        get
        {
            Decide();
            if (_stage == Stage.Lit) return 1f;
            return _stage == Stage.Covered ? 0f : Mathf.Clamp01(_radius / RevealReach);
        }
    }

    // has the circle (with the delay of the blocks) reached this place? 0 to 1
    public float UncoveredAt(Vector3 place)
    {
        Decide();
        if (_stage == Stage.Lit) return 1f;
        if (_stage == Stage.Covered) return 0f;
        return Mathf.Clamp01((_radius - BlockDelay - OnGround(place, _center)) / Mathf.Max(RevealEdge, 1f));
    }

    private static readonly int CircleId = Shader.PropertyToID("_ElementoReveal");
    private static readonly int CircleLookId = Shader.PropertyToID("_ElementoRevealLook");
    private static readonly int CircleTintId = Shader.PropertyToID("_ElementoRevealTint");
    private static readonly int CircleFaintId = Shader.PropertyToID("_ElementoRevealFaint");
    private static readonly int CircleGlowId = Shader.PropertyToID("_ElementoRevealGlow");
    private static readonly int CircleFlashId = Shader.PropertyToID("_ElementoRevealFlash");
    private static readonly int CircleRingId = Shader.PropertyToID("_ElementoRevealRing");
    private static readonly int OnId = Shader.PropertyToID("_ElementoDark");
    private static readonly int WorldId = Shader.PropertyToID("_ElementoDarkWorld");
    private static readonly int TintId = Shader.PropertyToID("_ElementoDarkTint");
    private static readonly int HaloId = Shader.PropertyToID("_ElementoDarkHalo");
    private static readonly int HaloSizeId = Shader.PropertyToID("_ElementoDarkHaloSize");
    private static readonly int FlashPosId = Shader.PropertyToID("_ElementoDarkFlashPos");
    private static readonly int FlashPowerId = Shader.PropertyToID("_ElementoDarkFlashPower");
    private static readonly int FlashTintId = Shader.PropertyToID("_ElementoDarkFlashTint");
    private static readonly int ZoneId = Shader.PropertyToID("_ZoneLight");
    private static readonly int[] ColorIds =
    {
        Shader.PropertyToID("_Color"), Shader.PropertyToID("_AccentColor"), Shader.PropertyToID("_EdgeColor"),
        Shader.PropertyToID("_FillColor"), Shader.PropertyToID("_GlowColor")
    };
    private static readonly int PropGlowId = Shader.PropertyToID("_ElementoDarkPropGlow");

    private struct Light
    {
        public float Strength;
        public float Time;     // 0 = held by a script (SetLight), it does not fade by itself
        public float Left;
        public bool Soft;      // swells, then fades (a flash starts at full power)
    }

    // created once and reused: no garbage
    private readonly Vector4[] _flashPos = new Vector4[FlashCount];      // xyz = where, w = radius
    private readonly Vector4[] _flashPower = new Vector4[FlashCount];    // x = strength right now
    private readonly Light[] _lights = new Light[FlashCount];

    // race: what has no light of its own to turn down wears a darker COPY of its material. The real materials are never changed.
    private struct Darkened
    {
        public Renderer Renderer;
        public Material Real;
    }

    private readonly List<Darkened> _darkened = new List<Darkened>();
    private readonly Dictionary<Material, Material> _darkCopies = new Dictionary<Material, Material>();
    private float _sentDim = -1f;

    private ElementoMusicEngine _engine;
    private float _nextEngineSearch;
    private int _opened = -1;

    // Shader globals survive "Enter Play Mode without domain reload": always start with the normal look
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGlobals()
    {
        Instance = null;
        Shader.SetGlobalFloat(OnId, 0f);
        Shader.SetGlobalVector(CircleLookId, Vector4.zero);
    }

    private void Awake()
    {
        Instance = this;

        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();
        if (Locks == null || Locks.Length == 0)
            Locks = FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (HubLock hubLock in Locks)
            if (hubLock != null) hubLock.Revealed += OnRevealed;
    }

    // the burst: on the world its shot shows, or around the ball
    private void OnRevealed(HubLock hubLock)
    {
        Transform focus = hubLock.RevealFocus;
        Vector3 place = focus != null ? focus.position
            : Player != null ? Player.transform.position + Player.transform.up * BallCenterHeight : Vector3.zero;

        float strength = BurstStrength * (GameSettings.Flashes ? 1f : 0.3f);
        Flash(FlashUse.Burst, place, focus != null ? WorldBurstRadius : BurstRadius, strength, BurstTime, !GameSettings.Flashes);
    }

    private void Start()
    {
        // worlds already opened (saved): lit at once. Every HubLock has read its save in its Awake.
        _opened = CountOpened();
        _realAlive = TargetAlive();
        _titleFloor = TitleScreen.Current != null ? TitleMinimumAlive : 0f;
        Decide();
        if (_stage == Stage.Covered) Cover();
        Alive = Mathf.Max(_realAlive * Uncovered, _titleFloor);
    }

    // ------------------------------------------------------------------
    // THE REVEAL
    // ------------------------------------------------------------------
    // The first script that asks decides it (their Start can run before this one). Every TitleScreen has answered in its Awake.
    private void Decide()
    {
        if (_stage == Stage.Unknown) _stage = TitleScreen.Current != null ? Stage.Covered : Stage.Lit;
    }

    // The mask goes on with a circle of size 0. What it cannot dim is not drawn.
    private void Cover()
    {
        // it can be called twice (back from a level, then Start): what the first call hid must not be forgotten
        foreach (Hidden hidden in _hidden)
            if (hidden.Renderer != null) hidden.Renderer.forceRenderingOff = false;
        Lighten();

        _radius = 0f;
        _revealClock = 0f;
        _nextHidden = 0;
        _hidden.Clear();

        FindBackground();
        Darken(Background, true);
        SendDim(TitleBackground);

        Transform title = TitleScreen.Current != null ? TitleScreen.Current.transform : null;
        foreach (Renderer item in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.sharedMaterial == null || item.forceRenderingOff || Masked(item.sharedMaterial)) continue;

            Transform place = item.transform;
            if (title != null && place.IsChildOf(title)) continue;
            if (item.GetComponent<HubAurora>() != null || item.GetComponent<HubMotes>() != null) continue;   // they follow the circle by themselves
            if (Player != null && place.IsChildOf(Player.transform)) continue;        // the title draws the ball itself
            if (Background != null && place.IsChildOf(Background)) continue;           // dimmed above
            if (place.GetComponentInParent<CabinetMenu>(true) != null) continue;

            item.forceRenderingOff = true;
            _hidden.Add(new Hidden { Renderer = item });
        }
        SendCircle();
    }

    // the shaders that know the circle
    private static bool Masked(Material material)
    {
        string shader = material.shader.name;
        return shader == "Elemento/NeonGrid" || shader == "Elemento/Lava";
    }

    private static float OnGround(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return Mathf.Sqrt(x * x + z * z);
    }

    // TitleScreen, every frame of its shot: seconds since the entry was chosen. After the landing the circle goes on by itself.
    public void SetRevealTime(float seconds)
    {
        Decide();
        if (_stage == Stage.Lit) return;
        if (_stage == Stage.Covered) Begin(false);
        _revealClock = seconds;
        _clockFrame = Time.frameCount;
    }

    // Back from a level: the burst comes at once, the circle is faster. done = when all is lit, also if it is cut short.
    // false = no reveal here (a world is opening), done is not called.
    public bool RevealShort(Action done)
    {
        if (!isActiveAndEnabled || InRace || WorldOpening) return false;

        _stage = Stage.Covered;
        _short = true;
        _waited = 0f;
        _smoothFrames = 0;
        BallLight = 1f;
        _revealDone = done;
        Cover();
        if (Vfx.Instance != null) ShowNow(Vfx.Instance.transform);
        return true;
    }

    // The effects of the ball come back with it, before the circle. It stays drawn from now on.
    public void ShowNow(Transform root)
    {
        foreach (Hidden hidden in _hidden)
            if (hidden.Renderer != null && hidden.Renderer.transform.IsChildOf(root)) hidden.Renderer.forceRenderingOff = false;
    }

    private static bool WorldOpening => HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying;

    private void Begin(bool isShort)
    {
        _stage = Stage.Running;
        _short = isShort;
        _burstHeard = false;
        _revealClock = 0f;
        _center = Player != null ? Player.transform.position : Vector3.zero;

        for (int i = 0; i < _hidden.Count; i++)
        {
            Hidden hidden = _hidden[i];
            hidden.Distance = hidden.Renderer != null ? OnGround(hidden.Renderer.transform.position, _center) : 0f;
            _hidden[i] = hidden;
        }
        _hidden.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        _nextHidden = 0;
    }

    private void UpdateReveal()
    {
        if (_stage == Stage.Lit) return;

        // a world opens in the middle (its own cinematic): everything is lit at once
        if (WorldOpening) { EndReveal(); return; }

        if (_stage == Stage.Covered)
        {
            if (_short) WaitForSmoothFrames();
            else if (TitleScreen.Current == null) { EndReveal(); return; }   // the title went away without going in: nothing stays dark
            SendCircle();
            return;
        }

        if (_clockFrame != Time.frameCount) _revealClock += Mathf.Min(Time.deltaTime, SmoothFrame);

        float length = _short ? ShortRevealLength : RevealLength;
        float time = (_revealClock - (_short ? 0f : RevealBurstTime)) / length;
        if (time >= 1f) { EndReveal(); return; }
        if (time >= 0f && !_burstHeard)
        {
            _burstHeard = true;
            Sfx.Play(SfxType.PowerOnWave, 1f, _short ? ShortRevealVolume : RevealVolume);
        }

        _radius = time < 0f ? 0f : Mathf.Lerp(Mathf.Max(RingStart, 0.01f), RevealReach, Mathf.Pow(time, RevealSpeedUp));
        while (_nextHidden < _hidden.Count && _radius - BlockDelay > _hidden[_nextHidden].Distance)
        {
            Renderer item = _hidden[_nextHidden++].Renderer;
            if (item != null) item.forceRenderingOff = false;
        }
        SendDim(Mathf.Lerp(TitleBackground, 1f, Uncovered));
        SendCircle();
    }

    // the first frames after a load are long. Real time: a slow computer starts all the same after Short Max Wait.
    private void WaitForSmoothFrames()
    {
        _waited += Time.unscaledDeltaTime;
        _smoothFrames = Time.unscaledDeltaTime < SmoothFrame ? _smoothFrames + 1 : 0;
        if (_smoothFrames >= 3 || _waited >= ShortMaxWait) Begin(true);
    }

    private void SendCircle()
    {
        bool flashes = GameSettings.Flashes;
        Vector4 circle = new Vector4(_center.x, _center.y, _center.z, _radius > 0f ? _radius : -1000f);   // nothing at all is inside before the burst
        Shader.SetGlobalVector(CircleId, circle);
        Color frontColor = FrontColor.linear;   // a vector is not converted by Unity: without this the cyan comes out almost white
        Shader.SetGlobalVector(CircleTintId, new Vector4(frontColor.r, frontColor.g, frontColor.b, flashes ? Glimpse : 0f));
        Shader.SetGlobalVector(CircleFaintId, new Vector4(Faint(TitleLobby), Faint(TitleWorlds), TitleBackground, RevealEdge));
        Shader.SetGlobalVector(CircleLookId, new Vector4(1f, FrontLength, flashes ? FrontStrength : 0f, BlockDelay));

        Shader.SetGlobalVector(CircleGlowId, new Vector4(SmallGlowRadius, SmallGlowStrength * BallLight * HaloScale, BurstFlashRadius, FrontOnBlocks));
        Vector4 flash = BurstColor.linear * (BurstLight * 0.28f);
        flash.w = UpClose();
        Shader.SetGlobalVector(CircleFlashId, flash);
        Vector4 ring = frontColor * (flashes ? RingStrength : 0f);
        ring.w = RingWidth + _radius * RingGrow;
        Shader.SetGlobalVector(CircleRingId, ring);
    }

    // 1 at the title, Faint Up Close from the burst on. In the game view (short reveal) the floor is close too.
    private float UpClose()
    {
        if (_short) return FaintUpClose;
        return Mathf.Lerp(1f, FaintUpClose, Mathf.SmoothStep(0f, 1f, _revealClock / Mathf.Max(RevealBurstTime * 0.9f, 0.01f)));
    }

    private float Faint(float part)
    {
        return LobbyLight * part;
    }

    // for the aurora and the specks of the lobby: their light behind the title, 1 = normal
    public float SkyLight => Mathf.Lerp(TitleSky, 1f, Uncovered);

    // The mask goes off: everything as the save says. Safe to call at any moment.
    private void EndReveal()
    {
        _stage = Stage.Lit;
        _short = false;
        Shader.SetGlobalVector(CircleLookId, Vector4.zero);

        foreach (Hidden hidden in _hidden)
            if (hidden.Renderer != null) hidden.Renderer.forceRenderingOff = false;
        _hidden.Clear();
        if (!InRace) Lighten();

        Action done = _revealDone;
        _revealDone = null;
        done?.Invoke();
    }

    [ContextMenu("Test reveal (long)")]
    private void TestLong() => Test(false);

    [ContextMenu("Test reveal (short)")]
    private void TestShort() => Test(true);

    // Play mode, once the player has control: the camera does not move
    private void Test(bool isShort)
    {
        if (!Application.isPlaying || InRace || TitleScreen.Current != null) return;
        if (_stage != Stage.Lit) EndReveal();
        if (isShort) { RevealShort(null); return; }

        _stage = Stage.Covered;
        BallLight = 1f;
        Cover();
        Begin(false);
    }

    private void OnDisable()
    {
        if (_stage != Stage.Lit) EndReveal();
        Lighten();
        ListenTo(null);
        foreach (HubLock hubLock in Locks)
            if (hubLock != null) hubLock.Revealed -= OnRevealed;
        if (Instance != this) return;   // another director took over

        Instance = null;
        Shader.SetGlobalFloat(OnId, 0f);
    }

    // ------------------------------------------------------------------
    // THE 8 LIGHTS
    // ------------------------------------------------------------------
    // A light that fades out by itself. Only the places of "use" are taken: the one closest to its end is replaced.
    public void Flash(FlashUse use, Vector3 position, float radius, float strength, float seconds, bool soft = false)
    {
        if (InRace) return;

        int first = FirstSlot[(int)use];
        int slot = first;
        for (int i = first + 1; i < first + SlotCount[(int)use]; i++)
        {
            if (_lights[i].Left < _lights[slot].Left) slot = i;
        }

        float time = Mathf.Max(seconds, 0.01f);
        _flashPos[slot] = new Vector4(position.x, position.y, position.z, Mathf.Max(radius, 0.01f));
        _lights[slot] = new Light { Strength = strength, Time = time, Left = time, Soft = soft };
    }

    // A light that another script drives every frame. index = 0 or 1. strength 0 = off.
    public void SetLight(FlashUse use, int index, Vector3 position, float radius, float strength)
    {
        if (InRace) return;

        int slot = FirstSlot[(int)use] + Mathf.Clamp(index, 0, SlotCount[(int)use] - 1);
        _flashPos[slot] = new Vector4(position.x, position.y, position.z, Mathf.Max(radius, 0.01f));
        _lights[slot] = new Light { Strength = strength };
    }

    // HUB RACE (HubRace only): the 8 lights belong to the race, everything else that asks for one is ignored.
    public bool InRace { get; private set; }

    // raceBlocks = the platforms that exist only during the race
    public void SetRace(bool on, Transform raceBlocks = null)
    {
        if (on == InRace) return;
        InRace = on;
        Array.Clear(_lights, 0, FlashCount);

        Lighten();
        if (!on) return;
        FindBackground();
        Darken(Background, false);
        Darken(raceBlocks, false);
        SendDim(RaceDim);
    }

    private void FindBackground()
    {
        if (Background != null) return;
        GameObject props = GameObject.Find("HUB_BG_PROPS");
        if (props != null) Background = props.transform;
    }

    // skipMasked: leave alone what the circle of the reveal already covers
    private void Darken(Transform root, bool skipMasked)
    {
        if (root == null) return;

        foreach (Renderer item in root.GetComponentsInChildren<Renderer>())
        {
            Material real = item.sharedMaterial;
            if (real == null || (skipMasked && Masked(real))) continue;
            if (!_darkCopies.TryGetValue(real, out Material copy))
            {
                copy = new Material(real) { hideFlags = HideFlags.DontSave };
                _darkCopies.Add(real, copy);
            }
            item.sharedMaterial = copy;
            _darkened.Add(new Darkened { Renderer = item, Real = real });
        }
    }

    // safe to call twice
    private void Lighten()
    {
        foreach (Darkened item in _darkened)
            if (item.Renderer != null) item.Renderer.sharedMaterial = item.Real;
        _darkened.Clear();

        foreach (Material copy in _darkCopies.Values) Destroy(copy);
        _darkCopies.Clear();
        _sentDim = -1f;
    }

    // the race and the title use it, never together
    private void SendDim(float dim)
    {
        _sentDim = dim;
        foreach (KeyValuePair<Material, Material> pair in _darkCopies)
        {
            Material real = pair.Key, copy = pair.Value;
            if (real.HasProperty(ZoneId))   // the neon blocks: the light of their zone. The halo and the lights still show them.
            {
                float zone = real.GetFloat(ZoneId);
                if (zone >= 0f) copy.SetFloat(ZoneId, zone * dim);
                continue;
            }

            foreach (int id in ColorIds)
            {
                if (!real.HasProperty(id)) continue;
                Color color = real.GetColor(id) * dim;
                color.a = real.GetColor(id).a;
                copy.SetColor(id, color);
            }
        }
    }

    // slot = 0 to 7. Only during a race.
    public void SetRaceLight(int slot, Vector3 position, float radius, float strength)
    {
        if (!InRace) return;
        _flashPos[slot] = new Vector4(position.x, position.y, position.z, Mathf.Max(radius, 0.01f));
        _lights[slot] = new Light { Strength = strength };
    }

    private void UpdateLights(float dt)
    {
        for (int i = 0; i < FlashCount; i++)
        {
            float power = _lights[i].Strength;

            if (_lights[i].Time > 0f)
            {
                _lights[i].Left = Mathf.Max(0f, _lights[i].Left - dt);
                float k = _lights[i].Left / _lights[i].Time;   // 1 to 0
                float swell = Mathf.Sin(k * Mathf.PI);
                power *= _lights[i].Soft ? swell * swell : k * k;
            }

            _flashPower[i] = new Vector4(power, 0f, 0f, 0f);
        }

        Shader.SetGlobalVectorArray(FlashPosId, _flashPos);
        Shader.SetGlobalVectorArray(FlashPowerId, _flashPower);
    }

    // ------------------------------------------------------------------
    // THE MUSIC
    // ------------------------------------------------------------------
    // The music of the tutorial can travel into the hub and replace the engine of this scene: look again when it is gone.
    private void FindEngine()
    {
        if (_engine != null || Time.unscaledTime < _nextEngineSearch) return;

        _nextEngineSearch = Time.unscaledTime + 1f;
        ListenTo(FindFirstObjectByType<ElementoMusicEngine>());
    }

    private void ListenTo(ElementoMusicEngine engine)
    {
        if (_engine != null) _engine.OnBarHeard -= OnBarHeard;
        _engine = engine;
        if (_engine != null) _engine.OnBarHeard += OnBarHeard;
    }

    private void OnBarHeard(double heardAt)
    {
        if (Time.timeScale < 0.01f || UnityEngine.Random.value > GlimmerChance) return;

        float angle = UnityEngine.Random.value * Mathf.PI * 2f;
        float distance = UnityEngine.Random.Range(GlimmerDistance.x, GlimmerDistance.y);
        var place = new Vector3(Mathf.Cos(angle) * distance, 0.5f, Mathf.Sin(angle) * distance);
        Flash(FlashUse.Music, place, GlimmerRadius, GlimmerStrength, GlimmerTime, true);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (after the ball moved)
    // ------------------------------------------------------------------
    private int CountOpened()
    {
        int count = 0;
        foreach (HubLock hubLock in Locks)
        {
            if (hubLock != null && hubLock.IsRevealed) count++;   // a world counts once it lights up
        }
        return count;
    }

    private float TargetAlive()
    {
        int count = TestOpenedWorlds >= 0 ? TestOpenedWorlds : _opened;
        return Mathf.Clamp01(count / (float)Mathf.Max(1, Locks.Length));
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 ball = Player != null ? Player.transform.position + Player.transform.up * BallCenterHeight : Vector3.zero;

        FindEngine();
        if (InRace && _sentDim != RaceDim) SendDim(RaceDim);   // moved in the Inspector

        _opened = CountOpened();   // the burst comes from OnRevealed

        // RiseTime is for ONE world
        _realAlive = Mathf.MoveTowards(_realAlive, TargetAlive(), dt / (RiseTime * Mathf.Max(1, Locks.Length)));

        UpdateReveal();

        // the title screen can hold a minimum light, which fades away when it hands the controls over
        float floorTarget = TitleScreen.Current != null ? TitleMinimumAlive : 0f;
        _titleFloor = Mathf.MoveTowards(_titleFloor, floorTarget, TitleMinimumAlive * dt / TitleFadeBack);
        float dim = InRace ? RaceDim : 1f;
        Alive = Mathf.Max(_realAlive * Uncovered, _titleFloor) * dim;

        // the real light of the lobby: behind the title the mask covers it
        float lobby = Mathf.Lerp(LobbyLight, LobbyLightAlive, Mathf.Max(_realAlive, _titleFloor)) * dim;

        float halo = HaloStrength * HaloScale;
        if (_stage != Stage.Lit)
        {
            halo = halo * BallLight + BurstLight;
        }

        Shader.SetGlobalFloat(OnId, 1f);
        Shader.SetGlobalVector(WorldId, new Vector4(lobby, FaintOutline, 0f, lobby));
        Shader.SetGlobalVector(TintId, Vector4.zero);   // no tint: every world keeps its own color
        Shader.SetGlobalVector(HaloId, new Vector4(ball.x, ball.y, ball.z, Player != null ? halo : 0f));
        Shader.SetGlobalVector(HaloSizeId, new Vector4(HaloInner, Mathf.Max(HaloOuter, HaloInner + 0.01f), 0f, 0f));
        Shader.SetGlobalVector(FlashTintId, Vector4.zero);   // tutorial only (lights one whole prop)
        Shader.SetGlobalVector(PropGlowId, Vector4.zero);    // tutorial only (faint glow of the props)

        UpdateLights(dt);
    }
}
