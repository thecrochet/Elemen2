using UnityEngine;

// The hole of a hub race: roll to its edge and the race card opens. To open it again, roll away and come back.
// It shows once the HubLock of its world is revealed. The object stays active; only "Visual" is switched on and off.
// The floor is not cut and nothing here touches the ball: the depth is drawn by HubRaceHole.shader.
//
// Like GravityShaft, it checks every frame if the ball is over it instead of using trigger events:
// a teleport, a respawn or a frozen game can never leave it in a wrong state.
public class HubRacePortal : MonoBehaviour
{
    public HubRaceData Data;
    [Tooltip("The look (a child), off until the world is open and during a race.")]
    public GameObject Visual;
    [Tooltip("Where the ball stands after LEAVE (a child, outside the radius).")]
    public Transform LeavePoint;
    [Tooltip("The card opens when the ball is closer than this to the middle (a little more than Near Size: at the edge).")]
    [Min(0.5f)] public float Radius = 2.5f;
    [Tooltip("Only while the ball is lower than this above the floor.")]
    [Min(0.5f)] public float Height = 2.5f;
    [Tooltip("Found by itself (Data > Lock Id) if empty.")]
    public HubLock Lock;

    [Header("The hole")]
    [Tooltip("Its radius when nobody is near.")]
    [Min(0.1f)] public float RestSize = 1.6f;
    [Tooltip("Its radius when the ball is there.")]
    [Min(0.1f)] public float NearSize = 2.2f;
    [Tooltip("It breathes: its radius changes by this much (units).")]
    [Min(0f)] public float Breath = 0.09f;
    [Tooltip("Seconds of one breath.")]
    [Min(0.1f)] public float BreathTime = 4f;
    [Tooltip("It wakes up when the ball is closer than this.")]
    [Min(0.5f)] public float NearDistance = 8f;
    [Tooltip("The spirals turn: degrees per second when nobody is near, and when the ball is there.")]
    public Vector2 Spin = new Vector2(22f, 130f);
    [Tooltip("The fire flows into the dark: speed when nobody is near, and when the ball is there.")]
    public Vector2 Flow = new Vector2(0.45f, 1.8f);
    [Tooltip("How fast it wakes up and calms down (bigger = faster).")]
    [Min(0.1f)] public float Smoothing = 3f;
    [Tooltip("Seconds to open when it shows (its world opens).")]
    [Min(0.05f)] public float OpenTime = 0.5f;

    // HubRace hides it during a race
    public bool Hidden { get; set; }

    // true = HubRace moves the hole itself (the suck-in, the throw)
    public bool Scripted { get; set; }
    public HubRaceHole Hole { get; private set; }

    private bool _inside;
    private float _wake;   // 0 = calm, 1 = the ball is there

    private void Awake()
    {
        Renderer look = Visual != null ? Visual.GetComponent<Renderer>() : null;
        if (look != null) Hole = new HubRaceHole(look) { Open = 0f };
    }

    private void Start()
    {
        if (Data == null || Hole == null)
        {
            Debug.LogWarning("HubRacePortal: Data or Visual is empty.", this);
            enabled = false;
            return;
        }

        if (Lock == null)
        {
            foreach (HubLock hubLock in FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hubLock.Id == Data.LockId) Lock = hubLock;
        }

        if (Lock == null) Debug.LogWarning("HubRacePortal: no HubLock with the Id '" + Data.LockId + "', the race stays closed.", this);
        Show();
    }

    private bool Show()
    {
        bool shown = !Hidden && Lock != null && Lock.IsRevealed;
        if (Visual != null && Visual.activeSelf != shown) Visual.SetActive(shown);
        return shown;
    }

