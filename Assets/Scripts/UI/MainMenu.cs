using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The title screen: PRESS START -> NEW GAME / CONTINUE / OPTIONS / QUIT.
// Put it on the Canvas of the MainMenu scene (the builder GameObject > Elemento > UI > Main Menu does everything).
//
// CONTINUE loads the hub. NEW GAME erases the progress (NOT the options) and loads "New Game Scene Name"
// (empty = the hub). The buttons are connected by this script, so their On Click lists stay empty on purpose.
public class MainMenu : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    // The hub scene. CONTINUE loads it.
    public string HubSceneName = "HUB";

    // Scene loaded by NEW GAME (for example your tutorial). Empty = the hub.
    public string NewGameSceneName = "";

    [Header("What NEW GAME erases (the builder fills these)")]
    // The level lists of each world: used to find every saved time, star, diamond and atom
    public WorldData[] Worlds;

    // The skin shop catalog (purchases are forgotten). Optional.
    public SkinCatalog ShopCatalog;

    // Extra scene names that can hold saved data (tutorial, secret levels...)
    public string[] ExtraSceneNames;

    // The Id of every HubLock of the hub (Fire, Earth, Air...)
    public string[] HubLockIds = { "Fire", "Earth", "Air" };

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

    private enum Page { Boot, Main, Options, Confirm }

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
    private bool _fullscreen;
    private bool _startSwitchedOn;   // the pause action was off: we switch it off again when we leave
    private GameObject _shownSelection;
    private readonly Dictionary<Button, string> _labels = new Dictionary<Button, string>();

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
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

        Hook(YesButton, StartNewGame, null);
        Hook(NoButton, () => Show(Page.Main, NewGameButton), SfxType.MenuBack);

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
                    else GoTo(Page.Main);
                }
                return;

            case Page.Main:
                if (back)
                {
                    GoTo(Page.Boot);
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
                    Show(Page.Main, NewGameButton);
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
    private void Show(Page page, Button select = null)
    {
        _page = page;

        SetActive(BootPage, page == Page.Boot);
        SetActive(MainPage, page == Page.Main);
        SetActive(OptionsPage, page == Page.Options);
        SetActive(ConfirmPage, page == Page.Confirm);

        if (StatusText != null) StatusText.text = "";
        if (page == Page.Main) FillMainPage();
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
        _hasSave = HasSave();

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
    // NEW GAME / CONTINUE / QUIT
    // ------------------------------------------------------------------
    private string NewGameScene => string.IsNullOrEmpty(NewGameSceneName) ? HubSceneName : NewGameSceneName;

    private void OnNewGame()
    {
        if (!SceneExists(NewGameScene)) return;

        if (_hasSave)
        {
            if (QuestionText != null)
                QuestionText.text = "START A NEW GAME?\nALL PROGRESS WILL BE ERASED.";

            Show(Page.Confirm);
            Sfx.Play(SfxType.MenuConfirm);
        }
        else
        {
            StartNewGame();
        }
    }

    private void StartNewGame()
    {
        if (_loading || !SceneExists(NewGameScene)) return;

        Sfx.Play(SfxType.MenuConfirm);

        EraseSave();
        PlayerPrefs.SetInt(StartedKey, 1);
        PlayerPrefs.Save();

        StartCoroutine(LoadScene(NewGameScene));
    }

    private void OnContinue()
    {
        if (!_hasSave || _loading) return;

        if (EnterHubRequested != null)
        {
            Sfx.Play(SfxType.MenuConfirm);
            EnterHub();
            return;
        }

        if (!SceneExists(HubSceneName)) return;

        Sfx.Play(SfxType.MenuConfirm);

        StartCoroutine(LoadScene(HubSceneName));
    }

    // Already in the hub (its title screen): no load, the title dives into the hub
    private void EnterHub()
    {
        _loading = true;   // no more input here

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        PlayerPrefs.Save();
        EnterHubRequested?.Invoke();
    }

    private bool SceneExists(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName))
            return true;

        Sfx.Play(SfxType.MenuDeny);

        if (StatusText != null)
            StatusText.text = "FILE NOT FOUND: " + sceneName + "\nADD THE SCENE TO THE BUILD SETTINGS.";

        return false;
    }

    private IEnumerator LoadScene(string sceneName)
    {
        _loading = true;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        PlayerPrefs.Save();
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
        PlayerPrefs.Save();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------
    // THE SAVE
    // ------------------------------------------------------------------
    // Every scene name that can hold saved data: the world lists, the Build Settings and the extra names
    private HashSet<string> CollectSceneNames()
    {
        HashSet<string> names = new HashSet<string>();

        if (Worlds != null)
        {
            foreach (WorldData world in Worlds)
            {
                if (world == null) continue;

                for (int i = 0; i < world.LevelCount; i++)
                    names.Add(world.SceneName(i));
            }
        }

        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            names.Add(System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));

        if (ExtraSceneNames != null)
        {
            foreach (string extra in ExtraSceneNames)
            {
                if (!string.IsNullOrEmpty(extra)) names.Add(extra);
            }
        }

        return names;
    }

    // CONTINUE only works if there is something to continue
    private bool HasSave()
    {
        if (PlayerPrefs.GetInt(StartedKey, 0) == 1) return true;
        if (PowerSave.Mask != 0) return true;
        if (NoteLibrary.RecoveredCount() > 0) return true;

        foreach (string scene in CollectSceneNames())
        {
            if (PlayerPrefs.HasKey("BestTime_" + scene)) return true;
        }

        return false;
    }

    // Erases the PROGRESS only. The options (volumes, fullscreen, timer, flashes) are kept.
    private void EraseSave()
    {
        foreach (string scene in CollectSceneNames())
        {
            PlayerPrefs.DeleteKey("BestTime_" + scene);
            PlayerPrefs.DeleteKey("Stars_" + scene);

            for (int id = 0; id < 10; id++)
            {
                PlayerPrefs.DeleteKey("Diamond_" + scene + "_" + id);
                PlayerPrefs.DeleteKey("Atom_" + scene + "_" + id);
            }
        }

        for (int note = 1; note <= NoteLibrary.NoteCount; note++)
            NoteLibrary.Forget(note);

        HubRaceData.EraseSaves();

        PowerSave.Clear();
        PowerCardSave.ResetAll();   // the NEW POWER cards show again, the menu hides the powers again

        if (HubLockIds != null)
        {
            foreach (string id in HubLockIds)
                PlayerPrefs.DeleteKey("HubOpen_" + id);
        }

        if (ShopCatalog != null)
            ShopSave.Reset(ShopCatalog);

        // the shop keys that do not depend on the catalog
        PlayerPrefs.DeleteKey("Shop_Equipped");
        PlayerPrefs.DeleteKey("Shop_Spent_Diamonds");
        PlayerPrefs.DeleteKey("Shop_Spent_Cores");
        PlayerPrefs.DeleteKey("Shop_TestBonus_Diamonds");
        PlayerPrefs.DeleteKey("Shop_TestBonus_Cores");

        PlayerPrefs.DeleteKey(StartedKey);
        PlayerPrefs.Save();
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
        Show(Page.Main, OptionsButton);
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
