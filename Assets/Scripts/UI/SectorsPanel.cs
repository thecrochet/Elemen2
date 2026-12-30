using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The SECTORS page of the pause menu: one world at a time, in the color of that world (the slate takes it too: MenuSlate.SetWorld).
// Each box is a level: its number, its Chips, its Diamonds, its atom and your best time. All 3 Chips = a brighter box, not played = dim.
// The last level of a world also shows the name of its boss. Names, times and atoms stay white.
//
// The name, color, boss and number of levels come from the World asset (Assets/Data/Worlds). CabinetMenu fills the page.
// SETUP: Elemento > UI > Pause Menu Slate (Sectors, Archive, Controls) builds it.
public class SectorsPanel : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        public GameObject Root;
        public Image Back;
        public Image Frame;
        public TMP_Text Name;
        [Tooltip("After the number: the name of the boss, or the name of the level.")]
        public TMP_Text Extra;
        public SectorMarks Chips;
        public SectorMarks Diamonds;
        [Tooltip("Only shown if the level hides an atom.")]
        public ProgressIconGraphic Atom;
        public TMP_Text Time;
        [HideInInspector] public Graphic Line;   // only for the old Menu Upgrade builder
    }

    [Header("Words")]
    public string NoTime = "-:--.--";
    [Tooltip("Shown when no level of this world is built yet.")]
    public string EmptyLabel = "NO SECTOR FOUND";
    [Tooltip("{0} = found, {1} = all of them, {2} = the colour of the world.")]
    public string TotalFormat = "{0}<size=80%><color=#{2}> / {1}</color></size>";

    [Header("Look")]
    [Tooltip("Brightness of a level you have not finished yet.")]
    [Range(0f, 1f)] public float UnplayedAlpha = 0.4f;
    [Tooltip("The name of a boss you have not beaten yet.")]
    [Range(0f, 1f)] public float ExtraAlpha = 0.7f;
    [Tooltip("How much of the world's color fills a box, and a box with all 3 Chips.")]
    [Range(0f, 0.5f)] public float BackTint = 0.035f;
    [Range(0f, 0.5f)] public float FullBackTint = 0.13f;
    [Tooltip("Brightness of the border of a box, and of a box with all 3 Chips.")]
    [Range(0f, 1f)] public float BoxLineAlpha = 0.35f;
    [Range(0f, 1f)] public float FullBoxLineAlpha = 0.95f;
    [Tooltip("The small square of a world where nothing was played yet, and of one that was started.")]
    [Range(0f, 1f)] public float NewWorldAlpha = 0.35f;
    [Range(0f, 1f)] public float StartedWorldAlpha = 0.8f;

    [Header("Parts (filled by the builder)")]
    public TMP_Text ChipsText;
    public TMP_Text DiamondsText;
    public TMP_Text AtomsText;
    public TMP_Text EmptyText;
    public Row[] Rows;
    [Tooltip("The icons of the totals: they take the world's color.")]
    public Graphic[] Tinted;
    [Tooltip("One small square per world, in the order of CabinetMenu > Worlds. The mouse can click them.")]
    public Button[] WorldButtons;
    public Image[] WorldFrames;
    public Image[] WorldFills;
    [Tooltip("The two button names around the squares.")]
    public TMP_Text PreviousText;
    public TMP_Text NextText;

    // not used any more: the old Menu Upgrade builder still fills them
    [HideInInspector] public TMP_Text TitleText;
    [HideInInspector] public RectTransform LeftColumn;
    [HideInInspector] public float ColumnX = 415f;

    private MenuSlate _slate;
    private bool _shownPad;

    // scenes: the levels to list, in order. best: ready to read, null = never finished.
    // data: the World asset, for the names and the atoms. null = numbers only.
    public void Show(MenuSlate slate, Color color, string[] scenes, string[] best, WorldData data)
    {
        _slate = slate;
        WriteKeys(color);

        if (Tinted != null)
            foreach (Graphic graphic in Tinted)
                if (graphic != null) graphic.color = Faded(color, graphic.color.a);

        int chips = 0, diamonds = 0, atoms = 0, atomsMax = 0;

        for (int i = 0; Rows != null && i < Rows.Length; i++)
        {
            Row row = Rows[i];
            bool used = i < scenes.Length;
            row.Root.SetActive(used);
            if (!used) continue;

            int levelChips = LevelManager.GetSavedStars(scenes[i]);
            int levelDiamonds = Diamond.CountCollected(scenes[i]);
            chips += levelChips;
            diamonds += levelDiamonds;

            bool played = best[i] != null;
            bool full = levelChips >= 3;
            Color tint = played ? color : Faded(color, UnplayedAlpha);
            Color ink = played ? Color.white : tint;

            // "W1_L07" -> "07"
            string number = scenes[i].Length > 2 ? scenes[i].Substring(scenes[i].Length - 2) : scenes[i];
            int.TryParse(number, out int level);

            // seen through, not a dark color: a very dark color is not exact on a canvas (orange became green)
            row.Back.color = Faded(color * 0.5f, full ? FullBackTint : BackTint);
            row.Frame.color = Faded(color, full ? FullBoxLineAlpha : played ? BoxLineAlpha : BoxLineAlpha * UnplayedAlpha);
            Write(row.Name, number, ink);
            Write(row.Extra, ExtraName(data, level), played ? color : Faded(color, ExtraAlpha));
            Write(row.Time, best[i] ?? NoTime, ink);
            row.Chips.Set(levelChips, tint);
            row.Diamonds.Set(levelDiamonds, tint);

            int note = 0;
            bool hasAtom = data != null && level >= 1 && data.TryGetAtom(level - 1, out note);
            row.Atom.gameObject.SetActive(hasAtom);
            if (!hasAtom) continue;

            bool found = NoteLibrary.IsRecovered(note);
            row.Atom.Set(found, Color.white);   // the atoms stay white in the whole game
            atomsMax++;
            if (found) atoms++;
        }

        string hex = ColorUtility.ToHtmlStringRGB(color * 0.8f);
        Write(ChipsText, string.Format(TotalFormat, chips, scenes.Length * 3, hex), Color.white);
        Write(DiamondsText, string.Format(TotalFormat, diamonds, scenes.Length * Diamond.PerLevel, hex), Color.white);
        Write(AtomsText, string.Format(TotalFormat, atoms, atomsMax, hex), Color.white);
        Write(EmptyText, scenes.Length == 0 ? EmptyLabel : "", color);
    }

    // the small squares: each one in the color of its world, the one on screen is full
    public void ShowWorlds(Color[] colors, bool[] started, int current)
    {
        for (int i = 0; WorldButtons != null && i < WorldButtons.Length; i++)
        {
            bool used = i < colors.Length;
            WorldButtons[i].gameObject.SetActive(used);
            if (!used) continue;

            bool on = i == current;
            WorldFills[i].enabled = on;
            WorldFills[i].color = colors[i];
            WorldFrames[i].enabled = !on;
            WorldFrames[i].color = Faded(colors[i], started[i] ? StartedWorldAlpha : NewWorldAlpha);
        }
    }

    private static string ExtraName(WorldData data, int level)
    {
        if (data == null || level < 1) return "";
        if (level == data.LevelCount && !string.IsNullOrEmpty(data.BossName)) return data.BossName;
        return data.LevelNames != null && level <= data.LevelNames.Length ? data.LevelNames[level - 1] : "";
    }

    // the names follow the device in use, like the ones at the bottom of the slate
    private void Update()
    {
        if (_slate != null && _shownPad != ButtonPrompt.UsingGamepad) WriteKeys(PreviousText.color);
    }

    private void WriteKeys(Color color)
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        Write(PreviousText, "[" + (_shownPad ? _slate.PreviousKey.Gamepad : _slate.PreviousKey.Keyboard) + "]", color);
        Write(NextText, "[" + (_shownPad ? _slate.NextKey.Gamepad : _slate.NextKey.Keyboard) + "]", color);
    }

    private static Color Faded(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static void Write(TMP_Text text, string words, Color color)
    {
        if (text == null) return;
        text.text = words;
        text.color = color;
    }
}
