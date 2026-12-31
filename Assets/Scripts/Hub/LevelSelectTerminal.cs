using System;
using System.Collections.Generic;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The dark slate of the menus (MenuSlate) for the screens of the hub: level list, race card, unlock card, arrival title.
// It paints on private copies: the materials of the project are never changed. The frame is as big as the parent of the Image.
public class HubSlateLook
{
    private static readonly int FrameSizeId = Shader.PropertyToID("_FrameSize");
    private static readonly int MarkGapId = Shader.PropertyToID("_MarkGap");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");
    private static readonly int LineColorId = Shader.PropertyToID("_LineColor");
    private static readonly int ScreenColorId = Shader.PropertyToID("_ScreenColor");
    private static readonly int ScreenAlphaId = Shader.PropertyToID("_ScreenAlpha");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    private Image _image;
    private Material _screen;
    private Material _title;
    private float _time;

    // opacity: how much it hides the hub. tint: how much of the color goes in the dark screen. glow: strength of the light around the title
    public void Paint(Image image, TMP_Text title, Color color, float opacity, float tint, float glow)
    {
        color.a = 1f;
        if (image != null)
        {
            if (_screen == null)
            {
                _image = image;
                _screen = new Material(image.material);
                _screen.SetFloat(MarkGapId, 1000f);   // no + marks around the frame: far outside the picture
                _screen.SetFloat(BootId, 1f);         // already lit: these screens open at once
                image.material = _screen;
            }
            _screen.SetColor(LineColorId, color);
            _screen.SetColor(ScreenColorId, Color.Lerp(Color.black, color, tint));
            _screen.SetFloat(ScreenAlphaId, opacity);
            Tick();
        }

        if (title == null || title.fontSharedMaterial == null) return;
        if (_title == null)
        {
            _title = new Material(title.fontSharedMaterial);
            title.fontSharedMaterial = _title;
        }
        color.a = glow;
        _title.SetColor(GlowColorId, color);
    }

    // each frame while it is on screen: its own clock (the game can be frozen) and the size of the window
    public void Tick()
    {
        if (_screen == null) return;

        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        Rect all = _image.rectTransform.rect;
        Rect frame = ((RectTransform)_image.transform.parent).rect;
        _screen.SetVector(RectSizeId, new Vector4(all.width, all.height, 0f, 0f));
        _screen.SetVector(FrameSizeId, new Vector4(frame.width, frame.height, 0f, 0f));
        _screen.SetFloat(CardTimeId, _time);
    }

    public void Destroy()
    {
        if (_screen != null) UnityEngine.Object.Destroy(_screen);
        if (_title != null) UnityEngine.Object.Destroy(_title);
    }

    // "[ENTER] EXECUTE" or "[A] EXECUTE". It makes a string: call it on a change, not every frame
    public static string KeyText(MenuSlate.KeyName key, string word)
    {
        return "[" + (ButtonPrompt.UsingGamepad ? key.Gamepad : key.Keyboard) + "] " + word;
    }

    // these screens read the keyboard and the gamepad themselves: they say which one is used
    public static void NoteDevice(Keyboard keys, Gamepad pad)
    {
        if (keys != null && keys.anyKey.wasPressedThisFrame) ButtonPrompt.SetDevice(false);
        else if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                 || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                 || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                 || Mathf.Abs(pad.leftStick.y.ReadValue()) > 0.5f)) ButtonPrompt.SetDevice(true);
    }
}

// The level select of a world, in the look of the menu slates and the color of the world: header top-left, the list in the middle with the selected level big and glowing,
// keys bottom-left, the world's totals bottom-right. Built by Elemento > UI > Build Level List (TerminalCanvas.prefab).
// Put this on an object that stays ACTIVE (the Canvas), and give it the panel to show and hide.
//
// Controls: up/down (arrows, W/S, d-pad, left stick), Enter/Space/A = run, Esc/Backspace/B = back,
// Q/E or LB/RB = change world, once 2 worlds are reached (HubTravel). The worlds and their order are HubArrival.Returns.
// Back while another reached world is on screen moves the ball to that world's portal: the key line says it before.
// A world that is not reached shows its title only, in grey: it can be neither entered nor travelled to.
// While it is open the game is frozen (Time.timeScale = 0), so the ball ignores the buttons,
// and the pause menu (CabinetMenu) is switched off, so Esc only closes this screen.
// Everything moves with unscaled time. Progress is read once when the screen opens (LevelProgress).
public class LevelSelectTerminal : MonoBehaviour
{
    public static LevelSelectTerminal Instance { get; private set; }

