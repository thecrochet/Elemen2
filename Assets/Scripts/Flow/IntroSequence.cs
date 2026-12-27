using System.Collections;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.Video;

// IntroSequence: plays once when the tutorial scene starts:
//   static flat view of the cube in the dark void (or after an optional VideoPlayer) ->
//   a pause looking at just the cube (the logo is on it) ->
//   the dark Aether ball drops from the sky, shatters the cube on impact, and lands on the floor ->
//   a beat -> the gameplay camera takes over and the input unlocks.
//
// FIX (Dec 7): the ball used to fall TWICE. While it was "held" in the sky, the character controller was still
// running its normal gravity, so the ball fell through the floor during the cube pause (the capsule is off),
// died at KillY, respawned, and then the script dropped it again. Now the held ball is pinned in place and its
// velocity is cleared every frame, so nothing moves it except this script.
//
// LOGO TO WORLD (tutorial, optional, "Orbit From Logo"): the video ends on the drawing of a cube. The real cube is then shown on the
// exact same pixels, by a camera very far away with a very small field of view (a drawing has no perspective).
// The camera then turns around the cube and comes closer while its field of view opens (dolly zoom), down to the gameplay view.
// Starts after CC_ELEMENTO (which links its own motor in Start): holding the ball before that threw an error.
[DefaultExecutionOrder(50)]
public class IntroSequence : MonoBehaviour
{
    [Header("Scene Links")]
    [Tooltip("The player. Held high in the sky during the pause, then dropped onto the cube.")]
    public CC_ELEMENTO Player;

    [Tooltip("CinemachineCamera object (Priority 20). Held static on the cube, then disabled to blend to gameplay.")]
    public GameObject IntroCamera;

    [Tooltip("Look target for the static intro camera (centre of the cube).")]
    public Transform Pivot;

    [Tooltip("The destructible cube shattered immediately when the player lands on it.")]
    public DestructibleObject IntroCube;

    [Tooltip("Optional: exact floor landing point beneath the cube. If empty, uses raycast/GroundY.")]
    public Transform LandingPoint;

    [Tooltip("Floor Y coordinate beneath the cube when LandingPoint is not assigned.")]
    public float GroundY = 0f;

    [Tooltip("Top surface Y coordinate of the cube where impact triggers destruction.")]
    public float CubeTopY = 1f;

    [Tooltip("Optional full-screen black image with a CanvasGroup (kept at alpha 0 so the cube shows right away).")]
    public CanvasGroup BlackOverlay;

    [HideInInspector]
    public CanvasGroup LogoGroup;

    [Tooltip("Optional: VideoPlayer if the intro video plays inside this same scene.")]
    public VideoPlayer IntroVideo;

    [Header("Logo video (optional)")]
    [Tooltip("The CanvasGroup that holds a black image and the video image. It covers the screen until the video is over.")]
    public CanvasGroup VideoGroup;

    [Tooltip("The image that shows the video.")]
    public RawImage VideoImage;

    [Tooltip("The last picture of the video fades into the real cube in this time.")]
    [Min(0f)] public float VideoFadeTime = 0.2f;

    [Tooltip("WEB BUILD ONLY: file name of the same video inside Assets/StreamingAssets (a browser cannot play a Video Clip). " +
             "Use a file WITHOUT sound: browsers block videos with sound before the first click. PC builds ignore this.")]
    public string WebVideoFile = "INTRO_LOGO_WEB.mp4";

    [Tooltip("Optional: a cube cut into pieces that stay on the floor. Use it instead of Intro Cube.")]
    public IntroCube Cube;

    [Tooltip("Fires when the video is over (also when the intro is skipped, or not played at all). The music starts here.")]
    public UnityEvent OnLogoGone;

    [Header("Logo to world: orbit + dolly zoom (optional)")]
    [Tooltip("Off = the camera stays still, as before.")]
    public bool OrbitFromLogo = false;

    [Tooltip("The angle of the logo. 45 / 35.264 = a perfect isometric drawing.")]
    public float LogoYaw = 45f;
    public float LogoPitch = 35.264f;

    [Tooltip("Very small = almost no perspective, like a drawing.")]
    [Range(0.5f, 20f)] public float LogoFieldOfView = 3f;

