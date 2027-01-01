using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The title screen: PRESS START -> the 3 SAVE FILES (the player reads ENTRY 1, 2, 3), with COPY / ERASE / OPTIONS / QUIT under them.
//
//   an empty file       -> a new game: the tutorial ("New Game Scene Name")
//   a file in progress  -> plays at once: into the hub (or the tutorial again if it was never finished)
//   COPY / ERASE        -> pick the file(s), erasing always asks first. Esc / B or CANCEL goes back.
//
// The files, the options and the question are on one dark slate (MenuSlate), built by Elemento > UI > Title Menu Slates.
// Without it (Files Page empty) the old page is used: NEW GAME / CONTINUE / OPTIONS / QUIT, on the last file played.
// The buttons are connected by this script, so their On Click lists stay empty on purpose.
public class MainMenu : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    // The hub scene. CONTINUE loads it.
    public string HubSceneName = "HUB";

    // Scene loaded by NEW GAME (for example your tutorial). Empty = the hub.
    public string NewGameSceneName = "";

    [Header("Save files page (built by Elemento > UI > Title Menu Slates)")]
    [Tooltip("The dark slate that holds the files, the options and the question. Empty = the old look.")]
    public MenuSlate Slate;
    [Tooltip("Empty = the old page (NEW GAME / CONTINUE) is used.")]
    public GameObject FilesPage;
    public TMP_Text FilesTitleText;
    [Tooltip("Messages: a restored backup, a missing scene...")]
    public TMP_Text FilesStatusText;
    [Tooltip("The 3 files, in order.")]
    public Button[] FileButtons;
    public Button CopyButton;
    public Button EraseButton;
    public Button FilesOptionsButton;
    [Tooltip("QUIT, and CANCEL while a file is being copied or erased.")]
    public Button FilesQuitButton;

    [Tooltip("The look of the 3 files: ball, bar and icons. Empty = one line of text per file.")]
    public FileRow[] FileRows;
    [Tooltip("The balls with the skin of each file.")]
    public FileBalls Balls;
    [Tooltip("The old dark layer behind the pages. Not used with a Slate.")]
    public Graphic Backdrop;

    [Header("Save files texts")]
    [Tooltip("An empty file, when choosing where to play.")]
    public string NewGameText = "NEW GAME";
    [Tooltip("An empty file, while a file is copied or erased.")]
    public string EmptyText = "EMPTY";
    [Tooltip("The color of the title and of the selected file while erasing.")]
    public Color EraseColor = new Color(1f, 0.29f, 0.37f, 1f);
    [Tooltip("The same while copying.")]
    public Color CopyColor = new Color(1f, 0.76f, 0.2f, 1f);
    [Tooltip("How dark the hub is behind the files (0 = as before, 1 = black).")]
    [Range(0f, 1f)] public float BackdropAlpha = 0.95f;
    [Tooltip("Seconds the dark layer takes to open on the hub when a file is chosen.")]
    [Min(0.01f)] public float BackdropOpenTime = 0.25f;
    [Tooltip("How much red or amber the dark layer takes while erasing or copying.")]
    [Range(0f, 0.5f)] public float BackdropTint = 0.16f;
    [Tooltip("The name of a save. {0} = number.")]
    public string EntryName = "ENTRY {0}";
    public string PickTitle = "SELECT AN ENTRY";
    public string CopyFromTitle = "COPY WHICH ENTRY?";
    public string CopyToTitle = "COPY ENTRY {0} TO...";
    public string EraseTitle = "ERASE WHICH ENTRY?";
    [Tooltip("{0} = the entry that is copied, {1} = the one that is replaced.")]
    [TextArea] public string CopyQuestion = "COPY ENTRY {0} OVER ENTRY {1}?\nENTRY {1} WILL BE LOST.";
    [TextArea] public string EraseQuestion = "ERASE ENTRY {0}?\nALL ITS PROGRESS WILL BE LOST.";
    public string CopyWord = "COPY";
    public string EraseWord = "ERASE";
    public string OptionsWord = "OPTIONS";
    public string QuitWord = "QUIT";
    public string CancelWord = "CANCEL";
    [Tooltip("Shown when a damaged file was replaced by its backup. {0} = number.")]
    public string RestoredMessage = "ENTRY_0{0} CORRUPTED. BACKUP RESTORED.";
    [Tooltip("Shown when a file AND its backup were damaged. {0} = number.")]
    public string LostMessage = "ENTRY_0{0} CORRUPTED. NO BACKUP FOUND.";

    [Header("Slate: titles and corners")]
    public string CornerWord = "EKA-87";
    public string FilesPath = "C:\\SAVES";
    public string PagesPath = "C:\\EKA-87";
    public string FilesTitle = "SAVES";
    public string OptionsTitle = "OPTIONS";
    public string OptionsSubtitle = "SYSTEM SETTINGS";
    public string QuestionTitle = "WARNING";
    public string QuestionSubtitle = "ARE YOU SURE?";

    [Header("Slate: the button names")]
    public string SelectWord = "SELECT";
    [Tooltip("The question page (ARE YOU SURE?).")]
    public string ConfirmWord = "CONFIRM";
    public string ChangeWord = "CHANGE";
    public string BackWord = "BACK";

    [Header("Options texts")]
    public string MasterWord = "MASTER VOLUME";
    public string SfxWord = "SOUND EFFECTS";
    public string MusicWord = "MUSIC";
    public string TimerWord = "LEVEL TIMER";
    public string FlashWord = "FLASHING EFFECTS";
    public string OnWord = "ON";
    public string OffWord = "OFF";

    [Header("Progress")]
    [Tooltip("The level lists of each world: used to count the total %, the chips and the diamonds.")]
    public WorldData[] Worlds;

    [Header("Behaviour")]
    // PRESS START flashes per second (0 = always visible)
    [Min(0f)] public float BlinkSpeed = 1.5f;

    // seconds of the black fade in and out
    [Min(0.01f)] public float FadeTime = 0.4f;

    [Tooltip("On = PRESS START breathes softly (Blink Speed = breaths per second) instead of blinking. With Flashes OFF it stays still.")]
    public bool PulseInsteadOfBlink = false;
    [Tooltip("On = the screen fades in from black when the menu starts. Off for the title of the hub (it is already on screen).")]
    public bool FadeInAtStart = true;

    [Header("Press start")]
    [Tooltip("The pause action (Gameplay/PauseGame). Filled = ONLY its buttons leave PRESS START (gamepad Start, Esc on the keyboard, or their rebinds). Empty = any button, as before.")]
    public InputActionReference StartAction;
    [Tooltip("With Start Action: the text. {button} = its button on the last device used.")]
    public string StartMessage = "PRESS {button}";
    [Tooltip("The name written for the gamepad Start button (some pads call it Menu or Options).")]
    public string GamepadStartName = "START";

    [Header("Look")]
    public Color TextColor = new Color(0.35f, 0.95f, 1f, 1f);
    public Color ScreenColor = new Color(0.01f, 0.04f, 0.09f, 1f);

    // Optional: your terminal font. Empty = keep the fonts set on the texts.
    public TMP_FontAsset Font;

    [Header("Pages (filled by the builder)")]
    public GameObject BootPage;
    public GameObject MainPage;
    public GameObject OptionsPage;
    public GameObject ConfirmPage;
    public Image ScreenImage;
    public CanvasGroup FadeGroup;

    [Header("Texts (filled by the builder)")]
    public TMP_Text PressStartText;
    public TMP_Text InfoText;
    public TMP_Text StatusText;
    public TMP_Text QuestionText;

    [Header("Buttons (filled by the builder)")]
    public Button NewGameButton;
    public Button ContinueButton;
    public Button OptionsButton;
    public Button QuitButton;
    public Button MasterButton;
    public Button SfxButton;
    public Button MusicButton;
    public Button FullscreenButton;
    public Button TimerButton;
    public Button FlashButton;
    public Button OptionsBackButton;
    public Button YesButton;
    public Button NoButton;

    private const string StartedKey = "Save_Started";

    private enum Page { Boot, Main, Files, Options, Confirm }

    // what a click on a file does
    private enum FileMode { Play, CopyFrom, CopyTo, Erase }

    // The title of the hub (TitleScreen) listens to this: CONTINUE then enters the hub in place (no scene load).
    // Nobody listening = CONTINUE loads the hub scene, as before.
    public event System.Action EnterHubRequested;

    // Set by the title of the hub when coming from the tutorial: PRESS START goes straight into the hub (no menu).
    [System.NonSerialized] public bool StartGoesStraightIn;

    // Set by the title of the hub when another file was chosen: this menu only shows the files again, the chosen one selected. No input.
    [System.NonSerialized] public bool OpenOnFiles;

    // Set by the title of the hub after RETURN TO SAVE FILES (web pause menu): the menu opens on SELECT A FILE instead of
    // PRESS START, with the current file selected. Normal input.
    [System.NonSerialized] public bool StartOnFiles;

    // true while PRESS START is on screen (the title of the hub shows its big name only then)
    public bool IsOnStartPage => _page == Page.Boot;

    private Page _page = Page.Boot;
    private Page _pendingPage;
    private bool _hasPending;
    private bool _loading;
    private bool _hasSave;
    private FileMode _fileMode;
    private int _copyFrom;
    private int _askedFile;                // the file the question is about (NO selects it again)
    private System.Action _confirmed;      // what YES does
    private int _loadedStamp;              // SaveFile.Stamp when the hub behind this title was loaded
    private bool _fullscreen;
    private bool _startSwitchedOn;   // the pause action was off: we switch it off again when we leave
    private GameObject _shownSelection;
    private float _quitX;            // where QUIT stands (CANCEL takes the middle)
    private readonly Dictionary<Button, Line> _labels = new Dictionary<Button, Line>();

    // what is written on a button. Bar: 0 to 1, under 0 = no bar (only a slate shows it)
    private struct Line
    {
        public string Name, Value;
        public float Bar;

        public string OneText => string.IsNullOrEmpty(Value) ? Name : Name + "   " + Value;
    }

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        _loadedStamp = SaveFile.Stamp;

        Time.timeScale = 1f;
        WebBuild.PauseWorldAudio(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Hook(NewGameButton, OnNewGame, null);     // these three play their own sound (confirm, or deny if the scene is missing)
        Hook(ContinueButton, OnContinue, null);
        Hook(OptionsButton, () => Show(Page.Options));
        Hook(QuitButton, Quit);

        // Enter / click moves one step up (volumes wrap from 10 back to 0)
        Hook(MasterButton, () => ChangeOption(MasterButton, 1, true));
        Hook(SfxButton, () => ChangeOption(SfxButton, 1, true));
        Hook(MusicButton, () => ChangeOption(MusicButton, 1, true));
        Hook(FullscreenButton, () => ChangeOption(FullscreenButton, 1, true));
        WebBuild.HideFullscreen(FullscreenButton);
        Hook(TimerButton, () => ChangeOption(TimerButton, 1, true));
        Hook(FlashButton, () => ChangeOption(FlashButton, 1, true));
        Hook(OptionsBackButton, CloseOptions, SfxType.MenuBack);

        Hook(YesButton, () => { System.Action action = _confirmed; _confirmed = null; action?.Invoke(); });
        Hook(NoButton, CloseConfirm, SfxType.MenuBack);

        for (int i = 0; FileButtons != null && i < FileButtons.Length; i++)
        {
            int file = i + 1;
            Hook(FileButtons[i], () => OnFile(file), null);   // plays its own sound
        }

        Hook(CopyButton, () => SetFileMode(FileMode.CopyFrom, null));
        Hook(EraseButton, () => SetFileMode(FileMode.Erase, null));
        Hook(FilesOptionsButton, () => Show(Page.Options));
        WebBuild.HideQuit(QuitButton);
        if (WebBuild.IsWeb) CentreWithoutQuit();
        Hook(FilesQuitButton, () => { if (_fileMode == FileMode.Play) Quit(); else CancelFileMode(); });

        PrepareFileParts();
        ApplyLook();
    }

    private void Start()
    {
        if (OpenOnFiles && HasFilesPage)
        {
            _loading = true;
            Show(Page.Files, FileButton(SaveFile.Current));
            if (Slate != null) Slate.SkipBoot();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);   // the row stays lit
            return;
        }

        if (StartOnFiles && HasFilesPage)
        {
            StartOnFiles = false;
            Show(Page.Files, FileButton(SaveFile.Current));
        }
        else
        {
            Show(Page.Boot);
        }

        if (FadeGroup != null && FadeInAtStart)
            StartCoroutine(Fade(1f, 0f));
    }

    private void OnEnable()
    {
        if (StartAction == null) return;

        _startSwitchedOn = !StartAction.action.enabled;
        if (_startSwitchedOn) StartAction.action.Enable();

        // nothing touched yet, but a pad is plugged in: talk to the pad (the first key press corrects it)
        if (!ButtonPrompt.DeviceKnown && Gamepad.current != null) ButtonPrompt.SetDevice(true);

        ButtonPrompt.DeviceChanged += WriteStartMessage;
        WriteStartMessage();
    }

    private void OnDisable()
    {
        if (Balls != null) Balls.Close();
        ButtonPrompt.DeviceChanged -= WriteStartMessage;
        if (_startSwitchedOn && StartAction != null) StartAction.action.Disable();
        _startSwitchedOn = false;
    }

    // "PRESS START" or "PRESS ESC": the real button, on the last device used. Only runs on a change.
    private void WriteStartMessage()
    {
        if (PressStartText == null || StartAction == null) return;

        string button = null;
        if (ButtonPrompt.UsingGamepad)
        {
            foreach (InputBinding binding in StartAction.action.bindings)
                if (binding.effectivePath == "<Gamepad>/start") button = GamepadStartName;
        }
        if (button == null) button = ButtonPrompt.NameOf(StartAction.action);

        PressStartText.text = StartMessage.Replace("{button}", button.ToUpperInvariant());
    }

    // sound = what a click plays (null = nothing: the action plays its own)
    private void Hook(Button button, UnityEngine.Events.UnityAction action, SfxType? sound = SfxType.MenuConfirm)
    {
        if (button == null) return;

        button.onClick.AddListener(action);
        if (sound.HasValue) button.onClick.AddListener(() => Sfx.Play(sound.Value));   // after the action: a new volume is heard at once

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        SetRow(button, OnSlate(button) ? Slate.NameOf(button) : label != null ? label.text : "");

        // hovering with the mouse selects the button, so mouse and gamepad share one highlight
        EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ =>
        {
            if (button.interactable && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        });
        trigger.triggers.Add(entry);
    }

    private void ApplyLook()
    {
        if (ScreenImage != null) ScreenImage.color = ScreenColor;

        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (OnSlate(text)) continue;   // the slate has its own fonts and colours
            if (Font != null) text.font = Font;
            text.color = TextColor;
        }

        // the selected button is a solid bar, the others are invisible
        foreach (Button button in GetComponentsInChildren<Button>(true))
        {
            if (OnSlate(button)) continue;

            ColorBlock colors = button.colors;
            Color clear = TextColor;
            clear.a = 0f;
            colors.normalColor = clear;
            colors.highlightedColor = clear;
            colors.selectedColor = TextColor;
            colors.pressedColor = TextColor;
            colors.disabledColor = clear;
            colors.fadeDuration = 0f;
            button.colors = colors;

            if (button.targetGraphic != null)
                button.targetGraphic.color = Color.white;
        }
    }

    // ------------------------------------------------------------------
    // INPUT
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_loading)
        {
            // Start was pressed but the hub is not ready yet (title over the tutorial): PRESS START keeps breathing
            if (StartGoesStraightIn && _page == Page.Boot) Blink();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonEast.wasPressedThisFrame);

        switch (_page)
        {
            case Page.Boot:
                Blink();

                if (StartAction != null) WatchDevice(keyboard, pad);

                if (StartAction != null ? StartAction.action.WasPressedThisFrame() : AnyPress(keyboard, pad))
                {
                    Sfx.Play(SfxType.MenuConfirm);
                    if (StartGoesStraightIn && EnterHubRequested != null) EnterHub();
                    else GoTo(HomePage);
                }
                return;

            case Page.Main:
                if (back)
                {
                    GoTo(Page.Boot);
                    Sfx.Play(SfxType.MenuBack);
                }
                break;

            case Page.Files:
                if (back) LeaveFiles();
                break;

            case Page.Options:
                if (back) LeaveOptions();
                else
                {
                    int step = HorizontalPress(keyboard, pad);
                    Button row = SelectedButton();
                    if (step != 0 && row != null)
                    {
                        ChangeOption(row, step, false);
                        if (row != OptionsBackButton) Sfx.Play(SfxType.MenuMove);
                    }
                }
                break;

            case Page.Confirm:
                if (back) LeaveConfirm();
                break;
        }

        if (Slate != null) WatchDevice(keyboard, pad);   // the button names follow the device in use
        RecoverSelection(keyboard, pad);
        RefreshLabels();
    }

    // Esc / B, and a click on their name at the bottom of the slate
    private void LeaveFiles()
    {
        if (_loading) return;
        if (_fileMode == FileMode.Play) GoTo(Page.Boot);
        else CancelFileMode();
        Sfx.Play(SfxType.MenuBack);
    }

    private void LeaveOptions()
    {
        CloseOptions();
        Sfx.Play(SfxType.MenuBack);
    }

    private void LeaveConfirm()
    {
        CloseConfirm();
        Sfx.Play(SfxType.MenuBack);
    }

    // The page changes at the END of the frame, so the Enter / A press that leaves the
    // PRESS START screen cannot also click the first button.
    private void LateUpdate()
    {
        if (!_hasPending) return;

        _hasPending = false;
        Show(_pendingPage);
    }

    private void GoTo(Page page)
    {
        _pendingPage = page;
        _hasPending = true;
    }

    // Any key or button tells which device is in use (the text follows it), even the ones that do nothing here
    private static void WatchDevice(Keyboard keyboard, Gamepad pad)
    {
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) ButtonPrompt.SetDevice(false);

        if (pad != null && (pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame
            || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
            || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
            || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
            || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
            || pad.leftStick.up.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame)) ButtonPrompt.SetDevice(true);
    }

    private static bool AnyPress(Keyboard keyboard, Gamepad pad)
    {
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        return pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame
            || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame);
    }

    // clicking on empty space deselects: the first direction press brings the cursor back
    private void RecoverSelection(Keyboard keyboard, Gamepad pad)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return;

        GameObject selected = events.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy) return;

        bool moved =
            (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                || pad.leftStick.up.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame));

        if (moved) Select(DefaultButton(_page));
    }

    private void Blink()
    {
        if (PressStartText == null) return;

        if (PulseInsteadOfBlink)
        {
            // a soft breath, never off. Flashes OFF = it stays still. (SetAlpha: no text rebuild, no garbage)
            float breath = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * BlinkSpeed * 2f * Mathf.PI);
            PressStartText.canvasRenderer.SetAlpha(GameSettings.Flashes && BlinkSpeed > 0f ? Mathf.Lerp(0.3f, 1f, breath) : 1f);
            return;
        }

        PressStartText.enabled = !GameSettings.Flashes || BlinkSpeed <= 0f
                                 || Mathf.Repeat(Time.unscaledTime * BlinkSpeed, 1f) < 0.6f;
    }

    // ------------------------------------------------------------------
    // PAGES
    // ------------------------------------------------------------------
    private bool HasFilesPage => FilesPage != null && FileButtons != null && FileButtons.Length > 0;

    // the page after PRESS START
    private Page HomePage => HasFilesPage ? Page.Files : Page.Main;

    private void Show(Page page, Button select = null)
    {
        _page = page;
        if (page == Page.Boot) _fileMode = FileMode.Play;

        SetActive(BootPage, page == Page.Boot);
        SetActive(MainPage, page == Page.Main);
        SetActive(FilesPage, page == Page.Files);
        SetActive(OptionsPage, page == Page.Options);
        SetActive(ConfirmPage, page == Page.Confirm);

        if (page != Page.Files && Balls != null) Balls.Close();

        ShowSlate(page);
        SetStatus("");
        if (QuestionText != null && !OnSlate(QuestionText)) QuestionText.color = AccentColor;
        ShowBackdrop(page == Page.Files || page == Page.Options || page == Page.Confirm);
        if (page == Page.Main) FillMainPage();
        if (page == Page.Files) FillFilesPage();
        if (page == Page.Options) FillOptionsPage();

        _shownSelection = null;
        Select(select != null ? select : DefaultButton(page));
        RefreshLabels();
    }

    private bool OnSlate(Component part) => Slate != null && Slate.Holds(part);

    // the title, the corners and the button names of the page
    private void ShowSlate(Page page)
    {
        if (Slate == null) return;

        if (page != Page.Files && page != Page.Options && page != Page.Confirm)
        {
            Slate.Close();
            return;
        }

        Slate.Open();
        Slate.SetAccent(_fileMode == FileMode.Play ? (Color?)null : AccentColor);

        MenuSlate.Key choose = new MenuSlate.Key(Slate.ChooseKey, SelectWord);
        switch (page)
        {
            case Page.Files:
                Slate.Write(CornerWord, FilesPath, FilesTitle, FilesSubtitle);
                Slate.SetKeys(choose, new MenuSlate.Key(Slate.BackKey, _fileMode == FileMode.Play ? BackWord : CancelWord, LeaveFiles));
                break;

            case Page.Options:
                Slate.Write(CornerWord, PagesPath, OptionsTitle, OptionsSubtitle);
                Slate.SetKeys(new MenuSlate.Key(Slate.ChangeKey, ChangeWord), new MenuSlate.Key(Slate.BackKey, BackWord, LeaveOptions));
                break;

            default:
                Slate.Write(CornerWord, PagesPath, QuestionTitle, QuestionSubtitle);
                Slate.SetKeys(new MenuSlate.Key(Slate.ChooseKey, ConfirmWord), new MenuSlate.Key(Slate.BackKey, BackWord, LeaveConfirm));
                break;
        }
    }

    private string FilesSubtitle => _fileMode == FileMode.CopyFrom ? CopyFromTitle
        : _fileMode == FileMode.CopyTo ? string.Format(CopyToTitle, _copyFrom)
        : _fileMode == FileMode.Erase ? EraseTitle : PickTitle;

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }

    private Button DefaultButton(Page page)
    {
        switch (page)
        {
            case Page.Main: return _hasSave && ContinueButton != null ? ContinueButton : NewGameButton;
            case Page.Files: return DefaultFileButton();
            case Page.Options: return MasterButton;
            case Page.Confirm: return NoButton;   // the safe answer
            default: return null;
        }
    }

    private static void Select(Button button)
    {
        if (EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
    }

    private static Button SelectedButton()
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        return selected != null ? selected.GetComponent<Button>() : null;
    }

    private void FillMainPage()
    {
        _hasSave = SaveFile.HasProgress(SaveFile.Current);

        if (ContinueButton != null)
            ContinueButton.interactable = _hasSave;

        if (InfoText == null) return;

        if (!_hasSave)
        {
            InfoText.text = "NO SAVED GAME FOUND";
            return;
        }

        // the same totals as the file screen and the pause menu: installed levels only, hub diamonds included
        LevelProgress.Totals totals = LevelProgress.GameTotals(Worlds);

        InfoText.text = "CHIPS " + totals.Chips + " / " + totals.ChipsMax
                        + "   DIAMONDS " + totals.Diamonds + " / " + totals.DiamondsMax
                        + "   FILES " + NoteLibrary.RecoveredCount() + " / " + NoteLibrary.NoteCount;
    }

    // terminal cursor: "> " in front of the selected line, written in the screen colour
    private void RefreshLabels()
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        if (selected == _shownSelection) return;

        // the cursor went from one button to another (a page that just opened has no "from": silent)
        if (_shownSelection != null && selected != null) Sfx.Play(SfxType.MenuMove);

        _shownSelection = selected;

        Color dark = ScreenColor;
        dark.a = 1f;
        Color dimmed = TextColor;
        dimmed.a = 0.35f;

        RefreshFileParts(selected);

        foreach (KeyValuePair<Button, Line> pair in _labels)
        {
            if (OnSlate(pair.Key))
            {
                Slate.WriteRow(pair.Key, pair.Value.Name, pair.Value.Value, pair.Value.Bar, pair.Key.gameObject == selected);
                continue;
            }

            TMP_Text label = pair.Key.GetComponentInChildren<TMP_Text>(true);
            if (label == null) continue;

            bool isSelected = pair.Key.gameObject == selected;

            label.text = isSelected ? "> " + pair.Value.OneText : pair.Value.OneText;
            label.color = isSelected ? dark : (pair.Key.interactable ? TextColor : dimmed);
        }
    }

    // ------------------------------------------------------------------
    // PLAY, COPY, ERASE, QUIT
    // ------------------------------------------------------------------
    private string NewGameScene => string.IsNullOrEmpty(NewGameSceneName) ? HubSceneName : NewGameSceneName;

    // ---- the old page (no Files Page): always the last file played ----
    private void OnNewGame()
    {
        if (!SceneExists(NewGameScene)) return;

        if (_hasSave)
        {
            Sfx.Play(SfxType.MenuConfirm);
            Ask("START A NEW GAME?\nALL PROGRESS WILL BE ERASED.", SaveFile.Current, () =>
            {
                SaveFile.Erase(SaveFile.Current);
                Play(SaveFile.Current);
            });
        }
        else
        {
            Play(SaveFile.Current);
        }
    }

    private void OnContinue()
    {
        if (_hasSave) Play(SaveFile.Current);
    }

    // ---- the 3 files ----
    private void Play(int file)
    {
        if (_loading) return;

        // the tutorial gives the wall jump: a file that never finished it goes back there, not into the hub
        bool toHub = SaveFile.IsTutorialDone(file);
        bool inPlace = toHub && file == SaveFile.Current && SaveFile.Stamp == _loadedStamp && EnterHubRequested != null;

        if (!inPlace && !SceneExists(toHub ? HubSceneName : NewGameScene)) return;

        Sfx.Play(SfxType.MenuConfirm);
        SaveFile.Use(file);

        if (inPlace)
        {
            EnterHub();
            return;
        }

        if (toHub)
        {
            // the hub behind the title was built with another file: load it again under the picture of this page, then dive straight in
            StartCoroutine(LoadHubAgain());
            return;
        }

        SaveFile.SetInt(StartedKey, 1);
        StartCoroutine(LoadScene(NewGameScene));
    }

    private void OnFile(int file)
    {
        if (_loading) return;

        switch (_fileMode)
        {
            case FileMode.Play:
                Play(file);
                break;

            case FileMode.CopyFrom:
                Sfx.Play(SfxType.MenuConfirm);
                _copyFrom = file;
                SetFileMode(FileMode.CopyTo, null);
                break;

            case FileMode.CopyTo:
                Sfx.Play(SfxType.MenuConfirm);
                if (SaveFile.HasProgress(file))
                    Ask(string.Format(CopyQuestion, _copyFrom, file), file, () => CopyTo(file));
                else
                    CopyTo(file);
                break;

            case FileMode.Erase:
                Sfx.Play(SfxType.MenuConfirm);
                Ask(string.Format(EraseQuestion, file), file, () =>
                {
                    SaveFile.Erase(file);
                    SetFileMode(FileMode.Play, FileButton(file));
                });
                break;
        }
    }

    private void CopyTo(int file)
    {
        SaveFile.Copy(_copyFrom, file);
        SetFileMode(FileMode.Play, FileButton(file));
    }

    private void SetFileMode(FileMode mode, Button select)
    {
        _fileMode = mode;
        Show(Page.Files, select);
    }

    // back to the line that started it
    private void CancelFileMode()
    {
        SetFileMode(FileMode.Play, _fileMode == FileMode.Erase ? EraseButton : CopyButton);
    }

    private Button FileButton(int file)
    {
        return FileButtons != null && file >= 1 && file <= FileButtons.Length ? FileButtons[file - 1] : null;
    }

    // the last file played, or the first one that can be chosen
    private Button DefaultFileButton()
    {
        Button last = FileButton(SaveFile.Current);
        if (last != null && last.interactable) return last;

        foreach (Button button in FileButtons)
            if (button != null && button.interactable) return button;

        return FilesQuitButton;
    }

    private void FillFilesPage()
    {
        bool picking = _fileMode == FileMode.Play;
        bool anyUsed = false;
        string message = "";
        Material[] skins = new Material[FileButtons.Length];

        for (int i = 0; i < FileButtons.Length; i++)
        {
            int file = i + 1;
            bool used = SaveFile.HasProgress(file);
            anyUsed |= used;

            FileRow.Data data = ReadFile(file, used, out skins[i]);
            if (Row(i) != null) Row(i).Fill(data);
            else SetRow(FileButtons[i], data.Name, used ? data.Percent + "%" : data.EmptyText);

            if (FileButtons[i] != null)
                FileButtons[i].interactable = picking || (_fileMode == FileMode.CopyTo ? file != _copyFrom : used);

            if (SaveFile.WasRestored(file)) message += string.Format(RestoredMessage, file) + "   ";
            else if (SaveFile.WasLost(file)) message += string.Format(LostMessage, file) + "   ";
        }

        // while a file is copied or erased, only the files and CANCEL are left
        foreach (Button button in new[] { CopyButton, EraseButton, FilesOptionsButton })
            if (button != null) button.gameObject.SetActive(picking);

        if (picking)
        {
            SetAction(CopyButton, MenuShapeGraphic.ShapeType.Copy, CopyWord);
            SetAction(EraseButton, MenuShapeGraphic.ShapeType.Trash, EraseWord);
            SetAction(FilesOptionsButton, MenuShapeGraphic.ShapeType.Gear, OptionsWord);
        }

        if (CopyButton != null) CopyButton.interactable = anyUsed;
        if (EraseButton != null) EraseButton.interactable = anyUsed;
        ShowQuitOrCancel(picking);

        if (FilesTitleText != null)
        {
            FilesTitleText.text = FilesSubtitle;
            FilesTitleText.color = AccentColor;
        }

        if (Balls != null && HasRows)
        {
            RawImage[] images = new RawImage[FileRows.Length];
            for (int i = 0; i < images.Length; i++) images[i] = Row(i) != null ? Row(i).Ball : null;
            Balls.Open(images, skins);
            _rowSkins = skins;
        }

        if (picking) SetStatus(message.TrimEnd());
    }

    private Material[] _rowSkins;

    // Call it every frame until it says true. One camera draws the small balls of the rows in turn, for a short time:
    // the long first frame of a scene can use up that time, so this asks for each ball that does not show yet.
    public bool DrawMissingBalls()
    {
        if (Balls == null || _rowSkins == null || !HasRows) return true;

        for (int i = 0; i < FileRows.Length && i < _rowSkins.Length; i++)
        {
            if (_rowSkins[i] == null || Row(i) == null || Row(i).Ball == null || Row(i).Ball.enabled) continue;
            Balls.Select(i);
            return false;
        }

        Balls.Select(SaveFile.Current - 1);
        return true;
    }

    private FileRow.Data ReadFile(int file, bool used, out Material skin)
    {
        skin = null;
        FileRow.Data data = new FileRow.Data { Name = string.Format(EntryName, file), Used = used, EmptyText = _fileMode == FileMode.Play ? NewGameText : EmptyText };
        if (!used) return data;

        // every script below reads this file, not the one being played
        using (SaveFile.LookAt(file))
        {
            LevelProgress.Totals totals = LevelProgress.GameTotals(Worlds);
            data.Percent = totals.Percent;
            data.Chips = totals.Chips;
            data.Diamonds = totals.Diamonds;
            data.Atoms = NoteLibrary.RecoveredCount();
            if (Balls != null) skin = Balls.EquippedSkin();
        }

        return data;
    }

    // ---- the look of the files page ----
    private bool HasRows => Slate != null && FileRows != null && FileRows.Length > 0;
    private Color AccentColor => _fileMode == FileMode.Erase ? EraseColor : _fileMode == FileMode.Play ? TextColor : CopyColor;

    private void ShowBackdrop(bool show)
    {
        if (Backdrop == null) return;

        Backdrop.gameObject.SetActive(show);
        Color dark = _fileMode == FileMode.Play ? Color.black : Color.Lerp(Color.black, AccentColor, BackdropTint);
        dark.a = BackdropAlpha;
        Backdrop.color = dark;
    }

    private FileRow Row(int index)
    {
        return FileRows != null && index >= 0 && index < FileRows.Length ? FileRows[index] : null;
    }

    private static bool HasOwnLook(Button button)
    {
        return button != null && (button.GetComponent<FileRow>() != null || button.GetComponent<FileActionButton>() != null);
    }

    // these buttons draw themselves: no "> " in front of them
    private void PrepareFileParts()
    {
        if (FileButtons != null)
            foreach (Button button in FileButtons)
                if (HasOwnLook(button)) _labels.Remove(button);

        foreach (Button button in new[] { CopyButton, EraseButton, FilesOptionsButton, FilesQuitButton })
            if (HasOwnLook(button)) _labels.Remove(button);

        if (FilesQuitButton != null) _quitX = ((RectTransform)FilesQuitButton.transform).anchoredPosition.x;
    }

    private static void SetAction(Button button, MenuShapeGraphic.ShapeType icon, string word)
    {
        if (button != null && button.TryGetComponent(out FileActionButton action)) action.SetContent(icon, word);
    }

    private void ShowQuitOrCancel(bool quit)
    {
        if (FilesQuitButton == null) return;

        // no QUIT in a browser, but CANCEL stays
        FilesQuitButton.gameObject.SetActive(!quit || !WebBuild.IsWeb);

        if (!FilesQuitButton.TryGetComponent(out FileActionButton action))
        {
            SetRow(FilesQuitButton, quit ? QuitWord : CancelWord);
            return;
        }

        action.SetContent(quit ? MenuShapeGraphic.ShapeType.Power : MenuShapeGraphic.ShapeType.Cross, quit ? QuitWord : CancelWord);
        RectTransform rect = (RectTransform)FilesQuitButton.transform;
        rect.anchoredPosition = new Vector2(quit ? _quitX : 0f, rect.anchoredPosition.y);
    }

    // The cursor moved or the page changed: the selected file lights up (red while erasing) and its ball turns
    private void RefreshFileParts(GameObject selected)
    {
        if (_page != Page.Files || !HasRows) return;

        int chosen = -1;
        for (int i = 0; i < FileButtons.Length; i++)
        {
            if (FileButtons[i] == null || Row(i) == null) continue;
            bool isSelected = FileButtons[i].gameObject == selected;
            if (isSelected) chosen = i;
            Row(i).Refresh(isSelected, FileButtons[i].interactable, Slate, _fileMode == FileMode.CopyTo && i + 1 == _copyFrom);
        }

        if (Balls != null) Balls.Select(chosen);

        foreach (Button button in new[] { CopyButton, EraseButton, FilesOptionsButton, FilesQuitButton })
            if (button != null && button.TryGetComponent(out FileActionButton action))
                action.Refresh(button.gameObject == selected, button.interactable, Slate);
    }

    // web: COPY / ERASE / OPTIONS take the middle of the line, QUIT is not there
    private void CentreWithoutQuit()
    {
        if (FilesQuitButton == null || FilesOptionsButton == null) return;

        float half = (((RectTransform)FilesQuitButton.transform).anchoredPosition.x
                      - ((RectTransform)FilesOptionsButton.transform).anchoredPosition.x) * 0.5f;

        foreach (Button button in new[] { CopyButton, EraseButton, FilesOptionsButton })
        {
            if (button == null) continue;
            RectTransform rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x + half, rect.anchoredPosition.y);
        }
    }

    // ---- the question page ----
    private void Ask(string question, int file, System.Action yes)
    {
        _askedFile = file;
        _confirmed = yes;
        if (QuestionText != null) QuestionText.text = question;
        Show(Page.Confirm);
    }

    private void CloseConfirm()
    {
        _confirmed = null;

        if (HasFilesPage) Show(Page.Files, FileButton(_askedFile));   // same step: another file can be chosen
        else Show(Page.Main, NewGameButton);
    }

    private void SetStatus(string message)
    {
        if (StatusText != null) StatusText.text = message;
        if (FilesStatusText != null) FilesStatusText.text = message.Replace("\n", "  ");   // one line between the title and the files
    }

    // Already in the hub (its title screen): no load, the title dives into the hub
    private void EnterHub()
    {
        _loading = true;   // no more input here

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        SaveFile.SaveNow();
        StartCoroutine(DiveIntoHub());
    }

    // The slate stays open: TitleScreen flies through it, at once. (A menu with the old dark layer: the layer opens first.)
    private IEnumerator DiveIntoHub()
    {
        if (Slate != null && Slate.IsOpen)
        {
            if (Backdrop != null) Backdrop.gameObject.SetActive(false);
            EnterHubRequested?.Invoke();
            yield break;
        }

        if (Backdrop != null && Backdrop.gameObject.activeSelf)
        {
            SetActive(FilesPage, false);
            SetActive(MainPage, false);
            if (Balls != null) Balls.Close();

            Color dark = Backdrop.color;
            for (float t = 0f; t < BackdropOpenTime; t += Time.unscaledDeltaTime)
            {
                Backdrop.color = new Color(dark.r, dark.g, dark.b, dark.a * (1f - t / BackdropOpenTime));
                yield return null;
            }
            Backdrop.gameObject.SetActive(false);
        }

        EnterHubRequested?.Invoke();
    }

    private bool SceneExists(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName))
            return true;

        Sfx.Play(SfxType.MenuDeny);

        SetStatus("FILE NOT FOUND: " + sceneName + "\nADD THE SCENE TO THE BUILD SETTINGS.");

        return false;
    }

    // No fade and no black: the last picture of the page stays on screen, the music plays on
    private IEnumerator LoadHubAgain()
    {
        _loading = true;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        SaveFile.SaveNow();
        yield return new WaitForEndOfFrame();

        TitleScreen.RequestDive();
        Elemento.Audio.ElementoMusicEngine music = Elemento.Audio.ElementoMusicEngine.Instance;
        if (music != null && music.IsPlaying) music.CarryIntoNextScene();
        UnityEngine.SceneManagement.SceneManager.LoadScene(HubSceneName);
    }

    private IEnumerator LoadScene(string sceneName)
    {
        _loading = true;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        SaveFile.SaveNow();
        yield return Fade(0f, 1f);

        // the music fades out too (0.15 s), then the scene loads
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(sceneName);
    }

    private IEnumerator Fade(float from, float to)
    {
        if (FadeGroup == null) yield break;

        float t = 0f;

        while (t < FadeTime)
        {
            t += Time.unscaledDeltaTime;
            FadeGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / FadeTime));
            yield return null;
        }

        FadeGroup.alpha = to;
    }

    private void Quit()
    {
        SaveFile.SaveNow();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------
    // OPTIONS
    // ------------------------------------------------------------------
    private void FillOptionsPage()
    {
        _fullscreen = Screen.fullScreen;

        SetVolume(MasterButton, MasterWord, GameSettings.Master);
        SetVolume(SfxButton, SfxWord, GameSettings.SfxVolume);
        SetVolume(MusicButton, MusicWord, GameSettings.Music);
        SetFullscreenRow();
        SetRow(TimerButton, TimerWord, OnOff(GameSettings.ShowTimer));
        SetRow(FlashButton, FlashWord, OnOff(GameSettings.Flashes));

        _shownSelection = null;   // forces the texts to be rewritten
        RefreshLabels();
    }

    private string OnOff(bool value) => value ? OnWord : OffWord;

    private void SetVolume(Button button, string label, int value)
    {
        SetRow(button, label, value.ToString(), (float)value / GameSettings.MaxVolume);
    }

    // GameSettings gives the name and the value in one text, 3 spaces between them
    private void SetFullscreenRow()
    {
        string label = GameSettings.FullscreenLabel(_fullscreen);
        int cut = label.IndexOf("   ", System.StringComparison.Ordinal);
        if (cut < 0) SetRow(FullscreenButton, label);
        else SetRow(FullscreenButton, label.Substring(0, cut), label.Substring(cut + 3));
    }

    private void SetRow(Button button, string label, string value = "", float bar = -1f)
    {
        if (button != null) _labels[button] = new Line { Name = label, Value = value, Bar = bar };
    }

    private void ChangeOption(Button row, int step, bool wrap)
    {
        if (row == MasterButton) GameSettings.Master = Step(GameSettings.Master, step, wrap);
        else if (row == SfxButton) GameSettings.SfxVolume = Step(GameSettings.SfxVolume, step, wrap);
        else if (row == MusicButton) GameSettings.Music = Step(GameSettings.Music, step, wrap);
        else if (row == TimerButton) GameSettings.ShowTimer = !GameSettings.ShowTimer;
        else if (row == FlashButton) GameSettings.Flashes = !GameSettings.Flashes;
        else if (row == FullscreenButton)
        {
            // Unity applies this at the end of the frame: show the value we asked for
            _fullscreen = !_fullscreen;
            GameSettings.SetFullscreen(_fullscreen);
        }
        else return;   // the BACK button

        bool asked = _fullscreen;
        FillOptionsPage();
        _fullscreen = asked;
        SetFullscreenRow();
        _shownSelection = null;
        RefreshLabels();
    }

    private static int Step(int value, int step, bool wrap)
    {
        int next = value + step;
        if (wrap && next > GameSettings.MaxVolume) return 0;
        return Mathf.Clamp(next, 0, GameSettings.MaxVolume);
    }

    private void CloseOptions()
    {
        PlayerPrefs.Save();
        Show(HomePage, HasFilesPage ? FilesOptionsButton : OptionsButton);
    }

    private static int HorizontalPress(Keyboard keyboard, Gamepad pad)
    {
        if ((keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame))) return -1;

        if ((keyboard != null && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame))) return 1;

        return 0;
    }
}