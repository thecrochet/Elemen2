using System.Collections.Generic;
using System.Text;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The DOS-style level select. The whole screen is ONE TextMeshPro text.
// Put this on an object that stays ACTIVE (the Canvas), and give it the panel to show and hide.
//
// Controls: up/down (arrows, W/S, d-pad, left stick), Enter/Space/A = run, Esc/Backspace/B = back.
// While it is open the game is frozen (Time.timeScale = 0), so the ball ignores the buttons,
// and the pause menu (CabinetMenu) is switched off, so Esc only closes this screen.
public class LevelSelectTerminal : MonoBehaviour
{
    public static LevelSelectTerminal Instance { get; private set; }

    [Header("Links")]
    public GameObject Panel;
    public TMP_Text ScreenText;

    [Header("List")]
    [Range(3, 20)] public int VisibleRows = 8;
    [Min(10)] public int NameColumns = 30;

    // width of every character, so the columns line up like a real terminal
    [Range(0.4f, 1f)] public float CharacterSpacing = 0.6f;

    [Header("Feel")]
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.08f;
    [Min(0f)] public float CursorBlink = 0.4f;

    [Header("Testing")]
    // ignore the "finish the previous level first" rule
    public bool DebugUnlockAll = false;

    public bool IsOpen { get; private set; }

    // remembers the highlighted line of each world while the game runs
    private static readonly Dictionary<string, int> LastRow = new Dictionary<string, int>();

    private readonly StringBuilder _text = new StringBuilder(1024);
    private WorldData _world;
    private int _selected;
    private int _firstRow;
    private int _heldDirection;
    private float _nextRepeat;
    private int _openedFrame;
    private bool _closing;
    private bool _cursorOn;
    private string _message = "";
    private CabinetMenu _menu;       // the pause menu we switched off while open (null = none)

    private void Awake()
    {
        Instance = this;

        if (Panel != null)
            Panel.SetActive(false);

        if (ScreenText != null)
        {
            ScreenText.richText = true;
            ScreenText.parseCtrlCharacters = false;   // keeps "\" in C:\FIRE
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (IsOpen || _closing)
            Time.timeScale = 1f;
    }

    public void Open(WorldData world, CC_ELEMENTO player)
    {
        if (IsOpen || _closing || world == null || Panel == null || ScreenText == null) return;

        // stop the ball, so it does not keep rolling when the screen closes
        if (player != null && player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.BaseVelocity = Vector3.zero;

        _world = world;
        _selected = LastRow.TryGetValue(world.name, out int row) ? Mathf.Clamp(row, 0, world.LevelCount - 1) : NewestOpenLevel();
        _firstRow = 0;
        _heldDirection = 0;
        _message = "";
        _openedFrame = Time.frameCount;
        IsOpen = true;

        // the pause menu must not also react to Escape / Start
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null && _menu.enabled) _menu.enabled = false;
        else _menu = null;

        Time.timeScale = 0f;
        Panel.SetActive(true);
        Redraw();
        Sfx.Play(SfxType.MenuOpen);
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
        LastRow[_world.name] = _selected;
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
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == _openedFrame) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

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

        Move(keys, pad);

        bool cursorOn = CursorBlink <= 0f || (int)(Time.unscaledTime / CursorBlink) % 2 == 0;
        if (cursorOn != _cursorOn)
            Redraw();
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
        _selected = (_selected + direction + _world.LevelCount) % _world.LevelCount;
        _message = "";
        Redraw();
        Sfx.Play(SfxType.MenuMove);
    }

    // ------------------------------------------------------------------
    // RULES
    // ------------------------------------------------------------------
    // a level is finished once it has a saved best time (even with 0 stars)
    private bool IsFinished(int index)
    {
        return PlayerPrefs.HasKey("BestTime_" + _world.SceneName(index));
    }

    // one at a time: the first level is open, then each finished level opens the next
    private bool IsUnlocked(int index)
    {
        return DebugUnlockAll || index == 0 || IsFinished(index - 1);
    }

    private bool IsInstalled(int index)
    {
        return Application.CanStreamedLevelBeLoaded(_world.SceneName(index));
    }

    private int NewestOpenLevel()
    {
        int newest = 0;
        for (int i = 1; i < _world.LevelCount; i++)
        {
            if (PlayerPrefs.HasKey("BestTime_" + _world.SceneName(i - 1)))
                newest = i;
        }
        return newest;
    }

    private void Run()
    {
        if (!IsUnlocked(_selected))
            _message = "ACCESS DENIED. CLEAR THE PREVIOUS PROCESS.";
        else if (!IsInstalled(_selected))
            _message = "FILE NOT FOUND: " + _world.SceneName(_selected);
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
        Redraw();
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    private void Redraw()
    {
        _cursorOn = CursorBlink <= 0f || (int)(Time.unscaledTime / CursorBlink) % 2 == 0;

        // scroll only when the selection leaves the window
        int rows = Mathf.Min(VisibleRows, _world.LevelCount);
        if (_selected < _firstRow) _firstRow = _selected;
        if (_selected >= _firstRow + rows) _firstRow = _selected - rows + 1;

        string color = "#" + ColorUtility.ToHtmlStringRGB(_world.Color);

        _text.Clear();
        _text.Append("<mspace=").Append(CharacterSpacing.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("em>");
        _text.Append("<color=").Append(color).Append('>').Append(_world.AlertLine).Append('\n');
        // the title is twice as big, so its letters are spaced twice as wide (else they overlap)
        _text.Append("<size=200%><mspace=").Append((CharacterSpacing * 2f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
             .Append("em>").Append(_world.Title).Append("</mspace></size></color>\n");
        _text.Append(_world.Subtitle).Append('\n');
        _text.Append("----------------------------------------\n");
        _text.Append(_firstRow > 0 ? "  ... more above\n" : "\n");

        for (int i = _firstRow; i < _firstRow + rows; i++)
        {
            bool selected = i == _selected;
            string line = _world.Folder + "\\" + _world.DisplayName(i);

            if (selected && _cursorOn)
                line += "_";

            if (line.Length > NameColumns)
                line = line.Substring(0, NameColumns);

            string state;
            if (!IsUnlocked(i)) state = "[LOCKED]";
            else if (!IsInstalled(i)) state = "[NO FILE]";
            else state = "[CHIP:" + LevelManager.GetSavedStars(_world.SceneName(i)) + "]";

            string rowColor = selected ? color : (IsUnlocked(i) ? "#D8DCE6" : "#5C6272");

            _text.Append("<color=").Append(rowColor).Append('>');
            _text.Append(selected ? "> " : "  ");
            _text.Append(line.PadRight(NameColumns)).Append("  ").Append(state);
            _text.Append("</color>\n");
        }

        _text.Append(_firstRow + rows < _world.LevelCount ? "  ... more below\n" : "\n");
        _text.Append("----------------------------------------\n");
        _text.Append("<color=").Append(color).Append('>');
        _text.Append(_message.Length > 0 ? _message : _world.StatusLine);
        _text.Append("</color>\n");
        _text.Append("ENTER / A = EXECUTE    ESC / B = BACK");

        ScreenText.text = _text.ToString();
    }
}