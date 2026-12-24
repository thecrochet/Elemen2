using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// The CONTROLS page of the cabinet menu: a neon gamepad with a line from each used button to what it does.
//
// - The button of each line is READ from your Input Actions: change a binding there and the drawing follows.
// - A line with a Power stays "???" until the player has discovered that power (gate, NEW POWER card or boss).
// - Two lines on the same button (JUMP and DOUBLE JUMP on A) share one text block.
//
// SETUP: GameObject > Elemento > UI > Menu Upgrade builds it. Every word is in the Entries list: no code needed.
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

        [Tooltip("Color of the button and its line. Alpha 0 = the menu's color.")]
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

    [Header("Parts (filled by the builder)")]
    public GamepadGraphic Pad;
    public TMP_Text[] Texts;
    public Letter[] Letters;

    // everything written next to one button
    private class Block
    {
        public string Control;
        public GamepadGraphic.Spot Spot;
        public readonly StringBuilder Text = new StringBuilder();
        public float Height;
        public float Y;
        public bool Known;
        public Color Color;
    }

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

        int next = 0;
        foreach (Block block in left) WriteSide(block, -1f, ref next);
        foreach (Block block in right) WriteSide(block, 1f, ref next);
        foreach (Block block in bottom) WriteBottom(block, ref next);

        for (int i = next; Texts != null && i < Texts.Length; i++)
            if (Texts[i] != null) Texts[i].gameObject.SetActive(false);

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

            if (block.Text.Length > 0) block.Text.Append('\n');

            if (!known)
            {
                block.Text.Append(Alpha(UnknownAlpha)).Append(UnknownLabel);
                block.Height += LabelSize * 1.25f;
                continue;
            }

            block.Text.Append(Alpha(1f)).Append(entry.Label);
            block.Height += LabelSize * 1.25f;

            string small = !string.IsNullOrEmpty(entry.SmallText) ? entry.SmallText
                         : ShowKeyboardKeys ? Keys(entry.Action) : "";
            if (small.Length == 0) continue;

            block.Text.Append("\n<size=").Append(Mathf.RoundToInt(SmallSize)).Append('>')
                 .Append(Alpha(SmallAlpha)).Append(small).Append("</size>");
            block.Height += SmallSize * 1.25f;
        }

        foreach (Block block in blocks)
            if (!block.Known) block.Color.a = UnknownAlpha;

        return blocks;
    }

    private static string Alpha(float alpha)
    {
        return "<alpha=#" + Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f).ToString("X2") + ">";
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

    private void WriteSide(Block block, float side, ref int next)
    {
        TMP_Text text = NextText(ref next);
        if (text == null) return;

        RectTransform rect = text.rectTransform;
        rect.pivot = new Vector2(side < 0f ? 1f : 0f, 0.5f);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, block.Height);
        rect.anchoredPosition = new Vector2(side * TextX, block.Y);
        text.alignment = side < 0f ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        text.text = block.Text.ToString();

        Pad.Use(block.Control, block.Color);
        Pad.AddWire(block.Spot, new Vector2(side * ElbowX, block.Y), new Vector2(side * (TextX - 16f), block.Y), block.Color);
    }

    private void WriteBottom(Block block, ref int next)
    {
        TMP_Text text = NextText(ref next);
        if (text == null) return;

        float x = Mathf.Sign(block.Spot.Position.x) * BottomText.x;

        RectTransform rect = text.rectTransform;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, block.Height);
        rect.anchoredPosition = new Vector2(x, BottomText.y + block.Height);
        text.alignment = TextAlignmentOptions.Center;
        text.text = block.Text.ToString();

        float top = BottomText.y + block.Height;
        Pad.Use(block.Control, block.Color);
        Pad.AddWire(block.Spot, new Vector2(x, top + 34f), new Vector2(x, top + 10f), block.Color);
    }

    private TMP_Text NextText(ref int next)
    {
        if (Texts == null || next >= Texts.Length || Texts[next] == null)
        {
            Debug.LogWarning("ControlsPanel: not enough texts for all the buttons (duplicate one and add it to Texts).", this);
            return null;
        }

        TMP_Text text = Texts[next++];
        text.gameObject.SetActive(true);
        text.fontSize = LabelSize;
        text.color = Color.white * Pad.color;
        return text;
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
