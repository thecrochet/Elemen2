using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build Level End Card
// Builds the level End Card (LevelEndCard) in the LevelUI prefab, so every level gets it through LevelCore.
// The look is the CINE3 title menu of the HUB: the EKA-87 frame (a copy of M_Title_Frame), Rajdhani SemiBold texts in
// cyan, solid cyan bar on the selected button, Montserrat corner label.
// It lists everything first and only works after you press Build.
// Safe to run again: it only deletes and rebuilds its own "EndCard" object (the material is made once, then kept).
public static class LevelEndCardBuilder
{
    private const string PrefabPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string RootName = "EndCard";
    private const string SourceFrame = "Assets/ART/Materials/Title/M_Title_Frame.mat";
    private const string MaterialFolder = "Assets/ART/Materials/UI";
    private const string FramePath = MaterialFolder + "/M_UI_EndCard_Frame.mat";
    private const string TextFontPath = "Assets/ART/Fonts/TMP/Rajdhani_SemiBold_SDF.asset";
    private const string NumberFontPath = "Assets/ART/Fonts/TMP/Montserrat_SemiBold_SDF.asset";
    private const string CornerMaterialPath = "Assets/ART/Materials/Title/M_Title_Corner_Glow.mat";
    private const int SortingOrder = 60;   // above the HUD (0) and the cabinet menu (50)

    private static readonly string[] ButtonLabels = { "NEXT LEVEL", "RESTART", "BACK TO HUB", "SAVE & RETURN TO MENU", "SAVE & QUIT" };
    private static readonly string[] ButtonNames = { "NextButton", "RestartButton", "HubButton", "MenuButton", "QuitButton" };
    private static readonly string[] MarkLabels = { "1 CHIP", "2 CHIPS", "3 CHIPS" };   // players say "Chips"

    // the title menu look (MainMenu in the HUB at runtime)
    private static readonly Color Cyan = new Color(0f, 0.898f, 1f, 1f);
    private static readonly Color Charcoal = new Color(0.094f, 0.106f, 0.11f, 1f);

    // layout (canvas units, 1 unit = 1 px at 1080p): left column = time + chip, right column = timeline + buttons,
    // top corners = level name + Atom icon (left), Diamond icons (right)
    private const float LeftX = -400f;
    private const float RightX = 400f;
    private const float ChipScale = 2.4f;   // 132 px HUD chip -> about 317 px
    private const float BarWidth = 640f;
    private const float TimelineY = 175f;
    private const float AtomSize = 60f;     // was 40 (END1b: 1.5x)
    private const float DiamondSize = 32f;  // was 14 (END1b, user: 32 so it matches the 60 px atom)
    private const float DiamondSpacing = 46f;
    private static readonly Vector2 AtomPosition = new Vector2(-765f, 345f);      // under the Corner label
    private static readonly Vector2 DiamondsRight = new Vector2(790f, 410f);      // the right end of the Diamond row

    private static TMP_FontAsset s_text;
    private static TMP_FontAsset s_numbers;
    private static Material s_cornerMat;

    [MenuItem("Elemento/UI/Build Level End Card")]
    public static void Build()
    {
        Run(true);
    }

    // For the agent tools only, AFTER the user has read the same list in the chat and said OK
    // (a dialog would block the command line). The menu above always asks.
    public static void BuildAfterUserOk()
    {
        Run(false);
    }

