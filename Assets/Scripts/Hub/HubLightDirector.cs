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
// THE TITLE: while TitleScreen is up the hub is HELD dark, the worlds opened in the save too. When the player goes in, WakeUp() lights
// the lobby, then the opened worlds one after the other. Only the light: the save and HubLock.IsRevealed never change, nothing is played.
// With no title (back from a level, a race, the shop) everything is lit at once.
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

    [Header("Title screen (PRESS START)")]
    [Tooltip("While the title screen is up, the hub is lit at least this much (0 to 1, same scale as 'Alive'). Never saved. 0 = off: the hub is dark.")]
    [Range(0f, 1f)] public float TitleMinimumAlive = 0f;
    [Tooltip("Seconds to fall back to the real light once the player gets control (only with a Title Minimum Alive).")]
    [Min(0.05f)] public float TitleFadeBack = 1f;
    [Tooltip("How much of Lobby Light stays behind the title.")]
    [Range(0f, 1f)] public float TitleLobby = 0.3f;
    [Tooltip("How much of the background props stays behind the title (the glow of the horizon, the dust, the pillars).")]
    [Range(0f, 1f)] public float TitleBackground = 0.05f;

    [Header("Waking up (seconds after the player goes in from the title)")]
    [Tooltip("The lobby rises to its real light in this time, with the halo of the ball.")]
    [Min(0.05f)] public float LobbyWakeTime = 0.8f;
    [Tooltip("The first opened world starts to light up.")]
    [Min(0f)] public float FirstWorldTime = 1f;
    [Tooltip("Then the next one, this much later. Closed worlds are skipped.")]
    [Min(0f)] public float WorldGap = 0.35f;
    [Tooltip("The order of the worlds: the Id of their HubLock (the one of Aether is Core).")]
    public string[] WorldOrder = { "Fire", "Earth", "Air", "Water", "Core" };
    [Tooltip("How much of Open Flash (HubSocketGlow) a world keeps when it wakes up: several come in a row. Always 0 with Flashes off.")]
    [Range(0f, 1f)] public float WakeFlash = 0.3f;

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

    // ---- behind the title ----
    private enum Stage { Unknown, Held, Waking, Lit }

    // what the zone light cannot dim (portals asleep, race hatch, rings, signs, shop, diamonds...): not drawn until its turn
    private struct Hidden
    {
        public Renderer Renderer;
        public int World;    // the index of its lock, -1 = the lobby
    }

    private Stage _stage;
    private float _wakeClock;
    private float _lobbyTurn;
    private float[] _turns = new float[0];           // when each lock gets its light back (same order as Locks)
    private bool[] _awake = new bool[0];
    private bool[] _swapped = new bool[0];           // the closed look (sleeping portal, dark CPU face) is shown instead of the open one
    private readonly List<Hidden> _hiddenByTitle = new List<Hidden>();
    private bool _lobbyAwake;

    // 0 = the title is up, 1 = the lobby has its real light
    public float TitleLight
    {
        get
        {
            Decide();
            if (_stage == Stage.Lit) return 1f;
            return _stage == Stage.Held ? 0f : Mathf.SmoothStep(0f, 1f, _wakeClock / LobbyWakeTime);
        }
    }

    // true = keep this world dark for now, even if it is open in the save. HubSocketGlow and HubBgQuadrantGlow ask it.
    public bool IsHeld(HubLock hubLock)
    {
        Decide();
        if (_stage == Stage.Lit) return false;
        if (_stage == Stage.Held) return true;

        int index = System.Array.IndexOf(Locks, hubLock);
        return index >= 0 && !_awake[index];
    }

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
        if (_stage == Stage.Held) HoldDark();
        Alive = Mathf.Max(_realAlive * TitleLight, _titleFloor);
    }

    // ------------------------------------------------------------------
    // THE TITLE: held dark, then waking up
    // ------------------------------------------------------------------
    // The first script that asks decides it (their Start can run before this one). Every TitleScreen has answered in its Awake.
    private void Decide()
    {
        if (_stage != Stage.Unknown) return;
        _stage = TitleScreen.Current != null ? Stage.Held : Stage.Lit;
        _awake = new bool[Locks.Length];
        _swapped = new bool[Locks.Length];
        _turns = new float[Locks.Length];
    }

    private void HoldDark()
    {
        // an opened world looks closed. The same objects as a reveal, but no event, no sound, nothing saved.
        for (int i = 0; i < Locks.Length; i++)
        {
            if (Locks[i] == null || !Locks[i].IsRevealed) continue;
            _swapped[i] = true;
            Switch(Locks[i].ShowOnReveal, false);
            Switch(Locks[i].HideOnReveal, true);
        }

        FindBackground();
        Darken(Background);
        SendDim(TitleBackground);

        Transform title = TitleScreen.Current.transform;
        foreach (Renderer item in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material material = item.sharedMaterial;
            if (material == null || material.HasProperty(ZoneId) || item.forceRenderingOff) continue;

            Transform place = item.transform;
            if (place.IsChildOf(title) || item.GetComponent<HubAurora>() != null) continue;   // the aurora follows Alive
            if (Player != null && place.IsChildOf(Player.transform)) continue;        // the title draws the ball itself
            if (Background != null && place.IsChildOf(Background)) continue;           // dimmed above
            if (place.GetComponentInParent<CabinetMenu>(true) != null) continue;

            item.forceRenderingOff = true;
            _hiddenByTitle.Add(new Hidden { Renderer = item, World = WorldOf(place) });
        }
    }

    // the world whose folder holds it (World_Fire, World_Earth...), -1 = none
    private int WorldOf(Transform place)
    {
        for (int i = 0; i < Locks.Length; i++)
            if (Locks[i] != null && place.root == Locks[i].transform.root) return i;
        return -1;
    }

    private static void Switch(GameObject[] objects, bool on)
    {
        if (objects == null) return;
        foreach (GameObject item in objects)
            if (item != null) item.SetActive(on);
    }

    // TitleScreen, at the first moment of the dive
    public void WakeUp()
    {
        Decide();
        if (_stage != Stage.Held) return;

        _stage = Stage.Waking;
        _wakeClock = 0f;
        _lobbyAwake = false;
        _lobbyTurn = LobbyWakeTime;

        // a closed world has no turn: its sleeping portal comes back with the lobby
        for (int i = 0; i < Locks.Length; i++) _turns[i] = _swapped[i] ? -1f : LobbyWakeTime;

        float turn = FirstWorldTime;
        foreach (string id in WorldOrder)
            for (int i = 0; i < Locks.Length; i++)
                if (_turns[i] < 0f && Locks[i].Id == id) { _turns[i] = turn; turn += WorldGap; }
        for (int i = 0; i < Locks.Length; i++)          // a world missing in the list comes last
            if (_turns[i] < 0f) { _turns[i] = turn; turn += WorldGap; }
    }

    private void UpdateTitle(float dt)
    {
        if (_stage == Stage.Lit) return;
        if (_stage == Stage.Held)
        {
            if (TitleScreen.Current == null) EndTitle(true);   // the title went away without going in: nothing stays dark
            return;
        }

        _wakeClock += dt;
        bool busy = _wakeClock < LobbyWakeTime;
        if (!_lobbyAwake && _wakeClock >= _lobbyTurn)
        {
            _lobbyAwake = true;
            Draw(-1);
        }

        for (int i = 0; i < Locks.Length; i++)
        {
            if (!_awake[i])
            {
                if (_wakeClock < _turns[i]) { busy = true; continue; }
                _awake[i] = true;
                if (_swapped[i]) Switch(Locks[i].ShowOnReveal, true);
                Draw(i);
            }
            if (!_swapped[i]) continue;

            // both are on together for a moment, like at a reveal: nothing blinks
            if (_wakeClock < _turns[i] + Locks[i].RevealOverlap) { busy = true; continue; }
            _swapped[i] = false;
            Switch(Locks[i].HideOnReveal, false);
        }

        if (!busy) EndTitle(true);
        else if (_sentDim < 1f) SendDim(Mathf.Lerp(TitleBackground, 1f, TitleLight));
    }

    // Everything as the save says, at once. Safe to call at any moment.
    private void EndTitle(bool swapBack)
    {
        _stage = Stage.Lit;
        for (int i = 0; i < _swapped.Length; i++)
        {
            if (!_swapped[i] || Locks[i] == null) continue;
            _swapped[i] = false;
            if (!swapBack) continue;
            Switch(Locks[i].ShowOnReveal, true);
            Switch(Locks[i].HideOnReveal, false);
        }

        foreach (Hidden hidden in _hiddenByTitle)
            if (hidden.Renderer != null) hidden.Renderer.forceRenderingOff = false;
        _hiddenByTitle.Clear();
        if (!InRace) Lighten();
    }

    private void Draw(int world)
    {
        for (int i = _hiddenByTitle.Count - 1; i >= 0; i--)
        {
            if (_hiddenByTitle[i].World != world) continue;
            if (_hiddenByTitle[i].Renderer != null) _hiddenByTitle[i].Renderer.forceRenderingOff = false;
            _hiddenByTitle.RemoveAt(i);
        }
    }

    private void OnDisable()
    {
        if (_stage != Stage.Lit) EndTitle(gameObject.scene.isLoaded);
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
        System.Array.Clear(_lights, 0, FlashCount);

        Lighten();
        if (!on) return;
        FindBackground();
        Darken(Background);
        Darken(raceBlocks);
        SendDim(RaceDim);
    }

    private void FindBackground()
    {
        if (Background != null) return;
        GameObject props = GameObject.Find("HUB_BG_PROPS");
        if (props != null) Background = props.transform;
    }

    private void Darken(Transform root)
    {
        if (root == null) return;

        foreach (Renderer item in root.GetComponentsInChildren<Renderer>())
        {
            Material real = item.sharedMaterial;
            if (real == null) continue;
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
        float title = TitleLight;   // no light behind the title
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

            _flashPower[i] = new Vector4(power * title, 0f, 0f, 0f);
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
        if (Time.timeScale < 0.01f || Random.value > GlimmerChance) return;

        float angle = Random.value * Mathf.PI * 2f;
        float distance = Random.Range(GlimmerDistance.x, GlimmerDistance.y);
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

        UpdateTitle(dt);
        float title = TitleLight;

        // the title screen can hold a minimum light, which fades away when it hands the controls over
        float floorTarget = TitleScreen.Current != null ? TitleMinimumAlive : 0f;
        _titleFloor = Mathf.MoveTowards(_titleFloor, floorTarget, TitleMinimumAlive * dt / TitleFadeBack);
        float dim = InRace ? RaceDim : 1f;
        Alive = Mathf.Max(_realAlive * title, _titleFloor) * dim;

        float behindTitle = Mathf.Lerp(LobbyLight * TitleLobby, LobbyLightAlive, _titleFloor);
        float lobby = Mathf.Lerp(behindTitle, Mathf.Lerp(LobbyLight, LobbyLightAlive, Mathf.Max(_realAlive, _titleFloor)), title) * dim;

        Shader.SetGlobalFloat(OnId, 1f);
        Shader.SetGlobalVector(WorldId, new Vector4(lobby, FaintOutline, 0f, lobby));
        Shader.SetGlobalVector(TintId, Vector4.zero);   // no tint: every world keeps its own color
        Shader.SetGlobalVector(HaloId, new Vector4(ball.x, ball.y, ball.z, Player != null ? HaloStrength * HaloScale * title : 0f));
        Shader.SetGlobalVector(HaloSizeId, new Vector4(HaloInner, Mathf.Max(HaloOuter, HaloInner + 0.01f), 0f, 0f));
        Shader.SetGlobalVector(FlashTintId, Vector4.zero);   // tutorial only (lights one whole prop)
        Shader.SetGlobalVector(PropGlowId, Vector4.zero);    // tutorial only (faint glow of the props)

        UpdateLights(dt);
    }
}
