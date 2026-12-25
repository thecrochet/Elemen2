using System;
using Unity.Cinemachine;
using UnityEngine;

// HubUnlockShot: the camera shot of ONE world, the first time it opens (HubUnlockDirector plays it). Controls are locked,
// it cannot be skipped, it plays once per save. Everything is in the Inspector:
//   - Beats  : the name and the length of each part of the shot. Change a length and the camera points move with it.
//   - Keys   : the camera points (empty objects: position + rotation), each with its field of view, its beat and its place in that beat.
//              The camera follows a smooth curve through them (no stop at a point), starts on the gameplay view, ends on it.
//   - Cable  : (optional) a pulse runs along the cable of the pad touched LAST, the camera flies behind it. One route per pad.
//   - Build  : (optional) the HubBridgeBuild started at the start of its beat; the world is revealed when its wiring reaches the portal.
//   - Early  : (optional) the shot starts at the hit on a HubLandslide, before its lock opens (the whole pile must fall first).
//   - Wave   : (optional) a HubRockWave started at the start of its beat.
//   - Block  : (optional, per route) for a lock opened by blocks (the Air pins): the route of the block broken LAST. It bursts again at
//              the Zap beat, its trace stays dark until the pulse runs along it.
//   - Hatch  : (optional) a HubDropHatch dropped at the start of its beat.
//   - Glow   : (optional) a soft light that swells and fades on something the camera shows (Core: the CPU cube).
// Select this object to see the path of each route and the view of each point in the Scene window.
// Context menu "Check Camera Path": lists every collider the camera would go through.
// No allocation per frame: the arrays are made at Start.
[DisallowMultipleComponent]
public class HubUnlockShot : MonoBehaviour
{
    [Serializable]
    public struct Beat
    {
        public string Name;
        [Tooltip("Seconds.")]
        [Min(0.05f)] public float Seconds;
    }

    [Serializable]
    public struct CameraKey
    {
        [Tooltip("An empty object: where the camera is and where it looks (its blue Z axis).")]
        public Transform Point;
        [Range(10f, 100f)] public float FieldOfView;
        [Tooltip("The beat it belongs to (0 = the first one).")]
        [Min(0)] public int Beat;
        [Tooltip("When, inside that beat: 0 = its start, 1 = its end.")]
        [Range(0f, 1f)] public float Along;
        [Tooltip("Only a place to go through: the view does not stop on the direction of this point, it goes on turning between the points around it.")]
        public bool PlaceOnly;
    }

    [Serializable]
    public struct CableRoute
    {
        [Tooltip("The pad (its HubContact). The route of the pad touched LAST is played.")]
        public HubContact Contact;
        [Tooltip("Its HubConductor (its cable, its small arc, its sparks).")]
        public HubConductor Conductor;
        [Tooltip("The camera point of the Zap beat for this pad (an empty object looking at the pad).")]
        public Transform ZapPoint;
        [Range(10f, 100f)] public float ZapFieldOfView;
        [Tooltip("A lock opened by blocks (no pad): the block of this route, and its trace. Empty with a pad.")]
        public DestructibleObject Block;
        [Tooltip("The trace of this block (with a pad: its Conductor's cable is used).")]
        public HubCable Trace;

        public HubCable Cable => Conductor != null ? Conductor.Cable : Trace;
    }

    [Header("What")]
    public HubLock Lock;
    public WorldData World;
    [Tooltip("The middle of the world: the burst of light goes there when it is revealed.")]
    public Transform Focus;

    [Header("Beats")]
    public Beat[] Beats =
    {
        new Beat { Name = "Zap", Seconds = 0.6f },
        new Beat { Name = "Cable", Seconds = 2.2f },
        new Beat { Name = "Bridge", Seconds = 2.6f },
        new Beat { Name = "World", Seconds = 2.4f },
        new Beat { Name = "Back", Seconds = 1.2f },
    };

    [Header("Camera points")]
    public CameraKey[] Keys;
    [Tooltip("The camera never turns faster than this (degrees per second): for a shot that can start with the player's camera looking anywhere. " +
             "It only goes above it to be back on the gameplay view in time. The horizon stays level. 0 = no limit.")]
    [Min(0f)] public float MaxTurnSpeed = 0f;

    [Header("Zap (the pad just touched)")]
    [Tooltip("The beat of the zap (-1 = none). Its last camera point is the route's Zap Point.")]
    public int ZapBeat = 0;
    [Min(0)] public int ZapArcs = 3;
    [Min(0)] public int ZapSparks = 24;
    [Range(0f, 2f)] public float ZapLight = 0.9f;
    [Min(1f)] public float ZapLightRadius = 9f;
    public SfxType ZapSound = SfxType.ChargeGain;
    [Tooltip("The camera is at the route's Zap Point this long after the end of the Zap beat (for a softer start). 0 = at its end.")]
    [Min(0f)] public float ZapPointLate = 0f;

