using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// The CONTROLS page of the cabinet menu: a neon gamepad with a line from each used button to what it does.
//
// - The button of each line is READ from your Input Actions: change a binding there and the drawing follows.
// - A line with a Power stays "???" until the player has discovered that power (gate, NEW POWER card or boss).
// - Two lines on the same button (JUMP and DOUBLE JUMP on A) stand one under the other, on the same line of the drawing.
// - The color of a power is on its button, its line and its text.
//
// SETUP: Elemento > UI > Pause Menu Slate (Sectors, Archive, Controls) builds it. Every word is in the Entries list: no code needed.
public class ControlsPanel : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public string Label = "JUMP";

        [Tooltip("The input action. Its first gamepad button decides where the line goes.")]
        public InputActionReference Action;

        [Tooltip("On = written ??? until this power is discovered.")]
        public bool NeedsPower;
        public PowerUpType Power = PowerUpType.None;

        [Tooltip("The small line under the label. Empty = the keyboard keys, read from the action.")]
        public string SmallText = "";

        [Tooltip("Color of the button, its line and its text. Alpha 0 = the menu's color.")]
        public Color Accent = new Color(0f, 0f, 0f, 0f);
    }

    [System.Serializable]
    public struct Letter
    {
        [Tooltip("Input System name: buttonSouth, leftTrigger...")]
        public string Control;
        public TMP_Text Text;
    }

    [Header("What is listed")]
    public Entry[] Entries = new Entry[0];
    public string UnknownLabel = "???";
    [Tooltip("On = the keyboard keys are written under each label.")]
    public bool ShowKeyboardKeys = true;

    [Header("Layout (canvas units, from the middle of the pad)")]
    [Tooltip("Where the texts of the left and right columns start.")]
    [Min(0f)] public float TextX = 520f;
    [Tooltip("Where the lines bend toward the texts.")]
    [Min(0f)] public float ElbowX = 440f;
    [Tooltip("Top and bottom limits of the two columns.")]
    public float ColumnTop = 300f;
    public float ColumnBottom = -290f;
    [Tooltip("The texts under the pad (START and SELECT): distance from the middle, and height.")]
    public Vector2 BottomText = new Vector2(130f, -290f);
    [Min(0f)] public float Gap = 14f;

    [Header("Text")]
    [Min(8f)] public float LabelSize = 30f;
    [Min(8f)] public float SmallSize = 19f;
    [Range(0f, 1f)] public float SmallAlpha = 0.6f;
    [Range(0f, 1f)] public float UnknownAlpha = 0.4f;
    [Tooltip("A label with no Accent.")]
    public Color LabelColor = Color.white;

    [Header("Parts (filled by the builder)")]
    public GamepadGraphic Pad;
    [Tooltip("One per label.")]
    public TMP_Text[] Texts;
    [Tooltip("One per small line (the key), in the other font.")]
    public TMP_Text[] SmallTexts;
    public Letter[] Letters;

    private struct Words
    {
        public string Label, Small;
        public Color LabelColor, SmallColor;
    }

    // everything written next to one button
    private class Block
    {
        public string Control;
        public GamepadGraphic.Spot Spot;
        public readonly List<Words> Lines = new List<Words>();
        public float Height;
        public float Y;
        public bool Known;
        public Color Color;
    }

    private int _next, _nextSmall;   // the texts already used

    // Called by CabinetMenu when the page opens (never every frame)
    public void Show(CC_ELEMENTO player, Color textColor)
    {
        if (Pad == null || Entries == null) return;

        Pad.color = textColor;
        Pad.Clear();

        List<Block> blocks = BuildBlocks(player, textColor);
        List<Block> left = blocks.FindAll(b => b.Spot.Side == GamepadGraphic.Side.Left);
        List<Block> right = blocks.FindAll(b => b.Spot.Side == GamepadGraphic.Side.Right);
        List<Block> bottom = blocks.FindAll(b => b.Spot.Side == GamepadGraphic.Side.Bottom);

        PlaceColumn(left);
        PlaceColumn(right);

        _next = _nextSmall = 0;
        foreach (Block block in left) WriteSide(block, -1f);
        foreach (Block block in right) WriteSide(block, 1f);
        foreach (Block block in bottom) WriteBottom(block);

        HideFrom(Texts, _next);
        HideFrom(SmallTexts, _nextSmall);

        ShowLetters(blocks, textColor);
    }

    // ------------------------------------------------------------------
    // WHAT TO WRITE
    // ------------------------------------------------------------------
    private List<Block> BuildBlocks(CC_ELEMENTO player, Color textColor)
    {
        List<Block> blocks = new List<Block>();

        foreach (Entry entry in Entries)
        {
            string control = PadControl(entry.Action);
            if (control == null || !GamepadGraphic.TryGetSpot(control, out GamepadGraphic.Spot spot))
            {
                Debug.LogWarning("ControlsPanel: '" + entry.Label + "' has no gamepad button to draw (check its Action).", this);
                continue;
            }

            Block block = blocks.Find(b => b.Control == control);
            if (block == null)
            {
                block = new Block { Control = control, Spot = spot, Color = textColor };
                blocks.Add(block);
            }

            bool known = !entry.NeedsPower || PowersPanel.IsDiscovered(entry.Power, player);

            // the first known line of a button gives its color
            if (known && !block.Known)
            {
                block.Known = true;
                if (entry.Accent.a > 0f) block.Color = entry.Accent;
            }

            Words words = new Words { Label = UnknownLabel, Small = "", LabelColor = Faded(textColor, UnknownAlpha) };
            if (known)
            {
                bool accent = entry.Accent.a > 0f;
                words.Label = entry.Label;
                words.Small = !string.IsNullOrEmpty(entry.SmallText) ? entry.SmallText : ShowKeyboardKeys ? Keys(entry.Action) : "";
                words.LabelColor = accent ? entry.Accent : LabelColor;
                words.SmallColor = Faded(accent ? entry.Accent : textColor, SmallAlpha);
            }

            block.Lines.Add(words);
            block.Height += LabelSize * LineHeight;
            if (words.Small.Length > 0) block.Height += SmallSize * LineHeight;
        }

        foreach (Block block in blocks)
            if (!block.Known) block.Color.a = UnknownAlpha;

        return blocks;
    }

    private const float LineHeight = 1.25f;   // of the size of the text

    private static Color Faded(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static void HideFrom(TMP_Text[] texts, int first)
    {
        for (int i = first; texts != null && i < texts.Length; i++)
            if (texts[i] != null) texts[i].gameObject.SetActive(false);
    }

    // "<Gamepad>/leftStick/up" -> "leftStick". null = no gamepad button.
    private static string PadControl(InputActionReference reference)
    {
        if (reference == null || reference.action == null) return null;

        foreach (InputBinding binding in reference.action.bindings)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path)) continue;
            if (!path.StartsWith("<Gamepad>/") && !path.StartsWith("<XInputController>/")) continue;

            return path.Split('/')[1];
        }

        return null;
    }

    // the first two different keys: "J / X"
    private static string Keys(InputActionReference reference)
    {
        List<string> names = new List<string>();

        foreach (InputBinding binding in reference.action.bindings)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path) || !path.StartsWith("<Keyboard>")) continue;

            string name = InputControlPath.ToHumanReadableString(
                path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();

            if (!names.Contains(name)) names.Add(name);
            if (names.Count == 2) break;
        }

        return string.Join(" / ", names);
    }

    // ------------------------------------------------------------------
    // WHERE TO WRITE IT
    // ------------------------------------------------------------------
    // Each text wants the height of its button. They are pushed apart so they never touch,
    // and the order from top to bottom is kept so the lines never cross.
    private void PlaceColumn(List<Block> column)
    {
        if (column.Count == 0) return;

        column.Sort((a, b) => b.Spot.Bend.y.CompareTo(a.Spot.Bend.y));

        float shift = 0f;
        for (int i = 0; i < column.Count; i++)
        {
            float wanted = column[i].Spot.Bend.y * Pad.Zoom;
            float y = wanted;
            if (i > 0)
                y = Mathf.Min(y, column[i - 1].Y - (column[i - 1].Height + column[i].Height) * 0.5f - Gap);

            column[i].Y = y;
            shift += wanted - y;
        }

        // back to the middle of what they wanted, inside the limits
        Block first = column[0];
        Block last = column[column.Count - 1];
        shift /= column.Count;
        shift = Mathf.Max(shift, ColumnBottom - (last.Y - last.Height * 0.5f));
        shift = Mathf.Min(shift, ColumnTop - (first.Y + first.Height * 0.5f));

        foreach (Block block in column) block.Y += shift;
    }

    private void WriteSide(Block block, float side)
    {
        WriteLines(block, side * TextX, block.Y + block.Height * 0.5f, side < 0f ? 1f : 0f,
                   side < 0f ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);

        Pad.Use(block.Control, block.Color);
        Pad.AddWire(block.Spot, new Vector2(side * ElbowX, block.Y), new Vector2(side * (TextX - 16f), block.Y), block.Color);
    }

    private void WriteBottom(Block block)
    {
        float x = Mathf.Sign(block.Spot.Position.x) * BottomText.x;
        float top = BottomText.y + block.Height;
        WriteLines(block, x, top, 0.5f, TextAlignmentOptions.Center);

        Pad.Use(block.Control, block.Color);
        Pad.AddWire(block.Spot, new Vector2(x, top + 34f), new Vector2(x, top + 10f), block.Color);
    }

    // one under the other, from the top
    private void WriteLines(Block block, float x, float top, float pivot, TextAlignmentOptions align)
    {
        foreach (Words words in block.Lines)
        {
            Write(Texts, ref _next, words.Label, words.LabelColor, LabelSize, x, ref top, pivot, align);
            if (words.Small.Length > 0) Write(SmallTexts, ref _nextSmall, words.Small, words.SmallColor, SmallSize, x, ref top, pivot, align);
        }
    }

    private void Write(TMP_Text[] texts, ref int next, string words, Color color, float size, float x, ref float top, float pivot, TextAlignmentOptions align)
    {
        float height = size * LineHeight;
        top -= height;

        if (texts == null || next >= texts.Length || texts[next] == null)
        {
            Debug.LogWarning("ControlsPanel: not enough texts for all the buttons (duplicate one and add it to Texts or Small Texts).", this);
            return;
        }

        TMP_Text text = texts[next++];
        text.gameObject.SetActive(true);
        text.text = words;
        text.color = color;
        text.fontSize = size;
        text.alignment = align;

        RectTransform rect = text.rectTransform;
        rect.pivot = new Vector2(pivot, 0f);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        rect.anchoredPosition = new Vector2(x, top);
    }

    // A, B, X, Y, LT, RT... on the buttons: bright when the button is used
    private void ShowLetters(List<Block> blocks, Color textColor)
    {
        if (Letters == null) return;

        foreach (Letter letter in Letters)
        {
            if (letter.Text == null || !GamepadGraphic.TryGetSpot(letter.Control, out GamepadGraphic.Spot spot)) continue;

            Block block = blocks.Find(b => b.Control == letter.Control);
            Color color = block != null ? block.Color : textColor;
            if (block == null) color.a = Pad.UnusedAlpha;

            letter.Text.color = color;
            letter.Text.rectTransform.anchoredPosition = spot.Position * Pad.Zoom;
        }
    }
}
