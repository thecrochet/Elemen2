using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The dark slate of the menus, the same as TRIALS and the periodic table: the frame, "TITLE // subtitle", the 2 corners, the names of
// the buttons ("[ESC] BACK", clickable) and the 2 lab lines. The pages of a menu are placed inside it, and the menu says what to write.
//
//   Open() / Close()      -> show it (it lights up like an old screen only when it was closed)
//   Write(), SetKeys()    -> the words. SetAccent() = another colour (red to erase, amber to copy), null = the normal one
//   SetWorld()            -> the page wears the colour of a world (SECTORS): frame, title glow, corners, lines, small texts. null = cyan again
//   SetPass()             -> the camera flies through it: it grows, its texts and its dark screen thin out
//   SetNotice()           -> a warning in place of the subtitle ("CONTROLLER DISCONNECTED"), null = the subtitle again
//   WriteRow()            -> a line of a page: name, value, bar. Used by MainMenu, CabinetMenu and the option lines made at Play
//   WriteSquare()         -> a square of the ARCHIVE
//
// Nothing is written while nothing changes. Built by Elemento > UI > Title Menu Slates and Pause Menu Slate.
public class MenuSlate : MonoBehaviour
{
    [Serializable]
    public class KeyName
    {
        public string Keyboard = "ESC";
        public string Gamepad = "B";
    }

    public struct Key
    {
        public KeyName Name;
        public string Word;
        public Action Click;     // null = only a hint

        public Key(KeyName name, string word, Action click = null)
        {
            Name = name;
            Word = word;
            Click = click;
        }
    }

    [Header("Words")]
    [Tooltip("{0} = the colour of the 2 lines, {1} = the subtitle.")]
    public string SubtitleFormat = "<color=#{0}>//</color> {1}";
    [Tooltip("{0} = the button, {1} = what it does.")]
    public string KeyFormat = "[{0}] {1}";
    public KeyName SelectKey = new KeyName { Keyboard = "ARROWS", Gamepad = "STICK" };
    public KeyName ChooseKey = new KeyName { Keyboard = "ENTER", Gamepad = "A" };
    public KeyName ChangeKey = new KeyName { Keyboard = "LEFT / RIGHT", Gamepad = "STICK" };
    public KeyName BackKey = new KeyName { Keyboard = "ESC", Gamepad = "B" };
    public KeyName PreviousKey = new KeyName { Keyboard = "Q", Gamepad = "LB" };
    public KeyName NextKey = new KeyName { Keyboard = "E", Gamepad = "RB" };
    [Tooltip("Two buttons with one word. The brackets in the middle are written here: Q] [E gives [Q] [E].")]
    public KeyName BothKey = new KeyName { Keyboard = "Q] [E", Gamepad = "LB] [RB" };
    public KeyName ReplayKey = new KeyName { Keyboard = "SPACE", Gamepad = "A" };

    [Header("Colours")]
    public Color SlashColor = new Color(0.373f, 0.89f, 1f, 1f);
    public Color TextColor = new Color(0.561f, 0.89f, 1f, 1f);
    public Color RowBack = new Color(0f, 0.03f, 0.05f, 0.85f);
    public Color RowLine = new Color(0.27f, 0.4f, 0.46f, 0.75f);
    public Color SelectedRowBack = new Color(0.36f, 0.09f, 0.32f, 1f);
    public Color SelectedRowLine = new Color(1f, 0.42f, 0.9f, 1f);
    [Tooltip("A warning written in place of the subtitle.")]
    public Color NoticeColor = new Color(1f, 0.76f, 0.2f, 1f);
    [Tooltip("With an accent (red, amber): how much of it fills the selected row.")]
    [Range(0f, 1f)] public float AccentFill = 0.3f;
    [Tooltip("With an accent: how much of it the dark screen takes.")]
    [Range(0f, 0.3f)] public float AccentScreen = 0.035f;

    [Header("Squares (ARCHIVE)")]
    public Color FoundBack = new Color(0.075f, 0.455f, 0.655f, 1f);
    public Color FoundLine = Color.white;
    public Color FoundText = Color.white;
    public Color MissingBack = new Color(0.006f, 0.02f, 0.035f, 1f);
    public Color MissingLine = new Color(0.07f, 0.24f, 0.36f, 1f);
    public Color MissingText = new Color(0.13f, 0.45f, 0.6f, 1f);

