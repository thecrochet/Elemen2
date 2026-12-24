using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The SECTORS page of the cabinet menu: one world at a time, in the color of that world.
// Each line is a level: its Chips, its Diamonds and your best time.
//
// The name, color and number of levels come from the World asset (Assets/Data/Worlds).
// SETUP: GameObject > Elemento > UI > Menu Upgrade builds it.
public class SectorsPanel : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        public GameObject Root;
        public TMP_Text Name;
        public SectorMarks Chips;
        public SectorMarks Diamonds;
        [Tooltip("The atom mark at the end of the row. Only shown if the level hides an atom.")]
        public ProgressIconGraphic Atom;
        public TMP_Text Time;
        public Graphic Line;
    }

    [Header("Words")]
    [Tooltip("{0} = the level number (01, 02...).")]
    public string RowLabel = "{0}_LEVEL";
    public string NoTime = "-:--.--";
    [Tooltip("Shown when no level of this world is built yet.")]
    public string EmptyLabel = "NO SECTOR FOUND";

    [Header("Look")]
    [Tooltip("Brightness of a level you have not finished yet.")]
    [Range(0f, 1f)] public float UnplayedAlpha = 0.4f;
    [Range(0f, 1f)] public float LineAlpha = 0.15f;
    [Tooltip("Distance of the two columns from the middle. With 10 levels or less, the only column goes in the middle.")]
    [Min(0f)] public float ColumnX = 415f;

    [Header("Parts (filled by the builder)")]
    public TMP_Text TitleText;
    public TMP_Text ChipsText;
    public TMP_Text DiamondsText;
    public TMP_Text EmptyText;
    public RectTransform LeftColumn;
    public Row[] Rows;
    [Tooltip("Icons and lines: they take the world's color and keep their own transparency.")]
    public Graphic[] Tinted;

    // scenes: the levels to list, in order. best: ready to read, null = never finished.
    // data: the World asset, for the level names and the atoms. null = old look (number + RowLabel, no atoms).
    public void Show(string title, Color color, string[] scenes, string[] best, WorldData data = null)
    {
        if (Tinted != null)
        {
            foreach (Graphic graphic in Tinted)
            {
                if (graphic == null) continue;
                Color tint = color;
                tint.a = graphic.color.a;
                graphic.color = tint;
            }
        }

        int chips = 0;
        int diamonds = 0;

        for (int i = 0; Rows != null && i < Rows.Length; i++)
        {
            Row row = Rows[i];
            if (row == null || row.Root == null) continue;

            bool used = i < scenes.Length;
            row.Root.SetActive(used);
            if (!used) continue;

            int levelChips = LevelManager.GetSavedStars(scenes[i]);
            int levelDiamonds = Diamond.CountCollected(scenes[i]);
            chips += levelChips;
            diamonds += levelDiamonds;

            Color tint = color;
            if (best[i] == null) tint.a = UnplayedAlpha;

            // "W1_L07" -> "07"
            string number = scenes[i].Length > 2 ? scenes[i].Substring(scenes[i].Length - 2) : scenes[i];
            bool numbered = int.TryParse(number, out int level) && level >= 1;

            // the World asset gives the name (empty name = the number only); without it, the old label
            Write(row.Name, data != null && numbered ? data.DisplayName(level - 1) : string.Format(RowLabel, number), tint);
            Write(row.Time, best[i] ?? NoTime, tint);
            if (row.Chips != null) row.Chips.Set(levelChips, tint);
            if (row.Diamonds != null) row.Diamonds.Set(levelDiamonds, tint);

            if (row.Atom != null)
            {
                int note = 0;
                bool hasAtom = data != null && numbered && data.TryGetAtom(level - 1, out note);
                row.Atom.gameObject.SetActive(hasAtom);
                if (hasAtom) row.Atom.Set(NoteLibrary.IsRecovered(note), tint);
            }

            if (row.Line != null)
            {
                Color line = color;
                line.a = LineAlpha;
                row.Line.color = line;
            }
        }

        if (LeftColumn != null)
            LeftColumn.anchoredPosition = new Vector2(scenes.Length > 10 ? -ColumnX : 0f, LeftColumn.anchoredPosition.y);

        Write(TitleText, title, color);
        Write(ChipsText, chips + "<alpha=#80> / " + scenes.Length * 3, color);
        Write(DiamondsText, diamonds + "<alpha=#80> / " + scenes.Length * Diamond.PerLevel, color);
        Write(EmptyText, scenes.Length == 0 ? EmptyLabel : "", color);
    }

    private static void Write(TMP_Text text, string words, Color color)
    {
        if (text == null) return;
        text.text = words;
        text.color = color;
    }
}
