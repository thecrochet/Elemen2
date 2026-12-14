using UnityEngine;

// ElectricArcs: thin filaments of electricity that jump between two props of the dead machine, for a split second.
//   - on some ticks of the music (MusicFlash asks: TryTick), and sometimes on their own
//   - from the nearest edges of the two props, with a new jagged shape about 30 times per second and one or two small side branches
//   - the two props light up a little while the arc is alive
// The props, the pulses per second and the part of the screen all come from MusicFlash, so the safety limits are shared:
// an arc counts as one bright pulse. No pulse left = no arc. Menu option "Flashes" OFF = no arcs at all.
//
// HOW IT IS DRAWN: 3 ribbons that face the camera, made once at the start and used again and again (no garbage).
// Color and softness: the material (shader Elemento/Tutorial/ElectricArc). Never put NeonGrid on it: it becomes a white blob.
//
// MORE / LESS: Idle Arcs Per Minute and Arc On Tick Chance = how often. Brightness and Width = how strong.
[DefaultExecutionOrder(-5)]   // after MusicFlash, before TutorialLightDirector (which sends the light of the props to the shader)
[DisallowMultipleComponent]
public class ElectricArcs : MonoBehaviour
{
    public MusicFlash Flash;
    public TutorialLightDirector Lights;
    [Tooltip("M_Tutorial_ElectricArc.")]
    public Material ArcMaterial;

    [Header("How often")]
    [Tooltip("Chance that a tick of the music becomes an arc (instead of a small crackle).")]
    [Range(0f, 1f)] public float ArcOnTickChance = 0.35f;
    [Tooltip("Arcs that come on their own, on average, per minute. 0 = only with the music.")]
    [Range(0f, 60f)] public float IdleArcsPerMinute = 10f;

    [Header("Which props")]
    [Tooltip("Distance between the two props, from edge to edge (world units): between X and Y.")]
    public Vector2 Distance = new Vector2(6f, 25f);
    [Tooltip("Arcs that look shorter than this are skipped (part of the width of the screen). Two props one behind the other look like one dot.")]
    [Range(0f, 0.3f)] public float MinLengthOnScreen = 0.08f;

    [Header("Life")]
    [Tooltip("Seconds: between X and Y.")]
    public Vector2 Life = new Vector2(0.08f, 0.3f);
    [Tooltip("New jagged shapes per second.")]
    [Range(1f, 60f)] public float ShapesPerSecond = 30f;

    [Header("Look")]
    [Tooltip("1 = the color of the material.")]
    [Range(0f, 5f)] public float Brightness = 1f;
    [Tooltip("Thickness of the bright line (world units).")]
    [Range(0.01f, 0.5f)] public float Width = 0.03f;
    [Tooltip("How far it bends away from a straight line, compared to its length.")]
    [Range(0f, 0.5f)] public float Jag = 0.12f;
    [Tooltip("Small side branches: between X and Y (2 at most).")]
    public Vector2Int Branches = new Vector2Int(1, 2);
    [Tooltip("Length of a branch, compared to the arc.")]
    [Range(0.05f, 0.6f)] public float BranchLength = 0.25f;
    [Tooltip("Light on the two props. 1 = the Flicker Color of TutorialLightDirector.")]
    [Range(0f, 1f)] public float PropLight = 0.05f;

    // The part of the screen that the living arcs and their props use (MusicFlash counts it too)
    public float ScreenShare { get; private set; }
    // Number of arcs since the start (to check that it works)
    public int Count { get; private set; }

    private const int PoolSize = 3;
    private const int LitArcs = 2;           // arcs that can light their props at the same time (2 flash points each)
    private const int Steps = 32;            // pieces of the main line, a power of 2
    private const int BranchSteps = 8;       // pieces of a branch, a power of 2
    private const int MaxBranches = 2;
    private const int Points = Steps + 1 + MaxBranches * (BranchSteps + 1);

    // Two props close enough for an arc (found once)
    private struct Pair
    {
        public int A;
        public int B;
    }

