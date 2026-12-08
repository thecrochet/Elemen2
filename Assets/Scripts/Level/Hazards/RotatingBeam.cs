using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A beam turret that turns around its center. The beam kills when it touches the ball.
// 1 beam, 2 beams (opposite each other) or 3 beams (120 degrees apart): change "Beam Count".
//
// STRUCTURE (the menu GameObject > Elemento > Hazards > Rotating Beam builds it):
//   RotatingBeam       empty parent, does NOT turn
//    +- Base           the turret picture (no collider)
//    +- Rotor          this script + a kinematic Rigidbody (added automatically). It is the part that turns.
//        +- Beam_0     Box Collider [trigger] + Hazard
//        |   +- Visual   the beam picture (NeonShapeMesh, no collider)
//        +- Beam_1     same (switched off while Beam Count is 1)
//        +- Beam_2     same (switched off while Beam Count is 1 or 2)
//
// FAIRNESS: it follows the LEVEL CLOCK like the SpinArm:
//   - it only turns while the level clock runs
//   - after a death it goes back to where it was at your last checkpoint
// So every retry shows exactly the same sweep. Use "Time Offset" to put two turrets out of step.
//
// SPEED LIMIT: tip speed (units/s) = (Start Offset + Length) x Spin Speed x 0.01745. Keep it under about 25.
// A negative Spin Speed turns the other way. Change Length, never the scale.
[RequireComponent(typeof(Rigidbody))]
public class RotatingBeam : MonoBehaviour, IResettable
{
    private const int MaxBeams = 3;
    private const float MaxTipSpeed = 25f;

    [Header("Beams")]
    [Range(1, MaxBeams)] public int BeamCount = 1;

    // Length of one beam, from where it starts to its tip (world units)
    [Min(1f)] public float Length = 8f;

    // Thickness of the beam picture. The deadly part is a bit thinner (85 percent).
    [Min(0.1f)] public float Thickness = 0.35f;

    // Distance between the center of the turret and the start of the beams (a safe circle in the middle)
    [Min(0f)] public float StartOffset = 0.7f;

    [Header("Spin")]
    // Degrees per second (negative = the other way). 60 = a full turn every 6 seconds.
    public float SpinSpeed = 60f;

    // Shifts the turret in its turn, in seconds
    public float TimeOffset = 0f;

    [Header("Parts (filled by the menu)")]
    public Transform[] Beams = new Transform[MaxBeams];
    public NeonShapeMesh[] BeamShapes = new NeonShapeMesh[MaxBeams];

    // How fast the tip travels (read only)
    public float TipSpeed => Mathf.Abs((StartOffset + Length) * SpinSpeed * Mathf.Deg2Rad);

    private Rigidbody _body;
    private Quaternion _startRotation;
    private float _time;            // the turret's own clock
    private float _committedTime;   // the "save": the clock at the last checkpoint

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();

        // a kinematic body moves only when WE tell it to (no gravity, no pushing)
        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        // the rotation you gave the rotor in the editor is its angle at time 0
        _startRotation = transform.rotation;

        Apply();

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // The turning runs in the physics step, like every moving object that can hurt
    private void FixedUpdate()
    {
        // only turns while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        _body.MoveRotation(CurrentRotation());
    }

    private Quaternion CurrentRotation()
    {
        float angle = SpinSpeed * (_time + TimeOffset);
        return Quaternion.AngleAxis(angle, Vector3.forward) * _startRotation;
    }

