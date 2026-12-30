using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// An electric cable the ball can travel through (like the wires of Mario Odyssey).
//
//   - The ball touches a NODE (one at each end): it becomes a spark and zips along the cable at "Speed".
//   - It never stops. A NEW push of the stick against the way it travels turns it around. Holding the same direction
//     through a U-turn changes nothing. On a vertical part, up and down do the same job.
//   - JUMP leaves the cable: a full jump that keeps part of the speed. (Not while the ball is inside a wall.)
//   - At the other end the ball pops out softly.
//   - Dash, ground pound and flip do nothing in the cable. Hazards still kill, and collectibles are still collected.
//   - The cable passes through walls.
//
// HOW TO SHAPE IT: the list "Points", relative to this object. The first point is the start node, the last one the end node.
//   Select the cable and drag the handles in the Scene view, or type the numbers. Never scale the object.
//   In a level table:  Points[0]=(0,0,0); Points[1]=(8,0,0); Points[2]=(8,6,0)
//
// STRUCTURE (GameObject > Elemento > Interactables > Electric Cable builds it):
//   ElectricCable     this script + a Line Renderer (material M_Cable_Line)
//    +- NodeStart     Sphere Collider [trigger] + ElectricCableNode, with a child Quad "Picture" (M_Cable_Node)
//    +- NodeEnd       the same
//    +- Spark         a Quad (M_Cable_Spark), shown in place of the ball during the ride
//
// HUB CABLES (HubCableLink): Ride Time, Ease Length, Locked Ride, End Control Lock and Face Camera. All OFF in a level.
//
// The movement itself is in CC_ELEMENTO (state "Cable"). This script only knows the path, the numbers and the look.
[ExecuteAlways]
[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public class ElectricCable : MonoBehaviour, IResettable
{
    [Header("Path (relative to this object)")]
    [Tooltip("First = start node, last = end node. Drag the handles in the Scene view, or type the numbers.")]
    public Vector3[] Points = { Vector3.zero, new Vector3(12f, 0f, 0f) };

    [Tooltip("How round the corners are, in units (0 = sharp).")]
    [Min(0f)] public float CornerRadius = 1.5f;

    [Header("Ride")]
    [Tooltip("Units per second in the cable (the run is 16, the dash is 28).")]
    [Min(1f)] public float Speed = 30f;

    [Tooltip("ON = entering gives back the dash, the double jump and the gravity flip (like the dash ring does).")]
    public bool RefillsAirMoves = true;

    [Tooltip("Seconds after leaving before a node can catch the ball again.")]
    [Min(0f)] public float ReenterDelay = 0.25f;

    [Header("Jump out")]
    [Tooltip("1 = the ball's normal jump. 1.2 = a stronger one.")]
    [Range(0f, 2f)] public float JumpScale = 1f;

    [Tooltip("Sideways speed kept by the jump (never more than Speed). 11 = a walk, 16 = a run.")]
    [Min(0f)] public float JumpKeepSpeed = 18f;

    [Tooltip("How long that speed is allowed in the air, in seconds. Landing ends it.")]
    [Min(0f)] public float JumpKeepTime = 1f;

    [Header("Soft exit at the end")]
    [Tooltip("Speed of the ball when it pops out, along the cable.")]
    [Min(0f)] public float EndSpeed = 8f;

    [Tooltip("The small hop added when it pops out of a flat end (10 = about half a unit high with Jump held).")]
    [Min(0f)] public float EndHop = 10f;

    [Header("Long rides (the hub). 0 / OFF = a normal level cable")]
    [Tooltip("Seconds from one end to the other, whatever the length: the speed is worked out and Speed is not used. 0 = use Speed.")]
    [Min(0f)] public float RideTime = 0f;

    [Tooltip("Only with Ride Time: slower over this distance (units) at both ends. The whole ride still takes Ride Time.")]
    [Min(0f)] public float EaseLength = 0f;

    [Tooltip("ON = no U-turn and no jump out: the ride always goes to the other end.")]
    public bool LockedRide = false;

    [Tooltip("Seconds without steering after the ball pops out of an end, so it always lands at the same place.")]
    [Min(0f)] public float EndControlLock = 0f;

    [Tooltip("ON = the two nodes and the spark turn to the camera (3D scenes). OFF = they stay flat on the play plane.")]
    public bool FaceCamera = false;

    [Header("Look")]
    [Tooltip("Size of the two node pictures (units). The catch zone follows it.")]
    [Min(0.5f)] public float NodeSize = 2f;

    [Tooltip("Width of the cable's light ribbon (units). The tube you see is thinner.")]
    [Min(0.1f)] public float LineWidth = 1.2f;

    [Tooltip("ON = the ball turns into a spark during the ride. OFF = the ball stays visible.")]
    public bool BallBecomesSpark = true;

    [Tooltip("Size of that spark (units).")]
    [Min(0.1f)] public float SparkSize = 1.6f;

    [Header("Parts (filled by the menu)")]
    public ElectricCableNode StartNode;
    public ElectricCableNode EndNode;
    public Renderer Spark;

    // the real length of the cable, corners included (units)
    public float Length { get; private set; }

    // the speed in the middle of the ride (units per second)
    public float CruiseSpeed => RideTime > 0f ? (Length + 2f * Ease * (EaseCost - 1f)) / RideTime : Speed;

    // someone is in the cable, and which way the ride started (true = toward the end node)
    public bool IsRidden => _rider != null;
    public bool TowardEnd { get; private set; }

    // the ball came out of an end by itself (true = the end node). Not after a jump out or a death.
    public event System.Action<bool> Arrived;

    // false for a moment after the ball left
    public bool CanCatch => Length > 0.01f && Time.time >= _readyTime;

    private static readonly int HeadId = Shader.PropertyToID("_Head");
    private static readonly int RideId = Shader.PropertyToID("_Ride");
    private static readonly int LengthId = Shader.PropertyToID("_Length");
    private static readonly int WidthId = Shader.PropertyToID("_RibbonWidth");

    private const int CornerSteps = 8;

    private const float EaseStart = 0.35f;     // part of the cruise speed at the very end of the cable
    private const float EaseCost = 1.6151f;    // time to cross the slow part, compared with cruise speed: ln(1 / 0.35) / (1 - 0.35)
    private float Ease => Mathf.Min(EaseLength, Length * 0.5f);

    // the rounded path (local space), and the distance from the start to each of its points
    private readonly List<Vector3> _path = new List<Vector3>(64);
    private readonly List<float> _along = new List<float>(64);
    private int _segment;            // where the last Sample was: the next one is always close to it

    private LineRenderer _line;
    private MaterialPropertyBlock _block;
    private float _readyTime;

    // the ride, for the look only
    private CC_ELEMENTO _rider;
    private BallVisuals _ball;
    private float _head;             // where the light is on the cable
    private float _ride;             // 0 = nobody, 1 = someone is riding (fades out)
    private float _drawn = -1f;      // only this much of the cable is drawn (see DrawUpTo). -1 = all of it

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void OnEnable()
    {
        Build();
    }

    private void OnDisable()
    {
        ShowBall();
        _rider = null;
        _ride = 0f;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (isActiveAndEnabled) Build();
    }
#endif

    private void Start()
    {
        if (!Application.isPlaying) return;

        if (Length <= 0.01f)
            Debug.LogWarning("ElectricCable '" + name + "': Points needs at least 2 different points.", this);

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (Application.isPlaying && RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // a cable has nothing to save: a respawn only makes it ready again
    public void CommitState() { }

    public void ResetObject()
    {
        _readyTime = 0f;
        _ride = 0f;
        ApplyLook();
    }

    // Rounds the corners, measures the cable, and puts the line and the nodes in place
    public void Build()
    {
        _line = GetComponent<LineRenderer>();
        _block ??= new MaterialPropertyBlock();

        _path.Clear();
        _along.Clear();
        _segment = 0;
        Length = 0f;

        if (Points != null)
        {
            for (int i = 0; i < Points.Length; i++)
            {
                bool corner = i > 0 && i < Points.Length - 1 && CornerRadius > 0.01f;

                if (corner) AddCorner(Points[i - 1], Points[i], Points[i + 1]);
                else AddPoint(Points[i]);
            }
        }

        _line.useWorldSpace = false;
        _line.textureMode = LineTextureMode.Stretch;
        _line.widthMultiplier = LineWidth;
        SetLine(_line, _drawn);

        if (_path.Count > 0)
        {
            if (StartNode != null) StartNode.Place(this, true, _path[0], NodeSize);
            if (EndNode != null) EndNode.Place(this, false, _path[_path.Count - 1], NodeSize);
        }

        if (Spark != null)
        {
            Spark.transform.localScale = new Vector3(SparkSize, SparkSize, 1f);
            if (_rider == null) Spark.enabled = false;
        }

        ApplyLook();
    }

    // Draws the path, all of it (-1) or only its first units
    private void SetLine(LineRenderer line, float upTo)
    {
        if (upTo < 0f || upTo >= Length || _path.Count < 2)
        {
            line.positionCount = _path.Count;
            for (int i = 0; i < _path.Count; i++) line.SetPosition(i, _path[i]);
            return;
        }

        int last = 1;
        while (last < _path.Count - 1 && _along[last] < upTo) last++;

        line.positionCount = last + 1;
        for (int i = 0; i < last; i++) line.SetPosition(i, _path[i]);
        line.SetPosition(last, Vector3.Lerp(_path[last - 1], _path[last], Mathf.InverseLerp(_along[last - 1], _along[last], upTo)));
    }

    private void AddCorner(Vector3 before, Vector3 corner, Vector3 after)
    {
        // never more than half of the shorter side, so two corners can't overlap
        float radius = Mathf.Min(CornerRadius, 0.5f * Mathf.Min(Vector3.Distance(before, corner), Vector3.Distance(corner, after)));
        Vector3 from = Vector3.MoveTowards(corner, before, radius);
        Vector3 to = Vector3.MoveTowards(corner, after, radius);

        for (int i = 0; i <= CornerSteps; i++)
        {
            float t = i / (float)CornerSteps;
            AddPoint(Vector3.Lerp(Vector3.Lerp(from, corner, t), Vector3.Lerp(corner, to, t), t));
        }
    }

    private void AddPoint(Vector3 point)
    {
        if (_path.Count > 0)
        {
            float step = Vector3.Distance(_path[_path.Count - 1], point);
            if (step < 0.001f) return;   // the same point twice
            Length += step;
        }

        _path.Add(point);
        _along.Add(Length);
    }

    // ------------------------------------------------------------------
    // USED BY CC_ELEMENTO
    // ------------------------------------------------------------------
    // Where is the cable at this distance from the start node? (world space, "tangent" points toward the end node)
    public void Sample(float distance, out Vector3 position, out Vector3 tangent)
    {
        if (_path.Count < 2)
        {
            position = transform.position;
            tangent = transform.right;
            return;
        }

        distance = Mathf.Clamp(distance, 0f, Length);

        while (_segment < _path.Count - 2 && distance > _along[_segment + 1]) _segment++;
        while (_segment > 0 && distance < _along[_segment]) _segment--;

        Vector3 a = _path[_segment];
        Vector3 b = _path[_segment + 1];
        float t = (distance - _along[_segment]) / (_along[_segment + 1] - _along[_segment]);

        position = transform.TransformPoint(Vector3.Lerp(a, b, t));
        tangent = transform.TransformDirection(b - a).normalized;
    }

    // How fast is the ride here? (always Speed when Ride Time is 0)
    public float SpeedAt(float distance)
    {
        if (RideTime <= 0f) return Speed;

        float ease = Ease;
        if (ease <= 0.01f) return CruiseSpeed;

        float fromEnd = Mathf.Min(distance, Length - distance);
        return CruiseSpeed * Mathf.Lerp(EaseStart, 1f, fromEnd / ease);
    }

    // The ball just entered
    public void BeginRide(CC_ELEMENTO rider, bool fromStart)
    {
        _rider = rider;
        TowardEnd = fromStart;
        _head = fromStart ? 0f : Length;
        _ride = 1f;

        ElectricCableNode node = fromStart ? StartNode : EndNode;
        if (node != null) node.Flash();

        if (!BallBecomesSpark || Spark == null || !rider.TryGetComponent(out _ball)) return;

        _ball.BallRenderer.enabled = false;
        Spark.transform.position = _ball.BallMesh.position;
        Spark.enabled = true;
    }

    // The ball just left (jump, end of the cable, death...)
    public void EndRide(bool atTheEnd, float distance)
    {
        _readyTime = Time.time + ReenterDelay;
        _rider = null;
        ShowBall();

        if (!atTheEnd) return;

        bool isEnd = distance > Length * 0.5f;
        ElectricCableNode node = isEnd ? EndNode : StartNode;
        if (node != null) node.Flash();
        Arrived?.Invoke(isEnd);
    }

    // ------------------------------------------------------------------
    // USED BY HubCableLink
    // ------------------------------------------------------------------
    // The light runs along the cable: only its first units are drawn, with the charge at the tip
    public void DrawUpTo(float distance)
    {
        _drawn = Mathf.Clamp(distance, 0.1f, Length);
        _head = _drawn;
        _ride = 1f;
        SetLine(_line, _drawn);
        ApplyLook();
    }

    // The whole cable again (the charge at the tip fades out by itself)
    public void DrawAll()
    {
        if (_drawn < 0f) return;
        _drawn = -1f;
        SetLine(_line, -1f);
        ApplyLook();
    }

    // The same path on another line (the dead wire)
    public void CopyPathTo(LineRenderer line)
    {
        line.useWorldSpace = false;
        line.textureMode = LineTextureMode.Stretch;
        line.widthMultiplier = LineWidth;
        SetLine(line, -1f);
    }

    // ------------------------------------------------------------------
    // LOOK
    // ------------------------------------------------------------------
    private void ShowBall()
    {
        if (Spark != null) Spark.enabled = false;
        if (_ball == null) return;

        // (after a death, BallVisuals hides the ball again in the same frame)
        _ball.BallRenderer.enabled = true;
        _ball = null;
    }

    // after the motor and Cinemachine: the ball is at its smooth position
    private void LateUpdate()
    {
        if (!Application.isPlaying) return;

        if (_rider != null)
        {
            _head = Mathf.MoveTowards(_head, _rider.CableDistance, CruiseSpeed * 1.5f * Time.deltaTime);

            if (_ball != null)
            {
                Spark.transform.position = _ball.BallMesh.position;
                if (FaceCamera) ElectricCableNode.TurnToCamera(Spark.transform);
            }
        }
        else if (_drawn >= 0f)
        {
            return;   // DrawUpTo has already done it
        }
        else if (_ride > 0f)
        {
            _ride = Mathf.Max(0f, _ride - Time.deltaTime * 4f);   // the light dies in a quarter of a second
        }
        else
        {
            return;   // nobody inside: nothing to do
        }

        ApplyLook();
    }

    private void ApplyLook()
    {
        if (_line == null || _block == null) return;

        _line.GetPropertyBlock(_block);
        _block.SetFloat(HeadId, _head);
        _block.SetFloat(RideId, _ride);
        _block.SetFloat(LengthId, Mathf.Max(_drawn >= 0f ? _drawn : Length, 0.1f));
        _block.SetFloat(WidthId, LineWidth);
        _line.SetPropertyBlock(_block);
    }

#if UNITY_EDITOR
    // Select the cable: its length, the ride time, and a RED ball on a node that is buried in a wall
    private void OnDrawGizmosSelected()
    {
        if (_path.Count < 2) return;

        DrawNodeCheck(_path[0]);
        DrawNodeCheck(_path[_path.Count - 1]);

        Handles.Label(transform.TransformPoint(_path[0]) + Vector3.up * (NodeSize * 0.5f + 0.5f),
            Length.ToString("0.0") + " u, " + (RideTime > 0f ? RideTime : Length / Speed).ToString("0.00") + " s");
    }

    private void DrawNodeCheck(Vector3 localPoint)
    {
        Vector3 point = transform.TransformPoint(localPoint);
        bool buried = Physics.CheckSphere(point, 0.4f, ~0, QueryTriggerInteraction.Ignore);

        Gizmos.color = buried ? Color.red : new Color(1f, 0.9f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(point, NodeSize * 0.4f);

        if (buried)
            Handles.Label(point, "In a wall: the ball needs free space here");
    }
#endif
}