    [Header("Links")]
    public GameObject Panel;
    [Tooltip("The big selected row.")]
    public LevelRow Focus;
    [Tooltip("The small rows, reused while the list slides (Visible Rows + 2).")]
    public LevelRow[] Rows;

    [Header("Header and footer (filled by the builder)")]
    public Image PanelImage;
    [Tooltip("The dark screen, its frame, corners and faint grid (the slate of the menus).")]
    public Image Slate;
    [Tooltip("All the texts and rows. Made for 1920 x 1080: it gets smaller on a narrower screen, so nothing leaves the frame.")]
    public RectTransform Content;
    [Tooltip("The folder of the world, in the right corner.")]
    public TMP_Text PathText;
    [Tooltip("The dark band behind the list (soft edges come from its RectMask2D parent).")]
    public Graphic Band;
    public TMP_Text AlertText;
    public TMP_Text TitleText;
    public TMP_Text SubtitleText;
    public TMP_Text StatusText;
    public TMP_Text KeysText;
    public TMP_Text MoreAbove;
    public TMP_Text MoreBelow;
    public TMP_Text ChipsTotal;
    public TMP_Text DiamondsTotal;
    public TMP_Text AtomsTotal;
    [Tooltip("The bright part of each bar: its right edge moves with the total.")]
    public RectTransform ChipsBar;
    public RectTransform DiamondsBar;
    public RectTransform AtomsBar;
    public ProgressIconGraphic AtomsIcon;
    [Tooltip("Brackets, lines, icons and bars: they take the world's color and keep their own transparency.")]
    public Graphic[] Tinted;

    [Header("Change world (filled by the builder)")]
    [Tooltip("Everything a world shows only once it is reached: rows, column labels, totals.")]
    public GameObject ReachedOnly;
    [Tooltip("The rows: they slide sideways when the world changes.")]
    public RectTransform ListArea;
    public CanvasGroup ListGroup;
    [Tooltip("Full screen image: the new world's color washes over the screen.")]
    public Graphic Wash;
    [Tooltip("The marks and their key hint. Hidden while only one world is reached.")]
    public GameObject WorldBar;
    [Tooltip("One mark per world, in the order of HubArrival.Returns.")]
    public SectorMarks[] WorldMarks;
    public TMP_Text PreviousHint;
    public TMP_Text NextHint;
    [Tooltip("The world title shown when the ball arrives from another world (outside the panel).")]
    public CanvasGroup ArrivalGroup;
    public TMP_Text ArrivalText;
    [Tooltip("The thin frame around the arrival title: it takes the width of the word.")]
    public Image ArrivalSlate;

    [Header("List")]
    [Tooltip("Small rows shown at once. An even number is rounded up to the next odd one, so the selection stays in the middle.")]
    [Range(3, 15)] public int VisibleRows = 9;
    [Tooltip("Distance between two small rows.")]
    [Min(10f)] public float RowPitch = 48f;
    [Tooltip("Room taken by the selected row.")]
    [Min(10f)] public float FocusPitch = 92f;
    [Tooltip("Height of the selected row on the screen (0 = middle of the canvas).")]
    public float ListCenterY = -50f;
    [Tooltip("Text size of a small row.")]
    [Min(8f)] public float NormalSize = 34f;
    [Tooltip("Largest text size of the selected row (long names shrink to fit the frame).")]
    [Min(8f)] public float FocusSize = 52f;

    [Header("Look")]
    public Color NormalColor = new Color(0.92f, 0.93f, 0.95f, 1f);
    [Tooltip("Locked rows: readable, but clearly dimmer than the open ones.")]
    public Color LockedColor = new Color(0.55f, 0.57f, 0.64f, 1f);
    [Tooltip("The second half of the status line (after the ':').")]
    public Color StatusValueColor = Color.white;
    [Tooltip("How dark the panel over the hub is (0 = invisible, 1 = solid). Near 1: the hub is only a faint ghost behind.")]
    [Range(0f, 1f)] public float PanelAlpha = 0.94f;
    [Tooltip("Extra dark band behind the list and its columns (soft left and right edges), so nothing bright sits behind the text.")]
    [Range(0f, 1f)] public float BandAlpha = 0.85f;
    [Tooltip("Brightness lost per row of distance from the selection.")]
    [Range(0f, 0.5f)] public float FadePerRow = 0.14f;
    [Tooltip("Brightness of the farthest rows (never lower).")]
    [Range(0f, 1f)] public float MinAlpha = 0.45f;
    [Tooltip("Selected row text: 0 = the world color, 1 = white.")]
    [Range(0f, 1f)] public float FocusWhiten = 1f;
    [Tooltip("The titles are near white. This is the strength of the light around them, in the world color.")]
    [Range(0f, 1f)] public float TitleGlowAlpha = 0.75f;
    public Color TitleColor = Color.white;
    [Tooltip("How much of the world color goes in the dark screen.")]
    [Range(0f, 0.3f)] public float ScreenTint = 0.03f;
    [Tooltip("Soft halo behind the selected row. The project is in Linear color space: small values already show a lot.")]
    [Range(0f, 1f)] public float HaloAlpha = 0.015f;
    [Tooltip("Fill inside the box of the selected row.")]
    [Range(0f, 1f)] public float FrameFillAlpha = 0.06f;

