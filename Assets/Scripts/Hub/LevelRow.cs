using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the level list (LevelSelectTerminal). Built and wired by Elemento > UI > Build Level List.
//   Compact row : name | 3 chips | 3 diamonds | atom (only if the level has one) | best time
//   Focus row   : the same for the selected level, bigger, in one box around the whole line
// Bind() only copies ready-made strings and numbers: the terminal builds the strings once when the list opens.
public class LevelRow : MonoBehaviour
{
    public const string LockedTag = "[LOCKED]";
    public const string NoFileTag = "[NO FILE]";
    public const string AlertTag = "[ALERT]";

    [Tooltip("On for the selected (big) row.")]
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
    public SectorMarks Diamonds;
    public ProgressIconGraphic Atom;
    public TMP_Text Time;
    [Tooltip("Focus row only: the box and the halo. They take the world's color and keep their own transparency.")]
    public Graphic[] Accents;

    [Header("Name")]
    [Tooltip("Widest the name can be. A longer one gets a smaller font.")]
    [Min(50f)] public float NameMaxWidth = 700f;
    [Tooltip("Smallest font size for a long name.")]
    [Min(8f)] public float NameMinSize = 34f;

    // the text size of this row (the terminal sets it)
    public float NameSize { get; set; } = 32f;

    public int BoundLevel { get; private set; } = -1;

    public void Unbind()
    {
        BoundLevel = -1;
    }

    // ink: name and numbers. accent: world color (icons, [ALERT]).
    public void Bind(int level, string name, string time, LevelProgress.Level data, bool unlocked, bool last,
                     Color ink, Color accent, Color locked)
    {
        BoundLevel = level;

        bool open = unlocked && data.Installed;
        Color nameColor = unlocked ? ink : locked;

        SetText(Name, name, nameColor);
        FitName(name);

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

        SetMarks(Chips, open, data.Chips, accent);
        SetMarks(Diamonds, open, data.Diamonds, accent);

        if (Atom != null)
        {
            bool show = open && data.HasAtom;
            Atom.gameObject.SetActive(show);
            if (show) Atom.Set(data.AtomFound, Color.white);   // the atoms stay white in the whole game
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

    // focus row: halo (the code-drawn glow) and the fill of the box
    public void SetGlow(float haloAlpha, float fillAlpha)
    {
        if (Accents == null) return;

        foreach (Graphic graphic in Accents)
        {
            if (graphic == null) continue;

            float alpha;
            if (graphic is CoreChipGraphic) alpha = haloAlpha;
            else if (graphic.name == FillName) alpha = fillAlpha;
            else continue;

            Color tint = graphic.color;
            tint.a = alpha;
            graphic.color = tint;
        }
    }

    public const string FillName = "Fill";

    public void Place(float y, float alpha)
    {
        if (Rect != null) Rect.anchoredPosition = new Vector2(Rect.anchoredPosition.x, y);
        if (Group != null) Group.alpha = alpha;
    }

    // the name starts at a fixed left edge. A long one gets smaller (only when the row changes level, never per frame)
    private void FitName(string words)
    {
        if (Name == null) return;

        Name.enableAutoSizing = false;
        Name.fontSize = NameSize;

        float width = Name.GetPreferredValues(words, float.PositiveInfinity, float.PositiveInfinity).x;
        if (width > NameMaxWidth) Name.fontSize = Mathf.Max(NameMinSize, NameSize * NameMaxWidth / width);
    }

    // one mark per chip or diamond, the missing ones are only an outline
    private static void SetMarks(SectorMarks marks, bool open, int value, Color icon)
    {
        if (marks == null) return;
        marks.gameObject.SetActive(open);
        if (open) marks.Set(value, icon);
    }

    private static void SetText(TMP_Text text, string words, Color color)
    {
        if (text == null) return;
        if (!ReferenceEquals(text.text, words)) text.text = words;
        text.color = color;
    }
}
