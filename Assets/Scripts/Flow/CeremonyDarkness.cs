using UnityEngine;

// CeremonyDarkness: the tutorial's "dark world, then the light wave switches it on", for a boss level.
// The level plays fully lit, exactly as before. When the celebration starts the world fades to dark
// (only faint outlines and a halo around the ball stay), and at the climax the celebration's light wave
// powers the level back on from the portal outward, like the end of the tutorial.
//
// It uses the same darkness of the NeonGrid shaders as TutorialLightDirector, so do NOT put both in one scene.
// Blocks with NeonGrid_HeatMelt dim too (since the BOSS_REVEAL task). Other shaders (portals, hazards, particles) stay as they are.
//
// SETUP (one per boss scene, for example on BossSystems):
//   PowerUnlockCeremony > On Ceremony Start  -> CeremonyDarkness.Dim
//   PowerUnlockCeremony > On Climax          -> CeremonyDarkness.Climax
//   Wave = the same PowerOnWave as PowerUnlockCeremony > Wave.
//
// TO TEST: press Play, then right-click the title of this component.
[DisallowMultipleComponent]
public class CeremonyDarkness : MonoBehaviour
{
    // the size of the arrays in NeonGrid.shader: change both or none
    private const int FlashCount = 8;

    [Tooltip("The ball. Found by itself if empty.")]
    public CC_ELEMENTO Player;

    [Tooltip("The celebration's light wave (the same one as PowerUnlockCeremony > Wave). It relights the world from the portal. " +
             "Empty = at the climax the whole world lights up at once, in Climax Time.")]
    public PowerOnWave Wave;

    [Header("Going dark (when the celebration starts)")]
    [Tooltip("Seconds for the lit level to fade to dark. The charge of the celebration lasts about 3 to 4 seconds.")]
    [Min(0.05f)] public float DimTime = 1.5f;

    [Tooltip("How much light the world keeps once dark. 0 = only the faint outlines, 1 = no darkness at all. The tutorial ends at about 0.06.")]
    [Range(0f, 1f)] public float DarkLight = 0.04f;

    [Tooltip("Brightness of the terrain outlines in the dark. 1 = the normal look.")]
    [Range(0f, 1f)] public float FaintOutline = 0.006f;

    [Header("Props in the dark (materials with 'Light Group' = 1)")]
    [Tooltip("Strength of the faint glow ADDED to the edges of the props in the dark. 0 = black props.")]
    [Range(0f, 0.1f)] public float PropFaintOutline = 0.006f;
    [Tooltip("Color of that faint glow.")]
    [ColorUsage(false, true)] public Color PropGlowColor = new Color(1.6f, 3.4f, 4.2f, 1f);
    [Tooltip("Distance from the camera where the faint glow of the props starts to fade.")]
    [Min(0f)] public float PropFadeStart = 150f;
    [Tooltip("The faint glow of the props is gone at this distance.")]
    [Min(1f)] public float PropFadeEnd = 300f;

    [Header("Halo around the ball (world units)")]
    [Tooltip("Fully lit up to this distance from the ball.")]
    [Min(0f)] public float HaloInner = 2.5f;
    [Tooltip("No halo light after this distance.")]
    [Min(0.1f)] public float HaloOuter = 6.5f;
    [Range(0f, 2f)] public float HaloStrength = 0.6f;
    [Tooltip("Height of the middle of the ball above its feet.")]
    public float BallCenterHeight = 0.5f;

    [Header("Climax (the world lights up again)")]
    [Tooltip("Without a Wave: seconds for the whole world to light up. With a Wave, the wave decides.")]
    [Min(0.01f)] public float ClimaxTime = 3f;
    [Tooltip("The relit world is multiplied by this color. The tutorial uses a cold white-cyan.")]
    [ColorUsage(false, true)] public Color ClimaxTint = new Color(0.75f, 1f, 1.15f, 1f);
    [Tooltip("The relit world is also this much brighter than during play. 1 = like during play. The tutorial uses 2.")]
    [Range(1f, 4f)] public float ClimaxBrightness = 2f;

    // 0 = normal level, 1 = fully dark (read by other scripts if they need it)
    public float Darkness { get; private set; }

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
    private bool _dimming;
    private bool _climaxStarted;
    private float _dim;        // 0 to 1: how far the fade to dark is
    private float _climax;     // 0 to 1: how far the climax is