    [Header("Feel")]
    [Tooltip("Time for the list to slide one row (unscaled seconds).")]
    [Min(0f)] public float SlideTime = 0.12f;
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.08f;
    [Tooltip("Blink speed of the '>' (0 = always on).")]
    [Min(0f)] public float CursorBlink = 0.4f;

    [Header("Change world")]
    [Tooltip("Time of the slide and of the color wash (unscaled seconds). A new press during it counts at once.")]
    [Min(0f)] public float ChangeTime = 0.2f;
    [Tooltip("How far the list slides in from (canvas units).")]
    [Min(0f)] public float ChangeSlide = 260f;
    [Tooltip("Strength of the color wash at its start. None when Flashes is OFF in the Options.")]
    [Range(0f, 1f)] public float WashAlpha = 0.16f;
    [Tooltip("Size of the mark of the world on screen (the others are 1).")]
    [Min(1f)] public float MarkOnScreenScale = 1.5f;
    [Tooltip("Brightness of the reached worlds that are not on screen.")]
    [Range(0f, 1f)] public float MarkOtherAlpha = 0.55f;

    [Header("A world that is not reached")]
    public Color UnreachedColor = new Color(0.5f, 0.52f, 0.57f, 1f);
    public string UnreachedStatus = "SECTOR NOT DISCOVERED";
    [Tooltip("The small line above the title.")]
    public string UnreachedAlert = "SYSTEM ALERT // ???";
    [Tooltip("The line under the title. Empty = nothing.")]
    public string UnreachedSubtitle = "";
    [Tooltip("In the right corner, in place of the folder.")]
    public string UnreachedPath = "C:\\???";

    [Header("Words")]
    [Tooltip("{0} = the world's color, {1} = the subtitle.")]
    public string SubtitleFormat = "<color=#{0}>//</color> {1}";

    [Header("Key line (the names follow the device in use)")]
    public MenuSlate.KeyName ExecuteKey = new MenuSlate.KeyName { Keyboard = "ENTER", Gamepad = "A" };
    public MenuSlate.KeyName BackKey = new MenuSlate.KeyName { Keyboard = "ESC", Gamepad = "B" };
    public MenuSlate.KeyName PreviousKey = new MenuSlate.KeyName { Keyboard = "Q", Gamepad = "LB" };
    public MenuSlate.KeyName NextKey = new MenuSlate.KeyName { Keyboard = "E", Gamepad = "RB" };
    public string ExecuteWord = "EXECUTE";
    [Tooltip("Only shown once 2 worlds are reached.")]
    public string ChangeWord = "CHANGE SECTOR";
    public string BackWord = "BACK";
    [Tooltip("{title} = the world you would travel to.")]
    public string TravelWord = "TRAVEL TO {title}";
    [Tooltip("Between two key names.")]
    public string KeyGap = "     ";

    [Header("Arrival title")]
    [Tooltip("Seconds the world title stays on arrival, fades included.")]
    [Min(0f)] public float ArrivalTime = 1.1f;
    [Min(0.01f)] public float ArrivalFade = 0.2f;
    [Tooltip("Room between the word and its frame, left and right.")]
    [Min(0f)] public float ArrivalPadding = 60f;
    [Tooltip("How dark it is inside the frame.")]
    [Range(0f, 1f)] public float ArrivalOpacity = 0.6f;

    [Header("Testing")]
    [Tooltip("Ignore the 'finish the previous level first' rule.")]
    public bool DebugUnlockAll = false;
    [Tooltip("Draw the list as if nothing was ever played. Your save (PlayerPrefs) is not touched.")]
    public bool PreviewFreshSave = false;

    public bool IsOpen { get; private set; }

    // remembers the highlighted line of each world while the game runs
    private static readonly Dictionary<string, int> LastRow = new Dictionary<string, int>();
    private static readonly Vector2 MadeFor = new Vector2(1920f, 1080f);