    [Header("Cable (the pulse runs to the gap)")]
    [Tooltip("The beat of the pulse (-1 = none).")]
    public int CableBeat = 1;
    public CableRoute[] Routes;
    [Tooltip("The bright pulse (a HubArc of its own).")]
    public HubArc Pulse;
    [Tooltip("Length of the pulse (units).")]
    [Min(0.2f)] public float PulseLength = 2.5f;
    [Tooltip("The camera flies behind the pulse. Off = only the camera points move it.")]
    public bool ChaseCable = true;
    [Tooltip("How far behind the pulse the camera flies (units along the cable).")]
    [Min(0f)] public float ChaseDistance = 7f;
    [Tooltip("How high above the cable the camera flies.")]
    [Min(0f)] public float ChaseHeight = 3f;
    [Tooltip("How far ahead of the pulse the camera looks.")]
    [Min(0f)] public float LookAhead = 6f;
    [Range(10f, 100f)] public float ChaseFieldOfView = 55f;
    [Tooltip("Camera points made along the cable (more = closer to the cable's curve).")]
    [Range(2, 24)] public int ChaseSamples = 12;
    [Range(0f, 2f)] public float PulseLight = 0.9f;
    [Min(1f)] public float PulseLightRadius = 8f;
    public SfxType PulseSound = SfxType.CableEnter;

    [Header("Bridge")]
    [Tooltip("The beat of the build (-1 = none). The last segment locks at the end of this beat.")]
    public int BuildBeat = 2;
    public HubBridgeBuild Build;

    [Header("Early start (optional)")]
    [Tooltip("The shot starts when the keystone of this landslide breaks, with no wait for the ball. Empty = when the lock opens.")]
    public HubLandslide EarlyStart;
    [Tooltip("If the lock has not opened this long after an early start, the shot ends: controls back, nothing revealed.")]
    [Min(0.1f)] public float OpenTimeout = 3f;

    [Header("Rock wave (optional)")]
    [Tooltip("The beat of the wave (-1 = none).")]
    public int WaveBeat = -1;
    public HubRockWave Wave;

    [Header("Hatch (optional)")]
    [Tooltip("The lid falls at the start of this beat (-1 = none). Its Wait For Shot must be on.")]
    public int HatchBeat = -1;
    public HubDropHatch Hatch;

    [Header("Glow (optional)")]
    [Tooltip("A soft light swells and fades on Glow Place, Glow Delay after the start of this beat (-1 = none).")]
    public int GlowBeat = -1;
    [Min(0f)] public float GlowDelay = 0f;
    public Transform GlowPlace;
    [Min(1f)] public float GlowRadius = 14f;
    [Tooltip("The strongest light wins in the hub: above the lobby's own light (up to 0.9), or it cannot be seen. Lower when Flashes are off.")]
    [Range(0f, 4f)] public float GlowStrength = 2.5f;
    [Min(0.1f)] public float GlowSeconds = 2.4f;

    [Header("Reveal, text, music")]
    [Tooltip("The world is revealed Reveal Delay after the start of this beat. -1 = after the build (or after the cable).")]
    public int RevealBeat = -1;
    [Tooltip("With a Reveal Beat, or with no Build: the world is revealed this long after the start of the Reveal Beat (-1: the beat after the build or the cable).")]
    [Min(0f)] public float RevealDelay = 0.3f;
    [Tooltip("The card shows this long after the reveal.")]
    [Min(0f)] public float TextDelay = 0f;
    [Tooltip("The card fades out at the start of this beat (it must be gone before the camera is back).")]
    public int TextOutBeat = 4;
    [Tooltip("The world's music layer is asked for this long before the reveal. It enters on the next bar (3 s at 80 bpm): keep it above one bar, so it plays when the world lights up.")]
    [Min(0f)] public float MusicLead = 3.2f;

    // ---- what the director reads ----
    public float Duration { get; private set; }
    public float RevealTime { get; private set; }
    public float TextOutTime { get; private set; }
    public int Route { get; private set; }

    private const int MaxKeys = 40;

    // the path of this run
    private readonly float[] _t = new float[MaxKeys];
    private readonly Vector3[] _p = new Vector3[MaxKeys];
    private readonly Vector3[] _f = new Vector3[MaxKeys];
    private readonly Vector3[] _u = new Vector3[MaxKeys];
    private readonly float[] _fov = new float[MaxKeys];
    private readonly bool[] _placeOnly = new bool[MaxKeys];
    private int _n;

