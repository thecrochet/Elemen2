using UnityEngine;

// The ball LIGHTS the blocks near it, in the color of the skin it wears (shop skins and element skins).
// The glow grows as the ball gets close to a floor, a wall or a ceiling, and leaves a short trail of light at high speed.
//
// Only the faces turned toward the ball get light, and the floor under the ball stops it (nothing shines below).
//
// It is not a real Light: this script sends the ball's place and color to the block shaders
// (Elemento/NeonGrid and Elemento/NeonGridHeatMelt), and each pixel works out its own light. Very cheap, also on the Web.
//
// SETUP: put it on the Player prefab, on the same object as BallVisuals. Nothing to link.
// To make a material ignore the ball (hazards), set its "Ball Glow" to 0.
[DisallowMultipleComponent]
[RequireComponent(typeof(BallVisuals))]
[DefaultExecutionOrder(100)]   // after BallVisuals, so it reads the skin and the place of THIS frame
[AddComponentMenu("Elemento/Player/Ball Glow")]
public class BallGlow : MonoBehaviour
{
    [Header("Light")]
    [Tooltip("Master slider. 0 = off, 1 = normal.")]
    [Range(0f, 3f)] public float Strength = 1f;

    [Tooltip("How far the light reaches from the middle of the ball, in world units (the ball is 1 unit wide).")]
    [Range(0.6f, 8f)] public float Radius = 2.75f;

    [Tooltip("Light on the dark faces of the blocks. Keep it low: this is what makes it soft.")]
    [Range(0f, 1f)] public float FaceLight = 0.11f;

    [Tooltip("Light added to the neon lines of the blocks.")]
    [Range(0f, 3f)] public float LineLight = 0.9f;

    [Tooltip("Multiplies Strength in the dark scenes (tutorial, dark hub, celebrations). They already have their own halo.")]
    [Range(0f, 2f)] public float DarkSceneStrength = 0.6f;

    [Header("Where the light goes")]
    [Tooltip("1 = only the surfaces that face the ball, and nothing under the floor it is on. 0 = everything around it, even behind and below (the old look).")]
    [Range(0f, 1f)] public float SurfaceFocus = 1f;

    [Tooltip("What counts as a floor that stops the light. Triggers and the ball itself are always ignored.")]
    public LayerMask FloorLayers = ~0;

    [Header("Trail of light")]
    [Tooltip("Seconds the light stays behind the ball. Slow = almost nothing, dash = a streak. 0 = no trail.")]
    [Range(0f, 0.4f)] public float TrailTime = 0.08f;

    [Tooltip("The trail is never longer than this (world units).")]
    [Range(0f, 8f)] public float TrailMaxLength = 3f;

    [Header("Color")]
    [Tooltip("On = the color of the skin the ball wears right now. Off = always the Fallback Color.")]
    public bool ColorFromBallSkin = true;

    [Tooltip("Used when no color is found on the skin, or when Color From Ball Skin is off.")]
    public Color FallbackColor = new Color(1f, 0.9f, 0.3f, 1f);

    [Tooltip("How fast the color changes when the ball switches skin. Higher = faster.")]
    [Min(1f)] public float ColorBlendSpeed = 16f;

    [Header("Death")]
    [Tooltip("Seconds the light takes to go out when the ball dies.")]
    [Min(0f)] public float FadeOutTime = 0.15f;

    private static readonly int GlowId = Shader.PropertyToID("_ElementoBallGlow");
    private static readonly int TailId = Shader.PropertyToID("_ElementoBallGlowTail");
    private static readonly int FloorId = Shader.PropertyToID("_ElementoBallGlowFloor");
    private static readonly int LinesId = Shader.PropertyToID("_ElementoBallGlowLines");
    private static readonly int FacesId = Shader.PropertyToID("_ElementoBallGlowFaces");
    private static readonly int DarkId = Shader.PropertyToID("_ElementoDark");

    private const float TeleportDistance = 5f;   // a bigger jump in one frame is a respawn or a portal, not a movement

    private const float FloorBlendTime = 0.06f;  // seconds to go from one floor to the next, so the light never pops at a ledge

    private static readonly RaycastHit[] FloorHits = new RaycastHit[8];

    private BallVisuals _visuals;
    private Collider _ownCollider;    // the ball's own collider, never a floor
    private Vector3 _floorNormal = Vector3.up;
    private float _floorPlace;        // the floor is every point where Dot(point, _floorNormal) = _floorPlace
    private Material _readSkin;       // the skin _skinColor was read from
    private Vector3 _skinColor;       // plain numbers (linear), brightest channel = 1
    private Vector3 _color;           // the color shown now, on its way to _skinColor
    private Vector3 _ball;
    private Vector3 _tail;
    private float _visible;           // 1 = the ball is there, 0 = the light is out
    private bool _started;

    // Shader globals survive "Enter Play Mode without domain reload": always start with the light off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void TurnOff()
    {
        Shader.SetGlobalVector(FacesId, Vector4.zero);
        Shader.SetGlobalVector(LinesId, Vector4.zero);
    }

