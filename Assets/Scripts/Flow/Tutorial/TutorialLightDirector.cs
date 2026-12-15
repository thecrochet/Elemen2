using UnityEngine;

// TutorialLightDirector: makes the tutorial dark, and brings the light back little by little. One per scene.
// Put it ONLY in the tutorial: it switches the dark mode of the NeonGrid shader on, and off again when the scene closes,
// so every other level looks exactly as before.
//
// What lights the world:
//   1) the WORLD LIGHT (0 = only faint outlines, 1 = everything at full strength). It follows how far the ball went,
//      plus the steps below. It only ever goes UP: walking back or restarting never makes the world darker.
//   2) the HALO: what is close to the ball is always fully visible.
//   3) the FLASH POINTS: up to 8 short lights anywhere in the world. Flash() = it fades out by itself.
//      ReserveFlash() + SetFlash() = another script drives the light every frame. In the tutorial all 8 are taken:
//      MusicFlash 3, ElectricArcs 4, DustPlumes 1. So Flash() does nothing there (no script calls it today).
//
// Steps: BaseGateCrossed() = a small boost and a bigger halo. Climax() = the whole world lights up.
// Both can be called from a UnityEvent in the Inspector.
//
// TO TEST: press Play first, then right-click the title of this component. The "Test in Play mode" lines are grey in Edit mode.
[DisallowMultipleComponent]
public class TutorialLightDirector : MonoBehaviour
{
    // the size of the arrays in NeonGrid.shader: change both or none
    private const int FlashCount = 8;

    [Tooltip("The ball. Found by itself if empty.")]
    public CC_ELEMENTO Player;

    [Header("In the dark (world light = 0)")]
    [Tooltip("Brightness of the terrain outlines in the dark. 1 = the normal look.")]
    [Range(0f, 1f)] public float FaintOutline = 0.006f;

    [Tooltip("The same for the props (materials with 'Light Group' = 1): strength of the color below, ADDED to their edges. 0 = black props, 0.006 = barely there, 0.02 = easy to see.")]
    [Range(0f, 0.1f)] public float PropFaintOutline = 0.006f;
    [Tooltip("Color of that faint glow. The line you see = this color x Prop Faint Outline.")]
    [ColorUsage(false, true)] public Color PropGlowColor = new Color(1.6f, 3.4f, 4.2f, 1f);
    [Tooltip("Distance from the camera where the faint glow of the props starts to fade. The terrain keeps its own fade (60 to 140).")]
    [Min(0f)] public float PropFadeStart = 150f;
    [Tooltip("The faint glow of the props is gone at this distance.")]
    [Min(1f)] public float PropFadeEnd = 300f;

    [Tooltip("How much the props follow the world light BEFORE the climax. 0 = only the faint glow, a flash or the halo shows them, 1 = they light up like the terrain.")]
    [Range(0f, 1f)] public float PropsFollowWorldLight = 0f;

    [Header("World light along the route")]
    [Tooltip("Left to right = the X of the ball. Up = the world light, 0 to 1.")]
    public AnimationCurve LightByX = new AnimationCurve(
        new Keyframe(14f, 0f, 0f, 0f), new Keyframe(44f, 0.004f), new Keyframe(74f, 0.012f), new Keyframe(225f, 0.04f), new Keyframe(346f, 0.06f, 0f, 0f));

    [Tooltip("On = inside the slope (From X, To X below) the light follows the HEIGHT of the ball, not its X.")]
    public bool UseHeightOnSlope = true;
    public float SlopeFromX = 14f;
    public float SlopeToX = 74f;
    public float SlopeBottomY = -58.5f;
    public float SlopeTopY = 1.5f;

    [Header("Halo around the ball (world units)")]
    [Tooltip("Fully lit up to this distance.")]
    [Min(0f)] public float HaloInner = 2f;
    [Tooltip("No halo light after this distance.")]
    [Min(0.1f)] public float HaloOuter = 5f;
    [Range(0f, 2f)] public float HaloStrength = 0.6f;
    [Tooltip("Height of the middle of the ball above its feet.")]
    public float BallCenterHeight = 0.5f;

    [Header("Base gate (gold ball)")]
    [Tooltip("Added to the world light, once.")]
    [Range(0f, 1f)] public float BaseGateBoost = 0.1f;
    [Min(0.01f)] public float BaseGateTime = 1.5f;
    [Min(0f)] public float GoldHaloInner = 2.5f;
    [Min(0.1f)] public float GoldHaloOuter = 6.5f;

    [Header("Electric flickers on the props (MusicFlash)")]
    [Tooltip("Color of the lines of a prop at full power. Above 1 = it blooms.")]
    [ColorUsage(false, true)] public Color FlickerColor = new Color(2.6f, 3.6f, 4.2f, 1f);
    [Tooltip("Light on the faces of the prop, compared to its lines.")]
    [Range(0f, 0.2f)] public float FlickerFaces = 0.02f;

