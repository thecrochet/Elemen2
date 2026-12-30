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
//   Rebuilds the drawing of TerminalCanvas.prefab: header, column labels, pooled rows, the big selected row, footer, totals.
//   Icons are drawn by code (SectorMarks, ProgressIconGraphic, CoreChipGraphic): no picture, no new material.
//   It lists what it changes and asks first. Rebuilding only replaces its own "LevelList" object.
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

    private const string TitleFontPath = "Assets/ART/Fonts/TMP/Montserrat_Bold_SDF.asset";
    private const string TitleGlowPath = "Assets/ART/Fonts/TMP/Montserrat_Bold_SDF - Alert Glow.mat";
    private const string TextFontPath = "Assets/ART/Fonts/TMP/Montserrat_Medium_SDF.asset";
    private const string TextGlowPath = "Assets/ART/Fonts/TMP/Montserrat_Medium_SDF - Alert Glow.mat";
    private const string MonoFontPath = "Assets/ART/Fonts/TMP/ShareTechMono_SDF.asset";

    // layout, in canvas units (1920 x 1080, 0,0 = middle of the screen)
    private const float PanelMargin = 36f;
    private const float Left = -876f;          // header and footer start
    private const float FrameLeft = -880f;     // left edge of the selected row's frame
    private const float NameLeft = -858f;      // every level name starts here (inside the frame), like the hints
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

    private static readonly Color PanelColor = new Color(0.008f, 0.01f, 0.018f, 0.94f);
    private static readonly Color Ink = new Color(0.92f, 0.93f, 0.95f, 1f);
    private static readonly Color Faint = new Color(0.85f, 0.87f, 0.9f, 0.55f);
    private static readonly Color LabelColor = new Color(0.88f, 0.9f, 0.93f, 0.85f);
    private const float MarksMissingAlpha = 0.8f;
    // the marks of the worlds, on the row of the alert line
    private const float WorldBarX = -230f;
    private const float WorldBarY = 455f;
    private const int WorldCount = 5;
    private const string ArrivalName = "ArrivalTitle";
    private static readonly Vector2 ArrivalBandSize = new Vector2(1500f, 190f);
    private static readonly Vector2Int ArrivalBandSoftness = new Vector2Int(380, 60);

    private static readonly Color Accent = new Color(1f, 0.45f, 0.25f, 1f);   // replaced by the world color at runtime

    private static TMP_FontAsset s_title, s_text, s_mono;
    private static Material s_titleGlow, s_textGlow;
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
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (contents == null) return Fail(ask, "Can't open " + PrefabPath + ".");

        try
        {
            return BuildInside(contents, ask);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static string Fail(bool ask, string message)
    {
        if (ask) EditorUtility.DisplayDialog("Build Level List", message, "OK");
        else Debug.LogWarning("Build Level List: " + message);
        return message;
    }

    private static string BuildInside(GameObject contents, bool ask)
    {
        LevelSelectTerminal terminal = contents.GetComponent<LevelSelectTerminal>();
        s_title = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        s_text = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextFontPath);
        s_mono = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MonoFontPath);
        s_titleGlow = AssetDatabase.LoadAssetAtPath<Material>(TitleGlowPath);
        s_textGlow = AssetDatabase.LoadAssetAtPath<Material>(TextGlowPath);

        if (terminal == null || terminal.Panel == null)
            return Fail(ask, "TerminalCanvas has no LevelSelectTerminal with a Panel.");
        if (s_title == null || s_text == null || s_mono == null || s_titleGlow == null || s_textGlow == null)
            return Fail(ask, "A font or glow material is missing: Montserrat_Bold_SDF, Montserrat_Medium_SDF, ShareTechMono_SDF and their Alert Glow materials.");

        Transform panel = terminal.Panel.transform;
        Transform existing = panel.Find(RootName);
        Transform oldText = panel.Find(OldTextName);
        int pool = 9 + PoolExtra;   // VisibleRows is set to 9 below

        StringBuilder list = new StringBuilder();
        list.Append("In ").Append(PrefabPath).Append(":\n");
        list.Append("- Panel: full screen minus ").Append(PanelMargin).Append(" px, near black (alpha ").Append(PanelColor.a).Append(")\n");
        list.Append("- LevelSelectTerminal look values: rows 9, panel 0.94, band 0.85, min row brightness 0.45, brighter locked color, sharp glows\n");
        if (oldText != null) list.Append("- ").Append(OldTextName).Append(": set INACTIVE (kept, not deleted)\n");
        if (existing != null) list.Append("- DELETE the old ").Append(RootName).Append(" (built by this tool) and build it again\n");
        list.Append("- CREATE ").Append(RootName).Append(": panel brackets, Alert, Title (glow), Subtitle, lines, column labels,\n")
            .Append("    ... more above / below, ").Append(pool).Append(" small rows, the big Focus row (brackets, halo, glow),\n")
            .Append("    Status, Keys, world totals (Chips / Diamonds / Atoms with bars),\n")
            .Append("    the marks of the ").Append(WorldCount).Append(" worlds with their key hints, the color wash\n")
            .Append(contents.transform.Find(ArrivalName) != null ? "- DELETE and build again " : "- CREATE ")
            .Append(ArrivalName).Append(" (beside the panel): the world title shown after a trip, on a soft dark band\n")
            .Append("- Wire every slot of LevelSelectTerminal\n")
            .Append("- No material, texture or other asset is created. Fonts: Montserrat Bold / Medium, ShareTechMono.\n\n")
            .Append("The prefab is saved at once (use git to go back).");

        if (ask && !EditorUtility.DisplayDialog("Build Level List", list.ToString(), "Build", "Cancel"))
            return "Cancelled.";
        if (!ask) Debug.Log("Build Level List (confirmed by the user in the chat):\n" + list);

        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        Transform oldArrival = contents.transform.Find(ArrivalName);
        if (oldArrival != null) Object.DestroyImmediate(oldArrival.gameObject);
        if (oldText != null) oldText.gameObject.SetActive(false);

        // the panel: full screen, see-through
        RectTransform panelRect = (RectTransform)panel;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(-PanelMargin * 2f, -PanelMargin * 2f);
        Image panelImage = panel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.color = PanelColor;
            panelImage.raycastTarget = true;
        }

        ApplyLook(terminal);
        s_tinted = new List<Graphic>();
        BuildScreen(terminal, panel, pool);
        BuildArrival(terminal, contents.transform);
        terminal.PanelImage = panelImage;
        terminal.Tinted = s_tinted.ToArray();
        EditorUtility.SetDirty(terminal);

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);
        string result = saved ? "Build Level List: done, " + PrefabPath + " saved." : "Build Level List: the prefab could not be saved.";
        if (saved) Debug.Log(result);
        else Debug.LogWarning(result);
        return result;
    }

    // the readability values (same as the script defaults), so a rebuild keeps them
    private static void ApplyLook(LevelSelectTerminal terminal)
    {
        terminal.VisibleRows = 9;
        terminal.RowPitch = 48f;
        terminal.FocusPitch = 92f;
        terminal.ListCenterY = -50f;
        terminal.NormalSize = 30f;
        terminal.FocusSize = 52f;
        terminal.NormalColor = Ink;
        terminal.LockedColor = new Color(0.55f, 0.57f, 0.64f, 1f);
        terminal.PanelAlpha = PanelColor.a;
        terminal.BandAlpha = 0.85f;
        terminal.FadePerRow = 0.14f;
        terminal.MinAlpha = 0.45f;
        terminal.FocusWhiten = 0.55f;
        terminal.FocusGlowAlpha = 0.45f;
        terminal.FocusGlowDilate = 0.08f;
        terminal.FocusGlowSoftness = 0.4f;
        terminal.TitleGlowAlpha = 0.35f;
        terminal.TitleGlowDilate = 0.1f;
        terminal.TitleGlowSoftness = 0.6f;
        terminal.HaloAlpha = 0.05f;
        terminal.FrameFillAlpha = 0.03f;
    }

    // ------------------------------------------------------------------
    // THE SCREEN
    // ------------------------------------------------------------------
    private static void BuildScreen(LevelSelectTerminal terminal, Transform panel, int pool)
    {
        RectTransform root = Stretch(RootName, panel);

        // thin brackets in the 4 corners of the panel
        Brackets(root, 70f, 2f, 0.7f, 0f);

        // extra dark band behind the list: nothing bright (a portal) sits behind the text.
        // The RectMask2D softness fades its edges; the band itself is a plain black Image.
        RectTransform bandArea = Node("Band", root, BandCenter, BandSize);
        RectMask2D mask = bandArea.gameObject.AddComponent<RectMask2D>();
        mask.softness = BandSoftness;
        Image band = MakeGraphic<Image>("Shade", bandArea, Vector2.zero, Vector2.zero);
        band.rectTransform.anchorMin = Vector2.zero;
        band.rectTransform.anchorMax = Vector2.one;
        band.color = new Color(0f, 0f, 0f, 0.85f);
        terminal.Band = band;

        // header, top-left
        terminal.AlertText = Text("Alert", root, new Vector2(Left, 455f), new Vector2(900f, 34f), s_mono, 24f, TextAlignmentOptions.Left);
        terminal.AlertText.characterSpacing = 28f;
        terminal.AlertText.text = "SYSTEM ALERT // 001";
        Line("AlertLine", root, new Vector2(Left, 432f), new Vector2(110f, 3f), 1f);

        terminal.TitleText = Text("Title", root, new Vector2(Left - 4f, 375f), new Vector2(1300f, 112f), s_title, 88f, TextAlignmentOptions.Left);
        terminal.TitleText.enableAutoSizing = true;
        terminal.TitleText.fontSizeMin = 40f;
        terminal.TitleText.fontSizeMax = 88f;
        terminal.TitleText.fontSharedMaterial = s_titleGlow;
        terminal.TitleText.characterSpacing = 40f;
        terminal.TitleText.text = "OVERHEAT";

        terminal.SubtitleText = Text("Subtitle", root, new Vector2(Left, 302f), new Vector2(1300f, 46f), s_text, 36f, TextAlignmentOptions.Left);
        terminal.SubtitleText.text = "THERMAL PROTECTION FAILURE";

        Dashes("TopDashes", root, new Vector2(Left, 262f), 1060f);

        // the marks of the worlds: only shown once 2 worlds are reached
        RectTransform bar = Node("WorldBar", root, new Vector2(WorldBarX, WorldBarY), new Vector2(480f, 34f));
        terminal.WorldBar = bar.gameObject;
        terminal.PreviousHint = Label("Previous", bar, new Vector2(-220f, 0f), 110f, terminal.PreviousKeys, TextAlignmentOptions.Right, Ink);
        terminal.NextHint = Label("Next", bar, new Vector2(110f, 0f), 110f, terminal.NextKeys, TextAlignmentOptions.Left, Ink);
        terminal.WorldMarks = new SectorMarks[WorldCount];
        for (int i = 0; i < WorldCount; i++)
            terminal.WorldMarks[i] = Marks("World" + i, bar, new Vector2((i - (WorldCount - 1) * 0.5f) * 36f, 0f), SectorMarks.MarkShape.Square, 1, 15f);

        // all that a world shows only once it is reached
        RectTransform reached = Stretch("ReachedOnly", root);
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
        Dashes("BottomDashes", root, new Vector2(Left, -334f), 1060f);
        Line("StatusLine", root, new Vector2(Left, -356f), new Vector2(150f, 3f), 1f);
        terminal.StatusText = Text("Status", root, new Vector2(Left, -386f), new Vector2(1000f, 46f), s_text, 34f, TextAlignmentOptions.Left);
        terminal.StatusText.text = "PROCESS STATUS: CRITICAL";
        terminal.KeysText = Text("Keys", root, new Vector2(Left, -432f), new Vector2(1000f, 40f), s_text, 28f, TextAlignmentOptions.Left);
        terminal.KeysText.text = "ENTER / A = EXECUTE      ESC / B = BACK";

        // world totals, bottom-right
        Text("TotalsLabel", reached, new Vector2(560f, -350f), new Vector2(320f, 24f), s_mono, 18f, TextAlignmentOptions.Left, LabelColor).text = "WORLD TOTALS";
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

        TMP_Text title = Text("Title", rect, new Vector2(-700f, 0f), new Vector2(1400f, 110f), s_title, 84f, TextAlignmentOptions.Center, Ink);
        title.enableAutoSizing = true;
        title.fontSizeMin = 40f;
        title.fontSizeMax = 84f;
        title.fontSharedMaterial = s_titleGlow;
        title.characterSpacing = 40f;
        title.text = "OVERHEAT";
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
            SectorMarks icon = Marks("Icon", node, new Vector2(-145f, 0f), shape, 1, shape == SectorMarks.MarkShape.Chip ? 20f : 17f);
            icon.Filled = 1;
            s_tinted.Add(icon);
        }

        TMP_Text text = Text("Count", node, new Vector2(-120f, 0f), new Vector2(140f, 34f), s_text, 24f, TextAlignmentOptions.Left, Ink);
        text.text = "0<alpha=#80> / 0";

        // the bar: a faint track and a bright part whose right edge follows the total
        RectTransform track = Node("Bar", node, new Vector2(95f, 0f), new Vector2(130f, 4f));
        Image back = track.gameObject.AddComponent<Image>();
        back.color = new Color(Accent.r, Accent.g, Accent.b, 0.22f);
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
        RectTransform rect = Node(name, parent, new Vector2(0f, terminal.ListCenterY), new Vector2(1840f, terminal.RowPitch));
        LevelRow row = rect.gameObject.AddComponent<LevelRow>();
        row.Rect = rect;
        row.Group = rect.gameObject.AddComponent<CanvasGroup>();
        row.Group.blocksRaycasts = false;
        row.Group.interactable = false;
        row.Expanded = false;

        float size = terminal.NormalSize;
        row.Name = Text("Name", rect, new Vector2(NameLeft, 0f), new Vector2(680f, size + 12f), s_text, size, TextAlignmentOptions.Left, Ink);
        row.Name.text = "C:\\FIRE\\01";
        row.Tag = Text("Tag", rect, new Vector2(ChipsX - 70f, 0f), new Vector2(320f, 30f), s_text, 22f, TextAlignmentOptions.Left, Ink);
        row.Tag.text = LevelRow.LockedTag;

        row.Chips = Marks("Chips", rect, new Vector2(ChipsX - 48f, 0f), SectorMarks.MarkShape.Chip, 1, 22f, 30f, 2.4f);
        row.ChipCount = Text("ChipCount", rect, new Vector2(ChipsX - 28f, 0f), new Vector2(80f, 30f), s_text, 24f, TextAlignmentOptions.Left, Ink);
        row.ChipCount.text = "0/3";
        row.Diamonds = Marks("Diamonds", rect, new Vector2(DiamondsX - 46f, 0f), SectorMarks.MarkShape.Diamond, 1, 19f, 30f, 2.2f);
        row.DiamondCount = Text("DiamondCount", rect, new Vector2(DiamondsX - 28f, 0f), new Vector2(80f, 30f), s_text, 24f, TextAlignmentOptions.Left, Ink);
        row.DiamondCount.text = "0/3";
        row.Atom = Atom("Atom", rect, new Vector2(AtomX, 0f), 34f);
        row.Time = Text("Time", rect, new Vector2(BestX, 0f), new Vector2(180f, 32f), s_text, 26f, TextAlignmentOptions.Left, Ink);
        row.Time.text = "-:--.--";
        row.Alert = Text("Alert", rect, new Vector2(BestX + 170f, 0f), new Vector2(130f, 26f), s_mono, 18f, TextAlignmentOptions.Left, Ink);
        row.Alert.text = LevelRow.AlertTag;
        return row;
    }

    private static LevelRow FocusRow(string name, Transform parent, LevelSelectTerminal terminal)
    {
        RectTransform rect = Node(name, parent, new Vector2(0f, terminal.ListCenterY), new Vector2(1840f, terminal.FocusPitch));
        LevelRow row = rect.gameObject.AddComponent<LevelRow>();
        row.Rect = rect;
        row.Group = rect.gameObject.AddComponent<CanvasGroup>();
        row.Group.blocksRaycasts = false;
        row.Group.interactable = false;
        row.Expanded = true;
        List<Graphic> accents = new List<Graphic>();

        // soft halo behind the whole row (the UI glow: overlay canvases get no Bloom)
        CoreChipGraphic halo = MakeGraphic<CoreChipGraphic>("Halo", rect, new Vector2(-180f, 0f), new Vector2(1500f, 160f));
        halo.Shape = CoreChipGraphic.ChipShape.Glow;
        halo.GlowSize = new Vector2(1400f, 120f);
        halo.GlowCore = 0.2f;
        halo.color = new Color(Accent.r, Accent.g, Accent.b, 0.05f);
        accents.Add(halo);

        // the bracket frame around the name, with a faint fill. Pivot on its left edge: LevelRow sets its width to fit the name.
        const float padding = NameLeft - FrameLeft;
        RectTransform frame = Node(LevelRow.FrameName, rect, new Vector2(FrameLeft, 0f), new Vector2(400f, 82f));
        frame.pivot = new Vector2(0f, 0.5f);
        frame.anchoredPosition = new Vector2(FrameLeft, 0f);
        row.Frame = frame;
        row.FramePadding = padding;
        row.NameMaxWidth = ChipsX - 100f - NameLeft - padding;   // stays left of the CHIPS column
        row.NameMinSize = 34f;
        Image fill = frame.gameObject.AddComponent<Image>();
        fill.color = new Color(Accent.r, Accent.g, Accent.b, 0.03f);
        fill.raycastTarget = false;
        accents.Add(fill);
        accents.AddRange(Brackets(frame, 30f, 3f, 0.95f, 0f, false));

        // a thin line under the numbers, like the mockup
        accents.Add(Line("StatsLine", rect, new Vector2(ChipsX - 90f, -38f), new Vector2(BestX + 160f - (ChipsX - 90f), 2f), 0.4f, false));

        row.Caret = Text("Caret", rect, new Vector2(-925f, 2f), new Vector2(44f, 70f), s_text, terminal.FocusSize, TextAlignmentOptions.Center, Ink);
        row.Caret.text = ">";

        row.Name = Text("Name", rect, new Vector2(NameLeft, 0f), new Vector2(row.NameMaxWidth, 74f), s_text,
                        terminal.FocusSize, TextAlignmentOptions.Left, Ink);
        row.Name.fontSharedMaterial = s_textGlow;
        row.Name.enableAutoSizing = false;
        row.Name.fontSizeMax = terminal.FocusSize;
        row.Name.text = "C:\\FIRE\\01";

        row.Tag = Text("Tag", rect, new Vector2(ChipsX - 70f, 0f), new Vector2(360f, 44f), s_text, 30f, TextAlignmentOptions.Left, Ink);
        row.Tag.text = LevelRow.LockedTag;

        row.Chips = Marks("Chips", rect, new Vector2(ChipsX, 0f), SectorMarks.MarkShape.Chip, 3, 28f, 40f, 3f);
        row.Diamonds = Marks("Diamonds", rect, new Vector2(DiamondsX, 0f), SectorMarks.MarkShape.Diamond, 3, 22f, 36f, 2.6f);
        row.Atom = Atom("Atom", rect, new Vector2(AtomX, 0f), 54f);
        row.Time = Text("Time", rect, new Vector2(BestX, 0f), new Vector2(200f, 48f), s_text, 38f, TextAlignmentOptions.Left, Ink);
        row.Time.text = "-:--.--";
        row.Alert = Text("Alert", rect, new Vector2(BestX + 195f, 0f), new Vector2(140f, 30f), s_mono, 22f, TextAlignmentOptions.Left, Ink);
        row.Alert.text = LevelRow.AlertTag;

        row.Accents = accents.ToArray();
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
        TMP_Text text = Text(name, parent, leftMiddle, new Vector2(width, 28f), s_mono, 20f, align, color ?? LabelColor);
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

    private static void Dashes(string name, Transform parent, Vector2 leftMiddle, float width)
    {
        TMP_Text text = Text(name, parent, leftMiddle, new Vector2(width, 20f), s_mono, 18f, TextAlignmentOptions.Left);
        text.color = new Color(Accent.r, Accent.g, Accent.b, 0.45f);
        text.characterSpacing = 20f;
        text.text = new string('-', 62);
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

    // L-shaped corners inside a rect (corner anchors, so they follow its size)
    private static List<Graphic> Brackets(RectTransform parent, float length, float thickness, float alpha, float inset, bool tinted = true)
    {
        List<Graphic> made = new List<Graphic>();
        Color color = new Color(Accent.r, Accent.g, Accent.b, alpha);

        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 anchor = new Vector2(corner % 2, corner / 2);
            Vector2 inward = new Vector2(anchor.x < 0.5f ? 1f : -1f, anchor.y < 0.5f ? 1f : -1f);

            for (int arm = 0; arm < 2; arm++)
            {
                Image image = MakeGraphic<Image>("Bracket" + corner + (arm == 0 ? "H" : "V"), parent, Vector2.zero,
                                             arm == 0 ? new Vector2(length, thickness) : new Vector2(thickness, length));
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = anchor;
                rect.pivot = anchor;
                rect.anchoredPosition = inward * inset;
                image.color = color;
                made.Add(image);
                if (tinted) s_tinted.Add(image);
            }
        }

        return made;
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
