using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A block that appears or disappears when the PowerSwitch with the same "Group" is hit.
//
//   Appear      a ghost (dashed outline, the ball goes through it), then a solid block
//   Disappear   a solid block (a door), then a ghost: the player sees what the switch did
//
// WAITING: a block never turns solid on the ball. It stays a blinking ghost until the ball has left it, then it is solid.
//
// Resize it like any block: Size on the Neon Block component (never the Scale). The front picture follows by itself.
// The state belongs to the switch: the switch saves it, resets it after a death and tells the blocks. Nothing to register here.
//
// STRUCTURE (made by the menu GameObject > Elemento > Interactables > Switch and Blocks)
//   SwitchBlock     this script + Neon Block + Box Collider
//    +- Visual      the solid cube (M_Level_Switch), hidden while the block is a ghost
//    +- Face        a Quad just in front (M_Switch_Face): outline, dashes, symbol and glow
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(NeonBlock), typeof(BoxCollider))]
public class SwitchBlock : MonoBehaviour
{
    public enum Reaction
    {
        Appear,
        Disappear
    }

    [Header("Switch")]
    [Tooltip("The name of the link: the same Group as the Power Switch.")]
    public string Group = "A";

    [Tooltip("What this block does when the switch is hit.")]
    public Reaction WhenHit = Reaction.Appear;

    [Header("Feedback")]
    [Tooltip("How long the block takes to break into small squares when it disappears. It stops being solid at once.")]
    [Range(0.05f, 1f)] public float BreakTime = 0.35f;

    [Range(0f, 1f)] public float FlashTime = 0.25f;
    public SfxType AppearSound = SfxType.RechargeReturn;
    public SfxType DisappearSound = SfxType.CrumbleFall;

    [Header("Links (made by the builder)")]
    [Tooltip("The Quad with the M_Switch_Face material (a child, no collider).")]
    public Renderer Face;

    // Room around the block for the glow of the Face
    private const float FaceMargin = 0.6f;

    // The ball may touch a block without being "inside" it
    private const float TouchTolerance = 0.03f;

    private static readonly int HalfSizeId = Shader.PropertyToID("_HalfSize");
    private static readonly int QuadSizeId = Shader.PropertyToID("_QuadSize");
    private static readonly int OnId = Shader.PropertyToID("_On");
    private static readonly int WaitingId = Shader.PropertyToID("_Waiting");
    private static readonly int BreakId = Shader.PropertyToID("_Break");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");

    private readonly List<PowerSwitch> _switches = new List<PowerSwitch>();
    private NeonBlock _neon;
    private BoxCollider _box;
    private Renderer _visual;
    private MaterialPropertyBlock _look;
    private KinematicCharacterMotor _ball;

    private bool _solid;
    private bool _waiting;    // it wants to be solid, but the ball is inside
    private float _break = 1f;   // 0 = starts to break, 1 = finished
    private float _flash;

    // The box of the block in the world. It works while the collider is off (Collider.bounds does not).
    public Bounds WorldBox
    {
        get
        {
            Find();
            return new Bounds(transform.TransformPoint(_box.center), Vector3.Scale(_box.size, transform.lossyScale));
        }
    }

    private void Awake()
    {
        Find();
        _neon.Apply();   // the collider has its size, whichever script wakes up first
        Fit();
        if (!Application.IsPlaying(gameObject)) return;

        // before any Start: the switches find a block that is ready
        SetSolid(WhenHit == Reaction.Disappear);
    }

    private void Find()
    {
        if (_neon == null) _neon = GetComponent<NeonBlock>();
        if (_box == null) _box = GetComponent<BoxCollider>();
        if (_visual == null && _neon.Visual != null) _visual = _neon.Visual.GetComponent<Renderer>();
        _look ??= new MaterialPropertyBlock();
    }

    // Puts the Face on the front of the block
    private void Fit()
    {
        Find();
        if (Face == null) return;

        Vector3 size = _box.size;
        Vector3 front = _box.center + Vector3.back * (size.z * 0.5f + 0.02f);
        Vector3 scale = new Vector3(size.x + FaceMargin * 2f, size.y + FaceMargin * 2f, 1f);

        // only write what changed, so the scene is not marked as modified for nothing
        Transform face = Face.transform;
        if (face.localPosition != front) face.localPosition = front;
        if (face.localScale != scale) face.localScale = scale;
    }

