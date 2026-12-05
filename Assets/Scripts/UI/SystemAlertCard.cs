using UnityEngine;
using UnityEngine.InputSystem;

// The full screen "SYSTEM ALERT" card at the start of a boss level.
// While it is up the game is frozen and the ball can't move.
// It flashes like an alarm and rings a bell. It closes when the player presses Jump
// (after Skip After), or by itself when Hold Time is over. Then the level starts.
// It only shows when the scene loads, never after a death.
//
// SETUP: put it on a UI panel that has a Canvas Group. You build the texts yourself.
// Everything under "Alarm" is optional: leave a slot empty and that part is simply skipped.
[RequireComponent(typeof(CanvasGroup))]
public class SystemAlertCard : MonoBehaviour
{
    [Header("Timing")]
    // seconds the card stays before it closes by itself
    [Min(0f)] public float HoldTime = 3f;

    // the card can't be skipped before this (avoids skipping it by accident)
    [Min(0f)] public float SkipAfter = 0.6f;

    [Min(0.01f)] public float FadeTime = 0.25f;

    [Header("Input (both optional)")]
    // the button that skips the card. Empty = the Jump action of the player.
    public InputActionReference SkipAction;

    // the move stick that is switched off while the card is up. Empty = the Move action of the player.
    public InputActionReference MoveAction;

    [Header("Alarm")]
    // flashes per second (2 = a slow siren, 4 = panic)
    [Min(0.1f)] public float FlashesPerSecond = 2f;

    // a full screen red image (child of this panel, with a Canvas Group). It pulses like an alarm light.
    public CanvasGroup FlashGroup;

    // how bright the red pulse gets (0 to 1)
    [Range(0f, 1f)] public float FlashMaxAlpha = 0.45f;

    // the texts (a child object with a Canvas Group). They blink on and off with each flash.
    public CanvasGroup BlinkGroup;

    // how dim the texts get between two flashes (0 = invisible, 1 = no blinking)
    [Range(0f, 1f)] public float BlinkMinAlpha = 0.25f;

    // the bell: an Audio Source on this object or a child (Play On Awake OFF, Loop OFF)
    public AudioSource Bell;

    // the bell rings with each of the first flashes
    [Min(0)] public int BellRings = 3;

    private CanvasGroup _group;
    private InputAction _skip;
    private InputAction _move;
    private bool _moveSwitchedOff;
    private float _time;
    private float _closeTime = -1f;
    private int _flashIndex = -1;
    private bool _unfreezeNow;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 1f;

        if (FlashGroup != null) FlashGroup.alpha = 0f;
    }

    private void Start()
    {
        // by default we use the buttons of the player
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();

        _skip = SkipAction != null ? SkipAction.action : (player != null && player.JumpAction != null ? player.JumpAction.action : null);
        _move = MoveAction != null ? MoveAction.action : (player != null && player.MoveAction != null ? player.MoveAction.action : null);

        Freeze();
    }

    private void Update()
    {
        // unscaled: the game is frozen while the card is up
        _time += Time.unscaledDeltaTime;

        if (_closeTime < 0f)
        {
            // other scripts (the PauseMenu does it in its Start) can set the time back to 1, so we keep it frozen
            Freeze();
            UpdateAlarm();

            bool skip = _time >= SkipAfter && _skip != null && _skip.WasPressedThisFrame();

            if (skip || _time >= HoldTime)
            {
                _closeTime = _time;

                // the game starts in LateUpdate: every other script already read this frame's buttons
                // while the game was frozen, so the skip press can't turn into a jump
                _unfreezeNow = true;
            }

            return;
        }

        float fade = (_time - _closeTime) / FadeTime;
        _group.alpha = 1f - Mathf.Clamp01(fade);

        if (fade >= 1f)
            gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!_unfreezeNow) return;

        _unfreezeNow = false;
        Release();
    }

    // time stops and the ball ignores the move stick
    private void Freeze()
    {
        if (Time.timeScale != 0f)
            Time.timeScale = 0f;

        if (_move != null && _move.enabled)
        {
            _move.Disable();
            _moveSwitchedOff = true;
        }
    }

    // time runs and the ball moves again
    private void Release()
    {
        Time.timeScale = 1f;

        if (_moveSwitchedOff && _move != null)
            _move.Enable();

        _moveSwitchedOff = false;
    }

    // the red pulse, the blinking texts and the bell, all on the same beat
    private void UpdateAlarm()
    {
        float beat = _time * FlashesPerSecond;
        int index = Mathf.FloorToInt(beat);
        float phase = beat - index;

        // 1 right at the start of a flash, then it fades away before the next one
        float pulse = 1f - phase;
        pulse *= pulse;

        if (FlashGroup != null)
            FlashGroup.alpha = pulse * FlashMaxAlpha;

        if (BlinkGroup != null)
            BlinkGroup.alpha = Mathf.Lerp(BlinkMinAlpha, 1f, pulse);

        if (index != _flashIndex)
        {
            _flashIndex = index;

            if (Bell != null && index < BellRings)
                Bell.Play();
        }
    }

    // never leave the game frozen (or the stick off) if the scene changes while the card is up
    private void OnDestroy()
    {
        if (_closeTime < 0f)
            Release();
    }
}