using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A laser between two electrodes that switches on and off on a rhythm. Touch the beam while it is ON and you die.
// The player must pass OVER or UNDER it (or wait for it to switch off).
//
//   OFF  ->  WARN (the beam flickers, still harmless)  ->  ON (deadly)  ->  OFF ...
//
// ELECTRODE WARNING (same idea as the Fire Jet): the two electrodes are dark while OFF, heat up and spit sparks
// during WARN, and glow at full power while ON. They swap 3 materials: ElectrodeOff / ElectrodeWarn / ElectrodeOn.
// Right-click the LaserBeam component > "Set Up Electrode Warning" makes and links them (it asks first).
// How long the warning lasts = "Warn Time". Empty materials = the electrodes never change.
//
// OPTIONS (optional, off by default so every placed laser stays the same):
//   - MOVE ALONG THE WALLS: the whole laser slides back and forth, sideways to the beam
//     (a horizontal beam goes up and down, a vertical beam goes left and right).
//   - WALL SPARKS: two particle systems where the electrodes scrape the walls. They emit only WHILE the laser
//     moves (Emission "Rate over Distance"), so a laser that stands still makes no particles at all.
//     Right-click the LaserBeam component > "Add Wall Sparks" builds them (it asks first).
//
// STRUCTURE (the menu GameObject > Elemento > Hazards > Laser Beam builds it):
//   LaserBeam        this script. Its position = the FACE of electrode A. The beam goes along the RED arrow (+X).
//    +- ElectrodeA   picture at the start (no collider)
//    +- ElectrodeB   picture at the end (no collider). Placed by the script at "Length".
//    +- Beam         the beam picture (NeonShapeMesh). Hidden while OFF, flickers while WARN.
//    +- KillZone     Box Collider [trigger] + Hazard. Only enabled while ON.
//    +- FX_WallSparks_A / FX_WallSparks_B   (optional) the sparks against each wall
//
// AIM: rotate the root around Z (0 = horizontal beam, 90 = vertical beam). Change Length, never the scale.
// Put one wall behind each electrode (the electrodes stick out 0.5 units beyond the beam ends).
//
// FAIRNESS: the rhythm AND the movement follow the LEVEL CLOCK like every other moving hazard,
// so every retry is identical. Use "Time Offset" / "Travel Offset" to put two lasers out of step.
[DisallowMultipleComponent]
public class LaserBeam : MonoBehaviour, IResettable
{
    [Header("Size (world units)")]
    [Tooltip("Free distance between the two electrodes.")]
    [Min(1f)] public float Length = 8f;

    [Tooltip("Thickness of the beam picture. The deadly part is a bit thinner (85 percent).")]
    [Min(0.1f)] public float Thickness = 0.35f;

    [Header("Rhythm (seconds)")]
    [Tooltip("How long the beam is ON (deadly).")]
    public float OnTime = 1.5f;

    [Tooltip("How long it is OFF, INCLUDING the warning at the end.")]
    public float OffTime = 1.5f;

    [Tooltip("The last part of the OFF time: the beam flickers to say it is about to switch on.")]
    public float WarnTime = 0.5f;

    [Tooltip("Shifts the rhythm (so two lasers are not in step).")]
    public float TimeOffset = 0f;

    [Tooltip("ON = the beam never switches off (always deadly). Useful for a moving laser you must dodge.")]
    public bool AlwaysOn = false;

    [Header("Electrode warning (optional)")]
    [Tooltip("Electrodes while the beam is OFF: dark. Empty = no change. Right-click the component > Set Up Electrode Warning fills the three.")]
    public Material ElectrodeOff;

    [Tooltip("Electrodes during the warning (Warn Time): they heat up and pulse, still harmless.")]
    public Material ElectrodeWarn;

    [Tooltip("Electrodes while the beam is ON (deadly).")]
    public Material ElectrodeOn;

    [Tooltip("Sparks per second at EACH electrode during the warning. They use Sparks A and Sparks B below. 0 = no warning sparks.")]
    [Range(0, 60)] public int WarnSparks = 24;

