#if false   // SWITCHED OFF (step R1): replaced by HubRing. Nothing uses this file any more, it can be deleted.
using Unity.Cinemachine;
using UnityEngine;

// HubCableLink: one fast travel cable of the hub. It switches an ElectricCable on when its race is won.
//
//   HIDDEN  its world is not revealed yet (same rule as the race vortex), or a race is running
//   DEAD    a thin grey wire, nothing catches the ball
//   WAKING  once, when the player is back in the hub after winning: the first node lights up, a pulse runs to the other end,
//           and the cable is gold behind it. The controls stay on.
//   LIT     the ball that jumps into a node rides to the other end
//
// Race empty = always on (the skin shop). The START of the cable is the world, its END is the lobby.
// The ride itself is in ElectricCable and CC_ELEMENTO (state Cable). Made by Elemento > Hub > Build Fire Cable.
[DefaultExecutionOrder(100)]   // after HubRace: hidden in the same frame as the race starts
[DisallowMultipleComponent]
public class HubCableLink : MonoBehaviour
{
    [Header("What lights it")]
    [Tooltip("The race that must be won. Empty = always on.")]
    public HubRaceData Race;
    [Tooltip("Nothing is shown before this lock is revealed. Found by itself (Race > Lock Id) if empty.")]
    public HubLock Lock;

    [Header("Parts (filled by the builder)")]
    public ElectricCable Cable;
    [Tooltip("The grey wire (a Line Renderer): it copies the path of the cable when the game starts.")]
    public LineRenderer DeadWire;
    [Tooltip("On the floor at the start of the cable: a fall after a ride to this end comes back here.")]
    public Transform StartReturn;
    [Tooltip("The same, at the end of the cable.")]
    public Transform EndReturn;

    [Header("Dead look")]
    [ColorUsage(false, true)] public Color DeadColor = new Color(0.3f, 0.32f, 0.36f);
    [Tooltip("Brightness of the dead wire.")]
    [Range(0f, 1f)] public float DeadLight = 0.8f;

    [Header("Waking up (once)")]
    [Tooltip("Seconds after the ball is back on the floor.")]
    [Min(0f)] public float WakeDelay = 0.8f;
    [Tooltip("Seconds for the light to run to the other end.")]
    [Min(0.1f)] public float WakeTime = 2f;

    [Header("Camera during the ride")]
    [Tooltip("How fast it turns behind the ball (bigger = faster). 0 = it is left alone.")]
    [Min(0f)] public float CameraTurn = 4f;

    private enum Power { Dead, Waking, Lit }
    private Power _power;
    private float _wake;             // seconds, below 0 = still waiting
    private bool _shown;
    private bool _raced;             // a race has started: look at the save again when it is over
    private int _arrived;            // 1 = at the start, 2 = at the end: handled in the next Update

    private HubRacePortal[] _portals = new HubRacePortal[0];
    private CC_ELEMENTO _player;
    private CinemachineOrbitalFollow _orbit;
    private Vector3 _way;            // flat, from the start to the end
    private Collider _startZone, _endZone;
    private LineRenderer _line;
    private bool _ready;

    private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
    private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
    private static readonly int TubeLightId = Shader.PropertyToID("_TubeLight");
    private static readonly int ArcLightId = Shader.PropertyToID("_ArcLight");
    private static readonly int PulseLightId = Shader.PropertyToID("_PulseLight");
    private static readonly int LengthId = Shader.PropertyToID("_Length");
    private static readonly int WidthId = Shader.PropertyToID("_RibbonWidth");

    public bool IsLit => _power == Power.Lit;
    public bool IsWaking => _power == Power.Waking && _wake >= 0f;
    public bool IsShown => _shown;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void OnEnable()
    {
        if (Cable != null) Cable.Arrived += OnArrived;
    }

    private void OnDisable()
    {
        if (Cable != null) Cable.Arrived -= OnArrived;
    }

    private void Start()
    {
        if (Cable == null || Cable.StartNode == null || Cable.EndNode == null || DeadWire == null)
        {
            Debug.LogWarning("HubCableLink '" + name + "': the cable, a node or the dead wire is missing.", this);
            enabled = false;
            return;
        }

        if (Race != null && Lock == null)
        {
            foreach (HubLock hubLock in FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hubLock.Id == Race.LockId) Lock = hubLock;

            if (Lock == null) Debug.LogWarning("HubCableLink '" + name + "': no HubLock with the Id '" + Race.LockId + "', the cable stays hidden.", this);
        }

        _portals = FindObjectsByType<HubRacePortal>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _player = FindFirstObjectByType<CC_ELEMENTO>();
        if (_player != null && _player.PlayerCamera != null) _player.PlayerCamera.TryGetComponent(out _orbit);

        _line = Cable.GetComponent<LineRenderer>();
        _startZone = Cable.StartNode.GetComponent<Collider>();
        _endZone = Cable.EndNode.GetComponent<Collider>();
        _way = Vector3.ProjectOnPlane(Cable.EndNode.transform.position - Cable.StartNode.transform.position, Vector3.up).normalized;

        PaintDeadWire();

        // won before (or no race): lit at once, no animation
        _power = Race == null || Race.HasBest ? Power.Lit : Power.Dead;
        _shown = CanShow(false);
        _ready = true;
        Apply();
    }

