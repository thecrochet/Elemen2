using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A laser between two electrodes that switches on and off on a rhythm. Touch the beam while it is ON and you die.
// The player must pass OVER or UNDER it (or wait for it to switch off).
//
//   OFF  ->  WARN (the beam flickers, still harmless)  ->  ON (deadly)  ->  OFF ...
//
// STRUCTURE (the menu GameObject > Elemento > Hazards > Laser Beam builds it):
//   LaserBeam        this script. Its position = the FACE of electrode A. The beam goes along the RED arrow (+X).
//    +- ElectrodeA   picture at the start (no collider)
//    +- ElectrodeB   picture at the end (no collider). Placed by the script at "Length".
//    +- Beam         the beam picture (NeonShapeMesh). Hidden while OFF, flickers while WARN.
//    +- KillZone     Box Collider [trigger] + Hazard. Only enabled while ON.
//
// AIM: rotate the root around Z (0 = horizontal beam, 90 = vertical beam). Change Length, never the scale.
// Put one wall behind each electrode (the electrodes stick out 0.5 units beyond the beam ends).
//
// FAIRNESS: it follows the LEVEL CLOCK like every other moving hazard, so every retry is identical.
// Use "Time Offset" to put two lasers out of step.
[DisallowMultipleComponent]
public class LaserBeam : MonoBehaviour, IResettable
{
    [Header("Size (world units)")]
    // Free distance between the two electrodes
    [Min(1f)] public float Length = 8f;

    // Thickness of the beam picture. The deadly part is a bit thinner (85 percent).
    [Min(0.1f)] public float Thickness = 0.35f;

    [Header("Rhythm (seconds)")]
    // How long the beam is ON (deadly)
    public float OnTime = 1.5f;

    // How long it is OFF, INCLUDING the warning at the end
    public float OffTime = 1.5f;

    // The last part of the OFF time: the beam flickers to say it is about to switch on
    public float WarnTime = 0.5f;

    // Shifts the rhythm (so two lasers are not in step)
    public float TimeOffset = 0f;

    [Header("Parts (filled by the menu)")]
    public NeonShapeMesh BeamShape;
    public Collider KillZone;
    public Transform ElectrodeA;
    public Transform ElectrodeB;

    private enum Phase
    {
        Off,
        Warn,
        On
    }

    private Phase _phase = Phase.Off;
    private float _time;            // the laser's own clock
    private float _committedTime;   // the "save": the clock at the last checkpoint
    private float _period;
    private float _warn;
    private Renderer _beamRenderer;
    private bool _beamVisible = true;

