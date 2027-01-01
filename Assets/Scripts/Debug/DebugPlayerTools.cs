using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using KinematicCharacterController;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#endif

// DebugPlayerTools: the two cheats of the Debug Menu (F1) that move the ball.
//
//   FLY (G)       the ball goes through everything and nothing can touch it. Stick or arrows = move, Shift or right trigger = fast.
//                 Jump or G = drop it here. In the hub: E = up, Q = down.
//   SAFE GROUND   with Can't die on, a fall brings the ball back to the last solid ground it stood on. No death, nothing in the level restarts.
//
// Nothing to place: DebugMenu adds it to itself. Editor and Development Builds only, empty in a final build.
public class DebugPlayerTools : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const float FlySpeed = 16f;
    private const float FastFactor = 3f;

    private const int Spots = 12;             // how many safe places are remembered
    private const float SafeAfter = 0.15f;    // seconds on the ground before a place counts
    private const float SpotDistance = 0.75f; // a new place only every so far

    public static bool IsFlying { get; private set; }

    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _motor;
    private readonly Vector3[] _spots = new Vector3[Spots];
    private int _spotCount;      // places written so far (the array is used in a circle)
    private float _groundTime;

    private void Awake()
    {
        IsFlying = false;
        RespawnManager.DebugUntouchable = false;
        RespawnManager.DebugCatchFall = BackToSafeGround;
        SceneManager.sceneLoaded += OnSceneLoaded;
        FindPlayer();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RespawnManager.DebugCatchFall = null;
        RespawnManager.DebugUntouchable = false;
        IsFlying = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) FindPlayer();
    }

    private void FindPlayer()
    {
        // the ball of the old scene is gone: it can't be flying any more
        IsFlying = false;
        RespawnManager.DebugUntouchable = false;
        _spotCount = 0;
        _groundTime = 0f;
        _player = FindFirstObjectByType<CC_ELEMENTO>();
        _motor = _player != null ? _player.GetComponent<KinematicCharacterMotor>() : null;
    }

    private void Update()
    {
        if (_player == null || _motor == null) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[DebugKeys.Fly].wasPressedThisFrame && Time.timeScale > 0f && !DebugMenu.IsOpen) ToggleFly();

        if (Time.timeScale == 0f) return;
        if (IsFlying) Fly(keyboard);
        else RememberGround();
    }

    // ------------------------------------------------------------------
    // FLY
    // ------------------------------------------------------------------
    // false = not possible now (no ball, dead, or the level is finished)
    public bool ToggleFly()
    {
        if (IsFlying) { Drop(); return true; }
        if (_player == null || _motor == null) return false;
        if (_player.CurrentState == CharacterState.Dead || _player.CurrentState == CharacterState.Finished) return false;

        IsFlying = true;
        LevelManager.DebugCheated = true;   // this run is not ranked any more
        RespawnManager.DebugUntouchable = true;

        // the motor stops moving the ball, and without its collider it touches nothing (no hazard, no portal, no pickup)
        _motor.enabled = false;
        _motor.Capsule.enabled = false;
        return true;
    }

    private void Fly(Keyboard keyboard)
    {
        bool drop = _player.JumpAction != null && _player.JumpAction.action.WasPressedThisFrame();
        if (drop) { Drop(); return; }

        Vector2 stick = _player.MoveAction != null ? _player.MoveAction.action.ReadValue<Vector2>() : Vector2.zero;
        bool fast = (keyboard != null && keyboard.leftShiftKey.isPressed) || (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);

        Vector3 move = new Vector3(stick.x, stick.y, 0f);

        // the hub is 3D: the stick follows the camera, two keys go up and down
        Camera eye = Camera.main;
        if (LevelManager.Instance == null && eye != null)
        {
            Vector3 right = Vector3.ProjectOnPlane(eye.transform.right, Vector3.up).normalized;
            Vector3 ahead = Vector3.Cross(right, Vector3.up);
            move = right * stick.x + ahead * stick.y;
            if (keyboard != null && keyboard.eKey.isPressed) move += Vector3.up;
            if (keyboard != null && keyboard.qKey.isPressed) move += Vector3.down;
        }

        _motor.SetPosition(_player.transform.position + move * (FlySpeed * (fast ? FastFactor : 1f) * Time.deltaTime));
    }

    private void Drop()
    {
        IsFlying = false;
        RespawnManager.DebugUntouchable = false;
        if (_player == null || _motor == null) return;

        _motor.Capsule.enabled = true;
        _motor.enabled = true;
        // stops the speed and forgets the buttons pressed during the flight
        _player.Respawn(_player.transform.position, _player.transform.rotation, _player.CurrentPower, true);
        _groundTime = 0f;
    }

    // ------------------------------------------------------------------
    // SAFE GROUND
    // ------------------------------------------------------------------
    private void RememberGround()
    {
        Collider ground = _motor.GroundingStatus.GroundCollider;
        bool solid = _motor.GroundingStatus.IsStableOnGround && ground != null && ground.attachedRigidbody == null   // not a moving platform
                     && !_player.IsGravityFlipped && _player.CurrentState == CharacterState.Default;
        if (!solid)
        {
            _groundTime = 0f;
            return;
        }

        _groundTime += Time.deltaTime;
        if (_groundTime < SafeAfter) return;

        Vector3 here = _player.transform.position;
        if (_spotCount > 0 && Vector3.Distance(here, _spots[(_spotCount - 1) % Spots]) < SpotDistance) return;

        _spots[_spotCount % Spots] = here;
        _spotCount++;
    }

    // Called by RespawnManager when the ball fell out of the level and Can't die is on. false = no safe place: the checkpoint is used.
    private bool BackToSafeGround()
    {
        if (_player == null) return false;

        int oldest = Mathf.Max(0, _spotCount - Spots);
        for (int i = _spotCount - 1; i >= oldest; i--)
        {
            Vector3 spot = _spots[i % Spots];
            // is the ground still there? (a crumbling block may be gone)
            if (!Physics.Raycast(spot + Vector3.up * 0.4f, Vector3.down, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;

            _spotCount = i + 1;   // the places after it are not good any more
            _groundTime = 0f;
            _player.Respawn(spot, _player.transform.rotation, _player.CurrentPower, true);
            return true;
        }

        return false;
    }
#endif
}
