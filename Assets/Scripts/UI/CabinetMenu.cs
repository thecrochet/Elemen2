using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The arcade cabinet menu, for levels AND the hub (it replaces PauseMenu).
//
// Flow: Esc / gamepad Start -> the main page (the old PRESS START page is still there: Press Start Screen).
// Pages: main menu, ARCHIVE (the 30 notes and the big atom), a note reader, ISOTOPES (code name: powers, PowersPanel), TRANSMUTATIONS (code name:
// isotopes, IsotopesPanel), SECTORS (code name: cores, Chips, Diamonds and best times per world), TRIALS (TrialsPanel), CONTROLS (ControlsPanel),
// OPTIONS and an "are you sure?" page. It also shows the small "file recovered" message while you play.
// THE SLATE: the pages of the list Slate Pages are drawn on one shared MenuSlate, like TRIALS. SECTORS wears the colour of its world.
// ARCHIVE: Text notes open the reader page. Voice, Video and Image notes open the Archive Media Window (also a page of the slate).
//
// PAUSE: while the menu is open the game is FROZEN (Time.timeScale = 0, kept at 0 even if another script
// tries to restart it) and the ball's buttons (move, jump, dash...) are switched off. Both come back when it closes.
//
// Put it on the menu CANVAS (never on the Cabinet child, which is hidden while you play).
// Elemento > UI > Pause Menu Slate, and Pause Menu Slate (Sectors, Archive, Controls), draw the pages of the slate and fill their slots.
// The buttons are connected by this script, so their On Click lists stay empty on purpose.
public class CabinetMenu : MonoBehaviour
{
    public enum MenuContext { Auto, Level, Hub }
    public enum BootScreen { EveryOpen, FirstOpenOnly, Never }

    // append only: the numbers are saved in the prefab (Slate Pages)
    public enum Page { Closed, Boot, Main, Cores, Confirm, Archive, Reader, Powers, Options, Media, Controls, Isotopes, Trials }

    [System.Serializable]
    public class SlatePage
    {
        public Page Page;
        public string Title = "TITLE";
        [Tooltip("Main page: {0} = where we are. Powers: {0} = the powers that are yours, {1} = all of them. Sectors: {0} = the world. "
                 + "Archive: {0} = the files found, {1} = all of them. Reader and Media: {0} = the title of the note (and in Title, {0} = its number).")]
        public string Subtitle = "";
        [Tooltip("Upper right corner. {0} = the folder of this level (or of the hub). Sectors: the folder of the world.")]
        public string Path = "{0}";

        [Header("Button names (empty = not shown)")]
        public string SelectWord = "SELECT";
        [Tooltip("Media: only shown when the media has ended, with the Replay button.")]
        public string ConfirmWord = "";
        public string ChangeWord = "";
        [Tooltip("Q / LB, and E / RB. The mouse can click them.")]
        public string PreviousWord = "";
        public string NextWord = "";
        [Tooltip("Q and E together, with one word. A click = the next one.")]
        public string BothWord = "";
        [Tooltip("The mouse can click this one.")]
        public string BackWord = "BACK";
    }

    [System.Serializable]
    public class World
    {
        [Tooltip("The World asset (Assets/Data/Worlds): it gives the name, the color and the number of levels. The three fields under it are only used when this is empty.")]
        public WorldData Data;

        public string Name = "FIRE";

        // scene name without the number: "W1_L" gives W1_L01, W1_L02...
        public string ScenePrefix = "W1_L";

        [Range(1, 20)] public int LevelCount = 20;

        public int Count => Data != null ? Data.LevelCount : LevelCount;
        public string Prefix => Data != null && !string.IsNullOrEmpty(Data.ScenePrefix) ? Data.ScenePrefix : ScenePrefix;
        public string Label => Data != null ? Data.Title : Name;
        public string Folder => Data != null ? Data.Folder : "C:\\" + Name;

        // level: 1, 2, 3...
        public string Scene(int level) => Prefix + level.ToString("00");
    }

    [Header("Where are we?")]
    // Auto = a scene with a LevelManager is a level, any other scene is the hub
    public MenuContext Context = MenuContext.Auto;

    // scene loaded by RETURN TO HUB (must be in the Build Settings). Empty = button shows OFFLINE.
    public string HubSceneName = "";

    [Tooltip("Scene loaded by the title button: the hub, which then opens on its title screen. " +
             "PC: RETURN TO MAIN MENU (PRESS START, then the save files). Web: RETURN TO SAVE FILES (straight to SELECT A FILE). " +
             "Must be in the Build Settings. Empty = button shows OFFLINE.")]
    public string TitleSceneName = "HUB";

    [Tooltip("11 lines fit on the slate. In a level on PC, RESTART + RETURN TO HUB + the title button + QUIT would make 12.\n" +
             "Off = in levels, QUIT GAME is hidden (quit from the main menu); the title button stays.\n" +
             "On = in levels, QUIT GAME stays and the title button is hidden.\nThe hub always has both on PC. The web build never shows QUIT.")]
    public bool QuitInLevels = false;

    [Header("Behaviour")]
    public BootScreen PressStartScreen = BootScreen.Never;
    public bool ConfirmRestart = false;

    // PRESS START flashes per second (0 = always visible)
    [Min(0f)] public float BlinkSpeed = 1.5f;

    [Header("Slate")]
    [Tooltip("The dark slate behind the pages of the list. Made by Elemento > UI > Pause Menu Slate.")]
    public MenuSlate Slate;
    public string CornerWord = "PLAYER MENU";
    [Tooltip("{0} = the place of the world (WorldData), {1} = the number of the level.")]
    public string PlaceFormat = "{0} {1}";
    public string HubName = "HUB";
    public string HubPath = "C:\\HUB";
    [Tooltip("A level that belongs to no World asset of the list Worlds: the tutorial.")]
    public string NoWorldName = "TUTORIAL";
    public string NoWorldPath = "C:\\TUTORIAL";

    [Tooltip("The pages drawn on the slate, and their words.")]
    public SlatePage[] SlatePages =
    {
        new SlatePage { Page = Page.Main, Title = "PAUSED", Subtitle = "{0}", ConfirmWord = "OPEN", BackWord = "RESUME" },
        new SlatePage { Page = Page.Powers, Title = "ISOTOPES", Subtitle = "{0} OF {1} STABILIZED", Path = "C:\\ISOTOPES", ConfirmWord = "INSTRUCTIONS" },
        new SlatePage { Page = Page.Options, Title = "OPTIONS", Subtitle = "SYSTEM SETTINGS", Path = "C:\\OPTIONS", SelectWord = "", ChangeWord = "CHANGE" },
        new SlatePage { Page = Page.Confirm, Title = "WARNING", Subtitle = "ARE YOU SURE?", ConfirmWord = "CONFIRM" },
        new SlatePage { Page = Page.Cores, Title = "SECTORS", Subtitle = "{0}", SelectWord = "", BothWord = "CHANGE SECTOR" },
        new SlatePage { Page = Page.Archive, Title = "ARCHIVE", Subtitle = "{0} OF {1} FILES", Path = "C:\\ARCHIVE", ConfirmWord = "OPEN" },
        new SlatePage { Page = Page.Reader, Title = "FILE_{0}", Subtitle = "{0}", Path = "C:\\ARCHIVE", SelectWord = "", PreviousWord = "PREVIOUS", NextWord = "NEXT" },
        new SlatePage { Page = Page.Media, Title = "FILE_{0}", Subtitle = "{0}", Path = "C:\\ARCHIVE", SelectWord = "", ConfirmWord = "REPLAY" },
        new SlatePage { Page = Page.Controls, Title = "CONTROLS", Subtitle = "GAMEPAD AND KEYS", Path = "C:\\CONTROLS", SelectWord = "" }
    };

    [Header("Options texts (slate)")]
    public string MasterWord = "MASTER VOLUME";
    public string SfxWord = "SOUND EFFECTS";
    public string MusicWord = "MUSIC";
    public string TimerWord = "LEVEL TIMER";
    public string FlashWord = "FLASHING EFFECTS";
    public string OnWord = "ON";
    public string OffWord = "OFF";

    [Header("Archive")]
    // the asset with the 30 notes (Assets/Data/NoteLibrary)
    public NoteLibrary Notes;

    // seconds the "file recovered" message stays on screen
    [Min(0f)] public float ToastTime = 2.5f;

