#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Two tools for the hub level list (LevelSelectTerminal):
//
// Elemento > UI > Build Level List
//   Draws the level list again (TerminalCanvas.prefab): slate, header, column labels, pooled rows, the big selected row, footer, totals,
//   and the 3 screens of the same family: the arrival title, the unlock card (HubUnlockShots.prefab) and the race card (HubRaceHud.prefab).
//   Fonts, frame and glow are the ones of the menu slates (MenuSlateBuilder). Icons are drawn by code: no picture, no new material.
//   It lists what it changes and asks first. It can run again: the drawing is made again, the values of the scripts stay.
//
// Elemento > Level > Refresh Atom List
//   Opens every level scene that exists (additive, read only, never saved), finds its Atoms and writes
//   World > Atoms (level -> note number), because the hub cannot know a level's atom without opening its scene.
//   It lists the scenes and the assets first and asks.
//
// The BuildAfterUserOk / RefreshAfterUserOk entries are for the agent tools only, AFTER the user has read
// the same list in the chat and said OK (a dialog would block the command line). The menus always ask.
public static class LevelListBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Hub/UI/TerminalCanvas.prefab";
    private const string RootName = "LevelList";
    private const string OldTextName = "TerminalText";

    private const string UnlockPath = "Assets/Prefabs/Hub/HubUnlockShots.prefab";
    private const string RacePath = "Assets/Prefabs/Hub/Race/HubRaceHud.prefab";

    // the art of the menu slates
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string TitleFontPath = CardArt + "PC_ArchivoBlack_SDF.asset";
    private const string TextFontPath = CardArt + "PC_Rajdhani_SemiBold_SDF.asset";
    private const string MonoFontPath = CardArt + "PC_ShareTechMono_SDF.asset";
    private const string BoxPath = CardArt + "T_PC_Frame.png";
    private const string TitleGlowPath = "Assets/ART/Materials/Hub/Shop/M_UI_Shop_Title.mat";
    private const string SlatePath = "Assets/ART/Materials/Hub/Shop/M_UI_Iso_Slate.mat";

    // layout, in canvas units (1920 x 1080, 0,0 = middle of the screen)
    private const float PanelMargin = 36f;
    private const float Left = -876f;          // header and footer start
    private const float LineWidth = 1752f;     // the two lines, and the right corner: as far from the frame as Left
    private const float FrameLeft = -880f;     // left edge of the box of the selected row
    private const float FrameWidth = 1504f;    // it holds the whole line
    private const float NameLeft = -858f;      // every level name starts here (inside the box), like the hints
    private const float FocusNameLeft = -822f; // the selected name, after its '>'
    private const float ChipsX = -60f;         // middle of the CHIPS column
    private const float DiamondsX = 90f;       // middle of the DIAMONDS column
    private const float AtomX = 215f;          // middle of the ATOM column
    private const float BestX = 280f;          // left edge of the BEST column
    private const float LabelsY = 232f;
    private const float MoreAboveY = 200f;
    private const float MoreBelowY = -300f;
    private const int PoolExtra = 2;

    // the dark band behind the list and its columns (RectMask2D softness = soft left and right edges)
    private static readonly Vector2 BandCenter = new Vector2(-105f, -34f);
    private static readonly Vector2 BandSize = new Vector2(1810f, 610f);
    private static readonly Vector2Int BandSoftness = new Vector2Int(130, 30);

    private static readonly Color Ink = new Color(0.92f, 0.93f, 0.95f, 1f);
    private static readonly Color Faint = new Color(0.85f, 0.87f, 0.9f, 0.55f);
    private const float MarksMissingAlpha = 0.55f;
    // the marks of the worlds, on the row of the alert line
    private const float WorldBarX = -230f;
    private const float WorldBarY = 455f;
    private const int WorldCount = 5;
    private const string ArrivalName = "ArrivalTitle";
    private static readonly Vector2 ArrivalBandSize = new Vector2(1500f, 190f);
    private static readonly Vector2Int ArrivalBandSoftness = new Vector2Int(380, 60);

    private static readonly Color Accent = new Color(1f, 0.45f, 0.25f, 1f);   // replaced by the world color at runtime

    private static TMP_FontAsset s_title, s_text, s_mono;
    private static Material s_titleGlow;
    private static List<Graphic> s_tinted;

    [MenuItem("Elemento/UI/Build Level List")]
    public static void Build()
    {
        Run(true);
    }

    public static string BuildAfterUserOk()
    {
        return Run(false);
    }

    private static string Run(bool ask)
    {
        string problem = Problem();
        if (problem != null)
        {
            if (ask) EditorUtility.DisplayDialog("Build Level List", problem, "OK");
            else Debug.LogWarning("Build Level List: " + problem);
            return problem;
        }

        string list =
            "This will change 3 prefabs:\n\n" +
            PrefabPath + "\n" +
            "- " + RootName + " and " + ArrivalName + ": drawn again (slate, fonts, lines, rows, key names)\n" +
            "- Panel: saved switched OFF\n\n" +
            UnlockPath + "\n- UnlockCard / Card: drawn again\n\n" +
            RacePath + "\n- Card: drawn again. The time and the charges shown during a race stay\n\n" +
            "The scripts keep their values and their links. Only the first time, the values that change meaning with the new look are set " +
            "(name size, white text, fill, glow).\n" +
            "No new asset, no scene is changed. Ctrl+Z does not undo a prefab file.";
        if (ask && !EditorUtility.DisplayDialog("Put the level list and its cards on slates?", list, "Build", "Cancel")) return "Cancelled.";

        string result = Change(PrefabPath, root => DrawList(root.GetComponent<LevelSelectTerminal>()))
                        + Change(UnlockPath, root => HubUnlockBuilder.DrawCard(root.GetComponentInChildren<HubUnlockText>(true)))
                        + Change(RacePath, root => HubRaceBuilder.DrawCard(root.GetComponent<HubRaceHud>().Card));
        Debug.Log("Build Level List:\n" + result);
        return result;
    }

    private static string Change(string path, System.Action<GameObject> draw)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            draw(root);
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved) Debug.LogError("Build Level List: could not save " + path);
            return (saved ? "saved: " : "NOT SAVED: ") + path + "\n";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) return "Close the open prefab first.";

        GameObject list = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        LevelSelectTerminal terminal = list != null ? list.GetComponent<LevelSelectTerminal>() : null;
        if (terminal == null || terminal.Panel == null) return "No LevelSelectTerminal with a Panel in " + PrefabPath;
        GameObject unlock = AssetDatabase.LoadAssetAtPath<GameObject>(UnlockPath);
        if (unlock == null || unlock.GetComponentInChildren<HubUnlockText>(true) == null) return "No HubUnlockText in " + UnlockPath;
        GameObject race = AssetDatabase.LoadAssetAtPath<GameObject>(RacePath);
        HubRaceHud hud = race != null ? race.GetComponent<HubRaceHud>() : null;
        if (hud == null || hud.Card == null) return "No HubRaceHud with a Card in " + RacePath + ". Run Elemento > Hub > Build Races first.";
        return ArtProblem();
    }

    // ------------------------------------------------------------------
    // SHARED WITH THE CARDS (HubUnlockBuilder, HubRaceBuilder)
    // ------------------------------------------------------------------
    internal static string ArtProblem()
    {
        foreach (string path in new[] { TitleFontPath, TextFontPath, MonoFontPath, BoxPath, TitleGlowPath, SlatePath })
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return "Not found: " + path;
        return null;
    }

    internal static TMP_FontAsset TitleFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
    internal static TMP_FontAsset TextFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextFontPath);
    internal static TMP_FontAsset MonoFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MonoFontPath);
    internal static Material TitleGlow => AssetDatabase.LoadAssetAtPath<Material>(TitleGlowPath);

    // the dark screen of a frame: the shader draws the frame, its corners and the grid (HubSlateLook sends the sizes).
    // around = how much bigger it is on each side, for the light of the frame
    internal static Image AddSlate(Transform frame, float around)
    {
        RectTransform rect = Stretch("Slate", frame);
        rect.sizeDelta = Vector2.one * around * 2f;
        Image slate = rect.gameObject.AddComponent<Image>();
        slate.material = AssetDatabase.LoadAssetAtPath<Material>(SlatePath);
        slate.raycastTarget = false;
        return slate;
    }

    // the box of a selected line: a fill and a thin border. They take the color of the world
    internal static Graphic[] AddBox(Transform parent, float fillAlpha)
    {
        Image fill = Stretch(LevelRow.FillName, parent).gameObject.AddComponent<Image>();
        fill.color = new Color(Accent.r, Accent.g, Accent.b, fillAlpha);
        fill.raycastTarget = false;

        Image border = Stretch("Border", parent).gameObject.AddComponent<Image>();
        border.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BoxPath);
        border.type = Image.Type.Sliced;
        border.fillCenter = false;
        border.color = Accent;
        border.raycastTarget = false;
        return new Graphic[] { fill, border };
    }

    // ------------------------------------------------------------------
    // THE LEVEL LIST
    // ------------------------------------------------------------------
    // the terminal of the open prefab
    internal static void DrawList(LevelSelectTerminal terminal)
    {
        s_title = TitleFont;
        s_text = TextFont;
        s_mono = MonoFont;
        s_titleGlow = TitleGlow;

        Transform panel = terminal.Panel.transform;
        Transform oldText = panel.Find(OldTextName);
        if (oldText != null) oldText.gameObject.SetActive(false);
        SkinShopBuilder.Remove(panel, RootName);
        SkinShopBuilder.Remove(terminal.transform, ArrivalName);

        // the panel: full screen. The slate draws the dark screen, the Image only stops the mouse
        RectTransform panelRect = (RectTransform)panel;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(-PanelMargin * 2f, -PanelMargin * 2f);
        Image panelImage = panel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.color = Color.clear;
            panelImage.raycastTarget = true;
        }

        if (terminal.Slate == null) FirstLook(terminal);
        s_tinted = new List<Graphic>();
        BuildScreen(terminal, panel, terminal.VisibleRows / 2 * 2 + 1 + PoolExtra);
        BuildArrival(terminal, terminal.transform);
        terminal.PanelImage = panelImage;
        terminal.Tinted = s_tinted.ToArray();
        if (!Application.isPlaying) terminal.Panel.SetActive(false);   // not in the way in the Game view
        EditorUtility.SetDirty(terminal);
    }

    // only the first time on the slate: these values have a new meaning or a new font. After that they belong to the user
    private static void FirstLook(LevelSelectTerminal terminal)
    {
        terminal.NormalSize = 34f;
        terminal.FocusWhiten = 1f;
        terminal.TitleGlowAlpha = 0.75f;
        terminal.FrameFillAlpha = 0.06f;
        terminal.HaloAlpha = 0.015f;
    }

    // ------------------------------------------------------------------
    // THE SCREEN
    // ------------------------------------------------------------------
    private static void BuildScreen(LevelSelectTerminal terminal, Transform panel, int pool)
    {
        RectTransform root = Stretch(RootName, panel);
        terminal.Slate = AddSlate(root, PanelMargin);

        // all the texts and rows: the terminal makes it smaller on a narrow screen
        RectTransform content = Node("Content", root, Vector2.zero, new Vector2(1920f - PanelMargin * 2f, 1080f - PanelMargin * 2f));
        terminal.Content = content;

        // extra dark band behind the list: nothing bright (a portal) sits behind the text.
        // The RectMask2D softness fades its edges; the band itself is a plain black Image.
        RectTransform bandArea = Node("Band", content, BandCenter, BandSize);
        RectMask2D mask = bandArea.gameObject.AddComponent<RectMask2D>();
        mask.softness = BandSoftness;
        Image band = MakeGraphic<Image>("Shade", bandArea, Vector2.zero, Vector2.zero);
        band.rectTransform.anchorMin = Vector2.zero;
        band.rectTransform.anchorMax = Vector2.one;
        band.color = new Color(0f, 0f, 0f, terminal.BandAlpha);
        terminal.Band = band;

        // header, top-left, and the folder of the world in the right corner
        terminal.AlertText = Text("Alert", content, new Vector2(Left, 455f), new Vector2(620f, 34f), s_mono, 22f, TextAlignmentOptions.Left);
        terminal.AlertText.characterSpacing = 14f;
        terminal.AlertText.text = "SYSTEM ALERT // 001";
        terminal.PathText = Text("Path", content, new Vector2(Left + LineWidth - 620f, 455f), new Vector2(620f, 34f), s_mono, 22f, TextAlignmentOptions.Right);
        terminal.PathText.characterSpacing = 6f;
        terminal.PathText.text = "C:\\HEATSINK";

        terminal.TitleText = Text("Title", content, new Vector2(Left - 4f, 375f), new Vector2(1300f, 112f), s_title, 88f, TextAlignmentOptions.Left, Color.white);
        terminal.TitleText.enableAutoSizing = true;
        terminal.TitleText.fontSizeMin = 40f;
        terminal.TitleText.fontSizeMax = 88f;
        terminal.TitleText.fontSharedMaterial = s_titleGlow;
        terminal.TitleText.characterSpacing = 5f;
        terminal.TitleText.text = "MELTDOWN";

        terminal.SubtitleText = Text("Subtitle", content, new Vector2(Left, 302f), new Vector2(1300f, 50f), s_text, 40f, TextAlignmentOptions.Left, Ink);
        terminal.SubtitleText.characterSpacing = 6f;
        terminal.SubtitleText.text = "// THERMAL PROTECTION FAILURE";

        Line("TopLine", content, new Vector2(Left, 262f), new Vector2(LineWidth, 2f), 0.6f);

        // the marks of the worlds: only shown once 2 worlds are reached
        RectTransform bar = Node("WorldBar", content, new Vector2(WorldBarX, WorldBarY), new Vector2(480f, 34f));
        terminal.WorldBar = bar.gameObject;
        terminal.PreviousHint = Label("Previous", bar, new Vector2(-220f, 0f), 110f, "[Q]", TextAlignmentOptions.Right, Accent);
        terminal.NextHint = Label("Next", bar, new Vector2(110f, 0f), 110f, "[E]", TextAlignmentOptions.Left, Accent);
        terminal.WorldMarks = new SectorMarks[WorldCount];
        for (int i = 0; i < WorldCount; i++)
            terminal.WorldMarks[i] = Marks("World" + i, bar, new Vector2((i - (WorldCount - 1) * 0.5f) * 36f, 0f), SectorMarks.MarkShape.Square, 1, 15f);

        // all that a world shows only once it is reached
        RectTransform reached = Stretch("ReachedOnly", content);
        terminal.ReachedOnly = reached.gameObject;

        // column labels
        Label("LabelLevel", reached, new Vector2(NameLeft, LabelsY), 200f, "LEVEL", TextAlignmentOptions.Left);
        Label("LabelChips", reached, new Vector2(ChipsX - 80f, LabelsY), 160f, "CHIPS", TextAlignmentOptions.Center);
        Label("LabelDiamonds", reached, new Vector2(DiamondsX - 80f, LabelsY), 160f, "DIAMONDS", TextAlignmentOptions.Center);
        Label("LabelAtom", reached, new Vector2(AtomX - 60f, LabelsY), 120f, "ATOM", TextAlignmentOptions.Center);
        Label("LabelBest", reached, new Vector2(BestX, LabelsY), 160f, "BEST", TextAlignmentOptions.Left);

        // the part that slides sideways when the world changes: the hints and the rows
        RectTransform area = Stretch("ListArea", reached);
        terminal.ListArea = area;
        terminal.ListGroup = area.gameObject.AddComponent<CanvasGroup>();
        terminal.ListGroup.blocksRaycasts = false;
        terminal.ListGroup.interactable = false;

        // the hints start where the level names start
        terminal.MoreAbove = Label("MoreAbove", area, new Vector2(NameLeft, MoreAboveY), 300f, "... more above", TextAlignmentOptions.Left, Faint);
        terminal.MoreBelow = Label("MoreBelow", area, new Vector2(NameLeft, MoreBelowY), 300f, "... more below", TextAlignmentOptions.Left, Faint);

        // the rows: small ones first, the big one on top of them
        RectTransform rows = Stretch("Rows", area);
        terminal.Rows = new LevelRow[pool];
        for (int i = 0; i < pool; i++)
            terminal.Rows[i] = CompactRow("Row" + i.ToString("00"), rows, terminal);

        terminal.Focus = FocusRow("Focus", area, terminal);

        // footer, bottom-left
        Line("BottomLine", content, new Vector2(Left, -334f), new Vector2(LineWidth, 2f), 0.6f);
        terminal.StatusText = Text("Status", content, new Vector2(Left, -380f), new Vector2(1000f, 46f), s_text, 36f, TextAlignmentOptions.Left);
        terminal.StatusText.characterSpacing = 5f;
        terminal.StatusText.text = "PROCESS STATUS: CRITICAL";
        terminal.KeysText = Text("Keys", content, new Vector2(Left, -432f), new Vector2(1400f, 40f), s_text, 29f, TextAlignmentOptions.Left, Ink);
        terminal.KeysText.characterSpacing = 5f;
        terminal.KeysText.text = "[ENTER] EXECUTE     [ESC] BACK";

        // world totals, bottom-right
        Text("TotalsLabel", reached, new Vector2(560f, -355f), new Vector2(320f, 24f), s_mono, 18f, TextAlignmentOptions.Left).text = "WORLD TOTALS";
        terminal.ChipsTotal = Total("Chips", reached, -384f, out terminal.ChipsBar, SectorMarks.MarkShape.Chip, null);
        terminal.DiamondsTotal = Total("Diamonds", reached, -420f, out terminal.DiamondsBar, SectorMarks.MarkShape.Diamond, null);
        terminal.AtomsTotal = Total("Atoms", reached, -456f, out terminal.AtomsBar, SectorMarks.MarkShape.Square, terminal);

        // on top of everything: the color of the new world washes over the screen
        Image wash = MakeGraphic<Image>("Wash", root, Vector2.zero, Vector2.zero);
        wash.rectTransform.anchorMin = Vector2.zero;
        wash.rectTransform.anchorMax = Vector2.one;
        wash.color = new Color(Accent.r, Accent.g, Accent.b, 0f);
        wash.enabled = false;
        terminal.Wash = wash;
    }

    // the title of the world, in the upper middle of the screen after a trip. Outside the panel: the list is closed then.
    private static void BuildArrival(LevelSelectTerminal terminal, Transform canvas)
    {
        RectTransform rect = Node(ArrivalName, canvas, new Vector2(0f, 250f), new Vector2(1400f, 120f));
        terminal.ArrivalGroup = rect.gameObject.AddComponent<CanvasGroup>();
        terminal.ArrivalGroup.blocksRaycasts = false;
        terminal.ArrivalGroup.interactable = false;

        // a soft dark band behind it (made like the band of the list): readable over a lit portal. It fades with the title.
        RectTransform bandArea = Node("Band", rect, Vector2.zero, ArrivalBandSize);
        bandArea.gameObject.AddComponent<RectMask2D>().softness = ArrivalBandSoftness;
        Image band = MakeGraphic<Image>("Shade", bandArea, Vector2.zero, Vector2.zero);
        band.rectTransform.anchorMin = Vector2.zero;
        band.rectTransform.anchorMax = Vector2.one;
        band.color = new Color(0f, 0f, 0f, 0.75f);

        // the thin frame: the terminal gives it the width of the word
        terminal.ArrivalSlate = AddSlate(Node("Frame", rect, Vector2.zero, new Vector2(900f, 136f)), 70f);

        TMP_Text title = Text("Title", rect, new Vector2(-600f, 0f), new Vector2(1200f, 110f), s_title, 84f, TextAlignmentOptions.Center, Color.white);
        title.enableAutoSizing = true;
        title.fontSizeMin = 40f;
        title.fontSizeMax = 84f;
        title.fontSharedMaterial = s_titleGlow;
        title.characterSpacing = 5f;
        title.text = "MELTDOWN";
        terminal.ArrivalText = title;
        rect.gameObject.SetActive(false);
    }

    private static TMP_Text Total(string name, Transform parent, float y, out RectTransform fill,
                                  SectorMarks.MarkShape shape, LevelSelectTerminal atomOwner)
    {
        RectTransform node = Node(name + "Total", parent, new Vector2(720f, y), new Vector2(320f, 36f));

        if (atomOwner != null)
        {
            atomOwner.AtomsIcon = Atom("Icon", node, new Vector2(-145f, 0f), 30f);
        }
        else
        {
            SectorMarks icon = Marks("Icon", node, new Vector2(-145f, 0f), shape, 1, shape == SectorMarks.MarkShape.Chip ? 24f : 21f);
            icon.Filled = 1;
            s_tinted.Add(icon);
        }

        TMP_Text text = Text("Count", node, new Vector2(-116f, 0f), new Vector2(140f, 34f), s_mono, 24f, TextAlignmentOptions.Left, Ink);
        text.text = "0<alpha=#80> / 0";

        // the bar: a faint track and a bright part whose right edge follows the total
        RectTransform track = Node("Bar", node, new Vector2(91f, 0f), new Vector2(130f, 6f));
        Image back = track.gameObject.AddComponent<Image>();
        back.color = new Color(Accent.r, Accent.g, Accent.b, 0.18f);
        back.raycastTarget = false;
        s_tinted.Add(back);

        fill = Stretch("Fill", track);
        fill.anchorMax = new Vector2(0f, 1f);
        Image bright = fill.gameObject.AddComponent<Image>();
        bright.color = Accent;
        bright.raycastTarget = false;
        s_tinted.Add(bright);
        return text;
    }

    // ------------------------------------------------------------------
    // ROWS
    // ------------------------------------------------------------------
    private static LevelRow CompactRow(string name, Transform parent, LevelSelectTerminal terminal)
    {
        LevelRow row = Row(name, parent, terminal, terminal.RowPitch);
        row.Expanded = false;
        row.NameMaxWidth = ChipsX - 90f - NameLeft;
        row.NameMinSize = 20f;

        float size = terminal.NormalSize;
        row.Name = Text("Name", row.Rect, new Vector2(NameLeft, 0f), new Vector2(row.NameMaxWidth, size + 12f), s_text, size, TextAlignmentOptions.Left, Ink);
        row.Name.characterSpacing = 2f;
        row.Name.text = "C:\\HEATSINK\\01";
        row.Tag = Text("Tag", row.Rect, new Vector2(ChipsX - 46f, 0f), new Vector2(320f, 30f), s_mono, 23f, TextAlignmentOptions.Left, Ink);
        row.Tag.text = LevelRow.LockedTag;

        row.Chips = Marks("Chips", row.Rect, new Vector2(ChipsX, 0f), SectorMarks.MarkShape.Chip, 3, 24f, 34f, 2.2f);
        row.Diamonds = Marks("Diamonds", row.Rect, new Vector2(DiamondsX, 0f), SectorMarks.MarkShape.Diamond, 3, 22f, 31f, 2f);
        row.Atom = Atom("Atom", row.Rect, new Vector2(AtomX, 0f), 34f);
        row.Time = Text("Time", row.Rect, new Vector2(BestX, 0f), new Vector2(180f, 32f), s_mono, 25f, TextAlignmentOptions.Left, Ink);
        row.Time.text = "-:--.--";
        row.Alert = Text("Alert", row.Rect, new Vector2(BestX + 170f, 0f), new Vector2(130f, 26f), s_mono, 18f, TextAlignmentOptions.Left, Ink);
        row.Alert.text = LevelRow.AlertTag;
        return row;
    }

    private static LevelRow FocusRow(string name, Transform parent, LevelSelectTerminal terminal)
    {
        LevelRow row = Row(name, parent, terminal, terminal.FocusPitch);
        row.Expanded = true;
        row.NameMaxWidth = ChipsX - 90f - FocusNameLeft;   // stays left of the CHIPS column
        row.NameMinSize = 30f;
        List<Graphic> accents = new List<Graphic>();
        float middle = FrameLeft + FrameWidth * 0.5f;

        // soft halo behind the whole row (the UI glow: overlay canvases get no Bloom)
        CoreChipGraphic halo = MakeGraphic<CoreChipGraphic>("Halo", row.Rect, new Vector2(middle, 0f), new Vector2(FrameWidth, 160f));
        halo.Shape = CoreChipGraphic.ChipShape.Glow;
        halo.GlowSize = new Vector2(FrameWidth, 130f);
        halo.GlowCore = 0.2f;
        halo.color = new Color(Accent.r, Accent.g, Accent.b, terminal.HaloAlpha);
        accents.Add(halo);

        // one box around the whole line
        accents.AddRange(AddBox(Node("Box", row.Rect, new Vector2(middle, 0f), new Vector2(FrameWidth, 82f)), terminal.FrameFillAlpha));

        row.Caret = Text("Caret", row.Rect, new Vector2(FrameLeft + 18f, 1f), new Vector2(30f, 60f), s_text, 36f, TextAlignmentOptions.Left, Ink);
        row.Caret.text = ">";

        row.Name = Text("Name", row.Rect, new Vector2(FocusNameLeft, 0f), new Vector2(row.NameMaxWidth, 74f), s_text,
                        terminal.FocusSize, TextAlignmentOptions.Left, Ink);
        row.Name.text = "C:\\HEATSINK\\01";

        row.Tag = Text("Tag", row.Rect, new Vector2(ChipsX - 62f, 0f), new Vector2(360f, 44f), s_mono, 32f, TextAlignmentOptions.Left, Ink);
        row.Tag.text = LevelRow.LockedTag;

        row.Chips = Marks("Chips", row.Rect, new Vector2(ChipsX, 0f), SectorMarks.MarkShape.Chip, 3, 33f, 46f, 3f);
        row.Diamonds = Marks("Diamonds", row.Rect, new Vector2(DiamondsX, 0f), SectorMarks.MarkShape.Diamond, 3, 30f, 41f, 2.6f);
        row.Atom = Atom("Atom", row.Rect, new Vector2(AtomX, 0f), 50f);
        row.Time = Text("Time", row.Rect, new Vector2(BestX, 0f), new Vector2(200f, 48f), s_mono, 38f, TextAlignmentOptions.Left, Ink);
        row.Time.text = "-:--.--";
        row.Alert = Text("Alert", row.Rect, new Vector2(BestX + 205f, 0f), new Vector2(130f, 30f), s_mono, 22f, TextAlignmentOptions.Left, Ink);
        row.Alert.text = LevelRow.AlertTag;

        row.Accents = accents.ToArray();
        return row;
    }

    private static LevelRow Row(string name, Transform parent, LevelSelectTerminal terminal, float height)
    {
        RectTransform rect = Node(name, parent, new Vector2(0f, terminal.ListCenterY), new Vector2(1840f, height));
        LevelRow row = rect.gameObject.AddComponent<LevelRow>();
        row.Rect = rect;
        row.Group = rect.gameObject.AddComponent<CanvasGroup>();
        row.Group.blocksRaycasts = false;
        row.Group.interactable = false;
        return row;
    }

    // ------------------------------------------------------------------
    // SMALL HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Node(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;   // UI
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Stretch(string name, Transform parent)
    {
        RectTransform rect = Node(name, parent, Vector2.zero, Vector2.zero);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        return rect;
    }

    private static T MakeGraphic<T>(string name, Transform parent, Vector2 position, Vector2 size) where T : Graphic
    {
        RectTransform rect = Node(name, parent, position, size);
        rect.gameObject.AddComponent<CanvasRenderer>();
        T graphic = rect.gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    // left-pivot text: position = its left middle
    private static TMP_Text Text(string name, Transform parent, Vector2 leftMiddle, Vector2 size, TMP_FontAsset font,
                                 float fontSize, TextAlignmentOptions align, Color? color = null)
    {
        RectTransform rect = Node(name, parent, leftMiddle, size);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = leftMiddle;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = true;
        text.parseCtrlCharacters = false;   // keeps "\" in C:\FIRE
        text.raycastTarget = false;
        text.color = color ?? Accent;
        if (color == null) s_tinted.Add(text);
        return text;
    }

    private static TMP_Text Label(string name, Transform parent, Vector2 leftMiddle, float width, string words, TextAlignmentOptions align,
                                  Color? color = null)
    {
        TMP_Text text = Text(name, parent, leftMiddle, new Vector2(width, 28f), s_mono, 20f, align, color);
        text.characterSpacing = 10f;
        text.text = words;
        return text;
    }

    // a thin accent bar; position = its left middle
    private static Image Line(string name, Transform parent, Vector2 leftMiddle, Vector2 size, float alpha, bool tinted = true)
    {
        Image image = MakeGraphic<Image>(name, parent, leftMiddle, size);
        image.rectTransform.pivot = new Vector2(0f, 0.5f);
        image.rectTransform.anchoredPosition = leftMiddle;
        image.color = new Color(Accent.r, Accent.g, Accent.b, alpha);
        if (tinted) s_tinted.Add(image);
        return image;
    }

    private static SectorMarks Marks(string name, Transform parent, Vector2 position, SectorMarks.MarkShape shape, int count,
                                     float size, float spacing = 30f, float lineWidth = 2f)
    {
        SectorMarks marks = MakeGraphic<SectorMarks>(name, parent, position, new Vector2(spacing * count, size * 1.6f));
        marks.Shape = shape;
        marks.Count = count;
        marks.Filled = 0;
        marks.Size = size;
        marks.Spacing = spacing;
        marks.LineWidth = lineWidth;
        marks.MissingAlpha = MarksMissingAlpha;   // missing chips and diamonds stay readable
        marks.color = Ink;
        return marks;
    }

    private static ProgressIconGraphic Atom(string name, Transform parent, Vector2 position, float size)
    {
        ProgressIconGraphic atom = MakeGraphic<ProgressIconGraphic>(name, parent, position, new Vector2(size, size));
        atom.color = Accent;
        return atom;
    }

    // ------------------------------------------------------------------
    // REFRESH ATOM LIST
    // ------------------------------------------------------------------
    private struct Scan
    {
        public WorldData World;
        public List<int> Levels;        // 0-based
        public List<string> Paths;
    }

    [MenuItem("Elemento/Level/Refresh Atom List")]
    public static void RefreshAtoms()
    {
        RunAtoms(true);
    }

    public static string RefreshAfterUserOk()
    {
        return RunAtoms(false);
    }

    // the list of what the menu would read and change, without doing it
    public static string DescribeAtomRefresh()
    {
        return Describe(FindScans());
    }

    private static string RunAtoms(bool ask)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            const string playing = "Stop Play mode first.";
            if (ask) EditorUtility.DisplayDialog("Refresh Atom List", playing, "OK");
            return playing;
        }

        List<Scan> scans = FindScans();
        string plan = Describe(scans);

        if (ask && !EditorUtility.DisplayDialog("Refresh Atom List", plan, "Refresh", "Cancel"))
            return "Cancelled.";
        if (!ask) Debug.Log("Refresh Atom List (confirmed by the user in the chat):\n" + plan);

        StringBuilder report = new StringBuilder();

        foreach (Scan scan in scans)
        {
            List<WorldData.AtomEntry> found = new List<WorldData.AtomEntry>();

            for (int i = 0; i < scan.Levels.Count; i++)
            {
                int level = scan.Levels[i];
                foreach (int note in ReadAtoms(scan.Paths[i]))
                {
                    found.Add(new WorldData.AtomEntry { Level = level + 1, NoteNumber = note });
                    if (level == scan.World.LevelCount - 1)
                        report.Append("WARNING: ").Append(scan.World.SceneName(level)).Append(" is the last (boss) level and still holds an Atom (note ")
                              .Append(note).Append(").\n");
                }
            }

            bool changed = Write(scan.World, found);
            report.Append(scan.World.name).Append(changed ? " CHANGED: " : " unchanged: ");
            if (found.Count == 0) report.Append("no atom");
            foreach (WorldData.AtomEntry entry in found)
                report.Append("level ").Append(entry.Level).Append(" -> note ").Append(entry.NoteNumber).Append("  ");
            report.Append('\n');
        }

        AssetDatabase.SaveAssets();
        string result = "Refresh Atom List:\n" + report;
        Debug.Log(result);
        if (ask) EditorUtility.DisplayDialog("Refresh Atom List", report.ToString(), "OK");
        return result;
    }

    private static List<Scan> FindScans()
    {
        List<Scan> scans = new List<Scan>();

        foreach (string guid in AssetDatabase.FindAssets("t:WorldData"))
        {
            WorldData world = AssetDatabase.LoadAssetAtPath<WorldData>(AssetDatabase.GUIDToAssetPath(guid));
            if (world == null) continue;

            Scan scan = new Scan { World = world, Levels = new List<int>(), Paths = new List<string>() };
            for (int i = 0; i < world.LevelCount; i++)
            {
                string path = ScenePath(world.SceneName(i));
                if (path == null) continue;
                scan.Levels.Add(i);
                scan.Paths.Add(path);
            }

            scans.Add(scan);
        }

        return scans;
    }

    private static string Describe(List<Scan> scans)
    {
        StringBuilder text = new StringBuilder("Opens these scenes ADDITIVELY to read their Atoms (never saved, closed again):\n");

        foreach (Scan scan in scans)
        {
            text.Append("- ").Append(scan.World.name).Append(": ");
            if (scan.Paths.Count == 0) text.Append("no scene exists");
            else text.Append(scan.Paths.Count).Append(" scenes (").Append(scan.World.SceneName(scan.Levels[0])).Append(" ... ")
                     .Append(scan.World.SceneName(scan.Levels[scan.Levels.Count - 1])).Append(')');
            text.Append('\n');
        }

        text.Append("\nThen writes World > Atoms (only this list) in:\n");
        foreach (Scan scan in scans)
            text.Append("- ").Append(AssetDatabase.GetAssetPath(scan.World)).Append('\n');
        text.Append("A world whose list does not change is not saved.");
        return text.ToString();
    }

    private static string ScenePath(string sceneName)
    {
        foreach (string guid in AssetDatabase.FindAssets(sceneName + " t:Scene"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName) return path;
        }

        return null;
    }

    private static List<int> ReadAtoms(string path)
    {
        List<int> notes = new List<int>();
        Scene scene = SceneManager.GetSceneByPath(path);
        bool wasOpen = scene.IsValid() && scene.isLoaded;

        if (!wasOpen)
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

        try
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Atom atom in root.GetComponentsInChildren<Atom>(true))
                    notes.Add(atom.NoteNumber);
            }
        }
        finally
        {
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        notes.Sort();
        return notes;
    }

    private static bool Write(WorldData world, List<WorldData.AtomEntry> found)
    {
        SerializedObject data = new SerializedObject(world);
        SerializedProperty list = data.FindProperty("Atoms");

        bool same = list.arraySize == found.Count;
        for (int i = 0; same && i < found.Count; i++)
        {
            SerializedProperty item = list.GetArrayElementAtIndex(i);
            same = item.FindPropertyRelative("Level").intValue == found[i].Level
                   && item.FindPropertyRelative("NoteNumber").intValue == found[i].NoteNumber;
        }

        if (same) return false;

        list.arraySize = found.Count;
        for (int i = 0; i < found.Count; i++)
        {
            SerializedProperty item = list.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("Level").intValue = found[i].Level;
            item.FindPropertyRelative("NoteNumber").intValue = found[i].NoteNumber;
        }

        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(world);
        return true;
    }
}
#endif