    [Tooltip("World units seen across the screen at the start. Smaller = the cube is bigger on the screen.")]
    [Min(0.1f)] public float LogoViewWidth = 30.68f;

    [Tooltip("Where the middle of the logo is in the video: pixels to the right and up from the center, for a video 1920 pixels wide.")]
    public Vector2 LogoOffset = Vector2.zero;

    [Tooltip("Seconds on the still logo, before the camera moves.")]
    [Min(0f)] public float LogoHold = 1.5f;

    [Min(0.1f)] public float OrbitTime = 3.5f;

    [Tooltip("End of the move: the field of view of the gameplay camera. Yaw, pitch and distance are the ones of Static Camera Framing.")]
    [Range(5f, 90f)] public float EndFieldOfView = 28.07586f;

    [Tooltip("End of the move: the camera looks at this point, from the Pivot.")]
    public Vector3 EndLookOffset = Vector3.zero;

    [Header("Start from the Unity splash screen (optional)")]
    [Tooltip("On = no video: the game opens on a black screen and the cube fades in exactly where the cube of the Unity " +
             "splash screen was. Its size follows the HEIGHT of the screen, like the splash. Replaces Logo View Width and Logo Offset.")]
    public bool MatchSplash = false;

    [Tooltip("Middle of the splash cube, as a share of the screen (0,0 = top left, 1,1 = bottom right), measured on a 16:9 screen.")]
    public Vector2 SplashCubeCenter = new Vector2(0.4746f, 0.5013f);

    [Tooltip("Height of the splash cube, as a share of the screen height.")]
    [Range(0.01f, 1f)] public float SplashCubeHeight = 0.1511f;

    [Tooltip("The screen shape the center was measured on (16:9 = 1.7778). The distance to the middle of the screen is kept " +
             "relative to the screen HEIGHT on other screen shapes.")]
    [Min(0.1f)] public float SplashAspect = 16f / 9f;

    [Tooltip("The cube fades in from black in this time (seconds), before Logo Hold starts.")]
    [Min(0f)] public float SplashFadeIn = 0.25f;

    [Tooltip("On = the camera clears to pure black (like the splash and the video) while the logo is seen, then back to its own colour " +
             "during the move. Works with Match Splash and with the video.")]
    public bool SplashBlackBackground = true;

    [Tooltip("On = no bloom glow around the cube while the logo is seen (the splash and the video have none). The glow comes back " +
             "during the move. Done with a temporary volume made in code: no profile asset is changed. Works with Match Splash and with the video.")]
    public bool SplashNoBloom = true;

    [Header("Switches")]
    [Tooltip("Turn off to skip the intro while building the level.")]
    public bool PlayIntro = true;

    [Tooltip("On = any key, mouse button or gamepad button skips to gameplay. Off = nothing skips the intro, and the pause menu " +
             "cannot open until it is over (its RESTART would skip the intro too).")]
    public bool AllowSkip = true;

    [Header("Timing (seconds)")]
    [Tooltip("How long the static camera looks at just the cube before the player falls from the sky.")]
    public float CubeHold = 2.5f;

    [Tooltip("Pause after landing on the ground before handing over to the gameplay camera.")]
    public float PostImpactHold = 1.0f;

    [Tooltip("Cinemachine blend duration back to the gameplay camera (0 = instant).")]
    public float BlendTime = 0f;

    [Header("Sky Drop")]
    [Tooltip("Height above the floor where the ball waits in the sky before falling.")]
    public float SkyDropHeight = 22f;

    [Tooltip("Downward fall speed in units per second.")]
    public float DropSpeed = 32f;

    [Tooltip("Ball radius (match the CC_ELEMENTO capsule radius = 0.5).")]
    public float BallRadius = 0.5f;

    [Tooltip("The ball stops on the cube for this long when it hits it (0 = no stop).")]
    [Min(0f)] public float ImpactPause = 0f;

    [Header("Static Camera Framing")]
    [Tooltip("Distance from Pivot (match the PlayerCamera distance = 32).")]
    public float Distance = 32f;

    [Tooltip("Camera yaw angle (0 = flat 2.5D side view).")]
    public float CameraYaw = 0f;