    [Tooltip("The subtitle when the 30 files are found.")]
    public string CompleteSubtitle = "ATOM COMPLETE";
    [Tooltip("The selected file. {0} = its number.")]
    public string FileFormat = "FILE_{0}";
    public string CorruptedWord = "[CORRUPTED]";
    public Color CorruptedColor = new Color(1f, 0.35f, 0.85f, 1f);
    public string LocationWord = "LOCATION:";

    [Header("Cores page")]
    [Tooltip("On = the totals only count levels that are in the Build Settings, so they grow by themselves as you build levels.")]
    public bool CountOnlyBuiltLevels = true;

    [Tooltip("SECTORS page: how much of the world's color goes in the dark background.")]
    [Range(0f, 0.3f)] public float WorldScreenTint = 0.07f;

    public World[] Worlds =
    {
        new World { Name = "FIRE",  ScenePrefix = "W1_L" },
        new World { Name = "EARTH", ScenePrefix = "W2_L" },
        new World { Name = "AIR",   ScenePrefix = "W3_L" },
        new World { Name = "WATER", ScenePrefix = "W4_L" }
    };

    [Header("Look")]
    public Color TextColor = new Color(0.35f, 0.95f, 1f, 1f);
    public Color ScreenColor = new Color(0.01f, 0.04f, 0.09f, 0.97f);
    public Color BezelColor = new Color(0.03f, 0.03f, 0.05f, 1f);

    // Optional: your own terminal font. Empty = keep the fonts set on the texts.
    public TMP_FontAsset Font;

    [Range(0f, 1f)] public float ScanlineStrength = 0.25f;

    [Header("Pages (filled by the builder)")]
    public GameObject Cabinet;
    public GameObject BootPage;
    public GameObject MainPage;
    public GameObject CoresPage;
    public GameObject ConfirmPage;
    public Image Bezel;
    public Image ScreenImage;
    public RawImage Scanlines;

    public GameObject ArchivePage;
    public GameObject ReaderPage;

    [Header("Archive parts (filled by the builder)")]
    public AtomGraphic BigAtom;
    public Button[] SlotButtons;          // 30 buttons, in note order
    public Button ArchiveButton;
    public Button ArchiveBackButton;
    public Button PreviousNoteButton;
    public Button ReaderBackButton;
    public Button NextNoteButton;

    // the page for Voice / Video / Image notes. Empty = every note opens the text reader.
    public ArchiveMediaWindow MediaWindow;

    public TMP_Text ArchiveTitleText;
    public TMP_Text PreviewText;
    [Tooltip("The line under it: the title of the file, or where it is hidden.")]
    public TMP_Text PreviewInfoText;
    [Tooltip("The bar of the files found out of 30, and the small mark at its end.")]
    public Image FilesBar;
    public RectTransform FilesBarMark;
    public TMP_Text NoteTitleText;
    public TMP_Text NoteBodyText;
    public CanvasGroup ToastGroup;
    public TMP_Text ToastText;

    [Header("Powers and options (filled by the builder)")]
    public GameObject PowersPage;
    public GameObject OptionsPage;
    public TMP_Text PowersText;

    // the page ISOTOPES (live ball + list)
    public PowersPanel PowersPanel;

    [Header("Controls page and totals (filled by GameObject > Elemento > UI > Menu Upgrade)")]
    public GameObject ControlsPage;
    public ControlsPanel ControlsPanel;
    public Button ControlsButton;
    public Button ControlsBackButton;

    [Tooltip("The Chips / Diamonds / Files counters: one on the PRESS START screen, one on the main page.")]
    public MenuTotals[] Totals;

    [Tooltip("The line about THIS level, under the counters of the main page.")]
    public LevelStrip LevelStrip;
    public SectorsPanel SectorsPanel;
    [Tooltip("The thin frame around the screen: it follows the color of the page.")]
    public Graphic[] SlateFrame;

    [Header("Transmutations page (filled by GameObject > Elemento > UI > Isotopes Page)")]
    public GameObject IsotopesPage;
    public IsotopesPanel IsotopesPanel;
    public Button IsotopesButton;
    [Tooltip("The old frame. Hidden while this page, the TRIALS page or a page of the slate is open: they have their own frame and button names.")]
    public GameObject[] HideOnIsotopes;

    [Header("Trials page (filled by GameObject > Elemento > UI > Trials Page)")]
    public GameObject TrialsPage;
    public TrialsPanel TrialsPanel;
    public Button TrialsButton;

    [Header("Powers and options buttons (filled by the builder)")]
    public Button PowersButton;
    public Button PowersBackButton;
    public Button OptionsButton;
    public Button OptionsBackButton;
    public Button MasterButton;
    public Button SfxButton;
    public Button MusicButton;
    public Button FullscreenButton;
    public Button TimerButton;
    public Button FlashButton;

    [Header("Texts (filled by the builder)")]
    public TMP_Text PressStartText;
    public TMP_Text HeaderText;
    public TMP_Text InfoText;
    public TMP_Text WorldTitleText;
    public TMP_Text TotalText;
    public TMP_Text LeftColumnText;
    public TMP_Text RightColumnText;
    public TMP_Text QuestionText;

    [Header("Buttons (filled by the builder)")]
    public Button ResumeButton;
    public Button CoresButton;
    public Button RestartButton;
    public Button HubButton;
    [Tooltip("RETURN TO MAIN MENU (PC) / RETURN TO SAVE FILES (web). Not made by the builder: a copy of HubButton, placed between HubButton and QuitButton.")]
    public Button TitleButton;
    public Button QuitButton;
    public Button PreviousWorldButton;
    public Button NextWorldButton;
    public Button BackButton;
    public Button YesButton;
    public Button NoButton;

    public bool IsPaused => _page != Page.Closed;

    private Color _ink = Color.white;
    private readonly List<Button> _onPage = new List<Button>();
    private readonly HashSet<Button> _linked = new HashSet<Button>();   // their arrows are set by LinkArrows
    private int _linkUntil;   // a page that just opened: its lines find their place in the next frames
    private Color _inkScreen = Color.black;

    // what a button says. Value and bar: only on the slate
    private struct Line
    {
        public string Name;
        public string Value;
        public float Bar;       // 0 to 1, under 0 = no bar
        public string OneText => string.IsNullOrEmpty(Value) ? Name : Name + "   " + Value;
    }

    private static CabinetMenu _instance;
    private readonly HashSet<Button> _dim = new HashSet<Button>();   // missing notes
    private int _note = 1;
    private float _toastLeft;

    private static bool _bootSeen;   // for FirstOpenOnly: remembered until the game is closed

    private readonly Dictionary<Button, Line> _labels = new Dictionary<Button, Line>();

    private Page _page = Page.Closed;
    private Page _pendingPage = Page.Closed;
    private bool _resuming;
    private GameObject _shownSelection;
    private System.Action _confirmedAction;
    private Button _confirmCaller;
    private string _notice;    // a warning in place of the subtitle, until the menu closes
    private string _place = "", _placePath = "";
    private int _world;
    private Texture2D _scanlineTexture;
    private CursorLockMode _previousLockMode;
    private bool _previousCursorVisible;

    // the ball's buttons switched off while the menu is open
    private InputActionReference[] _playerActions;
    private bool[] _actionWasOn;
    private bool _leaving;   // a scene load or quit is on its way: stop holding the time at 0

    private bool InLevel =>
        Context == MenuContext.Level || (Context == MenuContext.Auto && LevelManager.Instance != null);

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        _instance = this;
        FitInsideParentCanvas();

        Hook(ResumeButton, Close, null);   // Close plays its own sound
        Hook(ArchiveButton, () => Show(Page.Archive));
        Hook(ArchiveBackButton, () => Show(Page.Main, ArchiveButton), SfxType.MenuBack);
        Hook(PreviousNoteButton, () => ChangeNote(-1), null);
        Hook(ReaderBackButton, () => Show(Page.Archive, Slot(_note)), SfxType.MenuBack);
        Hook(NextNoteButton, () => ChangeNote(1), null);

        Hook(PowersButton, () => Show(Page.Powers));
        Hook(PowersBackButton, () => Show(Page.Main, PowersButton), SfxType.MenuBack);
        Hook(IsotopesButton, () => Show(Page.Isotopes));
        Hook(TrialsButton, () => Show(Page.Trials));
        Hook(ControlsButton, () => Show(Page.Controls));
        Hook(ControlsBackButton, () => Show(Page.Main, ControlsButton), SfxType.MenuBack);
        Hook(OptionsButton, () => Show(Page.Options));
        Hook(OptionsBackButton, CloseOptions, SfxType.MenuBack);

