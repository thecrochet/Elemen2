using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// How the SCREEN answers one game event (one line of the list in the Inspector)
[System.Serializable]
public class ScreenReaction
{
    public string Name;   // just a label for you

    [Tooltip("The game event the screen answers. Same names as the sounds.")]
    public SfxType Event;

    [Tooltip("The red and blue edges of the picture move apart. Strongest at the borders of the screen, nothing in the middle.")]
    [Range(0f, 1f)] public float ColorSplit = 0.3f;

    [Tooltip("Fine grey TV static, like a signal lost for a moment. 0 = none. Never plays when the player turned Flashing Effects OFF.")]
    [Range(0f, 1f)] public float Glitch = 0f;

    [Tooltip("A soft light all around the screen.")]
    [Range(0f, 1f)] public float EdgeLight = 0f;

    [Tooltip("The colour of that light.")]
    public Color EdgeColor = Color.white;

    [Tooltip("Seconds, from full strength to nothing.")]
    [Range(0.02f, 2f)] public float Duration = 0.15f;

    public ScreenReaction() { }

    public ScreenReaction(SfxType type, float split, float glitch, float edge, Color edgeColor, float duration)
    {
        Name = type.ToString();
        Event = type;
        ColorSplit = split;
        Glitch = glitch;
        EdgeLight = edge;
        EdgeColor = edgeColor;
        Duration = duration;
    }
}

// The GLASS of the arcade cabinet: very faint scanlines over the game, and a screen that answers the player
// (a colour split on a dash, a touch of static on a death, a light around the screen when a power arrives).
//
// Its prefab lives inside the Sfx PREFAB, so every level and the hub have it.
// Build it with: Elemento > Screen Look > Build Cabinet Glass
//
// Nothing to call by hand: Sfx.Play(...) already announces every event of the game, and it tells this script
// (exactly like GamepadRumble). To make another event react, press + on the list and choose it.
//
// The glass is drawn UNDER the HUD and the menus, so texts stay sharp.
public class CabinetGlass : MonoBehaviour
{
    public static CabinetGlass Instance { get; private set; }

    // 0 = no glass at all, 1 = normal. The tutorial intro hides it while the Unity logo is on the screen.
    public static float Visibility = 1f;

    [Header("The glass")]
    [Tooltip("How dark the scanlines are. 0 = none. Keep it under 0.12: you should almost not see them.")]
    [Range(0f, 0.4f)] public float Scanlines = 0.06f;

    [Tooltip("About how many scanlines fit in the height of the screen. More = thinner lines.")]
    [Range(120, 540)] public int LineCount = 360;

    [Header("What the screen answers")]
    public ScreenReaction[] Reactions =
    {
        //                                         split  static edge   edge colour                    time
        new ScreenReaction(SfxType.Dash,              0.35f, 0.0f, 0.00f, new Color(1.0f, 0.45f, 0.1f), 0.14f),
        new ScreenReaction(SfxType.DashBoost,         0.50f, 0.0f, 0.00f, new Color(1.0f, 0.70f, 0.2f), 0.20f),
        new ScreenReaction(SfxType.GroundPoundImpact, 0.40f, 0.0f, 0.00f, new Color(0.3f, 1.00f, 0.4f), 0.14f),
        new ScreenReaction(SfxType.GravityFlip,       0.40f, 0.0f, 0.00f, new Color(0.3f, 0.65f, 1.0f), 0.20f),
        new ScreenReaction(SfxType.Death,             0.35f, 0.3f, 0.00f, new Color(1.0f, 0.20f, 0.1f), 0.14f),
        new ScreenReaction(SfxType.GateCross,         0.40f, 0.0f, 0.05f, new Color(0.6f, 0.90f, 1.0f), 0.45f),
        new ScreenReaction(SfxType.CeremonyClimax,    0.80f, 0.0f, 0.10f, new Color(0.8f, 0.95f, 1.0f), 0.90f),
        new ScreenReaction(SfxType.BossExplode,       1.00f, 0.7f, 0.00f, new Color(1.0f, 0.50f, 0.2f), 0.45f),
    };

