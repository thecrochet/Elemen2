using UnityEngine;

// HubBridgeBuild: a missing bridge piece that builds itself in segments during an unlock shot (HubUnlockShot calls Begin).
//   - closed          : nothing (the lock keeps the slab switched off)
//   - the lock opens  : the slab is there but not drawn and not solid; nothing to see yet
//   - Begin()         : from the lobby side to the world side, each segment flies in from below and the side with a small turn,
//                       overshoots a little and locks: click, spark, short flash. The rhythm speeds up toward the end.
//                       The wiring (HubCable, one per pad) runs along the segments as they lock.
//   - the last lock   : the big arc (HubBridgeSpark.Strike), the slab collider comes on, the wiring runs on to the portal.
//   - a moment later  : the segments go off and the real slab is drawn (same material, same light: no visible change).
//   - already open at load, or any early end (Complete): only the slab, solid, and the lit wiring.
// The segments are children built by Elemento > Hub > Build Unlock Shots (D1) from the real size of the slab. They have NO collider.
// No allocation per frame.
[DisallowMultipleComponent]
public class HubBridgeBuild : MonoBehaviour
{
    [Header("Links")]
    public HubLock Lock;
    [Tooltip("The real piece of the bridge (the object in Show When Open of the lock).")]
    public Transform Slab;
    [Tooltip("Its renderer (the Visual child).")]
    public Renderer SlabRenderer;
    [Tooltip("Its collider: the ONLY collider of this bridge piece.")]
    public Collider SlabCollider;
    [Tooltip("The segments, in the order they are built (same material as the slab, no collider).")]
    public Renderer[] Segments;
    [Tooltip("The wiring along the bridge, one per pad. Drawn by this script (Override Fill).")]
    public HubCable[] Wires;
    [Tooltip("The part of the wiring's length that lies on the bridge (the rest runs on to the portal).")]
    [Range(0.05f, 1f)] public float WireOnBridge = 0.8f;
    [Tooltip("Optional: sparks thrown at each lock (Looping OFF, Play On Awake OFF). It is moved to each segment.")]
    public ParticleSystem Sparks;
    [Tooltip("The arcs across the gap: struck when the last segment locks.")]
    public HubBridgeSpark Spark;
    [Tooltip("The light of the world (HubSocketGlow of the lock): the segments end at exactly its light, so the swap cannot be seen.")]
    public HubSocketGlow Glow;

    [Header("Flight of one segment")]
    [Tooltip("Where a segment comes from, in the axes of this object (it has the pose of the slab: X = side, Y = up, Z = along the bridge, toward the world).")]
    public Vector3 FlyFrom = new Vector3(5f, -7f, -1.5f);
    [Tooltip("One segment out of two comes from the other side.")]
    public bool AlternateSides = true;
    [Tooltip("Degrees it turns while it flies in.")]
    [Range(0f, 90f)] public float FlyTurn = 30f;
    [Tooltip("Seconds of flight of one segment.")]
    [Min(0.05f)] public float FlyTime = 0.4f;
    [Tooltip("How far it goes past its place before it locks (0 = none, 0.1 = a little).")]
    [Range(0f, 0.3f)] public float Overshoot = 0.1f;
    [Tooltip("The time between the last two segments compared to the first two. Below 1 = the rhythm speeds up.")]
    [Range(0.2f, 1f)] public float Rhythm = 0.45f;

    [Header("Light")]
    [Tooltip("Light of a segment while it flies (0 to 1, the zone light of the NeonGrid shader).")]
    [Range(0f, 1.5f)] public float FlyLight = 0.35f;
    [Tooltip("Light a locked segment keeps while its world is still dark. 0 = it goes back to the dark after its flash.")]
    [Range(0f, 1f)] public float HoldLight = 0f;
    [Tooltip("Light of the flash at the lock.")]
    [Range(0f, 2f)] public float LockFlash = 1.2f;
    [Tooltip("Seconds for the flash to fade back to the world's light.")]
    [Min(0.05f)] public float FlashFade = 0.45f;
    [Range(0f, 2f)] public float LockLightStrength = 0.6f;
    [Min(1f)] public float LockLightRadius = 7f;

