using UnityEngine;
using UnityEngine.InputSystem;

// Applies the player's STICK SENSITIVITY option to the ball. Put it on the Player prefab, next to CC_ELEMENTO.
//
// It only moves one value of CC_ELEMENTO while you play: "Stick Full Speed Threshold"
// (how far the stick must be pushed to run at full speed).
//   sensitivity 5  = the value you set on CC_ELEMENTO
//   sensitivity 10 = a small push is already full speed (snappy, almost on / off)
//   sensitivity 1  = a big push is needed (a long slow-walk zone, precise)
// The keyboard always uses the CC_ELEMENTO value. The hub (3D movement) does not use this threshold.
//
// While you play, tune the values HERE: this script writes over the threshold of CC_ELEMENTO.
[RequireComponent(typeof(CC_ELEMENTO))]
public class StickSensitivity : MonoBehaviour
{
    [Tooltip("Sensitivity 1: how far to push the stick for full speed (0.9 = nearly all the way).")]
    [Range(0.2f, 0.95f)] public float FullSpeedPushAt1 = 0.9f;

    [Tooltip("Sensitivity 10: how far to push the stick for full speed (0.2 = a small push). Keep it above Stick Dead Zone.")]
    [Range(0.2f, 0.95f)] public float FullSpeedPushAt10 = 0.2f;

    private CC_ELEMENTO _player;
    private float _normalPush;   // the value set on CC_ELEMENTO (sensitivity 5)
    private Gamepad _pad;        // the pad moving the ball. null = keyboard

    private void Awake()
    {
        _player = GetComponent<CC_ELEMENTO>();
        _normalPush = _player.StickFullSpeedThreshold;
    }

    private void OnDisable()
    {
        if (_player != null) _player.StickFullSpeedThreshold = _normalPush;
    }

    private void Update()
    {
        if (_player.MoveAction == null) return;

        // which device moves the ball? (nothing pushed = keep the last one)
        InputControl control = _player.MoveAction.action.activeControl;
        if (control != null) _pad = control.device as Gamepad;

        _player.StickFullSpeedThreshold = _pad != null
            ? PushFor(StickSettings.Get(StickSettings.KindOf(_pad)))
            : _normalPush;
    }

    private float PushFor(int level)
    {
        if (level <= StickSettings.Normal)
            return Mathf.Lerp(FullSpeedPushAt1, _normalPush,
                Mathf.InverseLerp(StickSettings.Min, StickSettings.Normal, level));

        return Mathf.Lerp(_normalPush, FullSpeedPushAt10,
            Mathf.InverseLerp(StickSettings.Normal, StickSettings.Max, level));
    }
}
