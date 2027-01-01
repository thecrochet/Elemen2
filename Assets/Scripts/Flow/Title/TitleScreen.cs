using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Elemento.Audio;

// TitleScreen: the title of the game IS the hub, seen from afar inside the EKA-87 frame (CINE3).
// It only plays when it is asked for (RequestTitle): by Boot (a save exists) or by the tutorial's world reveal
// (TitleReveal). Coming back from a level, the hub opens as usual and this object stays asleep (no cost).
//
//   1) the frame: from Boot it draws itself out of the black; from the tutorial the reveal's lines become it
//   2) crosshairs and ruler ticks grow, "EKA-87" and the corner "87" light up
//   3) PRESS START (the MainMenu copy inside the frame) breathes about once a second
//      (TitleReveal, Title Over World: PRESS START was already pressed over the tutorial, 1 to 4 are skipped)
//   4) from the tutorial: PRESS START goes straight in. From Boot: the 3 save files (MainMenu). The file already loaded
//      goes in; another file loads the hub again and dives (RequestDive); an empty file loads the tutorial
//      Behind all this the hub is always there, very dark (the mask of HubLightDirector).
//   5) going in is ONE shot: the camera flies through the frame, down to the ball that appears far ahead (glitch shell), a circle of
//      light leaves the ball (HubLightDirector), the camera goes back up without stopping and lands on the gameplay camera's own
//      view; then the gameplay camera takes over and control starts.
//
// While it plays: the ball is hidden (drawn at size 0) and its controls are off, the gameplay camera keeps computing
// its view (so the dive can land on it) but does not read the mouse / stick, the pause menu is off
// (the old PauseMenu AND the cabinet menu ElementoMenu: both answer to Esc / Start, the same buttons as PRESS START).
// (Execution order 100: its LateUpdate runs after BallVisuals, which puts the ball's normal size back every frame.)
[DefaultExecutionOrder(100)]
public class TitleScreen : MonoBehaviour
{
    [Header("Links (this scene)")]
    [Tooltip("The overlay with the frame and the title texts.")]
    public TitleFrame Frame;
    [Tooltip("The menu pages (a MainMenu, its object switched OFF in the scene: this script switches it on at PRESS START).")]
    public MainMenu Menu;
    public CC_ELEMENTO Player;
    [Tooltip("The gameplay Cinemachine camera of the hub (the CameraRig's).")]
    public CinemachineCamera GameplayCamera;
    [Tooltip("A Cinemachine camera of its own, higher priority, no Follow / Look At, its object switched OFF in the scene.")]
    public CinemachineCamera TitleCamera;
    [Tooltip("Where the title camera looks from (position + rotation). Select this object to see its view.")]
    public Transform TitleView;
    [Range(5f, 90f)] public float TitleFieldOfView = 30f;
    [Tooltip("Optional: the cyan grid laid on the floor for the title (TitleGrid material).")]
    public Renderer FloorGrid;
    [Tooltip("Optional: the glitch shell the ball materializes in (a sphere with the TitleBallGlitch material).")]
    public Renderer BallShell;

    [Header("Appear (seconds)")]
    [Tooltip("From Boot: the black of the Boot screen opens on the title.")]
    [Min(0.01f)] public float BlackFadeTime = 0.6f;
    [Tooltip("From Boot: the frame lines draw themselves.")]
    [Min(0.05f)] public float FrameDrawTime = 1.5f;
    [Tooltip("Crosshairs, ruler ticks and corner overshoots grow.")]
    [Min(0.05f)] public float DetailTime = 0.6f;
    [Min(0f)] public float TitleDelay = 0.15f;
    [Tooltip("\"EKA-87\" lights up like a neon tube (a smooth fade when Flashes is OFF).")]
    [Min(0.05f)] public float TitleTime = 0.8f;
    [Min(0f)] public float PressStartDelay = 0.5f;
    [Tooltip("Safety: from the tutorial, the frame draws itself if the reveal has not handed over after this long.")]
    [Min(0.5f)] public float WaitForReveal = 10f;

