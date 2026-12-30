using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SkinShopBuilder;

// EDITOR ONLY. Elemento > UI > Title Menu Slates, Elemento > UI > Pause Menu Slate (second part of this file),
// and Elemento > UI > Pause Menu Slate (Sectors, Archive, Controls) (last part).
// Puts the save files, the options and the question of the title on one dark slate (MenuSlate), the same as TRIALS.
// Says what it changes and asks first. It can run again: the objects are drawn again, the values of MenuSlate, MainMenu and of the
// 3 option scripts stay. BuildSlate() and BuildOptionRow() are made for the other menus too.
public static class MenuSlateBuilder
{
    private const string TitlePrefab = "Assets/Prefabs/UI/TitleScreen 1.prefab";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string ShopArt = "Assets/ART/Materials/Hub/Shop/";

    public const float Width = 1480f, Height = 960f;     // the slate, the same as TRIALS
    public const float ContentX = 45f, ContentY = 156f, ContentWidth = 1390f;
    private const float Around = 70f;                    // space for the light around its frame
    private const float RowHeight = 66f, RowGap = 9f;
    private const int KeyCount = 4;

    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);
    private static readonly Color BarBack = new Color(0.12f, 0.18f, 0.21f, 1f);

    private static TMP_FontAsset s_title, s_text, s_mono;
    private static Sprite s_frame;

    [MenuItem("Elemento/UI/Title Menu Slates")]
    private static void Build()
    {
        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Title Menu Slates", problem, "OK");
            return;
        }

        string message =
            "This will change " + TitlePrefab + ":\n\n" +
            "- MenuSlate: the dark slate, its title, corners, button names and lab lines\n" +
            "- FilesPage: drawn again on the slate (3 entries, COPY / ERASE / OPTIONS / QUIT)\n" +
            "- OptionsPage and ConfirmPage: moved onto the slate, the objects inside are drawn again\n" +
            "- FilesBackdrop: switched off and not linked any more (it stays in the prefab)\n" +
            "- the words FILE of MainMenu become ENTRY (words you changed yourself stay)\n\n" +
            "The other values of the scripts stay. PRESS START, the title and the balls are not touched. No new asset.\n" +
            "Ctrl+Z does not undo a prefab file.";
        if (!EditorUtility.DisplayDialog("Put the title menu on slates?", message, "Create", "Cancel")) return;

        GameObject root = PrefabUtility.LoadPrefabContents(TitlePrefab);
        try
        {
            BuildInto(root);
            PrefabUtility.SaveAsPrefabAsset(root, TitlePrefab, out bool saved);
            if (saved) Debug.Log("Title Menu Slates: done, in " + TitlePrefab);
            else Debug.LogError("Title Menu Slates: the prefab could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return "Close the open prefab first.";

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TitlePrefab);
        MainMenu menu = prefab != null ? prefab.GetComponentInChildren<MainMenu>(true) : null;
        if (menu == null) return "No MainMenu found in " + TitlePrefab;
        if (menu.ScreenImage == null || menu.OptionsPage == null || menu.ConfirmPage == null)
            return "The MainMenu has an empty slot: Screen Image, Options Page or Confirm Page.";

        foreach (string path in new[] { ShopArt + "M_UI_Iso_Slate.mat", ShopArt + "M_UI_Shop_Title.mat",
                                        CardArt + "PC_ArchivoBlack_SDF.asset", CardArt + "PC_ShareTechMono_SDF.asset" })
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return "Not found: " + path;
        return ElementoFileSlotsBuilder.Problem();
    }

    // ------------------------------------------------------------------
    // THE TITLE MENU
    // ------------------------------------------------------------------
    // root = the content of the title prefab
    internal static void BuildInto(GameObject root)
    {
        MainMenu menu = root.GetComponentInChildren<MainMenu>(true);
        Transform screen = menu.ScreenImage.transform;

        // the pages leave the slate while it is drawn again
        menu.OptionsPage.transform.SetParent(screen, false);
        menu.ConfirmPage.transform.SetParent(screen, false);

        menu.Slate = BuildSlate(screen, menu.Slate);
        Transform content = menu.Slate.Content.transform;

        NewWords(menu);
        ElementoFileSlotsBuilder.CreatePage(menu, content);
        if (menu.Balls == null) ElementoFileSlotsBuilder.CreateBalls(menu, root.transform);
        BuildOptions(menu, content);
        BuildQuestion(menu, content);

        if (menu.Backdrop != null)
        {
            menu.Backdrop.gameObject.SetActive(false);
            menu.Backdrop = null;
        }

        SetLayer(menu.Slate.transform, screen.gameObject.layer);
        menu.Slate.gameObject.SetActive(false);   // MainMenu opens it
        EditorUtility.SetDirty(menu);
    }

    // only the words that nobody changed
    private static void NewWords(MainMenu menu)
    {
        New(ref menu.PickTitle, "SELECT A FILE", "SELECT AN ENTRY");
        New(ref menu.CopyFromTitle, "COPY WHICH FILE?", "COPY WHICH ENTRY?");
        New(ref menu.CopyToTitle, "COPY FILE {0} TO...", "COPY ENTRY {0} TO...");
        New(ref menu.EraseTitle, "ERASE WHICH FILE?", "ERASE WHICH ENTRY?");
        New(ref menu.RestoredMessage, "FILE_0{0} CORRUPTED. BACKUP RESTORED.", "ENTRY_0{0} CORRUPTED. BACKUP RESTORED.");
        New(ref menu.LostMessage, "FILE_0{0} CORRUPTED. NO BACKUP FOUND.", "ENTRY_0{0} CORRUPTED. NO BACKUP FOUND.");
    }

    private static void New(ref string word, string old, string now)
    {
        if (word == old) word = now;
    }

    private static void BuildOptions(MainMenu menu, Transform content)
    {
        Button[] lines = BuildOptionList(menu.OptionsPage, content, menu.MasterWord, menu.SfxWord, menu.MusicWord, "FULLSCREEN", menu.TimerWord, menu.FlashWord);
        menu.MasterButton = lines[0];
        menu.SfxButton = lines[1];
        menu.MusicButton = lines[2];
        menu.FullscreenButton = lines[3];
        menu.TimerButton = lines[4];
        menu.FlashButton = lines[5];
        menu.OptionsBackButton = null;   // its place is taken by the button name at the bottom
    }

    // the 6 lines, in order. The 3 lines made at Play (stick, vibration, shake) find their place by themselves
    private static Button[] BuildOptionList(GameObject options, Transform content, params string[] words)
    {
        string[] names = { "MasterButton", "SfxButton", "MusicButton", "FullscreenButton", "TimerButton", "FlashButton" };
        Transform page = Move(options, content);
        RectTransform list = Column(page, ContentX, ContentY, ContentWidth, RowHeight, RowGap, 9);

        Button[] lines = new Button[names.Length];
        for (int i = 0; i < names.Length; i++) lines[i] = BuildOptionRow(list, names[i], words[i], ContentWidth, true);

        // empty = found by their name
        if (options.TryGetComponent(out StickSensitivityRow stick)) { stick.LineToCopy = null; stick.BackButton = null; }
        if (options.TryGetComponent(out VibrationRow vibration)) { vibration.LineToCopy = null; vibration.BackButton = null; }
        if (options.TryGetComponent(out CameraShakeRow shake)) { shake.LineToCopy = null; shake.BackButton = null; }
        return lines;
    }

    // lines one under the other. A hidden one leaves no hole
    private static RectTransform Column(Transform page, float x, float y, float width, float height, float gap, int count)
    {
        RectTransform list = At("Rows", page, x, y, width, count * height + (count - 1) * gap);
        VerticalLayoutGroup column = list.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = gap;
        column.childControlWidth = column.childControlHeight = false;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        return list;
    }

    private static void BuildQuestion(MainMenu menu, Transform content)
    {
        BuildQuestion(menu.ConfirmPage, content, "ERASE ENTRY 1?", out menu.QuestionText, out menu.YesButton, out menu.NoButton);
    }

    private static void BuildQuestion(GameObject confirm, Transform content, string words, out TMP_Text question, out Button yes, out Button no)
    {
        const float width = 420f;
        Transform page = Move(confirm, content);

        question = Label(page, "Question", words, ContentX, 270f, ContentWidth, 160f, 46f, s_text, Color.white, TextAlignmentOptions.Center, 4f);
        yes = BuildOptionRow(page, "YesButton", "YES", width, false);
        no = BuildOptionRow(page, "NoButton", "NO", width, false);
        ((RectTransform)yes.transform).anchoredPosition = new Vector2((Width - width) * 0.5f, -500f);
        ((RectTransform)no.transform).anchoredPosition = new Vector2((Width - width) * 0.5f, -500f - RowHeight - RowGap);
    }

    // an existing page keeps its object and its scripts, only what is inside is drawn again
    // keep = the objects inside that stay, with their scripts
    private static Transform Move(GameObject page, Transform content, params Transform[] keep)
    {
        RectTransform rect = (RectTransform)page.transform;
        rect.SetParent(content, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        for (int i = rect.childCount - 1; i >= 0; i--) if (System.Array.IndexOf(keep, rect.GetChild(i)) < 0) Object.DestroyImmediate(rect.GetChild(i).gameObject);
        page.SetActive(false);
        return rect;
    }

    // ------------------------------------------------------------------
    // THE SLATE. Positions are pixels from its top left
    // ------------------------------------------------------------------
    // slate = the one to draw again (its values stay), null = a new one
    internal static MenuSlate BuildSlate(Transform parent, MenuSlate slate)
    {
        LoadArt();

        if (slate == null)
        {
            slate = Ui("MenuSlate", parent).gameObject.AddComponent<MenuSlate>();
            slate.Group = slate.gameObject.AddComponent<CanvasGroup>();
        }
        RectTransform root = (RectTransform)slate.transform;
        root.sizeDelta = new Vector2(Width, Height);
        Remove(root, "Screen");
        Remove(root, "Content");

        // the dark screen and its frame, drawn by the shader. A little bigger, for the light around it
        RectTransform back = Full("Screen", root);
        back.offsetMin = -Vector2.one * Around;
        back.offsetMax = Vector2.one * Around;
        slate.Screen = back.gameObject.AddComponent<Image>();
        slate.Screen.material = Load<Material>(ShopArt + "M_UI_Iso_Slate.mat");
        slate.Screen.raycastTarget = false;

        RectTransform c = Full("Content", root);
        slate.Content = c.gameObject.AddComponent<CanvasGroup>();

        slate.LeftText = Label(c, "Left_Word", "EKA-87", 45f, 24f, 400f, 30f, 18f, s_mono, Cyan, TextAlignmentOptions.Left, 6f);
        slate.PathText = Label(c, "Path_Word", "C:\\EKA-87", 1034f, 24f, 400f, 30f, 18f, s_mono, Cyan, TextAlignmentOptions.Right, 6f);
        slate.TitleText = Label(c, "Title", "TITLE", 387f, 43f, 230f, 80f, 57f, s_title, Color.white, TextAlignmentOptions.Left, 0f);
        slate.TitleText.fontSharedMaterial = Load<Material>(ShopArt + "M_UI_Shop_Title.mat");
        slate.SubtitleText = Label(c, "Subtitle", "", 640f, 49f, 520f, 76f, 44f, s_text, Color.white, TextAlignmentOptions.Left, 8f);
        Line(c, "Top_Line", 45f, 133f, 1390f, 1.5f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f));

        Label(c, "Lab_Left", "NEON ARCADE LAB \u2014 EXPERIMENTAL DIVISION", 45f, 917f, 700f, 30f, 17f, s_mono, Cyan, TextAlignmentOptions.Left, 1f);
        Label(c, "Lab_Right", "\u00a9 LAB SYSTEM v2.4 // STABLE", 834f, 917f, 600f, 30f, 17f, s_mono, Cyan, TextAlignmentOptions.Right, 1f);

        BuildKeys(slate, c);
        Tint(slate);
        return slate;
    }

    // what takes the colour of a world on SECTORS
    private static void Tint(MenuSlate slate)
    {
        string[] names = { "Left_Word", "Path_Word", "Top_Line", "Lab_Left", "Lab_Right" };
        slate.Tinted = System.Array.ConvertAll(names, name => slate.Content.transform.Find(name).GetComponent<Graphic>());
        EditorUtility.SetDirty(slate);
    }

    // the button names. The mouse can click them, the arrows cannot choose them
    private static void BuildKeys(MenuSlate slate, Transform content)
    {
        RectTransform names = Ui("Buttons", content);
        names.anchorMin = names.anchorMax = new Vector2(0.5f, 1f);
        names.anchoredPosition = new Vector2(0f, -907f);
        names.sizeDelta = new Vector2(800f, 50f);
        HorizontalLayoutGroup row = names.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 36f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;

        slate.KeyTexts = new TMP_Text[KeyCount];
        slate.KeyButtons = new Button[KeyCount];
        for (int i = 0; i < KeyCount; i++)
        {
            TMP_Text text = Label(names, "Key_" + (i + 1), "[ESC] BACK", 0f, 0f, 120f, 50f, 27f, s_text, Color.white, TextAlignmentOptions.Center, 6f);
            Button button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.pressedColor = Cyan;
            colors.fadeDuration = 0f;
            button.colors = colors;
            slate.KeyTexts[i] = text;
            slate.KeyButtons[i] = button;
        }
    }

    // a line of a page: name, value, bar. MenuSlate.WriteRow finds the parts by their name
    internal static Button BuildOptionRow(Transform parent, string name, string words, float width, bool withValue, float height = RowHeight)
    {
        LoadArt();
        RectTransform root = At(name, parent, 0f, 0f, width, height);

        Image back = Line(root, "Back", 0f, 0f, width, height, Color.black);
        back.raycastTarget = true;
        Box2(root, "Frame", 0f, 0f, width, height, s_frame, Color.white);
        Label(root, "Cursor", ">", 18f, 0f, 30f, height, 30f, s_text, Color.white, TextAlignmentOptions.Left, 0f).enabled = false;
        Label(root, "Name", words, 54f, 0f, width - 74f, height, 30f, s_text, Color.white, TextAlignmentOptions.Left, 3f);

        if (withValue)
        {
            Image bar = Line(root, "Bar", 800f, 29f, 420f, 8f, BarBack);
            Line(bar.transform, "Fill", 0f, 0f, 420f, 8f, Cyan);
            Label(root, "Value", "0", width - 324f, 0f, 300f, height, 24f, s_mono, Cyan, TextAlignmentOptions.Right, 1f);
        }

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.transition = Selectable.Transition.None;   // the slate draws the selected look
        return button;
    }

    // ------------------------------------------------------------------
    // THE PAUSE MENU: main page, ISOTOPES (the 6 powers), options, question
    // ------------------------------------------------------------------
    private const string PausePrefab = "Assets/Prefabs/UI/ElementoMenu.prefab";
    private const float LineHeight = 54f, LineGap = 8f, ListWidth = 640f;   // 11 lines fit between the title and the button names
    private const float RightX = 725f, RightWidth = 710f;

    [MenuItem("Elemento/UI/Pause Menu Slate")]
    private static void BuildPause()
    {
        string problem = PauseProblem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Pause Menu Slate", problem, "OK");
            return;
        }

        string message =
            "This will change " + PausePrefab + " (the player menu of the hub and of every level):\n\n" +
            "- MenuSlate: the dark slate, its title, corners, button names and lab lines\n" +
            "- MainPage: the list on the left, the 3 totals and THIS LEVEL on the right, drawn again\n" +
            "- PowersPage (ISOTOPES), OptionsPage and ConfirmPage: moved onto the slate, the objects inside are drawn again\n" +
            "- PowersStage: its camera moves back a little (first time only)\n" +
            "- Toast: the fonts and colours of the slate\n" +
            "- the old words of the TRANSMUTATIONS page (words you changed yourself stay)\n\n" +
            "The values of the scripts stay. PRESS START, the old frame and the other pages are not touched. No new asset.\n" +
            "Ctrl+Z does not undo a prefab file.";
        if (!EditorUtility.DisplayDialog("Put the pause menu on the slate?", message, "Create", "Cancel")) return;

        GameObject root = PrefabUtility.LoadPrefabContents(PausePrefab);
        try
        {
            BuildPauseInto(root);
            PrefabUtility.SaveAsPrefabAsset(root, PausePrefab, out bool saved);
            if (saved) Debug.Log("Pause Menu Slate: done, in " + PausePrefab);
            else Debug.LogError("Pause Menu Slate: the prefab could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string PauseProblem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return "Close the open prefab first.";

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefab);
        CabinetMenu menu = prefab != null ? prefab.GetComponent<CabinetMenu>() : null;
        if (menu == null) return "No CabinetMenu found on " + PausePrefab;
        if (menu.ScreenImage == null || menu.MainPage == null || menu.OptionsPage == null || menu.ConfirmPage == null || menu.PowersPage == null)
            return "The CabinetMenu has an empty slot: Screen Image, Main, Options, Confirm or Powers Page.";
        if (menu.PowersPanel == null || menu.PowersPanel.Stage == null || menu.PowersPanel.Stage.StageCamera == null || menu.LevelStrip == null || MainTotals(menu) == null)
            return "The CabinetMenu has an empty slot: Powers Panel (or its Stage), Level Strip or the Totals of the main page.";

        foreach (string path in new[] { ShopArt + "M_UI_Iso_Slate.mat", ShopArt + "M_UI_Shop_Title.mat",
                                        CardArt + "PC_ArchivoBlack_SDF.asset", CardArt + "PC_ShareTechMono_SDF.asset" })
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return "Not found: " + path;
        return null;
    }

    private static MenuTotals MainTotals(CabinetMenu menu)
    {
        foreach (MenuTotals totals in menu.Totals)
            if (totals != null && totals.transform.IsChildOf(menu.MainPage.transform)) return totals;
        return null;
    }

    // root = the content of the menu prefab
    internal static void BuildPauseInto(GameObject root)
    {
        CabinetMenu menu = root.GetComponent<CabinetMenu>();
        Transform screen = menu.ScreenImage.transform;
        bool first = menu.Slate == null;

        // the pages leave the slate while it is drawn again
        foreach (GameObject page in new[] { menu.MainPage, menu.PowersPage, menu.OptionsPage, menu.ConfirmPage }) page.transform.SetParent(screen, false);
        Transform[] others = System.Array.FindAll(MorePages(menu), page => page != null && page.IsChildOf(screen) && menu.Slate != null && page.IsChildOf(menu.Slate.transform));
        foreach (Transform page in others) page.SetParent(screen, false);

        menu.Slate = BuildSlate(screen, menu.Slate);
        menu.Slate.LeftText.text = menu.CornerWord;
        if (first) menu.Slate.transform.SetSiblingIndex(menu.BootPage.transform.GetSiblingIndex() + 1);
        Transform content = menu.Slate.Content.transform;

        BuildMain(menu, content, first);
        BuildPowers(menu, content, first);

        Button[] lines = BuildOptionList(menu.OptionsPage, content, menu.MasterWord, menu.SfxWord, menu.MusicWord, "FULLSCREEN", menu.TimerWord, menu.FlashWord);
        menu.MasterButton = lines[0];
        menu.SfxButton = lines[1];
        menu.MusicButton = lines[2];
        menu.FullscreenButton = lines[3];
        menu.TimerButton = lines[4];
        menu.FlashButton = lines[5];
        menu.OptionsBackButton = null;

        BuildQuestion(menu.ConfirmPage, content, "RETURN TO HUB?", out menu.QuestionText, out menu.YesButton, out menu.NoButton);
        foreach (Transform page in others) page.SetParent(content, false);   // the pages of the other menu item: not drawn again
        BuildToast(menu);
        if (menu.IsotopesPanel != null) NewWords(menu.IsotopesPanel);

        SetLayer(menu.Slate.transform, screen.gameObject.layer);
        menu.Slate.gameObject.SetActive(false);   // CabinetMenu opens it
        EditorUtility.SetDirty(menu);
    }

    private static void BuildMain(CabinetMenu menu, Transform content, bool first)
    {
        MenuTotals totals = MainTotals(menu);
        LevelStrip strip = menu.LevelStrip;
        Transform page = Move(menu.MainPage, content, totals.transform, strip.transform);
        menu.HeaderText = null;    // the title and the corner of the slate say it
        menu.InfoText = null;

        RectTransform list = Column(page, ContentX, ContentY, ListWidth, LineHeight, LineGap, 11);
        menu.ResumeButton = MainLine(list, "ResumeButton", "RESUME");
        menu.ArchiveButton = MainLine(list, "ArchiveButton", "ARCHIVE");
        menu.PowersButton = MainLine(list, "PowersButton", "ISOTOPES");
        menu.IsotopesButton = MainLine(list, "IsotopesButton", "TRANSMUTATIONS");
        menu.CoresButton = MainLine(list, "CoresButton", "SECTORS");
        menu.TrialsButton = MainLine(list, "TrialsButton", "TRIALS");
        menu.ControlsButton = MainLine(list, "ControlsButton", "CONTROLS");
        menu.OptionsButton = MainLine(list, "OptionsButton", "OPTIONS");
        menu.RestartButton = MainLine(list, "RestartButton", "RESTART LEVEL");
        menu.HubButton = MainLine(list, "HubButton", "RETURN TO HUB");
        menu.QuitButton = MainLine(list, "QuitButton", "QUIT GAME");

        // the totals
        Stretch(totals.transform);
        if (first) totals.NumberFormat = "{0}<color=#8FE3FF> / {1}</color>";
        MenuShapeGraphic chip = TotalIcon(TotalBox(totals.transform, "Chips", "CHIPS", 0, out totals.ChipsText, out totals.ChipsBar), MenuShapeGraphic.ShapeType.Chip);
        Transform box = TotalBox(totals.transform, "Diamonds", "DIAMONDS", 1, out totals.DiamondsText, out totals.DiamondsBar);
        MenuShapeGraphic diamond = TotalIcon(box, MenuShapeGraphic.ShapeType.Diamond);
        totals.ToSpendText = Label(box, "ToSpend", "0 TO SPEND", 113f, 46f, 400f, 26f, 17f, s_mono, Cyan, TextAlignmentOptions.Left, 1f);
        box = TotalBox(totals.transform, "Atoms", "ATOMS", 2, out totals.FilesText, out totals.FilesBar);
        ProgressIconGraphic atom = Middle("Icon", box, 56f, 55f, 58f, 58f).gameObject.AddComponent<ProgressIconGraphic>();
        atom.raycastTarget = false;
        atom.LineWidth = 0.05f;
        atom.GlowAlpha = 0.2f;
        atom.color = new Color(0.95f, 0.99f, 1f, 1f);   // the atoms stay white in the whole game
        totals.Atom = null;
        totals.Tinted = new Graphic[] { chip, diamond };

        BuildLevelBox(strip);
    }

    private static Button MainLine(Transform list, string name, string words)
    {
        return BuildOptionRow(list, name, words, ListWidth, false, LineHeight);
    }

    // one counter: its box, name, number and bar
    private static Transform TotalBox(Transform parent, string name, string words, int place, out TMP_Text number, out Image fill)
    {
        const float height = 111f, bar = 570f;
        RectTransform box = Framed(parent, name, RightX, ContentY + 126f * place, RightWidth, height);
        Label(box, "Name", words, 113f, 12f, 330f, 38f, 27f, s_text, Color.white, TextAlignmentOptions.Left, 6f);
        number = Label(box, "Number", "0 / 0", 383f, 12f, 300f, 38f, 24f, s_mono, Color.white, TextAlignmentOptions.Right, 1f);
        fill = Line(Line(box, "Bar", 113f, 85f, bar, 8f, BarBack).transform, "Fill", 0f, 0f, bar, 8f, Cyan);
        return box;
    }

    private static MenuShapeGraphic TotalIcon(Transform box, MenuShapeGraphic.ShapeType shape)
    {
        MenuShapeGraphic icon = Middle("Icon", box, 56f, 55f, 48f, 48f).gameObject.AddComponent<MenuShapeGraphic>();
        icon.Shape = shape;
        icon.LineWidth = 3f;
        icon.color = Cyan;
        icon.raycastTarget = false;
        return icon;
    }

    private static void BuildLevelBox(LevelStrip strip)
    {
        RectTransform root = Clear(strip.transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = new Vector2(RightX, -577f);
        root.sizeDelta = new Vector2(RightWidth, 253f);
        Line(root, "Back", 0f, 0f, RightWidth, 253f, new Color(0f, 0.03f, 0.05f, 0.85f));
        Box2(root, "Frame", 0f, 0f, RightWidth, 253f, s_frame, new Color(0.27f, 0.4f, 0.46f, 0.75f));

        Label(root, "Word", "THIS LEVEL", 29f, 13f, 380f, 28f, 18f, s_mono, Cyan, TextAlignmentOptions.Left, 6f);
        strip.NameText = Label(root, "Name", "HEATSINK 01", 29f, 40f, 390f, 56f, 38f, s_text, Color.white, TextAlignmentOptions.Left, 6f);
        strip.NameText.enableAutoSizing = true;   // a long name gets smaller, it never goes over the chips
        strip.NameText.fontSizeMin = 22f;
        strip.NameText.fontSizeMax = 38f;
        strip.Chips = Marks(root, "Chips", SectorMarks.MarkShape.Chip, 497f, 54f, 32f, 42f);
        strip.Diamonds = Marks(root, "Diamonds", SectorMarks.MarkShape.Diamond, 626f, 54f, 27f, 38f);
        Line(root, "Rule", 29f, 109f, 653f, 1.5f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f));
        strip.BestText = Label(root, "Best", "BEST -:--.--", 29f, 122f, 500f, 34f, 22f, s_mono, Color.white, TextAlignmentOptions.Left, 1f);

        RectTransform targets = Full("Targets", root);
        strip.TargetsRoot = targets.gameObject;
        strip.TargetTexts = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
            strip.TargetTexts[i] = Label(targets, "Target" + (3 - i), "0:00.00", 29f + 242f * i, 172f, 190f, 32f, 20f, s_mono, Cyan, TextAlignmentOptions.Left, 1f);
    }

    private static SectorMarks Marks(Transform parent, string name, SectorMarks.MarkShape shape, float x, float y, float size, float spacing)
    {
        SectorMarks marks = Middle(name, parent, x, y, spacing * 3f, size * 1.2f).gameObject.AddComponent<SectorMarks>();
        marks.Shape = shape;
        marks.Size = size;
        marks.Spacing = spacing;
        marks.color = Cyan;
        marks.raycastTarget = false;
        return marks;
    }

    private static void BuildPowers(CabinetMenu menu, Transform content, bool first)
    {
        PowersPanel panel = menu.PowersPanel;
        Move(menu.PowersPage, content, panel.transform);
        menu.PowersText = null;
        menu.PowersBackButton = null;
        Stretch(panel.transform);

        if (first)
        {
            // the ball a little smaller and higher: its name and its status are written under it, on the picture
            Transform eye = panel.Stage.StageCamera.transform;
            eye.localPosition = new Vector3(eye.localPosition.x, eye.localPosition.y - 0.165f, eye.localPosition.z * 1.34f);
            panel.Stage.IconSize = Mathf.Max(panel.Stage.IconSize, 192);
            panel.BlockCount = 0;
        }

        // LEFT. The picture is as high as the box, its two sides are cut
        const float width = 560f, height = 674f;
        RectTransform box = At("Preview", panel.transform, ContentX, ContentY, width, height);
        RawImage picture = At("Picture", box, 0f, 0f, width, height).gameObject.AddComponent<RawImage>();
        picture.uvRect = new Rect((1f - width / height) * 0.5f, 0f, width / height, 1f);
        picture.raycastTarget = false;
        panel.Preview = picture;
        panel.PreviewGlyph = Label(box, "Glyph", "?", 0f, 100f, width, 376f, 260f, s_text, Cyan, TextAlignmentOptions.Center, 0f);
        panel.PreviewGlyph.enabled = false;
        panel.PreviewName = Label(box, "Name", "ION SURGE", 29f, 530f, 502f, 56f, 42f, s_text, Color.white, TextAlignmentOptions.Left, 6f);
        panel.PreviewInfo = Label(box, "Info", "WALL JUMP", 29f, 583f, 502f, 30f, 20f, s_mono, Cyan, TextAlignmentOptions.Left, 1f);
        Line(box, "Rule", 29f, 623f, 502f, 1.5f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f));
        panel.PreviewStatusLabel = Label(box, "Status_Word", panel.StatusWord, 29f, 629f, 200f, 32f, 20f, s_mono, Cyan, TextAlignmentOptions.Left, 1f);
        panel.PreviewStatus = Label(box, "Status", "STABILIZED", 181f, 629f, 350f, 32f, 20f, s_mono, Color.white, TextAlignmentOptions.Right, 1f);
        panel.PreviewFrame = new[] { Border(box, width, height) };

        // RIGHT: one row per power
        panel.Rows = new PowersPanel.Row[panel.Powers.Length];
        for (int i = 0; i < panel.Rows.Length; i++) panel.Rows[i] = BuildPowerRow(panel, i);
    }

    private static PowersPanel.Row BuildPowerRow(PowersPanel panel, int index)
    {
        const float width = 790f, height = 104f;
        RectTransform root = At("Row" + (index + 1), panel.transform, 645f, ContentY + 114f * index, width, height);
        PowersPanel.Row row = new PowersPanel.Row();

        row.Back = Line(root, "Back", 0f, 0f, width, height, Color.black);
        row.Back.raycastTarget = true;
        row.Frame = new[] { Border(root, width, height) };
        row.Button = root.gameObject.AddComponent<Button>();
        row.Button.targetGraphic = row.Back;
        row.Button.transition = Selectable.Transition.None;   // PowersPanel draws the selected look
        row.Cursor = Label(root, "Cursor", ">", 8f, 0f, 24f, height, 28f, s_text, Color.white, TextAlignmentOptions.Left, 0f);
        row.Cursor.enabled = false;

        // the photo of the ball, cut round: the shape itself is not seen
        CoreChipGraphic hole = Middle("Round", root, 64f, 52f, 64f, 64f).gameObject.AddComponent<CoreChipGraphic>();
        hole.Shape = CoreChipGraphic.ChipShape.Glow;
        hole.GlowSize = new Vector2(64f, 64f);
        hole.raycastTarget = false;
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        row.Icon = Full("Icon", hole.transform).gameObject.AddComponent<RawImage>();
        row.Icon.uvRect = new Rect(0.19f, 0.263f, 0.62f, 0.62f);   // closer: the camera of the photo stands far from the ball
        row.Icon.raycastTarget = false;
        row.Icon.enabled = false;

        row.Glyph = Label(root, "Glyph", "?", 32f, 0f, 64f, height, 44f, s_text, Cyan, TextAlignmentOptions.Center, 0f);
        row.Name = Label(root, "Name", panel.Powers[index].Name, 117f, 9f, 460f, 44f, 32f, s_text, Color.white, TextAlignmentOptions.Left, 5f);
        row.Name.rectTransform.pivot = new Vector2(0f, 0.5f);   // PowersPanel > Name Y is the middle of the word
        row.Name.rectTransform.anchoredPosition = new Vector2(117f, panel.NameY);
        row.Description = Label(root, "Description", panel.Powers[index].Description, 117f, 54f, 640f, 28f, 18f, s_mono, Color.white, TextAlignmentOptions.Left, 1f);
        row.Percent = Label(root, "Percent", "100%", 563f, 14f, 200f, 34f, 21f, s_mono, Cyan, TextAlignmentOptions.Right, 1f);
        row.BarBack = Line(root, "Bar", 563f, 78f, 200f, 8f, BarBack);
        row.Bar = Line(row.BarBack.transform, "Fill", 0f, 0f, 200f, 8f, Cyan);
        return row;
    }

    // the "FILE RECOVERED" message, seen while playing
    private static void BuildToast(CabinetMenu menu)
    {
        if (menu.ToastGroup == null || menu.ToastText == null) return;

        Transform root = menu.ToastGroup.transform;
        if (root.TryGetComponent(out Image back)) back.color = new Color(0f, 0.03f, 0.05f, 0.92f);
        Remove(root, "Frame");
        Image frame = Full("Frame", root).gameObject.AddComponent<Image>();
        frame.sprite = s_frame;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.color = Cyan;
        frame.raycastTarget = false;
        SetLayer(frame.transform, root.gameObject.layer);

        menu.ToastText.font = s_text;
        menu.ToastText.fontSharedMaterial = s_text.material;
        menu.ToastText.color = Color.white;
        menu.ToastText.characterSpacing = 4f;
    }

    // only the words that nobody changed
    private static void NewWords(IsotopesPanel panel)
    {
        New(ref panel.PathWord, "C:\\ISO.EXE", "C:\\TRANSMUTE.EXE");
        New(ref panel.TitleWord, "ISOTOPES", "TRANSMUTATIONS");
        New(ref panel.BuyElsewhereWord, "SYNTHESIZE IT IN ISO.EXE", "SYNTHESIZE IT IN TRANSMUTE.EXE");
        panel.PathText.text = panel.PathWord;
        panel.TitleText.text = panel.TitleWord;
        EditorUtility.SetDirty(panel);
    }

    // ------------------------------------------------------------------
    // THE PAUSE MENU, PART 2: SECTORS, ARCHIVE, READER, MEDIA, CONTROLS
    // ------------------------------------------------------------------
    private const string CoreWorld = "Assets/Data/Worlds/World_Core.asset";
    private const float BoxHeight = 674f;   // the height of the content of a page
    private static readonly Color Rule = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f);
    private static readonly Color Pink = new Color(1f, 0.35f, 0.85f, 1f);

    [MenuItem("Elemento/UI/Pause Menu Slate (Sectors, Archive, Controls)")]
    private static void BuildMore()
    {
        string problem = MoreProblem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Pause Menu Slate (Sectors, Archive, Controls)", problem, "OK");
            return;
        }

        string message =
            "This will change " + PausePrefab + " (the player menu of the hub and of every level):\n\n" +
            "- CoresPage (SECTORS), ArchivePage, ReaderPage, MediaWindow and ControlsPage: moved onto the slate, the objects inside are drawn again\n" +
            "- first time only: the old objects of these pages go in OldPages (new, switched off, never in a build). Nothing is deleted\n" +
            "- first time only: 5 lines in Slate Pages, World_Core in Worlds, the sizes of the Controls page, GROUND POUND in green\n\n" +
            "The other values of the scripts stay. The other pages are not touched. No new asset.\n" +
            "Ctrl+Z does not undo a prefab file.";
        if (!EditorUtility.DisplayDialog("Put SECTORS, ARCHIVE and CONTROLS on the slate?", message, "Create", "Cancel")) return;

        GameObject root = PrefabUtility.LoadPrefabContents(PausePrefab);
        try
        {
            BuildMoreInto(root);
            PrefabUtility.SaveAsPrefabAsset(root, PausePrefab, out bool saved);
            if (saved) Debug.Log("Pause Menu Slate (Sectors, Archive, Controls): done, in " + PausePrefab);
            else Debug.LogError("Pause Menu Slate (Sectors, Archive, Controls): the prefab could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string MoreProblem()
    {
        string problem = PauseProblem();
        if (problem != null) return problem;

        CabinetMenu menu = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefab).GetComponent<CabinetMenu>();
        if (menu.Slate == null) return "Run Elemento > UI > Pause Menu Slate first.";
        foreach (Transform page in MorePages(menu)) if (page == null) return "The CabinetMenu has an empty slot: Cores, Archive, Reader or Controls Page, or Media Window.";
        if (menu.SectorsPanel == null || menu.ControlsPanel == null || menu.ControlsPanel.Pad == null || menu.BigAtom == null)
            return "The CabinetMenu has an empty slot: Sectors Panel, Controls Panel (or its Pad) or Big Atom.";
        if (menu.MediaWindow.VoiceSource == null || menu.MediaWindow.VideoPlayer == null || menu.MediaWindow.Oscilloscope == null)
            return "The Media Window has an empty slot: Voice Source, Video Player or Oscilloscope.";
        return AssetDatabase.LoadMainAssetAtPath(CoreWorld) == null ? "Not found: " + CoreWorld : null;
    }

    private static Transform[] MorePages(CabinetMenu menu)
    {
        return new[]
        {
            menu.CoresPage != null ? menu.CoresPage.transform : null,
            menu.ArchivePage != null ? menu.ArchivePage.transform : null,
            menu.ReaderPage != null ? menu.ReaderPage.transform : null,
            menu.MediaWindow != null ? menu.MediaWindow.transform : null,
            menu.ControlsPage != null ? menu.ControlsPage.transform : null
        };
    }

    // root = the content of the menu prefab
    internal static void BuildMoreInto(GameObject root)
    {
        LoadArt();
        CabinetMenu menu = root.GetComponent<CabinetMenu>();
        Transform content = menu.Slate.Content.transform;
        bool first = !menu.CoresPage.transform.IsChildOf(content);
        Tint(menu.Slate);

        // the scripts with tuned values leave the pages while they are drawn again
        Transform[] tuned = { menu.SectorsPanel.transform, menu.BigAtom.transform, menu.ControlsPanel.transform, menu.ControlsPanel.Pad.transform, menu.MediaWindow.Oscilloscope.transform };
        foreach (Transform part in tuned) part.SetParent(root.transform, false);
        if (first)
        {
            KeepOld(menu, root.transform);
            AddLines(menu);
        }

        BuildSectors(menu, content);
        BuildArchive(menu, content, first);
        BuildReader(menu, content);
        BuildMedia(menu, content);
        BuildControls(menu, content, first);

        foreach (Transform page in MorePages(menu)) SetLayer(page, content.gameObject.layer);
        EditorUtility.SetDirty(menu);
    }

    // the old objects of the pages: kept, switched off, outside of the Cabinet so the menu never goes through them
    private static void KeepOld(CabinetMenu menu, Transform root)
    {
        Transform old = Ui("OldPages", root);
        old.gameObject.tag = "EditorOnly";   // Unity's own tag: not in a build
        old.gameObject.SetActive(false);

        foreach (Transform page in MorePages(menu)) Empty(page, old);
        Empty(menu.SectorsPanel.transform, old);
        Empty(menu.ControlsPanel.transform, old);

        // these slots have no object any more: the title, the corner and the button names of the slate do it
        menu.WorldTitleText = menu.TotalText = menu.LeftColumnText = menu.RightColumnText = null;
        menu.ArchiveTitleText = menu.NoteTitleText = null;
        menu.BackButton = menu.ArchiveBackButton = menu.ReaderBackButton = menu.ControlsBackButton = null;
        menu.PreviousNoteButton = menu.NextNoteButton = null;
        menu.SectorsPanel.TitleText = null;
        menu.SectorsPanel.LeftColumn = null;
        menu.MediaWindow.Panel = null;
        menu.MediaWindow.TitleText = null;
        menu.MediaWindow.CloseButton = null;
        if (menu.MediaWindow.TryGetComponent(out Image dim)) dim.enabled = false;   // the slate is behind it now
    }

    private static void Empty(Transform page, Transform old)
    {
        if (page.childCount == 0) return;
        RectTransform box = Full(page.name, old);
        while (page.childCount > 0) page.GetChild(0).SetParent(box, false);
    }

    private static void AddLines(CabinetMenu menu)
    {
        CabinetMenu.Page[] pages = { CabinetMenu.Page.Cores, CabinetMenu.Page.Archive, CabinetMenu.Page.Reader, CabinetMenu.Page.Media, CabinetMenu.Page.Controls };
        CabinetMenu.SlatePage[] fresh = DefaultLines();
        foreach (CabinetMenu.Page page in pages)
            if (!System.Array.Exists(menu.SlatePages, line => line.Page == page))
                ArrayUtility.Add(ref menu.SlatePages, System.Array.Find(fresh, line => line.Page == page));

        WorldData core = Load<WorldData>(CoreWorld);
        if (!System.Array.Exists(menu.Worlds, world => world.Data == core))
            ArrayUtility.Add(ref menu.Worlds, new CabinetMenu.World { Data = core, Name = "CORE", ScenePrefix = core.ScenePrefix, LevelCount = core.LevelCount });
    }

    // the words written in the script
    private static CabinetMenu.SlatePage[] DefaultLines()
    {
        GameObject empty = new GameObject("Words") { hideFlags = HideFlags.HideAndDontSave };
        empty.SetActive(false);
        CabinetMenu.SlatePage[] lines = empty.AddComponent<CabinetMenu>().SlatePages;
        Object.DestroyImmediate(empty);
        return lines;
    }

    // a part with a tuned script goes back in its page. x and y = its middle
    private static void Put(Transform part, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = (RectTransform)part;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        rect.localScale = Vector3.one;
        rect.gameObject.SetActive(true);
    }

    private static TMP_Text Shrink(TMP_Text text, float smallest)
    {
        text.enableAutoSizing = true;   // a long one gets smaller
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = smallest;
        return text;
    }

    // ---- SECTORS ----
    private static void BuildSectors(CabinetMenu menu, Transform content)
    {
        Transform page = Move(menu.CoresPage, content);
        SectorsPanel panel = menu.SectorsPanel;
        panel.transform.SetParent(page, false);
        Stretch(panel.transform);
        Transform p = panel.transform;

        // the totals
        SectorMarks chip = Marks(p, "Chip", SectorMarks.MarkShape.Chip, 65f, 176f, 35f, 35f);
        SectorMarks diamond = Marks(p, "Diamond", SectorMarks.MarkShape.Diamond, 275f, 176f, 36f, 36f);
        foreach (SectorMarks mark in new[] { chip, diamond }) mark.Count = mark.Filled = 1;
        ProgressIconGraphic atom = Middle("Atom", p, 486f, 176f, 40f, 40f).gameObject.AddComponent<ProgressIconGraphic>();
        atom.raycastTarget = false;
        atom.color = Color.white;
        panel.Tinted = new Graphic[] { chip, diamond };
        panel.ChipsText = Total(p, "Chips", 103f);
        panel.DiamondsText = Total(p, "Diamonds", 313f);
        panel.AtomsText = Total(p, "Atoms", 522f);

        // the worlds
        menu.PreviousWorldButton = KeyName(p, "Previous", 1177f, out panel.PreviousText, TextAlignmentOptions.Right);
        menu.NextWorldButton = KeyName(p, "Next", 1385f, out panel.NextText, TextAlignmentOptions.Right);
        int count = menu.Worlds.Length;
        panel.WorldButtons = new Button[count];
        panel.WorldFrames = new Image[count];
        panel.WorldFills = new Image[count];
        for (int i = 0; i < count; i++)
        {
            RectTransform root = Middle("World" + (i + 1), p, 1402f - 30f * (count - i), 175f, 30f, 40f);
            Image touch = root.gameObject.AddComponent<Image>();
            touch.color = Color.clear;
            panel.WorldFills[i] = Line(root, "Fill", 2f, 7f, 26f, 26f, Color.white);
            Box2(root, "Frame", 6f, 11f, 18f, 18f, s_frame, Color.white);
            panel.WorldFrames[i] = root.Find("Frame").GetComponent<Image>();
            panel.WorldButtons[i] = Clickable(root, touch);
        }

        panel.Rows = new SectorsPanel.Row[20];
        for (int i = 0; i < panel.Rows.Length; i++)
            panel.Rows[i] = SectorRow(p, i, i < 10 ? ContentX : 750f, 213f + 62f * (i % 10));

        panel.EmptyText = Label(p, "Empty", "", ContentX, 440f, ContentWidth, 80f, 40f, s_text, Color.white, TextAlignmentOptions.Center, 6f);
        EditorUtility.SetDirty(panel);
    }

    private static TMP_Text Total(Transform parent, string name, float x)
    {
        return Label(parent, name, "0 / 0", x, 156f, 160f, 40f, 30f, s_text, Color.white, TextAlignmentOptions.Left, 3f);
    }

    private static Button KeyName(Transform parent, string name, float x, out TMP_Text text, TextAlignmentOptions align)
    {
        text = Label(parent, name, "[Q]", x, 156f, 50f, 38f, 20f, s_mono, Cyan, align, 1f);
        text.raycastTarget = true;
        return Clickable(text.transform, text);
    }

    // for the mouse only: the arrows cannot choose it
    private static Button Clickable(Transform part, Graphic graphic)
    {
        Button button = part.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    private static SectorsPanel.Row SectorRow(Transform parent, int index, float x, float y)
    {
        const float width = 685f, height = 53f, middle = height * 0.5f;
        RectTransform root = At("Row" + (index + 1).ToString("00"), parent, x, y, width, height);
        SectorsPanel.Row row = new SectorsPanel.Row { Root = root.gameObject };

        row.Back = Line(root, "Back", 0f, 0f, width, height, Color.black);
        row.Frame = Border(root, width, height);
        row.Name = Label(root, "Name", (index + 1).ToString("00"), 21f, 0f, 55f, height, 28f, s_text, Color.white, TextAlignmentOptions.Left, 3f);
        row.Extra = Shrink(Label(root, "Extra", "", 84f, 0f, 178f, height, 20f, s_mono, Color.white, TextAlignmentOptions.Left, 1f), 12f);
        row.Chips = Marks(root, "Chips", SectorMarks.MarkShape.Chip, 322f, middle, 28f, 36f);
        row.Diamonds = Marks(root, "Diamonds", SectorMarks.MarkShape.Diamond, 440f, middle, 28f, 32f);
        row.Atom = Middle("Atom", root, 517f, middle, 32f, 32f).gameObject.AddComponent<ProgressIconGraphic>();
        row.Atom.raycastTarget = false;
        row.Time = Label(root, "Time", "-:--.--", 543f, 0f, 120f, height, 23f, s_mono, Color.white, TextAlignmentOptions.Right, 1f);
        return row;
    }

    // ---- ARCHIVE ----
    private static void BuildArchive(CabinetMenu menu, Transform content, bool first)
    {
        const float width = 560f, inside = 502f, square = 118f;
        Transform page = Move(menu.ArchivePage, content);

        RectTransform box = Framed(page, "File", ContentX, ContentY, width, BoxHeight);
        box.Find("Frame").GetComponent<Image>().color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.75f);
        Put(menu.BigAtom.transform, box, width * 0.5f, 252f, 462f, 462f);
        menu.BigAtom.raycastTarget = false;
        if (first)
        {
            menu.BigAtom.color = Cyan;
            menu.BigAtom.MissingAlpha = 0.2f;
        }

        Line(box, "Rule", 1f, 508f, width - 2f, 1.5f, Rule);
        menu.PreviewText = Shrink(Label(box, "Name", "FILE_01", 29f, 526f, inside, 56f, 42f, s_text, Color.white, TextAlignmentOptions.Left, 2f), 24f);
        menu.PreviewInfoText = Shrink(Label(box, "Info", "LOCATION:", 29f, 582f, inside, 34f, 22f, s_mono, Color.white, TextAlignmentOptions.Left, 1f), 14f);
        Image bar = Line(box, "Bar", 29f, 631f, inside, 8f, BarBack);
        menu.FilesBar = Line(bar.transform, "Fill", 0f, 0f, 0f, 8f, Cyan);
        menu.FilesBarMark = Middle("Mark", bar.transform, 0f, 4f, 3f, 20f);
        Image mark = menu.FilesBarMark.gameObject.AddComponent<Image>();
        mark.color = Pink;
        mark.raycastTarget = false;

        Transform list = Full("Slots", page);
        menu.SlotButtons = new Button[NoteLibrary.NoteCount];
        for (int i = 0; i < menu.SlotButtons.Length; i++)
        {
            RectTransform root = At("Slot" + (i + 1).ToString("00"), list, 662f + 131f * (i % 6), ContentY + 139f * (i / 6), square, square);
            Image back = Line(root, "Back", 0f, 0f, square, square, Color.black);
            back.raycastTarget = true;
            Box2(root, "Frame", 0f, 0f, square, square, s_frame, Color.white);
            Label(root, "Cursor", ">", 13f, 0f, 24f, square, 26f, s_text, Color.white, TextAlignmentOptions.Left, 0f).enabled = false;
            Label(root, "Name", "??", 0f, 0f, square, square, 38f, s_text, Color.white, TextAlignmentOptions.Center, 2f);
            menu.SlotButtons[i] = root.gameObject.AddComponent<Button>();
            menu.SlotButtons[i].targetGraphic = back;
            menu.SlotButtons[i].transition = Selectable.Transition.None;
        }
    }

    // ---- READER ----
    private static void BuildReader(CabinetMenu menu, Transform content)
    {
        Transform page = Move(menu.ReaderPage, content);
        RectTransform box = Framed(page, "Text", ContentX, ContentY, ContentWidth, BoxHeight);
        TMP_Text body = Shrink(Label(box, "Body", "", 45f, 36f, ContentWidth - 90f, BoxHeight - 72f, 34f, s_mono, Color.white, TextAlignmentOptions.TopLeft, 0f), 24f);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.lineSpacing = 12f;
        menu.NoteBodyText = body;
    }

    // ---- MEDIA ----
    private static void BuildMedia(CabinetMenu menu, Transform content)
    {
        const float height = 548f, captionY = 716f, captionHeight = 78f;
        ArchiveMediaWindow window = menu.MediaWindow;
        Transform page = Move(window.gameObject, content);

        // everything stays inside this box
        RectTransform box = Framed(page, "Media", ContentX, ContentY, ContentWidth, height);
        RectTransform area = At("Area", box, 2f, 2f, ContentWidth - 4f, height - 4f);
        window.VideoImage = Inside("Video", area, area.sizeDelta).AddComponent<RawImage>();
        window.PictureImage = Inside("Picture", area, area.sizeDelta - Vector2.one * 20f).AddComponent<Image>();
        window.PictureImage.preserveAspect = true;
        window.PictureImage.raycastTarget = false;

        RectTransform wave = (RectTransform)window.Oscilloscope.transform;
        wave.SetParent(area, false);
        wave.anchorMin = wave.anchorMax = wave.pivot = new Vector2(0.5f, 0.5f);
        wave.anchoredPosition = Vector2.zero;
        wave.sizeDelta = new Vector2(1300f, 420f);
        window.Oscilloscope.color = Cyan;

        RectTransform caption = Framed(page, "Caption", ContentX, captionY, ContentWidth, captionHeight);
        window.CaptionText = Shrink(Label(caption, "Words", "", 24f, 6f, ContentWidth - 48f, captionHeight - 12f, 28f, s_text, Color.white, TextAlignmentOptions.Center, 1f), 16f);
        window.CaptionText.textWrappingMode = TextWrappingModes.Normal;
        window.StatusText = Label(page, "Status", "", ContentX, 802f, ContentWidth, 30f, 20f, s_mono, Cyan, TextAlignmentOptions.Center, 1f);

        // the button names of the slate say it
        New(ref window.EndedText, "A / SPACE : REPLAY      B / ESC : CLOSE", "> END OF FILE");
        New(ref window.ImageText, "B / ESC : CLOSE", "");
        EditorUtility.SetDirty(window);
    }

    // its place counts from the middle: the film moves it
    private static GameObject Inside(string name, Transform parent, Vector2 size)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        return rect.gameObject;
    }

    // ---- CONTROLS ----
    private static void BuildControls(CabinetMenu menu, Transform content, bool first)
    {
        Transform page = Move(menu.ControlsPage, content);
        ControlsPanel panel = menu.ControlsPanel;
        GamepadGraphic pad = panel.Pad;
        Clear(panel.transform);
        Put(panel.transform, page, Width * 0.5f, ContentY + BoxHeight * 0.5f - 28f, ContentWidth, BoxHeight);
        Put(pad.transform, panel.transform, ContentWidth * 0.5f, BoxHeight * 0.5f, ContentWidth, BoxHeight);
        pad.raycastTarget = false;

        if (first)
        {
            panel.TextX = 432f;
            panel.ElbowX = 394f;
            panel.ColumnTop = 300f;
            panel.ColumnBottom = -290f;
            panel.BottomText = new Vector2(112f, -245f);
            pad.Zoom = 0.86f;
            pad.UsedFill = 0.1f;
            foreach (ControlsPanel.Entry entry in panel.Entries)
                if (entry.NeedsPower && entry.Power == PowerUpType.Earth) entry.Accent = new Color(0.302f, 1f, 0.431f, 1f);   // #4DFF6E
        }

        string[,] letters =
        {
            { "buttonSouth", "A" }, { "buttonEast", "B" }, { "buttonWest", "X" }, { "buttonNorth", "Y" },
            { "leftTrigger", "LT" }, { "rightTrigger", "RT" }, { "leftShoulder", "LB" }, { "rightShoulder", "RB" }
        };
        panel.Letters = new ControlsPanel.Letter[letters.GetLength(0)];
        for (int i = 0; i < panel.Letters.Length; i++)
        {
            TMP_Text letter = PadText(panel.transform, "Letter_" + letters[i, 1], letters[i, 1], 60f, 40f, 24f, s_text, TextAlignmentOptions.Center);
            GamepadGraphic.TryGetSpot(letters[i, 0], out GamepadGraphic.Spot spot);
            letter.rectTransform.anchoredPosition = spot.Position * pad.Zoom;
            panel.Letters[i] = new ControlsPanel.Letter { Control = letters[i, 0], Text = letter };
        }

        // ControlsPanel places them when the page opens
        panel.Texts = new TMP_Text[12];
        panel.SmallTexts = new TMP_Text[12];
        for (int i = 0; i < panel.Texts.Length; i++)
        {
            panel.Texts[i] = PadText(panel.transform, "Label" + (i + 1).ToString("00"), "", 290f, 38f, panel.LabelSize, s_text, TextAlignmentOptions.Left);
            panel.SmallTexts[i] = PadText(panel.transform, "Key" + (i + 1).ToString("00"), "", 290f, 24f, panel.SmallSize, s_mono, TextAlignmentOptions.Left);
            panel.Texts[i].characterSpacing = 3f;
            panel.Texts[i].gameObject.SetActive(false);
            panel.SmallTexts[i].gameObject.SetActive(false);
        }
        EditorUtility.SetDirty(panel);
        EditorUtility.SetDirty(pad);
    }

    // the drawing counts from its middle
    private static TMP_Text PadText(Transform parent, string name, string words, float width, float height, float size, TMP_FontAsset font, TextAlignmentOptions align)
    {
        TMP_Text text = Label(parent, name, words, 0f, 0f, width, height, size, font, Color.white, align, 0f);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static RectTransform Framed(Transform parent, string name, float x, float y, float width, float height)
    {
        RectTransform box = At(name, parent, x, y, width, height);
        Line(box, "Back", 0f, 0f, width, height, new Color(0f, 0.03f, 0.05f, 0.85f));
        Box2(box, "Frame", 0f, 0f, width, height, s_frame, new Color(0.27f, 0.4f, 0.46f, 0.75f));
        return box;
    }

    private static Image Border(Transform parent, float width, float height)
    {
        Box2(parent, "Frame", 0f, 0f, width, height, s_frame, Color.white);
        return parent.Find("Frame").GetComponent<Image>();
    }

    // x and y = the middle, from the top left of the parent: the shapes drawn by code start from there
    private static RectTransform Middle(string name, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = At(name, parent, x, y, width, height);
        rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static RectTransform Clear(Transform part)
    {
        for (int i = part.childCount - 1; i >= 0; i--) Object.DestroyImmediate(part.GetChild(i).gameObject);
        return (RectTransform)part;
    }

    // an object with a tuned script: it keeps its values, it fills the page and it is empty again
    private static void Stretch(Transform part)
    {
        RectTransform rect = Clear(part);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void LoadArt()
    {
        s_title = Load<TMP_FontAsset>(CardArt + "PC_ArchivoBlack_SDF.asset");
        s_text = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        s_mono = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        s_frame = Load<Sprite>(CardArt + "T_PC_Frame.png");
    }

    private static void SetLayer(Transform part, int layer)
    {
        part.gameObject.layer = layer;
        foreach (Transform child in part) SetLayer(child, layer);
    }
}
