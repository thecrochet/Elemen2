using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SkinShopBuilder;

// EDITOR ONLY. GameObject > Elemento > UI > Isotopes Page
// Adds the page TRANSMUTATIONS (code name: isotopes) to the ElementoMenu prefab, so the hub and every level get it. Says what it makes and asks first.
// It can run again: the page is drawn again, and the values of IsotopesPanel, IsotopeTable and IsotopesStage stay.
// (In Shop/Editor and not next to the other menu builders: it uses the parts of the shop's builders.)
public static class IsotopesPageBuilder
{
    private const string MenuPrefab = "Assets/Prefabs/UI/ElementoMenu.prefab";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string ShopArt = "Assets/ART/Materials/Hub/Shop/";
    private const string CatalogPath = "Assets/Data/SkinCatalog.asset";

    private const float Width = 1480f, Height = 960f;    // the slate, like the size in M_UI_Iso_Slate at Play
    private const float Around = 70f;                    // space for the light around its frame

    // The main list must hold 11 lines (TRIALS comes next): 11 x 48 + 10 x 6 = 588, and it ends above the button names
    private const float LineHeight = 48f, LineText = 36f;

    [MenuItem("GameObject/Elemento/UI/Isotopes Page (add to the player menu)", false, 64)]
    private static void Build(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeObject) return;

        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Isotopes Page", problem, "OK");
            return;
        }

        const string message =
            "This will change " + MenuPrefab + " (the player menu of the hub and of every level):\n\n" +
            "- IsotopesPage: the periodic table of the skins, the card, the note, the button names\n" +
            "- IsotopesStage (switched OFF): the photo place, 36 small balls, 1 big ball, 2 cameras\n" +
            "The main list is not changed if it is already on the slate (Elemento > UI > Pause Menu Slate).\n\n" +
            "In " + ShopArt + ", only if missing: M_UI_Iso_Ball, M_UI_Iso_BallGrey\n\n" +
            "If the page already exists it is drawn again. The values of its 3 scripts stay.";
        if (!EditorUtility.DisplayDialog("Add the Isotopes page?", message, "Create", "Cancel")) return;

        BuildInPrefab();
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return "Close the open prefab first.";

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPrefab);
        CabinetMenu menu = prefab != null ? prefab.GetComponent<CabinetMenu>() : null;
        if (menu == null) return "No CabinetMenu found on " + MenuPrefab;
        if (menu.ScreenImage == null || menu.PowersButton == null || menu.PowersPage == null)
            return "The CabinetMenu has an empty slot: Screen Image, Powers Button or Powers Page.";
        if (Shader.Find("Elemento/UI/IsotopeBall") == null) return "Shader not found: Elemento/UI/IsotopeBall";
        return null;
    }

    private static void BuildInPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MenuPrefab);
        try
        {
            BuildInto(root.GetComponent<CabinetMenu>());
            PrefabUtility.SaveAsPrefabAsset(root, MenuPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Isotopes Page: done, in " + MenuPrefab);
    }

    private static void BuildInto(CabinetMenu menu)
    {
        Transform screen = menu.ScreenImage.transform;

        // ---------------- the page and its 3 scripts: kept if they exist ----------------
        Transform page = screen.Find("IsotopesPage");
        if (page == null)
        {
            page = Full("IsotopesPage", screen);
            page.SetSiblingIndex(menu.PowersPage.transform.GetSiblingIndex() + 1);
        }
        IsotopesPanel panel = Keep<IsotopesPanel>(page);
        IsotopeTable table = Keep<IsotopeTable>(page);
        if (table.Catalog == null) table.Catalog = Load<SkinCatalog>(CatalogPath);

        Transform home = menu.transform.Find("IsotopesStage");
        if (home == null) home = Empty("IsotopesStage", menu.transform, Vector3.zero);
        IsotopesStage stage = Keep<IsotopesStage>(home);
        IsotopeTableBuilder.BuildStage(stage);

        panel.Table = table;
        panel.Stage = stage;
        BuildSlate(panel, table, page);
        page.gameObject.SetActive(false);

        // ---------------- the menu ----------------
        menu.IsotopesPage = page.gameObject;
        menu.IsotopesPanel = panel;
        menu.IsotopesButton = MakeButton(menu);
        menu.HideOnIsotopes = new[] { screen.Find("SlateFrame").gameObject, screen.Find("Footer").gameObject, screen.Find("Scanlines").gameObject };

        if (menu.Slate != null) return;   // the list is on the slate: it has its own look
        foreach (Transform line in menu.PowersButton.transform.parent)
        {
            if (!line.TryGetComponent(out Button _)) continue;
            RectTransform rect = (RectTransform)line;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, LineHeight);
            line.GetComponentInChildren<TMP_Text>(true).fontSize = LineText;
        }
    }

    private static T Keep<T>(Transform t) where T : Component
    {
        return t.TryGetComponent(out T part) ? part : t.gameObject.AddComponent<T>();
    }

    private static Button MakeButton(CabinetMenu menu)
    {
        if (menu.IsotopesButton != null || menu.Slate != null) return menu.IsotopesButton;

        GameObject copy = Object.Instantiate(menu.PowersButton.gameObject, menu.PowersButton.transform.parent);
        copy.name = "IsotopesButton";
        copy.transform.SetSiblingIndex(menu.PowersButton.transform.GetSiblingIndex() + 1);
        copy.GetComponentInChildren<TMP_Text>(true).text = "TRANSMUTATIONS";
        return copy.GetComponent<Button>();
    }

    // ------------------------------------------------------------------
    // THE SLATE. Positions are pixels from its top left
    // ------------------------------------------------------------------
    private static void BuildSlate(IsotopesPanel panel, IsotopeTable table, Transform page)
    {
        TMP_FontAsset titleFont = Load<TMP_FontAsset>(CardArt + "PC_ArchivoBlack_SDF.asset");
        TMP_FontAsset textFont = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        TMP_FontAsset monoFont = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        Sprite frame = Load<Sprite>(CardArt + "T_PC_Frame.png");
        Color cyan = IsotopeTableBuilder.Cyan;

        Remove(page, "Slate");
        RectTransform slate = Ui("Slate", page);
        slate.sizeDelta = new Vector2(Width, Height);
        panel.Slate = slate;

        // the dark screen and its frame, drawn by the shader. A little bigger, for the light around it
        RectTransform back = Full("Screen", slate);
        back.offsetMin = -Vector2.one * Around;
        back.offsetMax = Vector2.one * Around;
        Image screen = back.gameObject.AddComponent<Image>();
        screen.material = Load<Material>(ShopArt + "M_UI_Iso_Slate.mat");
        screen.raycastTarget = false;
        panel.Screen = screen;

        RectTransform c = Full("Content", slate);
        panel.Content = c.gameObject.AddComponent<CanvasGroup>();
        panel.Content.blocksRaycasts = false;

        // the top
        panel.MenuText = Label(c, "Menu_Word", panel.MenuWord, 45f, 24f, 400f, 30f, 18f, monoFont, cyan, TextAlignmentOptions.Left, 6f);
        panel.PathText = Label(c, "Path_Word", panel.PathWord, 1034f, 24f, 400f, 30f, 18f, monoFont, cyan, TextAlignmentOptions.Right, 6f);
        panel.TitleText = Label(c, "Title", panel.TitleWord, 352f, 52f, 330f, 80f, 57f, titleFont, Color.white, TextAlignmentOptions.Left, 0f);
        panel.TitleText.fontSharedMaterial = Load<Material>(ShopArt + "M_UI_Shop_Title.mat");
        panel.SubtitleText = Label(c, "Subtitle", panel.SubtitleWord, 688f, 58f, 520f, 76f, 44f, textFont, Color.white, TextAlignmentOptions.Left, 8f);
        Line(c, "Top_Line", 33f, 143f, 1414f, 1.5f, new Color(cyan.r, cyan.g, cyan.b, 0.6f));

        // the middle
        IsotopeTableBuilder.BuildTable(table, panel, c);
        IsotopeTableBuilder.BuildLegend(table, panel, c);

        // the note
        Box2(c, "Note_Frame", 45f, 723f, 1390f, 74f, frame, new Color(cyan.r, cyan.g, cyan.b, 0.22f));
        panel.NoteLabel = Label(c, "Note_Label", panel.NoteWord, 64f, 728f, 200f, 26f, 16f, monoFont, cyan, TextAlignmentOptions.Left, 2f);
        panel.NoteText = Label(c, "Note", "", 64f, 750f, 1352f, 34f, 22f, monoFont, Color.white, TextAlignmentOptions.Left, 1f);
        panel.NoteText.enableAutoSizing = true;      // a long note gets smaller
        panel.NoteText.fontSizeMin = 12f;
        panel.NoteText.fontSizeMax = 22f;
        Line(c, "Bottom_Line", 33f, 817f, 1414f, 1.5f, new Color(cyan.r, cyan.g, cyan.b, 0.5f));

        // the button names: the box follows the length of the words
        RectTransform bar = Ui("Buttons", c);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
        bar.anchoredPosition = new Vector2(0f, -869f);
        bar.sizeDelta = new Vector2(800f, 64f);
        Image box = bar.gameObject.AddComponent<Image>();
        box.sprite = frame;
        box.type = Image.Type.Sliced;
        box.fillCenter = false;
        box.color = new Color(cyan.r, cyan.g, cyan.b, 0.45f);
        box.raycastTarget = false;

        HorizontalLayoutGroup row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(37, 33, 0, 0);
        row.spacing = 40f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;
        ContentSizeFitter fit = bar.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        panel.WearText = Label(bar, "Wear", "[A] TRANSMUTE", 0f, 0f, 300f, 64f, 27f, textFont, Color.white, TextAlignmentOptions.Center, 6f);
        panel.SelectText = Label(bar, "Select", "[STICK] SELECT", 0f, 0f, 200f, 64f, 27f, textFont, Color.white, TextAlignmentOptions.Center, 6f);
        panel.BackText = Label(bar, "Back", "[B] BACK", 0f, 0f, 120f, 64f, 27f, textFont, Color.white, TextAlignmentOptions.Center, 6f);

        // the bottom
        panel.FooterLeftText = Label(c, "Footer_Left", panel.FooterLeft, 45f, 917f, 700f, 30f, 17f, monoFont, cyan, TextAlignmentOptions.Left, 1f);
        panel.FooterRightText = Label(c, "Footer_Right", panel.FooterRight, 834f, 917f, 600f, 30f, 17f, monoFont, cyan, TextAlignmentOptions.Right, 1f);
    }
}
