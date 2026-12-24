using UnityEngine;

// A flame that switches on and off on a rhythm (a world 1 hazard that trains timing).
//
//   OFF  ->  WARN (a few sparks, the player sees it is about to light)  ->  ON (the flame kills)  ->  OFF ...
//
// STRUCTURE (the menu GameObject > Elemento > Hazards > Fire Jet builds it):
//   FireJet          this script + a solid Box Collider (inside the block, just under the floor: the ball rolls over it)
//    +- Nozzle       the housing, 1 wide x 0.5 tall, sunk into the block (its top is level with the floor). Picture only.
//    +- Vent         the front of the jet: the funnel and the 4 vents that heat up. Picture only.
//    +- KillZone     Box Collider [trigger] + Hazard (only enabled while the flame is ON)
//    +- Flame        Particle System (Looping ON, Play On Awake OFF): plays only while the flame is ON
//    +- WarnEffect   Particle System (Looping ON, Play On Awake OFF): plays only during the warning
//
// HEIGHT: how long the flame is (in units, measured from the top of the nozzle). Change it in the
// Inspector: the kill zone follows right away (also in edit mode, select the jet to see the orange box),
// and when you press Play the flame follows: faster particles, more of them, and a narrower cone, so a long
// flame is as full and as wide as a short one. 3 = the original jet.
// ALWAYS stretch with this field. Never scale the object or edit the KillZone box: the flame cannot see that.
// The Visual Level Sketcher and the Level Table Builder already write "Height=..." into this field.
//
// FAIRNESS: it follows the LEVEL CLOCK like every other moving hazard:
//   - it only runs while the level clock runs
//   - after a death it goes back to where it was at your last checkpoint
// So every retry shows exactly the same timing. Use "Time Offset" to put two jets out of step.
[DisallowMultipleComponent]
public class FireJet : MonoBehaviour, IResettable
{
    [Header("Rhythm (seconds)")]
    // How long the flame burns (it kills during this time)
    public float OnTime = 1.2f;

    // How long it is off, INCLUDING the warning at the end
    public float OffTime = 1.6f;

    // The last part of the off time: sparks show the flame is about to light
    public float WarnTime = 0.4f;

    // Shifts the rhythm (so a row of jets is not in step)
    public float TimeOffset = 0f;

    [Header("Flame length (units)")]
    // How long the flame is, from the top of the nozzle. 3 = the original jet.
    [Tooltip("Length of the flame in units, from the top of the nozzle. 3 = the original jet. The kill zone and the particles follow.")]
    [Min(0.5f)] public float Height = 3f;

    // How much of the flame kills (the tip is soft, so it is a bit forgiving). 0.87 = the original jet.
    [Tooltip("Part of the flame that kills, from the nozzle. 0.87 = the original jet (the soft tip does not kill).")]
    [Range(0.5f, 1f)] public float KillCoverage = 0.87f;

    // Fine tuning if the particles look a bit too short or too long for the kill zone. 1 = no change.
    [Tooltip("Fine tuning of the particle length only (not the kill zone). 1 = no change. Raise it if the flame looks shorter than the orange gizmo box.")]
    [Range(0.5f, 1.5f)] public float FlameVisualMatch = 1f;

    // On = the flame is already at full length the moment it starts to kill (no invisible danger at the tip)
    [Tooltip("On = the flame appears at full length at the exact moment the kill zone turns on. Off = it grows out of the nozzle, but the tip kills before the fire gets there.")]
    public bool FullLengthAtOnce = true;

    // Where the flame and the kill zone start, in the jet's own space.
    // 0 = floor level, for the jet built into a block. 0.5 = the old jet that sits on top of the floor.
    [Tooltip("Where the flame starts. 0 = floor level (jet built into the block). 0.5 = the old jet that sat on top of the floor.")]
    public float FlameStart = 0.5f;

    // The flame particles were made for this length
    private const float OriginalHeight = 3f;

    [Header("Parts")]
    // The trigger that kills (it carries the Hazard script). It is switched on and off.
    public Collider KillZone;

    // Looping flame particles, played while ON
    public ParticleSystem Flame;

    // Looping sparks, played during the warning
    public ParticleSystem WarnEffect;

