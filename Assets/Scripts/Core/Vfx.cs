using UnityEngine;

// Every particle effect of the BALL, by name (like Sfx does for sounds).
// Any script plays one with a single line:
//     Vfx.Play(VfxType.Jump, position, rotation);                  a neutral burst
//     Vfx.PlayTinted(VfxType.Respawn, position, rotation, power);  a burst in the color of an element
//     Vfx.SetLoop(VfxType.DashTrail, true);                        a continuous effect, follows the ball
// If there is no Vfx object in the scene, these lines simply do nothing.
//
// SETUP (no wiring at all):
//   1) make an empty object "Vfx" with this script (put it at position 0,0,0, rotation 0,0,0)
//   2) under it, create one Particle System per effect and NAME it FX_ + the name in the list below
//      (FX_Jump, FX_Land, FX_DashTrail, FX_AmbientFire...). A name without FX_ is ignored (a warning shows in the editor). The script finds them by name when the game starts.
//   3) drag the Ball (the mesh) into "Follow"
//   A name that is missing is just skipped, so you can build the effects one at a time.
//   If an effect has several layers (a ring + sparks), make the extra layers CHILDREN of the named
//   Particle System: they play, stop and move together with it.
//
// SHOP SKINS: with no power, the tinted effects (run trail, wall slide, wall jump, idle sparks, death, respawn, zone dash)
// take 2 colors of the bought skin. The element moves keep the color of their element, and Jump and Land stay white.
// The stock ball keeps Spark Color. BallGlow uses the same colors (see ReadSkinColors).
//
// No garbage while playing: everything is found once in Awake (a small one only when the skin changes).
public enum VfxType
{
    // one-shot effects: played at a position
    Jump,
    DoubleJump,
    WallJump,
    Land,
    DashStart,
    GroundPoundStart,
    GroundPoundImpact,
    GlideOpen,
    GravityFlip,
    PowerUpCollect,
    Respawn,
    Death,

    // looping effects, in the color of the current element: ON/OFF, follow the ball
    DashTrail,
    RunTrail,       // a soft light trace while running fast on the ground
    WallSlide,
    GlideStream,

    // looping effects with their own color: one is ON at a time, depending on the power
    AmbientSpark,    // no power
    AmbientFire,
    AmbientWater,
    AmbientAir,
    AmbientEarth,
    AmbientAether    // the dark power (optional: a missing system is just skipped)
}

public class Vfx : MonoBehaviour
{
    public static Vfx Instance { get; private set; }

    // ------------------------------------------------------------------
    // THE ONE-LINE API
    // ------------------------------------------------------------------
    public static void Play(VfxType type, Vector3 position)
    {
        if (Instance != null)
            Instance.PlayInternal(type, position, Quaternion.identity, false, PowerUpType.None);
    }

    public static void Play(VfxType type, Vector3 position, Quaternion rotation)
    {
        if (Instance != null)
            Instance.PlayInternal(type, position, rotation, false, PowerUpType.None);
    }

    // Same, but the particles get the color of the element
    public static void PlayTinted(VfxType type, Vector3 position, Quaternion rotation, PowerUpType element)
    {
        if (Instance != null)
            Instance.PlayInternal(type, position, rotation, true, element);
    }

    // Starts or stops a looping effect
    public static void SetLoop(VfxType type, bool on)
    {
        if (Instance != null)
            Instance.SetLoopInternal(type, on);
    }

    // Same, but the movement effect gets the color of the move's own element
    // (a ball with the gold base skin still dashes with a fire trail)
    public static void SetLoop(VfxType type, bool on, PowerUpType element)
    {
        if (Instance != null)
            Instance.SetLoopInternal(type, on, element, true);
    }

    // The power changed: the right ambient effect turns on, and the movement loops turn off
    public static void SetPower(PowerUpType power)
    {
        if (Instance != null)
            Instance.SetPowerInternal(power);
    }

    // Stops every looping effect (the particles already in the air finish by themselves)
    public static void StopLoops()
    {
        if (Instance != null)
            Instance.StopLoopsInternal();
    }

    // ------------------------------------------------------------------
    // SETTINGS
    // ------------------------------------------------------------------
    // The ball (mesh). The looping effects follow its position.
    public Transform Follow;

