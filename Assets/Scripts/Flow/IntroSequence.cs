using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

// IntroSequence: plays once when the tutorial scene starts:
//   instant static flat view of the cube in a dark void (or after optional VideoPlayer) ->
//   2-3 second pause looking at just the cube ->
//   the dark Aether ball drops from the sky, destroys the cube immediately on impact,
//   and lands flush on the floor beneath it -> waits a beat -> gameplay camera follows and input unlocks.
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

    [Header("Switches")]
    [Tooltip("Turn off to skip the intro while building the level.")]
    public bool PlayIntro = true;

    [Tooltip("Any key, mouse button or gamepad button skips to gameplay.")]
    public bool AllowSkip = true;

    [Header("Timing (seconds)")]
    [Tooltip("How long the static camera looks at just the cube before the player spawns from the sky.")]
    public float CubeHold = 2.5f;

    [Tooltip("Pause after landing on the ground before handing over to the gameplay camera.")]
    public float PostImpactHold = 1.0f;

    [Tooltip("Cinemachine blend duration back to the gameplay camera (set to 0 for no camera rotation).")]
    public float BlendTime = 0f;

    [Header("Sky Drop")]
    [Tooltip("Height above GroundY where the ball spawns in the sky before falling.")]
    public float SkyDropHeight = 22f;

    [Tooltip("Downward fall speed in units per second.")]
    public float DropSpeed = 32f;

    [Tooltip("Ball radius offset so the ball rests cleanly on GroundY (match CC_ELEMENTO capsule radius = 0.5).")]
    public float BallRadius = 0.5f;

    [Header("Static Camera Framing")]
    [Tooltip("Distance from Pivot (match PlayerCamera distance = 32).")]
    public float Distance = 32f;

    [Tooltip("Camera yaw angle (0 = flat 2.5D side view).")]
    public float CameraYaw = 0f;

    [Tooltip("Camera pitch angle (0 or 4 = flat 2.5D side view).")]
    public float CameraPitch = 4f;

    private const float SkipGuard = 0.4f;

    private static bool s_Played;

    private InputActionReference[] _actions;
    private bool[] _wasEnabled;
    private bool _locked;
    private bool _running;
    private bool _playerHeld;
    private float _age;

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
        {
            Debug.LogWarning("IntroSequence: Player, IntroCamera or Pivot is not linked; skipping intro.", this);
        }

        // Keep overlays clear immediately so there is zero fade-in when pressing Play
        if (BlackOverlay != null) BlackOverlay.alpha = 0f;
        if (LogoGroup != null) LogoGroup.alpha = 0f;

        if (!ShouldPlay() && IntroCamera != null)
        {
            IntroCamera.SetActive(false);
        }
    }

    private void Start()
    {
        if (!ShouldPlay()) return;

        s_Played = true;
        LockInput();

        // Keep player off-screen high in the sky during the cube pause
        Vector3 groundPos = GetGroundCenter();
        HoldPlayerAt(groundPos + Vector3.up * SkyDropHeight);

        // Pin camera flat looking at the cube right away
        PlaceCamera(CameraYaw, CameraPitch);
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
        {
            PlaceCamera(CameraYaw, CameraPitch);
        }
    }

    private IEnumerator Run()
    {
        // 1. If an in-scene VideoPlayer is assigned, wait for it to finish
        if (IntroVideo != null)
        {
            if (!IntroVideo.isPlaying)
                IntroVideo.Play();

            while (IntroVideo.isPlaying)
                yield return null;
        }

        // 2. Immediately visible cube: hold static view for 2-3 seconds before player falls
        yield return Wait(CubeHold);

        // 3. Drop from the sky; destroy the cube immediately on contact and land flush on the floor
        Vector3 groundPos = GetGroundCenter();
        Vector3 currentPos = groundPos + Vector3.up * SkyDropHeight;
        float impactCenterY = CubeTopY + BallRadius;
        bool cubeShattered = false;

        while (currentPos.y > groundPos.y)
        {
            currentPos.y = Mathf.MoveTowards(currentPos.y, groundPos.y, DropSpeed * Time.deltaTime);
            Player.MoveBallCenterTo(currentPos);

            if (!cubeShattered && currentPos.y <= impactCenterY)
            {
                cubeShattered = true;
                ShatterCubeImmediately();
            }

            yield return null;
        }

        if (!cubeShattered)
            ShatterCubeImmediately();

        Player.MoveBallCenterTo(groundPos);
        Sfx.Play(SfxType.GroundPoundImpact);
        Vfx.PlayTinted(VfxType.GroundPoundImpact, groundPos - Vector3.up * BallRadius, Quaternion.identity, PowerUpType.Aether);

        // 4. Wait a beat on the floor before handing control to the player
        yield return Wait(PostImpactHold);

        // 5. Hand over to the gameplay camera and unlock input
        IntroCamera.SetActive(false);
        if (BlendTime > 0f)
            yield return Wait(BlendTime);

        Finish();
    }

    private void ShatterCubeImmediately()
    {
        if (IntroCube == null) return;
        if (!IntroCube.IsBroken)
            IntroCube.TakeHit(HitSource.GroundPound, Vector3.down);

        // Ensure colliders are off immediately so KCC never lands on top of the cube
        Collider[] cols = IntroCube.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;
    }

    private void Skip()
    {
        StopAllCoroutines();

        if (IntroVideo != null && IntroVideo.isPlaying)
            IntroVideo.Stop();

        ShatterCubeImmediately();

        Finish();
    }

    private void Finish()
    {
        _running = false;
        if (BlackOverlay != null) BlackOverlay.alpha = 0f;
        if (IntroCamera != null) IntroCamera.SetActive(false);

        ReleasePlayer(GetGroundCenter());
        UnlockInput();
    }

    private Vector3 GetGroundCenter()
    {
        if (LandingPoint != null)
            return new Vector3(LandingPoint.position.x, LandingPoint.position.y + BallRadius, 0f);

        // Temporarily disable IntroCube colliders so the raycast always finds the floor beneath it
        Collider[] cubeColliders = IntroCube != null ? IntroCube.GetComponentsInChildren<Collider>() : null;
        if (cubeColliders != null)
        {
            for (int i = 0; i < cubeColliders.Length; i++) cubeColliders[i].enabled = false;
        }

        Vector3 rayStart = new Vector3(Pivot.position.x, Pivot.position.y + 2f, 0f);
        bool hitFloor = Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore);

        if (cubeColliders != null)
        {
            for (int i = 0; i < cubeColliders.Length; i++) cubeColliders[i].enabled = true;
        }

        if (hitFloor)
            return new Vector3(Pivot.position.x, hit.point.y + BallRadius, 0f);

        return new Vector3(Pivot.position.x, GroundY + BallRadius, 0f);
    }

    private void HoldPlayerAt(Vector3 centerPos)
    {
        if (Player == null) return;
        Player.BeginScriptedExit();
        Player.MoveBallCenterTo(centerPos);
        _playerHeld = true;
    }

    private void ReleasePlayer(Vector3 centerPos)
    {
        if (Player == null || !_playerHeld) return;
        _playerHeld = false;

        // Find the exact floor surface directly under the ball so KCC spawns with zero air gap
        float floorY = centerPos.y - BallRadius;
        if (Physics.Raycast(new Vector3(centerPos.x, centerPos.y + 0.5f, 0f), Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            floorY = hit.point.y;
        }

        Vector3 exactFeetPos = new Vector3(centerPos.x, floorY, 0f);
        Player.Respawn(exactFeetPos, Quaternion.identity, Player.StartingPower);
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