    private WorldData _world;
    private WorldData _home;         // the world of the portal the ball stands at
    private bool _reached;           // the world on screen is reached
    private HubArrival _arrival;
    private bool[] _reachedWorlds = new bool[0];   // same order as HubArrival.Returns, read once when the list opens
    private int _worldIndex = -1;    // in Returns. -1 = a world without a point (the secret door): it stays alone
    private bool _canChange;         // at least 2 worlds are reached
    private bool _canLand;           // there is a floor at the point of the world on screen

    private bool _changing;
    private float _changeStart;
    private float _changeFrom;       // where the list slides in from

    private WorldData _travelTo;     // Back was pressed on another world: the trip starts once the time runs again
    private float _arrivalShown = -1f;   // seconds since the arrival title is up (-1 = off)
    private Action _showArrival;     // made once, no garbage per trip

    private LevelProgress.Level[] _levels = new LevelProgress.Level[0];
    private string[] _names = new string[0];
    private string[] _times = new string[0];
    private string _status = "";
    private bool _showingMessage;

    private int _selected;
    private float _shown;          // the selection as the list draws it (slides toward _selected)
    private float _slideFrom;
    private float _slideStart;
    private bool _sliding;

    private int _heldDirection;
    private float _nextRepeat;
    private int _openedFrame;
    private bool _closing;
    private bool _cursorOn;
    private CabinetMenu _menu;       // the pause menu we switched off while open (null = none)

    private readonly HubSlateLook _look = new HubSlateLook();
    private readonly HubSlateLook _arrivalLook = new HubSlateLook();
    private bool _shownPad;          // the key names on screen are the ones of a gamepad

    private int Count => _world != null ? _world.LevelCount : 0;

    private void Awake()
    {
        Instance = this;

        if (Panel != null)
            Panel.SetActive(false);
        if (ArrivalGroup != null)
            ArrivalGroup.gameObject.SetActive(false);
        _showArrival = ShowArrival;

        if (Focus == null || Rows == null || Rows.Length == 0 || Slate == null)
            Debug.LogWarning("LevelSelectTerminal: the rows or the slate are missing. Run Elemento > UI > Build Level List.", this);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (IsOpen || _closing)
            Time.timeScale = 1f;

        _look.Destroy();
        _arrivalLook.Destroy();
    }

    // made for 16:9, 16:10 and 3:2. Another shape: the texts and the rows get smaller together, the frame follows the screen
    private void Fit()
    {
        if (Content == null) return;

        Rect space = ((RectTransform)transform).rect;
        float size = Mathf.Min(1f, Mathf.Min(space.width / MadeFor.x, space.height / MadeFor.y));
        if (size > 0f && Content.localScale.x != size) Content.localScale = new Vector3(size, size, 1f);
    }

    public void Open(WorldData world, CC_ELEMENTO player)
    {
        if (IsOpen || _closing || world == null || Panel == null || Focus == null || Rows == null) return;

        // stop the ball, so it does not keep rolling when the screen closes
        if (player != null && player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.BaseVelocity = Vector3.zero;

        HideArrival();
        _home = world;
        ReadReached();
        ShowWorld(world);
        EndChange();
        _openedFrame = Time.frameCount;
        IsOpen = true;

        // the pause menu must not also react to Escape / Start
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null && _menu.enabled) _menu.enabled = false;
        else _menu = null;

        Time.timeScale = 0f;
        Panel.SetActive(true);
        Fit();
        DrawScreen();
        Layout();
        Sfx.Play(SfxType.MenuOpen);
    }

    // ------------------------------------------------------------------
    // CHANGE WORLD
    // ------------------------------------------------------------------
    // reads once which worlds are reached
    private void ReadReached()
    {
        _arrival = HubArrival.Instance;
        _worldIndex = _arrival != null ? _arrival.IndexOf(_home) : -1;
        _canChange = false;
        if (_worldIndex < 0) return;

        HubArrival.Return[] worlds = _arrival.Returns;
        if (_reachedWorlds.Length != worlds.Length) _reachedWorlds = new bool[worlds.Length];

        int count = 0;
        for (int i = 0; i < worlds.Length; i++)
        {
            // the ball stands at the portal of this one: it is reached whatever the save says
            _reachedWorlds[i] = i == _worldIndex || (!PreviewFreshSave && worlds[i] != null && HubTravel.IsReached(worlds[i].World));
            if (_reachedWorlds[i]) count++;
        }
        _canChange = count >= 2;
    }