    [Header("Element colors (for the tinted effects)")]
    public Color SparkColor = new Color(1f, 0.9f, 0.3f, 1f);   // no power
    public Color FireColor = new Color(1f, 0.45f, 0.1f, 1f);
    public Color WaterColor = new Color(0.3f, 0.85f, 1f, 1f);
    public Color AirColor = new Color(0.8f, 0.95f, 1f, 1f);
    public Color EarthColor = new Color(0.8f, 0.5f, 0.25f, 1f);
    public Color AetherColor = new Color(0.6f, 0.2f, 1f, 1f);

    [Header("Shop skins")]
    [Tooltip("On = with no power, the effects take the colors of the bought skin. Off = always Spark Color.")]
    public bool ColorsFromSkin = true;

    [Tooltip("How many particles take the skin's second color (0 = none, 0.35 = about 1 in 3).")]
    [Range(0f, 1f)] public float SecondColorShare = 0.35f;

    [System.Serializable]
    public class SkinColors
    {
        [Tooltip("The skin's material (the one in the SkinCatalog)")]
        public Material Skin;
        public Color Main = Color.white;
        public Color Second = Color.white;
    }

    [Tooltip("Only for a skin whose automatic colors you don't like. Empty = every skin is automatic.")]
    public SkinColors[] CustomSkinColors = new SkinColors[0];

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private const int FirstLoop = (int)VfxType.DashTrail;
    private const int LastTintedLoop = (int)VfxType.GlideStream;

    private ParticleSystem[] _roots;        // the system with the exact name, one per effect
    private ParticleSystem[][] _groups;     // the root + its children (all of them get the color)
    private Quaternion[] _baseRotation;     // the rotation we gave each system in the scene
    private bool[] _loopOn;

    private BallVisuals _ball;
    private Material _seenMaterial;                      // what the ball wore last frame
    private Material _equippedSkin;                      // the shop skin the colors below come from (null = stock ball)
    private bool _skinRead;
    private bool _hasSkin;                               // true = a shop skin is equipped and its colors were found
    private ParticleSystem.MinMaxGradient _skinColors;   // its 2 colors, picked at random per particle

    private void Awake()
    {
        Instance = this;

        int count = System.Enum.GetValues(typeof(VfxType)).Length;
        _roots = new ParticleSystem[count];
        _groups = new ParticleSystem[count][];
        _baseRotation = new Quaternion[count];
        _loopOn = new bool[count];

        // find every Particle System under this object whose name is a VfxType
        // (this runs once, so the garbage of the search doesn't matter)
        ParticleSystem[] all = GetComponentsInChildren<ParticleSystem>(true);

        for (int i = 0; i < all.Length; i++)
        {
            // the name must be FX_ + the effect name (FX_Jump, FX_Land, FX_DashTrail...)
            string systemName = all[i].name;

            if (!systemName.StartsWith("FX_"))
            {
#if UNITY_EDITOR
                // a plain name like "Jump" is no longer used: tell the developer (editor only)
                if (System.Enum.TryParse(systemName, true, out VfxType _))
                    Debug.LogWarning("Vfx: '" + systemName + "' is ignored, rename it FX_" + systemName, all[i]);
#endif
                continue;
            }

            if (!System.Enum.TryParse(systemName.Substring(3), true, out VfxType type)) continue;

            int index = (int)type;
            if (_roots[index] != null) continue;

            _roots[index] = all[i];
            _baseRotation[index] = all[i].transform.rotation;
            _groups[index] = all[i].GetComponentsInChildren<ParticleSystem>(true);
        }
    }