    [Header("Exhaust look (optional)")]
    // The parts of the exhaust that heat up. They swap between the 3 materials below, in step with the flame.
    [Tooltip("The parts that heat up (the Vent). Empty = nothing changes color.")]
    public Renderer[] HeatParts;

    // Cold: the flame is off
    public Material HeatOff;

    // Heating up: during the warning (Warn Time)
    public Material HeatWarn;

    // Burning: the flame kills
    public Material HeatOn;

    private enum Phase
    {
        Off,
        Warn,
        On
    }

    private Phase _phase = Phase.Off;
    private float _time;            // the jet's own clock
    private float _committedTime;   // the "save": the clock at the last checkpoint
    private float _period;
    private float _warn;

    // the particle values as they were made (the length is set from these, so it never adds up)
    private ParticleSystem[] _flameSystems;
    private ParticleSystem.MinMaxCurve[] _baseSpeeds;
    private ParticleSystem.MinMaxCurve[] _baseRates;
    private int[] _baseMax;
    private float[] _baseAngles;
    private float _flameLife;       // the longest life of a flame particle (used to start with a full flame)

    private void Awake()
    {
        if (Flame != null)
        {
            _flameSystems = Flame.GetComponentsInChildren<ParticleSystem>(true);
            int count = _flameSystems.Length;
            _baseSpeeds = new ParticleSystem.MinMaxCurve[count];
            _baseRates = new ParticleSystem.MinMaxCurve[count];
            _baseMax = new int[count];
            _baseAngles = new float[count];

            for (int i = 0; i < count; i++)
            {
                ParticleSystem.MainModule main = _flameSystems[i].main;
                _baseSpeeds[i] = main.startSpeed;
                _baseRates[i] = _flameSystems[i].emission.rateOverTime;
                _baseMax[i] = main.maxParticles;
                _baseAngles[i] = _flameSystems[i].shape.angle;
                _flameLife = Mathf.Max(_flameLife, main.startLifetime.constantMax);
            }
        }

        ApplyHeight();
    }

    private void Start()
    {
        _warn = Mathf.Clamp(WarnTime, 0f, OffTime);
        _period = Mathf.Max(OnTime + OffTime, 0.1f);

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Apply(Evaluate(), true);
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

        Apply(Evaluate(), false);
    }

    // ------------------------------------------------------------------
    // FLAME LENGTH
    // ------------------------------------------------------------------
    // Sets the kill zone (always) and the flame particles (only while playing).
    private void ApplyHeight()
    {
        ApplyKillZoneSize();

        if (!Application.isPlaying || _flameSystems == null) return;

        // the particles live the same time, so going faster = going further
        float scale = Height / OriginalHeight * FlameVisualMatch;

        // a longer flame needs more particles (or it has holes) and a narrower cone (or it gets wider than the kill zone)
        float longer = Mathf.Max(scale, 1f);

        for (int i = 0; i < _flameSystems.Length; i++)
        {
            if (_flameSystems[i] == null) continue;

            ParticleSystem.MainModule main = _flameSystems[i].main;
            main.startSpeed = Scaled(_baseSpeeds[i], scale);
            main.maxParticles = Mathf.CeilToInt(_baseMax[i] * longer);

            ParticleSystem.EmissionModule emission = _flameSystems[i].emission;
            emission.rateOverTime = Scaled(_baseRates[i], longer);

            ParticleSystem.ShapeModule shape = _flameSystems[i].shape;
            shape.angle = Mathf.Atan(Mathf.Tan(_baseAngles[i] * Mathf.Deg2Rad) / longer) * Mathf.Rad2Deg;
        }
    }

    // Multiplies the slowest AND the fastest value (Unity's own "multiplier" only touches the fastest one)
    private static ParticleSystem.MinMaxCurve Scaled(ParticleSystem.MinMaxCurve value, float scale)
    {
        value.constantMin *= scale;
        value.constantMax *= scale;
        value.curveMultiplier *= scale;
        return value;
    }