    [Header("Move along the walls (optional)")]
    [Tooltip("ON = the whole laser slides back and forth, sideways to the beam (horizontal beam: up and down).")]
    public bool MoveAlongWalls = false;

    [Tooltip("How far it travels from its placed position, sideways to the beam (green arrow). Negative = the other way.")]
    public float TravelDistance = 4f;

    [Tooltip("Seconds to go from one end to the other.")]
    [Min(0.1f)] public float TravelTime = 2f;

    [Tooltip("Seconds it waits at each end before coming back.")]
    [Min(0f)] public float PauseTime = 0.5f;

    [Tooltip("Shifts the movement (so two lasers do not move together). In seconds.")]
    public float TravelOffset = 0f;

    [Tooltip("ON = slows down softly at each end. OFF = constant speed with a hard turn.")]
    public bool EaseEnds = true;

    [Header("Wall sparks (optional)")]
    [Tooltip("Sparks at the wall behind electrode A. Right-click the component > Add Wall Sparks to build them.")]
    public ParticleSystem SparksA;

    [Tooltip("Sparks at the wall behind electrode B.")]
    public ParticleSystem SparksB;

    [Tooltip("ON = sparks only while the beam is ON or warning. OFF = sparks whenever the laser moves.")]
    public bool SparksOnlyWhenActive = false;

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
    private Renderer _electrodeRendererA;
    private Renderer _electrodeRendererB;
    private float _sparksOwed;            // adds up until it is worth one whole spark

    private Vector3 _baseLocalPosition;   // where it was placed (the start of the travel)
    private bool _sparksEmitting = true;
    private bool _restartSparks;          // after a respawn jump, the sparks restart one frame later