    [Header("The hub behind it")]
    [Tooltip("How much the dark screen hides what is behind it. 0.996 = nothing is seen (the normal slate). The title menu lets the faint hub through.")]
    [Range(0f, 1f)] public float ScreenOpacity = 0.996f;

    [Header("Motion")]
    [Tooltip("Seconds for the old screen to light up.")]
    [Min(0f)] public float BootTime = 0.35f;
    [Tooltip("Room between the title and the subtitle.")]
    [Min(0f)] public float TitleGap = 24f;
    [Tooltip("A subtitle that is too long gets smaller, down to this size.")]
    [Min(10f)] public float SmallestSubtitle = 24f;
    [Tooltip("Room kept free on each side of the title.")]
    [Min(0f)] public float TitleMargin = 45f;

    [Header("Parts (made by the builder)")]
    public CanvasGroup Group;
    public Image Screen;
    public CanvasGroup Content;
    public TMP_Text LeftText;
    public TMP_Text PathText;
    public TMP_Text TitleText;
    public TMP_Text SubtitleText;
    public Button[] KeyButtons;
    public TMP_Text[] KeyTexts;
    [Tooltip("The corners, the line under the title and the lab lines: they take the colour of the world on SECTORS.")]
    public Graphic[] Tinted;

    private static readonly int FrameSizeId = Shader.PropertyToID("_FrameSize");
    private static readonly int MarkGapId = Shader.PropertyToID("_MarkGap");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");
    private static readonly int LineColorId = Shader.PropertyToID("_LineColor");
    private static readonly int ScreenColorId = Shader.PropertyToID("_ScreenColor");
    private static readonly int ScreenAlphaId = Shader.PropertyToID("_ScreenAlpha");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    // the parts of a row, found once by their name
    private class Row
    {
        public Image Back, Frame, Bar, Fill;
        public TMP_Text Cursor, Name, Value;
    }

    private readonly Dictionary<Button, Row> _rows = new Dictionary<Button, Row>();
    private Key[] _keys = new Key[0];
    private Material _look;
    private Material _titleLook;
    private Color _lineColor, _screenColor, _glowColor, _subtitleColor;
    private Color? _accent;
    private Color? _world;
    private Color[] _tintedColors;   // their normal colours
    private float _subtitleSize;
    private string _subtitle = "";
    private string _notice;
    private float _time;
    private bool _shownPad;
    private bool _hooked;
    private float _pass = 1f;    // 1 = normal, bigger = the camera flies through it
    private float _thin = 1f;    // what is left of the texts, the boxes and the dark screen

    public bool IsOpen => gameObject.activeSelf;

    // the selected row, in the colour of the moment
    public Color ChosenLine => _accent ?? SelectedRowLine;
    public Color ChosenBack
    {
        get
        {
            if (!_accent.HasValue) return SelectedRowBack;
            Color dark = _accent.Value * AccentFill;
            dark.a = 1f;
            return dark;
        }
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    public void Open()
    {
        SetAlpha(1f);
        SetPass(1f, 1f);
        if (IsOpen) return;

        gameObject.SetActive(true);
        _time = 0f;
        Fit();
        Animate();
    }

    // no lighting up: it was already on (the hub loaded again under its picture)
    public void SkipBoot()
    {
        _time = BootTime;
        Animate();
    }

    public void Close()
    {
        if (IsOpen) gameObject.SetActive(false);
    }

    public void SetAlpha(float alpha)
    {
        if (Group.alpha != alpha) Group.alpha = alpha;
    }

    // scale: 1 = normal. thin: 1 = normal, 0 = only its frame is left
    public void SetPass(float scale, float thin)
    {
        if (_pass == scale && _thin == thin) return;
        _pass = scale;
        _thin = thin;
        Fit();
        if (IsOpen) Animate();
    }

    private void OnDestroy()
    {
        if (_look != null) Destroy(_look);
        if (_titleLook != null) Destroy(_titleLook);
    }

    // unscaled time: a menu can be open while the game is stopped
    private void Update()
    {
        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        Animate();
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteKeys();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled) Fit();
    }

    // made for 16:9, 16:10 and 3:2. Narrower: all of it gets smaller, the pages inside too
    private void Fit()
    {
        RectTransform slate = (RectTransform)transform;
        if (slate.parent == null) return;

        Rect space = ((RectTransform)slate.parent).rect;
        float size = Mathf.Min(1f, Mathf.Min(space.width / (slate.rect.width + 20f), space.height / (slate.rect.height + 20f))) * _pass;
        if (size > 0f && slate.localScale.x != size) slate.localScale = new Vector3(size, size, 1f);
    }

