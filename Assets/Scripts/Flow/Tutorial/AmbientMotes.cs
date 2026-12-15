using UnityEngine;
using UnityEngine.VFX;

// AmbientMotes: slow light dust in the void behind the level, so the world feels huge.
//   MOTES = thousands of tiny dim specks that drift very slowly in a big box behind the level (Z 15 to 150 by default).
//   WISPS = a few bigger lights that wander from prop to prop and softly light the props they pass.
//
// WHO DOES WHAT
//   this script = how bright, and where each wisp goes. VFX_AmbientMotes (VFX Graph) = the specks themselves,
//   moved on the graphics card. The light of the wisps on the props goes to the NeonGrid shader by its own path
//   (_ElementoDarkWisp), so the 8 flash points of TutorialLightDirector stay free for the music.
//
// The level starts pitch black: nothing shows before the ball reaches the first key of Motes By X.
// At the climax the light wave makes the specks it passes brighter. When the camera leaves for the title, all of it fades out.
// Flashes OFF changes nothing here: nothing in this script ever flashes.
//
// MORE / LESS: Mote Count, Mote Brightness = how much dust. Wisp Count, Light Strength = how much the props are lit.
[DefaultExecutionOrder(-4)]   // after DustPlumes, before TutorialLightDirector
[RequireComponent(typeof(VisualEffect))]
[DisallowMultipleComponent]
public class AmbientMotes : MonoBehaviour
{
    private const int MaxWisps = 8;   // the size of the array in NeonGrid.shader and the number of Wisp properties of the graph

    public TutorialLightDirector Lights;
    [Tooltip("Shares the quarter of the screen that may light up at the same time.")]
    public MusicFlash Flash;
    [Tooltip("Optional: the ceremony at the end (the motes fade out before the title).")]
    public PowerUnlockCeremony Ceremony;

    [Header("When")]
    [Tooltip("Left to right = the X of the ball (the farthest it went). Up = how much dust and wisps, 0 to 1. 0 before X 20: the start stays pitch black.")]
    public AnimationCurve MotesByX = new AnimationCurve(
        new Keyframe(20f, 0f, 0f, 0f), new Keyframe(60f, 0.45f), new Keyframe(120f, 0.75f), new Keyframe(250f, 1f, 0f, 0f));

    [Header("Motes (tiny specks)")]
    [Tooltip("Number of specks. The graph holds 4000 at most.")]
    [Range(0, 4000)] public int MoteCount = 4000;
    [Tooltip("Size of a speck (world units), between X and Y. A speck smaller than a pixel is drawn as one pixel, dimmer.")]
    public Vector2 MoteSize = new Vector2(0.02f, 0.06f);
    [Tooltip("Drift speed (units per second), between X and Y.")]
    public Vector2 MoteSpeed = new Vector2(0.1f, 0.4f);
    [Tooltip("Cold cyan-white. Above 1 = it blooms.")]
    [ColorUsage(false, true)] public Color MoteColor = new Color(1f, 1.8f, 2.2f, 1f);
    [Tooltip("Brightness of all the specks (when Motes By X = 1).")]
    [Range(0f, 2f)] public float MoteBrightness = 0.5f;
    [Tooltip("How much each speck slowly breathes. 0 = steady.")]
    [Range(0f, 1f)] public float Twinkle = 0.6f;
    [Tooltip("Corner of the box of dust (smallest X, Y, Z).")]
    public Vector3 BoxMin = new Vector3(-30f, -95f, 15f);
    [Tooltip("Size of the box of dust. What drifts out on one side comes back on the other.")]
    public Vector3 BoxSize = new Vector3(460f, 190f, 135f);