    private void Start()
    {
        Apply();

        if (BeamShape != null)
            _beamRenderer = BeamShape.GetComponent<Renderer>();

        if (ElectrodeA != null)
            _electrodeRendererA = ElectrodeA.GetComponent<Renderer>();

        if (ElectrodeB != null)
            _electrodeRendererB = ElectrodeB.GetComponent<Renderer>();

        _warn = Mathf.Clamp(WarnTime, 0f, OffTime);
        _period = Mathf.Max(OnTime + OffTime, 0.1f);
        _baseLocalPosition = transform.localPosition;

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        ApplyTravel(_time);
        Refresh(true);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private bool ClockRuns()
    {
        // only runs while the level clock runs (or after the finish), or always when there is no LevelManager
        LevelManager level = LevelManager.Instance;
        return level == null || level.IsClockRunning || level.IsFinished;
    }

    // Colliders change in the physics step: here the position is the EXACT one for this time
    private void FixedUpdate()
    {
        bool running = ClockRuns();

        if (running)
            _time += Time.fixedDeltaTime;

        ApplyTravel(_time);
        Refresh(false);

        if (running && _phase == Phase.Warn)
            EmitWarnSparks();
    }

    // A few sparks at both electrodes, only during the warning (nothing is emitted the rest of the time)
    private void EmitWarnSparks()
    {
        _sparksOwed += WarnSparks * Time.fixedDeltaTime;
        int count = (int)_sparksOwed;
        if (count == 0) return;

        _sparksOwed -= count;
        if (SparksA != null) SparksA.Emit(count);
        if (SparksB != null) SparksB.Emit(count);
    }

    // Between two physics steps the picture moves on smoothly (no stutter on fast screens).
    // The next FixedUpdate puts the exact position back before the physics runs.
    private void Update()
    {
        if (MoveAlongWalls && ClockRuns())
        {
            float ahead = Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
            ApplyTravel(_time + ahead);
        }

        if (_restartSparks)
        {
            _restartSparks = false;
            if (SparksA != null) SparksA.Play(true);
            if (SparksB != null) SparksB.Play(true);
        }
    }

    // 0 = at the placed position, 1 = at the other end
    private float TravelAmount(float time)
    {
        float pause = Mathf.Max(0f, PauseTime);
        float move = Mathf.Max(0.1f, TravelTime);
        float cycle = 2f * (pause + move);
        float t = Mathf.Repeat(time + TravelOffset, cycle);

        float k;
        if (t < pause) k = 0f;                                  // waits at the start
        else if (t < pause + move) k = (t - pause) / move;      // goes
        else if (t < 2f * pause + move) k = 1f;                 // waits at the end
        else k = 1f - (t - 2f * pause - move) / move;           // comes back

        return EaseEnds ? Mathf.SmoothStep(0f, 1f, k) : k;
    }

    private void ApplyTravel(float time)
    {
        if (!MoveAlongWalls) return;

        // sideways to the beam = the laser's own green arrow, written in the parent's space
        Vector3 side = transform.localRotation * Vector3.up;
        transform.localPosition = _baseLocalPosition + side * (TravelDistance * TravelAmount(time));
    }

    // Where we are in the cycle. "t" is the time inside the cycle.
    private Phase Evaluate(out float t)
    {
        t = Mathf.Repeat(_time + TimeOffset, _period);

        if (AlwaysOn) return Phase.On;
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

            // sounds: only when the phase really changes (not at the start or after a respawn), from the middle of the beam
            if (!force)
            {
                Vector3 middle = transform.TransformPoint(new Vector3(Length * 0.5f, 0f, 0f));
                if (phase == Phase.Warn) Sfx.PlayAt(SfxType.LaserWarn, middle);
                else if (phase == Phase.On) Sfx.PlayAt(SfxType.LaserOn, middle);
            }

            if (KillZone != null)
                KillZone.enabled = phase == Phase.On;

            SetElectrodes(phase == Phase.On ? ElectrodeOn : phase == Phase.Warn ? ElectrodeWarn : ElectrodeOff);
        }

        // the picture: hidden when OFF, steady when ON, blinking when WARN
        bool visible = phase == Phase.On;

        if (phase == Phase.Warn)
        {
            // with "Flashing effects" off in the options the blink is slow and gentle
            float period = GameSettings.Flashes ? 0.14f : 0.5f;
            visible = Mathf.Repeat(t, period) < period * 0.5f;
        }

        if (_beamRenderer != null && (force || visible != _beamVisible))
        {
            _beamVisible = visible;
            _beamRenderer.enabled = visible;
        }

        // the sparks (they only emit while moving anyway, see Rate over Distance)
        bool emit = !SparksOnlyWhenActive || phase != Phase.Off;
        if (force || emit != _sparksEmitting)
        {
            _sparksEmitting = emit;
            SetSparks(SparksA, emit);
            SetSparks(SparksB, emit);
        }
    }

    // Swapping a shared material costs nothing per frame (same method as the Fire Jet)
    private void SetElectrodes(Material material)
    {
        if (material == null) return;
        if (_electrodeRendererA != null) _electrodeRendererA.sharedMaterial = material;
        if (_electrodeRendererB != null) _electrodeRendererB.sharedMaterial = material;
    }

    private static void SetSparks(ParticleSystem sparks, bool on)
    {
        if (sparks == null) return;
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.enabled = on;
    }

    // Puts the beam, the kill zone, the second electrode and the sparks at the right size and place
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

        // the sparks sit where the electrodes touch the walls, and spray away from the wall
        if (SparksA != null)
        {
            SparksA.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
            SparksA.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        if (SparksB != null)
        {
            SparksB.transform.localPosition = new Vector3(Length + 0.5f, 0f, 0f);
            SparksB.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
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
        // the laser jumps back: clear the sparks so the jump does not draw a line of sparks
        if (SparksA != null) SparksA.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (SparksB != null) SparksB.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _restartSparks = SparksA != null || SparksB != null;

        _time = _committedTime;
        ApplyTravel(_time);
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

    // The deadly area, even while the beam is OFF
    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.25f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(Length * 0.5f, 0f, 0f), new Vector3(Length, Thickness * 0.85f, 1.5f));
    }

