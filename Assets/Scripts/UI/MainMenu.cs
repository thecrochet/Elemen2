using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The title screen: PRESS START -> the 3 SAVE FILES, with COPY / ERASE / OPTIONS / QUIT under them.
//
//   an empty file       -> a new game: the tutorial ("New Game Scene Name")
//   a file in progress  -> plays at once: into the hub (or the tutorial again if it was never finished)
//   COPY / ERASE        -> pick the file(s), erasing always asks first. Esc / B or CANCEL goes back.
//
// The files page is built by Elemento > UI > Add File Slots To Title Menu. Without it (Files Page empty) the old page
// is used: NEW GAME / CONTINUE / OPTIONS / QUIT, on the last file played.
// The buttons are connected by this script, so their On Click lists stay empty on purpose.
public class MainMenu : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    // The hub scene. CONTINUE loads it.
    public string HubSceneName = "HUB";

    // Scene loaded by NEW GAME (for example your tutorial). Empty = the hub.
    public string NewGameSceneName = "";

    [Header("Save files page (built by Elemento > UI > Add File Slots To Title Menu)")]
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

    [Header("Save files texts")]
    [Tooltip("{0} = number, {1} = total %, {2} = chips, {3} = diamonds, {4} = atoms. <pos=30%> = where a column starts on the line.")]
    public string FileLine = "FILE {0}<pos=17%>{1}%<pos=30%>CHIPS {2}<pos=50%>DIAMONDS {3}<pos=76%>ATOMS {4}";
    public string EmptyFileLine = "FILE {0}<pos=17%>EMPTY";
    public string PickTitle = "SELECT A FILE";
    public string CopyFromTitle = "COPY WHICH FILE?";
    public string CopyToTitle = "COPY FILE {0} TO...";
    public string EraseTitle = "ERASE WHICH FILE?";
    [Tooltip("Shown when a damaged file was replaced by its backup. {0} = number.")]
    public string RestoredMessage = "FILE_0{0} CORRUPTED. BACKUP RESTORED.";
    [Tooltip("Shown when a file AND its backup were damaged. {0} = number.")]
    public string LostMessage = "FILE_0{0} CORRUPTED. NO BACKUP FOUND.";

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
    private readonly Dictionary<Button, string> _labels = new Dictionary<Button, string>();

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        _loadedStamp = SaveFile.Stamp;

        Time.timeScale = 1f;
        AudioListener.pause = false;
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

        ApplyLook();
    }

    private void Start()
    {
        Show(Page.Boot);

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
        _labels[button] = label != null ? label.text : "";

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
            text.color = TextColor;
            if (Font != null) text.font = Font;
        }

        // the selected button is a solid bar, the others are invisible
        foreach (Button button in GetComponentsInChildren<Button>(true))
        {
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
                if (back)
                {
                    if (_fileMode == FileMode.Play) GoTo(Page.Boot);
                    else CancelFileMode();
                    Sfx.Play(SfxType.MenuBack);
                }
                break;

            case Page.Options:
                if (back)
                {
                    CloseOptions();
                    Sfx.Play(SfxType.MenuBack);
                }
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
                if (back)
                {
                    CloseConfirm();
                    Sfx.Play(SfxType.MenuBack);
                }
                break;
        }

        RecoverSelection(keyboard, pad);
        RefreshLabels();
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

        SetStatus("");
        if (page == Page.Main) FillMainPage();
        if (page == Page.Files) FillFilesPage();
        if (page == Page.Options) FillOptionsPage();

        _shownSelection = null;
        Select(select != null ? select : DefaultButton(page));
        RefreshLabels();
    }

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

        int found = 0;
        int max = 0;
        int diamonds = 0;
        int diamondsMax = 0;

        if (Worlds != null)
        {
            foreach (WorldData world in Worlds)
            {
                if (world == null) continue;

                for (int i = 0; i < world.LevelCount; i++)
                {
                    found += StarSave.Get(world.SceneName(i));
                    diamonds += Diamond.CountCollected(world.SceneName(i));
                }

                max += world.LevelCount * 3;
                diamondsMax += world.LevelCount * Diamond.PerLevel;
            }
        }

        InfoText.text = "CHIPS " + found + " / " + max
                        + "   DIAMONDS " + diamonds + " / " + diamondsMax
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

        foreach (KeyValuePair<Button, string> pair in _labels)
        {
            TMP_Text label = pair.Key.GetComponentInChildren<TMP_Text>(true);
            if (label == null) continue;

            bool isSelected = pair.Key.gameObject == selected;

            label.text = isSelected ? "> " + pair.Value : pair.Value;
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
            // the hub behind the title was built with another file: load it again, then dive straight in
            TitleScreen.RequestDive();
            StartCoroutine(LoadScene(HubSceneName));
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
                    Ask("COPY FILE " + _copyFrom + " OVER FILE " + file + "?\nFILE " + file + " WILL BE LOST.", file, () => CopyTo(file));
                else
                    CopyTo(file);
                break;

            case FileMode.Erase:
                Sfx.Play(SfxType.MenuConfirm);
                Ask("ERASE FILE " + file + "?\nALL ITS PROGRESS WILL BE LOST.", file, () =>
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

        for (int i = 0; i < FileButtons.Length; i++)
        {
            int file = i + 1;
            bool used = SaveFile.HasProgress(file);
            anyUsed |= used;

            SetRow(FileButtons[i], used ? DescribeFile(file) : string.Format(EmptyFileLine, file));

            if (FileButtons[i] != null)
                FileButtons[i].interactable = picking || (_fileMode == FileMode.CopyTo ? file != _copyFrom : used);

            if (SaveFile.WasRestored(file)) message += string.Format(RestoredMessage, file) + "\n";
            else if (SaveFile.WasLost(file)) message += string.Format(LostMessage, file) + "\n";
        }

        // while a file is copied or erased, only the files and CANCEL are left
        foreach (Button button in new[] { CopyButton, EraseButton, FilesOptionsButton })
            if (button != null) button.gameObject.SetActive(picking);

        if (CopyButton != null) CopyButton.interactable = anyUsed;
        if (EraseButton != null) EraseButton.interactable = anyUsed;
        SetRow(FilesQuitButton, picking ? "QUIT" : "CANCEL");
        if (WebBuild.IsWeb && FilesQuitButton != null) FilesQuitButton.gameObject.SetActive(!picking);   // no QUIT in a browser, but CANCEL stays

        if (FilesTitleText != null)
            FilesTitleText.text = _fileMode == FileMode.CopyFrom ? CopyFromTitle
                : _fileMode == FileMode.CopyTo ? string.Format(CopyToTitle, _copyFrom)
                : _fileMode == FileMode.Erase ? EraseTitle : PickTitle;

        if (picking) SetStatus(message.TrimEnd());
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

    private string DescribeFile(int file)
    {
        using (SaveFile.LookAt(file))
        {
            LevelProgress.Totals totals = LevelProgress.GameTotals(Worlds);
            return string.Format(FileLine, file, totals.Percent, totals.Chips, totals.Diamonds, NoteLibrary.RecoveredCount());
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
        if (FilesStatusText != null) FilesStatusText.text = message;
    }

    // Already in the hub (its title screen): no load, the title dives into the hub
    private void EnterHub()
    {
        _loading = true;   // no more input here

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        SaveFile.SaveNow();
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

        SetRow(MasterButton, "MASTER VOLUME   " + GameSettings.Master);
        SetRow(SfxButton, "SOUND EFFECTS   " + GameSettings.SfxVolume);
        SetRow(MusicButton, "MUSIC   " + GameSettings.Music);
        SetRow(FullscreenButton, GameSettings.FullscreenLabel(_fullscreen));
        SetRow(TimerButton, "LEVEL TIMER   " + OnOff(GameSettings.ShowTimer));
        SetRow(FlashButton, "FLASHING EFFECTS   " + OnOff(GameSettings.Flashes));

        _shownSelection = null;   // forces the texts to be rewritten
        RefreshLabels();
    }

    private static string OnOff(bool value) => value ? "ON" : "OFF";

    private void SetRow(Button button, string label)
    {
        if (button != null) _labels[button] = label;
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
        SetRow(FullscreenButton, GameSettings.FullscreenLabel(asked));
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