    [Header("Climax (the world lights up)")]
    [Min(0.01f)] public float ClimaxTime = 3f;
    [Tooltip("The lit world is multiplied by this color. Cold white-cyan.")]
    [ColorUsage(false, true)] public Color ClimaxTint = new Color(0.75f, 1f, 1.15f, 1f);
    [Tooltip("The lit world is also this much brighter than a normal level. 1 = like a normal level.")]
    [Range(1f, 4f)] public float ClimaxBrightness = 2f;
    [Tooltip("Optional. On = the climax lights the world with this wave, from the portal outward, instead of everywhere at once.")]
    public PowerOnWave Wave;

    // the world light right now (0 to 1)
    public float WorldLight { get; private set; }

    private static readonly int OnId = Shader.PropertyToID("_ElementoDark");
    private static readonly int WorldId = Shader.PropertyToID("_ElementoDarkWorld");
    private static readonly int TintId = Shader.PropertyToID("_ElementoDarkTint");
    private static readonly int HaloId = Shader.PropertyToID("_ElementoDarkHalo");
    private static readonly int HaloSizeId = Shader.PropertyToID("_ElementoDarkHaloSize");
    private static readonly int FlashPosId = Shader.PropertyToID("_ElementoDarkFlashPos");
    private static readonly int FlashPowerId = Shader.PropertyToID("_ElementoDarkFlashPower");
    private static readonly int FlashTintId = Shader.PropertyToID("_ElementoDarkFlashTint");
    private static readonly int PropGlowId = Shader.PropertyToID("_ElementoDarkPropGlow");
    private static readonly int PropFadeId = Shader.PropertyToID("_ElementoDarkPropFade");

    private Transform _ball;
    private float _reached;       // the best light of the route so far
    private bool _gateCrossed;
    private bool _climaxStarted;
    private float _gate;          // 0 to 1: how far the base gate boost is
    private float _climax;        // 0 to 1: how far the climax is

    // created once and reused, so a flash never creates garbage
    private readonly Vector4[] _flashPos = new Vector4[FlashCount];      // xyz = where, w = radius
    private readonly Vector4[] _flashPower = new Vector4[FlashCount];    // x = strength right now, yzw = half the size of the prop (0 = round light)
    private readonly float[] _flashStrength = new float[FlashCount];
    private readonly float[] _flashTime = new float[FlashCount];
    private readonly float[] _flashLeft = new float[FlashCount];
    private bool _flashing;
    private int _reserved;        // the last places of the arrays belong to the scripts that asked for them
    private bool _reservedChanged;

    // Shader globals survive "Enter Play Mode without domain reload": always start with the normal look
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGlobals()
    {
        Shader.SetGlobalFloat(OnId, 0f);
    }

    private void Awake()
    {
        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();

        if (Player == null)
        {
            Debug.LogWarning("TutorialLightDirector: no CC_ELEMENTO found, the level stays fully lit.", this);
            enabled = false;
            return;
        }

        _ball = Player.transform;
    }

    private void OnEnable()
    {
        if (_ball == null) return;

        Shader.SetGlobalFloat(OnId, 1f);
        Shader.SetGlobalVectorArray(FlashPosId, _flashPos);
        Shader.SetGlobalVectorArray(FlashPowerId, _flashPower);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(OnId, 0f);
    }

    // ------------------------------------------------------------------
    // STEPS (call them from a UnityEvent or another script)
    // ------------------------------------------------------------------
    [ContextMenu("Test in Play mode: Base Gate Crossed")]
    public void BaseGateCrossed()
    {
        _gateCrossed = true;
    }

    [ContextMenu("Test in Play mode: Climax")]
    public void Climax()
    {
        _climaxStarted = true;
    }

    // To look at the wave alone, without playing the ceremony
    [ContextMenu("Test in Play mode: Climax with the wave, from the ball")]
    private void TestWave()
    {
        Climax();
        if (Wave != null) Wave.Play(_ball.position);
    }

#if UNITY_EDITOR
    // Grey out the test lines in Edit mode (the light only runs in Play mode, so a click did nothing there)
    [ContextMenu("Test in Play mode: Base Gate Crossed", true)]
    [ContextMenu("Test in Play mode: Climax", true)]
    [ContextMenu("Test in Play mode: Flash 10 units ahead", true)]
    [ContextMenu("Test in Play mode: Climax with the wave, from the ball", true)]
    private bool CanTest()
    {
        return Application.isPlaying && isActiveAndEnabled;
    }
#endif

    // A short light at a point of the world: full at once, then it fades out in "seconds".
    // With all of them already running, the one closest to its end is replaced. All of them reserved = nothing happens.
    public void Flash(Vector3 position, float radius, float strength, float seconds)
    {
        if (_reserved >= FlashCount) return;

        int slot = 0;
        for (int i = 1; i < FlashCount - _reserved; i++)
        {
            if (_flashLeft[i] < _flashLeft[slot]) slot = i;
        }

        _flashPos[slot] = new Vector4(position.x, position.y, position.z, Mathf.Max(radius, 0.01f));
        _flashPower[slot] = Vector4.zero;
        _flashStrength[slot] = strength;
        _flashTime[slot] = Mathf.Max(seconds, 0.01f);
        _flashLeft[slot] = _flashTime[slot];
        _flashing = true;

        Shader.SetGlobalVectorArray(FlashPosId, _flashPos);
    }

