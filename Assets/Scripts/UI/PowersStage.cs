using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The little photo studio of the POWERS page.
//
// A real ball (with the real ball materials) floats far away from the level, wrapped in its element's
// ambient VFX made bigger ("amplified"), and replays the burst of its move every few seconds.
// A camera films it into a RenderTexture that the menu shows on the left (a RawImage).
// The same studio also takes the small icons of the list (one quick photo per power, no VFX).
//
// It works while the game is paused (Time.timeScale = 0): every particle runs on unscaled time.
//
// SETUP: the builder (GameObject > Elemento > UI > Powers Panel) creates it inside the menu and fills it.
// Leave this object switched OFF: the POWERS page switches it on only while it is open.
// At Play it leaves the menu canvas (so the canvas scale never shrinks it) and waits at Stage Position.
public class PowersStage : MonoBehaviour
{
    [System.Serializable]
    public class Look
    {
        [Tooltip("Which power this look belongs to. None = the base electricity (ION SURGE).")]
        public PowerUpType Power = PowerUpType.None;

        [Tooltip("The ball material (the same ones as on the Player's BallVisuals).")]
        public Material BallMaterial;

        [Tooltip("Child object: the element's ambient VFX (FX_Ambient...). Made bigger and stronger at Play.")]
        public GameObject Aura;

        [Tooltip("Child object: the burst of the move (FX_DashStart...). Replayed every 'Signature Every' seconds. Optional.")]
        public ParticleSystem Signature;

        [Tooltip("Child object shown with this look, in the preview AND the icon (the glider for Air). Optional.")]
        public GameObject Extra;

        [Tooltip("On = the Signature burst takes the Tint color. Off = it keeps its own colors.")]
        public bool TintSignature = true;

        public Color Tint = Color.white;
    }

    [Header("Parts (filled by the builder)")]
    public Camera StageCamera;

    [Tooltip("Bobs up and down. The Aura, Signature and Extra objects are its children.")]
    public Transform Pivot;

    [Tooltip("The sphere. It spins.")]
    public Renderer Ball;

    public Look[] Looks;

    [Header("Where the studio waits during Play")]
    [Tooltip("Far from every level, so no game camera ever sees it. Change it only if a level reaches this place.")]
    public Vector3 StagePosition = new Vector3(0f, -5000f, 0f);

    [Header("Pictures")]
    [Tooltip("Size in pixels of the big picture on the left.")]
    [Range(256, 1024)] public int PreviewSize = 640;

    [Tooltip("Size in pixels of the small icons of the list.")]
    [Range(32, 256)] public int IconSize = 128;

    [Tooltip("On = the stage camera uses the level's post processing (bloom makes the ball glow).")]
    public bool UsePostProcessing = true;

    [Header("Motion (in real seconds: the game is paused)")]
    [Tooltip("Degrees per second the ball turns.")]
    public float SpinSpeed = 35f;

    [Tooltip("How far the ball floats up and down (units).")]
    public float BobHeight = 0.05f;

    [Tooltip("Floats per second.")]
    public float BobSpeed = 0.6f;

    [Header("Amplified powers")]
    [Tooltip("Size of the ambient VFX compared to the game (1 = same as in the game).")]
    [Min(0.1f)] public float AuraScale = 1.4f;

    [Tooltip("How many more particles than in the game (1 = same).")]
    [Min(0f)] public float AuraBoost = 2f;

    [Tooltip("Seconds between two bursts of the move. 0 = never.")]
    [Min(0f)] public float SignatureEvery = 2.5f;

    [Header("Icons")]
    [Tooltip("Angle of the ball in the icons (degrees around the vertical).")]
    public float IconAngle = 25f;

    public RenderTexture Preview => _preview;

    private RenderTexture _preview;
    private readonly Dictionary<PowerUpType, RenderTexture> _icons = new Dictionary<PowerUpType, RenderTexture>();
    private bool _prepared;
    private int _shown = -1;
    private float _signatureTimer;
    private Vector3 _pivotHome;
    private float _time;