    [Header("Into the hub (seconds)")]
    [Tooltip("The ball starts to appear, far ahead in the dark.")]
    [Min(0f)] public float BallAppearTime = 0.2f;
    [Tooltip("The ball materializes in this time.")]
    [Min(0.05f)] public float MaterializeTime = 0.8f;
    [Tooltip("The camera is the closest to the ball. The burst of light comes at the same time: HubLightDirector > Reveal Burst Time.")]
    [Min(0.1f)] public float LowPointTime = 1.15f;
    [Tooltip("The camera lands on the gameplay view: the player has control.")]
    [Min(0.2f)] public float LandingTime = 3.2f;

    [Header("Into the hub: another entry (the hub loads again under the picture of the page)")]
    [Tooltip("The picture stays until the new hub runs smoothly, but never longer than this after the load (real seconds).")]
    [Min(0f)] public float SettleTimeout = 1.5f;
    [Tooltip("The picture melts into the new hub, which shows the same page (seconds). The shot starts at the same moment.")]
    [Min(0.01f)] public float PictureFadeTime = 0.1f;

    [Header("The camera path (down to the ball, then up)")]
    [Tooltip("How far from the ball the camera is at the closest point (world units).")]
    [Min(1f)] public float CloseDistance = 5.8f;
    [Tooltip("Its height above the middle of the ball at that point.")]
    public float CloseHeight = 1.5f;
    [Tooltip("The scoop: how fast the camera is already going up at the closest point (units per second). 0 = it would stop there for an instant.")]
    [Range(0f, 12f)] public float Swing = 3f;
    [Tooltip("The same to the side. Keep it very small.")]
    [Range(-3f, 3f)] public float SwingSide = 0.3f;

    [Header("The hub behind the title and the menus")]
    [Tooltip("How much the title hides the hub OUTSIDE its frame. 1 = opaque.")]
    [Range(0f, 1f)] public float CoverOutside = 0.35f;
    [Tooltip("How much it hides the hub INSIDE its frame. 1 = the strength of the material. The slate of the pages adds its own (MenuSlate > Screen Opacity).")]
    [Range(0f, 1f)] public float CoverInside = 0.15f;

    [Header("Look")]
    [Tooltip("Strength of the big title while a menu page (not PRESS START) is open. 0 = hidden by the slate of the page.")]
    [Range(0f, 1f)] public float MenuTitleStrength = 0f;
    [Min(0.05f)] public float MenuDimTime = 0.25f;
    [Tooltip("Strength of the grid on the floor (Floor Grid). The hub is dark behind the title: almost nothing.")]
    [Range(0f, 1f)] public float GridStrength = 0.1f;
    [Tooltip("The page is a window this far in front of the camera (world units): it grows as the camera comes close. Smaller = it grows faster. Keep it above the length of the way to the ball.")]
    [Min(25f)] public float WindowDistance = 38f;
    [Tooltip("The texts and the boxes of the page have thinned out this long after the start (seconds).")]
    [Min(0.1f)] public float PageThinTime = 0.8f;
    [Tooltip("Sparks around the ball while it appears. Choose a small effect: a big one is cut by the floor.")]
    public VfxType AppearSparks = VfxType.GlideOpen;
    [Tooltip("The sparks come again after this time, until the ball is whole (seconds).")]
    [Min(0.05f)] public float SparksEvery = 0.18f;
    [Tooltip("The effect of the burst, when the circle of light leaves the ball. Not with Flashes off.")]
    public VfxType BurstEffect = VfxType.GravityFlip;
    [Tooltip("The ball flashes white at the burst: brightness of the flash (its colour and its time: HubLightDirector > Burst Color, Burst Flash Time). Not with Flashes off.")]
    [Range(0f, 12f)] public float BallFlash = 4f;
    [Tooltip("The flash grows to this size, compared to the ball.")]
    [Range(1f, 3f)] public float BallFlashSize = 1.35f;
    [Tooltip("Size of the glitch shell compared to the ball.")]
    [Min(1f)] public float ShellSize = 1.08f;

    [Header("Test (Editor only)")]
    [Tooltip("On = the title plays when you press Play in this scene (as from Boot).")]
    public bool TestInEditor = false;
    [Tooltip("With Test In Editor: PRESS START goes straight in, like coming from the tutorial.")]
    public bool TestStraightIn = false;