    // Keeps one flash point for the caller. It returns its number, for SetFlash. -1 = none left.
    public int ReserveFlash()
    {
        if (_reserved >= FlashCount) return -1;

        _reserved++;
        return FlashCount - _reserved;
    }

    // Call it before the end of LateUpdate. power 0 = off.
    // halfSize = half the size of the prop to light (the whole prop, nothing else). Zero = a round light of this radius, on the floor too.
    public void SetFlash(int slot, Vector3 position, float radius, Vector3 halfSize, float power)
    {
        if (slot < 0 || slot < FlashCount - _reserved || slot >= FlashCount) return;

        bool prop = halfSize.x > 0f;
        _flashPos[slot] = new Vector4(position.x, position.y, position.z, prop ? 0.01f : Mathf.Max(radius, 0.01f));
        _flashPower[slot] = new Vector4(power, halfSize.x, halfSize.y, halfSize.z);
        _reservedChanged = true;
    }

    [ContextMenu("Test in Play mode: Flash 10 units ahead")]
    private void TestFlash()
    {
        if (_ball != null)
            Flash(_ball.position + new Vector3(10f, 0f, 0f), 8f, 1f, 1f);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (after the ball moved)
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 ball = _ball.position + _ball.up * BallCenterHeight;

        if (_gateCrossed) _gate = Mathf.MoveTowards(_gate, 1f, dt / BaseGateTime);
        if (_climaxStarted) _climax = Mathf.MoveTowards(_climax, 1f, dt / ClimaxTime);

        float gate = Mathf.SmoothStep(0f, 1f, _gate);
        float climax = Mathf.SmoothStep(0f, 1f, _climax);

        // the route never gives back light: keep the best value
        _reached = Mathf.Max(_reached, LightByX.Evaluate(RouteX(ball)));
        WorldLight = Mathf.Lerp(Mathf.Clamp01(_reached + BaseGateBoost * gate), 1f, climax);

        // with a wave, the wave itself lights what it passes: the rest must stay dark until it arrives
        float before = Mathf.Clamp01(_reached + BaseGateBoost * gate);
        float spread = Wave != null ? 0f : climax;
        float terrainLight = Mathf.Lerp(before, 1f, spread);

        // the props wait for the climax: before it, only their faint glow and the flashes show them
        float propLight = Mathf.Lerp(before * PropsFollowWorldLight, 1f, spread);
        Shader.SetGlobalVector(WorldId, new Vector4(terrainLight, FaintOutline, PropFaintOutline, propLight));

        Color tint = ClimaxTint * ClimaxBrightness;
        Shader.SetGlobalVector(TintId, new Vector4(tint.r, tint.g, tint.b, spread));
        Shader.SetGlobalVector(HaloId, new Vector4(ball.x, ball.y, ball.z, HaloStrength));

        float inner = Mathf.Lerp(HaloInner, GoldHaloInner, gate);
        float outer = Mathf.Lerp(HaloOuter, GoldHaloOuter, gate);
        Shader.SetGlobalVector(HaloSizeId, new Vector4(inner, Mathf.Max(outer, inner + 0.01f), 0f, 0f));

        Shader.SetGlobalVector(FlashTintId, new Vector4(FlickerColor.r, FlickerColor.g, FlickerColor.b, FlickerFaces));

        Shader.SetGlobalVector(PropGlowId, new Vector4(PropGlowColor.r, PropGlowColor.g, PropGlowColor.b, 0f));
        Shader.SetGlobalVector(PropFadeId, new Vector4(PropFadeStart, Mathf.Max(PropFadeEnd, PropFadeStart + 0.01f), 0f, 0f));

        if (_flashing || _reservedChanged) UpdateFlashes(dt);
    }

    // Where the ball is on the route, as an X. On the slope the height decides, so a jump or a step back counts correctly.
    private float RouteX(Vector3 ball)
    {
        if (!UseHeightOnSlope || ball.x < SlopeFromX || ball.x > SlopeToX) return ball.x;

        float feet = ball.y - BallCenterHeight;
        return Mathf.Lerp(SlopeFromX, SlopeToX, Mathf.InverseLerp(SlopeBottomY, SlopeTopY, feet));
    }

    private void UpdateFlashes(float dt)
    {
        _flashing = false;

        for (int i = 0; i < FlashCount - _reserved; i++)
        {
            _flashLeft[i] = Mathf.Max(0f, _flashLeft[i] - dt);

            float k = _flashTime[i] > 0f ? _flashLeft[i] / _flashTime[i] : 0f;
            _flashPower[i].x = _flashStrength[i] * k * k;   // fast at first, then a slow fade

            if (_flashLeft[i] > 0f) _flashing = true;
        }

        if (_reservedChanged) Shader.SetGlobalVectorArray(FlashPosId, _flashPos);
        _reservedChanged = false;
        Shader.SetGlobalVectorArray(FlashPowerId, _flashPower);
    }
}