    private struct Branch
    {
        public int From;          // the point of the main line where it starts
        public float Angle;       // its direction, compared to the arc
        public float Length;
    }

    private class Arc
    {
        public bool On;
        public float Start;
        public float Length;      // seconds
        public float NextShape;   // when the shape changes
        public Vector3 From;
        public Vector3 To;
        public Vector3 PropA, HalfA, PropB, HalfB;
        public float Share;
        public float BendNear;    // the big slow bend: the same during the whole life, only the small jags change
        public float BendFar;
        public int BranchCount;
        public readonly Branch[] Branches = new Branch[MaxBranches];
        public int SlotA = -1;    // its flash points in TutorialLightDirector, -1 = this arc lights nothing
        public int SlotB = -1;
        public MeshRenderer Renderer;
        public Mesh Mesh;
    }

    private readonly Arc[] _arcs = new Arc[PoolSize];
    private Camera _camera;
    private Pair[] _pairs;
    private int _lastPair = -1;
    private float _nextIdle;
    private bool _ready;

    // used for every new shape, created once
    private readonly Vector3[] _vertices = new Vector3[Points * 2];
    private readonly Vector2[] _uvs = new Vector2[Points * 2];
    private readonly Vector3[] _line = new Vector3[Steps + 1];
    private readonly Vector3[] _branchLine = new Vector3[BranchSteps + 1];
    private readonly float[] _offsets = new float[Steps + 1];

    private void Start()
    {
        _camera = CameraView.GameCamera();

        if (Flash == null || Lights == null || ArcMaterial == null || _camera == null || Flash.Props == null)
        {
            Debug.LogWarning("ElectricArcs: Flash, Lights, the Arc Material or the game camera is missing, no electric arcs.", this);
            enabled = false;
            return;
        }

        FindPairs();
        BuildPool();
        PlanIdle();
        _ready = true;
    }

    private void OnDisable()
    {
        for (int i = 0; _ready && i < PoolSize; i++) Stop(_arcs[i]);
    }

    private void OnDestroy()
    {
        for (int i = 0; _ready && i < PoolSize; i++) Destroy(_arcs[i].Mesh);
    }

    // ------------------------------------------------------------------
    // ONCE, AT THE START
    // ------------------------------------------------------------------
    private void FindPairs()
    {
        MusicFlash.Prop[] props = Flash.Props;
        var found = new System.Collections.Generic.List<Pair>();

        for (int a = 0; a < props.Length; a++)
        {
            for (int b = a + 1; b < props.Length; b++)
            {
                Vector3 gap = Gap(props[a], props[b]);
                if (gap.magnitude >= Distance.x && gap.magnitude <= Distance.y) found.Add(new Pair { A = a, B = b });
            }
        }
        _pairs = found.ToArray();
    }

    // The empty space between two boxes, on each axis
    private static Vector3 Gap(in MusicFlash.Prop a, in MusicFlash.Prop b)
    {
        Vector3 between = a.Middle - b.Middle;
        Vector3 size = a.HalfSize + b.HalfSize;
        return new Vector3(
            Mathf.Max(0f, Mathf.Abs(between.x) - size.x),
            Mathf.Max(0f, Mathf.Abs(between.y) - size.y),
            Mathf.Max(0f, Mathf.Abs(between.z) - size.z));
    }

    private void BuildPool()
    {
        int[] triangles = new int[(Steps + MaxBranches * BranchSteps) * 6];
        int t = 0;
        int first = AddStrip(triangles, ref t, 0, Steps);
        for (int i = 0; i < MaxBranches; i++) first = AddStrip(triangles, ref t, first, BranchSteps);

        for (int i = 0; i < PoolSize; i++)
        {
            var arc = new Arc();

            var holder = new GameObject("Arc_" + i);
            holder.transform.SetParent(transform, false);
            holder.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the points are in world space

            arc.Mesh = new Mesh { name = "Arc" };
            arc.Mesh.MarkDynamic();
            arc.Mesh.SetVertices(_vertices);
            arc.Mesh.SetUVs(0, _uvs);
            arc.Mesh.SetTriangles(triangles, 0, false);

            holder.AddComponent<MeshFilter>().sharedMesh = arc.Mesh;
            arc.Renderer = holder.AddComponent<MeshRenderer>();
            arc.Renderer.sharedMaterial = ArcMaterial;
            arc.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc.Renderer.receiveShadows = false;
            arc.Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            arc.Renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            arc.Renderer.enabled = false;

            if (i < LitArcs)
            {
                arc.SlotA = Lights.ReserveFlash();
                arc.SlotB = Lights.ReserveFlash();
            }
            _arcs[i] = arc;
        }
    }