    // this world becomes the one on screen (its row too). DrawScreen and Layout come after.
    private void ShowWorld(WorldData world)
    {
        _world = world;
        _reached = _worldIndex < 0 || _reachedWorlds[_worldIndex];
        _selected = 0;
        _canLand = _reached && _arrival != null && _arrival.CanLand(world);

        if (_reached)
        {
            ReadWorld();
            _selected = LastRow.TryGetValue(world.name, out int row) ? Mathf.Clamp(row, 0, Count - 1) : NewestOpenLevel();
        }

        _shown = _selected;
        _sliding = false;
        _heldDirection = 0;
    }

    private void ChangeWorld(int step)
    {
        if (!_canChange) return;

        // the next entry that has a world and a point (it wraps around)
        HubArrival.Return[] worlds = _arrival.Returns;
        int next = _worldIndex;
        do next = (next + step + worlds.Length) % worlds.Length;
        while (next != _worldIndex && (worlds[next] == null || worlds[next].World == null || worlds[next].Point == null));
        if (next == _worldIndex) return;

        if (_reached) LastRow[_world.name] = _selected;
        _worldIndex = next;
        ShowWorld(worlds[next].World);
        DrawScreen();
        Layout();

        // everything is already the new world: only the picture still moves, so the next press counts at once
        _changing = ChangeTime > 0f;
        _changeStart = Time.unscaledTime;
        _changeFrom = ChangeSlide * step;
        if (_changing) DrawChange(0f);
        else EndChange();
        Sfx.Play(SfxType.MenuMove);
    }

    // t: 0 = the change starts, 1 = done
    private void DrawChange(float t)
    {
        float left = (1f - t) * (1f - t);
        if (ListArea != null) ListArea.anchoredPosition = new Vector2(_changeFrom * left, 0f);
        if (ListGroup != null) ListGroup.alpha = t;

        if (Wash == null) return;
        Color wash = AccentColor();
        wash.a = WashAlpha * left;
        Wash.color = wash;
        bool on = t < 1f && WashAlpha > 0f && GameSettings.Flashes;
        if (Wash.enabled != on) Wash.enabled = on;
    }

    private void EndChange()
    {
        _changing = false;
        DrawChange(1f);
    }

    // hollow and grey = not reached, bigger = on screen
    private void DrawMarks()
    {
        if (WorldBar != null) WorldBar.SetActive(_canChange);
        if (!_canChange || WorldMarks == null) return;

        HubArrival.Return[] worlds = _arrival.Returns;
        for (int i = 0; i < WorldMarks.Length; i++)
        {
            SectorMarks mark = WorldMarks[i];
            if (mark == null) continue;

            bool used = i < worlds.Length && worlds[i] != null && worlds[i].World != null;
            mark.gameObject.SetActive(used);
            if (!used) continue;

            bool here = i == _worldIndex;
            Color color = _reachedWorlds[i] ? worlds[i].World.Color : UnreachedColor;
            color.a = here || !_reachedWorlds[i] ? 1f : MarkOtherAlpha;
            mark.Set(_reachedWorlds[i] ? 1 : 0, color);
            mark.rectTransform.localScale = Vector3.one * (here ? MarkOnScreenScale : 1f);
        }
    }

    // "[ENTER] EXECUTE     [Q] [E] CHANGE SECTOR     [ESC] BACK": rewritten only when the screen or the device changes
    private void WriteKeys()
    {
        _shownPad = ButtonPrompt.UsingGamepad;

        string keys = HubSlateLook.KeyText(BackKey, BackTravels ? TravelWord.Replace("{title}", _world.Title) : BackWord);
        if (_canChange)
        {
            string previous = HubSlateLook.KeyText(PreviousKey, ""), next = HubSlateLook.KeyText(NextKey, "");
            keys = previous + next + ChangeWord + KeyGap + keys;
            Write(PreviousHint, previous.TrimEnd(), AccentColor());
            Write(NextHint, next.TrimEnd(), AccentColor());
        }
        if (_reached) keys = HubSlateLook.KeyText(ExecuteKey, ExecuteWord) + KeyGap + keys;
        Write(KeysText, keys, NormalColor);
    }

    // Back would move the ball
    private bool BackTravels => _reached && _world != _home && _canLand;

