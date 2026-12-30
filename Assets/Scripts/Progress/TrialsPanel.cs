using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The page TRIALS of the player menu: every trial of the TrialCatalog, in 2 columns. Nothing to buy or to choose here: it only shows.
//
// It reads the buttons itself, like the page ISOTOPES (nothing is selected in the EventSystem):
//   arrows / WASD / d-pad / stick = move, the list follows. The wheel of the mouse scrolls. Esc / B and Start = CabinetMenu.
//
// It has 12 cards, whatever the length of the list: they are written again when the list scrolls. Nothing is written while nothing changes.
//
// SETUP: GameObject > Elemento > UI > Trials Page builds it inside the menu. Run it again after a change of the builder: these values stay.
public class TrialsPanel : MonoBehaviour
{
    private const int Columns = 2;

    [Header("Words")]
    public string MenuWord = "PLAYER MENU";
    public string PathWord = "C:\\TRIALS";
    public string TitleWord = "TRIALS";
    [Tooltip("{0} = won, {1} = all.")]
    public string SubtitleFormat = "<color=#5FE3FF>//</color> {0} OF {1} COMPLETE";
    [Tooltip("{0} = done, {1} = the number to reach.")]
    public string ProgressFormat = "{0} / {1}";
    public string CompleteWord = "COMPLETE";

    [Header("Words: the buttons")]
    [Tooltip("{0} = the button, {1} = what it does.")]
    public string KeyFormat = "[{0}] {1}";
    public string SelectWord = "SELECT";
    public string BackWord = "BACK";
    public string SelectKey = "ARROWS";
    public string PadSelectKey = "STICK";
    public string BackKey = "ESC";
    public string PadBackKey = "B";

    [Header("Colours")]
    public Color GoldColor = new Color(1f, 0.85f, 0.4f, 1f);
    public Color GoldTextColor = new Color(1f, 0.93f, 0.65f, 1f);
    public Color GoldBack = new Color(0.12f, 0.09f, 0.02f, 0.95f);
    public Color LineColor = new Color(0.27f, 0.4f, 0.46f, 0.75f);
    public Color Back = new Color(0f, 0.03f, 0.05f, 0.85f);
    public Color EmptyBadgeColor = new Color(0.33f, 0.46f, 0.52f, 0.9f);
    public Color NameColor = Color.white;
    public Color TextColor = new Color(0.75f, 0.83f, 0.86f, 1f);
    public Color ProgressColor = new Color(0.56f, 0.89f, 1f, 1f);

    [Header("Motion")]
    [Tooltip("Seconds for the old screen to light up.")]
    [Min(0f)] public float BootTime = 0.35f;
    [Tooltip("A held direction repeats after this many seconds...")]
    [Min(0.05f)] public float HoldDelay = 0.35f;
    [Tooltip("...then every this many seconds.")]
    [Min(0.02f)] public float HoldRepeat = 0.1f;

    [Header("Parts (made by the builder)")]
    public TrialCatalog Catalog;
    public RectTransform Slate;
    public Image Screen;
    public CanvasGroup Content;
    public TrialRow[] Rows;
    [Tooltip("The thin bar on the right, only when the list is longer than the page.")]
    public RectTransform ScrollBack;
    public RectTransform ScrollHandle;
    public TMP_Text MenuText;
    public TMP_Text PathText;
    public TMP_Text TitleText;
    public TMP_Text SubtitleText;
    public TMP_Text SelectText;
    public TMP_Text BackText;

    private static readonly int FrameSizeId = Shader.PropertyToID("_FrameSize");
    private static readonly int MarkGapId = Shader.PropertyToID("_MarkGap");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");

    private Material _screenLook;
    private Action _back;
    private bool _open;
    private int _openedFrame;
    private float _time;
    private int _selected;
    private int _firstLine;
    private bool _shownPad;
    private Vector2Int _held;
    private float _nextRepeat;
    private Vector2 _mouse;

    // read once, when the page opens
    private Trials.Progress[] _progress = new Trials.Progress[0];
    private bool[] _won = new bool[0];

    private int LinesShown => Rows.Length / Columns;
    private int Lines => (Catalog.Count + Columns - 1) / Columns;

    // ------------------------------------------------------------------
    // OPEN / CLOSE (called by CabinetMenu)
    // ------------------------------------------------------------------
    public void Show(Action back)
    {
        _back = back;
        _open = true;
        _openedFrame = Time.frameCount;
        _time = 0f;
        _held = Vector2Int.zero;
        _nextRepeat = float.MaxValue;      // a direction already held waits for a new press
        _mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        _selected = 0;
        _firstLine = 0;

        FitScreen();
        ReadProgress();
        WriteFixedWords();
        WriteRows();
        WriteHints();
        AnimateScreen();
    }

    public void Hide()
    {
        _open = false;
    }

    private void OnDestroy()
    {
        if (_screenLook != null) Destroy(_screenLook);
    }