    [Tooltip("Camera pitch angle (0 or 4 = flat 2.5D side view).")]
    public float CameraPitch = 4f;

    private const float SkipGuard = 0.4f;
    private const float VideoStuckTime = 3f;    // no new picture for this long = the video is broken, go on without it

#if UNITY_WEBGL && !UNITY_EDITOR
    private const float PrepareTime = 8f;       // a browser downloads the video first: give it more time
#else
    private const float PrepareTime = VideoStuckTime;
#endif

    private static bool s_Played;

    // true once the player has the controls (also when the intro did not play at all). TutorialShortcut waits for it.
    public bool IsOver { get; private set; }

    private InputActionReference[] _actions;
    private bool[] _wasEnabled;
    private bool _locked;
    private bool _running;
    private bool _playerHeld;
    private bool _pinHeld;          // true while the ball must stay exactly at _heldPosition (the cube pause)
    private Vector3 _heldPosition;
    private KinematicCharacterMotor _motor;
    private float _age;
    private float _orbit;           // 0 = the view of the logo, 1 = the gameplay view
    private bool _logoGone;
    private bool _videoFailed;
    private CinemachineCamera _lens;
    private Camera _camera;
    private Color _cameraBackground;
    private bool _backgroundChanged;
    private Volume _noBloom;            // made in Start when SplashNoBloom is on, removed at the end of the move
    private VolumeProfile _noBloomProfile;
    private CabinetMenu _menu;          // the pause menu, switched off while the intro cannot be skipped

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_Played = false;
    }

    private bool ShouldPlay()
    {
        return PlayIntro && !s_Played && Player != null && IntroCamera != null && Pivot != null;
    }

    private void Awake()
    {
        if (PlayIntro && (Player == null || IntroCamera == null || Pivot == null))
            Debug.LogWarning("IntroSequence: Player, IntroCamera or Pivot is not linked; skipping intro.", this);

        // overlays clear right away, so the cube shows with no fade-in
        if (BlackOverlay != null) BlackOverlay.alpha = 0f;
        if (LogoGroup != null) LogoGroup.alpha = 0f;

        // black from the very first frame when a video is coming
        if (VideoGroup != null) VideoGroup.alpha = ShouldPlay() && IntroVideo != null ? 1f : 0f;
        if (VideoImage != null) VideoImage.enabled = false;

        if (IntroCamera != null) _lens = IntroCamera.GetComponent<CinemachineCamera>();

        if (!ShouldPlay() && IntroCamera != null)
            IntroCamera.SetActive(false);
    }

    private void Start()
    {
        if (!ShouldPlay())
        {
            // already seen: the pieces are on the floor
            if (Cube != null) Cube.Settle();
            LogoGone();
            IsOver = true;
            return;
        }

        s_Played = true;
        _camera = CameraView.GameCamera();
        _motor = Player.GetComponent<KinematicCharacterMotor>();
        LockInput();
        if (!AllowSkip) LockMenu();

        // park the ball high in the sky, and keep it there
        Vector3 groundPos = GetGroundCenter();
        HoldPlayerAt(groundPos + Vector3.up * SkyDropHeight);

        // the splash ends on black: the first picture is black too, and the cube fades in on it
        if (MatchSplash && OrbitFromLogo && Cube != null)
            Cube.SetFade(SplashFadeIn > 0f ? 0f : 1f);

        // around the logo (splash or video) everything is pure black, without any glow
        if (OrbitFromLogo && (MatchSplash || IntroVideo != null))
        {
            if (SplashBlackBackground && _camera != null)
            {
                _cameraBackground = _camera.backgroundColor;
                _camera.backgroundColor = Color.black;
                _backgroundChanged = true;
            }

            if (SplashNoBloom) MakeNoBloomVolume();
        }

        AimCamera();
        IntroCamera.SetActive(true);

        _running = true;
        StartCoroutine(Run());
    }

    private void Update()
    {
        if (!_running) return;

        _age += Time.unscaledDeltaTime;
        if (AllowSkip && _age > SkipGuard && AnyPress())
            Skip();
    }

    private void LateUpdate()
    {
        if (_running && IntroCamera != null && IntroCamera.activeSelf)
            AimCamera();

        // while the ball is under our control, the character controller must not move it
        if (_playerHeld && _motor != null)
        {
            _motor.BaseVelocity = Vector3.zero;

            if (_pinHeld)
                Player.MoveBallCenterTo(_heldPosition);
        }
    }

    private IEnumerator Run()
    {
        // 1. optional in-scene video first
        if (IntroVideo != null)
            yield return PlayVideo();

        LogoGone();

        if (VideoGroup != null && VideoGroup.alpha > 0f)
        {
            // the last picture of the video is still there: the real cube appears through it, on the same pixels.
            // The black image behind the video goes first: two see-through images on top of each other would darken the cube.
            if (VideoImage != null && VideoImage.enabled) HideBehindVideo();

            // (one long frame must not eat the fade: a step is at most 1/30 s)
            for (float t = 0f; t < VideoFadeTime; t += Mathf.Min(Time.deltaTime, 1f / 30f))
            {
                VideoGroup.alpha = 1f - t / VideoFadeTime;
                yield return null;
            }
            VideoGroup.alpha = 0f;
        }

        if (IntroVideo != null) IntroVideo.Stop();

        // the drawing becomes an object: the camera turns around it and the world opens
        if (OrbitFromLogo)
        {
            // the splash cube comes back without its words
            if (MatchSplash && Cube != null && SplashFadeIn > 0f)
            {
                // (one long loading frame must not eat the fade: a step is at most 1/30 s)
                for (float t = 0f; t < SplashFadeIn; t += Mathf.Min(Time.deltaTime, 1f / 30f))
                {
                    Cube.SetFade(t / SplashFadeIn);
                    yield return null;
                }
                Cube.SetFade(1f);
            }

            yield return Wait(LogoHold);

            for (float t = 0f; t < OrbitTime; t += Time.deltaTime)
            {
                _orbit = t / OrbitTime;
                if (Cube != null) Cube.SetShade(Mathf.Clamp01(_orbit * 2.5f));
                yield return null;
            }
            _orbit = 1f;
            RestoreBackground();
        }

        // 2. the cube (with its logo) alone in the void
        yield return Wait(CubeHold);

        // 3. fourth wall: the ball falls from the sky onto the cube
        Vector3 groundPos = GetGroundCenter();
        Vector3 currentPos = groundPos + Vector3.up * SkyDropHeight;
        float impactCenterY = CubeTopY + BallRadius;
        bool cubeShattered = false;

        _pinHeld = false;   // from now on this loop moves the ball

        while (currentPos.y > groundPos.y)
        {
            currentPos.y = Mathf.MoveTowards(currentPos.y, groundPos.y, DropSpeed * Time.deltaTime);
            Player.MoveBallCenterTo(currentPos);

            if (!cubeShattered && currentPos.y <= impactCenterY)
            {
                cubeShattered = true;

                // exactly on top of the cube, then a very short stop: the hit feels heavy
                if (ImpactPause > 0f)
                {
                    currentPos.y = Mathf.Max(impactCenterY, groundPos.y);
                    Player.MoveBallCenterTo(currentPos);
                }

                ShatterCubeImmediately();

                if (ImpactPause > 0f)
                    yield return Wait(ImpactPause);
            }

            yield return null;
        }

        if (!cubeShattered)
            ShatterCubeImmediately();

        Player.MoveBallCenterTo(groundPos);
        Sfx.Play(SfxType.GroundPoundImpact);
        Vfx.PlayTinted(VfxType.GroundPoundImpact, groundPos - Vector3.up * BallRadius, Quaternion.identity, PowerUpType.Aether);

        // 4. a beat on the floor
        yield return Wait(PostImpactHold);

        // 5. hand over to the gameplay camera and the player
        IntroCamera.SetActive(false);
        if (BlendTime > 0f)
            yield return Wait(BlendTime);

        Finish();
    }

    // Shows the video and waits for its last picture
    private IEnumerator PlayVideo()
    {
        bool ended = false;
        VideoPlayer.EventHandler onEnd = _ => ended = true;
        VideoPlayer.ErrorEventHandler onError = (_, message) =>
        {
            _videoFailed = true;
            Debug.LogWarning("IntroSequence: the video cannot play, going on without it. " + message, this);
        };
        IntroVideo.loopPointReached += onEnd;
        IntroVideo.errorReceived += onError;
        IntroVideo.isLooping = false;

#if UNITY_WEBGL && !UNITY_EDITOR
        if (!string.IsNullOrEmpty(WebVideoFile))
        {
            IntroVideo.source = VideoSource.Url;
            IntroVideo.url = System.IO.Path.Combine(Application.streamingAssetsPath, WebVideoFile);
            IntroVideo.audioOutputMode = VideoAudioOutputMode.None;
        }
#endif

        // a video is not "playing" while it is being prepared: wait for it first, or the wait below ends at once
        IntroVideo.Prepare();
        float stuck = 0f;
        while (!IntroVideo.isPrepared && !_videoFailed && stuck < PrepareTime)
        {
            stuck += Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // one very long loading frame must not count as "stuck"
            yield return null;
        }

        if (IntroVideo.isPrepared && !_videoFailed)
        {
            IntroVideo.Play();

            long lastFrame = -1;
            stuck = 0f;

            while (!ended && !_videoFailed && stuck < VideoStuckTime)
            {
                if (IntroVideo.frame != lastFrame)
                {
                    lastFrame = IntroVideo.frame;
                    stuck = 0f;

                    if (VideoImage != null && !VideoImage.enabled && IntroVideo.texture != null)
                    {
                        VideoImage.texture = IntroVideo.texture;
                        VideoImage.enabled = true;
                    }
                }

                // some files never report their end: the last picture, still there after a moment, is the end too
                if (stuck > 0.15f && IntroVideo.frameCount > 0 && lastFrame >= (long)IntroVideo.frameCount - 2)
                    ended = true;

                stuck += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }
        }

        IntroVideo.loopPointReached -= onEnd;
        IntroVideo.errorReceived -= onError;
    }

    private void HideBehindVideo()
    {
        Graphic[] images = VideoGroup.GetComponentsInChildren<Graphic>();
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != VideoImage) images[i].enabled = false;
        }
    }

    private void LogoGone()
    {
        if (_logoGone) return;

        _logoGone = true;
        OnLogoGone?.Invoke();
    }

    private void ShatterCubeImmediately()
    {
        if (Cube != null && !Cube.IsBroken)
        {
            Cube.Break();
            Sfx.Play(SfxType.BlockBreak);
        }

        if (IntroCube == null) return;

        if (!IntroCube.IsBroken)
            IntroCube.TakeHit(HitSource.GroundPound, Vector3.down);

        // colliders off right away, so the controller never lands on the cube
        Collider[] cols = IntroCube.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;
    }

    private void Skip()
    {
        StopAllCoroutines();

        if (IntroVideo != null)
            IntroVideo.Stop();

        if (VideoGroup != null) VideoGroup.alpha = 0f;
        LogoGone();

        // straight to the gameplay view, with the pieces already on the floor
        _orbit = 1f;
        AimCamera();
        if (Cube != null) Cube.Settle();

        ShatterCubeImmediately();
        Finish();
    }

    private void RestoreBackground()
    {
        RemoveNoBloomVolume();
        if (!_backgroundChanged || _camera == null) return;

        _camera.backgroundColor = _cameraBackground;
        _backgroundChanged = false;
    }

    // A global volume above every other one, with every screen effect at 0. Its weight goes from 1 to 0 during the move,
    // while the glass of the cabinet (CabinetGlass) fades in.
    private void MakeNoBloomVolume()
    {
        _noBloomProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        _noBloomProfile.hideFlags = HideFlags.DontSave;
        Bloom bloom = _noBloomProfile.Add<Bloom>(true);
        bloom.intensity.Override(0f);

        // the video has no vignette, grain or colour correction either: the cube must have exactly its colours
        _noBloomProfile.Add<Vignette>().intensity.Override(0f);
        _noBloomProfile.Add<FilmGrain>().intensity.Override(0f);
        ColorAdjustments colors = _noBloomProfile.Add<ColorAdjustments>();
        colors.contrast.Override(0f);
        colors.saturation.Override(0f);
        CabinetGlass.Visibility = 0f;

        var holder = new GameObject("Intro_NoBloom (temporary)") { hideFlags = HideFlags.DontSave };
        holder.transform.SetParent(transform, false);
        _noBloom = holder.AddComponent<Volume>();
        _noBloom.isGlobal = true;
        _noBloom.priority = 1000f;
        _noBloom.weight = 1f;
        _noBloom.sharedProfile = _noBloomProfile;
    }

    private void RemoveNoBloomVolume()
    {
        if (_noBloom != null) Destroy(_noBloom.gameObject);
        if (_noBloomProfile != null) Destroy(_noBloomProfile);
        _noBloom = null;
        _noBloomProfile = null;
        CabinetGlass.Visibility = 1f;
    }

    private void Finish()
    {
        _running = false;
        RestoreBackground();
        if (Cube != null) Cube.SetFade(1f);

        if (BlackOverlay != null) BlackOverlay.alpha = 0f;
        if (IntroCamera != null) IntroCamera.SetActive(false);

        ReleasePlayer(GetGroundCenter());
        UnlockInput();
        UnlockMenu();
        IsOver = true;
    }

    private Vector3 GetGroundCenter()
    {
        if (LandingPoint != null)
            return new Vector3(LandingPoint.position.x, LandingPoint.position.y + BallRadius, 0f);

        // switch the cube colliders off for a moment so the ray finds the floor under it
        Collider[] cubeColliders = IntroCube != null ? IntroCube.GetComponentsInChildren<Collider>() : null;
        bool[] was = null;

        if (cubeColliders != null)
        {
            was = new bool[cubeColliders.Length];
            for (int i = 0; i < cubeColliders.Length; i++)
            {
                was[i] = cubeColliders[i].enabled;
                cubeColliders[i].enabled = false;
            }
        }

        Vector3 rayStart = new Vector3(Pivot.position.x, Pivot.position.y + 2f, 0f);
        bool hitFloor = Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore);

        // put them back as they were (a shattered cube stays switched off)
        if (cubeColliders != null)
        {
            for (int i = 0; i < cubeColliders.Length; i++)
                cubeColliders[i].enabled = was[i];
        }

        if (hitFloor)
            return new Vector3(Pivot.position.x, hit.point.y + BallRadius, 0f);

        return new Vector3(Pivot.position.x, GroundY + BallRadius, 0f);
    }

    private void HoldPlayerAt(Vector3 centerPos)
    {
        if (Player == null) return;

        Player.BeginScriptedExit();
        _heldPosition = centerPos;
        Player.MoveBallCenterTo(centerPos);
        _playerHeld = true;
        _pinHeld = true;
    }

    private void ReleasePlayer(Vector3 centerPos)
    {
        if (Player == null || !_playerHeld) return;

        _playerHeld = false;
        _pinHeld = false;

        // find the exact floor under the ball so it spawns with no air gap
        float floorY = centerPos.y - BallRadius;
        if (Physics.Raycast(new Vector3(centerPos.x, centerPos.y + 0.5f, 0f), Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            floorY = hit.point.y;

        Vector3 exactFeetPos = new Vector3(centerPos.x, floorY, 0f);
        Player.Respawn(exactFeetPos, Quaternion.identity, Player.StartingPower);
    }

    private void AimCamera()
    {
        if (OrbitFromLogo) PlaceOrbitCamera(_orbit);
        else PlaceCamera(CameraYaw, CameraPitch);
    }

    // 0 = the view of the logo, 1 = the gameplay view. The field of view gives the perspective, then the distance is chosen
    // so that the cube keeps the wanted size on the screen: that is the dolly zoom.
    private void PlaceOrbitCamera(float progress)
    {
        float k = Mathf.Clamp01(progress);
        k = k * k * k * (k * (k * 6f - 15f) + 10f);   // starts and stops very softly

        // the start of the move: from the video (width + pixels) or from the splash screen (shares of the screen height)
        float startWidth = LogoViewWidth;
        Vector2 offset = LogoOffset * (LogoViewWidth / 1920f);
        if (MatchSplash)
        {
            float startHeight = SplashViewHeight();
            float aspect = _camera != null ? _camera.aspect : 16f / 9f;
            startWidth = startHeight * aspect;
            offset = new Vector2((SplashCubeCenter.x - 0.5f) * SplashAspect, 0.5f - SplashCubeCenter.y) * startHeight;
        }
        offset *= 1f - k;

        float endWidth = 2f * Distance * CameraView.HalfWidth(_camera, EndFieldOfView);
        float width = startWidth * Mathf.Pow(endWidth / startWidth, k);
        float fieldOfView = Mathf.Lerp(LogoFieldOfView, EndFieldOfView, k);
        float distance = width / (2f * CameraView.HalfWidth(_camera, fieldOfView));

        Quaternion rotation = Quaternion.Euler(Mathf.Lerp(LogoPitch, CameraPitch, k), Mathf.Lerp(LogoYaw, CameraYaw, k), 0f);
        Vector3 look = Pivot.position + EndLookOffset * k - rotation * new Vector3(offset.x, offset.y, 0f);

        IntroCamera.transform.SetPositionAndRotation(look - rotation * Vector3.forward * distance, rotation);
        if (_lens != null) _lens.Lens.FieldOfView = fieldOfView;

        // the black of the splash goes back to the colour of the level while the world opens
        if (_backgroundChanged && _camera != null)
            _camera.backgroundColor = Color.LerpUnclamped(Color.black, _cameraBackground, k);
        if (_noBloom != null)
        {
            _noBloom.weight = 1f - k;
            CabinetGlass.Visibility = k;
        }
    }

    // World units seen from the top to the bottom of the screen at the start, so the cube is as tall as the splash cube.
    // The cube seen from (yaw, pitch) is cos(pitch) + sin(pitch) x (|sin yaw| + |cos yaw|) sides tall (almost no perspective).
    private float SplashViewHeight()
    {
        float side = Cube != null ? Cube.Size : 2f;
        float pitch = LogoPitch * Mathf.Deg2Rad;
        float yaw = LogoYaw * Mathf.Deg2Rad;
        float cubeHeight = side * (Mathf.Cos(pitch) + Mathf.Sin(pitch) * (Mathf.Abs(Mathf.Sin(yaw)) + Mathf.Abs(Mathf.Cos(yaw))));
        return cubeHeight / Mathf.Max(SplashCubeHeight, 0.01f);
    }

    private void PlaceCamera(float yaw, float pitch)
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 position = Pivot.position - rotation * Vector3.forward * Distance;
        IntroCamera.transform.SetPositionAndRotation(position, rotation);
    }

    private static IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    private void LockInput()
    {
        if (_locked || Player == null) return;

        _actions = new InputActionReference[]
        {
            Player.MoveAction, Player.JumpAction, Player.DashAction, Player.GroundPoundAction,
            Player.RunAction, Player.GravityFlipAction, Player.GlideAction
        };
        _wasEnabled = new bool[_actions.Length];

        for (int i = 0; i < _actions.Length; i++)
        {
            if (_actions[i] == null || _actions[i].action == null) continue;
            _wasEnabled[i] = _actions[i].action.enabled;
            if (_wasEnabled[i]) _actions[i].action.Disable();
        }
        _locked = true;
    }

    private void UnlockInput()
    {
        if (!_locked) return;

        for (int i = 0; i < _actions.Length; i++)
        {
            if (_actions[i] == null || _actions[i].action == null) continue;
            if (_wasEnabled[i]) _actions[i].action.Enable();
        }
        _locked = false;
    }

    private void LockMenu()
    {
        _menu = FindFirstObjectByType<CabinetMenu>();   // finds it only when it is switched on
        if (_menu != null) _menu.enabled = false;
    }

    private void UnlockMenu()
    {
        if (_menu != null) _menu.enabled = true;
        _menu = null;
    }

    private static bool AnyPress()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;

        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
            || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
            || pad.startButton.wasPressedThisFrame)) return true;

        return false;
    }

    private void OnDestroy()
    {
        RemoveNoBloomVolume();
        UnlockInput();
    }

    private void OnDrawGizmosSelected()
    {
        if (Pivot == null) return;

        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(Pivot.position, 0.5f);

        Gizmos.color = Color.cyan;
        Vector3 camPos = Pivot.position - Quaternion.Euler(CameraPitch, CameraYaw, 0f) * Vector3.forward * Distance;
        Gizmos.DrawLine(Pivot.position, camPos);

        Vector3 ground = GetGroundCenter();
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(ground + Vector3.up * SkyDropHeight, ground);
    }
}