    [Header("After the last lock")]
    [Tooltip("Seconds for the wiring to run from the end of the bridge to the portal. The world is revealed when it arrives.")]
    [Min(0.05f)] public float WireRunTime = 0.3f;
    [Tooltip("Seconds after the last lock when the segments are swapped for the real slab (keep it longer than Flash Fade).")]
    [Min(0f)] public float SwapDelay = 0.6f;

    [Header("Sounds")]
    public SfxType LockSound = SfxType.CrackHit;
    [Min(0)] public int SparksPerLock = 10;

    private enum State { Closed, Waiting, Building, Done }

    private static readonly int ZoneId = Shader.PropertyToID("_ZoneLight");

    private State _state = State.Closed;
    private Vector3[] _placePos;      // local, under this object
    private Quaternion[] _placeRot;
    private float[] _start;           // seconds after Begin
    private float[] _lockedAt;        // seconds after Begin, -1 = not yet
    private Transform[] _segments;
    private MaterialPropertyBlock _block;
    private float _time;
    private float _lastLock;
    private float _wire;              // 0 to 1 of the wiring's length
    private bool _struck;
    private bool _swapped;
    private int _locked;

    // the wiring is only DRAWN as far as it is lit (no dead line hanging over the empty gap)
    private LineRenderer[] _wireLines;
    private float[][] _wireDist;      // distance along each wire at each of its points (its own space)

    // true once the wiring reached the portal (or the bridge is finished)
    public bool WiringArrived => _state == State.Done || (_state == State.Building && _struck && _time >= _lastLock + WireRunTime);

    // seconds from Begin to the last lock, for the duration given
    public float LastLockTime => _lastLock;