    // The timing, and the travel path (where the beam will be at the other end)
    private void OnDrawGizmosSelected()
    {
        Handles.Label(transform.position + transform.up * 0.8f,
            "on " + OnTime.ToString("0.0") + " s / off " + OffTime.ToString("0.0") + " s / warn " + WarnTime.ToString("0.0") + " s");

        if (!MoveAlongWalls) return;

        // in Play mode the path starts at the placed position, in Edit mode at the current one
        Vector3 startWorld = Application.isPlaying && transform.parent != null
            ? transform.parent.TransformPoint(_baseLocalPosition)
            : (Application.isPlaying ? _baseLocalPosition : transform.position);
        Vector3 travel = transform.up * TravelDistance * (transform.parent != null ? transform.parent.lossyScale.y : 1f);
        Vector3 beam = transform.right * Length;

        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
        Gizmos.DrawLine(startWorld, startWorld + travel);
        Gizmos.DrawLine(startWorld + beam, startWorld + beam + travel);
        Gizmos.DrawLine(startWorld + travel, startWorld + beam + travel);
        Handles.Label(startWorld + travel + transform.up * 0.5f,
            "travel " + TravelDistance.ToString("0.0") + " u in " + TravelTime.ToString("0.0") + " s, pause " + PauseTime.ToString("0.0") + " s");
    }