    // Max Turn Speed: the view of the last frame (x = pitch, y = yaw), what the path asked for, and when
    private Vector2 _view, _asked;
    private float _viewTime;

    // per route: the cable in world space (exact, for the pulse) and rounded (for the camera)
    private Vector3[][] _cable;
    private float[][] _cableDist;
    private Vector3[][] _round;
    private float[][] _roundDist;
    private bool _prepared;

    private HubUnlockText _text;
    private Transform _ball;
    private bool _testing;
    private bool _zapped, _pulsing, _pulseDone, _built, _waved, _dropped, _glowed, _revealed, _textShown, _textHidden;
    private int _arcsLeft;
    private float _nextArc;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Start()
    {
        Prepare();
    }

    // the cables, once (they do not move)
    public void Prepare()
    {
        if (_prepared) return;
        _prepared = true;

        int count = Routes != null ? Routes.Length : 0;
        _cable = new Vector3[count][];
        _cableDist = new float[count][];
        _round = new Vector3[count][];
        _roundDist = new float[count][];

        for (int r = 0; r < count; r++)
        {
            HubCable cable = Routes[r].Cable;
            if (cable == null || cable.Points == null || cable.Points.Length < 2)
            {
                _cable[r] = _round[r] = new Vector3[0];
                _cableDist[r] = _roundDist[r] = new float[0];
                continue;
            }

            Vector3[] world = new Vector3[cable.Points.Length];
            for (int i = 0; i < world.Length; i++) world[i] = cable.transform.TransformPoint(cable.Points[i]);
            _cable[r] = world;
            _cableDist[r] = Distances(world);
            _round[r] = Round(world, 3);
            _roundDist[r] = Distances(_round[r]);
        }

        RefreshTimes();
    }

    private void RefreshTimes()
    {
        Duration = 0f;
        foreach (Beat beat in Beats) Duration += Mathf.Max(beat.Seconds, 0.05f);

        if (RevealBeat >= 0) RevealTime = BeatStart(RevealBeat) + RevealDelay;
        else if (Build != null && BuildBeat >= 0) RevealTime = BeatStart(BuildBeat) + BeatLength(BuildBeat) + Build.WireRunTime;
        else RevealTime = BeatStart(Mathf.Max(BuildBeat, CableBeat) + 1) + RevealDelay;
        RevealTime = Mathf.Min(RevealTime, Duration);

        TextOutTime = TextOutBeat >= 0 && TextOutBeat < Beats.Length ? BeatStart(TextOutBeat) : Duration;
    }

    public float BeatStart(int beat)
    {
        float t = 0f;
        for (int i = 0; i < beat && i < Beats.Length; i++) t += Mathf.Max(Beats[i].Seconds, 0.05f);
        return t;
    }

    public float BeatLength(int beat)
    {
        return beat >= 0 && beat < Beats.Length ? Mathf.Max(Beats[beat].Seconds, 0.05f) : 0f;
    }

    // the route of the pad touched last, or of the block broken last (route -1 = found from the lock)
    public int FindRoute(HubContact last, DestructibleObject lastBlock = null)
    {
        if (Routes == null) return -1;
        for (int i = 0; i < Routes.Length; i++)
        {
            if (Routes[i].Contact != null && Routes[i].Contact == last) return i;
            if (Routes[i].Block != null && Routes[i].Block == lastBlock) return i;
        }
        return Routes.Length > 0 ? 0 : -1;
    }

    // ------------------------------------------------------------------
    // ONE RUN
    // ------------------------------------------------------------------
    // Called by the director at the open, before the camera leaves: the trace of the last block waits for the pulse
    public void Hold(int route, bool testing)
    {
        if (CableBeat < 0 || route < 0 || Routes == null || route >= Routes.Length) return;
        if (Routes[route].Block == null || Routes[route].Cable == null) return;

        Route = route;
        _testing = testing;
        _pulseDone = false;   // Finish gives the trace back, even if the camera never leaves
        Routes[route].Cable.OverrideFill = 0f;
    }

    // Called by the director when the camera leaves. start = the gameplay camera's view right now.
    public void Begin(int route, CameraState start, Transform ball, HubUnlockText text, bool testing)
    {
        Prepare();
        RefreshTimes();

        Route = route;
        _ball = ball;
        _text = text;
        _testing = testing;
        _zapped = _pulsing = _pulseDone = _built = _waved = _dropped = _glowed = _revealed = _textShown = _textHidden = false;
        _arcsLeft = 0;

        BuildPath(route, start.GetFinalPosition(), start.GetFinalOrientation(), start.Lens.FieldOfView);
        _view = _asked = PitchYaw(start.GetFinalOrientation() * Vector3.forward);
        _viewTime = 0f;

        // a real open has broken them all
        if (testing && route >= 0 && Routes[route].Block != null && Lock != null && Lock.Blocks != null)
            foreach (DestructibleObject block in Lock.Blocks)
                if (block != null && !block.IsBroken) block.TakeHit(HitSource.GroundPound);
    }

