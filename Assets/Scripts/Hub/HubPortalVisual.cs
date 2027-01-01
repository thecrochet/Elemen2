using UnityEngine;

// The LOOK of a hub portal (the glowing surface). Put it on the visual only, never on the trigger.
//
// - Turns toward the camera around the portal's OWN up axis (its parent), so it also works upside down.
//   All Around on: it always shows the same face, all the way around, and never flips.
// - Ignite(): fades from sleeping to full, with a short overshoot. HubPortal starts it when its lock opens during play.
// - Wakes up a little when the ball comes near (brighter, and the fan spins faster).
// Sends _Opacity (and _Phase for the fan) through a MaterialPropertyBlock: the shared material is never changed.
// No allocation per frame.
public class HubPortalVisual : MonoBehaviour
{
    [Header("Renderers")]
    [Tooltip("The renderers that draw the portal. Empty = every renderer under this object.")]
    public Renderer[] Targets;

    [Header("Turn toward the camera")]
    [Tooltip("Off for a sphere (the Aether ball): it never needs to face the camera.")]
    public bool FaceCamera = true;

    [Tooltip("On = it follows the camera all the way around (no flip when you walk to its side). Off = the old way: Max Turn, then it flips to its back.")]
    public bool AllAround = true;

    [Tooltip("All Around only. How fast it follows (bigger = faster). 0 = always exactly in front of the camera, never seen from the side.")]
    [Min(0f)] public float AroundSmoothing = 0f;

    [Tooltip("Only when All Around is off. Degrees it may turn each way from the portal's facing.")]
    [Range(0f, 90f)] public float MaxTurn = 60f;

    [Tooltip("Only when All Around is off. How fast it follows the camera (bigger = faster). 0 = jumps at once.")]
    [Min(0f)] public float TurnSmoothing = 4f;

    [Header("Opacity")]
    [Tooltip("Opacity when nothing happens. 1 = a real portal; about 0.12 = the sleeping portal of a closed world.")]
    [Range(0f, 1f)] public float RestOpacity = 1f;

    [Tooltip("Where Ignite() starts from (the sleeping portal's opacity).")]
    [Range(0f, 1f)] public float SleepOpacity = 0.12f;

    [Tooltip("Seconds Ignite() takes to reach full opacity.")]
    [Min(0.05f)] public float IgniteSeconds = 1.2f;

    [Tooltip("How far Ignite() goes above full before it settles (0.3 = 30 % brighter for a moment).")]
    [Range(0f, 1f)] public float IgniteOvershoot = 0.3f;

    [Tooltip("The highest value ever sent. Keep 1 for a shader with a solid part (the Singularity's black disc), or it darkens what is behind.")]
    [Min(0f)] public float MaxOpacity = 1.5f;

    [Header("Wake when the ball is near")]
    [Tooltip("Distance (units) at which the portal starts to wake.")]
    [Min(0.1f)] public float NearDistance = 12f;

    [Tooltip("Brightness when the ball is right at the portal (1.25 = 25 % brighter).")]
    [Range(1f, 2f)] public float NearBoost = 1.25f;

    [Tooltip("How fast it wakes and calms down (bigger = faster).")]
    [Min(0.1f)] public float WakeSmoothing = 3f;

    [Header("Fan (Portal_CoolingFan)")]
    [Tooltip("Send _Phase, the turned angle, so the speed can change with no jump. Only the fan shader uses it.")]
    public bool SendPhase = false;

    [Tooltip("Turning speed at rest (radians per second).")]
    public float RestSpinSpeed = 0.6f;

    [Tooltip("Turning speed when the ball is right at the portal (radians per second).")]
    public float NearSpinSpeed = 2.2f;

    [Header("Own rotation (sphere)")]
    [Tooltip("Degrees per second around its own up axis. 0 = still.")]
    public float OwnSpin = 0f;

    [Header("Shaders with no _Opacity")]
    [Tooltip("HDR colour properties multiplied by the opacity (the Aether ball shader has no _Opacity).")]
    public string[] FadeColors;

    [Tooltip("Float properties multiplied by the opacity, capped at 1 (for example _GlassAlpha).")]
    public string[] FadeFloats;

    [Header("Camera and ball (empty = found at start)")]
    [Tooltip("Empty = the camera driven by Cinemachine.")]
    public Transform ViewCamera;

    [Tooltip("Empty = the player ball.")]
    public Transform Ball;

    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int PhaseId = Shader.PropertyToID("_Phase");

    private MaterialPropertyBlock _block;
    private Quaternion _restRotation;
    private float _turn;          // degrees, around the parent's up axis
    private float _spin;          // degrees, own rotation
    private float _wake;          // 0 = calm, 1 = ball at the portal
    private float _phase;
    private float _ignite = -1f;  // seconds since Ignite(), -1 = not igniting
    private bool _ready;

    private int[] _colorIds;
    private Color[] _colorBase;
    private int[] _floatIds;
    private float[] _floatBase;

    public bool IsIgniting => _ignite >= 0f;

    // From sleeping to full, with a short overshoot. Safe to call before this object has run Awake.
    public void Ignite()
    {
        _ignite = 0f;
    }

    private void Awake()
    {
        Setup();
    }

    private void Setup()
    {
        if (_ready) return;
        _ready = true;

        if (Targets == null || Targets.Length == 0)
            Targets = GetComponentsInChildren<Renderer>(true);

        _block = new MaterialPropertyBlock();
        _restRotation = transform.localRotation;

        Material source = Targets.Length > 0 && Targets[0] != null ? Targets[0].sharedMaterial : null;
        ReadBase(source);
    }