    private void Awake()
    {
        _visuals = GetComponent<BallVisuals>();
        _ownCollider = GetComponentInParent<Collider>();

        if (_visuals.BallRenderer == null || _visuals.BallMesh == null)
        {
            Debug.LogWarning("BallGlow: BallVisuals has no Ball Mesh or Ball Renderer, so there is no glow.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        _started = false;
        _visible = 0f;
    }

    private void OnDisable()
    {
        TurnOff();
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;

        if (_visuals.BallRenderer.enabled && _visuals.BallRenderer.gameObject.activeInHierarchy)
        {
            FollowBall(dt);
            _visible = 1f;
        }
        else
        {
            // dead or hidden: the light goes out where the ball was
            _visible = FadeOutTime > 0f ? Mathf.MoveTowards(_visible, 0f, dt / FadeOutTime) : 0f;
        }

        Send();
    }

    private void FollowBall(float dt)
    {
        Vector3 ball = _visuals.DrawnCenter;
        bool restart = !_started || _visible < 1f || (ball - _ball).sqrMagnitude > TeleportDistance * TeleportDistance;
        _ball = ball;
        _started = true;

        ReadSkin(WornSkin());
        FindFloor(ball, restart, dt);

        if (restart)
        {
            _tail = ball;
            _color = _skinColor;
            return;
        }

        // the end of the trail runs after the ball
        _tail = TrailTime > 0f ? Vector3.Lerp(_tail, ball, 1f - Mathf.Exp(-dt / TrailTime)) : ball;
        _tail = ball + Vector3.ClampMagnitude(_tail - ball, TrailMaxLength);

        _color = Vector3.Lerp(_color, _skinColor, 1f - Mathf.Exp(-ColorBlendSpeed * dt));
    }

    // the surface right under the ball: the light stops there
    private void FindFloor(Vector3 ball, bool restart, float dt)
    {
        if (SurfaceFocus <= 0f) return;

        // no floor in reach = a floor too far away to matter
        Vector3 normal = Vector3.up;
        float gap = Radius + 1f;
        float nearest = Radius + 1f;

        int count = Physics.RaycastNonAlloc(ball, Vector3.down, FloorHits, nearest, FloorLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = FloorHits[i];
            if (hit.collider == _ownCollider || hit.distance >= nearest) continue;

            nearest = hit.distance;
            normal = hit.normal;
            gap = Vector3.Dot(ball - hit.point, hit.normal);
        }

        if (!restart)
        {
            // compare with the last floor seen from HERE: on the same floor nothing changes, even at full speed
            float blend = 1f - Mathf.Exp(-dt / FloorBlendTime);
            float lastGap = Mathf.Min(Vector3.Dot(ball, _floorNormal) - _floorPlace, Radius + 1f);
            gap = Mathf.Lerp(lastGap, gap, blend);
            normal = Vector3.Slerp(_floorNormal, normal, blend).normalized;
        }

        _floorNormal = normal;
        _floorPlace = Vector3.Dot(ball, normal) - gap;
    }

    // the skin you SEE: the shell when the Shell style shows one, otherwise the ball
    private Material WornSkin()
    {
        Renderer shell = _visuals.MorphShell;
        return shell != null && shell.enabled ? shell.sharedMaterial : _visuals.WornMaterial;
    }

    private void ReadSkin(Material skin)
    {
        // same skin = same color. (In the Editor it is read every frame, so you can tune a skin or the Fallback Color live.)
        if (!Application.isEditor && skin != null && skin == _readSkin) return;
        _readSkin = skin;

        Color fallback = FallbackColor.linear;
        Color color = fallback;

        // the main color of the skin, the same one its particles use (Vfx can also hold a custom color for a skin)
        if (ColorFromBallSkin && Vfx.ReadSkinColors(skin, out Color main, out Color _))
            color = main;

        // some skins are much brighter than others: keep only the hue, so every skin gives the same amount of light
        float brightest = color.maxColorComponent;
        if (brightest < 0.05f)
        {
            color = fallback;
            brightest = Mathf.Max(color.maxColorComponent, 0.05f);
        }

        _skinColor = new Vector3(color.r, color.g, color.b) / brightest;
    }

    private void Send()
    {
        float power = Strength * _visible;
        if (Shader.GetGlobalFloat(DarkId) > 0.5f) power *= DarkSceneStrength;

        if (power <= 0f)
        {
            TurnOff();
            return;
        }

        Vector3 lines = _color * (LineLight * power);
        Vector3 faces = _color * (FaceLight * power);

        Shader.SetGlobalVector(GlowId, new Vector4(_ball.x, _ball.y, _ball.z, Radius));
        Shader.SetGlobalVector(TailId, new Vector4(_tail.x, _tail.y, _tail.z, SurfaceFocus));
        Shader.SetGlobalVector(FloorId, new Vector4(_floorNormal.x, _floorNormal.y, _floorNormal.z, _floorPlace));
        Shader.SetGlobalVector(LinesId, lines);
        Shader.SetGlobalVector(FacesId, new Vector4(faces.x, faces.y, faces.z, 1f));
    }
}