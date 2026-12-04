using UnityEngine;
using UnityEngine.InputSystem;

// The full screen "SYSTEM ALERT" card at the start of a boss level.
// It freezes the game, waits, fades out. It only shows when the scene loads, never after a death.
//
// SETUP: put it on a UI panel that has a Canvas Group. You build the texts yourself.
[RequireComponent(typeof(CanvasGroup))]
public class SystemAlertCard : MonoBehaviour
{
    // seconds the card stays before it closes by itself
    [Min(0f)] public float HoldTime = 3f;

    // the card can't be skipped before this (avoids skipping it by accident)
    [Min(0f)] public float SkipAfter = 0.6f;

    [Min(0.01f)] public float FadeTime = 0.25f;

    // optional: usually the same Jump action as the player
    public InputActionReference SkipAction;

    private CanvasGroup _group;
    private float _time;
    private float _closeTime = -1f;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 1f;
    }

    private void Start()
    {
        Time.timeScale = 0f;
    }

    private void Update()
    {
        // unscaled: the game is frozen while the card is up
        _time += Time.unscaledDeltaTime;

        if (_closeTime < 0f)
        {
            bool skip = _time >= SkipAfter && SkipAction != null && SkipAction.action.WasPressedThisFrame();

            if (skip || _time >= HoldTime)
            {
                _closeTime = _time;
                Time.timeScale = 1f;
            }

            return;
        }

        float fade = (_time - _closeTime) / FadeTime;
        _group.alpha = 1f - Mathf.Clamp01(fade);

        if (fade >= 1f)
            gameObject.SetActive(false);
    }

    // never leave the game frozen if the scene changes while the card is up
    private void OnDestroy()
    {
        if (_closeTime < 0f)
            Time.timeScale = 1f;
    }
}
