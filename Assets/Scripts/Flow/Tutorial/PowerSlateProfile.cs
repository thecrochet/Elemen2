using UnityEngine;

// PowerSlateProfile: WHAT the power slate says and HOW it looks for one power (one asset per power:
// PowerSlate_Base, PowerSlate_Fire, PowerSlate_Earth, PowerSlate_Water, PowerSlate_Air in Assets/Data/Ceremony).
// The slate is the big 3D title ("ARC // CAPTURED") that appears around the ball right after the break.
// The CeremonyProfile of the power points to this asset (slot "Slate"). The layout (where each piece sits) is in the
// prefab PowerSlate (Assets/Prefabs/Tutorial). This asset only changes the texts, the colours and the rhythm.
// New one: right-click in the Project window > Create > Elemento > Power Slate Profile.
[CreateAssetMenu(fileName = "PowerSlate_New", menuName = "Elemento/Power Slate Profile")]
public class PowerSlateProfile : ScriptableObject
{
    // What turns on the orbits. (Add new ones at the end only: the assets save the number.)
    public enum OrbiterKind { Dots, Rocks, Drops, None, Orbs, Flames }

    [Header("The slate")]
    [Tooltip("The prefab with the PowerSlate component (Assets/Prefabs/Tutorial/PowerSlate).")]
    public PowerSlate Prefab;

    [Header("Texts")]
    public string Title = "ARC // CAPTURED";
    [Tooltip("Size of the big title. 1 = as built in the prefab. Lower it for a long title (PYROLYSIS // CAPTURED: about 0.75).")]
    [Range(0.4f, 1.5f)] public float TitleScale = 1f;
    public string Subtitle = "ELECTRON CAPTURE COMPLETE";
    [Tooltip("The word in front of the counter.")]
    public string StatLabel = "CONDUCTIVITY";
    [Tooltip("The counter goes from 0 to this number while the bar fills.")]
    public int StatValue = 100;
    [Tooltip("Written after the number.")]
    public string StatSuffix = "%";
    [Tooltip("The 4 small labels with their lines: top left, top right, bottom left, bottom right.")]
    public string[] Callouts = { "ELECTRON // ORBITAL", "RING INTEGRITY // STABLE", "CORE CHARGE // NOMINAL", "FILAMENT // ACTIVE" };
    [Tooltip("Tiny code, bottom left.")]
    public string CornerLeft = "SYS // PWR.01";
    [Tooltip("Tiny code, bottom right.")]
    public string CornerRight = "E-01 // CAPTURED";

    [Header("Colours (take them from the ball skin of this power)")]
    [Tooltip("The power colour (HDR): lines, orbits, filaments, glow. Base = the gold of M_Ball_BaseSpark.")]
    [ColorUsage(false, true)] public Color PowerColor = new Color(2f, 1.6f, 0.4f, 1f);
    [Tooltip("The face of the title letters.")]
    public Color TitleFace = new Color(1f, 0.973f, 0.839f, 1f);              // #FFF8D6
    [Tooltip("The bright side of the bevel of the title.")]
    public Color BevelHighlight = new Color(1f, 0.914f, 0.478f, 1f);         // #FFE97A
    [Tooltip("The dark side of the letters (the thickness seen from the side).")]
    public Color BevelShadow = new Color(0.478f, 0.357f, 0f, 1f);            // #7A5B00
    [Tooltip("The glow around the title letters (HDR).")]
    [ColorUsage(true, true)] public Color TitleGlow = new Color(1.6f, 1.34f, 0.55f, 0.7f);   // #FFE45E, brighter
    [Tooltip("The blurred copy behind the title (HDR, alpha = how strong).")]
    [ColorUsage(true, true)] public Color HaloColor = new Color(1.2f, 0.9f, 0.2f, 0.35f);
    [Tooltip("Subtitle and stat word.")]
    public Color LabelColor = new Color(1f, 0.93f, 0.62f, 1f);
    [Tooltip("The counter (100%).")]
    public Color StatValueColor = new Color(0.62f, 1f, 0.42f, 1f);
    [Tooltip("The callouts and the corner codes (gold at 80 percent).")]
    public Color SmallTextColor = new Color(1f, 0.89f, 0.37f, 0.8f);

    [Header("Rhythm (seconds)")]
    [Tooltip("The title slams in (grows down to its size and fades in, no white).")]
    [Min(0.05f)] public float TitleIn = 0.35f;
    [Tooltip("The rings, the orbits and the dashes fade in, starting this long after the title.")]
    [Min(0f)] public float RingsDelay = 0.1f;
    [Tooltip("The labels start to type in this long after the title.")]
    [Min(0f)] public float LabelsDelay = 0.3f;
    [Tooltip("Letters typed per second.")]
    [Min(1f)] public float TypeSpeed = 45f;
    [Tooltip("The bar starts to fill this long after the title.")]
    [Min(0f)] public float BarDelay = 0.45f;
    [Tooltip("The bar fills from 0 to 100 percent in this time.")]
    [Min(0.1f)] public float BarFillTime = 1f;
    [Tooltip("Everything is on screen and still for this long (time to read it).")]
    [Min(0f)] public float ReadTime = 3f;
    [Tooltip("The slate glitches out in this time (menu option Flashes OFF: a smooth fade instead).")]
    [Min(0.05f)] public float OutTime = 0.45f;

    [Header("Life")]
    [Tooltip("Electrons: turns per second around their orbit.")]
    public float ElectronSpeed = 0.35f;
    [Tooltip("Filaments: new jagged shapes per second (menu option Flashes OFF: at most 2).")]
    [Range(1f, 40f)] public float FilamentRate = 14f;