    [Header("General")]
    [Tooltip("Multiplies every reaction. 0 = the screen never reacts (the scanlines stay).")]
    [Range(0f, 1f)] public float ReactionStrength = 1f;

    [Tooltip("When the player turned Flashing Effects OFF: colour split and edge light are multiplied by this, and there is no static.")]
    [Range(0f, 1f)] public float SoftStrength = 0.35f;

    [Header("Web build only")]
    [Tooltip("ON = the browser version uses the cheaper edge smoothing (FXAA). The desktop build is never touched.")]
    public bool WebUsesLightSmoothing = true;

    [Header("Links (filled by the builder)")]
    [Tooltip("The full-screen image with the M_CabinetGlass material.")]
    public Image Glass;

    [Tooltip("A global Volume with only Chromatic Aberration in its profile. Its Weight is moved by this script.")]
    public Volume SplitVolume;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    // the reactions running now. Fixed size, created once: no garbage.
    private struct Pulse
    {
        public float Split, Glitch, Edge, Duration, Age;
        public Color EdgeColor;
    }

    private readonly Pulse[] _pulses = new Pulse[6];

    private const int WarmUpFrames = 5;        // the colour split runs invisibly at the start of a scene...
    private const float WarmUpWeight = 0.004f; // ...so its shader is ready and the first dash has no hitch
    private const float GlitchSteps = 30f;     // the static changes this many times per second

    private static readonly int ScanlinesId = Shader.PropertyToID("_Scanlines");
    private static readonly int LineStepId = Shader.PropertyToID("_LineStep");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int EdgeId = Shader.PropertyToID("_Edge");
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");

    private Material _material;     // our own copy: the material file is never changed
    private int _frames;
    private int _sentWidth, _sentHeight;
    private float _sentVisibility = -1f;
    private bool _wasReacting;
    private bool _dirty = true;     // a value was changed in the Inspector