    // ------------------------------------------------------------------
    // ARRIVAL TITLE (HubArrival calls it when the ball comes back together)
    // ------------------------------------------------------------------
    private void ShowArrival()
    {
        if (ArrivalGroup == null || ArrivalText == null || ArrivalTime <= 0f || _world == null) return;

        Write(ArrivalText, _world.Title, TitleColor);
        ArrivalGroup.alpha = 0f;
        ArrivalGroup.gameObject.SetActive(true);
        if (ArrivalSlate != null)
        {
            ArrivalText.ForceMeshUpdate();   // its size is only known once it is written
            RectTransform frame = (RectTransform)ArrivalSlate.transform.parent;
            frame.sizeDelta = new Vector2(ArrivalText.textBounds.size.x + ArrivalPadding * 2f, frame.sizeDelta.y);
        }
        _arrivalLook.Paint(ArrivalSlate, ArrivalText, _world.Color, ArrivalOpacity, ScreenTint, TitleGlowAlpha);
        _arrivalShown = 0f;
    }

    private void UpdateArrival()
    {
        _arrivalShown += Time.deltaTime;
        if (_arrivalShown >= ArrivalTime)
        {
            HideArrival();
            return;
        }

        float edge = Mathf.Min(_arrivalShown, ArrivalTime - _arrivalShown);
        ArrivalGroup.alpha = Mathf.SmoothStep(0f, 1f, edge / ArrivalFade);
        _arrivalLook.Tick();
    }

    private void HideArrival()
    {
        _arrivalShown = -1f;
        if (ArrivalGroup != null && ArrivalGroup.gameObject.activeSelf) ArrivalGroup.gameObject.SetActive(false);
    }

    // same as Open, with a chosen line highlighted (used when you come back from a level)
    public void OpenAt(WorldData world, CC_ELEMENTO player, int row)
    {
        if (world != null)
            LastRow[world.name] = row;

        Open(world, player);
    }

    public void Close()
    {
        if (!IsOpen) return;

        Sfx.Play(SfxType.MenuClose);
        if (_reached) LastRow[_world.name] = _selected;
        _travelTo = BackTravels ? _world : null;
        IsOpen = false;
        _closing = true;   // time restarts at the end of the frame, so the same press is not also a jump
        Panel.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!_closing) return;

        _closing = false;
        Time.timeScale = 1f;

        // back on next frame: the Esc that closed this screen is already used
        if (_menu != null) _menu.enabled = true;
        _menu = null;