    private void Start()
    {
        FindBall();

        // at the start of the level: the spark of the "no power" ball
        // (unless the player already told us its power, for example a Starting Power set for testing)
        if (!_powerApplied)
            SetPowerInternal(PowerUpType.None);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // The looping effects follow the ball (position only: their own rotation stays)
    private void LateUpdate()
    {
        // the ball changed its look (the shop, a gate, a move): maybe another skin was equipped
        if (_ball != null && _ball.BallRenderer != null && _ball.WornMaterial != _seenMaterial)
            ReadEquippedSkin();

        if (Follow == null) return;

        for (int i = FirstLoop; i < _roots.Length; i++)
        {
            if (_loopOn[i] && _roots[i] != null)
                _roots[i].transform.position = Follow.position;
        }
    }

    // ------------------------------------------------------------------
    // PLAYING
    // ------------------------------------------------------------------
    private void PlayInternal(VfxType type, Vector3 position, Quaternion rotation, bool tinted, PowerUpType element)
    {
        int index = (int)type;
        ParticleSystem root = _roots[index];
        if (root == null) return;

        // the effect is placed at the position, and turned with the ball (so it follows a gravity flip)
        root.transform.SetPositionAndRotation(position, rotation * _baseRotation[index]);

        if (tinted)
            Paint(index, element);

        // stop emitting first, so Play() restarts even if the last play is not over yet.
        // (the particles already flying are not cleared)
        root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        root.Play(true);
    }

    private void SetLoopInternal(VfxType type, bool on)
    {
        SetLoopInternal(type, on, _currentPower, false);
    }

    private void SetLoopInternal(VfxType type, bool on, PowerUpType element, bool useElement)
    {
        int index = (int)type;
        if (_loopOn[index] == on) return;       // nothing changed: nothing to do
        _loopOn[index] = on;

        ParticleSystem root = _roots[index];
        if (root == null) return;

        if (on)
        {
            // the movement loops take the color of the current element, the ambient ones keep their own
            // (except the sparks of the "no power" ball: they follow the skin)
            if (index <= LastTintedLoop)
                Paint(index, useElement ? element : _currentPower);
            else if (type == VfxType.AmbientSpark)
                Paint(index, PowerUpType.None);

            if (Follow != null)
                root.transform.position = Follow.position;

            root.Play(true);
        }
        else
        {
            root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private PowerUpType _currentPower = PowerUpType.None;
    private bool _powerApplied;     // true once SetPower was called (so Start doesn't overwrite it)

    private void SetPowerInternal(PowerUpType power)
    {
        _currentPower = power;
        _powerApplied = true;

        // the movement effects stop (a new power = a clean start)
        SetLoopInternal(VfxType.DashTrail, false);
        SetLoopInternal(VfxType.RunTrail, false);
        SetLoopInternal(VfxType.WallSlide, false);
        SetLoopInternal(VfxType.GlideStream, false);

        // only the ambient effect of this element is on
        SetLoopInternal(VfxType.AmbientSpark, power == PowerUpType.None);
        SetLoopInternal(VfxType.AmbientFire, power == PowerUpType.Fire);
        SetLoopInternal(VfxType.AmbientWater, power == PowerUpType.Water);
        SetLoopInternal(VfxType.AmbientAir, power == PowerUpType.Air);
        SetLoopInternal(VfxType.AmbientEarth, power == PowerUpType.Earth);
        SetLoopInternal(VfxType.AmbientAether, power == PowerUpType.Aether);
    }

    private void StopLoopsInternal()
    {
        for (int i = FirstLoop; i < _roots.Length; i++)
            SetLoopInternal((VfxType)i, false);
    }

    // ------------------------------------------------------------------
    // COLORS
    // ------------------------------------------------------------------
    private void Paint(int index, PowerUpType element)
    {
        // no power + a shop skin = the colors of the skin. Everything else = one color, as before
        if (element == PowerUpType.None && ColorsFromSkin)
        {
            if (!_skinRead) ReadEquippedSkin();

            if (_hasSkin)
            {
                SetColor(index, _skinColors);
                return;
            }
        }

        SetColor(index, GetColor(element));
    }

    private void SetColor(int index, ParticleSystem.MinMaxGradient color)
    {
        ParticleSystem[] group = _groups[index];
        if (group == null) return;

        for (int i = 0; i < group.Length; i++)
        {
            ParticleSystem.MainModule main = group[i].main;
            main.startColor = color;
        }
    }

    private Color GetColor(PowerUpType element)
    {
        switch (element)
        {
            case PowerUpType.Fire: return FireColor;
            case PowerUpType.Water: return WaterColor;
            case PowerUpType.Air: return AirColor;
            case PowerUpType.Earth: return EarthColor;
            case PowerUpType.Aether: return AetherColor;
            default: return SparkColor;
        }
    }

    // ------------------------------------------------------------------
    // SHOP SKINS
    // ------------------------------------------------------------------
    private void FindBall()
    {
        if (_ball != null) return;

        if (Follow != null) _ball = Follow.GetComponentInParent<BallVisuals>(true);
        if (_ball == null) _ball = FindFirstObjectByType<BallVisuals>();
    }

    private void ReadEquippedSkin()
    {
        FindBall();
        if (_ball == null) return;

        bool firstTime = !_skinRead;
        _skinRead = true;
        _seenMaterial = _ball.BallRenderer != null ? _ball.WornMaterial : null;

        // null = the stock ball, which keeps Spark Color
        Material skin = _ball.Skins != null ? _ball.Skins.EquippedMaterial : null;

        // the ball only changed for a move or a gate: same skin, nothing to do.
        // (In the Editor it is read again every time, so you can tune the colors during Play.)
        if (!firstTime && skin == _equippedSkin && !Application.isEditor) return;
        _equippedSkin = skin;

        _hasSkin = ReadSkinColors(skin, out Color main, out Color second);

        if (_hasSkin)
        {
            // particle colors are normal (gamma) colors, Unity converts them by itself
            main = Brightest(main).gamma;
            second = Brightest(second).gamma;

            // two flat colors, no blend: a particle gets one or the other
            Gradient two = new Gradient { mode = GradientMode.Fixed };
            float share = Mathf.Clamp(1f - SecondColorShare, 0.001f, 1f);
            two.SetKeys(
                new[] { new GradientColorKey(main, share), new GradientColorKey(share < 1f ? second : main, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });

            _skinColors = new ParticleSystem.MinMaxGradient(two) { mode = ParticleSystemGradientMode.RandomColor };
        }

        // the loops that are already running change right away
        if (_loopOn[(int)VfxType.AmbientSpark]) Paint((int)VfxType.AmbientSpark, PowerUpType.None);
        if (_loopOn[(int)VfxType.RunTrail]) Paint((int)VfxType.RunTrail, _currentPower);
    }

    // some skins are much brighter than others: keep the hue, with the brightest channel at 1
    private static Color Brightest(Color color)
    {
        float max = Mathf.Max(color.maxColorComponent, 0.05f);
        return new Color(color.r / max, color.g / max, color.b / max, 1f);
    }

    private static readonly int RimId = Shader.PropertyToID("_RimColor");
    private static readonly int RimGlowId = Shader.PropertyToID("_RimGlowColor");
    private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
    private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
    private static readonly int StarId = Shader.PropertyToID("_StarColor");
    private static readonly int TreeId = Shader.PropertyToID("_TreeColor");
    private static readonly int SnowmanId = Shader.PropertyToID("_SnowmanColor");
    private static readonly int ScarfId = Shader.PropertyToID("_ScarfColor");

    // The 2 colors of any ball material (linear values, can be brighter than 1). Also used by BallGlow.
    // Order: Custom Skin Colors, then the pattern colors of the skin, then its rim. False = no color found.
    public static bool ReadSkinColors(Material skin, out Color main, out Color second)
    {
        main = Color.white;
        second = Color.white;
        if (skin == null) return false;

        SkinColors[] custom = Instance != null ? Instance.CustomSkinColors : null;
        for (int i = 0; custom != null && i < custom.Length; i++)
        {
            if (custom[i] == null || custom[i].Skin != skin) continue;
            main = custom[i].Main.linear;
            second = custom[i].Second.linear;
            return true;
        }

        if (skin.HasProperty(ColorAId) && skin.HasProperty(ColorBId))           // Wireframe, Synthwave, Circuit, Glitch, Galaxy
        {
            main = skin.GetColor(ColorBId);
            second = skin.GetColor(ColorAId);
        }
        else if (skin.HasProperty(StarId) && skin.HasProperty(TreeId))          // Christmas tree: gold star, green tree
        {
            main = skin.GetColor(StarId);
            second = skin.GetColor(TreeId).linear;      // not an HDR color: it has to be converted
        }
        else if (skin.HasProperty(SnowmanId) && skin.HasProperty(ScarfId))      // Snowman: white snow, red scarf
        {
            main = skin.GetColor(SnowmanId).linear;
            second = skin.GetColor(ScarfId).linear;
        }
        else if (skin.HasProperty(RimId))
        {
            main = second = skin.GetColor(RimId);
        }
        else if (skin.HasProperty(RimGlowId))
        {
            main = second = skin.GetColor(RimGlowId);
        }
        else
        {
            return false;
        }

        // an almost black pattern color would give invisible particles: use the other one
        if (second.maxColorComponent < 0.05f) second = main;
        if (main.maxColorComponent < 0.05f) main = second;
        return main.maxColorComponent >= 0.05f;
    }
}