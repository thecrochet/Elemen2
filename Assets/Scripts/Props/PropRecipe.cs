using UnityEngine;

[CreateAssetMenu(fileName = "PropRecipe", menuName = "Elemento/Props/Prop Recipe")]
public class PropRecipe : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Output prefab file name without .prefab extension.")]
    public string PrefabName = "BG_NewProp";

    [Tooltip("Procedural shape recipe used by PropGenerator.")]
    public PropShapeType ShapeType = PropShapeType.RAMStickTower;

    [Tooltip("Depth band determining default material family and Z range.")]
    public PropBand Band = PropBand.Far;

    [Tooltip("Default world palette used when building this prefab.")]
    public PropWorld World = PropWorld.Fire;

    [Tooltip("If true, Prop Forge saves under Assets/Prefabs/Props/<World>/ instead of Assets/Prefabs/Props/.")]
    public bool IsSignature = false;

    [Header("Dimensions")]
    [Tooltip("Primary body dimensions (Width, Height, Depth) in world units.")]
    public Vector3 Size = new Vector3(4f, 16f, 0.5f);

    [Tooltip("Secondary detail dimensions (teeth, pins, fins, face chips) in world units.")]
    public Vector3 SecondarySize = new Vector3(0.25f, 0.6f, 0.25f);

    [Tooltip("Radius for cylindrical or radial parts (e.g. CapacitorPillar).")]
    public float Radius = 1.6f;

    [Tooltip("Segment count for cylindrical/radial shapes.")]
    [Range(4, 32)]
    public int Sides = 12;

    [Header("Counts & Spacing")]
    [Tooltip("Primary repetition count (teeth, fins, pins per side, ribbon strips).")]
    [Range(1, 32)]
    public int PrimaryCount = 10;

    [Tooltip("Secondary repetition count (face chips, pulse overlay strips).")]
    [Range(0, 16)]
    public int SecondaryCount = 4;

    [Tooltip("Gap or pitch between repeated elements in world units.")]
    public float Spacing = 0.5f;

    [Tooltip("Vertical sag for swooping cables/ribbons.")]
    public float Sag = 2.4f;

    [Tooltip("LineRenderer width in world units.")]
    public float LineWidth = 0.12f;

    [Tooltip("Curve subdivisions for LineRenderer cables.")]
    [Range(2, 32)]
    public int LineSegments = 16;

    [Header("Effects")]
    [Tooltip("Optional DepthTint (off by default — MaterialPropertyBlocks break SRP Batcher batching).")]
    public bool AddDepthTint = false;

    [Tooltip("Default DepthTint blend strength (0 = none, 1 = full fog at FarZ).")]
    [Range(0f, 1f)]
    public float DepthTintStrength = 0.65f;

    [Tooltip("Attach ForegroundFade (FG band props only).")]
    public bool AddForegroundFade = false;

    [Tooltip("Overlay scrolling TracePulse LineRenderers on cable/trace props.")]
    public bool AddTracePulseOverlay = false;

    [Tooltip("Attach PropSpin for constant rotation.")]
    public bool AddPropSpin = false;

    [Tooltip("Rotation axis for PropSpin.")]
    public Vector3 SpinAxis = Vector3.forward;

    [Tooltip("Rotation speed in degrees/sec for PropSpin.")]
    public float SpinSpeed = 15f;

    [Tooltip("Attach PropDrift for slow bob/float motion.")]
    public bool AddPropDrift = false;

    [Tooltip("Drift axis for PropDrift.")]
    public Vector3 DriftAxis = Vector3.up;

    [Tooltip("Drift distance in world units for PropDrift.")]
    public float DriftRange = 0.6f;

    [Tooltip("Drift speed for PropDrift.")]
    public float DriftSpeed = 0.45f;

    [Tooltip("Drift mode for PropDrift (SineBob or UpwardWrap).")]
    public PropDrift.DriftMode DriftMode = PropDrift.DriftMode.SineBob;

    [Tooltip("Attach LEDBlink to child indicator renderers.")]
    public bool AddLEDBlink = false;

    [Tooltip("Blink pattern for LEDBlink.")]
    public LEDBlink.BlinkPattern LEDPattern = LEDBlink.BlinkPattern.Chase;

    [Tooltip("Attach GlitchFlicker for occasional far-prop jitter/flicker.")]
    public bool AddGlitchFlicker = false;

    [Header("Layout & Special Materials")]
    [Tooltip("Horizontal orientation (e.g. CircuitTrace_Floor vs Wall).")]
    public bool HorizontalLayout = false;

    [Tooltip("Optional surface material override (for world-signature special shaders like DashZone/Coolant).")]
    public Material OverrideSurfaceMaterial;

    [Tooltip("Optional accent/secondary material (e.g. CrackOverlay, white stripe, coolant column core).")]
    public Material AccentSurfaceMaterial;

    [Tooltip("Optional spark prefab (e.g. FX_SparkArc for BG_LooseCable_Spark).")]
    public GameObject SparkPrefab;
}
