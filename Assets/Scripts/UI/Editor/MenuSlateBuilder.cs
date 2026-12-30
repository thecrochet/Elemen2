using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SkinShopBuilder;

// EDITOR ONLY. Elemento > UI > Title Menu Slates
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
        Transform page = Move(menu.OptionsPage, content);
        RectTransform list = At("Rows", page, ContentX, ContentY, ContentWidth, 9f * RowHeight + 8f * RowGap);

        // the 3 lines made at Play (stick, vibration, shake) find their place by themselves
        VerticalLayoutGroup column = list.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = RowGap;
        column.childControlWidth = column.childControlHeight = false;
        column.childForceExpandWidth = column.childForceExpandHeight = false;

        menu.MasterButton = BuildOptionRow(list, "MasterButton", menu.MasterWord, ContentWidth, true);
        menu.SfxButton = BuildOptionRow(list, "SfxButton", menu.SfxWord, ContentWidth, true);
        menu.MusicButton = BuildOptionRow(list, "MusicButton", menu.MusicWord, ContentWidth, true);
        menu.FullscreenButton = BuildOptionRow(list, "FullscreenButton", "FULLSCREEN", ContentWidth, true);
        menu.TimerButton = BuildOptionRow(list, "TimerButton", menu.TimerWord, ContentWidth, true);
        menu.FlashButton = BuildOptionRow(list, "FlashButton", menu.FlashWord, ContentWidth, true);
        menu.OptionsBackButton = null;   // its place is taken by the button name at the bottom

        // empty = found by their name
        if (menu.OptionsPage.TryGetComponent(out StickSensitivityRow stick)) { stick.LineToCopy = null; stick.BackButton = null; }
        if (menu.OptionsPage.TryGetComponent(out VibrationRow vibration)) { vibration.LineToCopy = null; vibration.BackButton = null; }
        if (menu.OptionsPage.TryGetComponent(out CameraShakeRow shake)) { shake.LineToCopy = null; shake.BackButton = null; }
    }

    private static void BuildQuestion(MainMenu menu, Transform content)
    {
        const float width = 420f;
        Transform page = Move(menu.ConfirmPage, content);

        menu.QuestionText = Label(page, "Question", "ERASE ENTRY 1?", ContentX, 270f, ContentWidth, 160f, 46f, s_text, Color.white,
                                  TextAlignmentOptions.Center, 4f);
        menu.YesButton = BuildOptionRow(page, "YesButton", "YES", width, false);
        menu.NoButton = BuildOptionRow(page, "NoButton", "NO", width, false);
        ((RectTransform)menu.YesButton.transform).anchoredPosition = new Vector2((Width - width) * 0.5f, -500f);
        ((RectTransform)menu.NoButton.transform).anchoredPosition = new Vector2((Width - width) * 0.5f, -500f - RowHeight - RowGap);
    }

    // an existing page keeps its object and its scripts, only what is inside is drawn again
    private static Transform Move(GameObject page, Transform content)
    {
        RectTransform rect = (RectTransform)page.transform;
        rect.SetParent(content, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        for (int i = rect.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rect.GetChild(i).gameObject);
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
        return slate;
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
    internal static Button BuildOptionRow(Transform parent, string name, string words, float width, bool withValue)
    {
        LoadArt();
        RectTransform root = At(name, parent, 0f, 0f, width, RowHeight);

        Image back = Line(root, "Back", 0f, 0f, width, RowHeight, Color.black);
        back.raycastTarget = true;
        Box2(root, "Frame", 0f, 0f, width, RowHeight, s_frame, Color.white);
        Label(root, "Cursor", ">", 18f, 0f, 30f, RowHeight, 30f, s_text, Color.white, TextAlignmentOptions.Left, 0f).enabled = false;
        Label(root, "Name", words, 54f, 0f, width - 74f, RowHeight, 30f, s_text, Color.white, TextAlignmentOptions.Left, 3f);

        if (withValue)
        {
            Image bar = Line(root, "Bar", 800f, 29f, 420f, 8f, BarBack);
            Line(bar.transform, "Fill", 0f, 0f, 420f, 8f, Cyan);
            Label(root, "Value", "0", width - 324f, 0f, 300f, RowHeight, 24f, s_mono, Cyan, TextAlignmentOptions.Right, 1f);
        }

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.transition = Selectable.Transition.None;   // the slate draws the selected look
        return button;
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
