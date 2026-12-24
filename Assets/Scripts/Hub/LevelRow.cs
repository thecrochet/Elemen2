using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the level list (LevelSelectTerminal). Built and wired by Elemento > UI > Build Level List.
//   Compact row : name | 1 chip mark + "2/3" | 1 diamond mark + "1/3" | atom (only if the level has one) | best time
//   Focus row   : the selected level, bigger, with 3 chip marks, 3 diamond marks, atom and best time
// Bind() only copies ready-made strings and numbers: the terminal builds the strings once when the list opens.
public class LevelRow : MonoBehaviour
{
    public const string LockedTag = "[LOCKED]";
    public const string NoFileTag = "[NO FILE]";
    public const string AlertTag = "[ALERT]";

    // "0/3" ... "3/3": made once, so a move never builds a string
    private static readonly string[] Counts = { "0/3", "1/3", "2/3", "3/3" };

    [Tooltip("On for the selected (big) row: 3 separate marks per column, no count text.")]
    public bool Expanded;

    [Header("Parts (filled by the builder)")]
    public RectTransform Rect;
    public CanvasGroup Group;
    public TMP_Text Name;
    [Tooltip("The '>' in front of the selected row (focus row only).")]
    public TMP_Text Caret;
    [Tooltip("[LOCKED] or [NO FILE], shown where the icons would be.")]
    public TMP_Text Tag;
    [Tooltip("[ALERT] after the last level of a world.")]
    public TMP_Text Alert;
    public SectorMarks Chips;
    public TMP_Text ChipCount;
    public SectorMarks Diamonds;
    public TMP_Text DiamondCount;
    public ProgressIconGraphic Atom;
    public TMP_Text Time;
    [Tooltip("Focus row only: brackets and halo. They take the world's color and keep their own transparency.")]
    public Graphic[] Accents;

    [Header("Focus row: frame fits the name")]
    [Tooltip("The bracket frame (pivot on its left edge). Its width follows the name. Empty = fixed frame.")]
    public RectTransform Frame;
    [Tooltip("Room between the name and the frame, left and right.")]
    [Min(0f)] public float FramePadding = 22f;
    [Tooltip("Widest the name can be. A longer one gets a smaller font.")]
    [Min(50f)] public float NameMaxWidth = 700f;
    [Tooltip("Smallest font size for a long name.")]
    [Min(8f)] public float NameMinSize = 34f;

    public int BoundLevel { get; private set; } = -1;

    public void Unbind()
    {
        BoundLevel = -1;
    }

    // ink: name and numbers. accent: world color (icons of the focus row, [ALERT]).
    public void Bind(int level, string name, string time, LevelProgress.Level data, bool unlocked, bool last,
                     Color ink, Color accent, Color locked)
    {
        BoundLevel = level;

        bool open = unlocked && data.Installed;
        Color nameColor = unlocked ? ink : locked;

        SetText(Name, name, nameColor);
        if (Expanded) FitName(name);

        if (Tag != null)
        {
            Tag.gameObject.SetActive(!open);
            if (!open) SetText(Tag, unlocked ? NoFileTag : LockedTag, locked);
        }

        if (Alert != null)
        {
            Alert.gameObject.SetActive(last);
            if (last) Alert.color = unlocked ? accent : locked;
        }

        Color icons = Expanded ? accent : ink;
        SetMarks(Chips, ChipCount, open, data.Chips, LevelProgress.ChipsPerLevel, icons, ink);
        SetMarks(Diamonds, DiamondCount, open, data.Diamonds, Diamond.PerLevel, icons, ink);

        if (Atom != null)
        {
            bool show = open && data.HasAtom;
            Atom.gameObject.SetActive(show);
            if (show) Atom.Set(data.AtomFound, icons);
        }

        if (Time != null)
        {
            Time.gameObject.SetActive(open);
            if (open) SetText(Time, time, ink);
        }
    }

    public void SetAccent(Color accent)
    {
        if (Accents == null) return;

        foreach (Graphic graphic in Accents)
        {
            if (graphic == null) continue;
            Color tint = accent;
            tint.a = graphic.color.a;
            graphic.color = tint;
        }

        if (Caret != null) Caret.color = accent;
    }

    // focus row: halo (the code-drawn glow) and the fill of the bracket frame (the only Image of the accents that is not a thin bar)
    public void SetGlow(float haloAlpha, float fillAlpha)
    {
        if (Accents == null) return;

        foreach (Graphic graphic in Accents)
        {
            if (graphic == null) continue;

            float alpha;
            if (graphic is CoreChipGraphic) alpha = haloAlpha;
            else if (graphic.name == FrameName) alpha = fillAlpha;
            else continue;

            Color tint = graphic.color;
            tint.a = alpha;
            graphic.color = tint;
        }
    }

    public const string FrameName = "Frame";

    public void Place(float y, float alpha)
    {
        if (Rect != null) Rect.anchoredPosition = new Vector2(Rect.anchoredPosition.x, y);
        if (Group != null) Group.alpha = alpha;
    }

    // the name starts at a fixed left edge; the frame ends right after it (only on a move, never per frame)
    private void FitName(string words)
    {
        if (Name == null || Frame == null) return;

        float max = Name.fontSizeMax;
        Name.enableAutoSizing = false;
        Name.fontSize = max;

        float width = Name.GetPreferredValues(words, float.PositiveInfinity, float.PositiveInfinity).x;
        if (width > NameMaxWidth)
        {
            float size = Mathf.Max(NameMinSize, max * NameMaxWidth / width);
            Name.fontSize = size;
            width = Mathf.Min(NameMaxWidth, width * size / max);
        }

        Frame.sizeDelta = new Vector2(width + FramePadding * 2f, Frame.sizeDelta.y);
    }

    private void SetMarks(SectorMarks marks, TMP_Text count, bool open, int value, int max, Color icon, Color ink)
    {
        if (marks != null)
        {
            marks.gameObject.SetActive(open);
            // compact: one mark, solid once the level is complete. Expanded: one mark per chip / diamond.
            if (open) marks.Set(Expanded ? value : (value >= max ? 1 : 0), icon);
        }

        if (count != null)
        {
            count.gameObject.SetActive(open);
            if (open) SetText(count, Counts[Mathf.Clamp(value, 0, Counts.Length - 1)], ink);
        }
    }

    private static void SetText(TMP_Text text, string words, Color color)
    {
        if (text == null) return;
        if (!ReferenceEquals(text.text, words)) text.text = words;
        text.color = color;
    }
}