    private void ReadProgress()
    {
        // what is won since the last check counts now. Not in the tutorial: its card would be the first thing it shows
        if (Trials.Catalog != null && TrialCard.CanCheck) Trials.Check();

        int count = Catalog.Count;
        if (_progress.Length != count)
        {
            _progress = new Trials.Progress[count];
            _won = new bool[count];
        }

        Trials.Reading reading = new Trials.Reading(Catalog);
        for (int i = 0; i < count; i++)
        {
            _won[i] = Trials.IsWon(Catalog.Trials[i]);
            _progress[i] = reading.Of(Catalog.Trials[i]);
        }
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (the game is stopped: unscaled time)
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_open) return;

        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        AnimateScreen();
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteHints();

        if (Time.frameCount == _openedFrame) return;
        if (!ReadMouse()) ReadMove(Keyboard.current, Gamepad.current);
    }

    // true = a click: the page may be closed now
    private bool ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f) Scroll(wheel > 0f ? -1 : 1);

        Vector2 position = mouse.position.ReadValue();
        bool click = mouse.leftButton.wasPressedThisFrame;

        // a mouse that does not move leaves the choice to the arrows
        bool moved = (position - _mouse).sqrMagnitude > 1f;
        if (!moved && !click) return false;
        _mouse = position;

        for (int i = 0; i < Rows.Length; i++)
        {
            int index = _firstLine * Columns + i;
            if (index < Catalog.Count && index != _selected && Contains(Rows[i].Root, position)) Select(index);
        }

        if (!click) return false;
        if (Contains(BackText.rectTransform, position)) _back?.Invoke();
        return true;
    }

    private static bool Contains(RectTransform rect, Vector2 position)
    {
        // null camera: the menu's canvas is Screen Space Overlay
        return RectTransformUtility.RectangleContainsScreenPoint(rect, position, null);
    }

    private void ReadMove(Keyboard keys, Gamepad pad)
    {
        Vector2Int way = Vector2Int.zero;
        bool byPad = false;

        if (keys != null)
        {
            if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) way = Vector2Int.left;
            else if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) way = Vector2Int.right;
            else if (keys.upArrowKey.isPressed || keys.wKey.isPressed) way = Vector2Int.up;
            else if (keys.downArrowKey.isPressed || keys.sKey.isPressed) way = Vector2Int.down;
        }
        if (pad != null && way == Vector2Int.zero)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            bool flat = Mathf.Abs(stick.x) >= Mathf.Abs(stick.y);   // only one direction at a time
            if (pad.dpad.left.isPressed || (flat && stick.x < -0.5f)) way = Vector2Int.left;
            else if (pad.dpad.right.isPressed || (flat && stick.x > 0.5f)) way = Vector2Int.right;
            else if (pad.dpad.up.isPressed || (!flat && stick.y > 0.5f)) way = Vector2Int.up;
            else if (pad.dpad.down.isPressed || (!flat && stick.y < -0.5f)) way = Vector2Int.down;
            byPad = way != Vector2Int.zero;
        }

        if (way == Vector2Int.zero)
        {
            _held = way;
            _nextRepeat = 0f;
            return;
        }

        bool newPress = way != _held && _nextRepeat < float.MaxValue;
        if (!newPress && Time.unscaledTime < _nextRepeat) return;

        _held = way;
        _nextRepeat = Time.unscaledTime + (newPress ? HoldDelay : HoldRepeat);
        ButtonPrompt.SetDevice(byPad);

        int next = _selected;
        if (way.x != 0) next = way.x > 0 ? (_selected % Columns < Columns - 1 ? _selected + 1 : _selected) : (_selected % Columns > 0 ? _selected - 1 : _selected);
        else if (way.y > 0) next = _selected >= Columns ? _selected - Columns : _selected;
        else if (_selected / Columns < Lines - 1) next = Mathf.Min(_selected + Columns, Catalog.Count - 1);

        if (next < Catalog.Count && next != _selected) Select(next);
    }

    private void Select(int index)
    {
        _selected = index;
        Sfx.Play(SfxType.MenuMove);

        int line = index / Columns;
        int first = Mathf.Clamp(_firstLine, line - LinesShown + 1, line);
        if (first != _firstLine)
        {
            _firstLine = first;
            WriteRows();
        }
        else ShowCursor();
    }

    // the wheel: the list moves, the choice stays inside what is shown
    private void Scroll(int step)
    {
        int first = Mathf.Clamp(_firstLine + step, 0, Mathf.Max(0, Lines - LinesShown));
        if (first == _firstLine) return;

        _firstLine = first;
        int line = Mathf.Clamp(_selected / Columns, first, first + LinesShown - 1);
        _selected = Mathf.Min(line * Columns + _selected % Columns, Catalog.Count - 1);
        WriteRows();
    }

    // ------------------------------------------------------------------
    // WRITING (only when something changes, never every frame)
    // ------------------------------------------------------------------
    private void WriteRows()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            int index = _firstLine * Columns + i;
            bool used = index < Catalog.Count;
            if (Rows[i].gameObject.activeSelf != used) Rows[i].gameObject.SetActive(used);
            if (!used) continue;

            TrialCatalog.Trial trial = Catalog.Trials[index];
            Trials.Progress p = _progress[index];
            int value = Mathf.Min(p.Value, p.Target);
            string state = _won[index] ? CompleteWord : string.Format(ProgressFormat, value, p.Target);
            Rows[i].Write(trial.Name, Sentence(trial, p.Target), state, _won[index] ? 1f : (float)value / p.Target, _won[index], this);
        }

        bool longer = Lines > LinesShown;
        ScrollBack.gameObject.SetActive(longer);
        if (longer)
        {
            float height = ScrollBack.rect.height;
            float part = Mathf.Max(30f, height * LinesShown / Lines);
            ScrollHandle.sizeDelta = new Vector2(ScrollHandle.sizeDelta.x, part);
            ScrollHandle.anchoredPosition = new Vector2(0f, -(height - part) * _firstLine / (Lines - LinesShown));
        }
        ShowCursor();
    }

    // {0} = the number to reach, {1} = the name of the world, {2} = the name of its boss
    private static string Sentence(TrialCatalog.Trial trial, int target)
    {
        // a race trial has no World of its own: the world of its race
        WorldData world = trial.World != null ? trial.World : trial.Race != null ? trial.Race.World : null;

        return string.Format(trial.Text, target, world != null ? world.Title : "", world != null ? world.BossName : "");
    }

    private void ShowCursor()
    {
        for (int i = 0; i < Rows.Length; i++) Rows[i].Cursor.enabled = _firstLine * Columns + i == _selected;
    }

    private void WriteFixedWords()
    {
        int won = 0;
        foreach (bool one in _won) if (one) won++;

        MenuText.text = MenuWord;
        PathText.text = PathWord;
        TitleText.text = TitleWord;
        SubtitleText.text = string.Format(SubtitleFormat, won, Catalog.Count);

        // the two parts of the title are centred together
        const float gap = 24f;
        float left = TitleText.preferredWidth, right = SubtitleText.preferredWidth;
        float start = (Slate.rect.width - left - gap - right) * 0.5f;
        Place(TitleText.rectTransform, start, left);
        Place(SubtitleText.rectTransform, start + left + gap, right);
    }

    private static void Place(RectTransform rect, float x, float width)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(width + 4f, rect.sizeDelta.y);
    }

    private void WriteHints()
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        SelectText.text = string.Format(KeyFormat, _shownPad ? PadSelectKey : SelectKey, SelectWord);
        BackText.text = string.Format(KeyFormat, _shownPad ? PadBackKey : BackKey, BackWord);
    }

    // ------------------------------------------------------------------
    // THE OLD-SCREEN LOOK (the same as the page ISOTOPES)
    // ------------------------------------------------------------------
    private void AnimateScreen()
    {
        if (_screenLook == null)
        {
            // a private copy: the project's material is never changed
            _screenLook = new Material(Screen.material);
            _screenLook.SetVector(FrameSizeId, new Vector4(Slate.rect.width, Slate.rect.height, 0f, 0f));
            _screenLook.SetFloat(MarkGapId, 1000f);   // no + marks around the frame: far outside the picture
            Screen.material = _screenLook;
        }

        float boot = BootTime > 0f ? Mathf.Clamp01(_time / BootTime) : 1f;
        Rect rect = Screen.rectTransform.rect;
        _screenLook.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
        _screenLook.SetFloat(CardTimeId, _time);
        _screenLook.SetFloat(BootId, boot);

        float alpha = Mathf.Clamp01((boot - 0.4f) / 0.6f);
        if (Content.alpha != alpha) Content.alpha = alpha;
    }

    // the page is made for 16:9 and 16:10. Narrower: all of it gets smaller
    private void FitScreen()
    {
        Rect space = ((RectTransform)Slate.parent).rect;
        float size = Mathf.Min(1f, Mathf.Min(space.width / (Slate.rect.width + 20f), space.height / (Slate.rect.height + 20f)));
        Slate.localScale = new Vector3(size, size, 1f);
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // TESTING (Play mode, with the page open: right click the title of this component). They change the file being played
    // ------------------------------------------------------------------
    [ContextMenu("Testing/Win the selected trial")]
    private void TestWin()
    {
        if (!Application.isPlaying || !_open) { Debug.LogWarning("TrialsPanel: in Play mode, with the page open.", this); return; }
        Trials.TestWin(Catalog.Trials[_selected]);
        TestRedraw();
    }

    [ContextMenu("Testing/Forget all the trials of this file")]
    private void TestForget()
    {
        if (!Application.isPlaying) { Debug.LogWarning("TrialsPanel: in Play mode only.", this); return; }
        Trials.TestForgetAll();
        if (_open) TestRedraw();
    }

    private void TestRedraw()
    {
        for (int i = 0; i < Catalog.Count; i++) _won[i] = Trials.IsWon(Catalog.Trials[i]);
        WriteFixedWords();
        WriteRows();
    }
#endif
}