    private void Start()
    {
        Apply();

        if (BeamShape != null)
            _beamRenderer = BeamShape.GetComponent<Renderer>();

        _warn = Mathf.Clamp(WarnTime, 0f, OffTime);
        _period = Mathf.Max(OnTime + OffTime, 0.1f);

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Refresh(true);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Colliders change in the physics step
    private void FixedUpdate()
    {
        // only runs while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        Refresh(false);
    }

    // Where we are in the cycle. "t" is the time inside the cycle.
    private Phase Evaluate(out float t)
    {
        t = Mathf.Repeat(_time + TimeOffset, _period);

        if (t < OffTime - _warn) return Phase.Off;
        if (t < OffTime) return Phase.Warn;
        return Phase.On;
    }

    private void Refresh(bool force)
    {
        Phase phase = Evaluate(out float t);

        if (force || phase != _phase)
        {
            _phase = phase;

            if (KillZone != null)
                KillZone.enabled = phase == Phase.On;
        }

        // the picture: hidden when OFF, steady when ON, blinking when WARN
        bool visible = phase == Phase.On;

        if (phase == Phase.Warn)
        {
            // with "Flashing effects" off in the options the blink is slow and gentle
            float period = GameSettings.Flashes ? 0.14f : 0.5f;
            visible = Mathf.Repeat(t, period) < period * 0.5f;
        }

        if (_beamRenderer != null && visible != _beamVisible)
        {
            _beamVisible = visible;
            _beamRenderer.enabled = visible;
        }
        else if (_beamRenderer != null && force)
        {
            _beamRenderer.enabled = visible;
            _beamVisible = visible;
        }
    }

    // Puts the beam, the kill zone and the second electrode at the right size and place
    public void Apply()
    {
        Length = Mathf.Max(1f, Length);
        Thickness = Mathf.Max(0.1f, Thickness);

        if (BeamShape != null)
        {
            // a square column lying along +X: the column is built along its local Y, so the picture is turned -90 around Z
            BeamShape.Shape = NeonShapeMesh.ShapeType.Prism;
            BeamShape.Sides = 4;
            BeamShape.RotationOffset = 45f;
            BeamShape.Radius = Thickness * 0.7071f;
            BeamShape.Height = Length;
            BeamShape.FitBoxCollider = false;
            BeamShape.transform.localPosition = Vector3.zero;
            BeamShape.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            BeamShape.Build();
        }

        if (KillZone is BoxCollider box)
        {
            box.isTrigger = true;
            box.size = new Vector3(Length, Thickness * 0.85f, 1.5f);
            box.center = new Vector3(Length * 0.5f, 0f, 0f);
        }

        if (ElectrodeB != null)
            ElectrodeB.localPosition = new Vector3(Length, 0f, 0f);
    }

    // SAVE (start of the level and at each checkpoint)
    public void CommitState()
    {
        _committedTime = _time;
    }

    // LOAD (at each respawn)
    public void ResetObject()
    {
        _time = _committedTime;
        Refresh(true);
    }

#if UNITY_EDITOR
    // building a mesh inside OnValidate is not allowed, so we wait one editor step
    private void OnValidate()
    {
        EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying)
                Apply();
        };
    }

    // The deadly area, even while the beam is OFF, and the timing
    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.25f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(Length * 0.5f, 0f, 0f), new Vector3(Length, Thickness * 0.85f, 1.5f));
    }

    private void OnDrawGizmosSelected()
    {
        Handles.Label(transform.position + transform.up * 0.8f,
            "on " + OnTime.ToString("0.0") + " s / off " + OffTime.ToString("0.0") + " s / warn " + WarnTime.ToString("0.0") + " s");
    }

    // ------------------------------------------------------------------
    // MENU
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Laser Beam", false, 40)]
    private static void CreateLaserBeam(MenuCommand command)
    {
        bool ok = EditorUtility.DisplayDialog("Create Laser Beam?",
            "This will create, in the scene:\n\n" +
            "- LaserBeam: the script, 8 units long, 1.5 s on / 1.5 s off, 0.5 s warning\n" +
            "- ElectrodeA and ElectrodeB: two hexagon pictures (no collider)\n" +
            "- Beam: a thin neon column (no collider)\n" +
            "- KillZone: a trigger box + Hazard, switched on only while the beam is ON\n\n" +
            "It uses your existing materials M_Shape_Danger and M_Level_Shape (nothing new is created).\n" +
            "It does not change anything that exists.", "Create", "Cancel");

        if (!ok) return;

        GameObject root = new GameObject("LaserBeam");
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create Laser Beam");

        LaserBeam laser = root.AddComponent<LaserBeam>();

        Material danger = ElementoMaterials.Find("M_Shape_Danger", "Elemento/NeonShape");
        Material metal = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");

        // electrode A sticks out to the left of the beam start, B to the right of the beam end
        laser.ElectrodeA = MakeShape("ElectrodeA", root.transform, Vector3.zero, new Vector3(0f, 0f, 90f), 6, 0.55f, 0.5f, 0f, metal).transform;
        laser.ElectrodeB = MakeShape("ElectrodeB", root.transform, new Vector3(laser.Length, 0f, 0f), new Vector3(0f, 0f, -90f), 6, 0.55f, 0.5f, 0f, metal).transform;
        laser.BeamShape = MakeShape("Beam", root.transform, Vector3.zero, new Vector3(0f, 0f, -90f), 4, 0.25f, laser.Length, 45f, danger);

        GameObject kill = new GameObject("KillZone");
        kill.transform.SetParent(root.transform, false);
        BoxCollider box = kill.AddComponent<BoxCollider>();
        box.isTrigger = true;
        kill.AddComponent<Hazard>();
        laser.KillZone = box;

        laser.Apply();
        Selection.activeGameObject = root;
    }

    // an empty child with a NeonShapeMesh Prism (no collider)
    private static NeonShapeMesh MakeShape(string name, Transform parent, Vector3 position, Vector3 euler,
                                           int sides, float radius, float height, float rotationOffset, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(euler);

        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.Shape = NeonShapeMesh.ShapeType.Prism;
        shape.Sides = sides;
        shape.Radius = radius;
        shape.Height = height;
        shape.RotationOffset = rotationOffset;
        shape.FitBoxCollider = false;
        shape.Build();
        return shape;
    }
#endif
}
