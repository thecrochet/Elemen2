using KinematicCharacterController;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A solid panel (a floor, a ceiling or a ledge) that is "charged" on a rhythm. Two modes share ONE script:
//
//   FLIP      = while the panel is ON, a ball STANDING on it has its gravity flipped (floor <-> ceiling).
//               With "Flip While On" ticked, landing on it at ANY time while it is lit flips you (jumping over the
//               switch moment is not enough). Untick it to flip only at the exact moment it lights up (old behaviour).
//               The ball is flipped at most ONCE per lit phase, so it can never ping-pong.
//   ELECTRIFY = while the panel is ON, a ball that STAYS on it dies. Jump, or flip gravity, to get off.
//
//   OFF  ->  WARN (the bands flash)  ->  ON (the bands stay lit; FLIP happens right at the start of ON)  ->  OFF ...
//
// SETUP: put it on a block that already has a solid Box Collider (a NeonBlock). The menu
// GameObject > Elemento > Water > Polarity Panel (Flip / Electric) builds a complete one.
// The panel works on BOTH faces: stand on its top, or hang under it with flipped gravity.
// The two bands (the pictures) are drawn on the front face, along the top and bottom edge.
//
// Flip needs something to land on: put a floor or a ceiling (or a KillPit) on the other side.
// A respawn always starts with normal gravity, so a flip is never kept after a death.
//
// FAIRNESS: it follows the LEVEL CLOCK like every other rhythm hazard, so every retry is identical.
// Use "Time Offset" to put two panels out of step.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class PolarityPanel : MonoBehaviour, IResettable
{
    public enum PanelMode
    {
        Flip,
        Electrify
    }

    public enum FlipTarget
    {
        Toggle,      // floor becomes ceiling, ceiling becomes floor
        ToCeiling,   // always sends the ball to the ceiling
        ToFloor      // always sends the ball to the floor
    }

    public PanelMode Mode = PanelMode.Flip;

    [Header("Flip mode only")]
    public FlipTarget Target = FlipTarget.Toggle;

    // ON: the panel flips a ball that lands on it at any moment while it is lit.
    // OFF: it only flips a ball that is already standing on it when it lights up.
    public bool FlipWhileOn = true;

    // Seconds the ball must stand on the lit panel before it is flipped (0 = instantly on landing).
    [Min(0f)] public float FlipDelay = 0f;

    [Header("Electrify mode only")]
    // Seconds the ball must stay on the panel (while it is ON) before it dies. A quick landing and jump is safe.
    public float KillDelay = 0.15f;

    [Header("Rhythm (seconds)")]
    // How long the panel stays lit (in Flip mode the flip happens at the START of this time)
    public float OnTime = 0.5f;

    // How long it is OFF, INCLUDING the warning at the end
    public float OffTime = 2.5f;

    // The last part of the OFF time: the bands flash
    public float WarnTime = 0.8f;

    // Shifts the rhythm (so two panels are not in step)
    public float TimeOffset = 0f;

    [Header("Look")]
    // Thickness of the two bands
    [Min(0.05f)] public float BandThickness = 0.12f;

    // The two band pictures (filled by the menu): top edge, bottom edge
    public NeonShapeMesh[] BandShapes = new NeonShapeMesh[2];

    // Material while OFF, and material while lit (any NeonShape material)
    public Material IdleMaterial;
    public Material ActiveMaterial;

    private enum Phase
    {
        Off,
        Warn,
        On
    }

    private Phase _phase = Phase.Off;
    private float _time;
    private float _committedTime;
    private float _period;
    private float _warn;
    private float _standTime;
    private bool _lit;
    private bool _flippedThisOn;
    private BoxCollider _surface;
    private KinematicCharacterMotor _motor;

    private void Start()
    {
        _surface = GetComponent<BoxCollider>();
        Apply();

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

    private void FixedUpdate()
    {
        // only runs while the level clock runs (or after the finish)
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        Refresh(false);

        if (_phase == Phase.On && Mode == PanelMode.Electrify)
            CheckElectric(Time.fixedDeltaTime);

        if (_phase == Phase.On && Mode == PanelMode.Flip)
            CheckFlip(Time.fixedDeltaTime);
    }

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
            Phase previous = _phase;
            _phase = phase;
            _standTime = 0f;

            // a new lit phase can flip the ball again (but never right at the start or after a respawn)
            _flippedThisOn = force && phase == Phase.On;

            // sounds: only when the phase really changes (not at the start or after a respawn)
            if (!force)
            {
                if (phase == Phase.Warn) Sfx.PlayAt(SfxType.PolarityWarn, transform.position);
                else if (phase == Phase.On) Sfx.PlayAt(SfxType.PolarityOn, transform.position);
            }
        }

        // the look: idle when OFF, flashing when WARN, lit when ON
        bool lit = phase == Phase.On;

        if (phase == Phase.Warn)
        {
            // with "Flashing effects" off in the options the blink is slow and gentle
            float period = GameSettings.Flashes ? 0.16f : 0.5f;
            lit = Mathf.Repeat(t, period) < period * 0.5f;
        }

        if (force || lit != _lit)
        {
            _lit = lit;
            SetLook(lit);
        }
    }

    private void SetLook(bool lit)
    {
        Material material = lit ? ActiveMaterial : IdleMaterial;

        if (material == null || BandShapes == null) return;

        for (int i = 0; i < BandShapes.Length; i++)
        {
            if (BandShapes[i] != null && BandShapes[i].TryGetComponent(out MeshRenderer renderer))
                renderer.sharedMaterial = material;
        }
    }

    // Is the ball standing on THIS panel right now?
    private bool BallOnPanel(out CC_ELEMENTO player)
    {
        player = null;

        RespawnManager respawn = RespawnManager.Instance;

        if (respawn == null || respawn.Player == null) return false;

        player = respawn.Player;

        if (player.CurrentState == CharacterState.Dead || player.CurrentState == CharacterState.Finished) return false;

        if (_motor == null)
            _motor = player.GetComponent<KinematicCharacterMotor>();

        if (_motor == null) return false;

        return _motor.GroundingStatus.IsStableOnGround && _motor.GroundingStatus.GroundCollider == _surface;
    }

    private void CheckFlip(float dt)
    {
        if (_flippedThisOn) return;

        if (!BallOnPanel(out CC_ELEMENTO player))
        {
            _standTime = 0f;

            // old behaviour: only the switch moment counts, so a ball that was not there is safe for this phase
            if (!FlipWhileOn)
                _flippedThisOn = true;

            return;
        }

        _standTime += dt;

        if (FlipWhileOn && _standTime < FlipDelay) return;

        _flippedThisOn = true;
        DoFlip(player);
    }

    private void DoFlip(CC_ELEMENTO player)
    {
        bool toCeiling;

        switch (Target)
        {
            case FlipTarget.ToCeiling: toCeiling = true; break;
            case FlipTarget.ToFloor: toCeiling = false; break;
            default: toCeiling = !player.IsGravityFlipped; break;
        }

        player.RequestGravity(toCeiling);
    }

    private void CheckElectric(float dt)
    {
        if (!BallOnPanel(out CC_ELEMENTO player))
        {
            _standTime = 0f;
            return;
        }

        _standTime += dt;

        if (_standTime < KillDelay) return;

        Sfx.PlayAt(SfxType.HazardHit, transform.position);

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.KillPlayer();
    }

    // Draws the two bands along the front face of the block (follows the size of the Box Collider)
    public void Apply()
    {
        BandThickness = Mathf.Max(0.05f, BandThickness);

        if (BandShapes == null || !TryGetComponent(out BoxCollider box)) return;

        float length = Mathf.Max(1f, box.size.x - 0.3f);
        float inset = Mathf.Min(0.18f, box.size.y * 0.25f);
        float z = box.center.z - box.size.z * 0.5f - 0.03f;   // just in front of the face (the camera looks along +Z)
        float x = box.center.x - length * 0.5f;

        for (int i = 0; i < BandShapes.Length; i++)
        {
            NeonShapeMesh shape = BandShapes[i];
            if (shape == null) continue;

            float y = i == 0 ? box.center.y + box.size.y * 0.5f - inset
                             : box.center.y - box.size.y * 0.5f + inset;

            // a thin square column built along its local Y, turned -90 around Z so it lies along +X
            shape.Shape = NeonShapeMesh.ShapeType.Prism;
            shape.Sides = 4;
            shape.RotationOffset = 45f;
            shape.Radius = BandThickness * 0.7071f;
            shape.Height = length;
            shape.FitBoxCollider = false;
            shape.transform.localPosition = new Vector3(x, y, z);
            shape.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            shape.Build();
        }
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
        _standTime = 0f;
        _flippedThisOn = false;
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

    private void OnDrawGizmosSelected()
    {
        Handles.Label(transform.position + Vector3.up * 1f,
            Mode + ": on " + OnTime.ToString("0.0") + " s / off " + OffTime.ToString("0.0") + " s / warn " + WarnTime.ToString("0.0") + " s");
    }

    // ------------------------------------------------------------------
    // MENUS
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/Water/Polarity Panel (Flip)", false, 52)]
    private static void CreateFlip(MenuCommand command)
    {
        Build(command, PanelMode.Flip);
    }

    [MenuItem("GameObject/Elemento/Water/Polarity Panel (Electric)", false, 53)]
    private static void CreateElectric(MenuCommand command)
    {
        Build(command, PanelMode.Electrify);
    }

    private static void Build(MenuCommand command, PanelMode mode)
    {
        string what = mode == PanelMode.Flip
            ? "- FLIP mode: 0.5 s lit / 2.5 s off, 0.8 s warning. A ball standing on it when it lights up has its gravity flipped."
            : "- ELECTRIFY mode: 1.5 s lit / 2.0 s off, 0.7 s warning. A ball that stays on it while it is lit dies.";

        bool ok = EditorUtility.DisplayDialog("Create Polarity Panel (" + mode + ")?",
            "This will create, in the scene:\n\n" +
            "- PolarityPanel: a solid block 6 x 1 (NeonBlock) with the PolarityPanel script\n" + what + "\n" +
            "- Visual: the block picture\n" +
            "- BandTop and BandBottom: two thin neon bands on the front face (no collider)\n\n" +
            "It uses your existing materials (M_Level_Cyan, M_Level_Shape, M_Shape_Diamond, M_Shape_Danger). Nothing new is created.\n" +
            "It does not change anything that exists.", "Create", "Cancel");

        if (!ok) return;

        GameObject root = new GameObject(mode == PanelMode.Flip ? "PolarityPanel_Flip" : "PolarityPanel_Electric");
        GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(root, "Create Polarity Panel");

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(root.transform, false);

        MeshRenderer visualRenderer = visual.GetComponent<MeshRenderer>();
        visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        visualRenderer.receiveShadows = false;

        Material grid = ElementoMaterials.Find("M_Level_Cyan", "Elemento/NeonGrid");

        if (grid != null)
            visualRenderer.sharedMaterial = grid;

        NeonBlock block = root.AddComponent<NeonBlock>();   // adds the solid Box Collider
        block.Visual = visual.transform;
        block.Size = new Vector3Int(6, 1, 2);
        block.Anchor = NeonBlock.AnchorType.TopLeft;
        block.Apply();

        PolarityPanel panel = root.AddComponent<PolarityPanel>();
        panel.Mode = mode;

        if (mode == PanelMode.Flip)
        {
            panel.OnTime = 0.5f;
            panel.OffTime = 2.5f;
            panel.WarnTime = 0.8f;
            panel.IdleMaterial = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");
            panel.ActiveMaterial = ElementoMaterials.Find("M_Shape_Diamond", "Elemento/NeonShape");
        }
        else
        {
            panel.OnTime = 1.5f;
            panel.OffTime = 2f;
            panel.WarnTime = 0.7f;
            panel.IdleMaterial = ElementoMaterials.Find("M_Level_Shape", "Elemento/NeonShape");
            panel.ActiveMaterial = ElementoMaterials.Find("M_Shape_Danger", "Elemento/NeonShape");
        }

        panel.BandShapes = new NeonShapeMesh[2];
        panel.BandShapes[0] = MakeBand("BandTop", root.transform, panel.IdleMaterial);
        panel.BandShapes[1] = MakeBand("BandBottom", root.transform, panel.IdleMaterial);

        panel.Apply();
        Selection.activeGameObject = root;
    }

    private static NeonShapeMesh MakeBand(string name, Transform parent, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (material != null)
            renderer.sharedMaterial = material;

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();
        shape.FitBoxCollider = false;
        return shape;
    }
#endif
}