    private void Update()
    {
        HubRace race = HubRace.Instance;
        bool shown = Show();
        if (race == null || race.Player == null) return;

        Vector3 from = race.Player.BallCenterPosition - transform.position;
        bool inside = from.y > -0.5f && from.y < Height && from.x * from.x + from.z * from.z < Radius * Radius;

        // came in while it could not open (an unlock shot...): it waits for the next time, it never opens by itself
        bool entered = inside && !_inside;
        _inside = inside;
        if (entered && shown) race.OpenOffer(this);
        if (shown && !Scripted) Live(from.magnitude, Time.deltaTime);
    }

    // after HubRace has moved it
    private void LateUpdate()
    {
        if (Visual != null && Visual.activeInHierarchy) Hole.Draw();
    }

    private void Live(float distance, float dt)
    {
        float near = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01((distance - Radius) / Mathf.Max(NearDistance - Radius, 0.1f)));
        _wake = Mathf.Lerp(_wake, near, 1f - Mathf.Exp(-Smoothing * dt));

        Hole.Radius = Mathf.Lerp(RestSize, NearSize, _wake) + Breath * (1f - 0.6f * _wake) * Mathf.Sin(Time.time * Mathf.PI * 2f / BreathTime);
        Hole.Near = _wake;
        Hole.Open = Mathf.MoveTowards(Hole.Open, 1f, dt / OpenTime);
        Hole.Pull = 0f;
        Hole.Flash = 0f;
        Hole.Turn(Mathf.Lerp(Spin.x, Spin.y, _wake) * dt, Mathf.Lerp(Flow.x, Flow.y, _wake) * dt);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Data != null ? Data.Color : Color.white;
        Gizmos.DrawWireCube(transform.position + Vector3.up * Height * 0.5f, new Vector3(Radius * 2f, Height, Radius * 2f));
        if (LeavePoint != null) Gizmos.DrawWireSphere(LeavePoint.position + Vector3.up * 0.5f, 0.5f);
    }
}

// Sends the shape and the movement of ONE hole to HubRaceHole.shader (the hole of the portal, and the one in the sky). No garbage.
public sealed class HubRaceHole
{
    public float Radius = 1.6f;
    public float Open = 1f;        // 1 = a circle, then an eye that closes (0.4), a bright line (0.25), 0 = gone
    public float Near;             // 0 to 1: the embers are pulled in
    public float Flash;            // how bright the line gets when it closes (0 = Flashes OFF)
    public float Pull;             // the edge is stretched toward PullToward: 0.5 = half a radius farther
    public Vector3 PullToward = Vector3.forward;

    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int MotionId = Shader.PropertyToID("_Motion");
    private static readonly int PullId = Shader.PropertyToID("_Pull");

    private const float Line = 0.25f;   // Open when the eye is shut

    private readonly Renderer _renderer;
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    private float _spin, _flow;

    public HubRaceHole(Renderer renderer)
    {
        _renderer = renderer;
    }

    public void Turn(float degrees, float flow)
    {
        _spin = Mathf.Repeat(_spin + degrees * Mathf.Deg2Rad, Mathf.PI * 8f);   // 4 turns: the embers use a quarter of it
        _flow += flow;
    }

    public void Draw()
    {
        if (_renderer == null) return;

        float shut = Mathf.Clamp01((1f - Open) / (1f - Line));     // circle to line
        float gone = Mathf.Clamp01((Line - Open) / Line);          // line to nothing
        float wide = Radius * (1f - gone);
        float high = Radius * Mathf.Lerp(1f, 0.012f, Mathf.SmoothStep(0f, 1f, shut));
        float round = Mathf.Lerp(2f, 1.05f, Mathf.Clamp01(shut * 2f));
        float flash = Flash * Mathf.Clamp01(1f - Mathf.Abs(Open - Line) / 0.22f);

        _block.SetVector(ShapeId, new Vector4(wide, high, round, flash));
        _block.SetVector(MotionId, new Vector4(_spin, _flow, Near, 1f));
        _block.SetVector(PullId, new Vector4(PullToward.x, PullToward.z, Pull, 1f - Mathf.Clamp01(shut * 1.4f)));
        _renderer.SetPropertyBlock(_block);
    }
}