        // Enter / click moves one step up (volumes wrap from 10 back to 0)
        Hook(MasterButton, () => ChangeOption(MasterButton, 1, true));
        Hook(SfxButton, () => ChangeOption(SfxButton, 1, true));
        Hook(MusicButton, () => ChangeOption(MusicButton, 1, true));
        Hook(FullscreenButton, () => ChangeOption(FullscreenButton, 1, true));
        WebBuild.HideFullscreen(FullscreenButton);
        Hook(TimerButton, () => ChangeOption(TimerButton, 1, true));
        Hook(FlashButton, () => ChangeOption(FlashButton, 1, true));

        if (SlotButtons != null)
        {
            for (int i = 0; i < SlotButtons.Length; i++)
            {
                int number = i + 1;   // its own copy for the click below
                Hook(SlotButtons[i], () => OpenNote(number), null);   // OpenNote: confirm or deny
            }
        }
        Hook(CoresButton, () => Show(Page.Cores));
        Hook(RestartButton, AskRestart);
        Hook(HubButton, AskHub);
        Hook(TitleButton, AskTitle);
        Hook(QuitButton, AskQuit);
        WebBuild.HideQuit(QuitButton);
        Hook(PreviousWorldButton, () => ChangeWorld(-1), null);
        Hook(NextWorldButton, () => ChangeWorld(1), null);
        if (SectorsPanel != null && SectorsPanel.WorldButtons != null)
        {
            for (int i = 0; i < SectorsPanel.WorldButtons.Length; i++)
            {
                int world = i;   // its own copy for the click below
                SectorsPanel.WorldButtons[i].onClick.AddListener(() => GoToWorld(world));
            }
        }
        if (MediaWindow != null) MediaWindow.Changed = () => { if (_page == Page.Media) WriteSlate(LookOf(_page)); };
        Hook(BackButton, () => Show(Page.Main, CoresButton), SfxType.MenuBack);
        Hook(YesButton, () => _confirmedAction?.Invoke());
        Hook(NoButton, () => Show(Page.Main, _confirmCaller), SfxType.MenuBack);

