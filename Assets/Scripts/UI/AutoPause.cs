using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Opens the cabinet menu by itself when the player cannot play any more:
//   - the window (or the browser tab) loses the focus
//   - the gamepad the player is using disconnects
// After an AUTO-pause, closing the menu shows 3-2-1 over the frozen game. A normal Start / Esc pause has no countdown.
//
// It never opens over something that already froze the game (power card, shop, level select, end card),
// or while the ball's buttons are switched off (cinematics, celebrations).
//
// Put it on the ElementoMenu PREFAB, next to CabinetMenu: the levels, the tutorial and the hub then all have it.
[DefaultExecutionOrder(1000)]   // our LateUpdate runs AFTER the one of CabinetMenu, which restarts the time when the menu closes
[RequireComponent(typeof(CabinetMenu))]
[DisallowMultipleComponent]
public class AutoPause : MonoBehaviour
{
    [Header("When to pause")]
    [Tooltip("Pause when the window or the browser tab loses the focus.")]
    public bool PauseOnFocusLoss = true;

    [Tooltip("Pause when the gamepad in use disconnects. A player on the keyboard is never interrupted.")]
    public bool PauseOnGamepadDisconnect = true;

    [Tooltip("OFF = clicking outside the Game view in the Unity Editor does not pause. Builds ignore this box.")]
    public bool FocusLossInEditor = false;

    [Header("Message")]
    [Tooltip("Written above PRESS START when the gamepad disconnected.")]
    public string DisconnectedMessage = "CONTROLLER DISCONNECTED";

    [Tooltip("Size of that message, in % of the PRESS START text.")]
    [Range(30, 100)] public int MessageSize = 65;

    [Header("Countdown (only after an auto-pause)")]
    [Tooltip("The first number shown. 0 = no countdown.")]
    [Range(0, 5)] public int CountFrom = 3;

    [Tooltip("Seconds each number stays on screen. 3 numbers x 0.5 = 1.5 seconds.")]
    [Range(0.1f, 1.5f)] public float SecondsPerNumber = 0.5f;

    [Tooltip("The sound of each number.")]
    public SfxType CountSound = SfxType.MenuMove;

    [Header("Countdown look")]
    [Tooltip("Optional: your own text. Empty = a copy of the PRESS START text is made when the scene starts.")]
    public TMP_Text CountdownText;

    [Tooltip("Font size of the copy. Not used with your own text.")]
    [Min(10f)] public float FontSize = 220f;

    [Tooltip("Position of the copy from the middle of the screen (the screen is 1920 x 1080). Higher than the middle, so it does not hide the ball.")]
    public Vector2 Position = new Vector2(0f, 260f);

    [Tooltip("How much bigger each number is when it appears, before it settles. 1 = no movement.")]
    [Range(1f, 2f)] public float PopScale = 1.3f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private CabinetMenu _menu;
    private Gamepad _pad;             // the pad in use, remembered because it is already gone when we hear about it
    private bool _padLost;            // the pad left: handled in Update
    private bool _autoPaused;         // the menu that is open now was opened by this script
    private bool _menuWasOpen;
    private bool _messageShown;
    private string _pressStart = "";  // the normal text of the PRESS START screen