    // ------------------------------------------------------------------
    // OPEN / CLOSE (called by PowersPanel)
    // ------------------------------------------------------------------
    public void Open(Color background)
    {
        gameObject.SetActive(true);
        Prepare();

        if (StageCamera != null)
        {
            background.a = 1f;
            StageCamera.backgroundColor = background;
            StageCamera.targetTexture = _preview;
            StageCamera.enabled = true;
        }
    }

    public void Close()
    {
        if (StageCamera != null) StageCamera.enabled = false;
        gameObject.SetActive(false);
    }

    // Shows one power in the big picture (the aura and the burst start again)
    public void Show(PowerUpType power)
    {
        int index = IndexOf(power);
        _shown = index;

        for (int i = 0; Looks != null && i < Looks.Length; i++)
        {
            Look look = Looks[i];
            bool on = i == index;

            SetActive(look.Aura, on);
            SetActive(look.Extra, on);

            if (look.Signature != null)
                look.Signature.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if (index < 0) return;

        Look shown = Looks[index];
        if (Ball != null && shown.BallMaterial != null) Ball.sharedMaterial = shown.BallMaterial;

        if (shown.Aura != null)
        {
            foreach (ParticleSystem system in shown.Aura.GetComponentsInChildren<ParticleSystem>(true))
                system.Play(false);
        }

        PlaySignature(shown);
        _signatureTimer = SignatureEvery;
    }

    // One small picture of a power, without VFX (the Extra stays, so Air shows its glider).
    // Taken once, then kept. Call it while the stage is open.
    public Texture GetIcon(PowerUpType power)
    {
        if (_icons.TryGetValue(power, out RenderTexture saved) && saved != null && saved.IsCreated())
            return saved;

        int index = IndexOf(power);
        if (index < 0 || StageCamera == null || Ball == null) return null;

        RenderTexture icon = new RenderTexture(IconSize, IconSize, 16, RenderTextureFormat.Default);
        icon.name = "PowerIcon_" + power;
        icon.Create();

        // only the ball (and its Extra) of this power
        Material oldMaterial = Ball.sharedMaterial;
        Quaternion oldRotation = Ball.transform.localRotation;
        Vector3 oldPivot = Pivot != null ? Pivot.localPosition : Vector3.zero;
        bool[] auraWasOn = new bool[Looks.Length];
        bool[] extraWasOn = new bool[Looks.Length];

        for (int i = 0; i < Looks.Length; i++)
        {
            auraWasOn[i] = Looks[i].Aura != null && Looks[i].Aura.activeSelf;
            extraWasOn[i] = Looks[i].Extra != null && Looks[i].Extra.activeSelf;
            SetActive(Looks[i].Aura, false);
            SetActive(Looks[i].Extra, i == index);
        }

        if (Looks[index].BallMaterial != null) Ball.sharedMaterial = Looks[index].BallMaterial;
        Ball.transform.localRotation = Quaternion.Euler(0f, IconAngle, 0f);
        if (Pivot != null) Pivot.localPosition = _pivotHome;

        RenderOnce(icon);

        // back as it was
        Ball.sharedMaterial = oldMaterial;
        Ball.transform.localRotation = oldRotation;
        if (Pivot != null) Pivot.localPosition = oldPivot;

        for (int i = 0; i < Looks.Length; i++)
        {
            SetActive(Looks[i].Aura, auraWasOn[i]);
            SetActive(Looks[i].Extra, extraWasOn[i]);
        }

        _icons[power] = icon;
        return icon;
    }

    // ------------------------------------------------------------------
    // SETUP (once, the first time the page opens)
    // ------------------------------------------------------------------
    private void Prepare()
    {
        if (_prepared) return;
        _prepared = true;

        // leave the canvas: a canvas is scaled with the screen size, the studio must keep its real size
        transform.SetParent(null, false);
        transform.SetPositionAndRotation(StagePosition, Quaternion.identity);
        transform.localScale = Vector3.one;

        if (Pivot != null) _pivotHome = Pivot.localPosition;

        _preview = new RenderTexture(PreviewSize, PreviewSize, 24, RenderTextureFormat.DefaultHDR);
        _preview.name = "PowersPreview";
        _preview.Create();

        if (StageCamera != null)
        {
            StageCamera.enabled = false;
            StageCamera.clearFlags = CameraClearFlags.SolidColor;
            StageCamera.targetTexture = _preview;

            UniversalAdditionalCameraData data = StageCamera.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = UsePostProcessing;
        }

        if (Looks == null) Looks = new Look[0];

        foreach (Look look in Looks)
        {
            if (look.Aura != null)
            {
                look.Aura.transform.localScale = Vector3.one * AuraScale;

                foreach (ParticleSystem system in look.Aura.GetComponentsInChildren<ParticleSystem>(true))
                {
                    PausedProof(system);

                    ParticleSystem.MainModule main = system.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // follows Aura Scale

                    ParticleSystem.EmissionModule emission = system.emission;
                    emission.rateOverTimeMultiplier *= AuraBoost;
                }

                look.Aura.SetActive(false);
            }

            if (look.Signature != null)
            {
                foreach (ParticleSystem system in look.Signature.GetComponentsInChildren<ParticleSystem>(true))
                {
                    PausedProof(system);

                    ParticleSystem.MainModule main = system.main;
                    main.playOnAwake = false;
                    main.loop = false;
                    if (look.TintSignature) main.startColor = look.Tint;
                }

                look.Signature.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            SetActive(look.Extra, false);
        }
    }

    // particles keep moving while the menu has frozen the game clock
    private static void PausedProof(ParticleSystem system)
    {
        ParticleSystem.MainModule main = system.main;
        main.useUnscaledTime = true;
    }

    // ------------------------------------------------------------------
    // MOTION (unscaled: the game is paused)
    // ------------------------------------------------------------------
    private void Update()
    {
        float delta = Time.unscaledDeltaTime;
        _time += delta;

        if (Ball != null)
            Ball.transform.Rotate(0f, SpinSpeed * delta, 0f, Space.World);

        if (Pivot != null)
            Pivot.localPosition = _pivotHome + Vector3.up * (Mathf.Sin(_time * BobSpeed * Mathf.PI * 2f) * BobHeight);

        if (SignatureEvery <= 0f || _shown < 0 || Looks == null || _shown >= Looks.Length) return;

        _signatureTimer -= delta;
        if (_signatureTimer > 0f) return;

        _signatureTimer = SignatureEvery;
        PlaySignature(Looks[_shown]);
    }

    private static void PlaySignature(Look look)
    {
        if (look.Signature == null) return;

        look.Signature.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        look.Signature.Play(true);
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private int IndexOf(PowerUpType power)
    {
        for (int i = 0; Looks != null && i < Looks.Length; i++)
            if (Looks[i].Power == power) return i;

        return -1;
    }

    private void RenderOnce(RenderTexture target)
    {
        RenderTexture old = StageCamera.targetTexture;

        // the URP way first (Unity 6), the old way if this pipeline refuses
        RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest();
        if (RenderPipeline.SupportsRenderRequest(StageCamera, request))
        {
            request.destination = target;
            RenderPipeline.SubmitRenderRequest(StageCamera, request);
        }
        else
        {
            StageCamera.targetTexture = target;
            StageCamera.Render();
        }

        StageCamera.targetTexture = old;
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active) go.SetActive(active);
    }

    private void OnDestroy()
    {
        if (_preview != null) Destroy(_preview);

        foreach (RenderTexture icon in _icons.Values)
            if (icon != null) Destroy(icon);

        _icons.Clear();
    }
}