    private static void Run(bool ask)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);

        if (contents == null)
        {
            EditorUtility.DisplayDialog("Build Level End Card", "Can't open " + PrefabPath + ".", "OK");
            return;
        }

        try
        {
            BuildInside(contents, ask);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void BuildInside(GameObject contents, bool ask)
    {
        LevelHUD hud = contents.GetComponentInChildren<LevelHUD>(true);
        CoreChipTriangle hudChip = hud != null ? hud.ChipCore : null;
        s_text = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TextFontPath);
        s_numbers = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumberFontPath);
        s_cornerMat = AssetDatabase.LoadAssetAtPath<Material>(CornerMaterialPath);
        bool hasFrame = AssetDatabase.LoadAssetAtPath<Material>(SourceFrame) != null;

        if (hudChip == null || s_text == null || s_numbers == null || !hasFrame)
        {
            const string missing = "Needs the HUD Core Chip (run Elemento > UI > Build Core Chip first), the fonts " +
                                   "Rajdhani_SemiBold_SDF and Montserrat_SemiBold_SDF, and M_Title_Frame. One is missing.";
            if (ask) EditorUtility.DisplayDialog("Build Level End Card", missing, "OK");
            else Debug.LogWarning("Build Level End Card: " + missing);
            return;
        }

        Transform existing = contents.transform.Find(RootName);
        bool makeMaterial = AssetDatabase.LoadAssetAtPath<Material>(FramePath) == null;

        // ---- the list of changes, shown before anything happens ----
        StringBuilder list = new StringBuilder();
        if (makeMaterial)
            list.Append("- CREATE material ").Append(FramePath).Append(" (a copy of M_Title_Frame, bigger frame, softer crosshairs)\n");
        else
            list.Append("- KEEP material ").Append(FramePath).Append(" (already there, not changed)\n");
        list.Append("\nIn ").Append(PrefabPath).Append(" (every level gets it through LevelCore):\n");
        if (existing != null) list.Append("- DELETE the old ").Append(RootName).Append(" object (built by this tool) and build it again\n");
        list.Append("- CREATE ").Append(RootName).Append(" (full screen, own Canvas, sorting order ").Append(SortingOrder)
            .Append(", LevelEndCard, hidden until a level is finished):\n")
            .Append("    Backdrop, Frame (title frame), Panel > Corner, Atom (icon, top-left), Diamonds (5 icons, top-right),\n")
            .Append("    Header, Divider, RunTime, Best, NewBestStamp,\n")
            .Append("    Cores > Chip (copy of the HUD CoreChip x").Append(ChipScale).Append("), CoreStamp (+1 CHIP), CoresText (CHIPS 0/3),\n")
            .Append("    Timeline (0 chips left -> 3 chips right, Fill, marks 1 / 2 / 3 CHIPS), Buttons (5), Footer; Flash\n")
            .Append("    (no more NextText, Attempt, ATOM / DIAMONDS words)\n")
            .Append("- Nothing else in LevelUI changes (the HUD, its chip and the old FinishPanel stay as they are)\n\n")
            .Append("The prefab is saved at once (Ctrl+Z can't undo a prefab file: use git to go back).");

        if (ask && !EditorUtility.DisplayDialog("Build Level End Card", list.ToString(), "Build", "Cancel"))
            return;

        if (!ask) Debug.Log("Build Level End Card (confirmed by the user in the chat):\n" + list);

        Material frame = makeMaterial ? MakeFrameMaterial() : AssetDatabase.LoadAssetAtPath<Material>(FramePath);

        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        BuildCard(contents.transform, hudChip, frame);

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);

        if (saved) Debug.Log("Build Level End Card: done, " + PrefabPath + " saved.");
        else Debug.LogWarning("Build Level End Card: the prefab could not be saved.");
    }

    private static Material MakeFrameMaterial()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/ART/Materials", "UI");

        AssetDatabase.CopyAsset(SourceFrame, FramePath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(FramePath);

        // a bigger frame for the card, softer crosshairs, a darker inside (the frozen level only shows faintly)
        material.SetVector("_HalfSize", new Vector4(0.8f, 0.44f, 0f, 0f));
        material.SetFloat("_AxisAlpha", 0.1f);
        material.SetFloat("_DimFrom", 0f);
        material.SetFloat("_DimTo", 0.15f);
        material.SetFloat("_InsideDim", 0.95f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    // ------------------------------------------------------------------
    // THE CARD
    // ------------------------------------------------------------------
    private static void BuildCard(Transform parent, CoreChipTriangle hudChip, Material frameMaterial)
    {
        RectTransform root = Stretch(RootName, parent);
        root.SetAsLastSibling();

        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = SortingOrder;
        root.gameObject.AddComponent<GraphicRaycaster>();
        LevelEndCard card = root.gameObject.AddComponent<LevelEndCard>();
        card.CardCanvas = canvas;

        // a dark backdrop: the frozen level and the world-space HUD only show as a faint hint behind the card
        Image backdrop = Stretch("Backdrop", root).gameObject.AddComponent<Image>();
        backdrop.color = new Color(Charcoal.r, Charcoal.g, Charcoal.b, 0.9f);
        backdrop.raycastTarget = true;

        // the frame: charcoal outside, dark veil inside, neon double frame (blocks the clicks to anything below)
        Image frame = Stretch("Frame", root).gameObject.AddComponent<Image>();
        frame.material = frameMaterial;
        frame.color = Color.white;
        frame.raycastTarget = true;
        card.FrameImage = frame;

        RectTransform panel = Stretch("Panel", root);
        card.Panel = panel;
        card.PanelGroup = panel.gameObject.AddComponent<CanvasGroup>();

        // ---- top ----
        TMP_Text corner = Label("Corner", panel, "W1_L01", s_numbers, 30f, Color.white, new Vector2(-800f, 410f), new Vector2(400f, 50f), TextAlignmentOptions.Left);
        corner.rectTransform.pivot = new Vector2(0f, 0.5f);
        if (s_cornerMat != null) corner.fontSharedMaterial = s_cornerMat;
        card.CornerText = corner;

        TMP_Text header = Label("Header", panel, "LEVEL COMPLETE", s_text, 48f, Cyan, new Vector2(0f, 400f), new Vector2(1000f, 70f));
        header.characterSpacing = 12f;

        RectTransform divider = Node("Divider", panel, new Vector2(0f, 355f), new Vector2(1100f, 20f));
        Bar("Left", divider, new Vector2(-285f, 0f), new Vector2(520f, 2f), Faded(Cyan, 0.6f));
        Bar("Right", divider, new Vector2(285f, 0f), new Vector2(520f, 2f), Faded(Cyan, 0.6f));
        Diamond("Diamond", divider, Vector2.zero, 12f, Cyan);

        // ---- left column: time, best, chip ----
        card.RunTimeText = Label("RunTime", panel, "0:00.00", s_numbers, 110f, Color.white, new Vector2(LeftX, 265f), new Vector2(700f, 130f));
        card.BestText = Label("Best", panel, "BEST 0:00.00", s_text, 40f, Cyan, new Vector2(LeftX, 165f), new Vector2(700f, 56f));
        card.BestText.characterSpacing = 6f;

        RectTransform newBest = Stamp("NewBestStamp", panel, "NEW BEST", 40f, new Color32(0xFF, 0xD8, 0x4A, 0xFF),
            new Vector2(LeftX + 130f, 160f), new Vector2(280f, 60f), -5f, out CanvasGroup newBestGroup, out _);
        card.NewBestStamp = newBest;
        card.NewBestGroup = newBestGroup;

        RectTransform cores = Stretch("Cores", panel);
        card.CoresRoot = cores.gameObject;

        GameObject chipObject = Object.Instantiate(hudChip.gameObject, cores, false);
        chipObject.name = "Chip";
        RectTransform chipRect = (RectTransform)chipObject.transform;
        chipRect.anchorMin = chipRect.anchorMax = new Vector2(0.5f, 0.5f);
        chipRect.pivot = new Vector2(0.5f, 0.5f);
        chipRect.anchoredPosition = new Vector2(LeftX, -45f);
        chipRect.localScale = new Vector3(ChipScale, ChipScale, 1f);
        CoreChipTriangle chip = chipObject.GetComponent<CoreChipTriangle>();
        chip.Opacity = 1f;
        card.Chip = chip;

        RectTransform coreStamp = Stamp("CoreStamp", cores, "+1 CHIP", 34f, Cyan,
            new Vector2(LeftX + 150f, 40f), new Vector2(220f, 58f), -12f, out CanvasGroup coreStampGroup, out TMP_Text coreStampText);
        card.CoreStamp = coreStamp;
        card.CoreStampGroup = coreStampGroup;
        card.CoreStampText = coreStampText;

        card.CoresText = Label("CoresText", cores, "CHIPS 0/3", s_text, 44f, Cyan, new Vector2(LeftX, -265f), new Vector2(500f, 60f));
        card.CoresText.characterSpacing = 10f;

        // ---- right column: timeline, buttons; top corners: atom + diamonds (icons only) ----
        BuildTimeline(card, cores, chip);
        BuildItems(card, panel);
        BuildButtons(card, panel);

        TMP_Text footer = Label("Footer", panel, "ENTER / A : SELECT      R / SELECT : RESTART", s_text, 22f, Faded(Cyan, 0.8f),
            new Vector2(0f, -400f), new Vector2(1400f, 36f));
        footer.characterSpacing = 3f;

        // the white stamp flash, on top of everything
        Image flash = Stretch("Flash", root).gameObject.AddComponent<Image>();
        flash.color = new Color(1f, 1f, 1f, 0f);
        flash.raycastTarget = false;
        card.FlashImage = flash;

        // the look while editing: everything visible (the card hides its Canvas itself when the game runs)
        chip.SetCores(3, false);
        chip.RefreshColors();
    }

    private static void BuildTimeline(LevelEndCard card, Transform parent, CoreChipTriangle chip)
    {
        RectTransform bar = Node("Timeline", parent, new Vector2(RightX, TimelineY), new Vector2(BarWidth, 6f));
        card.TimelineBar = bar;

        // 4 dim stretches, left to right: 0 chips | 1 | 2 | 3 (the same quarters as LevelEndCard.MarkPositions)
        Color[] colors = { chip.ZeroCoresColor, chip.OneCoreColor, chip.TwoCoresColor, chip.ThreeCoresColor };
        for (int i = 0; i < 4; i++)
        {
            float x = -BarWidth * 0.5f + BarWidth * (0.125f + 0.25f * i);
            Bar("Segment" + i, bar, new Vector2(x, 0f), new Vector2(BarWidth * 0.25f - 4f, 6f), Faded(colors[i], 0.3f));
        }

        // the bright fill: grows from the left end up to the run's result (the card sets its width and colour)
        Image fill = Bar("Fill", bar, new Vector2(-BarWidth * 0.5f, 0f), new Vector2(0f, 10f), Cyan);
        fill.rectTransform.pivot = new Vector2(0f, 0.5f);
        card.TimelineFill = fill;

        float[] at = { 0.25f, 0.5f, 0.75f };   // 1 CHIP, 2 CHIPS, 3 CHIPS (placed again by the card from MarkPositions)
        for (int i = 0; i < 3; i++)
        {
            RectTransform mark = Node("Mark_" + MarkLabels[i].Replace(" ", ""), bar, new Vector2(-BarWidth * 0.5f + BarWidth * at[i], 0f), new Vector2(160f, 120f));
            Bar("Tick", mark, Vector2.zero, new Vector2(2f, 22f), Cyan);
            TMP_Text name = Label("Name", mark, MarkLabels[i], s_text, 24f, Cyan, new Vector2(0f, 60f), new Vector2(160f, 32f));
            name.characterSpacing = 4f;
            card.LimitTimes[i] = Label("Time", mark, "0:00.00", s_text, 28f, Cyan, new Vector2(0f, -32f), new Vector2(160f, 36f));
            card.LimitMarks[i] = mark;
        }

        RectTransform pointer = Node("Pointer", bar, new Vector2(-BarWidth * 0.5f, 0f), new Vector2(120f, 80f));
        Bar("Line", pointer, Vector2.zero, new Vector2(3f, 30f), Color.white);
        Diamond("Head", pointer, new Vector2(0f, 15f), 10f, Color.white);
        card.PointerText = Label("Time", pointer, "0:00.00", s_text, 22f, Color.white, new Vector2(0f, 32f), new Vector2(120f, 28f));
        card.TimelinePointer = pointer;
    }

    private static void BuildItems(LevelEndCard card, Transform parent)
    {
        // atom icon only, top-left under the level name (drawn with the chip's mesh shapes: 3 orbits + a nucleus)
        float k = AtomSize / 40f;   // the shapes below were drawn for a 40 px icon
        RectTransform atom = Node("Atom", parent, AtomPosition, new Vector2(AtomSize, AtomSize));
        card.AtomRoot = atom.gameObject;

        RectTransform icon = Node("Icon", atom, Vector2.zero, new Vector2(AtomSize, AtomSize));
        card.AtomIcon = icon.gameObject.AddComponent<CanvasGroup>();

        for (int i = 0; i < 3; i++)
        {
            RectTransform orbitNode = Node("Orbit" + i, icon, Vector2.zero, new Vector2(AtomSize, AtomSize));
            orbitNode.localRotation = Quaternion.Euler(0f, 0f, 60f * i);
            RectTransform squash = Node("Squash", orbitNode, Vector2.zero, new Vector2(AtomSize, AtomSize));
            squash.localScale = new Vector3(1f, 0.38f, 1f);
            CoreChipGraphic orbit = Part("Ring", squash, AtomSize, CoreChipGraphic.ChipShape.Arc);
            orbit.Radius = 17f * k;
            orbit.Width = 2.6f * k;
            orbit.StartAngle = 0f;
            orbit.EndAngle = 360f;
            orbit.color = Cyan;
        }

        CoreChipGraphic nucleus = Part("Nucleus", icon, 14f * k, CoreChipGraphic.ChipShape.Glow);
        nucleus.GlowSize = new Vector2(12f * k, 12f * k);
        nucleus.color = Cyan;

        // diamonds: 5 icon slots, top-right; the node's centre is the right end of the row
        // (the card lines up the used slots to the right when it opens)
        RectTransform diamonds = Node("Diamonds", parent, DiamondsRight, new Vector2(DiamondSize, DiamondSize));
        card.DiamondRoot = diamonds.gameObject;
        card.DiamondSpacing = DiamondSpacing;

        for (int i = 0; i < 5; i++)
            card.DiamondIcons[i] = Diamond("Slot" + i, diamonds, new Vector2(-DiamondSpacing * (4 - i), 0f), DiamondSize, Cyan);
    }

    private static void BuildButtons(LevelEndCard card, Transform parent)
    {
        RectTransform list = Node("Buttons", parent, new Vector2(RightX, -185f), new Vector2(640f, 340f));
        card.ButtonsGroup = list.gameObject.AddComponent<CanvasGroup>();

        Button[] buttons = new Button[ButtonLabels.Length];

        for (int i = 0; i < ButtonLabels.Length; i++)
        {
            RectTransform rect = Node(ButtonNames[i], list, new Vector2(0f, 132f - 66f * i), new Vector2(640f, 58f));
            Image bar = rect.gameObject.AddComponent<Image>();
            bar.color = Color.white;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bar;

            // like the title menu: the selected button is a solid bar, the others are invisible
            ColorBlock colors = button.colors;
            Color clear = Cyan;
            clear.a = 0f;
            colors.normalColor = clear;
            colors.highlightedColor = clear;
            colors.selectedColor = Cyan;
            colors.pressedColor = Cyan;
            colors.disabledColor = clear;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0f;
            button.colors = colors;

            TMP_Text label = Label("Label", rect, ButtonLabels[i], s_text, 34f, Cyan, Vector2.zero, new Vector2(640f, 58f));
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 6f;
            label.raycastTarget = false;

            buttons[i] = button;
            card.Buttons[i] = button;
        }

        // up / down move through the list and wrap around (keyboard and gamepad)
        for (int i = 0; i < buttons.Length; i++)
        {
            Navigation nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length]
            };
            buttons[i].navigation = nav;
        }
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Node(string name, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform Stretch(string name, Transform parent)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text Label(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
        Vector2 position, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rect = Node(name, parent, position, box);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private static Image Bar(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        Image image = Node(name, parent, position, size).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // a small square turned 45 degrees
    private static Image Diamond(string name, Transform parent, Vector2 position, float size, Color color)
    {
        Image image = Bar(name, parent, position, new Vector2(size, size), color);
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return image;
    }

    // a tilted rubber stamp: a 2 px border and a word
    private static RectTransform Stamp(string name, Transform parent, string word, float size, Color color, Vector2 position,
        Vector2 box, float tilt, out CanvasGroup group, out TMP_Text text)
    {
        RectTransform rect = Node(name, parent, position, box);
        rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
        group = rect.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        Bar("Top", rect, new Vector2(0f, box.y * 0.5f), new Vector2(box.x, 3f), color);
        Bar("Bottom", rect, new Vector2(0f, -box.y * 0.5f), new Vector2(box.x, 3f), color);
        Bar("Left", rect, new Vector2(-box.x * 0.5f, 0f), new Vector2(3f, box.y), color);
        Bar("Right", rect, new Vector2(box.x * 0.5f, 0f), new Vector2(3f, box.y), color);

        text = Label("Word", rect, word, s_text, size, color, Vector2.zero, box);
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = 6f;
        return rect;
    }

    private static CoreChipGraphic Part(string name, Transform parent, float size, CoreChipGraphic.ChipShape shape)
    {
        RectTransform rect = Node(name, parent, Vector2.zero, new Vector2(size, size));
        if (rect.GetComponent<CanvasRenderer>() == null) rect.gameObject.AddComponent<CanvasRenderer>();
        CoreChipGraphic graphic = rect.gameObject.AddComponent<CoreChipGraphic>();
        graphic.Shape = shape;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static Color Faded(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}
