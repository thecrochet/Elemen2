using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.Events;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A power switch: a solid cube (1 x 1 by default). The ball hits it, and every SwitchBlock with the same "Group" changes.
//
//   HIT      Step on it, dash into it, or ground pound it: three ticks, use one or several.
//   AGAIN    a new hit turns it off again (Can Turn Off). The ball must leave the cube first: standing on it is ONE hit,
//            and the little bounce after a ground pound does not count as a second one.
//   LINK     by name: the switch and its blocks carry the same Group (A, B, C...). Nothing to drag, so a level rebuilt
//            from its table keeps its links. Switches with the same Group are ONE switch in several places: they flip together.
//   DEATH    a real death brings back the state of the last checkpoint (or of the start).
//            The Aether rewind does not call ResetObject, so the switch keeps its state: hit it, almost die, rewind.
//            It does not ask if the ball is alive: a hit in the same moment as a hazard still counts.
//   LINE     one circuit line per block, made when the level loads. The light runs from the switch to the block,
//            and the block changes when it arrives (never later than Max Travel Time).
//
// It is always ONE box tall. For a wider switch, change Size X on the Neon Block component (never the Scale).
// "Put On The Floor" in the Inspector drops it onto the ground below.
//
// STRUCTURE (menu GameObject > Elemento > Interactables > Switch and Blocks)
//   PowerSwitch       this script + Neon Block + Box Collider (solid)
//    +- Visual        the cube (M_Level_Switch)
//    +- Face          a Quad just in front (M_Switch_Icon): outline and power symbol
//    +- LineTemplate  a disabled Line Renderer (M_Switch_Line), copied once per block
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(NeonBlock), typeof(BoxCollider))]
public class PowerSwitch : MonoBehaviour, IResettable
{
    [Header("Switch")]
    [Tooltip("The name of the link. Every Switch Block with the same Group obeys this switch.")]
    public string Group = "A";

    [Tooltip("The ball lands or rolls on top of it (under it when gravity is flipped).")]
    public bool HitByStep = true;

    [Tooltip("The ball dashes into it, from any side.")]
    public bool HitByDash = true;

    [Tooltip("The ball ground pounds it.")]
    public bool HitByGroundPound = true;

    [Tooltip("ON = hitting it again turns it off. OFF = the first hit is final (until a death).")]
    public bool CanTurnOff = true;

    [Header("Circuit line")]
    public bool ShowLine = true;

    [Tooltip("The line first goes up this far, then across, then to the block. Negative = down. 0 = straight across.")]
    public float LineRise = 3f;

    [Tooltip("How fast the light runs along the line, in units per second.")]
    [Min(1f)] public float LineSpeed = 60f;

    [Tooltip("The blocks never change later than this many seconds after the hit, even at the end of a long line.")]
    [Range(0f, 1f)] public float MaxTravelTime = 0.35f;

    [Tooltip("Depth of the line. The ball is at 0: a positive number puts the line behind it.")]
    public float LineZ = 0.6f;

    [Tooltip("Size of the 45 degree corners, in units.")]
    [Min(0f)] public float CornerSize = 1f;

    [Header("Feedback")]
    public SfxType HitSound = SfxType.RechargeUse;
    public SfxType OffSound = SfxType.RechargeReturn;

    [Tooltip("How far the picture sinks at a hit, in units. The collider does not move.")]
    [Range(0f, 0.4f)] public float PressDepth = 0.12f;
    [Range(0f, 1f)] public float FlashTime = 0.35f;

    [Tooltip("Optional: called each time it turns on (a light, a music layer...).")]
    public UnityEvent OnSwitchedOn;
    public UnityEvent OnSwitchedOff;

    [Header("Links (made by the builder)")]
    [Tooltip("The Quad with the M_Switch_Icon material (a child, no collider).")]
    public Renderer Face;

    [Tooltip("A disabled Line Renderer with the M_Switch_Line material. It is copied once per block when the level loads.")]
    public LineRenderer LineTemplate;