    private void PaintDeadWire()
    {
        Cable.CopyPathTo(DeadWire);

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor(ColorAId, DeadColor);
        block.SetColor(ColorBId, DeadColor);
        block.SetFloat(TubeLightId, DeadLight);
        block.SetFloat(ArcLightId, 0f);
        block.SetFloat(PulseLightId, 0f);
        block.SetFloat(LengthId, Mathf.Max(Cable.Length, 0.1f));
        block.SetFloat(WidthId, Cable.LineWidth);
        DeadWire.SetPropertyBlock(block);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_ready) return;

        bool racing = Racing();
        bool shown = CanShow(racing);

        if (racing) _raced = true;
        else if (_raced)
        {
            // back in the hub, the ball is on the floor. The save is only read here, never every frame.
            _raced = false;
            if (_power == Power.Dead && Race != null && Race.HasBest)
            {
                _power = Power.Waking;
                _wake = -WakeDelay;
            }
        }

        if (shown != _shown)
        {
            _shown = shown;

            // a new race started in the middle of the animation: it was seen, it does not play twice
            if (!shown && _power == Power.Waking) FinishWake();
            else Apply();
        }

        if (_power == Power.Waking && _shown) Wake(Time.deltaTime);
        if (_arrived != 0) KeepArrival();
        if (Cable.IsRidden) TurnCamera(Time.deltaTime);
    }

    // From the suck-in until the ball thrown out by LEAVE has landed (the race is already Off then, but its portal is still moved by it)
    private bool Racing()
    {
        HubRace race = HubRace.Instance;
        if (race != null && race.State != HubRace.RaceState.Off) return true;

        for (int i = 0; i < _portals.Length; i++)
            if (_portals[i] != null && _portals[i].Scripted) return true;

        return false;
    }

    private bool CanShow(bool racing)
    {
        return !racing && (Race == null || (Lock != null && Lock.IsRevealed));
    }

    // ------------------------------------------------------------------
    // WAKING UP
    // ------------------------------------------------------------------
    private void Wake(float dt)
    {
        bool waited = _wake < 0f;
        _wake += dt;
        if (_wake < 0f) return;

        if (waited)
        {
            Cable.DrawUpTo(0f);
            Apply();
            Cable.StartNode.Flash();   // (nothing when Flashes is OFF)
            Sfx.PlayAt(SfxType.CableEnter, Cable.StartNode.transform.position);
        }

        if (_wake >= WakeTime)
        {
            FinishWake();
            Cable.EndNode.Flash();
            return;
        }

        // it starts softly, then runs
        float t = _wake / WakeTime;
        Cable.DrawUpTo(Cable.Length * t * t * (3f - 2f * t));
    }

    private void FinishWake()
    {
        _power = Power.Lit;
        Cable.DrawAll();
        Apply();
    }

    // What is drawn and what catches the ball
    private void Apply()
    {
        bool lit = _power == Power.Lit;
        bool waking = IsWaking;

        _line.enabled = _shown && (lit || waking);
        DeadWire.enabled = _shown && !lit;

        Cable.StartNode.SetDead(!lit && !waking, DeadColor);
        Cable.EndNode.SetDead(!lit, DeadColor);
        ShowNode(Cable.StartNode, _startZone, lit);
        ShowNode(Cable.EndNode, _endZone, lit);
    }

    private void ShowNode(ElectricCableNode node, Collider zone, bool lit)
    {
        if (node.Picture != null) node.Picture.enabled = _shown;
        if (zone != null) zone.enabled = _shown && lit;
    }

    // ------------------------------------------------------------------
    // THE RIDE
    // ------------------------------------------------------------------
    private void OnArrived(bool atEnd)
    {
        _arrived = atEnd ? 2 : 1;   // we are inside the movement of the ball here: wait for the next Update
    }

    // like a checkpoint: what was done so far is kept, and a later fall comes back to this end of the cable
    private void KeepArrival()
    {
        Transform point = _arrived == 2 ? EndReturn : StartReturn;
        _arrived = 0;

        RespawnManager respawn = RespawnManager.Instance;
        if (respawn == null || point == null) return;

        respawn.CommitAll();
        respawn.SetReturnPoint(point.position, point.rotation);
    }

    // The camera of the hub does not come back behind the ball by itself.
    // (Its horizontal axis is a turn to add, it goes back to 0 at each frame: Lazy Follow. The same way as HubRace.TurnToHatch.)
    private void TurnCamera(float dt)
    {
        if (_orbit == null || CameraTurn <= 0f || dt <= 0f) return;

        Vector3 ahead = Vector3.ProjectOnPlane(_player.PlayerCamera.State.GetFinalOrientation() * Vector3.forward, Vector3.up);
        Vector3 way = Cable.TowardEnd ? _way : -_way;
        _orbit.HorizontalAxis.Value += Vector3.SignedAngle(ahead, way, Vector3.up) * (1f - Mathf.Exp(-CameraTurn * dt));
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.8f);
        if (StartReturn != null) Gizmos.DrawWireSphere(StartReturn.position + Vector3.up * 0.5f, 0.5f);
        if (EndReturn != null) Gizmos.DrawWireSphere(EndReturn.position + Vector3.up * 0.5f, 0.5f);
    }
#endif
}

#endif