    [Header("Wisps (bigger wandering lights)")]
    [Range(0, MaxWisps)] public int WispCount = 5;
    [Tooltip("Units per second. Slow.")]
    [Min(0.1f)] public float WispSpeed = 1.5f;
    [Tooltip("Size of the bright core of a wisp (world units).")]
    [Min(0.01f)] public float WispSize = 0.35f;
    [Tooltip("Brightness of the core of a wisp.")]
    [Range(0f, 2f)] public float WispBrightness = 0.8f;
    [Tooltip("The soft cloud around a wisp: its size, as times the core.")]
    [Min(1f)] public float HaloSize = 10f;
    [Tooltip("Brightness of that cloud.")]
    [Range(0f, 0.5f)] public float Halo = 0.06f;
    [ColorUsage(false, true)] public Color WispColor = new Color(1.5f, 2.9f, 3.5f, 1f);
    [Tooltip("The wisps stay around the camera: this many units ahead of it (X)...")]
    [Min(10f)] public float Ahead = 60f;
    [Tooltip("...and this many behind. A wisp left behind fades out and comes back near a prop ahead.")]
    [Min(10f)] public float Behind = 40f;
    [Tooltip("A wisp goes to a prop at most this far from where it is.")]
    [Min(5f)] public float MaxHop = 45f;
    [Tooltip("Seconds for a wisp to appear or disappear.")]
    [Min(0.1f)] public float WispFade = 2f;

    [Header("Light of the wisps on the props")]
    [Tooltip("Radius of the light (world units).")]
    [Min(0.5f)] public float LightRadius = 6f;
    [Tooltip("Strength of the light on the lines of a prop. 0.006 = the faint glow of the props, 0.04 = clearly lit, softly.")]
    [Range(0f, 0.3f)] public float LightStrength = 0.04f;
    [Tooltip("Light on the faces of the prop, compared to its lines.")]
    [Range(0f, 1f)] public float LightFaces = 0.15f;
    [Tooltip("Seconds for that light to rise or fall. Never a flash.")]
    [Min(0.3f)] public float LightFade = 1.2f;
    [Tooltip("The most of the screen that the light of the wisps may cover, inside the quarter shared with the flickers, arcs and plumes.")]
    [Range(0f, 0.25f)] public float MaxScreenShare = 0.08f;

    [Header("Climax and title")]
    [Tooltip("Specks the light wave has passed are this much brighter.")]
    [Range(1f, 8f)] public float WaveBoost = 3f;
    [Tooltip("Wisps and their light, after the wave passed them.")]
    [Range(1f, 4f)] public float WispClimaxBoost = 2f;
    [Tooltip("Everything fades in this time when the camera leaves for the title (seconds).")]
    [Range(0.2f, 1.5f)] public float TitleFade = 0.8f;

    // read by HorizonGlow and MusicFlash
    public float Fade { get; private set; }           // Motes By X right now (only goes up), 0 to 1
    public float TitleLeft => _title;                 // 1 = normal, 0 = the title view
    public float ScreenShare { get; private set; }    // the part of the screen the wisps light now

    private struct Wisp
    {
        public Vector3 Position;
        public Vector3 Target;
        public int Prop;          // -1 = not placed
        public float Visible;     // 0 to 1
        public float Light;       // 0 to 1
        public float Share;
        public float Phase;
    }

    private static readonly int MotesEventId = Shader.PropertyToID("OnMotes");
    private static readonly int WispsEventId = Shader.PropertyToID("OnWisps");
    private static readonly int CountId = Shader.PropertyToID("spawnCount");
    private static readonly int BoxMinId = Shader.PropertyToID("BoxMin");
    private static readonly int BoxSizeId = Shader.PropertyToID("BoxSize");
    private static readonly int MoteSizeId = Shader.PropertyToID("MoteSize");
    private static readonly int MoteSpeedId = Shader.PropertyToID("MoteSpeed");
    private static readonly int BrightnessId = Shader.PropertyToID("Brightness");
    private static readonly int ClockId = Shader.PropertyToID("Clock");
    private static readonly int TwinkleId = Shader.PropertyToID("Twinkle");
    private static readonly int WaveId = Shader.PropertyToID("Wave");
    private static readonly int WaveBoostId = Shader.PropertyToID("WaveBoost");
    private static readonly int MoteColorId = Shader.PropertyToID("MoteColor");
    private static readonly int WispSizeId = Shader.PropertyToID("WispSize");
    private static readonly int WispColorId = Shader.PropertyToID("WispColor");
    private static readonly int HaloSizeId = Shader.PropertyToID("WispHaloSize");
    private static readonly int HaloId = Shader.PropertyToID("WispHalo");
    private static readonly int[] WispIds =
    {
        Shader.PropertyToID("Wisp0"), Shader.PropertyToID("Wisp1"), Shader.PropertyToID("Wisp2"), Shader.PropertyToID("Wisp3"),
        Shader.PropertyToID("Wisp4"), Shader.PropertyToID("Wisp5"), Shader.PropertyToID("Wisp6"), Shader.PropertyToID("Wisp7")
    };