    private bool _counting;
    private float _countTime;
    private int _shownNumber;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        _menu = GetComponent<CabinetMenu>();
    }

    private void OnEnable()
    {
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;

        // never leave the game frozen behind us
        if (_counting) EndCountdown();
    }

    private void Start()
    {
        if (_menu.PressStartText != null) _pressStart = _menu.PressStartText.text;

        if (CountdownText == null && _menu.PressStartText != null) CountdownText = MakeText();
        if (CountdownText != null) CountdownText.gameObject.SetActive(false);
    }

    private TMP_Text MakeText()
    {
        TMP_Text text = Instantiate(_menu.PressStartText, _menu.transform);
        text.name = "AutoPauseCountdown";
        text.enabled = true;   // the original blinks: it may be off right now
        text.color = _menu.TextColor;
        text.fontSize = FontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Position;
        rect.sizeDelta = new Vector2(600f, FontSize * 1.4f);
        rect.SetAsLastSibling();
        return text;
    }

    // ------------------------------------------------------------------
    // WHAT CAN GO WRONG FOR THE PLAYER
    // ------------------------------------------------------------------
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) FocusLost();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) FocusLost();
    }

    private void FocusLost()
    {
        if (!PauseOnFocusLoss) return;
        if (Application.isEditor && !FocusLossInEditor) return;

        TryPause();
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected) return;

        // only the pad the player holds: not a second one, and not when they play on the keyboard
        if (_pad == null || device != _pad || !ButtonPrompt.UsingGamepad) return;

        _padLost = true;
    }

    // ------------------------------------------------------------------
    // PAUSE
    // ------------------------------------------------------------------
    // true = the menu is open because of us
    private bool TryPause()
    {
        if (_menu == null || !isActiveAndEnabled) return false;
        if (_menu.IsPaused) return _autoPaused;

        // the time is stopped by our own countdown: the menu may open again
        if (!_counting && Time.timeScale == 0f) return false;   // a card, the shop or the level select is open
        bool onMap = HubMap.Instance != null && HubMap.Instance.LetMenuOpen();   // the travel map of the hub: the ball has no controls there
        if (!_menu.isActiveAndEnabled) return false;            // a cinematic switched the menu off
        if (!onMap && !PlayerHasControl()) return false;

        _menu.Open();   // it refuses by itself when the level is finished
        if (!_menu.IsPaused) return false;

        _autoPaused = true;
        return true;
    }

    // Cinematics switch the ball's buttons off. Only called when something goes wrong, never every frame.
    private static bool PlayerHasControl()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
        return player != null && player.isActiveAndEnabled
               && player.MoveAction != null && player.MoveAction.action != null && player.MoveAction.action.enabled;
    }

    private void ShowMessage()
    {
        if (_menu.PressStartText == null || string.IsNullOrEmpty(DisconnectedMessage)) return;

        _menu.PressStartText.text = "<size=" + MessageSize + "%>" + DisconnectedMessage + "</size>\n" + _pressStart;
        _messageShown = true;
    }

    private void HideMessage()
    {
        if (!_messageShown) return;

        _messageShown = false;
        if (_menu.PressStartText != null) _menu.PressStartText.text = _pressStart;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (Update still runs while the time is frozen)
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_padLost)
        {
            _padLost = false;
            if (PauseOnGamepadDisconnect && TryPause()) ShowMessage();
        }

        _pad = Gamepad.current;
    }

    private void LateUpdate()
    {
        bool open = _menu.IsPaused;

        if (open)
        {
            // Start / Esc during the 3-2-1: the menu takes over, and the countdown plays again after it
            if (_counting) StopCounting();
        }
        else if (_menuWasOpen)
        {
            // the menu just closed. CabinetMenu restarted the time a moment ago, in this same frame
            HideMessage();
            if (_autoPaused && CountFrom > 0) BeginCountdown();
            else _autoPaused = false;
        }
        else if (_counting)
        {
            Count();
        }

        _menuWasOpen = open;
    }

    // ------------------------------------------------------------------
    // 3 - 2 - 1
    // ------------------------------------------------------------------
    private void BeginCountdown()
    {
        _counting = true;
        _countTime = 0f;
        _shownNumber = 0;
        Freeze();

        if (CountdownText != null) CountdownText.gameObject.SetActive(true);
        ShowNumber();
    }

    private void Count()
    {
        // real time: the game clock is frozen. Limited, so one long frame cannot skip a number
        _countTime += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        if (_countTime >= CountFrom * SecondsPerNumber)
        {
            EndCountdown();
            return;
        }

        Freeze();
        ShowNumber();
    }

    private void ShowNumber()
    {
        int number = CountFrom - Mathf.FloorToInt(_countTime / SecondsPerNumber);

        if (number != _shownNumber)
        {
            _shownNumber = number;
            Sfx.Play(CountSound);
            if (CountdownText != null) CountdownText.SetText("{0}", number);
        }

        if (CountdownText == null) return;

        float settle = Mathf.Clamp01(Mathf.Repeat(_countTime, SecondsPerNumber) / (SecondsPerNumber * 0.5f));
        CountdownText.rectTransform.localScale = Vector3.one * Mathf.SmoothStep(PopScale, 1f, settle);
    }

    private static void Freeze()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;   // the saws and jets stay silent. The menu sounds are still heard
    }

    // hides the numbers, the time stays as it is
    private void StopCounting()
    {
        _counting = false;
        if (CountdownText != null) CountdownText.gameObject.SetActive(false);
    }

    private void EndCountdown()
    {
        StopCounting();
        _autoPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // ------------------------------------------------------------------
    // TESTS: in Play mode, right-click the title of this component
    // ------------------------------------------------------------------
    [ContextMenu("Test Focus Loss")]
    private void TestFocus()
    {
        if (Application.isPlaying) TryPause();
    }

    [ContextMenu("Test Gamepad Disconnect")]
    private void TestGamepad()
    {
        if (Application.isPlaying && TryPause()) ShowMessage();
    }
}