    public bool IsOn { get; private set; }

    // One block and its line
    private class Link
    {
        public SwitchBlock Block;
        public LineRenderer Line;
        public float Length;
        public float Speed;       // units per second on this line
        public float ArriveTime;  // seconds after the hit
        public bool Reached;      // what the block was told last: on or off
    }

    private static readonly int OnId = Shader.PropertyToID("_On");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int HeadId = Shader.PropertyToID("_Head");
    private static readonly int LengthId = Shader.PropertyToID("_Length");
    private static readonly int WidthId = Shader.PropertyToID("_RibbonWidth");

    private static readonly int TailId = Shader.PropertyToID("_Tail");
    private static readonly int HalfSizeId = Shader.PropertyToID("_HalfSize");
    private static readonly int QuadSizeId = Shader.PropertyToID("_QuadSize");

    // Room around the cube for the glow of the Face
    private const float FaceMargin = 0.6f;

    // The ball touches the cube when it is closer than this, and has left it when it is further than Leave Gap
    private const float TouchGap = 0.08f;
    private const float LeaveGap = 0.25f;

    // A dash or a slam may end in the very step that touches the cube, so it is remembered a little longer (seconds)
    private const float MoveMemory = 0.05f;

    private readonly List<PowerSwitch> _partners = new List<PowerSwitch>();   // same Group, this one included
    private readonly List<Link> _links = new List<Link>();
    private MaterialPropertyBlock _look;
    private bool _savedOn;
    private bool _travelling;   // the light is still running toward at least one block
    private float _time;        // seconds since the hit
    private bool _armed = true;     // the ball left the cube since the last hit
    private bool _skipLanding;      // a slam hit us: the landing of its bounce is not a new hit
    private float _dashTime = -10f; // when the ball was last seen dashing / slamming
    private float _slamTime = -10f;
    private Vector3 _pressDirection;
    private NeonBlock _neon;
    private BoxCollider _box;
    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _ball;
    private float _flash;       // 1 at the hit, then falls to 0

    private void Awake()
    {
        if (!Find()) return;
        KeepOneTall();
        _neon.Apply();   // the collider has its size, whichever script wakes up first
        Fit(Vector3.zero);
    }

    // false = a switch of the first version (no cube yet): the builder menu updates its prefab
    private bool Find()
    {
        _look ??= new MaterialPropertyBlock();
        if (_neon == null) _neon = GetComponent<NeonBlock>();
        if (_box == null) _box = GetComponent<BoxCollider>();
        return _neon != null && _box != null;
    }

    private void Start()
    {
        if (!Application.IsPlaying(gameObject)) return;

        if (!Find())
        {
            Debug.LogWarning("PowerSwitch '" + name + "' is the old version. Run GameObject > Elemento > Interactables > Switch and Blocks once to update the prefab.", this);
            enabled = false;
            return;
        }

        foreach (PowerSwitch other in FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None))
            if (SameGroup(Group, other.Group))
                _partners.Add(other);