    private void Awake()
    {
        Instance = this;

        if (Glass != null && Glass.material != null)
        {
            _material = new Material(Glass.material) { hideFlags = HideFlags.DontSave };
            Glass.material = _material;
        }
        else
        {
            Debug.LogWarning("CabinetGlass: Glass (or its material) is empty, so there are no scanlines and no static.", this);
        }

        if (SplitVolume != null)
            SplitVolume.weight = 0f;
        else
            Debug.LogWarning("CabinetGlass: Split Volume is empty, so there is no colour split.", this);
    }

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Camera main = Camera.main;
        if (WebUsesLightSmoothing && main != null)
        {
            UniversalAdditionalCameraData data = main.GetUniversalAdditionalCameraData();
            if (data.antialiasing != AntialiasingMode.None)
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }
#endif
    }

    // ------------------------------------------------------------------
    // CALLED BY OTHER SCRIPTS
    // ------------------------------------------------------------------
    // Called by Sfx for every event. strength = 1 for the player, less for something far from the camera.
    public static void Notify(SfxType type, float strength)
    {
        if (Instance != null && Instance.isActiveAndEnabled)
            Instance.React(type, strength);
    }

    private void React(SfxType type, float strength)
    {
        if (Reactions == null) return;

        for (int i = 0; i < Reactions.Length; i++)
        {
            ScreenReaction reaction = Reactions[i];
            if (reaction == null || reaction.Event != type) continue;

            float scale = strength * ReactionStrength;
            if (scale > 0f) AddPulse(reaction, scale);
            return;
        }
    }

    private void AddPulse(ScreenReaction reaction, float scale)
    {
        bool flashes = GameSettings.Flashes;
        float soft = flashes ? scale : scale * SoftStrength;

        // a free place, or else the one that is closest to its end
        int slot = 0;
        float least = float.MaxValue;

        for (int i = 0; i < _pulses.Length; i++)
        {
            float left = _pulses[i].Duration - _pulses[i].Age;
            if (left < least)
            {
                least = left;
                slot = i;
            }
        }

        _pulses[slot] = new Pulse
        {
            Split = reaction.ColorSplit * soft,
            Glitch = flashes ? reaction.Glitch * scale : 0f,
            Edge = reaction.EdgeLight * soft,
            EdgeColor = reaction.EdgeColor,
            Duration = Mathf.Max(reaction.Duration, 0.02f),
            Age = 0f
        };
    }

    // ------------------------------------------------------------------
    // THE SCREEN
    // ------------------------------------------------------------------
    // LateUpdate: every event of this frame is already here, so the screen answers on the same frame
    private void LateUpdate()
    {
        float split = 0f;
        float glitch = 0f;
        float edge = 0f;
        Color edgeColor = Color.white;
        bool reacting = false;

        for (int i = 0; i < _pulses.Length; i++)
        {
            Pulse pulse = _pulses[i];
            if (pulse.Age >= pulse.Duration) continue;

            reacting = true;
            float left = 1f - pulse.Age / pulse.Duration;
            float smooth = left * left;   // starts strong, ends softly

            // the strongest one wins: a dash into a gate never adds up to a mess
            split = Mathf.Max(split, pulse.Split * smooth);
            glitch = Mathf.Max(glitch, pulse.Glitch * Mathf.Clamp01(left * 3f));

            if (pulse.Edge * smooth > edge)
            {
                edge = pulse.Edge * smooth;
                edgeColor = pulse.EdgeColor;
            }

            _pulses[i].Age += Time.unscaledDeltaTime;
        }

        if (SplitVolume != null)
        {
            float weight = split * Visibility;
            if (_frames < WarmUpFrames) weight = Mathf.Max(weight, WarmUpWeight);
            if (!Mathf.Approximately(SplitVolume.weight, weight)) SplitVolume.weight = weight;
        }
        if (_frames < WarmUpFrames) _frames++;

        if (_material == null) return;

        bool resized = Screen.width != _sentWidth || Screen.height != _sentHeight;
        if (_dirty || resized || !Mathf.Approximately(_sentVisibility, Visibility))
            SendGlass();

        // one more message after the last reaction, to put everything back to 0
        if (reacting || _wasReacting)
        {
            _material.SetFloat(GlitchId, glitch * Visibility);
            _material.SetFloat(SeedId, Mathf.Floor(Time.unscaledTime * GlitchSteps) % 512f);
            _material.SetFloat(EdgeId, edge * Visibility);
            _material.SetColor(EdgeColorId, edgeColor);
        }

        // nothing to draw = the image is off and costs nothing
        bool draw = Visibility > 0f && (Scanlines > 0f || reacting);
        if (Glass.enabled != draw) Glass.enabled = draw;

        _wasReacting = reacting;
    }

    // The scanlines only change with the window size, the Inspector and the visibility
    private void SendGlass()
    {
        _dirty = false;
        _sentWidth = Screen.width;
        _sentHeight = Screen.height;
        _sentVisibility = Visibility;

        // a whole number of pixels per line: no shimmering pattern, whatever the resolution
        int step = Mathf.Max(3, Mathf.RoundToInt(_sentHeight / (float)Mathf.Max(LineCount, 1)));

        _material.SetFloat(ScanlinesId, Scanlines * Visibility);
        _material.SetFloat(LineStepId, step);
        _material.SetFloat(AspectId, _sentWidth / (float)Mathf.Max(_sentHeight, 1));
    }

    private void OnValidate()
    {
        _dirty = true;
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);

        if (Instance == this)
        {
            Instance = null;
            Visibility = 1f;
        }
    }

    // ------------------------------------------------------------------
    // TESTS: in Play mode, right-click the title of this component
    // ------------------------------------------------------------------
    [ContextMenu("Test Dash")]
    private void TestDash() => React(SfxType.Dash, 1f);

    [ContextMenu("Test Death")]
    private void TestDeath() => React(SfxType.Death, 1f);

    [ContextMenu("Test Gate")]
    private void TestGate() => React(SfxType.GateCross, 1f);

    [ContextMenu("Test Power Won")]
    private void TestPower() => React(SfxType.CeremonyClimax, 1f);
}