    // no flashes in a boss: the arrays stay at zero (made once, so nothing is created later)
    private readonly Vector4[] _noFlash = new Vector4[FlashCount];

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
            Debug.LogWarning("CeremonyDarkness: no CC_ELEMENTO found, the level will not go dark.", this);
            enabled = false;
            return;
        }

        _ball = Player.transform;

        if (FindFirstObjectByType<TutorialLightDirector>() != null)
            Debug.LogWarning("CeremonyDarkness: this scene also has a TutorialLightDirector. Keep only one of them.", this);
    }

    private void OnEnable()
    {
        // the level is played with the normal look: the darkness only starts with Dim()
        if (!_dimming) Shader.SetGlobalFloat(OnId, 0f);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(OnId, 0f);
    }

    // ------------------------------------------------------------------
    // STEPS (plug them into the UnityEvents of PowerUnlockCeremony)
    // ------------------------------------------------------------------

    // On Ceremony Start: the world starts to fade to dark
    [ContextMenu("Test in Play mode: Dim")]
    public void Dim()
    {
        if (_dimming || !isActiveAndEnabled) return;

        _dimming = true;
        _dim = 0f;

        Shader.SetGlobalVectorArray(FlashPosId, _noFlash);
        Shader.SetGlobalVectorArray(FlashPowerId, _noFlash);
        Push();                                  // same frame: the world is still fully lit, so nothing pops
        Shader.SetGlobalFloat(OnId, 1f);
    }

    // On Climax: the world lights up again (with the Wave: from the portal outward)
    [ContextMenu("Test in Play mode: Climax")]
    public void Climax()
    {
        if (!_dimming) Dim();
        _climaxStarted = true;
    }

    // To look at the whole thing without playing the boss: dark first, then the wave from the ball
    [ContextMenu("Test in Play mode: Dim, then Climax with the wave from the ball")]
    private void TestAll()
    {
        Dim();
        _dim = 1f;
        Climax();
        if (Wave != null && _ball != null) Wave.Play(_ball.position);
    }

#if UNITY_EDITOR
    [ContextMenu("Test in Play mode: Dim", true)]
    [ContextMenu("Test in Play mode: Climax", true)]
    [ContextMenu("Test in Play mode: Dim, then Climax with the wave from the ball", true)]
    private bool CanTest()
    {
        return Application.isPlaying && isActiveAndEnabled;
    }
#endif

    // ------------------------------------------------------------------
    // EVERY FRAME (after the ball moved)
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        if (!_dimming) return;

        float dt = Time.deltaTime;
        _dim = Mathf.MoveTowards(_dim, 1f, dt / DimTime);
        if (_climaxStarted) _climax = Mathf.MoveTowards(_climax, 1f, dt / ClimaxTime);

        Push();
    }

    private void Push()
    {
        float dim = Mathf.SmoothStep(0f, 1f, _dim);
        float climax = Mathf.SmoothStep(0f, 1f, _climax);
        Darkness = dim * (1f - climax);

        // the light of the world before the climax: from fully lit (1) down to Dark Light
        float before = Mathf.Lerp(1f, DarkLight, dim);

        // with a wave, the wave itself lights what it passes: the rest stays dark until it arrives (like the tutorial)
        float spread = Wave != null ? 0f : climax;
        float light = Mathf.Lerp(before, 1f, spread);

        // the props were lit during play, so they go dark with the world (x = terrain, w = props)
        float propGlow = PropFaintOutline * dim;
        Shader.SetGlobalVector(WorldId, new Vector4(light, FaintOutline, propGlow, light));

        Color tint = ClimaxTint * ClimaxBrightness;
        Shader.SetGlobalVector(TintId, new Vector4(tint.r, tint.g, tint.b, spread));

        Vector3 ball = _ball.position + _ball.up * BallCenterHeight;
        Shader.SetGlobalVector(HaloId, new Vector4(ball.x, ball.y, ball.z, HaloStrength));
        Shader.SetGlobalVector(HaloSizeId, new Vector4(HaloInner, Mathf.Max(HaloOuter, HaloInner + 0.01f), 0f, 0f));

        Shader.SetGlobalVector(FlashTintId, Vector4.zero);
        Shader.SetGlobalVector(PropGlowId, new Vector4(PropGlowColor.r, PropGlowColor.g, PropGlowColor.b, 0f));
        Shader.SetGlobalVector(PropFadeId, new Vector4(PropFadeStart, Mathf.Max(PropFadeEnd, PropFadeStart + 0.01f), 0f, 0f));
    }
}