        foreach (SwitchBlock block in FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
        {
            if (!SameGroup(Group, block.Group)) continue;

            Link link = new Link { Block = block };
            MakeLine(link);
            _links.Add(link);
            block.AddSwitch(this);
        }

        if (_links.Count == 0)
            Debug.LogWarning("PowerSwitch '" + name + "': no Switch Block has the Group \"" + Group + "\", so this switch does nothing.", this);

        DrawFace();
        DrawLines();

        // Register also saves the starting state right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // "a" and " A " are the same group
    public static bool SameGroup(string a, string b)
    {
        return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------
    // THE HIT
    // ------------------------------------------------------------------
    // Runs after the ball has moved (the KCC runs at -100). Computed from the ball itself, so a dash that stops
    // against the cube and a slam that ends on it are both seen, with nothing to add to the player.
    private void FixedUpdate()
    {
        if (!Application.IsPlaying(gameObject)) return;

        LookAtBall();
        Travel();
    }

    private void LookAtBall()
    {
        if (!FindBall()) return;

        CharacterState state = _player.CurrentState;
        if (state == CharacterState.Dashing) _dashTime = Time.fixedTime;
        if (_player.IsSlamming) _slamTime = Time.fixedTime;

        // carried by a barrel or a cable: it does not touch anything
        if (state == CharacterState.Held || state == CharacterState.Cable) return;

        CapsuleCollider capsule = _ball.Capsule;
        Bounds box = WorldBox;
        Vector3 center = _ball.TransientPosition + _ball.TransientRotation * capsule.center;
        center.z = box.center.z;
        float radius = Mathf.Max(capsule.radius, capsule.height * 0.5f);

        Vector3 away = center - box.ClosestPoint(center);
        float gap = away.magnitude - radius;

        if (gap > LeaveGap)
        {
            _armed = true;

            // beside the cube, not above it: the bounce of the slam is over
            Vector3 side = Vector3.ProjectOnPlane(away, _ball.CharacterUp);
            if (side.magnitude > radius) _skipLanding = false;
            return;
        }

        if (gap > TouchGap || !_armed) return;

        bool onTop = Vector3.Dot(away.normalized, _ball.CharacterUp) > 0.7f
                     && Vector3.Dot(_ball.Velocity, _ball.CharacterUp) < 0.1f;
        bool dash = Time.fixedTime - _dashTime <= MoveMemory;
        bool slam = onTop && Time.fixedTime - _slamTime <= MoveMemory;

        // the ball comes down from the bounce of its own slam
        if (_skipLanding && onTop && !dash && !slam)
        {
            _skipLanding = false;
            _armed = false;
            return;
        }

        bool hit = (HitByStep && onTop) || (HitByDash && dash) || (HitByGroundPound && slam);
        if (!hit) return;

        _armed = false;
        _skipLanding = slam;
        _pressDirection = away.sqrMagnitude > 0.0001f ? away.normalized * -1f : _ball.CharacterUp * -1f;
        Flip();
    }

    private bool FindBall()
    {
        if (_ball != null) return _ball.Capsule != null;

        _player = RespawnManager.Instance != null ? RespawnManager.Instance.Player : null;
        if (_player == null) _player = FindFirstObjectByType<CC_ELEMENTO>();
        return _player != null && _player.TryGetComponent(out _ball) && _ball.Capsule != null;
    }

    private void Flip()
    {
        if (IsOn && !CanTurnOff) return;

        bool on = !IsOn;
        Sfx.PlayAt(on ? HitSound : OffSound, transform.position);

        for (int i = 0; i < _partners.Count; i++)
            if (_partners[i] != null)
                _partners[i].TurnTo(on);

        if (on) OnSwitchedOn?.Invoke();
        else OnSwitchedOff?.Invoke();
    }

    private void TurnTo(bool on)
    {
        IsOn = on;
        _time = 0f;
        _travelling = true;
        _flash = 1f;
        DrawFace();
        DrawLines();
    }

    // The light runs to the blocks on the physics clock, so every retry is identical
    private void Travel()
    {
        if (!_travelling) return;

        _time += Time.fixedDeltaTime;
        _travelling = false;

        for (int i = 0; i < _links.Count; i++)
        {
            Link link = _links[i];
            if (link.Reached == IsOn) continue;

            if (_time >= link.ArriveTime)
            {
                link.Reached = IsOn;
                if (link.Block != null) link.Block.Refresh(false);
            }
            else
            {
                _travelling = true;
            }
        }

        DrawLines();
    }

    private void Update()
    {
        if (!Application.IsPlaying(gameObject))
        {
            // edit mode: the Face follows the size of the cube
            if (!Find()) return;
            KeepOneTall();
            Fit(Vector3.zero);
            DrawFace();
            return;
        }

        if (_flash <= 0f) return;

        _flash = FlashTime > 0f ? Mathf.Max(0f, _flash - Time.deltaTime / FlashTime) : 0f;
        Fit(_pressDirection * (PressDepth * _flash));
        DrawFace();
    }

    // Asked by a block: has the light of this switch reached you?
    public bool Powers(SwitchBlock block)
    {
        for (int i = 0; i < _links.Count; i++)
            if (_links[i].Block == block)
                return _links[i].Reached;

        return false;
    }

    // ------------------------------------------------------------------
    // SAVE / LOAD (see IResettable)
    // ------------------------------------------------------------------
    public void CommitState()
    {
        _savedOn = IsOn;
    }

    public void ResetObject()
    {
        IsOn = _savedOn;
        _travelling = false;
        _flash = 0f;
        _armed = true;
        _skipLanding = false;
        _dashTime = _slamTime = -10f;
        Fit(Vector3.zero);

        // two loops: a block shared by two switches must see the final state of this one
        for (int i = 0; i < _links.Count; i++)
            _links[i].Reached = IsOn;

        for (int i = 0; i < _links.Count; i++)
            if (_links[i].Block != null)
                _links[i].Block.Refresh(true);

        DrawFace();
        DrawLines();
    }

    // ------------------------------------------------------------------
    // THE PICTURE
    // ------------------------------------------------------------------
    // The box of the cube in the world
    private Bounds WorldBox
    {
        get { return new Bounds(transform.TransformPoint(_box.center), Vector3.Scale(_box.size, transform.lossyScale)); }
    }

    // Only the width of a switch is free
    private void KeepOneTall()
    {
        if (_neon.Size.y == 1 && Mathf.Approximately(_neon.CellSize, 1f)) return;

        _neon.Size = new Vector3Int(_neon.Size.x, 1, _neon.Size.z);
        _neon.CellSize = 1f;
        _neon.Apply();
    }

    // Puts the cube and its Face in place. shift = how far they are pressed in
    private void Fit(Vector3 shift)
    {
        Vector3 size = _box.size;
        Vector3 middle = _box.center + shift;
        Vector3 front = middle + Vector3.back * (size.z * 0.5f + 0.02f);
        Vector3 scale = new Vector3(size.x + FaceMargin * 2f, size.y + FaceMargin * 2f, 1f);

        // only write what changed, so the scene is not marked as modified for nothing
        if (_neon.Visual != null && _neon.Visual.localPosition != middle) _neon.Visual.localPosition = middle;
        if (Face == null) return;

        Transform face = Face.transform;
        if (face.localPosition != front) face.localPosition = front;
        if (face.localScale != scale) face.localScale = scale;
    }

    private void DrawFace()
    {
        if (Face == null) return;

        Vector3 size = _box.size;
        Face.GetPropertyBlock(_look);
        _look.SetVector(HalfSizeId, new Vector4(size.x * 0.5f, size.y * 0.5f, 0f, 0f));
        _look.SetVector(QuadSizeId, new Vector4(size.x + FaceMargin * 2f, size.y + FaceMargin * 2f, 0f, 0f));
        _look.SetFloat(OnId, IsOn ? 1f : 0f);
        _look.SetFloat(FlashId, GameSettings.Flashes ? _flash * _flash : 0f);
        Face.SetPropertyBlock(_look);
    }

    private void DrawLines()
    {
        for (int i = 0; i < _links.Count; i++)
        {
            Link link = _links[i];
            if (link.Line == null) continue;

            // The line is lit between Tail and Head. Turning on: the head runs to the block. Turning off: the tail does.
            float all = link.Length + 10f;
            float head = link.Reached ? all : (IsOn ? _time * link.Speed : -10f);
            float tail = link.Reached && !IsOn ? _time * link.Speed : -10f;

            link.Line.GetPropertyBlock(_look);
            _look.SetFloat(HeadId, head);
            _look.SetFloat(TailId, tail);
            _look.SetFloat(LengthId, link.Length);
            _look.SetFloat(WidthId, LineTemplate.widthMultiplier);
            link.Line.SetPropertyBlock(_look);
        }
    }

    private void MakeLine(Link link)
    {
        List<Vector3> path = LinePath(link.Block);

        for (int i = 1; i < path.Count; i++)
            link.Length += Vector3.Distance(path[i - 1], path[i]);

        link.ArriveTime = Mathf.Min(link.Length / Mathf.Max(LineSpeed, 1f), MaxTravelTime);
        link.Speed = link.ArriveTime > 0f ? link.Length / link.ArriveTime : 0f;

        if (!ShowLine || LineTemplate == null) return;

        link.Line = Instantiate(LineTemplate, transform);
        link.Line.name = "Line to " + link.Block.name;
        link.Line.useWorldSpace = true;
        link.Line.positionCount = path.Count;

        for (int i = 0; i < path.Count; i++)
            link.Line.SetPosition(i, path[i]);

        link.Line.enabled = true;
        link.Line.gameObject.SetActive(true);
    }

    // The way of the line: up from the switch, across, then to the nearest side of the block. Corners cut at 45 degrees.
    private List<Vector3> LinePath(SwitchBlock block)
    {
        Bounds box = block.WorldBox;
        Bounds cube = WorldBox;
        Vector3 from = cube.center;
        float railY = from.y + LineRise;
        bool intoSide = railY > box.min.y && railY < box.max.y;

        List<Vector2> corners = new List<Vector2>();

        // starts at the side of the cube, not in its middle
        if (Mathf.Abs(LineRise) > cube.size.y * 0.5f)
        {
            corners.Add(new Vector2(from.x, LineRise > 0f ? cube.max.y : cube.min.y));
            corners.Add(new Vector2(from.x, railY));
        }
        else
        {
            corners.Add(new Vector2(box.center.x > from.x ? cube.max.x : cube.min.x, railY));
        }

        if (intoSide)
        {
            corners.Add(new Vector2(from.x < box.center.x ? box.min.x : box.max.x, railY));
        }
        else
        {
            corners.Add(new Vector2(box.center.x, railY));
            corners.Add(new Vector2(box.center.x, railY > box.center.y ? box.max.y : box.min.y));
        }

        List<Vector3> path = new List<Vector3> { At(corners[0]) };

        for (int i = 1; i < corners.Count - 1; i++)
        {
            Vector2 back = corners[i - 1] - corners[i];
            Vector2 next = corners[i + 1] - corners[i];
            float cut = Mathf.Min(CornerSize, Mathf.Min(back.magnitude, next.magnitude) * 0.5f);

            // a straight piece has no corner to cut
            if (cut < 0.01f || Mathf.Abs(Vector2.Dot(back.normalized, next.normalized)) > 0.99f)
            {
                path.Add(At(corners[i]));
                continue;
            }

            path.Add(At(corners[i] + back.normalized * cut));
            path.Add(At(corners[i] + next.normalized * cut));
        }

        path.Add(At(corners[corners.Count - 1]));
        return path;
    }

    private Vector3 At(Vector2 p)
    {
        return new Vector3(p.x, p.y, transform.position.z + LineZ);
    }

#if UNITY_EDITOR
    // The group letter is always visible in the Scene view, the lines only when the switch is selected
    private void OnDrawGizmos()
    {
        if (Find()) Handles.Label(new Vector3(WorldBox.min.x, WorldBox.max.y + 0.6f, 0f), "Switch " + Group);
    }

    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying || !Find()) return;

        Gizmos.color = new Color(1f, 0.8f, 0.25f);

        foreach (SwitchBlock block in FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
        {
            if (!SameGroup(Group, block.Group)) continue;

            List<Vector3> path = LinePath(block);
            for (int i = 1; i < path.Count; i++)
                Gizmos.DrawLine(path[i - 1], path[i]);
        }
    }
#endif
}