    // ------------------------------------------------------------------
    // ELECTRODE WARNING BUILDER (right-click the component title)
    // ------------------------------------------------------------------
    [ContextMenu("Set Up Electrode Warning")]
    private void SetUpElectrodeWarning()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Electrode Warning", "Stop Play mode first.", "OK");
            return;
        }

        // a laser placed in a level (or a variant) comes from the main prefab: that one is changed, so every laser gets it
        LaserBeam source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(this);
        string path = AssetDatabase.GetAssetPath(source != null ? source : this);
        bool isPrefab = !string.IsNullOrEmpty(path);

        bool ok = EditorUtility.DisplayDialog("Set Up Electrode Warning?",
            "This will create, if missing, in " + ElementoMaterials.Folder + ":\n\n" +
            "- M_Laser_ElectrodeOff: dark violet (beam off)\n" +
            "- M_Laser_ElectrodeWarn: pulsing amber (about to fire)\n" +
            "- M_Laser_ElectrodeOn: full magenta (deadly)\n\n" +
            "Then it links them, and puts the dark one on both electrodes, in:\n" +
            (isPrefab ? path + "\n(all your placed lasers and variants follow)" : "this laser only (" + name + ")") + "\n\n" +
            "Materials that already exist are kept as they are. Rhythm, size and colliders are not touched." +
            (isPrefab ? "\nA prefab file cannot be undone with Ctrl+Z: commit in Git first." : ""),
            "Do it", "Cancel");

        if (!ok) return;

        Material off = MakeElectrodeMaterial("M_Laser_ElectrodeOff", new Color(0.45f, 0.1f, 0.6f), new Color(0.02f, 0.005f, 0.03f), 0f, 0f);
        Material warn = MakeElectrodeMaterial("M_Laser_ElectrodeWarn", new Color(3f, 1.5f, 0.15f), new Color(1.3f, 0.5f, 0.03f), 0.5f, 16f);
        Material on = MakeElectrodeMaterial("M_Laser_ElectrodeOn", new Color(3.4f, 0.2f, 2.7f), new Color(1.7f, 0.1f, 1.3f), 0.1f, 18f);

        if (off == null || warn == null || on == null)
        {
            EditorUtility.DisplayDialog("Electrode Warning", "A material could not be made (see the Console). No laser was changed.", "OK");
            return;
        }

        if (isPrefab)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);

            try
            {
                LinkElectrodes(root.GetComponent<LaserBeam>(), off, warn, on);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        else
        {
            Undo.RecordObject(this, "Set Up Electrode Warning");
            LinkElectrodes(this, off, warn, on);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Electrode Warning", "Done: " + (isPrefab ? path : name) + "\n\nPress Play to see it.", "OK");
    }

    private static void LinkElectrodes(LaserBeam laser, Material off, Material warn, Material on)
    {
        laser.ElectrodeOff = off;
        laser.ElectrodeWarn = warn;
        laser.ElectrodeOn = on;
        PaintElectrode(laser.ElectrodeA, off);
        PaintElectrode(laser.ElectrodeB, off);
        EditorUtility.SetDirty(laser);
    }

    private static void PaintElectrode(Transform electrode, Material material)
    {
        if (electrode == null || !electrode.TryGetComponent(out Renderer renderer)) return;
        Undo.RecordObject(renderer, "Set Up Electrode Warning");
        renderer.sharedMaterial = material;
        EditorUtility.SetDirty(renderer);
    }

    private static Material MakeElectrodeMaterial(string name, Color edge, Color fill, float pulseAmount, float pulseSpeed)
    {
        Material existing = FindMaterial(name);
        if (existing != null) return existing;

        Shader shader = Shader.Find("Elemento/NeonShape");

        if (shader == null || !AssetDatabase.IsValidFolder(ElementoMaterials.Folder))
        {
            Debug.LogWarning("Electrode Warning: could not make " + name + " (check the shader Elemento/NeonShape and the folder " + ElementoMaterials.Folder + ").");
            return null;
        }

        Material m = new Material(shader);
        m.SetColor("_EdgeColor", edge);
        m.SetColor("_FillColor", fill);
        m.SetFloat("_FillAlpha", 0.6f);
        m.SetFloat("_EdgeWidth", 0.025f);
        m.SetFloat("_CoreWhite", 0.3f);
        m.SetFloat("_GlowWidth", 0.16f);
        m.SetFloat("_GlowStrength", 0.68f);
        m.SetFloat("_BackDim", 0.18f);
        m.SetFloat("_PulseAmount", pulseAmount);
        m.SetFloat("_PulseSpeed", pulseSpeed);
        AssetDatabase.CreateAsset(m, ElementoMaterials.Folder + "/" + name + ".mat");
        return m;
    }

    // ------------------------------------------------------------------
    // WALL SPARKS BUILDER (right-click the component title)
    // ------------------------------------------------------------------
    [ContextMenu("Add Wall Sparks")]
    private void AddWallSparks()
    {
        if (SparksA != null && SparksB != null)
        {
            EditorUtility.DisplayDialog("Wall Sparks", "This laser already has both spark systems. Nothing was changed.", "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Add Wall Sparks?",
            "This will create, under this laser:\n\n" +
            "- FX_WallSparks_A: sparks at the wall behind electrode A\n" +
            "- FX_WallSparks_B: sparks at the wall behind electrode B\n\n" +
            "They emit ONLY while the laser moves (Rate over Distance), so a still laser makes no particles.\n" +
            "They use your existing particle material P_Streak (nothing new is created).\n" +
            "Nothing else is changed. Works on a scene instance (it becomes a scene override, never applied to the prefab).",
            "Create", "Cancel");

        if (!ok) return;

        Material streak = FindMaterial("P_Streak");
        if (streak == null)
            Debug.LogWarning("Add Wall Sparks: P_Streak was not found, the sparks have no material. Drag one into their renderer.", this);

        if (SparksA == null) SparksA = MakeSparks("FX_WallSparks_A", streak);
        if (SparksB == null) SparksB = MakeSparks("FX_WallSparks_B", streak);

        Apply();
        EditorUtility.SetDirty(this);
    }

    private ParticleSystem MakeSparks(string name, Material material)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Add Wall Sparks");
        go.transform.SetParent(transform, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = true;                       // must play to emit by distance; still = nothing emitted
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.95f), Color.white);
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // needed for Rate over Distance
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 8f;               // sparks per unit travelled

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.1f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(g);

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 1.5f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (material != null) renderer.sharedMaterial = material;

        return ps;
    }

    private static Material FindMaterial(string exactName)
    {
        string[] guids = AssetDatabase.FindAssets(exactName + " t:Material");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && m.name == exactName) return m;
        }
        return null;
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
            "Movement and wall sparks are off: turn them on in the Inspector.\n" +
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