    // Puts the beams, their pictures and their trigger boxes at the right size, angle and count
    public void Apply()
    {
        Length = Mathf.Max(1f, Length);
        Thickness = Mathf.Max(0.1f, Thickness);
        StartOffset = Mathf.Max(0f, StartOffset);

        if (Beams == null) return;

        for (int i = 0; i < Beams.Length && i < MaxBeams; i++)
        {
            Transform beam = Beams[i];
            if (beam == null) continue;

            bool used = i < BeamCount;

            if (beam.gameObject.activeSelf != used)
                beam.gameObject.SetActive(used);

            if (!used) continue;

            // beams are spread evenly around the circle
            beam.localPosition = Vector3.zero;
            beam.localRotation = Quaternion.Euler(0f, 0f, 360f * i / BeamCount);

            if (beam.TryGetComponent(out BoxCollider box))
            {
                box.isTrigger = true;
                box.size = new Vector3(Length, Thickness * 0.85f, 1.5f);
                box.center = new Vector3(StartOffset + Length * 0.5f, 0f, 0f);
            }

            NeonShapeMesh shape = BeamShapes != null && i < BeamShapes.Length ? BeamShapes[i] : null;

            if (shape != null)
            {
                // a square column built along its local Y, turned -90 around Z so it lies along +X
                shape.Shape = NeonShapeMesh.ShapeType.Prism;
                shape.Sides = 4;
                shape.RotationOffset = 45f;
                shape.Radius = Thickness * 0.7071f;
                shape.Height = Length;
                shape.FitBoxCollider = false;
                shape.transform.localPosition = new Vector3(StartOffset, 0f, 0f);
                shape.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                shape.Build();
            }
        }
    }

    // SAVE: at the level start and at each checkpoint
    public void CommitState()
    {
        _committedTime = _time;
    }

    // LOAD: after a death, the turret goes back to its saved moment
    public void ResetObject()
    {
        _time = _committedTime;

        Quaternion rotation = CurrentRotation();
        transform.rotation = rotation;

        if (_body != null)
            _body.rotation = rotation;
    }

#if UNITY_EDITOR
    // building a mesh inside OnValidate is not allowed, so we wait one editor step
    private void OnValidate()
    {
        if (TipSpeed > MaxTipSpeed)
        {
            float maxSpin = MaxTipSpeed / ((StartOffset + Length) * Mathf.Deg2Rad);
            Debug.LogWarning(name + ": tip speed is " + TipSpeed.ToString("0.0") + " units/s (limit about " + MaxTipSpeed
                             + "). With this length, keep Spin Speed under " + maxSpin.ToString("0") + ".", this);
        }

        EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying)
                Apply();
        };
    }

    // A circle showing how far the beams reach
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.25f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, StartOffset + Length);
        Gizmos.DrawWireSphere(transform.position, StartOffset);
    }

    // ------------------------------------------------------------------
    // MENU
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Hazards/Rotating Beam", false, 41)]
    private static void CreateRotatingBeam(MenuCommand command)
    {
        bool ok = EditorUtility.DisplayDialog("Create Rotating Beam?",
            "This will create, in the scene:\n\n" +
            "- RotatingBeam: an empty parent that does not turn\n" +
            "- Base: a hexagon turret picture (no collider)\n" +
            "- Rotor: the script + a kinematic Rigidbody (this part turns)\n" +
            "- Beam_0, Beam_1, Beam_2: each a trigger box + Hazard + a beam picture. Only Beam_0 is on at first (Beam Count 1).\n\n" +
            "It uses your existing materials M_Shape_Danger and M_Level_Shape (nothing new is created).\n" +
            "It does not change anything that exists.", "Create", "Cancel");

        if (!ok) return;

        GameObject root = new GameObject("RotatingBeam");
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create Rotating Beam");

        Material danger = ElementoMaterials.Find("M_Shape_Danger", "Elemento/NeonShape");
        Material metal = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");

        // the turret base does not turn: a hexagon disc facing the camera
        MakeShape("Base", root.transform, new Vector3(0f, 0f, -0.15f), new Vector3(90f, 0f, 0f), 6, 0.6f, 0.3f, 0f, metal);

        GameObject rotor = new GameObject("Rotor");
        rotor.transform.SetParent(root.transform, false);
        RotatingBeam turret = rotor.AddComponent<RotatingBeam>();   // adds the kinematic Rigidbody too

        for (int i = 0; i < MaxBeams; i++)
        {
            GameObject beam = new GameObject("Beam_" + i);
            beam.transform.SetParent(rotor.transform, false);

            BoxCollider box = beam.AddComponent<BoxCollider>();
            box.isTrigger = true;
            beam.AddComponent<Hazard>();

            turret.Beams[i] = beam.transform;
            turret.BeamShapes[i] = MakeShape("Visual", beam.transform, Vector3.zero, new Vector3(0f, 0f, -90f), 4, 0.25f, turret.Length, 45f, danger);
        }

        turret.Apply();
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