    // Two triangles per piece of ribbon. Returns the first point of the next ribbon.
    private static int AddStrip(int[] triangles, ref int t, int first, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            int v = (first + i) * 2;
            triangles[t++] = v; triangles[t++] = v + 1; triangles[t++] = v + 2;
            triangles[t++] = v + 2; triangles[t++] = v + 1; triangles[t++] = v + 3;
        }
        return first + steps + 1;
    }

    // ------------------------------------------------------------------
    // WHEN
    // ------------------------------------------------------------------
    // MusicFlash calls this on every tick. True = an arc jumps now.
    public bool TryTick()
    {
        return _ready && isActiveAndEnabled && Random.value < ArcOnTickChance && Fire();
    }

    private void PlanIdle()
    {
        // random waits with the right average, never exactly regular
        float average = 60f / Mathf.Max(IdleArcsPerMinute, 0.01f);
        _nextIdle = Time.unscaledTime + average * Random.Range(0.3f, 1.7f);
    }

    // An arc now, if the safety limits allow it and two props are in a good place
    public bool Fire()
    {
        if (!_ready || !GameSettings.Flashes || Flash.PulsesLeft() == 0) return false;

        Arc arc = null;
        for (int i = 0; i < PoolSize && arc == null; i++)
        {
            if (!_arcs[i].On) arc = _arcs[i];
        }
        if (arc == null || !PickPair(arc)) return false;

        arc.On = true;
        arc.Start = Time.unscaledTime;
        arc.Length = Random.Range(Life.x, Life.y);
        arc.NextShape = 0f;
        arc.BendNear = Random.Range(-1f, 1f);
        arc.BendFar = Random.Range(-1f, 1f);

        arc.BranchCount = Mathf.Clamp(Random.Range(Branches.x, Branches.y + 1), 0, MaxBranches);
        for (int i = 0; i < arc.BranchCount; i++)
        {
            arc.Branches[i].From = Random.Range(Steps / 5, Steps * 4 / 5);
            arc.Branches[i].Angle = Random.Range(25f, 55f) * (Random.value < 0.5f ? 1f : -1f);
            arc.Branches[i].Length = BranchLength * Random.Range(0.6f, 1.2f);
        }

        ScreenShare += arc.Share;
        Count++;
        Flash.RememberPulse(arc.Start);
        Flash.ThrowSparks(Random.value < 0.5f ? arc.From : arc.To);
        return true;
    }

    private void Stop(Arc arc)
    {
        if (!arc.On) return;

        arc.On = false;
        arc.Renderer.enabled = false;
        ScreenShare = Mathf.Max(0f, ScreenShare - arc.Share);
        LightProps(arc, 0f);
    }

    // ------------------------------------------------------------------
    // WHERE
    // ------------------------------------------------------------------
    // A random pair on the screen (all of them have the same chance), never the same one twice in a row. One pass, no list.
    private bool PickPair(Arc arc)
    {
        MusicFlash.Prop[] props = Flash.Props;
        float free = Flash.FreeScreen();
        int chosen = -1;
        int count = 0;

        for (int i = 0; i < _pairs.Length; i++)
        {
            if (i == _lastPair) continue;

            ref MusicFlash.Prop a = ref props[_pairs[i].A];
            ref MusicFlash.Prop b = ref props[_pairs[i].B];
            if (!PickEnds(a, b, out Vector3 from, out Vector3 to, out float arcShare)) continue;

            float share = arcShare + Flash.ScreenShare(a, 0f) + Flash.ScreenShare(b, 0f);
            if (share > free) continue;

            count++;
            if (Random.Range(0, count) != 0) continue;

            chosen = i;
            arc.From = from;
            arc.To = to;
            arc.Share = share;
            arc.PropA = a.Middle;
            arc.HalfA = a.HalfSize * Flash.PropRadius;
            arc.PropB = b.Middle;
            arc.HalfB = b.HalfSize * Flash.PropRadius;
        }

        if (chosen < 0) return false;
        _lastPair = chosen;
        return true;
    }

    // Two points on the sides that face each other, both on the screen. The place along the sides is random: a few tries.
    private bool PickEnds(in MusicFlash.Prop a, in MusicFlash.Prop b, out Vector3 from, out Vector3 to, out float share)
    {
        from = to = Vector3.zero;
        share = 0f;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                float aMin = a.Middle[axis] - a.HalfSize[axis], aMax = a.Middle[axis] + a.HalfSize[axis];
                float bMin = b.Middle[axis] - b.HalfSize[axis], bMax = b.Middle[axis] + b.HalfSize[axis];

                if (aMax < bMin) { from[axis] = aMax; to[axis] = bMin; }
                else if (bMax < aMin) { from[axis] = aMin; to[axis] = bMax; }
                else from[axis] = to[axis] = Mathf.Lerp(Mathf.Max(aMin, bMin), Mathf.Min(aMax, bMax), Random.Range(0.15f, 0.85f));   // side by side (not at the very tip: props are often thinner there)
            }

            Vector3 seenA = _camera.WorldToViewportPoint(from);
            Vector3 seenB = _camera.WorldToViewportPoint(to);
            if (!OnScreen(seenA) || !OnScreen(seenB)) continue;

            float width = Mathf.Abs(seenA.x - seenB.x);
            float height = Mathf.Abs(seenA.y - seenB.y);
            float length = Mathf.Sqrt(width * width + height * height / (_camera.aspect * _camera.aspect));   // part of the width of the screen
            if (length < MinLengthOnScreen) continue;

            // hidden behind a wall of the level?
            Vector3 eye = _camera.transform.position;
            if (Physics.Linecast(eye, from, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(eye, to, ~0, QueryTriggerInteraction.Ignore)) continue;

            // the box around the arc, with room for its bends
            float room = length * Jag * 2f;
            share = (width + room) * (height + room * _camera.aspect);
            return true;
        }
        return false;
    }

    private static bool OnScreen(Vector3 seen)
    {
        return seen.z > 0f && seen.x > 0.03f && seen.x < 0.97f && seen.y > 0.08f && seen.y < 0.92f;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        bool allowed = GameSettings.Flashes;

        if (Time.unscaledTime >= _nextIdle)
        {
            // nothing before the first tick of the music (the start stays dead) and nothing behind the pause menu
            if (IdleArcsPerMinute > 0f && Flash.MachineAwake && Time.timeScale > 0.01f) Fire();
            PlanIdle();
        }

        for (int i = 0; i < PoolSize; i++)
        {
            Arc arc = _arcs[i];
            if (!arc.On) continue;

            float k = (Time.unscaledTime - arc.Start) / arc.Length;   // 0 = start, 1 = end
            if (k >= 1f || !allowed)
            {
                Stop(arc);
                continue;
            }

            // steady, then a quick fade at the end: ONE pulse, it never blinks
            float level = Mathf.Clamp01((1f - k) * 3f);
            if (Time.unscaledTime >= arc.NextShape)
            {
                arc.NextShape = Time.unscaledTime + 1f / ShapesPerSecond;
                BuildShape(arc, level * Brightness);
                arc.Renderer.enabled = true;
            }
            LightProps(arc, level * PropLight);
        }
    }

    private void LightProps(Arc arc, float power)
    {
        if (arc.SlotA < 0 || arc.SlotB < 0) return;
        Lights.SetFlash(arc.SlotA, arc.PropA, 0f, arc.HalfA, power);
        Lights.SetFlash(arc.SlotB, arc.PropB, 0f, arc.HalfB, power);
    }

    // ------------------------------------------------------------------
    // THE SHAPE
    // ------------------------------------------------------------------
    private void BuildShape(Arc arc, float brightness)
    {
        Vector3 along = arc.To - arc.From;
        float length = along.magnitude;
        Vector3 toCamera = (_camera.transform.position - (arc.From + arc.To) * 0.5f).normalized;
        Vector3 side = Vector3.Cross(along, toCamera).normalized;   // sideways, as seen on the screen

        // the main line: a big bend that stays, and small jags that are new every time
        _offsets[0] = 0f;
        _offsets[Steps] = 0f;
        Zigzag(Steps, 0.45f);
        for (int i = 0; i <= Steps; i++)
        {
            float k = i / (float)Steps;
            float bend = (arc.BendNear * Mathf.Sin(k * Mathf.PI) + arc.BendFar * Mathf.Sin(k * Mathf.PI * 2f)) * 0.35f;
            _line[i] = arc.From + along * k + side * ((bend + _offsets[i]) * Jag * length);
        }
        WriteRibbon(_line, Steps, 0, brightness, brightness, 1f);

        // the branches: shorter, thinner, and they die out
        int first = Steps + 1;
        for (int b = 0; b < MaxBranches; b++)
        {
            bool used = b < arc.BranchCount;
            Branch branch = arc.Branches[b];
            Vector3 root = used ? _line[branch.From] : arc.From;
            Vector3 direction = used ? Quaternion.AngleAxis(branch.Angle, toCamera) * along * branch.Length : Vector3.zero;
            Vector3 branchSide = Vector3.Cross(direction, toCamera).normalized;

            _offsets[0] = 0f;
            _offsets[BranchSteps] = 0f;
            Zigzag(BranchSteps, 0.6f);
            for (int i = 0; i <= BranchSteps; i++)
                _branchLine[i] = root + direction * (i / (float)BranchSteps) + branchSide * (_offsets[i] * Jag * length * branch.Length);

            WriteRibbon(_branchLine, BranchSteps, first, used ? brightness * 0.7f : 0f, 0f, used ? 0.7f : 0f);
            first += BranchSteps + 1;
        }

        arc.Mesh.SetVertices(_vertices);
        arc.Mesh.SetUVs(0, _uvs);
        arc.Mesh.bounds = new Bounds((arc.From + arc.To) * 0.5f, Vector3.one * (length * 2f));
    }

    // Lightning, the classic way: move the middle of the line sideways, then the middle of each half by less, and so on
    private void Zigzag(int steps, float size)
    {
        for (int step = steps; step > 1; step /= 2)
        {
            for (int i = 0; i < steps; i += step)
                _offsets[i + step / 2] = (_offsets[i] + _offsets[i + step]) * 0.5f + Random.Range(-size, size);
            size *= 0.62f;
        }
    }

    // A flat ribbon along the points, turned to the camera. The bright line is the middle eighth of it, the rest is room for the glow.
    private void WriteRibbon(Vector3[] points, int steps, int first, float startLight, float endLight, float thickness)
    {
        Vector3 eye = _camera.transform.position;
        float half = Width * 4f * thickness;

        for (int i = 0; i <= steps; i++)
        {
            Vector3 point = points[i];
            Vector3 direction = points[Mathf.Min(i + 1, steps)] - points[Mathf.Max(i - 1, 0)];
            Vector3 side = Vector3.Cross(direction, eye - point).normalized * half;
            float light = Mathf.Lerp(startLight, endLight, i / (float)steps);

            int v = (first + i) * 2;
            _vertices[v] = point - side;
            _vertices[v + 1] = point + side;
            _uvs[v] = new Vector2(-1f, light);
            _uvs[v + 1] = new Vector2(1f, light);
        }
    }
}