    private void MakeLook()
    {
        if (_look != null) return;

        // private copies: the project's materials are never changed
        _look = new Material(Screen.material);
        Rect slate = ((RectTransform)transform).rect;
        _look.SetVector(FrameSizeId, new Vector4(slate.width, slate.height, 0f, 0f));
        _look.SetFloat(MarkGapId, 1000f);   // no + marks around the frame: far outside the picture
        _lineColor = _look.GetColor(LineColorId);
        _screenColor = _look.GetColor(ScreenColorId);
        Screen.material = _look;

        _titleLook = new Material(TitleText.fontSharedMaterial);
        _glowColor = _titleLook.GetColor(GlowColorId);
        TitleText.fontSharedMaterial = _titleLook;
        _subtitleColor = SubtitleText.color;
        _subtitleSize = SubtitleText.fontSize;
    }

    private void Animate()
    {
        MakeLook();

        float boot = BootTime > 0f ? Mathf.Clamp01(_time / BootTime) : 1f;
        Rect rect = Screen.rectTransform.rect;
        _look.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
        _look.SetFloat(CardTimeId, _time);
        _look.SetFloat(BootId, boot);
        _look.SetFloat(ScreenAlphaId, ScreenOpacity * _thin);

        float alpha = Mathf.Clamp01((boot - 0.4f) / 0.6f) * _thin;
        if (Content.alpha != alpha) Content.alpha = alpha;
    }

    // ------------------------------------------------------------------
    // WORDS AND COLOUR
    // ------------------------------------------------------------------
    public void Write(string left, string path, string title, string subtitle)
    {
        LeftText.text = left;
        PathText.text = path;
        TitleText.text = title;
        _subtitle = subtitle;
        WriteTitle();
    }

    // null or empty = the normal subtitle
    public void SetNotice(string notice)
    {
        if (_notice == notice) return;
        _notice = notice;
        WriteTitle();
    }

    // null = the normal colours. Call it before writing the rows
    public void SetAccent(Color? accent)
    {
        MakeLook();
        if (_accent == accent) return;
        Paint(accent, 0.6f, accent.HasValue ? Color.Lerp(_screenColor, accent.Value, AccentScreen) : _screenColor);
    }

    // The whole page in the colour of a world, the title stays white. null = the normal colours.
    // screenTint = how much of the colour goes in the dark background
    public void SetWorld(Color? world, float screenTint = 0f)
    {
        MakeLook();
        if (_world == world) return;
        _world = world;

        Paint(world, 0f, world.HasValue ? Color.Lerp(Color.black, world.Value, screenTint) : _screenColor);
        foreach (Button button in KeyButtons)   // the mouse is on a button name
        {
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.pressedColor = world ?? TextColor;
            button.colors = colors;
        }
        if (Tinted == null) return;

        if (_tintedColors == null) _tintedColors = Array.ConvertAll(Tinted, part => part != null ? part.color : Color.white);
        for (int i = 0; i < Tinted.Length; i++)
        {
            if (Tinted[i] == null) continue;
            Color tint = world ?? _tintedColors[i];
            tint.a = _tintedColors[i].a;
            Tinted[i].color = tint;
        }
    }

    private void Paint(Color? accent, float titleTint, Color screen)
    {
        _accent = accent;

        Color glow = accent ?? _glowColor;
        glow.a = _glowColor.a;
        _titleLook.SetColor(GlowColorId, glow);
        TitleText.color = accent.HasValue ? Color.Lerp(Color.white, accent.Value, titleTint) : Color.white;
        _look.SetColor(LineColorId, accent ?? _lineColor);
        _look.SetColor(ScreenColorId, screen);
        WriteTitle();
    }