    // where the camera is at time t. end = the gameplay camera's view right now (the path lands exactly on it).
    public void Evaluate(float t, CameraState end, out Vector3 position, out Quaternion rotation, out float fov)
    {
        int last = _n - 1;
        Quaternion endRotation = end.GetFinalOrientation();
        _p[last] = end.GetFinalPosition();
        _f[last] = endRotation * Vector3.forward;
        _u[last] = endRotation * Vector3.up;
        _fov[last] = end.Lens.FieldOfView;

        // a point that is only a place: the view halfway (by time) between the points around it. Pitch and yaw apart: it stays level.
        for (int i = 1; i < last; i++)
        {
            if (!_placeOnly[i]) continue;
            Vector2 a = PitchYaw(_f[i - 1]), b = PitchYaw(_f[i + 1]);
            float k = (_t[i] - _t[i - 1]) / Mathf.Max(_t[i + 1] - _t[i - 1], 1e-4f);
            _f[i] = Quaternion.Euler(Mathf.LerpAngle(a.x, b.x, k), Mathf.LerpAngle(a.y, b.y, k), 0f) * Vector3.forward;
            _u[i] = Vector3.up;
        }

        Sample(t, out position, out Vector3 forward, out Vector3 up, out fov);
        rotation = Quaternion.LookRotation(forward, up);
        if (MaxTurnSpeed > 0f) rotation = LimitTurn(t, forward, PitchYaw(_f[last]));
    }

    // Follows the path exactly while it turns slower than the limit. When the path is faster, the view turns at the limit and
    // catches up softly. Pitch and yaw apart: the horizon stays level during the whole shot.
    private Quaternion LimitTurn(float t, Vector3 forward, Vector2 end)
    {
        float dt = t - _viewTime;
        _viewTime = t;
        Vector2 asked = PitchYaw(forward);
        if (dt <= 0f) return Quaternion.Euler(_view.x, _view.y, 0f);

        float late = AngleBetween(_view, _asked);
        float speed = AngleBetween(_asked, asked) / dt;
        _asked = asked;
        if (late < 0.01f && speed <= MaxTurnSpeed)
        {
            _view = asked;
            return Quaternion.Euler(_view.x, _view.y, 0f);
        }

        float inTime = AngleBetween(_view, end) / Mathf.Max(Duration - t, dt);   // the slowest turn that still lands on the gameplay view
        float step = Mathf.Max(Mathf.Min(speed + late * CatchUp, MaxTurnSpeed), inTime) * dt;
        float left = AngleBetween(_view, asked);
        float k = left > step ? step / left : 1f;
        _view.x = Mathf.LerpAngle(_view.x, asked.x, k);
        _view.y = Mathf.LerpAngle(_view.y, asked.y, k);
        return Quaternion.Euler(_view.x, _view.y, 0f);
    }

    private const float CatchUp = 3f;   // per second