    private void Awake()
    {
        int count = Segments != null ? Segments.Length : 0;
        _placePos = new Vector3[count];
        _placeRot = new Quaternion[count];
        _start = new float[count];
        _lockedAt = new float[count];
        _segments = new Transform[count];
        _block = new MaterialPropertyBlock();

        for (int i = 0; i < count; i++)
        {
            if (Segments[i] == null) continue;
            _segments[i] = Segments[i].transform;
            _placePos[i] = _segments[i].localPosition;
            _placeRot[i] = _segments[i].localRotation;
        }

        int wires = Wires != null ? Wires.Length : 0;
        _wireLines = new LineRenderer[wires];
        _wireDist = new float[wires][];
        for (int w = 0; w < wires; w++)
        {
            if (Wires[w] == null || Wires[w].Points == null) continue;
            _wireLines[w] = Wires[w].GetComponent<LineRenderer>();
            Vector3[] points = Wires[w].Points;
            _wireDist[w] = new float[points.Length];
            for (int i = 1; i < points.Length; i++) _wireDist[w][i] = _wireDist[w][i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        if (Lock == null || SlabRenderer == null || SlabCollider == null)
            Debug.LogWarning("HubBridgeBuild: Lock, Slab Renderer or Slab Collider is missing.", this);
    }

    private void OnEnable()
    {
        if (Lock == null) return;
        Lock.Opened += OnOpened;
        Lock.Revealed += OnRevealed;
    }

    private void OnDisable()
    {
        if (Lock == null) return;
        Lock.Opened -= OnOpened;
        Lock.Revealed -= OnRevealed;
    }

    // every Awake is done: HubLock has read its save
    private void Start()
    {
        if (Lock != null && Lock.IsOpen) Complete();
        else ResetClosed();
    }

    // the lock just opened (the slab was just switched on): keep it invisible and not solid until the build
    private void OnOpened(HubLock hubLock)
    {
        _state = State.Waiting;
        ShowSegments(false);
        SetSlab(false, false);
        SetWires(0f);
    }

    // revealed with no build (no shot, or the shot ended early): the bridge must be whole
    private void OnRevealed(HubLock hubLock)
    {
        if (_state == State.Waiting) Complete();
    }

    // Starts the build. lastLockAt = seconds from now to the moment the last segment locks.
    public void Begin(float lastLockAt)
    {
        int count = _segments.Length;
        if (count == 0) { Complete(); return; }

        _state = State.Building;
        _time = 0f;
        _locked = 0;
        _struck = false;
        _swapped = false;
        _wire = 0f;
        _lastLock = Mathf.Max(lastLockAt, FlyTime);

        // the gaps between two starts shrink from g0 to g0 * Rhythm
        float lastStart = _lastLock - FlyTime;
        float sum = 0f;
        float q = count > 2 ? Mathf.Pow(Rhythm, 1f / (count - 2)) : 1f;
        for (int i = 0; i < count - 1; i++) sum += Mathf.Pow(q, i);
        float g0 = sum > 0f ? lastStart / sum : 0f;

        float at = 0f;
        for (int i = 0; i < count; i++)
        {
            _start[i] = at;
            _lockedAt[i] = -1f;
            at += g0 * Mathf.Pow(q, i);
            if (Segments[i] != null) Segments[i].enabled = false;
        }

        SetSlab(false, false);
        SetWires(0f);
    }

    // The bridge is finished at once: slab drawn and solid, wiring lit. (Already open at load, or any early end.)
    public void Complete()
    {
        _state = State.Done;
        ShowSegments(false);
        SetSlab(true, true);
        SetWires(1f);
    }

    // Back to closed (Test Shot): no segment, dark wiring. The lock switches the slab object itself.
    public void ResetClosed()
    {
        _state = State.Closed;
        ShowSegments(false);
        SetSlab(true, true);   // the slab object is off while closed; drawn and solid again when the lock shows it
        SetWires(0f);
    }

    private void Update()
    {
        if (_state != State.Building) return;

        _time += Time.deltaTime;
        float baseLight = Glow != null ? Glow.ZoneLight : 1f;

        for (int i = 0; i < _segments.Length; i++)
        {
            Transform segment = _segments[i];
            if (segment == null) continue;

            float p = (_time - _start[i]) / FlyTime;
            Renderer item = Segments[i];

            if (p < 0f || _swapped)
            {
                if (item.enabled) item.enabled = false;
                continue;
            }

            if (!item.enabled) item.enabled = true;

            float light;
            if (p < 1f)
            {
                // from below and the side, with a turn, a little past the place, then back
                float side = AlternateSides && (i & 1) == 1 ? -1f : 1f;
                float e = OutBack(p);
                Vector3 from = new Vector3(FlyFrom.x * side, FlyFrom.y, FlyFrom.z);
                segment.localPosition = _placePos[i] + from * (1f - e);   // this object has the pose of the slab
                segment.localRotation = _placeRot[i] * Quaternion.Euler(FlyTurn * (1f - e) * 0.4f, 0f, FlyTurn * side * (1f - e));
                light = Mathf.Max(baseLight, FlyLight * Mathf.Clamp01(p * 3f));
            }
            else
            {
                if (_lockedAt[i] < 0f) LockSegment(i);
                segment.localPosition = _placePos[i];
                segment.localRotation = _placeRot[i];

                float k = Mathf.Clamp01((_time - _lockedAt[i]) / FlashFade);
                float flash = GameSettings.Flashes ? (1f - k) * (1f - k) : Mathf.Sin(k * Mathf.PI) * 0.5f;   // Flashes OFF: a soft swell
                light = Mathf.Lerp(Mathf.Max(baseLight, FlyLight), Mathf.Max(baseLight, HoldLight), k) + LockFlash * flash;
            }

            item.GetPropertyBlock(_block);
            _block.SetFloat(ZoneId, light);
            item.SetPropertyBlock(_block);
        }

        // the wiring: follows the locked segments, then runs to the portal
        float target = _struck
            ? Mathf.Lerp(WireOnBridge, 1f, Mathf.Clamp01((_time - _lastLock) / WireRunTime))
            : WireOnBridge * _locked / _segments.Length;
        _wire = _struck ? target : Mathf.MoveTowards(_wire, target, Time.deltaTime * WireOnBridge * 4f);
        SetWires(_wire);

        // the swap: the segments' light is the world's light again
        if (_struck && !_swapped && _time >= _lastLock + SwapDelay)
        {
            _swapped = true;
            ShowSegments(false);
            SetSlab(true, true);
        }

        if (_swapped && _wire >= 1f) _state = State.Done;
    }

    private void LockSegment(int i)
    {
        _lockedAt[i] = _time;
        _locked++;

        Vector3 place = _segments[i].position;
        Sfx.PlayAt(LockSound, place);

        if (Sparks != null && SparksPerLock > 0)
        {
            Sparks.transform.position = place + Vector3.up * 0.5f;
            Sparks.Emit(SparksPerLock);
        }

        HubLightDirector lights = HubLightDirector.Instance;
        if (lights != null)
        {
            float strength = LockLightStrength * (GameSettings.Flashes ? 1f : 0.4f);
            lights.Flash(HubLightDirector.FlashUse.Arc, place + Vector3.up, LockLightRadius, strength, FlashFade * 1.5f, !GameSettings.Flashes);
        }

        // the last one: the big arc, and the bridge is solid
        if (_locked >= _segments.Length)
        {
            _struck = true;
            SetSlab(false, true);
            if (Spark != null) Spark.Strike();
        }
    }

    private void ShowSegments(bool show)
    {
        if (Segments == null) return;
        for (int i = 0; i < Segments.Length; i++)
        {
            if (Segments[i] == null) continue;
            Segments[i].enabled = show;
            if (_segments != null && i < _segments.Length && _segments[i] != null)
            {
                _segments[i].localPosition = _placePos[i];
                _segments[i].localRotation = _placeRot[i];
            }
        }
    }

    private void SetSlab(bool drawn, bool solid)
    {
        if (SlabRenderer != null) SlabRenderer.enabled = drawn;
        if (SlabCollider != null) SlabCollider.enabled = solid;
    }

    private void SetWires(float fill)
    {
        if (Wires == null) return;
        for (int w = 0; w < Wires.Length; w++)
        {
            HubCable wire = Wires[w];
            if (wire == null) continue;

            // drawn up to "fill" of its length, and fully lit there. 0 = not drawn at all.
            wire.Fill = fill > 0f ? 1f : 0f;
            wire.OverrideFill = wire.Fill;

            LineRenderer line = _wireLines != null && w < _wireLines.Length ? _wireLines[w] : null;
            float[] dist = _wireDist != null && w < _wireDist.Length ? _wireDist[w] : null;
            if (line == null || dist == null || dist.Length < 2) continue;

            line.enabled = fill > 0f;
            if (fill <= 0f) continue;

            Vector3[] points = wire.Points;
            float reach = dist[dist.Length - 1] * Mathf.Clamp01(fill);
            int count = 1;
            while (count < points.Length && dist[count] < reach) count++;
            if (count >= points.Length)
            {
                line.positionCount = points.Length;   // the whole wire
                for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i]);
                continue;
            }
            // count = the points before the end, then the end itself
            line.positionCount = count + 1;
            for (int i = 0; i < count; i++) line.SetPosition(i, points[i]);
            int last = Mathf.Min(count, points.Length - 1);
            float span = dist[last] - dist[last - 1];
            line.SetPosition(count, Vector3.Lerp(points[last - 1], points[last], span > 0f ? Mathf.Clamp01((reach - dist[last - 1]) / span) : 1f));
        }
    }

    // goes a little past 1, then settles on 1
    private float OutBack(float x)
    {
        float c1 = Overshoot * 17f;   // 0.1 = about 10 % past
        float c3 = c1 + 1f;
        float y = x - 1f;
        return 1f + c3 * y * y * y + c1 * y * y;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (Segments == null || Slab == null) return;
        Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
        for (int i = 0; i < Segments.Length; i++)
        {
            if (Segments[i] == null) continue;
            Transform s = Segments[i].transform;
            float side = AlternateSides && (i & 1) == 1 ? -1f : 1f;
            Vector3 from = transform.TransformPoint(s.localPosition + new Vector3(FlyFrom.x * side, FlyFrom.y, FlyFrom.z));
            Gizmos.DrawLine(from, s.position);
            Gizmos.DrawWireSphere(from, 0.3f);
        }
    }
#endif
}