    private void WriteTitle()
    {
        MakeLook();
        bool warns = !string.IsNullOrEmpty(_notice);
        SubtitleText.text = string.Format(SubtitleFormat, ColorUtility.ToHtmlStringRGB(_accent ?? SlashColor), warns ? _notice : _subtitle);
        SubtitleText.color = warns ? NoticeColor : _subtitleColor;

        // the two parts of the title are centred together
        float width = ((RectTransform)transform).rect.width;
        SubtitleText.fontSize = _subtitleSize;
        float left = TitleText.preferredWidth, right = SubtitleText.preferredWidth;
        float room = width - 2f * TitleMargin - left - TitleGap;
        if (right > room)
        {
            SubtitleText.fontSize = Mathf.Max(SmallestSubtitle, Mathf.Floor(_subtitleSize * room / right));
            right = SubtitleText.preferredWidth;
        }
        float start = (width - left - TitleGap - right) * 0.5f;
        Place(TitleText.rectTransform, start, left);
        Place(SubtitleText.rectTransform, start + left + TitleGap, right);
    }

    private static void Place(RectTransform rect, float x, float width)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(width + 4f, rect.sizeDelta.y);
    }

    public void SetKeys(params Key[] keys)
    {
        if (!_hooked)
        {
            _hooked = true;
            for (int i = 0; i < KeyButtons.Length; i++)
            {
                int index = i;
                KeyButtons[i].onClick.AddListener(() => { if (index < _keys.Length) _keys[index].Click?.Invoke(); });
            }
        }

        _keys = keys;
        WriteKeys();
    }

    private void WriteKeys()
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        for (int i = 0; i < KeyButtons.Length; i++)
        {
            bool used = i < _keys.Length;
            KeyButtons[i].gameObject.SetActive(used);
            if (!used) continue;

            KeyTexts[i].text = string.Format(KeyFormat, _shownPad ? _keys[i].Name.Gamepad : _keys[i].Name.Keyboard, _keys[i].Word);
            KeyTexts[i].raycastTarget = _keys[i].Click != null;
        }
    }

    // ------------------------------------------------------------------
    // ROWS
    // ------------------------------------------------------------------
    // is this button one of the lines of the slate?
    public bool Holds(Component part)
    {
        return part != null && part.transform.IsChildOf(transform);
    }

    public string NameOf(Button button)
    {
        Row row = Find(button);
        return row.Name != null ? row.Name.text : "";
    }

    // bar: 0 to 1, under 0 = no bar
    public void WriteRow(Button button, string label, string value, float bar, bool selected)
    {
        Row row = Find(button);
        if (row.Name == null) return;

        row.Back.color = selected ? ChosenBack : RowBack;
        row.Frame.color = selected ? ChosenLine : RowLine;
        row.Cursor.enabled = selected;
        row.Cursor.color = ChosenLine;
        row.Name.text = label;
        row.Name.color = button.interactable ? Color.white : RowLine;

        if (row.Value != null)
        {
            row.Value.text = value;
            row.Value.color = selected ? Color.white : TextColor;
        }

        if (row.Bar == null) return;
        row.Bar.enabled = row.Fill.enabled = bar >= 0f;
        row.Fill.color = selected ? ChosenLine : TextColor;
        row.Fill.rectTransform.sizeDelta = new Vector2(row.Bar.rectTransform.sizeDelta.x * Mathf.Clamp01(bar), row.Fill.rectTransform.sizeDelta.y);
    }

    // found = its blue, with its number. The selected one looks like a selected row: its words still say if it is found
    public void WriteSquare(Button button, string words, bool found, bool selected)
    {
        Row row = Find(button);
        if (row.Name == null) return;

        row.Back.color = selected ? ChosenBack : found ? FoundBack : MissingBack;
        row.Frame.color = selected ? ChosenLine : found ? FoundLine : MissingLine;
        row.Cursor.enabled = selected;
        row.Name.text = words;
        row.Name.color = selected ? Color.white : found ? FoundText : MissingText;
    }

    private Row Find(Button button)
    {
        if (_rows.TryGetValue(button, out Row row)) return row;

        Transform t = button.transform;
        row = new Row
        {
            Back = Part<Image>(t, "Back"),
            Frame = Part<Image>(t, "Frame"),
            Cursor = Part<TMP_Text>(t, "Cursor"),
            Name = Part<TMP_Text>(t, "Name"),
            Value = Part<TMP_Text>(t, "Value"),
            Bar = Part<Image>(t, "Bar"),
            Fill = Part<Image>(t, "Bar/Fill")
        };
        _rows.Add(button, row);
        return row;
    }

    private static T Part<T>(Transform parent, string name) where T : Component
    {
        Transform child = parent.Find(name);
        return child != null ? child.GetComponent<T>() : null;
    }
}