    // ------------------------------------------------------------------
    // CALLED BY THE SWITCH
    // ------------------------------------------------------------------
    public void AddSwitch(PowerSwitch powerSwitch)
    {
        _switches.Add(powerSwitch);
    }

    // The light of a switch arrived, or a respawn put the switches back (instant = no break, no flash, no sound)
    public void Refresh(bool instant)
    {
        bool powered = false;
        for (int i = 0; i < _switches.Count; i++)
            powered |= _switches[i] != null && _switches[i].Powers(this);

        bool wantSolid = powered == (WhenHit == Reaction.Appear);

        if (instant)
        {
            _break = 1f;
            _flash = 0f;
        }

        if (wantSolid)
        {
            if (_solid) { Draw(); return; }

            if (BallIsInside())
            {
                _waiting = true;
                Draw();
                return;
            }

            BecomeSolid(!instant);
            return;
        }

        bool wasSolid = _solid;
        SetSolid(false);

        if (wasSolid && !instant)
        {
            _break = 0f;
            Sfx.PlayAt(DisappearSound, WorldBox.center);
            Draw();
        }
    }

    private void BecomeSolid(bool withFeedback)
    {
        _break = 1f;
        SetSolid(true);
        if (!withFeedback) return;

        _flash = GameSettings.Flashes ? 1f : 0f;
        Sfx.PlayAt(AppearSound, WorldBox.center);
        Draw();
    }

    private void SetSolid(bool solid)
    {
        _solid = solid;
        _waiting = false;
        _box.enabled = solid;
        if (_visual != null) _visual.enabled = solid;
        Draw();
    }

    // The ball moves in FixedUpdate (before this script), so its place is exact here
    private void FixedUpdate()
    {
        if (_waiting && !BallIsInside())
            BecomeSolid(true);
    }

    // Computed from the ball itself, not from the physics scene: right after a respawn the physics scene is one step late
    private bool BallIsInside()
    {
        if (_ball == null)
        {
            CC_ELEMENTO player = RespawnManager.Instance != null ? RespawnManager.Instance.Player : null;
            if (player == null) player = FindFirstObjectByType<CC_ELEMENTO>();
            if (player == null || !player.TryGetComponent(out _ball)) return false;
        }

        CapsuleCollider capsule = _ball.Capsule;
        if (capsule == null) return false;

        Vector3 center = _ball.TransientPosition + _ball.TransientRotation * capsule.center;
        float radius = Mathf.Max(capsule.radius, capsule.height * 0.5f) - TouchTolerance;

        // the point of the box nearest to the ball
        Bounds box = WorldBox;
        center.z = box.center.z;
        return (box.ClosestPoint(center) - center).sqrMagnitude < radius * radius;
    }

    // ------------------------------------------------------------------
    // THE PICTURE
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!Application.IsPlaying(gameObject))
        {
            Preview();
            return;
        }

        if (_break >= 1f && _flash <= 0f) return;

        _break = Mathf.Min(1f, _break + Time.deltaTime / BreakTime);
        _flash = FlashTime > 0f ? Mathf.Max(0f, _flash - Time.deltaTime / FlashTime) : 0f;
        Draw();
    }

    // Edit mode: shows the block as it is at the start of the level
    private void Preview()
    {
        Fit();
        _solid = WhenHit == Reaction.Disappear;
        _waiting = false;
        _break = 1f;
        _flash = 0f;
        if (_visual != null && _visual.enabled != _solid) _visual.enabled = _solid;
        Draw();
    }

    private void Draw()
    {
        if (Face == null) return;

        Vector3 size = _box.size;
        Face.GetPropertyBlock(_look);
        _look.SetVector(HalfSizeId, new Vector4(size.x * 0.5f, size.y * 0.5f, 0f, 0f));
        _look.SetVector(QuadSizeId, new Vector4(size.x + FaceMargin * 2f, size.y + FaceMargin * 2f, 0f, 0f));
        _look.SetFloat(OnId, _solid ? 1f : 0f);
        _look.SetFloat(WaitingId, _waiting ? 1f : 0f);
        _look.SetFloat(BreakId, _break);
        _look.SetFloat(FlashId, _flash * _flash);
        Face.SetPropertyBlock(_look);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Bounds box = WorldBox;
        Handles.Label(new Vector3(box.min.x + 0.1f, box.max.y - 0.05f, 0f), Group + (WhenHit == Reaction.Appear ? " +" : " -"));
    }
#endif
}
