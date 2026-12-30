using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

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
//      Behind all this the hub is dark (HubLightDirector holds it). Going in wakes it up: the lobby, then the opened worlds.
//   5) going in: the real ball materializes on the floor (glitch shell), the camera dives forward through the frame in
//      one move and lands on the gameplay camera's own view; then the gameplay camera takes over and control starts.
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
    [Tooltip("The ball materializes.")]
    [Min(0.05f)] public float MaterializeTime = 0.8f;
    [Tooltip("The dive starts this long after the ball starts to appear.")]
    [Min(0f)] public float DiveDelay = 0.5f;
    [Tooltip("One continuous camera move from the title view to the gameplay view.")]
    [Min(0.1f)] public float DiveTime = 2f;

    [Header("Look")]
    [Tooltip("Strength of the big title while a menu page (not PRESS START) is open. 0 = hidden by the slate of the page.")]
    [Range(0f, 1f)] public float MenuTitleStrength = 0f;
    [Min(0.05f)] public float MenuDimTime = 0.25f;
    [Tooltip("Strength of the grid on the floor (Floor Grid). The hub is dark behind the title: almost nothing.")]
    [Range(0f, 1f)] public float GridStrength = 0.1f;
    [Tooltip("How big the frame grows while the camera passes through it.")]
    [Min(1f)] public float PassScale = 3.5f;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_Request = Origin.None;
        Current = null;
    }

    // Boot (fromTutorial = false) or the tutorial's world reveal (true) call this just before the hub loads
    public static void RequestTitle(bool fromTutorial)
    {
        s_Request = fromTutorial ? Origin.Tutorial : Origin.Boot;
    }

    // The title menu chose ANOTHER save file: the hub loads again with that progress, and this time the ball and the
    // camera go straight in, out of the black (no second PRESS START).
    public static void RequestDive()
    {
        s_Request = Origin.Dive;
    }

    // the title playing right now (null = none)
    public static TitleScreen Current { get; private set; }

    // true once the title camera is on screen (the reveal waits for it before showing the hub)
    public bool Ready { get; private set; }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int AppearId = Shader.PropertyToID("_Appear");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");

    private bool _waitForReveal;     // the frame comes from the reveal's lines
    private bool _straightIn;        // PRESS START goes straight in (coming from the tutorial)
    private bool _frameFormed;
    private bool _complete;          // the reveal showed the whole title out of the black: no light-up
    private bool _startPressed;      // PRESS START was pressed over the tutorial world: straight to the ball and the dive
    private bool _diveOnly;          // another save file was chosen: black, then the ball and the dive
    private bool _entering;
    private int _lateUpdates;

    private BallVisuals _ball;
    private float _ballScale = 1f;
    private float _ballSize = 1f;     // the drawn size of the ball (read before hiding it)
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
        Frame.SetBackground(1f, 1f, _waitForReveal ? 0f : 1f);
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

        if (Current == this) Current = null;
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
            ShowComplete();
            Frame.SetTitle(0f, 0f);   // a file was chosen: the name does not come back
            for (float t = 0f; t < BlackFadeTime; t += Time.unscaledDeltaTime)
            {
                Frame.SetBackground(1f, 1f, 1f - Smooth(t / BlackFadeTime));
                yield return null;
            }
            Frame.SetBackground(1f, 1f, 0f);
            yield return Dive(0f);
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
                Frame.SetBackground(1f, 1f, 1f - Smooth(t / BlackFadeTime));
                Frame.SetLines(Smooth(t / FrameDrawTime), 0f, 1f);
                SetGrid(Smooth(t / FrameDrawTime));
                yield return null;
            }
            Frame.SetBackground(1f, 1f, 0f);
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
        Menu.gameObject.SetActive(false);
        Cursor.lockState = _cursorLock;
        Cursor.visible = _cursorVisible;

        yield return Dive(shown);
        HandOver();
    }

    // The ball materializes, the camera dives through the frame onto the gameplay view
    private IEnumerator Dive(float titleStart)
    {
        if (HubLightDirector.Instance != null) HubLightDirector.Instance.WakeUp();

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

        for (float t = 0f; ; t += Time.deltaTime)
        {
            // ---- the ball: the shell builds up, the real ball grows inside it, the shell fades ----
            float m = Mathf.Clamp01(t / MaterializeTime);
            SetShell(Smooth(m / 0.6f), glitch ? 1f - m : 0f, 1f - Smooth((m - 0.7f) / 0.3f));
            _ballScale = Smooth((m - 0.35f) / 0.45f);
            if (glitch && m > 0.35f && m < 0.8f && ((int)(t * 24f)) % 3 == 0) _ballScale *= 1.12f;   // a small stutter

            // ---- the camera: one move onto the view the gameplay camera computes right now ----
            float d = Mathf.Clamp01((t - DiveDelay) / DiveTime);
            float k = Smoother(d);
            CameraState state = GameplayCamera.State;
            TitleCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(fromPosition, state.GetFinalPosition(), k),
                Quaternion.Slerp(fromRotation, state.GetFinalOrientation(), k));
            TitleCamera.Lens.FieldOfView = Mathf.Lerp(fromFov, state.Lens.FieldOfView, k);

            // ---- the frame grows past the edges of the screen as we go through it, the charcoal goes away ----
            Frame.SetPass(Mathf.Lerp(1f, PassScale, d * d * d));   // slow at first: the frame stays on screen for the first half
            // crosshairs and ticks go first (they would stay on screen alone), then the frame lines
            Frame.SetLines(1f, 1f - Smooth(d / 0.3f), 1f - Smooth((d - 0.45f) / 0.4f));
            Frame.SetBackground(1f - Smooth(d / 0.55f), 1f - Smooth(d / 0.4f), 0f);
            float title = 1f - Smooth(d / 0.35f);
            Frame.SetTitle(titleStart * title, titleStart * title);
            SetGrid(1f - Smooth((d - 0.3f) / 0.6f));

            if (m >= 1f && d >= 1f) break;
            yield return null;
        }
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