    [Header("Pieces of this element (the default values = the electricity look)")]
    [Tooltip("What turns on the orbits. Dots = glowing electrons (Base). Flames = Fire. Rocks = Earth. Drops = water drops. None = nothing (Water: only its vapour). Orbs = Aether: one coloured orb per power.")]
    public OrbiterKind Orbiters = OrbiterKind.Dots;
    [Tooltip("Size of the flames, rocks, drops or orbs (world units). Not used by the dots.")]
    [Range(0.05f, 1.5f)] public float OrbiterSize = 0.4f;
    [Tooltip("Flames only: how many, shared between the orbits.")]
    [Range(1, 12)] public int FlameCount = 6;
    [Tooltip("Rocks only: turns per second on themselves.")]
    public float OrbiterSpin = 0.12f;
    [Tooltip("M_Slate_Flame, M_Slate_Rock, M_Slate_Drop or M_Slate_Orb. Empty = the dots stay.")]
    public Material OrbiterMaterial;
    [Tooltip("Orbs only: one orb per colour in this list (Aether = the 5 powers: electricity, Fire, Earth, Air, Water).")]
    [ColorUsage(false, true)] public Color[] OrbColors = new Color[0];
    [Tooltip("ON = two crossed orbits (an X). OFF = one orbit only, like the rings of a planet (Air).")]
    public bool SecondOrbit = true;
    [Tooltip("The lightning around the ball.")]
    public bool Lightning = true;
    [Tooltip("More glowing rings around the ball, outside the two normal ones (the shockwave of Earth).")]
    [Range(0, 6)] public int ExtraRings = 0;
    [Tooltip("Distance between the extra rings (world units).")]
    [Range(0.02f, 0.6f)] public float ExtraRingGap = 0.13f;
    [Tooltip("How much the extra rings swell in and out (0.1 = 10 percent). 0 = still.")]
    [Range(0f, 0.5f)] public float ExtraRingPulse = 0f;

    [Header("Ribbons along the orbits (wind of Air, vapour of Water, hot air of Fire)")]
    [Tooltip("How many soft bands follow each orbit. 0 = none.")]
    [Range(0, 16)] public int Ribbons = 0;
    [Tooltip("M_Slate_Wind, M_Slate_Frost (Water), M_Slate_Heat (Fire) or M_Slate_Vapour. Empty = no ribbons.")]
    public Material RibbonMaterial;
    [Tooltip("How far apart the bands are (0 = all on the orbit, 1 = from half the size to one and a half).")]
    [Range(0f, 1.5f)] public float RibbonSpread = 0.3f;
    [Tooltip("Width of a band (world units).")]
    [Range(0.01f, 1.5f)] public float RibbonWidth = 0.3f;
    [Tooltip("How much the bands wave around the orbit (world units).")]
    [Range(0f, 0.6f)] public float RibbonWave = 0.1f;

    [Header("Glider wing above the ball (Air)")]
    [Tooltip("ON = the wing shows. OFF = only the wind.")]
    public bool Canopy = false;
    [Tooltip("M_Slate_Canopy. Empty = no wing.")]
    public Material CanopyMaterial;
    [Tooltip("Width, height of the arch, depth (world units).")]
    public Vector3 CanopySize = new Vector3(4.2f, 1f, 1.9f);
    [Tooltip("Where the wing sits, from the ball (world units).")]
    public Vector3 CanopyOffset = new Vector3(0.1f, 1.15f, 0.3f);
    [Tooltip("The tilt of the wing (degrees).")]
    public Vector3 CanopyTilt = new Vector3(-30f, 22f, -10f);
    [Tooltip("How many thin cords go from the wing to the ball. 0 = none.")]
    [Range(0, 12)] public int CanopyCords = 6;

    [Header("Turning back time (Aether)")]
    [Tooltip("Seconds after the title: what turns on the orbits slows down, stops, and goes BACKWARDS. 0 = never. " +
             "Try the moment when the bar is full (Bar Delay + Bar Fill Time).")]
    [Min(0f)] public float RewindAt = 0f;
    [Tooltip("How fast it goes back (1 = as fast as it went forward).")]
    [Range(0.1f, 5f)] public float RewindSpeed = 2f;
    [Tooltip("M_Slate_Arrow: a small arrowhead on each orbit, showing the way it turns. Empty = no arrow.")]
    public Material ArrowMaterial;
    [Tooltip("Size of the arrowheads (world units).")]
    [Range(0.05f, 1f)] public float ArrowSize = 0.34f;
    [Tooltip("How many ghosts of the ball make the trail. 0 = no trail.")]
    [Range(0, 16)] public int Ghosts = 0;
    [Tooltip("M_Slate_Ghost. Empty = no trail.")]
    public Material GhostMaterial;
    [Tooltip("Size of the ghost next to the ball (world units). The ball is 1.")]
    [Range(0.1f, 3f)] public float GhostSize = 1.3f;
    [Tooltip("Where the trail ends, from the ball (world units).")]
    public Vector3 GhostReach = new Vector3(3.9f, -1f, 0.5f);
    [Tooltip("After Rewind At, the trail goes back into the ball and comes out again, once in this many seconds.")]
    [Min(0.2f)] public float GhostLoop = 2.2f;

    // Seconds from the start of the slate to the moment it is fully on screen (the bar is full)
    public float InTime => Mathf.Max(BarDelay + BarFillTime, TitleIn);

    // Seconds from the start to the end of the glitch: the ceremony's Slate Hold should be at least this
    public float TotalTime => InTime + ReadTime + OutTime;
}