    // set by PowerOnWave: xyz = where it starts, w = how far it is now / x = it is running
    private static readonly int GlobalWaveId = Shader.PropertyToID("_ElementoWave");
    private static readonly int GlobalWaveLookId = Shader.PropertyToID("_ElementoWaveLook");
    // read by NeonGrid.shader (tutorial dark mode only)
    private static readonly int WispLightId = Shader.PropertyToID("_ElementoDarkWisp");
    private static readonly int WispLookId = Shader.PropertyToID("_ElementoDarkWispLook");
    private static readonly int WispShapeId = Shader.PropertyToID("_ElementoDarkWispShape");

    private VisualEffect _effect;
    private VFXEventAttribute _event;
    private Camera _camera;
    private Transform _ball;
    private MusicFlash.Prop[] _props;
    private bool _ready;

    private readonly Wisp[] _wisps = new Wisp[MaxWisps];
    private readonly Vector4[] _wispLight = new Vector4[MaxWisps];   // created once: no garbage

    private bool _climax;
    private float _sinceClimax;
    private float _titleAt = float.MaxValue;
    private float _title = 1f;

    private void Start()
    {
        _effect = GetComponent<VisualEffect>();
        _camera = CameraView.GameCamera();

        if (Lights == null || Lights.Player == null || _camera == null || _effect.visualEffectAsset == null)
        {
            Debug.LogWarning("AmbientMotes: Lights, the graph or the game camera is missing, no motes.", this);
            enabled = false;
            return;
        }

        _ball = Lights.Player.transform;
        _props = FindBackProps();
        _event = _effect.CreateVFXEventAttribute();
        for (int i = 0; i < MaxWisps; i++) _wisps[i].Prop = -1;

        _ready = true;
        SendLook();
        Spawn();
    }

    private void OnEnable()
    {
        if (Ceremony != null) Ceremony.OnClimax.AddListener(OnClimax);
        if (_ready) Spawn();   // a disabled effect loses its specks
    }

    private void OnDisable()
    {
        if (Ceremony != null) Ceremony.OnClimax.RemoveListener(OnClimax);

        // never leave a light on the props
        for (int i = 0; i < MaxWisps; i++) _wispLight[i] = new Vector4(0f, -10000f, 0f, 0f);
        Shader.SetGlobalVectorArray(WispLightId, _wispLight);
        ScreenShare = 0f;
    }

    // All the specks at once, and the 8 wisps (the ones not used stay dark)
    private void Spawn()
    {
        _effect.Reinit();
        _event.SetFloat(CountId, Mathf.Clamp(MoteCount, 0, 4000));
        _effect.SendEvent(MotesEventId, _event);
        _event.SetFloat(CountId, MaxWisps);
        _effect.SendEvent(WispsEventId, _event);
    }

    private void OnClimax()
    {
        _climax = true;
        _sinceClimax = 0f;

        // the same sum as in PowerUnlockCeremony (and DustPlumes): the moment the camera leaves for the title
        float beforeTitle = Ceremony.ClimaxTime + Ceremony.HoldTime;
        if (Ceremony.RevealView != null)
            beforeTitle = Mathf.Max(beforeTitle, Ceremony.RevealDelay + Ceremony.RevealMoveTime + Ceremony.RevealHoldTime);
        _titleAt = Ceremony.Title != null ? beforeTitle : float.MaxValue;
    }

