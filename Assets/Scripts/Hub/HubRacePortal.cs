using UnityEngine;

// The hole of a hub race: roll to its edge and the race card opens. To open it again, roll away and come back.
// It shows once the HubLock of its world is revealed. The object stays active; only "Visual" is switched on and off.
// The floor is not cut and nothing here touches the ball: the depth is drawn by HubRaceHole.shader.
//
// Like GravityShaft, it checks every frame if the ball is over it instead of using trigger events:
// a teleport, a respawn or a frozen game can never leave it in a wrong state.
//
// THE HATCH: once the atom of the race is owned, a metal iris shuts the hole, with the atom as its lock. The race can still be played:
//   the ball comes near   the lock goes up, the blades open to about half (_near)
//   BREACH                they are torn open (_tear), then HubRace plays the suck-in
//   LEAVE                 HubRace calls Shut(): the first time it is the sealing (_seal), later a simple shut
// It only draws. Every movement goes on from where the last one was, so it can be cut at any moment.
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

    [Header("The hatch (the atom of the race is owned)")]
    [Tooltip("The iris, a child of Visual (made by Elemento > Hub > Build Races).")]
    public Renderer Iris;
    [Tooltip("The atom of the lock, a child of Visual.")]
    public Renderer Sign;
    [Tooltip("How far the blades open when the ball is near (1 = all the way).")]
    [Range(0.1f, 0.9f)] public float HalfOpen = 0.5f;
    [Tooltip("Seconds to open to half, and to go back. It starts at Near Distance.")]
    [Min(0.05f)] public float HalfTime = 0.5f;
    [Tooltip("The ball must go this much farther than Near Distance before it shuts again.")]
    [Min(0f)] public float NearMargin = 0.7f;
    [Tooltip("The atom goes up this much.")]
    [Min(0f)] public float SignRise = 1.7f;
    [Tooltip("The atom turns: degrees per second.")]
    public float SignSpin = 45f;
    [Tooltip("BREACH: seconds to tear the blades open, before the suck-in.")]
    [Min(0.05f)] public float BreachTime = 0.25f;
    [Tooltip("LEAVE with a race already sealed: seconds to shut.")]
    [Min(0.05f)] public float ShutTime = 0.5f;
    [Tooltip("The sealing (the first LEAVE with the atom): seconds in all.")]
    [Min(0.2f)] public float SealTime = 1.2f;
    [Tooltip("The ring of light of the sealing runs this far over the floor.")]
    [Min(0f)] public float RingSize = 9f;
    [Tooltip("Its light. A third of it when Flashes is OFF.")]
    [Range(0f, 3f)] public float RingLight = 0.9f;
    [Tooltip("Flash of the seams when the blades slam shut or are torn open. Always 0 when Flashes is OFF in the Options.")]
    [Range(0f, 6f)] public float SeamFlash = 2f;

    // HubRace hides it during a race
    public bool Hidden { get; set; }

    // true = HubRace moves the hole itself (the suck-in, the throw)
    public bool Scripted { get; set; }
    public HubRaceHole Hole { get; private set; }

    private bool _inside;
    private float _wake;   // 0 = calm, 1 = the ball is there

    // the atom is owned: the hatch is there
    public bool Sealed { get; private set; }

    private HubRaceHatch _hatch;
    private float _near;           // 0 = shut, 1 = half open
    private float _tear;           // 1 = wide open: nothing left to see
    private float _seal = -1f;     // the sealing: 0 to 1, -1 = not running
    private float _inLine;         // the blocks of the rim: 1 = a clean ring
    private float _lit;            // the atom of the lock, from the nucleus outward
    private float _flash;
    private bool _awake;           // the ball is near
    private bool _asleep;          // just shut behind the ball: it waits until the ball goes away
    private bool _slam;            // the blades still have to hit

    private void Awake()
    {
        Renderer look = Visual != null ? Visual.GetComponent<Renderer>() : null;
        if (look != null) Hole = new HubRaceHole(look) { Open = 0f };
        if (Iris != null && Sign != null) _hatch = new HubRaceHatch(Iris, Sign);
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

        if (AtomOwned && _hatch != null)
        {
            Sealed = true;
            _inLine = _lit = 1f;
            Hole.Open = 1f;
            Hole.Radius = NearSize;
        }
        DrawHatch(0f);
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
        if (!shown || Scripted) return;
        if (Sealed) LiveSealed(from.magnitude, Time.deltaTime);
        else Live(from.magnitude, Time.deltaTime);
    }

    // after HubRace has moved it
    private void LateUpdate()
    {
        if (Visual == null || !Visual.activeInHierarchy) return;
        Hole.Draw();
        if (Sealed) _hatch.Draw();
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

    // ------------------------------------------------------------------
    // THE HATCH
    // ------------------------------------------------------------------
    private bool AtomOwned => Data != null && NoteLibrary.IsRecovered(Data.NoteNumber);

    private const float SealBlades = 0.35f, SealHit = 0.55f;   // parts of Seal Time: the blades start to move, they hit

    // HubRace, before the suck-in and while the ball is thrown out: 1 = wide open
    public void Tear(float amount)
    {
        if (!Sealed) return;
        if (_seal >= 0f || (_tear <= 0f && amount > 0f && amount < 1f)) _flash = GameSettings.Flashes ? 1f : 0f;
        _seal = -1f;
        _slam = false;
        _tear = Mathf.Max(_tear, Mathf.Clamp01(amount) * Mathf.Clamp01(amount));
        if (amount >= 1f) _near = 0f;
        DrawHatch(Time.deltaTime);
    }

    // HubRace, when the ball is out. true = the sealing: the first time with the atom
    public bool Shut()
    {
        if (_hatch == null || !AtomOwned) return false;

        bool first = !Sealed;
        Sealed = true;
        _near = 0f;
        _tear = 1f;
        _awake = false;
        _asleep = _slam = true;
        if (first) _seal = _inLine = _lit = 0f;
        DrawHatch(0f);
        return first;
    }

    private void LiveSealed(float distance, float dt)
    {
        if (distance > NearDistance + NearMargin || distance < Radius + 1f) _asleep = false;
        bool near = !_asleep && _seal < 0f && distance < NearDistance + (_awake ? NearMargin : 0f);
        if (near && !_awake) Sfx.PlayAt(SfxType.RaceHatchOpen, transform.position);
        _awake = near;
        _near = Mathf.MoveTowards(_near, near ? 1f : 0f, dt / HalfTime);

        if (_seal >= 0f)
        {
            // the blocks, the blades, then the atom
            _seal += dt / SealTime;
            float slam = Mathf.Clamp01((_seal - SealBlades) / (SealHit - SealBlades));
            _inLine = Mathf.Clamp01(_seal / SealHit);
            _tear = 1f - slam * slam * slam;
            _lit = Mathf.Clamp01((_seal - SealHit) / (1f - SealHit));
        }
        else
        {
            _tear = Mathf.MoveTowards(_tear, 0f, dt / ShutTime);
            _inLine = Mathf.MoveTowards(_inLine, 1f, dt / 0.3f);
            _lit = Mathf.MoveTowards(_lit, 1f, dt / 0.3f);
        }

        if (_slam && _tear <= 0f)
        {
            _slam = false;
            if (_seal >= 0f && GameSettings.Flashes) _flash = 1f;
            Sfx.Play(SfxType.RaceHatchShut);
        }

        DrawHatch(dt);
        Hole.Radius = Mathf.Lerp(Hole.Radius, NearSize, 1f - Mathf.Exp(-12f * dt));
        Hole.Near = Mathf.SmoothStep(0f, 1f, _near);
        Hole.Open = Mathf.MoveTowards(Hole.Open, 1f, dt / OpenTime);
        Hole.Pull = 0f;
        Hole.Flash = 0f;
        Hole.Turn(Mathf.Lerp(Spin.x, Spin.y, Hole.Near) * dt, Mathf.Lerp(Flow.x, Flow.y, Hole.Near) * dt);
        if (_seal >= 1f) _seal = -1f;
    }

    // what everything above looks like
    private void DrawHatch(float dt)
    {
        if (_hatch == null) return;
        Iris.enabled = Sealed && (_tear < 1f || _seal >= 0f);
        Sign.enabled = Sealed && _tear < 1f && _lit > 0f;
        if (!Sealed) return;

        float up = Mathf.SmoothStep(0f, 1f, _near), closed = 1f - _tear;
        _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.35f);
        _hatch.Radius = NearSize;
        _hatch.Opening = Mathf.Lerp(HalfOpen * up, 1f, _tear);
        _hatch.Seams = Mathf.Max(up, _tear);
        _hatch.Flash = _flash * _flash * SeamFlash;
        _hatch.Rise = SignRise * up;
        _hatch.Standing = up;
        _hatch.Turn = Mathf.Repeat(_hatch.Turn + SignSpin * Mathf.Deg2Rad * up * dt, Mathf.PI * 4f);   // 2 turns: the electrons use 2.5 of it
        _hatch.Lit = _lit;
        _hatch.Light = closed * closed * closed;

        float ring = _seal >= 0f ? Mathf.Clamp01((_seal - SealHit) / (1f - SealHit)) : 0f;
        _hatch.Ring = Mathf.Lerp(NearSize, RingSize, 1f - (1f - ring) * (1f - ring));
        _hatch.RingLight = ring > 0f ? RingLight * (1f - ring) * (GameSettings.Flashes ? 1f : 0.33f) : 0f;

        // shut: no fire on the floor, no embers
        Hole.InLine = _inLine;
        Hole.Hidden = 1f - Mathf.Clamp01(_hatch.Opening / HalfOpen);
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
    public float InLine;           // the hatch: the blocks of the rim, 0 = broken, 1 = a clean ring
    public float Hidden;           // the hatch: 1 = no fire and no embers outside of the hole

    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int MotionId = Shader.PropertyToID("_Motion");
    private static readonly int PullId = Shader.PropertyToID("_Pull");
    private static readonly int SealedId = Shader.PropertyToID("_Sealed");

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
        _block.SetVector(SealedId, new Vector4(InLine, Hidden, 0f, 0f));
        _renderer.SetPropertyBlock(_block);
    }
}

