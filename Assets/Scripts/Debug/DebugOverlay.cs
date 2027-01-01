using System.Text;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.InputSystem;

// Small debug overlay for testing levels. Put it on any object in the scene (for example "Debug").
//
//   F3            show / hide the overlay   (F1 = the Debug Menu, with every cheat)
//   ]  and  [     warp to the next / previous checkpoint (sorted left to right)
//
// It only exists in the Editor and in Development Builds. In a final build the whole
// script compiles to nothing, so it can never cost performance or ship by mistake.
public class DebugOverlay : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public CC_ELEMENTO Player;
    public bool StartVisible = true;

    private KinematicCharacterMotor _motor;
    private Checkpoint[] _checkpoints;
    private int _warpIndex = -1;

    private bool _visible;

    // the Debug Menu (F1) switches it too
    public bool Visible { get => _visible; set => _visible = value; }

    private float _smoothDelta = 0.016f;    // smoothed frame time, so the fps number is readable
    private float _worstDelta;              // slowest recent frame (shows stutters)
    private float _worstTimer;

    private readonly StringBuilder _text = new StringBuilder(256);   // reused, so no new string every frame
    private GUIStyle _style;

    private void Start()
    {
        _visible = StartVisible;

        if (Player != null)
            _motor = Player.GetComponent<KinematicCharacterMotor>();

        // find every checkpoint once, then sort them left to right (a side scroller goes along X)
        _checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
        System.Array.Sort(_checkpoints, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
    }

    private void Update()
    {
        // frame time: smoothed average + the worst frame of the last 2 seconds
        float dt = Time.unscaledDeltaTime;
        _smoothDelta += (dt - _smoothDelta) * 0.1f;

        _worstTimer -= dt;
        if (dt > _worstDelta || _worstTimer <= 0f)
        {
            _worstDelta = dt;
            _worstTimer = 2f;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.f3Key.wasPressedThisFrame)
            _visible = !_visible;

        if (keyboard.rightBracketKey.wasPressedThisFrame) Warp(+1);
        if (keyboard.leftBracketKey.wasPressedThisFrame) Warp(-1);
    }

    // Makes the next/previous checkpoint the active one, then brings the player there (also used by the Debug Menu).
    // It is not a death: nothing is added to the death count. The clock and the objects go back to their saved state.
    // false = there is no checkpoint to go to
    public bool Warp(int direction)
    {
        RespawnManager respawn = RespawnManager.Instance;
        if (respawn == null || _checkpoints == null || _checkpoints.Length == 0) return false;
        if (LevelManager.Instance != null && LevelManager.Instance.IsFinished) return false;

        _warpIndex = Mathf.Clamp(_warpIndex + direction, 0, _checkpoints.Length - 1);

        Checkpoint checkpoint = _checkpoints[_warpIndex];
        if (checkpoint == null) return false;

        LevelManager.DebugCheated = true;   // this run is not ranked any more
        respawn.SetCheckpoint(checkpoint);
        respawn.RespawnAt(checkpoint.Position, respawn.GetReturnPoint().Rotation, true);
        return true;
    }

    private void OnGUI()
    {
        if (!_visible || Player == null) return;

        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            _style.normal.textColor = Color.white;
        }

        float speedX = 0f, speedY = 0f;
        if (_motor != null)
        {
            speedX = _motor.Velocity.x;
            speedY = _motor.Velocity.y;
        }

        _text.Clear();
        _text.Append("FPS ").Append(Mathf.RoundToInt(1f / _smoothDelta));
        _text.Append("   worst frame ").Append((_worstDelta * 1000f).ToString("0.0")).Append(" ms\n");
        _text.Append("State ").Append(Player.CurrentState.ToString());
        _text.Append("   Power ").Append(Player.CurrentPower.ToString()).Append('\n');
        _text.Append("Speed X ").Append(speedX.ToString("0.0"));
        _text.Append("   Y ").Append(speedY.ToString("0.0")).Append('\n');

        if (_motor != null)
            _text.Append("Grounded ").Append(_motor.GroundingStatus.IsStableOnGround).Append('\n');

        if (RespawnManager.Instance != null)
            _text.Append("Attempt ").Append(RespawnManager.Instance.Attempts).Append('\n');

        if (LevelManager.Instance != null)
            _text.Append("Level time ").Append(LevelManager.Instance.LevelTime.ToString("0.00")).Append('\n');

        if (RespawnManager.DebugCantDie) _text.Append("CAN'T DIE\n");

        _text.Append("[F1] debug menu   [F3] hide   [ ] warp checkpoint");

        GUI.Label(new Rect(10, 10, 700, 240), _text.ToString(), _style);
    }
#endif
}