    // ---- who asked for the title (read once by the next TitleScreen that wakes up) ----
    private enum Origin { None, Boot, Tutorial, Dive }
    private static Origin s_Request;
    private static bool s_OpenFiles;     // RequestFiles: the menu opens on SELECT A FILE, not on PRESS START

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_Request = Origin.None;
        s_OpenFiles = false;
        Current = null;
        s_Picture = null;
        s_Shot = null;
    }

    // Boot (fromTutorial = false) or the tutorial's world reveal (true) call this just before the hub loads
    public static void RequestTitle(bool fromTutorial)
    {
        s_Request = fromTutorial ? Origin.Tutorial : Origin.Boot;
        s_OpenFiles = false;
    }

    // Like RequestTitle(false), but once the title is drawn the menu opens on SELECT A FILE (no PRESS START).
    // The pause menu of the web build uses it (RETURN TO SAVE FILES). Call it just before the hub loads.
    public static void RequestFiles()
    {
        s_Request = Origin.Boot;
        s_OpenFiles = true;
    }

    // The title menu chose ANOTHER save file: the hub loads again with that progress. The page on screen is frozen over the load, the
    // new hub shows the same page under it, and the shot starts from there. Call it at the end of a frame, just before the load.
    public static void RequestDive()
    {
        s_Request = Origin.Dive;
        DropPicture();

        s_Picture = new GameObject("FrozenPage");
        DontDestroyOnLoad(s_Picture);
        Canvas canvas = s_Picture.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;   // over everything

        RawImage image = new GameObject("Picture").AddComponent<RawImage>();
        image.raycastTarget = false;
        image.rectTransform.SetParent(s_Picture.transform, false);
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        TitleReveal.Capture(ref s_Shot, image);

        Destroy(s_Picture, 20f);       // safety: a hub with no title would never take it away
    }

    private static GameObject s_Picture;     // the frozen page, alive through the load
    private static RenderTexture s_Shot;

    private static void DropPicture()
    {
        if (s_Picture != null) Destroy(s_Picture);
        s_Picture = null;
        if (s_Shot == null) return;
        s_Shot.Release();
        Destroy(s_Shot);
        s_Shot = null;
    }

    // the title playing right now (null = none)
    public static TitleScreen Current { get; private set; }

    // true once the title camera is on screen (the reveal waits for it before showing the hub)
    public bool Ready { get; private set; }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int AppearId = Shader.PropertyToID("_Appear");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

    private bool _waitForReveal;     // the frame comes from the reveal's lines
    private bool _openFiles;         // the menu opens on SELECT A FILE (RequestFiles)
    private bool _straightIn;        // PRESS START goes straight in (coming from the tutorial)
    private bool _frameFormed;
    private bool _complete;          // the reveal showed the whole title out of the black: no light-up
    private bool _startPressed;      // PRESS START was pressed over the tutorial world: straight to the ball and the dive
    private bool _diveOnly;          // another save file was chosen: the same page again, then the shot
    private bool _entering;
    private int _lateUpdates;

    private BallVisuals _ball;
    private float _ballScale = 1f;
    private float _ballSize = 1f;     // the drawn size of the ball (read before hiding it)
    private MenuSlate _page;          // the open page, during the shot
    private Material _grid;
    private Material _shell;
    private CinemachineInputAxisController _axis;
    private CinemachineVirtualCameraBase.StandbyUpdateMode _standby;
    private PauseMenu[] _pauses;
    private CabinetMenu[] _cabinets;
    private bool[] _cabinetWasOn;
    private CursorLockMode _cursorLock;
    private bool _cursorVisible;
    private InputActionReference[] _actions;
    private bool[] _wasEnabled;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        Origin origin = s_Request;
        s_Request = Origin.None;
        _openFiles = s_OpenFiles && origin == Origin.Boot;
        s_OpenFiles = false;

#if UNITY_EDITOR
        if (origin == Origin.None && TestInEditor) origin = TestStraightIn ? Origin.Tutorial : Origin.Boot;