    private static Vector2 PitchYaw(Vector3 forward)
    {
        float flat = Mathf.Sqrt(forward.x * forward.x + forward.z * forward.z);
        return new Vector2(-Mathf.Atan2(forward.y, flat) * Mathf.Rad2Deg, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
    }

    private static float AngleBetween(Vector2 a, Vector2 b)
    {
        float pitch = Mathf.DeltaAngle(a.x, b.x), yaw = Mathf.DeltaAngle(a.y, b.y);
        return Mathf.Sqrt(pitch * pitch + yaw * yaw);
    }

    // the beats: effects, pulse, build, reveal, text. t = seconds since the camera left.
    public void Tick(float t, float dt)
    {
        CableRoute route = Route >= 0 && Routes != null && Route < Routes.Length ? Routes[Route] : default;
        HubCable cable = route.Cable;
        HubLightDirector lights = HubLightDirector.Instance;
        bool soft = !GameSettings.Flashes;

        // ---- zap: the pad bursts, arcs around the ball; its cable's light runs back into it ----
        if (ZapBeat >= 0 && route.Conductor != null)
        {
            float zapStart = BeatStart(ZapBeat), zapLength = BeatLength(ZapBeat);
            if (!_zapped && t >= zapStart)
            {
                _zapped = true;
                _arcsLeft = ZapArcs;
                _nextArc = t;
                if (route.Conductor.Sparks != null && ZapSparks > 0) route.Conductor.Sparks.Emit(ZapSparks);
                Sfx.PlayAt(ZapSound, route.Conductor.transform.position);
                if (lights != null)
                    lights.Flash(HubLightDirector.FlashUse.Arc, route.Conductor.transform.position + Vector3.up, ZapLightRadius,
                                 ZapLight * (soft ? 0.4f : 1f), zapLength + 0.4f, soft);
            }

            if (_arcsLeft > 0 && t >= _nextArc && route.Conductor.Arc != null)
            {
                _arcsLeft--;
                _nextArc = t + zapLength / Mathf.Max(ZapArcs, 1);
                // around the ball on the pad (a Test Shot with the ball elsewhere: from the middle of the pad)
                Vector3 pad = route.Conductor.transform.position + Vector3.up * 0.5f;
                Vector3 center = _ball != null && (_ball.position - pad).sqrMagnitude < 16f ? _ball.position + Vector3.up * 0.5f : pad;
                float angle = UnityEngine.Random.value * Mathf.PI * 2f;
                Vector3 edge = route.Conductor.transform.TransformPoint(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * route.Conductor.PadRadius);
                route.Conductor.Arc.Strike(center, edge + Vector3.up * 0.05f, zapLength * 0.6f);
            }

            if (cable != null && CableBeat >= 0 && t < BeatStart(CableBeat))
                cable.OverrideFill = 1f - Smooth((t - zapStart) / zapLength);
        }

        // ---- zap of a block: it bursts once more, its trace is still dark ----
        if (ZapBeat >= 0 && route.Block != null && !_zapped && t >= BeatStart(ZapBeat))
        {
            _zapped = true;
            Vector3 place = route.Block.transform.position;
            if (!_testing && route.Block.BreakEffect != null) route.Block.BreakEffect.Play(true);   // a test has just broken it
            Sfx.PlayAt(ZapSound, place);
            if (lights != null)
                lights.Flash(HubLightDirector.FlashUse.Arc, place, ZapLightRadius, ZapLight * (soft ? 0.4f : 1f), BeatLength(ZapBeat) + 0.4f, soft);
        }

        // ---- cable: the pulse runs to the gap, the cable lights up behind it ----
        if (CableBeat >= 0 && cable != null && !_pulseDone)
        {
            float start = BeatStart(CableBeat), length = BeatLength(CableBeat);
            if (t >= start)
            {
                float k = Smooth((t - start) / length);
                Vector3[] path = _cable[Route];
                float[] dist = _cableDist[Route];
                float total = dist.Length > 0 ? dist[dist.Length - 1] : 0f;
                Vector3 head = PointAt(path, dist, k * total);
                Vector3 tail = PointAt(path, dist, Mathf.Max(k * total - PulseLength, 0f));

                if (!_pulsing)
                {
                    _pulsing = true;
                    Sfx.PlayAt(PulseSound, head);
                    if (Pulse != null) Pulse.Strike(tail, head + Vector3.up * 0.01f, length * 3f);   // full width all along, Stop() at the end
                }

                cable.OverrideFill = k;
                if (Pulse != null) Pulse.Move(tail, head + Vector3.up * 0.01f);
                if (lights != null)
                    lights.SetLight(HubLightDirector.FlashUse.Arc, 0, head + Vector3.up, PulseLightRadius, PulseLight * (soft ? 0.5f : 1f));

                if (t >= start + length) EndPulse(cable, lights);
            }
        }

        // ---- the bridge builds itself ----
        if (Build != null && BuildBeat >= 0 && !_built && t >= BeatStart(BuildBeat))
        {
            _built = true;
            Build.Begin(BeatLength(BuildBeat) - (t - BeatStart(BuildBeat)));
        }

        // an early start: nothing below happens before the lock is open
        bool open = Lock == null || Lock.IsOpen;

        // ---- the rocks blow up one after the other ----
        if (Wave != null && WaveBeat >= 0 && !_waved && open && t >= BeatStart(WaveBeat))
        {
            _waved = true;
            Wave.Begin();
        }

        // ---- the lid falls ----
        if (Hatch != null && HatchBeat >= 0 && !_dropped && open && t >= BeatStart(HatchBeat))
        {
            _dropped = true;
            Hatch.Drop();
        }

        // ---- a soft light on something the camera shows ----
        if (GlowPlace != null && GlowBeat >= 0 && !_glowed && open && t >= BeatStart(GlowBeat) + GlowDelay)
        {
            _glowed = true;
            if (lights != null)
                lights.Flash(HubLightDirector.FlashUse.Arc, GlowPlace.position, GlowRadius, GlowStrength * (soft ? 0.6f : 1f), GlowSeconds, true);
        }

        // ---- the world lights up (the wiring reached the portal, or its beat came), the card ----
        if (!_revealed && open && (RevealBeat < 0 && Build != null && _built ? Build.WiringArrived || t >= RevealTime + 0.5f : t >= RevealTime))
        {
            _revealed = true;
            RevealTime = Mathf.Min(RevealTime, t);
            if (Lock != null) Lock.Reveal(Focus);
        }

        if (_revealed && !_textShown && t >= RevealTime + TextDelay && t < TextOutTime)
        {
            _textShown = true;
            if (_text != null) _text.Show(World);
        }

        if (!_textHidden && t >= TextOutTime)
        {
            _textHidden = true;
            if (_text != null) _text.Hide();
        }
    }

    private void EndPulse(HubCable cable, HubLightDirector lights)
    {
        if (_pulseDone) return;
        _pulseDone = true;
        if (Pulse != null) Pulse.Stop();
        if (lights != null) lights.SetLight(HubLightDirector.FlashUse.Arc, 0, Vector3.zero, 1f, 0f);
        // a real open holds the pad: its cable stays full. A test does not: keep it drawn until the test ends.
        if (cable != null) cable.OverrideFill = _testing ? 1f : -1f;
    }

    // The end, normal or early (death, Disable, an error): whatever has not happened yet is finished now.
    public void Finish(bool early)
    {
        CableRoute route = Route >= 0 && Routes != null && Route < Routes.Length ? Routes[Route] : default;
        HubCable cable = route.Cable;
        EndPulse(cable, HubLightDirector.Instance);
        _pulseDone = true;

        if (Build != null && (early || !_built)) Build.Complete();
        if (Lock != null && !Lock.IsRevealed) Lock.Reveal(Focus);   // does nothing if the lock never opened (early start)
        if (Lock != null && early) Lock.HideAtOnce();
        if (Wave != null) Wave.Settle();
        _revealed = true;

        if (_text != null && (early || _text.IsShown)) _text.HideNow();
    }

    // after a Test Shot (the lock is back to what it was)
    public void EndTest()
    {
        CableRoute route = Route >= 0 && Routes != null && Route < Routes.Length ? Routes[Route] : default;
        if (route.Cable != null) route.Cable.OverrideFill = -1f;
        if (Build != null)
        {
            if (Lock != null && Lock.IsOpen) Build.Complete();
            else Build.ResetClosed();
        }
        if (Wave != null) Wave.Settle();
    }

    // ------------------------------------------------------------------
    // THE PATH
    // ------------------------------------------------------------------
    private void BuildPath(int route, Vector3 startPos, Quaternion startRot, float startFov)
    {
        _n = 0;
        Add(0f, startPos, startRot * Vector3.forward, startRot * Vector3.up, startFov);

        if (Keys != null)
            foreach (CameraKey key in Keys)
            {
                if (key.Point == null) continue;
                float at = BeatStart(key.Beat) + BeatLength(key.Beat) * key.Along;
                Add(at, key.Point.position, key.Point.forward, key.Point.up, key.FieldOfView, key.PlaceOnly);
            }

        if (route >= 0 && Routes != null && route < Routes.Length)
        {
            CableRoute r = Routes[route];
            if (ZapBeat >= 0 && r.ZapPoint != null)
                Add(BeatStart(ZapBeat + 1) + ZapPointLate, r.ZapPoint.position, r.ZapPoint.forward, r.ZapPoint.up, r.ZapFieldOfView);

            if (CableBeat >= 0 && ChaseCable && _round != null && route < _round.Length && _round[route].Length > 1)
            {
                Vector3[] path = _round[route];
                float[] dist = _roundDist[route];
                float total = dist[dist.Length - 1];
                float start = BeatStart(CableBeat), length = BeatLength(CableBeat);
                for (int i = 1; i <= ChaseSamples; i++)
                {
                    float k = i / (float)ChaseSamples;
                    float d = Smooth(k) * total;
                    // above the higher of the cable under the camera and under the pulse: it never dips into a drop's edge
                    // (the highest point of the cable from a little behind the camera to the pulse)
                    Vector3 eye = PointAt(path, dist, d - ChaseDistance);
                    float high = eye.y;
                    for (int h = 0; h <= 6; h++) high = Mathf.Max(high, PointAt(path, dist, d - (ChaseDistance + 3f) * h / 6f).y);
                    eye.y = high + ChaseHeight;
                    Vector3 look = PointAt(path, dist, d + LookAhead) + Vector3.up * 0.3f;
                    Add(start + length * k, eye, (look - eye).normalized, Vector3.up, ChaseFieldOfView);
                }
            }
        }

        // the last one: the gameplay view (updated every frame by Evaluate)
        Add(Duration, startPos, startRot * Vector3.forward, startRot * Vector3.up, startFov);
        SortKeys();
    }

    private void Add(float time, Vector3 position, Vector3 forward, Vector3 up, float fov, bool placeOnly = false)
    {
        if (_n >= MaxKeys) return;
        _t[_n] = time;
        _p[_n] = position;
        _f[_n] = forward;
        _u[_n] = up;
        _fov[_n] = fov;
        _placeOnly[_n] = placeOnly;
        _n++;
    }

    // by time; the first and the last stay in place. Two keys at the same time: the later one moves a little.
    private void SortKeys()
    {
        for (int i = 2; i < _n - 1; i++)
        {
            for (int j = i; j > 1 && _t[j] < _t[j - 1]; j--) Swap(j, j - 1);
        }
        for (int i = 1; i < _n; i++)
            if (_t[i] <= _t[i - 1]) _t[i] = _t[i - 1] + 0.01f;
    }

    private void Swap(int a, int b)
    {
        (_t[a], _t[b]) = (_t[b], _t[a]);
        (_p[a], _p[b]) = (_p[b], _p[a]);
        (_f[a], _f[b]) = (_f[b], _f[a]);
        (_u[a], _u[b]) = (_u[b], _u[a]);
        (_fov[a], _fov[b]) = (_fov[b], _fov[a]);
        (_placeOnly[a], _placeOnly[b]) = (_placeOnly[b], _placeOnly[a]);
    }

    // Hermite through the keys, Catmull-Rom tangents by time; still at both ends (ease in and out)
    private void Sample(float t, out Vector3 position, out Vector3 forward, out Vector3 up, out float fov)
    {
        if (_n < 2)
        {
            position = _p[0]; forward = _f[0]; up = _u[0]; fov = _fov[0];
            return;
        }

        t = Mathf.Clamp(t, _t[0], _t[_n - 1]);
        int i = 0;
        while (i < _n - 2 && t > _t[i + 1]) i++;

        float t0 = _t[i], t1 = _t[i + 1], h = t1 - t0;
        float s = h > 0f ? (t - t0) / h : 1f;

        position = Hermite(_p, i, s, h);
        forward = Hermite(_f, i, s, h);
        up = Hermite(_u, i, s, h);
        fov = HermiteFloat(_fov, i, s, h);

        if (forward.sqrMagnitude < 1e-6f) forward = _f[i];
        if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
    }

    private Vector3 Tangent(Vector3[] v, int i)
    {
        if (i <= 0 || i >= _n - 1) return Vector3.zero;
        float span = _t[i + 1] - _t[i - 1];
        return span > 0f ? (v[i + 1] - v[i - 1]) / span : Vector3.zero;
    }

    private Vector3 Hermite(Vector3[] v, int i, float s, float h)
    {
        float s2 = s * s, s3 = s2 * s;
        return (2f * s3 - 3f * s2 + 1f) * v[i] + (s3 - 2f * s2 + s) * h * Tangent(v, i)
             + (-2f * s3 + 3f * s2) * v[i + 1] + (s3 - s2) * h * Tangent(v, i + 1);
    }

    private float HermiteFloat(float[] v, int i, float s, float h)
    {
        float m0 = i > 0 && i < _n - 1 ? (v[i + 1] - v[i - 1]) / Mathf.Max(_t[i + 1] - _t[i - 1], 1e-4f) : 0f;
        int j = i + 1;
        float m1 = j > 0 && j < _n - 1 ? (v[j + 1] - v[j - 1]) / Mathf.Max(_t[j + 1] - _t[j - 1], 1e-4f) : 0f;
        float s2 = s * s, s3 = s2 * s;
        return (2f * s3 - 3f * s2 + 1f) * v[i] + (s3 - 2f * s2 + s) * h * m0 + (-2f * s3 + 3f * s2) * v[j] + (s3 - s2) * h * m1;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static float[] Distances(Vector3[] points)
    {
        float[] d = new float[points.Length];
        for (int i = 1; i < points.Length; i++) d[i] = d[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        return d;
    }

    // Chaikin: rounds the corners, keeps both ends
    private static Vector3[] Round(Vector3[] points, int passes)
    {
        Vector3[] current = points;
        for (int p = 0; p < passes; p++)
        {
            Vector3[] next = new Vector3[(current.Length - 1) * 2];
            next[0] = current[0];
            int k = 1;
            for (int i = 0; i < current.Length - 1; i++)
            {
                if (i > 0) next[k++] = Vector3.Lerp(current[i], current[i + 1], 0.25f);
                if (i < current.Length - 2) next[k++] = Vector3.Lerp(current[i], current[i + 1], 0.75f);
            }
            next[k++] = current[current.Length - 1];
            Array.Resize(ref next, k);
            current = next;
        }
        return current;
    }

    // a point at a distance along a polyline; before the start or after the end it goes on straight
    private static Vector3 PointAt(Vector3[] path, float[] dist, float d)
    {
        int last = path.Length - 1;
        if (last < 1) return last == 0 ? path[0] : Vector3.zero;

        if (d <= 0f) return path[0] + (path[0] - path[1]).normalized * -d;
        if (d >= dist[last]) return path[last] + (path[last] - path[last - 1]).normalized * (d - dist[last]);

        int i = 1;
        while (i < last && dist[i] < d) i++;
        float span = dist[i] - dist[i - 1];
        return Vector3.Lerp(path[i - 1], path[i], span > 0f ? (d - dist[i - 1]) / span : 0f);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // EDITOR: the path in the Scene window, and the wall check
    // ------------------------------------------------------------------
    private Transform EditorStartView()
    {
        HubUnlockDirector director = FindFirstObjectByType<HubUnlockDirector>();
        return director != null && director.GameplayCamera != null ? director.GameplayCamera.transform : null;
    }

    private bool EditorPath(int route)
    {
        // the path of a running shot is the same arrays: never rebuild them while a shot plays (this object is only selected)
        if (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) return false;

        _prepared = false;
        Prepare();
        Transform view = EditorStartView();
        Vector3 position = view != null ? view.position : transform.position;
        Quaternion rotation = view != null ? view.rotation : transform.rotation;
        BuildPath(route, position, rotation, 55f);
        return _n > 1;
    }

    private void OnDrawGizmosSelected()
    {
        int routes = Routes != null && Routes.Length > 0 ? Routes.Length : 1;
        Color[] colors = { new Color(1f, 0.55f, 0.2f), new Color(0.3f, 0.9f, 1f), Color.yellow, Color.magenta };

        for (int r = 0; r < routes; r++)
        {
            if (!EditorPath(Routes != null && Routes.Length > 0 ? r : -1)) continue;
            Gizmos.color = colors[r % colors.Length];
            Vector3 previous = _p[0];
            for (int i = 1; i <= 200; i++)
            {
                Sample(Duration * i / 200f, out Vector3 p, out _, out _, out _);
                Gizmos.DrawLine(previous, p);
                previous = p;
            }
        }

        Gizmos.color = Color.white;
        if (Keys != null)
            foreach (CameraKey key in Keys)
            {
                if (key.Point == null) continue;
                Gizmos.matrix = Matrix4x4.TRS(key.Point.position, key.Point.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, key.FieldOfView, 12f, 0.3f, 16f / 9f);
            }
        if (Routes != null)
            foreach (CableRoute route in Routes)
            {
                if (route.ZapPoint == null) continue;
                Gizmos.matrix = Matrix4x4.TRS(route.ZapPoint.position, route.ZapPoint.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, route.ZapFieldOfView, 8f, 0.3f, 16f / 9f);
            }
        Gizmos.matrix = Matrix4x4.identity;
    }

    [ContextMenu("Check Camera Path")]
    private void CheckCameraPath()
    {
        int routes = Routes != null && Routes.Length > 0 ? Routes.Length : 1;
        string report = "";
        for (int r = 0; r < routes; r++)
        {
            if (!EditorPath(Routes != null && Routes.Length > 0 ? r : -1)) continue;
            string hits = "";
            Sample(0f, out Vector3 previous, out _, out _, out _);
            for (int i = 1; i <= 400; i++)
            {
                float t = Duration * i / 400f;
                Sample(t, out Vector3 p, out _, out _, out _);
                Vector3 step = p - previous;
                if (step.sqrMagnitude > 1e-6f &&
                    Physics.SphereCast(previous, 0.35f, step.normalized, out RaycastHit hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
                {
                    string line = "\n   " + t.ToString("0.00") + " s: " + hit.collider.name;
                    if (!hits.Contains(hit.collider.name)) hits += line;
                }
                previous = p;
            }
            string label = Routes != null && Routes.Length > 0 && Routes[r].Contact != null ? Routes[r].Contact.name
                         : Routes != null && Routes.Length > 0 && Routes[r].Block != null ? Routes[r].Block.name : "route " + r;
            report += "\n" + label + ": " + (hits.Length == 0 ? "no collider crossed" : hits);
        }
        Debug.Log("HubUnlockShot " + name + ", the camera path (the start and the end are the gameplay view in the Editor):" + report, this);
    }
#endif
}