    private void ReadBase(Material source)
    {
        int colors = FadeColors != null ? FadeColors.Length : 0;
        _colorIds = new int[colors];
        _colorBase = new Color[colors];
        for (int i = 0; i < colors; i++)
        {
            _colorIds[i] = Shader.PropertyToID(FadeColors[i]);
            _colorBase[i] = source != null && source.HasProperty(_colorIds[i]) ? source.GetColor(_colorIds[i]) : Color.black;
        }

        int floats = FadeFloats != null ? FadeFloats.Length : 0;
        _floatIds = new int[floats];
        _floatBase = new float[floats];
        for (int i = 0; i < floats; i++)
        {
            _floatIds[i] = Shader.PropertyToID(FadeFloats[i]);
            _floatBase[i] = source != null && source.HasProperty(_floatIds[i]) ? source.GetFloat(_floatIds[i]) : 0f;
        }
    }

    private void Start()
    {
        if (ViewCamera == null)
        {
            Camera view = CameraView.GameCamera();
            if (view != null) ViewCamera = view.transform;
        }

        if (Ball == null)
        {
            CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
            if (player != null) Ball = player.transform;
        }

        // no smoothing on the first frame: it starts already facing the camera
        _turn = TargetTurn();
        Apply(0f);
    }

    private void LateUpdate()
    {
        Apply(Time.deltaTime);
    }

    private void Apply(float dt)
    {
        Setup();

        // ---- wake: how close is the ball ----
        float targetWake = 0f;
        if (Ball != null)
        {
            float distance = Vector3.Distance(Ball.position, transform.position);
            targetWake = 1f - Mathf.Clamp01(distance / NearDistance);
            targetWake = targetWake * targetWake * (3f - 2f * targetWake);
        }
        _wake = Mathf.Lerp(_wake, targetWake, 1f - Mathf.Exp(-WakeSmoothing * dt));

        // ---- opacity: rest, or the ignite curve ----
        float opacity = RestOpacity;
        if (_ignite >= 0f)
        {
            _ignite += dt;
            float k = Mathf.Clamp01(_ignite / IgniteSeconds);
            // rises fast, goes above full, then settles: 1 + overshoot * a bump that is 0 at both ends
            float rise = 1f - (1f - k) * (1f - k) * (1f - k);
            float bump = Mathf.Sin(k * Mathf.PI) * k;
            opacity = Mathf.Lerp(SleepOpacity, RestOpacity, rise) + IgniteOvershoot * RestOpacity * bump;
            if (k >= 1f) _ignite = -1f;
        }

        float value = Mathf.Min(opacity * Mathf.Lerp(1f, NearBoost, _wake), MaxOpacity);

        _phase += Mathf.Lerp(RestSpinSpeed, NearSpinSpeed, _wake) * dt;
        if (_phase > 6283.1853f) _phase -= 6283.1853f;   // 1000 turns: keeps the float precise, no visible jump

        Send(value);

        // ---- turning ----
        if (FaceCamera)
        {
            float target = TargetTurn();
            float smoothing = AllAround ? AroundSmoothing : TurnSmoothing;
            _turn = smoothing > 0f ? Mathf.LerpAngle(_turn, target, 1f - Mathf.Exp(-smoothing * dt)) : target;
        }

        if (OwnSpin != 0f)
            _spin = Mathf.Repeat(_spin + OwnSpin * dt, 360f);

        if (FaceCamera || OwnSpin != 0f)
            transform.localRotation = Quaternion.AngleAxis(FaceCamera ? _turn : 0f, Vector3.up) * _restRotation
                                      * Quaternion.AngleAxis(_spin, Vector3.up);
    }

    // degrees around the parent's up axis that point the surface at the camera (inside Max Turn when All Around is off)
    private float TargetTurn()
    {
        if (!FaceCamera || ViewCamera == null) return 0f;

        Transform pivot = transform.parent;
        Vector3 local = pivot != null
            ? pivot.InverseTransformPoint(ViewCamera.position) - transform.localPosition
            : ViewCamera.position - transform.position;

        // the rest facing, seen from the parent: the surface looks along -Z of the visual (front of a Quad)
        Vector3 rest = _restRotation * Vector3.back;
        float restAngle = Mathf.Atan2(rest.x, rest.z) * Mathf.Rad2Deg;
        float cameraAngle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;

        float delta = Mathf.DeltaAngle(restAngle, cameraAngle);
        if (AllAround) return delta;

        // the surface is drawn on both sides: from behind, face the other way instead of turning around
        if (delta > 90f) delta -= 180f;
        else if (delta < -90f) delta += 180f;

        return Mathf.Clamp(delta, -MaxTurn, MaxTurn);
    }

    private void Send(float value)
    {
        for (int r = 0; r < Targets.Length; r++)
        {
            Renderer target = Targets[r];
            if (target == null) continue;

            target.GetPropertyBlock(_block);
            _block.SetFloat(OpacityId, value);
            if (SendPhase) _block.SetFloat(PhaseId, _phase);

            for (int i = 0; i < _colorIds.Length; i++)
                _block.SetColor(_colorIds[i], _colorBase[i] * value);

            for (int i = 0; i < _floatIds.Length; i++)
                _block.SetFloat(_floatIds[i], Mathf.Min(_floatBase[i] * value, 1f));

            target.SetPropertyBlock(_block);
        }
    }
}