        // the list is closed and the time runs: now the ball can leave
        WorldData to = _travelTo;
        _travelTo = null;
        if (to != null && _arrival != null) _arrival.Travel(to, _showArrival);
    }

    private void Update()
    {
        if (_arrivalShown >= 0f) UpdateArrival();
        if (!IsOpen) return;

        Fit();
        _look.Tick();
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteKeys();

        if (_changing)
        {
            float change = ChangeTime > 0f ? (Time.unscaledTime - _changeStart) / ChangeTime : 1f;
            if (change >= 1f) EndChange();
            else DrawChange(change);
        }

        if (_sliding)
        {
            float t = SlideTime > 0f ? (Time.unscaledTime - _slideStart) / SlideTime : 1f;
            if (t >= 1f)
            {
                _sliding = false;
                _shown = _selected;
            }
            else
            {
                _shown = Mathf.Lerp(_slideFrom, _selected, Mathf.SmoothStep(0f, 1f, t));
            }
            Layout();
        }

        bool cursorOn = CursorBlink <= 0f || (int)(Time.unscaledTime / CursorBlink) % 2 == 0;
        if (cursorOn != _cursorOn)
        {
            _cursorOn = cursorOn;
            if (Focus.Caret != null) Focus.Caret.enabled = cursorOn;
        }

        if (Time.frameCount == _openedFrame) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        HubSlateLook.NoteDevice(keys, pad);

        bool back = (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame))
                    || (pad != null && pad.buttonEast.wasPressedThisFrame);
        if (back)
        {
            Close();
            return;
        }

        bool run = (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
                   || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (run)
        {
            Run();
            return;
        }

        bool previous = (keys != null && keys.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool next = (keys != null && keys.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if (previous != next)
        {
            ChangeWorld(next ? 1 : -1);
            return;
        }

        if (_reached) Move(keys, pad);
    }

    private void Move(Keyboard keys, Gamepad pad)
    {
        int direction = 0;

        if (keys != null)
        {
            if (keys.upArrowKey.isPressed || keys.wKey.isPressed) direction = -1;
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed) direction = 1;
        }

        if (pad != null)
        {
            float stick = pad.leftStick.ReadValue().y;
            if (pad.dpad.up.isPressed || stick > 0.5f) direction = -1;
            if (pad.dpad.down.isPressed || stick < -0.5f) direction = 1;
        }

        if (direction == 0)
        {
            _heldDirection = 0;
            return;
        }

        // first press moves at once, holding repeats after a short wait
        bool newPress = direction != _heldDirection;
        if (!newPress && Time.unscaledTime < _nextRepeat) return;

        _heldDirection = direction;
        _nextRepeat = Time.unscaledTime + (newPress ? HoldDelay : HoldRepeat);
        Select((_selected + direction + Count) % Count);
        Sfx.Play(SfxType.MenuMove);
    }

    // one row away = the list slides; a wrap from the last level to the first jumps
    private void Select(int index)
    {
        bool slide = Mathf.Abs(index - _selected) == 1 && SlideTime > 0f;
        _slideFrom = _shown;
        _slideStart = Time.unscaledTime;
        _sliding = slide;
        _selected = index;
        if (!slide) _shown = index;

        if (_showingMessage) ShowStatus(_status);
        Layout();
    }

    // ------------------------------------------------------------------
    // RULES (same as before; the finished flags are read once when the list opens)
    // ------------------------------------------------------------------
    // a level is finished once it has a saved best time (even with 0 stars)
    private bool IsFinished(int index)
    {
        return index >= 0 && index < _levels.Length && _levels[index].Finished;
    }

    // one at a time: the first level is open, then each finished level opens the next
    private bool IsUnlocked(int index)
    {
        return DebugUnlockAll || index == 0 || IsFinished(index - 1);
    }

    private bool IsInstalled(int index)
    {
        return index >= 0 && index < _levels.Length && _levels[index].Installed;
    }

    private int NewestOpenLevel()
    {
        int newest = 0;
        for (int i = 1; i < Count; i++)
        {
            if (IsFinished(i - 1))
                newest = i;
        }
        return newest;
    }

    private void Run()
    {
        if (!_reached)
        {
            Sfx.Play(SfxType.MenuDeny);
            return;
        }

        if (!IsUnlocked(_selected))
            ShowMessage("ACCESS DENIED. CLEAR THE PREVIOUS PROCESS.");
        else if (!IsInstalled(_selected))
            ShowMessage("FILE NOT FOUND: " + _world.SceneName(_selected));
        else
        {
            LastRow[_world.name] = _selected;
            IsOpen = false;
            Sfx.Play(SfxType.MenuConfirm);
            // the music fades out (0.15 s), then the game unpauses and the level loads
            Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(_world.SceneName(_selected), true);
            return;
        }

        Sfx.Play(SfxType.MenuDeny);
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    // reads the save once and builds every string of the screen (only when the list opens or changes world)
    private void ReadWorld()
    {
        int count = Count;
        if (_levels.Length < count)
        {
            _levels = new LevelProgress.Level[count];
            _names = new string[count];
            _times = new string[count];
        }

        LevelProgress.Totals totals = LevelProgress.ReadWorld(_world, _levels, PreviewFreshSave);

        for (int i = 0; i < count; i++)
        {
            _names[i] = _world.Folder + "\\" + _world.DisplayName(i);
            _times[i] = LevelProgress.FormatTime(_levels[i].BestTime);
        }

        WriteTotal(ChipsTotal, ChipsBar, totals.Chips, totals.ChipsMax);
        WriteTotal(DiamondsTotal, DiamondsBar, totals.Diamonds, totals.DiamondsMax);
        WriteTotal(AtomsTotal, AtomsBar, totals.Atoms, totals.AtomsMax);
        if (AtomsIcon != null) AtomsIcon.Set(totals.AtomsMax > 0 && totals.Atoms == totals.AtomsMax, Color.white);   // the atoms stay white in the whole game
    }

    private Color AccentColor()
    {
        Color color = _reached ? _world.Color : UnreachedColor;
        color.a = 1f;
        return color;
    }

    private void DrawScreen()
    {
        Color accent = AccentColor();

        if (Tinted != null)
        {
            foreach (Graphic graphic in Tinted)
            {
                if (graphic == null) continue;
                Color tint = accent;
                tint.a = graphic.color.a;
                graphic.color = tint;
            }
        }

        if (Band != null)
        {
            Color band = Band.color;
            band.a = BandAlpha;
            Band.color = band;
        }

        _look.Paint(Slate, TitleText, accent, PanelAlpha, ScreenTint, TitleGlowAlpha);

        Write(AlertText, _reached ? _world.AlertLine : UnreachedAlert, accent);
        Write(PathText, _reached ? _world.Folder : UnreachedPath, accent);
        Write(TitleText, _world.Title, _reached ? TitleColor : accent);
        string subtitle = _reached ? _world.Subtitle : UnreachedSubtitle;
        Write(SubtitleText, string.IsNullOrEmpty(subtitle) ? "" : string.Format(SubtitleFormat, ColorUtility.ToHtmlStringRGB(accent), subtitle),
              _reached ? NormalColor : accent);
        if (ReachedOnly != null) ReachedOnly.SetActive(_reached);
        DrawMarks();

        // "PROCESS STATUS: CRITICAL": the label in the world color, the value in white
        string line = (_reached ? _world.StatusLine : UnreachedStatus) ?? "";
        int colon = line.IndexOf(':');
        string value = "<color=#" + ColorUtility.ToHtmlStringRGB(StatusValueColor) + ">";
        _status = colon >= 0 && colon < line.Length - 1
            ? line.Substring(0, colon + 1) + value + line.Substring(colon + 1) + "</color>"
            : line;
        if (StatusText != null) StatusText.color = accent;
        ShowStatus(_status);

        WriteKeys();

        // sizes from the Inspector
        Focus.Expanded = true;
        Focus.NameSize = FocusSize;
        Focus.SetAccent(accent);
        Focus.SetGlow(HaloAlpha, FrameFillAlpha);
        Focus.Unbind();

        foreach (LevelRow row in Rows)
        {
            if (row == null) continue;
            row.Expanded = false;
            row.NameSize = NormalSize;
            row.Unbind();
        }

        _cursorOn = true;
        if (Focus.Caret != null) Focus.Caret.enabled = true;
    }

    private void ShowMessage(string message)
    {
        _showingMessage = true;
        if (StatusText != null) StatusText.text = message;
    }

    private void ShowStatus(string status)
    {
        _showingMessage = false;
        if (StatusText != null) StatusText.text = status;
    }

    // places every row for the current slide position (on open, on a move, and each frame of a slide)
    private void Layout()
    {
        int count = Count;
        if (count == 0 || !_reached) return;

        int half = VisibleRows / 2;
        float view = ViewCenter(_shown, half);
        float extra = (FocusPitch - RowPitch) * 0.5f;
        Color accent = AccentColor();
        int first = Mathf.FloorToInt(view) - half;   // the pool covers one more row below, for the slide

        for (int k = 0; k < Rows.Length; k++)
        {
            LevelRow row = Rows[k];
            if (row == null) continue;

            int level = first + k;
            if (level < 0 || level >= count)
            {
                row.Place(ListCenterY, 0f);
                continue;
            }

            if (row.BoundLevel != level) Bind(row, level, accent);

            float distance = level - _shown;
            float y = ListCenterY - (level - view) * RowPitch - extra * Mathf.Clamp(distance, -1f, 1f);
            float away = Mathf.Abs(distance);

            float fade = Mathf.Clamp(1f - FadePerRow * (away - 1f), MinAlpha, 1f);
            float window = Mathf.Clamp01(half + 1f - Mathf.Abs(level - view));   // fades out past the last visible row
            float underFocus = Mathf.Clamp01((away - 0.25f) * 2f);               // hidden under the big row
            row.Place(y, fade * window * underFocus);
        }

        // the big row sits on the selected level at once; the small rows slide under it
        if (Focus.BoundLevel != _selected) Bind(Focus, _selected, accent);
        float target = ViewCenter(_selected, half);
        float pop = _sliding ? Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((Time.unscaledTime - _slideStart) / SlideTime)) : 1f;
        Focus.Place(ListCenterY - (_selected - target) * RowPitch, pop);

        int top = Mathf.RoundToInt(target) - half;
        int shown = half * 2 + 1;
        bool scrolls = count > shown;
        if (MoreAbove != null) MoreAbove.enabled = scrolls && top > 0;
        if (MoreBelow != null) MoreBelow.enabled = scrolls && top + shown < count;
    }

    // the level drawn in the middle: follows the selection, but stops at both ends so the list never shows empty rows
    private float ViewCenter(float selection, int half)
    {
        int count = Count;
        if (count <= half * 2 + 1) return (count - 1) * 0.5f;
        return Mathf.Clamp(selection, half, count - 1 - half);
    }

    private void Bind(LevelRow row, int level, Color accent)
    {
        bool unlocked = IsUnlocked(level);
        Color ink = row.Expanded ? Color.Lerp(accent, Color.white, FocusWhiten) : NormalColor;
        row.Bind(level, _names[level], _times[level], _levels[level], unlocked, level == Count - 1, ink, accent, LockedColor);
    }

    private static void WriteTotal(TMP_Text text, RectTransform bar, int count, int max)
    {
        if (text != null) text.text = count + "<alpha=#80> / " + max;
        if (bar != null) bar.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01(count / (float)max) : 0f, 1f);
    }

    private static void Write(TMP_Text text, string words, Color color)
    {
        if (text == null) return;
        text.text = words;
        text.color = color;
    }
}