    // The kill zone goes from the top of the nozzle up to (Height x KillCoverage)
    private void ApplyKillZoneSize()
    {
        BoxCollider box = KillZone as BoxCollider;
        if (box == null) return;

        float length = Height * KillCoverage;

        // the wanted center, in the jet's own space, then moved into the kill zone's own space
        Vector3 centerInJet = new Vector3(0f, FlameStart + length * 0.5f, 0f);
        Vector3 centerInKillZone = box.transform.InverseTransformPoint(transform.TransformPoint(centerInJet));

        // keep the width and depth, only change the length
        float scaleY = Mathf.Max(Mathf.Abs(box.transform.lossyScale.y / Mathf.Max(transform.lossyScale.y, 0.0001f)), 0.0001f);
        Vector3 size = box.size;
        size.y = length / scaleY;

        box.center = centerInKillZone;
        box.size = size;
    }

    // ------------------------------------------------------------------
    // RHYTHM
    // ------------------------------------------------------------------
    private Phase Evaluate()
    {
        float t = Mathf.Repeat(_time + TimeOffset, _period);

        if (t < OffTime - _warn) return Phase.Off;
        if (t < OffTime) return Phase.Warn;
        return Phase.On;
    }

    private void Apply(Phase phase, bool force)
    {
        if (!force && phase == _phase) return;

        _phase = phase;

        // sounds: only when the phase really changes (not at the start or after a respawn)
        if (!force)
        {
            if (phase == Phase.Warn) Sfx.PlayAt(SfxType.FireJetWarn, transform.position);
            else if (phase == Phase.On) Sfx.PlayAt(SfxType.FireJetOn, transform.position);
        }

        if (KillZone != null)
            KillZone.enabled = phase == Phase.On;

        // start with a flame that is already full length: what you see is what kills
        if (phase == Phase.On && FullLengthAtOnce && Flame != null && !Flame.isEmitting)
            Flame.Simulate(_flameLife, true, true);

        SetPlaying(Flame, phase == Phase.On);
        SetPlaying(WarnEffect, phase == Phase.Warn);
        SetHeat(phase == Phase.On ? HeatOn : phase == Phase.Warn ? HeatWarn : HeatOff);
    }

    // Swapping a shared material costs nothing per frame and keeps many jets cheap to draw
    private void SetHeat(Material material)
    {
        if (material == null || HeatParts == null) return;

        for (int i = 0; i < HeatParts.Length; i++)
        {
            if (HeatParts[i] != null)
                HeatParts[i].sharedMaterial = material;
        }
    }

    private static void SetPlaying(ParticleSystem system, bool play)
    {
        if (system == null) return;

        if (play)
        {
            if (!system.isEmitting || !system.isPlaying)
                system.Play(true);
        }
        else if (system.isEmitting)
        {
            // the particles already in the air finish by themselves
            system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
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

        // nothing flies on after a death
        if (Flame != null)
            Flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (WarnEffect != null)
            WarnEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Apply(Evaluate(), true);
    }

#if UNITY_EDITOR
    // Changing Height in the Inspector moves the kill zone right away (also while playing: the flame follows too)
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;

            if (Application.isPlaying)
            {
                ApplyHeight();
            }
            else if (KillZone is BoxCollider box)
            {
                UnityEditor.Undo.RecordObject(box, "Fire Jet Height");
                ApplyKillZoneSize();
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            }
        };
    }

    // Scene view (select the jet): the kill zone (even while it is switched off), the flame length and the timing
    private void OnDrawGizmosSelected()
    {
        if (KillZone != null)
        {
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = KillZone.transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.9f);

            if (KillZone is BoxCollider box)
                Gizmos.DrawWireCube(box.center, box.size);
            else if (KillZone is SphereCollider sphere)
                Gizmos.DrawWireSphere(sphere.center, sphere.radius);

            Gizmos.matrix = old;
        }

        // the full flame length (the soft tip included), as a thin line
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        Vector3 start = transform.TransformPoint(new Vector3(0f, FlameStart, 0f));
        Vector3 end = transform.TransformPoint(new Vector3(0f, FlameStart + Height, 0f));
        Gizmos.DrawLine(start, end);

        UnityEditor.Handles.Label(end + transform.up * 0.3f,
            "length " + Height.ToString("0.#") + " / on " + OnTime.ToString("0.0") + " s / off " + OffTime.ToString("0.0") + " s / warn " + WarnTime.ToString("0.0") + " s");
    }
#endif
}