#endif

        if (FloorGrid != null) _grid = FloorGrid.material;     // our own copies
        if (BallShell != null) _shell = BallShell.material;

        bool linked = Frame != null && Menu != null && Player != null && GameplayCamera != null && TitleCamera != null && TitleView != null;
        if (origin != Origin.None && !linked)
            Debug.LogWarning("TitleScreen: a link is missing (Frame, Menu, Player, Gameplay Camera, Title Camera or Title View), no title.", this);

        if (origin == Origin.None || !linked)
        {
            DropPicture();
            Sleep();
            return;
        }

        Current = this;
        _waitForReveal = origin == Origin.Tutorial && TitleRevealComing();
        _straightIn = origin == Origin.Tutorial;
        _diveOnly = origin == Origin.Dive;

        // the ball: hidden, controls off
        _ball = Player.GetComponentInChildren<BallVisuals>();
        _ballSize = _ball != null && _ball.BallMesh != null ? _ball.BallMesh.lossyScale.x : 1f;   // before it is shrunk
        _ballScale = 0f;
        LockInput();

        // the cameras: ours on the title view; the gameplay one keeps computing its view but ignores the stick / mouse
        TitleCamera.OutputChannel = GameplayCamera.OutputChannel;   // the brain only listens to the rig's channel
        TitleCamera.Lens = GameplayCamera.Lens;
        TitleCamera.Lens.FieldOfView = TitleFieldOfView;
        TitleCamera.transform.SetPositionAndRotation(TitleView.position, TitleView.rotation);
        TitleCamera.gameObject.SetActive(true);

        _standby = GameplayCamera.StandbyUpdate;
        GameplayCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
        _axis = GameplayCamera.GetComponent<CinemachineInputAxisController>();
        if (_axis != null) _axis.enabled = false;

        _pauses = FindObjectsByType<PauseMenu>(FindObjectsSortMode.None);
        foreach (PauseMenu pause in _pauses) pause.enabled = false;

        // the cabinet menu (ElementoMenu prefab) would open on the same Esc / Start as PRESS START
        _cabinets = FindObjectsByType<CabinetMenu>(FindObjectsSortMode.None);
        _cabinetWasOn = new bool[_cabinets.Length];
        for (int i = 0; i < _cabinets.Length; i++)
        {
            _cabinetWasOn[i] = _cabinets[i].enabled;
            _cabinets[i].enabled = false;
        }

        _cursorLock = Cursor.lockState;
        _cursorVisible = Cursor.visible;

        Frame.gameObject.SetActive(true);
        Frame.SetPass(1f);
        Frame.SetTitle(0f, 0f);
        Frame.SetLines(0f, 0f, 1f);
        Frame.SetBackground(CoverOutside, CoverInside, _waitForReveal || _diveOnly ? 0f : 1f);
        Menu.gameObject.SetActive(false);

        if (FloorGrid != null) FloorGrid.enabled = true;
        SetGrid(_waitForReveal ? 1f : 0f);
        if (BallShell != null) BallShell.gameObject.SetActive(false);
    }

    // the reveal object of the tutorial travels into this scene with the player
    private static bool TitleRevealComing()
    {
        return FindAnyObjectByType<TitleReveal>() != null;
    }

    private void Sleep()
    {
        if (Frame != null) Frame.gameObject.SetActive(false);
        if (Menu != null) Menu.gameObject.SetActive(false);
        if (TitleCamera != null) TitleCamera.gameObject.SetActive(false);
        if (FloorGrid != null) FloorGrid.enabled = false;
        if (BallShell != null) BallShell.gameObject.SetActive(false);
        enabled = false;
    }

    private void Start()
    {
        if (Current == this) StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        // NEW GAME leaves this scene without going through HandOver. The controls are shared by every scene:
        // never leave them switched off, or the ball stays dead in the next scene. (Does nothing if already given back.)
        UnlockInput();

        if (Current == this)
        {
            Current = null;
            if (_diveOnly) DropPicture();   // left in the middle
        }
        if (Menu != null) Menu.EnterHubRequested -= EnterHub;
        if (_grid != null) Destroy(_grid);
        if (_shell != null) Destroy(_shell);
    }

    // The reveal's lines lie exactly on the frame now: the frame takes over
    public void FrameFormed()
    {
        _frameFormed = true;
    }

    // The reveal ends in black (TitleReveal, Fade To Black): put everything in place behind it, it fades in as one picture.
    // FrameFormed() is called once the black is gone.
    public void ShowComplete()
    {
        ShowComplete(1f, 1f, false);
    }

    // The same under the frozen picture of the tutorial (TitleReveal, Title Over World): the name and the details get the
    // look they have over there. startPressed = no second PRESS START, FrameFormed() starts the ball and the dive.
    public void ShowComplete(float titleScale, float detailAlpha, bool startPressed)
    {
        _complete = true;
        _startPressed = startPressed;
        Frame.SetEmphasis(titleScale, detailAlpha);
        Frame.SetLines(1f, 1f, 1f);
        Frame.SetTitle(1f, 1f);
        SetGrid(1f);
    }

    private void EnterHub()
    {
        _entering = true;
    }

    private void LateUpdate()
    {
        // the brain puts the title camera on screen during the first LateUpdate: ready after it
        if (!Ready && ++_lateUpdates >= 2) Ready = true;

        // after BallVisuals: hidden, then growing
        if (_ballScale != 1f && _ball != null && _ball.BallMesh != null)
            _ball.BallMesh.localScale *= _ballScale;
    }

    // ------------------------------------------------------------------
    // THE TITLE
    // ------------------------------------------------------------------
    private IEnumerator Run()
    {
        if (_diveOnly)
        {
            // under the frozen picture: the same page, the same row
            ShowComplete();
            Frame.SetTitle(MenuTitleStrength, MenuTitleStrength);
            Menu.OpenOnFiles = true;
            Menu.gameObject.SetActive(true);

            // the first frames of the hub are long: the shot starts once they run smoothly. Real time, with a maximum.
            int smooth = 0;
            bool balls = false;
            for (float t = 0f; (smooth < 3 || !balls) && t < SettleTimeout; t += Time.unscaledDeltaTime)
            {
                yield return null;
                smooth = Time.unscaledDeltaTime < 1f / 30f ? smooth + 1 : 0;
                balls = Menu.DrawMissingBalls();
            }

            _page = Menu.Slate != null && Menu.Slate.IsOpen ? Menu.Slate : null;
            if (_page == null) Menu.gameObject.SetActive(false);
            QuietClosedWorlds();
            Cursor.lockState = _cursorLock;
            Cursor.visible = _cursorVisible;

            StartCoroutine(MeltPicture());
            yield return Dive(MenuTitleStrength);
            HandOver();
            yield break;
        }

        // ---- 1) the frame ----
        if (_waitForReveal)
        {
            for (float t = 0f; !_frameFormed && t < WaitForReveal; t += Time.unscaledDeltaTime)
                yield return null;

            if (!_frameFormed) _waitForReveal = false;   // the reveal did not come: draw it ourselves
        }

        if (!_waitForReveal)
        {
            float time = Mathf.Max(BlackFadeTime, FrameDrawTime);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                Frame.SetBackground(CoverOutside, CoverInside, 1f - Smooth(t / BlackFadeTime));
                Frame.SetLines(Smooth(t / FrameDrawTime), 0f, 1f);
                SetGrid(Smooth(t / FrameDrawTime));
                yield return null;
            }
            Frame.SetBackground(CoverOutside, CoverInside, 0f);
        }

        SetGrid(1f);

        // ---- 2) crosshairs, ticks (the tutorial's reveal has drawn them already), then the title ----
        if (!_waitForReveal)
        {
            Frame.SetLines(1f, 0f, 1f);
            for (float t = 0f; t < DetailTime; t += Time.deltaTime)
            {
                Frame.SetLines(1f, Smooth(t / DetailTime), 1f);
                yield return null;
            }
        }
        Frame.SetLines(1f, 1f, 1f);

        bool flicker = GameSettings.Flashes;
        for (float t = 0f; !_complete && t < TitleDelay + TitleTime; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01((t - TitleDelay) / TitleTime);
            float light = !flicker ? Smooth(k) : k >= 1f ? 1f : k * (Mathf.Sin(k * 22f) > -0.2f ? 1f : 0.15f);
            Frame.SetTitle(light, light);
            yield return null;
        }
        Frame.SetTitle(1f, 1f);

        if (_startPressed)
        {
            yield return Dive(1f);
            HandOver();
            yield break;
        }

        for (float t = 0f; t < PressStartDelay; t += Time.deltaTime)
            yield return null;

        // ---- 3) PRESS START, the menu ----
        Menu.StartGoesStraightIn = _straightIn;
        Menu.StartOnFiles = _openFiles;
        Menu.EnterHubRequested += EnterHub;
        Menu.gameObject.SetActive(true);

        float shown = 1f;
        while (!_entering)
        {
            float target = Menu.IsOnStartPage ? 1f : MenuTitleStrength;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / MenuDimTime);
            Frame.SetTitle(shown, shown);
            yield return null;
        }

        // ---- 4) into the hub ----
        Menu.EnterHubRequested -= EnterHub;
        _page = Menu.Slate != null && Menu.Slate.IsOpen ? Menu.Slate : null;   // the camera flies through this page
        if (_page == null) Menu.gameObject.SetActive(false);
        Cursor.lockState = _cursorLock;
        Cursor.visible = _cursorVisible;

        yield return Dive(shown);
        HandOver();
    }

    private IEnumerator MeltPicture()
    {
        RawImage image = s_Picture != null ? s_Picture.GetComponentInChildren<RawImage>() : null;
        for (float t = 0f; image != null && t < PictureFadeTime; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            image.color = new Color(1f, 1f, 1f, 1f - Smooth(t / PictureFadeTime));
            yield return null;
        }
        DropPicture();
    }

    // The music plays on through the load: the layers of the worlds that this entry has not opened leave on the next bar
    private static void QuietClosedWorlds()
    {
        HubUnlockDirector worlds = HubUnlockDirector.Instance;
        ElementoMusicEngine music = ElementoMusicEngine.Instance;
        if (worlds == null || music == null || worlds.Quadrants == null || music.Track != worlds.HubTrack) return;

        foreach (HubUnlockDirector.LockQuadrant entry in worlds.Quadrants)
            if (entry.Lock != null && !entry.Lock.IsRevealed) music.SetQuadrantActive(entry.Quadrant, false);
    }

    // Into the hub: one shot, one clock. Nothing is ever covered or cut: only the camera, the page and the circle of light move.
    private IEnumerator Dive(float titleStart)
    {
        Vector3 center = _ball != null && _ball.BallMesh != null ? _ball.BallMesh.position : Player.BallCenterPosition;
        if (BallShell != null)
        {
            BallShell.transform.SetPositionAndRotation(center, Quaternion.identity);
            BallShell.transform.localScale = Vector3.one * (Mathf.Max(_ballSize, 0.01f) * ShellSize);
            SetShell(0f, 0f, 1f);
            BallShell.gameObject.SetActive(true);
        }

        Vector3 fromPosition = TitleCamera.transform.position;
        Quaternion fromRotation = TitleCamera.transform.rotation;
        float fromFov = TitleCamera.Lens.FieldOfView;
        bool glitch = GameSettings.Flashes;
        HubLightDirector lights = HubLightDirector.Instance;
        bool sparks = false, burst = false;
        float nextSparks = BallAppearTime;

        for (float t = 0f; ; t += Mathf.Min(Time.deltaTime, 1f / 30f))
        {
            if (lights != null) lights.SetRevealTime(t);

            // ---- the ball: the shell builds up, the real ball grows inside it, the shell fades ----
            float m = Mathf.Clamp01((t - BallAppearTime) / MaterializeTime);
            SetShell(Smooth(m / 0.6f), glitch ? 1f - m : 0f, 1f - Smooth((m - 0.7f) / 0.3f));
            _ballScale = Smooth((m - 0.35f) / 0.45f);
            if (glitch && m > 0.35f && m < 0.8f && ((int)(t * 24f)) % 3 == 0) _ballScale *= 1.12f;   // a small stutter
            if (lights != null) lights.BallLight = _ballScale > 1f ? 1f : _ballScale;

            // ---- the camera ----
            CameraState state = GameplayCamera.State;
            ShotAt(t, fromPosition, fromRotation, fromFov, center, state.GetFinalPosition(), state.GetFinalOrientation(), state.Lens.FieldOfView,
                out Vector3 position, out Quaternion rotation, out float fov);
            TitleCamera.transform.SetPositionAndRotation(position, rotation);
            TitleCamera.Lens.FieldOfView = fov;

            if (!sparks && t >= BallAppearTime)
            {
                sparks = true;
                if (lights != null && Vfx.Instance != null) lights.ShowNow(Vfx.Instance.transform);
            }
            if (t >= nextSparks && m < 0.8f)
            {
                nextSparks += SparksEvery;
                Vfx.PlayTinted(AppearSparks, center, Quaternion.identity, Player.CurrentPower);   // in the colour of the ball
            }
            if (!burst && t >= LowPointTime)
            {
                burst = true;
                if (GameSettings.Flashes) Vfx.PlayTinted(BurstEffect, center, Quaternion.identity, Player.CurrentPower);
            }
            if (burst && lights != null) FlashBall(lights);

            // ---- the page is a window: it grows as the camera comes close, and leaves by the edges of the screen ----
            if (t <= LowPointTime)
            {
                float gone = Vector3.Dot(position - fromPosition, fromRotation * Vector3.forward);
                float pass = WindowDistance / Mathf.Max(WindowDistance - gone, 1f);
                float thin = 1f - Smooth((t / PageThinTime - 0.2f) / 0.8f);
                float lines = 1f - Smooth((t / LowPointTime - 0.6f) / 0.3f);

                Frame.SetPass(pass);
                Frame.SetLines(1f, thin, lines);
                Frame.SetBackground(CoverOutside * thin, CoverInside * thin, 0f);
                Frame.SetTitle(titleStart * thin, titleStart * thin);
                if (_page != null)
                {
                    _page.SetPass(pass, thin);
                    _page.SetAlpha(lines);
                }
            }
            else if (Menu.gameObject.activeSelf) Menu.gameObject.SetActive(false);
            SetGrid(1f - Smooth((t - LowPointTime) / 0.4f));

            if (m >= 1f && t >= LandingTime) break;
            yield return null;
        }
    }

    // Where the camera is, t seconds after the shot started. Two curves that meet at the closest point with the same speed and no
    // change of force: from the title down to the ball, then up to the gameplay view (end..., read every frame).
    public void ShotAt(float t, Vector3 from, Quaternion fromRotation, float fromFov, Vector3 ball,
                       Vector3 end, Quaternion endRotation, float endFov, out Vector3 position, out Quaternion rotation, out float fov)
    {
        float low = LowPointTime, landing = Mathf.Max(LandingTime, LowPointTime + 0.1f);

        // the closest point: on the side of the title camera. There it already goes up, so it never stops
        Vector3 away = from - ball;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
        Vector3 close = ball + away * CloseDistance + Vector3.up * CloseHeight;
        Vector3 speed = Vector3.up * Swing + Vector3.Cross(away, Vector3.up) * SwingSide;
        Vector3 pull = ((end - close) / ((landing - low) * (landing - low))) * 3f;    // it is already being pulled back

        position = t < low
            ? Curve(from, Vector3.zero, Vector3.zero, close, speed, pull, low, t)
            : Curve(close, speed, pull, end, Vector3.zero, Vector3.zero, landing - low, t - low);

        // it looks at the ball on the way, then takes the angle of the gameplay camera
        Quaternion atBall = Quaternion.LookRotation(ball - position, Vector3.up);
        rotation = t < low
            ? Quaternion.Slerp(fromRotation, atBall, Smoother(t / low))
            : Quaternion.Slerp(atBall, endRotation, Smoother((t - low) / (landing - low)));
        fov = Mathf.Lerp(fromFov, endFov, Smoother(t / landing));
    }

    // a curve with a given place, speed and acceleration at both ends (p, v, a)
    private static Vector3 Curve(Vector3 p0, Vector3 v0, Vector3 a0, Vector3 p1, Vector3 v1, Vector3 a1, float time, float t)
    {
        float s = Mathf.Clamp01(t / time), s2 = s * s, s3 = s2 * s, s4 = s3 * s, s5 = s4 * s;
        v0 *= time; v1 *= time;
        a0 *= time * time; a1 *= time * time;
        return p0 + v0 * s + a0 * (0.5f * s2)
             + (10f * (p1 - p0) - 6f * v0 - 4f * v1 - 1.5f * a0 + 0.5f * a1) * s3
             + (-15f * (p1 - p0) + 8f * v0 + 7f * v1 + 1.5f * a0 - a1) * s4
             + (6f * (p1 - p0) - 3f * v0 - 3f * v1 - 0.5f * a0 + 0.5f * a1) * s5;
    }

    // The gameplay camera is on the exact same view: cut to it, give the controls back
    private void HandOver()
    {
        _ballScale = 1f;
        if (BallShell != null) BallShell.gameObject.SetActive(false);
        if (FloorGrid != null) FloorGrid.enabled = false;
        Frame.gameObject.SetActive(false);

        CinemachineBrain brain = CinemachineCore.FindPotentialTargetBrain(GameplayCamera);
        if (brain != null) StartCoroutine(CutTo(brain));
        else TitleCamera.gameObject.SetActive(false);

        GameplayCamera.StandbyUpdate = _standby;
        if (_axis != null) _axis.enabled = true;
        if (_pauses != null)
            foreach (PauseMenu pause in _pauses) if (pause != null) pause.enabled = true;
        if (_cabinets != null)
            for (int i = 0; i < _cabinets.Length; i++)
                if (_cabinets[i] != null && _cabinetWasOn[i]) _cabinets[i].enabled = true;

        UnlockInput();
        if (Current == this) Current = null;
    }

    // switching to the gameplay camera with NO blend (both cameras are at the same place), then the blends come back
    private IEnumerator CutTo(CinemachineBrain brain)
    {
        CinemachineBlendDefinition blend = brain.DefaultBlend;
        CinemachineBlenderSettings custom = brain.CustomBlends;
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        brain.CustomBlends = null;
        TitleCamera.gameObject.SetActive(false);

        yield return null;
        yield return null;

        brain.DefaultBlend = blend;
        brain.CustomBlends = custom;
        enabled = false;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private void SetGrid(float fade)
    {
        if (_grid != null) _grid.SetFloat(FadeId, fade * GridStrength);
    }

    private void SetShell(float appear, float glitch, float fade)
    {
        if (_shell == null) return;
        _shell.SetFloat(AppearId, appear);
        _shell.SetFloat(GlitchId, glitch);
        _shell.SetFloat(FadeId, fade);
    }

    // the burst: the shell comes back for an instant as a ball of light, a little bigger than the ball
    private void FlashBall(HubLightDirector lights)
    {
        if (_shell == null) return;

        float light = Mathf.Clamp01(lights.BurstLight);
        Color color = Color.Lerp(lights.BurstColor, Color.white, 0.5f * light) * BallFlash;
        _shell.SetColor(CoreColorId, color);
        _shell.SetColor(RimColorId, color);
        BallShell.transform.localScale = Vector3.one * (Mathf.Max(_ballSize, 0.01f) * Mathf.Lerp(BallFlashSize, ShellSize, light));
        SetShell(1f, 0f, light * light);
    }

    // the ball's controls (the same list as the intro of the tutorial)
    private void LockInput()
    {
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
    }

    private void UnlockInput()
    {
        if (_actions == null) return;

        for (int i = 0; i < _actions.Length; i++)
        {
            if (_actions[i] == null || _actions[i].action == null) continue;
            if (_wasEnabled[i]) _actions[i].action.Enable();
        }
        _actions = null;
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float Smoother(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

#if UNITY_EDITOR
    // the title view, to place it by eye
    private void OnDrawGizmosSelected()
    {
        if (TitleView == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.matrix = Matrix4x4.TRS(TitleView.position, TitleView.rotation, Vector3.one);
        Gizmos.DrawFrustum(Vector3.zero, TitleFieldOfView, 60f, 0.3f, 16f / 9f);
    }
#endif
}