// The same for the hatch: sends its shape to HubRaceHatch.shader. No garbage.
public sealed class HubRaceHatch
{
    public float Radius = 2.2f;
    public float Opening;          // 0 = shut, 1 = the blades are gone
    public float Seams;            // 0 = dim, 1 = lit
    public float Flash;
    public float Rise;             // the atom: how high, 0 = engraved to 1 = standing, how far it has turned (radians)
    public float Standing;
    public float Turn;
    public float Lit;              // 0 to 1, from the nucleus outward
    public float Light;
    public float Ring;             // the ring on the floor: its radius and its light
    public float RingLight;

    private static readonly int IrisId = Shader.PropertyToID("_Iris");
    private static readonly int SignId = Shader.PropertyToID("_Sign");
    private static readonly int LookId = Shader.PropertyToID("_Look");

    private readonly Renderer _iris, _sign;
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

    public HubRaceHatch(Renderer iris, Renderer sign)
    {
        _iris = iris;
        _sign = sign;
    }

    public void Draw()
    {
        _block.SetVector(IrisId, new Vector4(Radius, Opening, Seams, Flash));
        _block.SetVector(SignId, new Vector4(Rise, Standing, Turn, Lit));
        _block.SetVector(LookId, new Vector4(1f - Mathf.Clamp01(Opening * 7f), Light, Ring, RingLight));   // the plate of the lock leaves first
        _iris.SetPropertyBlock(_block);
        _sign.SetPropertyBlock(_block);
    }
}