    // The props of the background: the props whose middle is inside the depth of the box of dust
    private MusicFlash.Prop[] FindBackProps()
    {
        MusicFlash.Prop[] all = MusicFlash.FindProps(70f);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (InDepth(all[i])) all[count++] = all[i];
        }
        System.Array.Resize(ref all, count);
        return all;
    }

    private bool InDepth(in MusicFlash.Prop prop)
    {
        return prop.Middle.z >= BoxMin.z - 5f && prop.Middle.z <= BoxMin.z + BoxSize.z;
    }

    // The numbers of the Inspector go to the graph, so they can be tuned while the game runs
    private void SendLook()
    {
        _effect.SetVector3(BoxMinId, BoxMin);
        _effect.SetVector3(BoxSizeId, new Vector3(Mathf.Max(BoxSize.x, 1f), Mathf.Max(BoxSize.y, 1f), Mathf.Max(BoxSize.z, 1f)));
        _effect.SetVector2(MoteSizeId, MoteSize);
        _effect.SetVector2(MoteSpeedId, MoteSpeed);
        _effect.SetVector3(MoteColorId, new Vector3(MoteColor.r, MoteColor.g, MoteColor.b));
        _effect.SetFloat(TwinkleId, Twinkle);
        _effect.SetFloat(WaveBoostId, WaveBoost);
        _effect.SetFloat(WispSizeId, WispSize);
        _effect.SetVector3(WispColorId, new Vector3(WispColor.r, WispColor.g, WispColor.b));
        _effect.SetFloat(HaloSizeId, HaloSize);
        _effect.SetFloat(HaloId, Halo);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        if (!_ready) return;
        float dt = Time.deltaTime;

        Fade = Mathf.Max(Fade, Mathf.Clamp01(MotesByX.Evaluate(_ball.position.x)));
        if (_climax) _sinceClimax += dt;
        if (_climax && _sinceClimax >= _titleAt - 0.05f) _title = Mathf.MoveTowards(_title, 0f, dt / TitleFade);

        bool waving = Shader.GetGlobalVector(GlobalWaveLookId).x > 0.5f;
        Vector4 wave = waving ? Shader.GetGlobalVector(GlobalWaveId) : new Vector4(0f, 0f, 0f, -1f);

        SendLook();
        _effect.SetFloat(BrightnessId, MoteBrightness * Fade * _title);
        _effect.SetFloat(ClockId, Time.time);
        _effect.SetVector4(WaveId, wave);

        MoveWisps(dt, wave);
    }

    private void MoveWisps(float dt, Vector4 wave)
    {
        float camX = _camera.transform.position.x;
        bool alive = Fade > 0.001f && _title > 0.001f && _props.Length > 0;

        // the part of the screen the light of the wisps may take now (their own part is given back first)
        float allowed = MaxScreenShare;
        if (Flash != null) allowed = Mathf.Min(allowed, Flash.FreeScreen() + ScreenShare);
        float used = 0f;

        for (int i = 0; i < MaxWisps; i++)
        {
            ref Wisp w = ref _wisps[i];
            bool wanted = alive && i < WispCount;
            bool inWindow = w.Prop >= 0 && w.Position.x > camX - Behind && w.Position.x < camX + Ahead;

            // appear, disappear, and come back ahead when left behind
            w.Visible = Mathf.MoveTowards(w.Visible, wanted && inWindow ? 1f : 0f, dt / WispFade);
            if (wanted && !inWindow && w.Visible <= 0f) Place(ref w, camX);

            if (w.Prop >= 0 && w.Visible > 0f) Wander(ref w, dt, camX);

            // its light on the props: soft, and only while the screen budget allows it
            bool lights = w.Prop >= 0 && w.Visible > 0.5f && NearProp(w.Position);
            float share = lights ? LightShare(w.Position) : 0f;
            if (lights && used + share > allowed) lights = false;
            if (lights) used += share;
            w.Share = lights ? share : 0f;
            w.Light = Mathf.MoveTowards(w.Light, lights ? 1f : 0f, dt / LightFade);

            float boost = wave.w > 0f && (w.Position - (Vector3)wave).sqrMagnitude < wave.w * wave.w ? WispClimaxBoost : 1f;
            float shown = w.Prop >= 0 ? w.Visible * Fade * _title : 0f;

            _effect.SetVector4(WispIds[i], new Vector4(w.Position.x, w.Position.y, w.Position.z, WispBrightness * shown * boost));
            _wispLight[i] = new Vector4(w.Position.x, w.Position.y, w.Position.z, w.Light * shown * boost);
        }

        ScreenShare = used;
        Shader.SetGlobalVectorArray(WispLightId, _wispLight);
        Shader.SetGlobalVector(WispLookId, new Vector4(WispColor.r * LightStrength, WispColor.g * LightStrength, WispColor.b * LightStrength, LightRadius));
        Shader.SetGlobalVector(WispShapeId, new Vector4(LightFaces, 0f, 0f, 0f));
    }

    // A new start: next to a random prop of the window (ahead of the camera when possible)
    private void Place(ref Wisp w, float camX)
    {
        int prop = PickProp(new Vector3(camX + Ahead * 0.5f, 0f, 0f), camX, -1, float.MaxValue);
        if (prop < 0) return;

        w.Prop = prop;
        w.Position = PointNear(_props[prop]);
        w.Target = w.Position;
        w.Phase = Random.value * 10f;
        PickNext(ref w, camX);
    }

    private void Wander(ref Wisp w, float dt, float camX)
    {
        Vector3 way = w.Target - w.Position;
        float left = way.magnitude;
        if (left < 1f)
        {
            PickNext(ref w, camX);
            return;
        }

        // straight to the target, with a slow sway so it does not look like a machine
        w.Phase += dt;
        Vector3 sway = new Vector3(0f, Mathf.Sin(w.Phase * 0.7f), Mathf.Sin(w.Phase * 0.45f) * 0.5f) * 0.4f;
        float speed = WispSpeed * Mathf.Clamp01(left / 3f + 0.3f);   // a bit slower when it arrives
        w.Position += (way / left * speed + sway) * dt;
    }

    private void PickNext(ref Wisp w, float camX)
    {
        int next = PickProp(w.Position, camX, w.Prop, MaxHop);
        if (next < 0) next = w.Prop;
        w.Prop = next;
        w.Target = PointNear(_props[next]);
    }

    // A random prop inside the window, at most "hop" from "from". -1 = none.
    private int PickProp(Vector3 from, float camX, int not, float hop)
    {
        int chosen = -1;
        int count = 0;
        for (int i = 0; i < _props.Length; i++)
        {
            Vector3 middle = _props[i].Middle;
            if (i == not || middle.x < camX - Behind * 0.6f || middle.x > camX + Ahead * 0.9f) continue;
            if (hop < float.MaxValue && (middle - from).sqrMagnitude > hop * hop) continue;

            count++;
            if (Random.Range(0, count) == 0) chosen = i;
        }
        return chosen;
    }

    // A point in the front part of a prop. The props are see-through wireframes, so a wisp may drift through them:
    // that keeps it close to their real lines (the box around a prop is often much bigger than its lines).
    private static Vector3 PointNear(in MusicFlash.Prop prop)
    {
        Vector3 half = prop.HalfSize;
        return new Vector3(
            prop.Middle.x + Random.Range(-0.8f, 0.8f) * half.x,
            prop.Middle.y + Random.Range(-0.8f, 0.8f) * half.y,
            prop.Middle.z + Random.Range(-1f, 0.3f) * half.z - 0.5f);
    }

    private bool NearProp(Vector3 point)
    {
        for (int i = 0; i < _props.Length; i++)
        {
            Vector3 outside = Abs(point - _props[i].Middle) - _props[i].HalfSize;
            if (Mathf.Max(outside.x, Mathf.Max(outside.y, outside.z)) < LightRadius) return true;
        }
        return false;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    // The part of the screen the light circle of a wisp covers
    private float LightShare(Vector3 point)
    {
        if (Flash == null) return 0f;
        var circle = new MusicFlash.Prop { Middle = point, HalfSize = new Vector3(LightRadius, LightRadius, 0f) };
        return Flash.ScreenShare(circle, 0.01f) * 0.785f;   // a circle covers pi/4 of its box
    }
}