        ApplyLook();
    }

    private void Start()
    {
        Time.timeScale = 1f;
        WebBuild.PauseWorldAudio(false);

        if (Cabinet != null)
            Cabinet.SetActive(false);

        if (ToastGroup != null)
            ToastGroup.alpha = 0f;

        if (MediaWindow != null)
            MediaWindow.gameObject.SetActive(false);

        // two pause menus would both answer to Escape
        if (FindFirstObjectByType<PauseMenu>() != null)
            Debug.LogWarning("CabinetMenu: an old PauseMenu is still in this scene. Remove it (and its PausePanel).", this);
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        WebBuild.PauseWorldAudio(false);

        // the actions are shared by every scene: never leave them switched off
        ReleasePlayer();

        if (_instance == this) _instance = null;

        if (_scanlineTexture != null)
            Destroy(_scanlineTexture);
    }

    // Unity saves a ROOT canvas with Scale 0 inside its prefab (the canvas drives it at Play).
    // When the menu sits INSIDE another canvas (LevelUI), nothing drives it any more: it stays at Scale 0
    // and the menu is invisible. So a nested menu is stretched over its parent at Scale 1.
    private void FitInsideParentCanvas()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null && canvas.isRootCanvas) return;
        if (!(transform is RectTransform rect)) return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    // sound = what a click plays (null = nothing: the action plays its own)
    private void Hook(Button button, UnityEngine.Events.UnityAction action, SfxType? sound = SfxType.MenuConfirm)
    {
        if (button == null) return;

        button.onClick.AddListener(action);
        if (sound.HasValue) button.onClick.AddListener(() => Sfx.Play(sound.Value));   // after the action: a new volume is heard at once

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        SetRow(button, OnSlate(button) ? Slate.NameOf(button) : label != null ? label.text : "");

        if (button.navigation.mode == Navigation.Mode.None) return;   // a button name of the slate: only the mouse uses it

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
        if (Bezel != null) Bezel.color = BezelColor;
        if (ScreenImage != null) ScreenImage.color = ScreenColor;

        if (Cabinet != null)
        {
            foreach (TMP_Text text in Cabinet.GetComponentsInChildren<TMP_Text>(true))
            {
                // the TRANSMUTATIONS and TRIALS pages have their own colours and fonts, like the shop
                if (IsotopesPage != null && text.transform.IsChildOf(IsotopesPage.transform)) continue;
                if (TrialsPage != null && text.transform.IsChildOf(TrialsPage.transform)) continue;
                if (OnSlate(text)) continue;

                text.color = TextColor;
                if (Font != null) text.font = Font;
            }

            // the selected button is a solid bar, the others are invisible
            foreach (Button button in Cabinet.GetComponentsInChildren<Button>(true))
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

        if (BigAtom != null && !OnSlate(BigAtom)) BigAtom.color = TextColor;
        if (MediaWindow != null && !OnSlate(MediaWindow)) MediaWindow.ApplyColors(TextColor, ScreenColor);

        if (ToastText != null && Slate == null)   // with a slate, the message has its look in the prefab
        {
            ToastText.color = TextColor;
            if (Font != null) ToastText.font = Font;
        }

        // scanlines: a tiny texture made by code (one dark line every 4 pixels), repeated over the screen
        if (Scanlines != null)
        {
            _scanlineTexture = new Texture2D(1, 4, TextureFormat.RGBA32, false);
            _scanlineTexture.filterMode = FilterMode.Point;
            _scanlineTexture.wrapMode = TextureWrapMode.Repeat;

            Color line = new Color(0f, 0f, 0f, ScanlineStrength);
            _scanlineTexture.SetPixels(new[] { line, line, Color.clear, Color.clear });
            _scanlineTexture.Apply();

            Scanlines.texture = _scanlineTexture;
            Scanlines.color = Color.white;
            Scanlines.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);
        }
    }

    // ------------------------------------------------------------------
    // INPUT (Time.timeScale is 0 while the menu is open, Update still runs)
    // ------------------------------------------------------------------
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        bool start = pad != null && pad.startButton.wasPressedThisFrame;
        bool back = escape || (pad != null && pad.buttonEast.wasPressedThisFrame);

        // another script (a card, an old PauseMenu...) may set the time back to 1: keep the game frozen
        if (_page != Page.Closed && !_resuming && !_leaving && Time.timeScale != 0f)
            Time.timeScale = 0f;

        switch (_page)
        {
            case Page.Closed:
                UpdateToast();
                if (escape || start) Open();
                return;

            case Page.Boot:
                Blink();
                if (back) Close();
                else if (ContinuePressed(keyboard, pad))
                {
                    _pendingPage = Page.Main;
                    Sfx.Play(SfxType.MenuConfirm);
                }
                return;

            case Page.Main:
                if (back || start) Close();
                break;

            case Page.Cores:
                if (start) Close();
                else if (back) GoBack(Page.Main, CoresButton);
                else if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) ||
                         (pad != null && pad.leftShoulder.wasPressedThisFrame)) ChangeWorld(-1);
                else if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                         (pad != null && pad.rightShoulder.wasPressedThisFrame)) ChangeWorld(1);
                else if (HorizontalPress(keyboard, pad) is int side && side != 0) ChangeWorld(side);
                break;

            case Page.Archive:
                if (start) Close();
                else if (back) GoBack(Page.Main, ArchiveButton);
                break;

            case Page.Reader:
                if (start) Close();
                else if (back) GoBack(Page.Archive, Slot(_note));
                else if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) ||
                         (pad != null && pad.leftShoulder.wasPressedThisFrame)) ChangeNote(-1);
                else if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                         (pad != null && pad.rightShoulder.wasPressedThisFrame)) ChangeNote(1);
                else if (HorizontalPress(keyboard, pad) is int turn && turn != 0) ChangeNote(turn);
                break;

            case Page.Media:
                // replay (A / Space) is read by the window itself
                if (start) Close();
                else if (back) GoBack(Page.Archive, Slot(_note));
                break;

            case Page.Powers:
                // a power card is open over this page: it reads the buttons itself (B / Esc closes only the card)
                if (PowersPanel != null && PowersPanel.IsReviewing) return;

                if (start) Close();
                else if (back) GoBack(Page.Main, PowersButton);
                break;

            case Page.Isotopes:
                // the arrows, A / Enter and the mouse are read by the panel itself
                if (start) Close();
                else if (back) GoBack(Page.Main, IsotopesButton);
                break;

            case Page.Trials:
                // the arrows, the wheel and the mouse are read by the panel itself
                if (start) Close();
                else if (back) GoBack(Page.Main, TrialsButton);
                break;

            case Page.Controls:
                if (start) Close();
                else if (back) GoBack(Page.Main, ControlsButton);
                break;

            case Page.Options:
                if (start) { PlayerPrefs.Save(); Close(); }
                else if (back)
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
                if (start) Close();
                else if (back) GoBack(Page.Main, _confirmCaller);
                break;
        }

        if (_page != Page.Closed)
        {
            if (Slate != null) WatchDevice(keyboard, pad);   // the button names follow the device in use
            RecoverSelection(keyboard, pad);
            RefreshButtonLabels();
        }
    }

    private void LateUpdate()
    {
        // The menu appears at the END of the frame, so the Enter / A press that left the
        // PRESS START screen cannot also click RESUME.
        if (_pendingPage != Page.Closed)
        {
            Page next = _pendingPage;
            _pendingPage = Page.Closed;
            if (_page != Page.Closed) Show(next);
        }

        // Same idea for the game: it restarts at the end of the frame
        if (_resuming)
        {
            _resuming = false;
            Time.timeScale = 1f;
            WebBuild.PauseWorldAudio(false);
            ReleasePlayer();
        }
    }

    private static bool ContinuePressed(Keyboard keyboard, Gamepad pad)
    {
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
            || keyboard.spaceKey.wasPressedThisFrame)) return true;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        return pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame);
    }

    // the actions of the ball are off while the menu is open: nobody else tells ButtonPrompt which device is used
    private static void WatchDevice(Keyboard keyboard, Gamepad pad)
    {
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) ButtonPrompt.SetDevice(false);

        if (pad != null && (pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame
            || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
            || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
            || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
            || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
            || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame
            || pad.leftStick.up.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame
            || pad.leftStick.left.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame)) ButtonPrompt.SetDevice(true);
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
                || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame
                || keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame
                || keyboard.aKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                || pad.leftStick.up.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame
                || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame
                || pad.leftStick.left.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame));

        if (moved) Select(DefaultButton(_page));
    }

    // terminal cursor: "> " in front of the selected line, written in the screen colour
    private void RefreshButtonLabels()
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        if (selected != _shownSelection || Time.frameCount <= _linkUntil) LinkArrows(selected);
        if (selected == _shownSelection) return;

        // the cursor went from one button to another (a page that just opened has no "from": silent)
        // this also covers the rows of the POWERS page
        if (_shownSelection != null && selected != null) Sfx.Play(SfxType.MenuMove);

        _shownSelection = selected;

        foreach (KeyValuePair<Button, Line> pair in _labels)
        {
            if (OnSlate(pair.Key))
            {
                if (SlotNumber(pair.Key.gameObject) > 0)
                {
                    Slate.WriteSquare(pair.Key, pair.Value.Name, !_dim.Contains(pair.Key), pair.Key.gameObject == selected);
                    continue;
                }

                Slate.WriteRow(pair.Key, pair.Value.Name, pair.Value.Value, pair.Value.Bar, pair.Key.gameObject == selected);
                continue;
            }

            TMP_Text label = pair.Key.GetComponentInChildren<TMP_Text>(true);
            if (label == null) continue;

            bool isSelected = pair.Key.gameObject == selected;
            Color dark = _inkScreen;
            dark.a = 1f;
            Color dimmed = _ink;
            dimmed.a = 0.35f;

            // the small note slots have no room for the "> " cursor
            bool slot = SlotNumber(pair.Key.gameObject) > 0;
            bool faint = !pair.Key.interactable || _dim.Contains(pair.Key);

            label.text = isSelected && !slot ? "> " + pair.Value.OneText : pair.Value.OneText;
            label.color = isSelected ? dark : (faint ? dimmed : _ink);
        }

        if (_page == Page.Archive) ShowPreview(SlotNumber(selected));
    }

    private void Blink()
    {
        if (PressStartText == null) return;

        // unscaled time: the normal clock is frozen
        PressStartText.enabled = !GameSettings.Flashes || BlinkSpeed <= 0f || Mathf.Repeat(Time.unscaledTime * BlinkSpeed, 1f) < 0.6f;
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE / PAGES
    // ------------------------------------------------------------------
    public void Open()
    {
        if (IsPaused || _resuming) return;
        if (LevelManager.Instance != null && LevelManager.Instance.IsFinished) return;
        if (AetherRewind.IsOpen) return;   // the rewind already holds the time: no menu until the player has chosen

        Time.timeScale = 0f;
        WebBuild.PauseWorldAudio(true);
        _leaving = false;
        FreezePlayer();

        _previousLockMode = Cursor.lockState;
        _previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (Cabinet != null) Cabinet.SetActive(true);
        _toastLeft = 0f;
        if (ToastGroup != null) ToastGroup.alpha = 0f;

        bool boot = PressStartScreen == BootScreen.EveryOpen
                    || (PressStartScreen == BootScreen.FirstOpenOnly && !_bootSeen);
        _bootSeen = true;

        Show(boot ? Page.Boot : Page.Main);
        Sfx.Play(SfxType.MenuOpen);
    }

    public void Close()
    {
        if (!IsPaused) return;

        Sfx.Play(SfxType.MenuClose);
        _page = Page.Closed;
        _pendingPage = Page.Closed;
        _resuming = true;
        _notice = null;

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (MediaWindow != null) MediaWindow.Close();  // stops the media, the music comes back
        if (PowersPanel != null) PowersPanel.Hide();   // stops the 3D preview camera
        if (IsotopesPanel != null) IsotopesPanel.Hide();
        if (TrialsPanel != null) TrialsPanel.Hide();
        if (Slate != null) Slate.Close();   // it lights up again the next time
        if (Cabinet != null) Cabinet.SetActive(false);

        Cursor.lockState = _previousLockMode;
        Cursor.visible = _previousCursorVisible;
    }

    // Esc / B: one page up, with its sound
    private void GoBack(Page page, Button select)
    {
        Show(page, select);
        Sfx.Play(SfxType.MenuBack);
    }

    private void Show(Page page, Button select = null)
    {
        // leaving the POWERS page: the 3D preview camera stops
        if (_page == Page.Powers && page != Page.Powers && PowersPanel != null) PowersPanel.Hide();

        // same for the cameras of the TRANSMUTATIONS page
        if (_page == Page.Isotopes && page != Page.Isotopes && IsotopesPanel != null) IsotopesPanel.Hide();
        if (_page == Page.Trials && page != Page.Trials && TrialsPanel != null) TrialsPanel.Hide();

        // leaving the media window: the media stops, the music comes back
        if (_page == Page.Media && page != Page.Media && MediaWindow != null) MediaWindow.Close();

        _page = page;
        // the SECTORS page changes it to the world's color. Behind a slate the screen is as dark as the cabinet: only the page is seen
        SlatePage look = LookOf(page);
        bool ownSlate = page == Page.Isotopes || page == Page.Trials || look != null;
        SetInk(TextColor, ownSlate ? BezelColor : ScreenColor);
        if (ScreenImage != null && ScreenImage.TryGetComponent(out Outline border)) border.enabled = !ownSlate;

        if (look != null) Slate.Open();
        else if (Slate != null) Slate.Close();
        if (look != null && page != Page.Cores) Slate.SetWorld(null);   // leaving SECTORS: the cyan comes back

        SetActive(BootPage, page == Page.Boot);
        SetActive(MainPage, page == Page.Main);
        SetActive(CoresPage, page == Page.Cores);
        SetActive(ConfirmPage, page == Page.Confirm);
        SetActive(ArchivePage, page == Page.Archive || (page == Page.Media && look == null));   // not on the slate: a popup over the archive
        SetActive(ReaderPage, page == Page.Reader);
        SetActive(PowersPage, page == Page.Powers);
        SetActive(OptionsPage, page == Page.Options);
        SetActive(ControlsPage, page == Page.Controls);
        SetActive(IsotopesPage, page == Page.Isotopes);
        SetActive(TrialsPage, page == Page.Trials);
        if (HideOnIsotopes != null)
            foreach (GameObject part in HideOnIsotopes) SetActive(part, !ownSlate);

        if (page == Page.Boot || page == Page.Main) FillTotals();
        if (page == Page.Main) FillMainPage();
        if (page == Page.Cores) FillCoresPage();
        if (page == Page.Archive) FillArchivePage();
        if (page == Page.Reader) FillReaderPage();
        if (page == Page.Powers) FillPowersPage();
        if (page == Page.Options) FillOptionsPage();
        if (page == Page.Controls && ControlsPanel != null)
            ControlsPanel.Show(FindFirstObjectByType<CC_ELEMENTO>(), InkOf(ControlsPanel));
        if (page == Page.Media) OpenMediaWindow();
        if (page == Page.Isotopes && IsotopesPanel != null)
            IsotopesPanel.Show(() => GoBack(Page.Main, IsotopesButton));
        if (page == Page.Trials && TrialsPanel != null)
            TrialsPanel.Show(() => GoBack(Page.Main, TrialsButton));
        if (look != null) WriteSlate(look);

        _shownSelection = null;
        _linkUntil = Time.frameCount + 3;
        Select(select != null ? select : DefaultButton(page));
        RefreshButtonLabels();
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }

    // ------------------------------------------------------------------
    // THE SLATE
    // ------------------------------------------------------------------
    private bool OnSlate(Component part) => Slate != null && Slate.Holds(part);

    // null = this page is not drawn on the slate
    private SlatePage LookOf(Page page)
    {
        if (Slate == null || SlatePages == null) return null;
        foreach (SlatePage look in SlatePages)
            if (look.Page == page) return look;
        return null;
    }

    // the title, the corners and the button names of the page
    private void WriteSlate(SlatePage look)
    {
        FindPlace();
        string title = look.Title, subtitle, path = _placePath;

        switch (look.Page)
        {
            case Page.Powers when PowersPanel != null:
                subtitle = string.Format(look.Subtitle, PowersPanel.Stabilized, PowersPanel.Powers.Length);
                break;

            case Page.Cores when HasWorlds:
                subtitle = string.Format(look.Subtitle, Worlds[_world].Label);
                path = Worlds[_world].Folder;
                break;

            case Page.Archive:
                int files = NoteLibrary.RecoveredCount();
                subtitle = files == NoteLibrary.NoteCount ? CompleteSubtitle : string.Format(look.Subtitle, files, NoteLibrary.NoteCount);
                break;

            case Page.Reader:
            case Page.Media:
                NoteLibrary.Note note = Notes != null ? Notes.Get(_note) : null;
                title = string.Format(look.Title, _note.ToString("00"));
                subtitle = string.Format(look.Subtitle, note != null ? note.Title : "");
                break;

            default:
                subtitle = string.Format(look.Subtitle, _place);
                break;
        }

        Slate.SetNotice(_notice);
        Slate.Write(CornerWord, string.Format(look.Path, path), title, subtitle);

        List<MenuSlate.Key> keys = new List<MenuSlate.Key>();
        if (!string.IsNullOrEmpty(look.SelectWord)) keys.Add(new MenuSlate.Key(Slate.SelectKey, look.SelectWord));
        if (look.Page == Page.Media)
        {
            if (MediaWindow != null && MediaWindow.CanReplay) keys.Add(new MenuSlate.Key(Slate.ReplayKey, look.ConfirmWord, MediaWindow.Replay));
        }
        else if (!string.IsNullOrEmpty(look.ConfirmWord)) keys.Add(new MenuSlate.Key(Slate.ChooseKey, look.ConfirmWord));
        if (!string.IsNullOrEmpty(look.ChangeWord)) keys.Add(new MenuSlate.Key(Slate.ChangeKey, look.ChangeWord));
        if (!string.IsNullOrEmpty(look.PreviousWord)) keys.Add(new MenuSlate.Key(Slate.PreviousKey, look.PreviousWord, () => Turn(-1)));
        if (!string.IsNullOrEmpty(look.NextWord)) keys.Add(new MenuSlate.Key(Slate.NextKey, look.NextWord, () => Turn(1)));
        if (!string.IsNullOrEmpty(look.BothWord)) keys.Add(new MenuSlate.Key(Slate.BothKey, look.BothWord, () => Turn(1)));
        if (!string.IsNullOrEmpty(look.BackWord)) keys.Add(new MenuSlate.Key(Slate.BackKey, look.BackWord, LeavePage));
        Slate.SetKeys(keys.ToArray());
    }

    // a click on the name of Q / LB or E / RB
    private void Turn(int step)
    {
        if (_page == Page.Cores) ChangeWorld(step);
        else if (_page == Page.Reader) ChangeNote(step);
    }

    // a click on the name of the Back button: the same as Esc / B
    private void LeavePage()
    {
        switch (_page)
        {
            case Page.Main: Close(); break;
            case Page.Powers: GoBack(Page.Main, PowersButton); break;
            case Page.Confirm: GoBack(Page.Main, _confirmCaller); break;
            case Page.Cores: GoBack(Page.Main, CoresButton); break;
            case Page.Archive: GoBack(Page.Main, ArchiveButton); break;
            case Page.Controls: GoBack(Page.Main, ControlsButton); break;
            case Page.Reader:
            case Page.Media: GoBack(Page.Archive, Slot(_note)); break;
            case Page.Options:
                CloseOptions();
                Sfx.Play(SfxType.MenuBack);
                break;
        }
    }

    // "HEATSINK 04" and "C:\HEATSINK\04", from the World asset this scene belongs to
    private void FindPlace()
    {
        _place = InLevel ? NoWorldName : HubName;
        _placePath = InLevel ? NoWorldPath : HubPath;
        if (!InLevel || Worlds == null) return;

        string scene = SceneManager.GetActiveScene().name;
        foreach (World world in Worlds)
        {
            WorldData data = world.Data;
            if (data == null || string.IsNullOrEmpty(data.ScenePrefix) || !scene.StartsWith(data.ScenePrefix)) continue;
            if (!int.TryParse(scene.Substring(data.ScenePrefix.Length), out int level)) continue;

            string number = level.ToString("00");
            _place = string.Format(PlaceFormat, string.IsNullOrEmpty(data.PlaceName) ? data.Title : data.PlaceName, number);
            _placePath = data.Folder + "\\" + number;
            return;
        }
    }

    // A warning (AutoPause: the gamepad is gone), written in place of the subtitle until the menu closes.
    // A page without the slate cannot show it: the menu goes back to the main page.
    public void ShowNotice(string notice)
    {
        if (!IsPaused || Slate == null) return;

        _notice = notice;
        if (LookOf(_page) == null) Show(Page.Main);
        else Slate.SetNotice(notice);
    }

    private Button DefaultButton(Page page)
    {
        switch (page)
        {
            case Page.Main: return ResumeButton;
            case Page.Cores: return BackButton;
            case Page.Confirm: return NoButton;   // the safe answer
            case Page.Archive: return Slot(1);
            case Page.Reader: return ReaderBackButton;
            case Page.Powers:
                return PowersPanel != null && PowersPanel.FirstRow != null ? PowersPanel.FirstRow : PowersBackButton;
            case Page.Options: return MasterButton;
            case Page.Controls: return ControlsBackButton;
            case Page.Isotopes: return null;   // the panel has its own cursor
            case Page.Trials: return null;     // same
            case Page.Media: return null;   // nothing selected: A / Space replays, it never clicks a slot behind
            default: return null;
        }
    }

    private static void Select(Button button)
    {
        if (EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
    }

    // ------------------------------------------------------------------
    // MAIN PAGE
    // ------------------------------------------------------------------
    private void FillMainPage()
    {
        bool level = InLevel;

        if (RestartButton != null) RestartButton.gameObject.SetActive(level);

        if (HubButton != null)
        {
            HubButton.gameObject.SetActive(level);

            bool online = !string.IsNullOrEmpty(HubSceneName) && Application.CanStreamedLevelBeLoaded(HubSceneName);
            HubButton.interactable = online;
            SetRow(HubButton, online ? "RETURN TO HUB" : "RETURN TO HUB [OFFLINE]");
        }

        // 11 lines fit: in a level on PC, QUIT and the title button share the last one (Quit In Levels)
        bool quitLine = QuitButton != null && !WebBuild.IsWeb && (!level || QuitInLevels || TitleButton == null);
        if (QuitButton != null) QuitButton.gameObject.SetActive(quitLine);

        if (TitleButton != null)
        {
            TitleButton.gameObject.SetActive(!level || !quitLine);

            bool online = !string.IsNullOrEmpty(TitleSceneName) && Application.CanStreamedLevelBeLoaded(TitleSceneName);
            string words = TitleWords;
            TitleButton.interactable = online;
            SetRow(TitleButton, online ? words : words + " [OFFLINE]");
        }

        string sceneName = SceneManager.GetActiveScene().name;

        if (HeaderText != null)
            HeaderText.text = "C:\\" + (level ? sceneName : "HUB") + ">";

        LevelManager manager = LevelManager.Instance;

        if (LevelStrip != null)
        {
            if (InfoText != null) InfoText.gameObject.SetActive(false);

            bool show = level && manager != null;
            LevelStrip.gameObject.SetActive(show);
            if (!show) return;

            string[] targets = manager.EnableStars
                ? new[] { FormatTime(manager.ThreeStarTime), FormatTime(manager.TwoStarTime), FormatTime(manager.OneStarTime) }
                : null;

            FindPlace();
            LevelStrip.Show(InkOf(LevelStrip), _place, LevelManager.GetSavedStars(sceneName), Diamond.CountCollected(sceneName),
                            FormatTime(manager.BestTime), targets);
            return;
        }

        if (InfoText == null) return;

        if (!level || manager == null)
        {
            // the counters are already on screen: no need to write them twice
            if (HasTotals)
            {
                InfoText.text = "";
                return;
            }

            CountCores(out int found, out int max);
            InfoText.text = "CHIPS " + found + " / " + max
                            + "   FILES " + NoteLibrary.RecoveredCount() + " / " + NoteLibrary.NoteCount;
            return;
        }

        string best = "BEST " + FormatTime(manager.BestTime);
        string diamonds = "   DIAMONDS " + Diamond.CountCollected(sceneName) + " / " + Diamond.PerLevel;

        InfoText.text = manager.EnableStars
            ? best + "   CHIPS " + StarText(LevelManager.GetSavedStars(sceneName)) + diamonds
              + "\nTARGETS  ***  " + FormatTime(manager.ThreeStarTime)
              + "   **-  " + FormatTime(manager.TwoStarTime)
              + "   *--  " + FormatTime(manager.OneStarTime)
            : best;
    }

    // ------------------------------------------------------------------
    // TOTALS (Chips, Diamonds and Files of the whole game)
    // ------------------------------------------------------------------
    private Color InkOf(Component part) => OnSlate(part) ? Slate.TextColor : TextColor;

    private bool HasTotals => Totals != null && Totals.Length > 0 && Totals[0] != null;

    private void FillTotals()
    {
        if (!HasTotals) return;

        CountCores(out int chips, out int chipsMax);

        int diamonds = 0;
        int diamondsMax = 0;

        if (Worlds != null)
        {
            foreach (World world in Worlds)
            {
                foreach (string scene in Levels(world))
                {
                    diamonds += Diamond.CountCollected(scene);
                    diamondsMax += Diamond.PerLevel;
                }
            }
        }

        // the hub has its own diamonds
        diamonds += Diamond.CountCollected(Diamond.HubScene);
        diamondsMax += Diamond.HubPlaced;

        int toSpend = ShopSave.Balance(SkinCatalog.CurrencyType.Diamonds);

        foreach (MenuTotals totals in Totals)
            if (totals != null) totals.Show(InkOf(totals), chips, chipsMax, diamonds, diamondsMax, toSpend);
    }

    // ------------------------------------------------------------------
    // ARCHIVE AND READER
    // ------------------------------------------------------------------
    private Button Slot(int number)
    {
        return SlotButtons != null && number >= 1 && number <= SlotButtons.Length ? SlotButtons[number - 1] : null;
    }

    // 1 to 30 for a slot button, 0 for anything else
    private int SlotNumber(GameObject go)
    {
        if (go == null || SlotButtons == null) return 0;

        for (int i = 0; i < SlotButtons.Length; i++)
            if (SlotButtons[i] != null && SlotButtons[i].gameObject == go) return i + 1;

        return 0;
    }

    private void FillArchivePage()
    {
        _dim.Clear();

        for (int number = 1; SlotButtons != null && number <= SlotButtons.Length; number++)
        {
            Button button = Slot(number);
            if (button == null) continue;

            bool found = NoteLibrary.IsRecovered(number);
            SetRow(button, found ? number.ToString("00") : "??");
            if (!found) _dim.Add(button);
        }

        int count = NoteLibrary.RecoveredCount();

        if (FilesBar != null)
        {
            RectTransform fill = FilesBar.rectTransform;
            float end = ((RectTransform)fill.parent).rect.width * count / NoteLibrary.NoteCount;
            fill.sizeDelta = new Vector2(end, fill.sizeDelta.y);
            if (FilesBarMark != null) FilesBarMark.anchoredPosition = new Vector2(end, FilesBarMark.anchoredPosition.y);
        }

        if (ArchiveTitleText != null)
            ArchiveTitleText.text = count == NoteLibrary.NoteCount
                ? "ARCHIVE : ATOM COMPLETE"
                : "ARCHIVE : " + count + " / " + NoteLibrary.NoteCount + " FILES";
    }

    // the line under the slots, and the highlighted piece of the atom
    private void ShowPreview(int number)
    {
        if (BigAtom != null) BigAtom.Refresh(number);
        if (PreviewText == null) return;
        if (PreviewInfoText != null)
        {
            WritePreview(number);
            return;
        }

        if (number == 0)
        {
            PreviewText.text = "";
            return;
        }

        NoteLibrary.Note note = Notes != null ? Notes.Get(number) : null;
        string file = "FILE_" + number.ToString("00");

        if (NoteLibrary.IsRecovered(number))
            PreviewText.text = file + NoteLibrary.Extension(note != null ? note.Type : NoteLibrary.MediaType.Text) + "\n"
                               + (note != null ? note.Title : "NO TEXT YET");
        else
            PreviewText.text = file + " [CORRUPTED]\n"
                               + (note != null ? "LOCATION: " + PlaceLabel(note.HiddenIn) : "LOCATION: ?");
    }

    // on the slate: 2 lines under the atom
    private void WritePreview(int number)
    {
        if (number == 0)
        {
            PreviewText.text = PreviewInfoText.text = "";
            return;
        }

        NoteLibrary.Note note = Notes != null ? Notes.Get(number) : null;
        string file = string.Format(FileFormat, number.ToString("00"));

        if (NoteLibrary.IsRecovered(number))
        {
            PreviewText.text = file + NoteLibrary.Extension(note != null ? note.Type : NoteLibrary.MediaType.Text);
            PreviewInfoText.text = note != null ? note.Title : "NO TEXT YET";
            return;
        }

        PreviewText.text = file + " <color=#" + ColorUtility.ToHtmlStringRGB(CorruptedColor) + ">" + CorruptedWord + "</color>";
        PreviewInfoText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Slate.TextColor * 0.65f) + ">" + LocationWord + "</color> "
                               + (note != null ? PlaceLabel(note.HiddenIn) : "?");
    }

    // the Worlds list is in the order of the enum, after Hub (Fire, Earth, Air, Water)
    private string PlaceLabel(NoteLibrary.Place place)
    {
        int index = (int)place - 1;
        WorldData data = Worlds != null && index >= 0 && index < Worlds.Length ? Worlds[index].Data : null;

        return data != null && !string.IsNullOrEmpty(data.PlaceName) ? data.PlaceName : place.ToString().ToUpperInvariant();
    }

    private void OpenNote(int number)
    {
        if (!NoteLibrary.IsRecovered(number))   // nothing to read yet
        {
            Sfx.Play(SfxType.MenuDeny);
            return;
        }

        Sfx.Play(SfxType.MenuConfirm);

        _note = number;
        NoteLibrary.Note note = Notes != null ? Notes.Get(number) : null;

        bool media = MediaWindow != null && note != null && note.Type != NoteLibrary.MediaType.Text;
        Show(media ? Page.Media : Page.Reader);
    }

    private void OpenMediaWindow()
    {
        NoteLibrary.Note note = Notes != null ? Notes.Get(_note) : null;
        MediaWindow.Open(_note, note, () => GoBack(Page.Archive, Slot(_note)));
    }

    // previous / next note among the recovered ones only
    private void ChangeNote(int step)
    {
        for (int i = 1; i <= NoteLibrary.NoteCount; i++)
        {
            int number = (_note - 1 + step * i + NoteLibrary.NoteCount * i) % NoteLibrary.NoteCount + 1;
            if (!NoteLibrary.IsRecovered(number)) continue;

            _note = number;
            Sfx.Play(SfxType.MenuMove);

            // a Voice / Video / Image note opens its window instead of the text page
            NoteLibrary.Note note = Notes != null ? Notes.Get(number) : null;
            if (MediaWindow != null && note != null && note.Type != NoteLibrary.MediaType.Text) Show(Page.Media);
            else
            {
                FillReaderPage();
                if (LookOf(_page) != null) WriteSlate(LookOf(_page));
            }
            return;
        }
    }

    private void FillReaderPage()
    {
        NoteLibrary.Note note = Notes != null ? Notes.Get(_note) : null;

        if (NoteTitleText != null)
            NoteTitleText.text = "FILE_" + _note.ToString("00") + ".LOG" + (note != null ? " : " + note.Title : "");

        if (NoteBodyText != null)
            NoteBodyText.text = note != null ? note.Body : "(no Note Library on the menu)";
    }

    // ------------------------------------------------------------------
    // POWERS
    // ------------------------------------------------------------------
    private void FillPowersPage()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();

        // live ball on the left, list on the right
        if (PowersPanel != null)
        {
            PowersPanel.gameObject.SetActive(true);
            PowersPanel.Show(player, Slate);
            return;
        }

        if (PowersText == null) return;

        StringBuilder text = new StringBuilder();

        InputActionReference dash = player != null ? player.DashAction : null;
        InputActionReference pound = player != null ? player.GroundPoundAction : null;
        InputActionReference jump = player != null ? player.JumpAction : null;
        InputActionReference flip = player != null ? player.GravityFlipAction : null;
        InputActionReference glide = player != null && player.GlideAction != null ? player.GlideAction : jump;

        // the base skill comes first: it is earned at the end of the tutorial, not from a boss
        bool electricity = player != null ? player.OwnsElectricity() : ElectricitySave.Has();
        if (electricity) text.Append("ELECTRICITY : WALL JUMP   [READY]\n").Append(Keys("WALL JUMP", jump)).Append("\n\n");
        else text.Append("ELECTRICITY : ???   [LOCKED]\n\n");

        AppendPower(text, player, PowerUpType.Fire, "FIRE", "DASH", Keys("DASH", dash));
        AppendPower(text, player, PowerUpType.Earth, "EARTH", "GROUND POUND", Keys("POUND", pound));
        AppendPower(text, player, PowerUpType.Air, "AIR", "DOUBLE JUMP + GLIDE",
                    Keys("JUMP", jump) + "\n" + Keys("GLIDE (HOLD)", glide));
        AppendPower(text, player, PowerUpType.Water, "WATER", "GRAVITY FLIP", Keys("FLIP", flip));

        PowersText.text = text.ToString();
    }

    private static void AppendPower(StringBuilder text, CC_ELEMENTO player, PowerUpType power,
                                    string element, string ability, string keys)
    {
        bool owned = player != null ? player.OwnsPower(power) : PowerSave.Has(power);
        bool gate = !owned && player != null && player.CurrentPower == power;

        if (owned) text.Append(element).Append(" : ").Append(ability).Append("   [READY]\n").Append(keys);
        else if (gate) text.Append(element).Append(" : ").Append(ability).Append("   [GATE, UNTIL LEVEL END]\n").Append(keys);
        else if (PowerSave.Has(power)) text.Append(element).Append(" : ").Append(ability).Append("   [BLOCKED IN THIS LEVEL]");
        else text.Append(element).Append(" : ???   [LOCKED]");

        text.Append("\n\n");
    }

    // the names come from your input actions, so they follow any binding you change
    private static string Keys(string label, InputActionReference reference)
    {
        return KeysText(label, reference);
    }

    // also used by the POWERS panel (its "Show Controls" option)
    public static string KeysText(string label, InputActionReference reference)
    {
        if (reference == null || reference.action == null) return label + " : -";

        List<string> keyboard = new List<string>();
        List<string> pad = new List<string>();

        foreach (InputBinding binding in reference.action.bindings)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path)) continue;

            List<string> list = null;
            if (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>")) list = keyboard;
            else if (path.StartsWith("<Gamepad>")) list = pad;
            if (list == null) continue;

            string name = InputControlPath.ToHumanReadableString(
                path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();

            if (!list.Contains(name)) list.Add(name);
        }

        return label + " : " + string.Join(" / ", keyboard) + "   |   PAD " + string.Join(" / ", pad);
    }

    // ------------------------------------------------------------------
    // OPTIONS
    // ------------------------------------------------------------------
    private void FillOptionsPage()
    {
        SetVolume(MasterButton, MasterWord, GameSettings.Master);
        SetVolume(SfxButton, SfxWord, GameSettings.SfxVolume);
        SetVolume(MusicButton, MusicWord, GameSettings.Music);
        SetFullscreenRow(Screen.fullScreen);
        SetRow(TimerButton, TimerWord, OnOff(GameSettings.ShowTimer));
        SetRow(FlashButton, FlashWord, OnOff(GameSettings.Flashes));

        _shownSelection = null;   // forces the texts to be rewritten
        RefreshButtonLabels();
    }

    private string OnOff(bool value) => value ? OnWord : OffWord;

    private void SetVolume(Button button, string label, int value)
    {
        SetRow(button, label, value.ToString(), (float)value / GameSettings.MaxVolume);
    }

    // GameSettings gives the name and the value in one text, 3 spaces between them
    private void SetFullscreenRow(bool full)
    {
        string label = GameSettings.FullscreenLabel(full);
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
            // Unity applies this at the end of the frame (and remembers it): show the value we asked for
            bool full = !Screen.fullScreen;
            GameSettings.SetFullscreen(full);
            FillOptionsPage();
            SetFullscreenRow(full);
            _shownSelection = null;
            RefreshButtonLabels();
            return;
        }
        else return;   // the BACK button

        FillOptionsPage();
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

    private static Button SelectedButton()
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        return selected != null ? selected.GetComponent<Button>() : null;
    }

    // ------------------------------------------------------------------
    // "FILE RECOVERED" MESSAGE
    // ------------------------------------------------------------------
    // Any script can call this. Nothing happens if the scene has no CabinetMenu.
    public static void Toast(string message)
    {
        if (_instance == null || _instance.ToastText == null) return;

        _instance.ToastText.text = message;
        _instance._toastLeft = _instance.ToastTime;
    }

    private void UpdateToast()
    {
        if (ToastGroup == null) return;

        _toastLeft = Mathf.Max(0f, _toastLeft - Time.unscaledDeltaTime);
        ToastGroup.alpha = Mathf.Clamp01(_toastLeft * 3f);   // fades out in the last third of a second
    }

    // ------------------------------------------------------------------
    // TESTING (right click the component title, or its three dots)
    // ------------------------------------------------------------------
    [ContextMenu("Testing/Recover ALL notes")]
    private void RecoverAllNotes()
    {
        for (int i = 1; i <= NoteLibrary.NoteCount; i++) NoteLibrary.Recover(i);
    }

    [ContextMenu("Testing/Forget ALL notes")]
    private void ForgetAllNotes()
    {
        for (int i = 1; i <= NoteLibrary.NoteCount; i++) NoteLibrary.Forget(i);
        SaveFile.Save();
    }

    // ------------------------------------------------------------------
    // CORES PAGE
    // ------------------------------------------------------------------
    private void ChangeWorld(int step)
    {
        if (HasWorlds) GoToWorld((_world + step + Worlds.Length) % Worlds.Length);
    }

    private bool HasWorlds => Worlds != null && Worlds.Length > 0;

    private void GoToWorld(int world)
    {
        if (!HasWorlds || world < 0 || world >= Worlds.Length || world == _world) return;

        _world = world;
        FillCoresPage();
        if (LookOf(_page) != null) WriteSlate(LookOf(_page));
        Sfx.Play(SfxType.MenuMove);
    }

    private void CountCores(out int found, out int max)
    {
        found = 0;
        max = 0;
        if (Worlds == null) return;

        foreach (World world in Worlds)
        {
            foreach (string scene in Levels(world))
            {
                found += LevelManager.GetSavedStars(scene);
                max += 3;
            }
        }
    }

    // the scenes of a world, in order. A level that is not in the Build Settings yet does not count.
    private List<string> Levels(World world)
    {
        List<string> scenes = new List<string>();

        for (int i = 1; i <= world.Count; i++)
        {
            string scene = world.Scene(i);
            if (!CountOnlyBuiltLevels || Application.CanStreamedLevelBeLoaded(scene)) scenes.Add(scene);
        }

        return scenes;
    }

    // The color of the whole screen: the menu's own, or the one of the world on the SECTORS page
    // The arrows only go to a button of this menu. Unity's own choice goes to any button of the scene:
    // the ones of the level-end card are invisible, but on, and the cursor left the menu.
    // Same rule as Unity: the closest button in that direction. Only for the selected button, when it changes.
    private void LinkArrows(GameObject selected)
    {
        if (selected == null || Cabinet == null || !selected.transform.IsChildOf(Cabinet.transform)) return;
        if (!selected.TryGetComponent(out Button button)) return;
        if (button.navigation.mode != Navigation.Mode.Automatic && !_linked.Contains(button)) return;   // it has its own links

        _linked.Add(button);
        Cabinet.GetComponentsInChildren(false, _onPage);
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = Closest(button, Vector2.up),
            selectOnDown = Closest(button, Vector2.down),
            selectOnLeft = Closest(button, Vector2.left),
            selectOnRight = Closest(button, Vector2.right)
        };
    }

    private Button Closest(Button from, Vector2 way)
    {
        RectTransform rect = (RectTransform)from.transform;
        Vector2 edge = rect.rect.center + Vector2.Scale(rect.rect.size * 0.5f, way);
        Vector3 start = rect.TransformPoint(edge);
        Vector3 direction = rect.TransformDirection(way);

        Button best = null;
        float bestScore = 0f;
        foreach (Button button in _onPage)
        {
            if (button == from || !button.IsInteractable() || button.navigation.mode == Navigation.Mode.None) continue;

            RectTransform other = (RectTransform)button.transform;
            Vector3 path = other.TransformPoint(other.rect.center) - start;
            float along = Vector3.Dot(direction, path);
            if (along <= 0f) continue;

            float score = along / path.sqrMagnitude;
            if (score <= bestScore) continue;
            bestScore = score;
            best = button;
        }
        return best;
    }

    private void SetInk(Color ink, Color screen)
    {
        _ink = ink;
        _inkScreen = screen;

        if (ScreenImage != null)
        {
            ScreenImage.color = screen;

            // texts that belong to no page (the footer)
            foreach (Transform child in ScreenImage.transform)
            {
                TMP_Text text = child.GetComponent<TMP_Text>();
                if (text != null) text.color = ink;
            }
        }

        if (SlateFrame != null)
        {
            foreach (Graphic graphic in SlateFrame)
            {
                if (graphic == null) continue;
                Color tint = ink;
                tint.a = graphic.color.a;
                graphic.color = tint;
            }
        }

        if (CoresPage == null || OnSlate(CoresPage.transform)) return;

        foreach (Button button in CoresPage.GetComponentsInChildren<Button>(true))
        {
            ColorBlock colors = button.colors;
            colors.selectedColor = ink;
            colors.pressedColor = ink;
            button.colors = colors;
        }
    }

    private void FillSectors(World world)
    {
        List<string> scenes = Levels(world);
        string[] best = new string[scenes.Count];

        for (int i = 0; i < best.Length; i++)
        {
            float time = SaveFile.GetFloat("BestTime_" + scenes[i], -1f);   // same key as LevelManager
            if (time >= 0f) best[i] = FormatTime(time);
        }

        Color ink = world.Data != null ? world.Data.Color : TextColor;
        ink.a = 1f;
        Slate.SetWorld(ink, WorldScreenTint);
        SectorsPanel.Show(Slate, ink, scenes.ToArray(), best, world.Data);

        // the small squares: is something already played there?
        Color[] colors = new Color[Worlds.Length];
        bool[] started = new bool[Worlds.Length];
        for (int i = 0; i < Worlds.Length; i++)
        {
            colors[i] = Worlds[i].Data != null ? Worlds[i].Data.Color : TextColor;
            foreach (string scene in Levels(Worlds[i])) started[i] |= SaveFile.GetFloat("BestTime_" + scene, -1f) >= 0f;
        }
        SectorsPanel.ShowWorlds(colors, started, _world);
    }

    private void FillCoresPage()
    {
        if (!HasWorlds) return;

        World world = Worlds[_world];

        if (SectorsPanel != null && OnSlate(SectorsPanel))
        {
            FillSectors(world);
            return;
        }

        StringBuilder left = new StringBuilder("<mspace=0.6em>");
        StringBuilder right = new StringBuilder("<mspace=0.6em>");
        int worldFound = 0;

        for (int i = 1; i <= world.Count; i++)
        {
            string scene = world.Scene(i);
            int stars = LevelManager.GetSavedStars(scene);
            float best = SaveFile.GetFloat("BestTime_" + scene, -1f);   // same key as LevelManager

            worldFound += stars;

            StringBuilder column = i <= 10 ? left : right;
            column.Append(i.ToString("00")).Append("  ").Append(StarText(stars))
                  .Append("  ").Append(FormatTime(best)).Append('\n');
        }

        CountCores(out int found, out int max);

        if (WorldTitleText != null)
            WorldTitleText.text = "WORLD " + (_world + 1) + " : " + world.Name + "   " + worldFound + " / " + world.Count * 3;

        if (TotalText != null) TotalText.text = "TOTAL CHIPS " + found + " / " + max;
        if (LeftColumnText != null) LeftColumnText.text = left.ToString();
        if (RightColumnText != null) RightColumnText.text = right.ToString();
    }

    private static string StarText(int stars)
    {
        stars = Mathf.Clamp(stars, 0, 3);
        return "[" + new string('*', stars) + new string('-', 3 - stars) + "]";
    }

    // same style as the HUD (cut to hundredths); -1 = never finished
    private static string FormatTime(float time)
    {
        if (time < 0f) return "-:--.--";

        int centis = (int)(time * 100f + 0.001f);
        return (centis / 6000) + ":" + (centis / 100 % 60).ToString("00") + "." + (centis % 100).ToString("00");
    }

    // ------------------------------------------------------------------
    // RESTART / HUB / QUIT
    // ------------------------------------------------------------------
    private void Ask(string question, Button caller, System.Action action)
    {
        _confirmCaller = caller;
        _confirmedAction = action;
        if (QuestionText != null) QuestionText.text = question;
        Show(Page.Confirm);
    }

    private void AskRestart()
    {
        if (ConfirmRestart) Ask("RESTART THE LEVEL?\nTHIS RUN WILL BE LOST.", RestartButton, Restart);
        else Restart();
    }

    private void AskHub()
    {
        Ask("RETURN TO HUB?\nTHIS RUN WILL BE LOST.", HubButton, () => Load(HubSceneName));
    }

    // PC: the title screen as at start (PRESS START). Web: straight to the save files (ERASE is there)
    private static string TitleWords => WebBuild.IsWeb ? "RETURN TO SAVE FILES" : "RETURN TO MAIN MENU";

    private void AskTitle()
    {
        string warning = InLevel ? "\nTHIS RUN WILL BE LOST." : "";
        Ask(TitleWords + "?" + warning, TitleButton, GoToTitle);
    }

    // the hub loads and opens on its title screen
    private void GoToTitle()
    {
        SaveFile.SaveNow();
        if (WebBuild.IsWeb) TitleScreen.RequestFiles();
        else TitleScreen.RequestTitle(false);
        Load(TitleSceneName);
    }

    private void AskQuit()
    {
        string warning = InLevel ? "\nTHIS RUN WILL BE LOST." : "";
        Ask("QUIT THE GAME?" + warning, QuitButton, Quit);
    }

    private void Restart()
    {
        Load(SceneManager.GetActiveScene().name);
    }

    private void Load(string sceneName)
    {
        _leaving = true;
        // the music fades out (0.15 s, the game stays paused), then the game unpauses and the scene loads
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(sceneName, true);
    }

    private void Quit()
    {
        _leaving = true;
        ReleasePlayer();
        Time.timeScale = 1f;
        SaveFile.SaveNow();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------
    // FREEZE THE BALL
    // ------------------------------------------------------------------
    // The ball's buttons are switched off while the menu is open (like the alert card and the power card do),
    // so nothing can move it even if the time is restarted by another script. Only the actions that were ON
    // are switched back on, so a card that switched one off keeps it off.
    private void FreezePlayer()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
        if (player == null) return;

        _playerActions = new[]
        {
            player.MoveAction, player.JumpAction, player.DashAction, player.GroundPoundAction,
            player.RunAction, player.GravityFlipAction, player.GlideAction
        };
        _actionWasOn = new bool[_playerActions.Length];

        for (int i = 0; i < _playerActions.Length; i++)
        {
            InputActionReference reference = _playerActions[i];
            if (reference == null || reference.action == null) continue;

            // two slots can share one action (glide = jump): switch it off once, remember it once
            if (!reference.action.enabled) continue;

            _actionWasOn[i] = true;
            reference.action.Disable();
        }
    }

    private void ReleasePlayer()
    {
        if (_playerActions == null) return;

        for (int i = 0; i < _playerActions.Length; i++)
        {
            InputActionReference reference = _playerActions[i];
            if (_actionWasOn[i] && reference != null && reference.action != null)
                reference.action.Enable();
        }

        _playerActions = null;
        _actionWasOn = null;
    }
}