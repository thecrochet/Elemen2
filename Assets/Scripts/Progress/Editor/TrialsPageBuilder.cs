using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SkinShopBuilder;
using Kind = TrialCatalog.TrialKind;
using Trial = TrialCatalog.Trial;

// EDITOR ONLY. GameObject > Elemento > UI > Trials Page
// Adds the page TRIALS and its gold card to the ElementoMenu prefab, so the hub and every level get them. Says what it makes and asks first.
// It can run again: the page and the card are drawn again, the values of TrialsPanel and TrialCard stay. An existing TrialCatalog is never changed.
public static class TrialsPageBuilder
{
    private const string MenuPrefab = "Assets/Prefabs/UI/ElementoMenu.prefab";
    private const string CatalogPath = "Assets/Data/TrialCatalog.asset";
    private const string SkinsPath = "Assets/Data/SkinCatalog.asset";
    private const string FirePath = "Assets/Data/Worlds/World_Fire.asset";
    private const string RacePath = "Assets/Data/Hub/Race_Fire.asset";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string ShopArt = "Assets/ART/Materials/Hub/Shop/";

    private const float Width = 1480f, Height = 960f;    // the slate, the same as the page TRANSMUTATIONS
    private const float Around = 70f;                    // space for the light around its frame
    private const int Lines = 6;
    private const int CardOrder = 70;                    // above the end card (60) and the menu (50)

    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.4f, 1f);

    private static TMP_FontAsset s_title, s_text, s_mono;
    private static Sprite s_frame;

    [MenuItem("GameObject/Elemento/UI/Trials Page (add to the player menu)", false, 65)]
    private static void Build(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeObject) return;

        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Trials Page", problem, "OK");
            return;
        }

        bool catalog = AssetDatabase.LoadAssetAtPath<TrialCatalog>(CatalogPath) != null;
        string message =
            "This will change " + MenuPrefab + " (the player menu of the hub and of every level):\n\n" +
            "- TrialsPage: the title, 12 cards, the button names\n" +
            "- TrialsButton in the main list, under SECTORS\n" +
            "- TrialCard: the small gold card, bottom right\n\n" +
            (catalog ? CatalogPath + " exists: it is not changed.\n\n" : "It creates " + CatalogPath + " with 12 trials.\n\n") +
            "If the page already exists it is drawn again. The values of its scripts stay. The other pages are not touched.";
        if (!EditorUtility.DisplayDialog("Add the Trials page?", message, "Create", "Cancel")) return;

        BuildInPrefab();
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return "Close the open prefab first.";

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPrefab);
        CabinetMenu menu = prefab != null ? prefab.GetComponent<CabinetMenu>() : null;
        if (menu == null) return "No CabinetMenu found on " + MenuPrefab;
        if (menu.ScreenImage == null || menu.CoresButton == null || menu.IsotopesPage == null)
            return "The CabinetMenu has an empty slot: Screen Image, Cores Button or Isotopes Page.";

        foreach (string path in new[] { SkinsPath, FirePath, RacePath })
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return "Not found: " + path;
        return null;
    }

    private static void BuildInPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MenuPrefab);
        try
        {
            CabinetMenu menu = root.GetComponent<CabinetMenu>();
            BuildInto(menu, GetCatalog(menu));
            PrefabUtility.SaveAsPrefabAsset(root, MenuPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Trials Page: done, in " + MenuPrefab);
    }

    // ------------------------------------------------------------------
    // THE LIST
    // ------------------------------------------------------------------
    private static TrialCatalog GetCatalog(CabinetMenu menu)
    {
        TrialCatalog catalog = AssetDatabase.LoadAssetAtPath<TrialCatalog>(CatalogPath);
        if (catalog != null) return catalog;

        WorldData fire = Load<WorldData>(FirePath);
        catalog = ScriptableObject.CreateInstance<TrialCatalog>();
        catalog.Skins = Load<SkinCatalog>(SkinsPath);

        // the same worlds as the counters of the menu
        List<WorldData> worlds = new List<WorldData>();
        foreach (CabinetMenu.World world in menu.Worlds)
            if (world.Data != null) worlds.Add(world.Data);
        catalog.Worlds = worlds.ToArray();

        catalog.Trials = new[]
        {
            New("first_spark", "FIRST SPARK", "Finish the tutorial", Kind.Tutorial, 1),
            New("firewall_down", "FIREWALL DOWN", "Beat the Fire boss", Kind.Power, 1, trial => trial.Power = PowerUpType.Fire),
            New("overclocked", "OVERCLOCKED", "Collect {0} chips", Kind.Chips, 24),
            New("full_speed", "FULL SPEED", "Get all {0} chips of World 1", Kind.WorldChips, 0, trial => trial.World = fire),
            New("crystallized", "CRYSTALLIZED", "Find {0} diamonds", Kind.Diamonds, 24),
            New("pure_sample", "PURE SAMPLE", "3 chips, all diamonds and the atom in one level", Kind.PerfectLevel, 1),
            New("exhausted", "EXHAUSTED", "Win the atom of the Fire race", Kind.RaceAtom, 1, trial => trial.Race = Load<HubRaceData>(RacePath)),
            New("collector", "COLLECTOR", "Own {0} samples", Kind.Skins, 5),
            New("stable", "STABLE", "Finish {0} different levels without dying", Kind.CleanLevels, 10),
            New("chain_reaction", "CHAIN REACTION", "Finish {0} levels in a row without dying, using NEXT LEVEL", Kind.CleanChain, 3),
            New("cold_blooded", "COLD BLOODED", "Beat the Fire boss without dying", Kind.CleanLevel, 1, trial => { trial.World = fire; trial.Level = fire.LevelCount; }),
            New("half_life", "HALF-LIFE", "Die {0} times", Kind.Deaths, 100),
        };

        AssetDatabase.CreateAsset(catalog, CatalogPath);
        AssetDatabase.SaveAssetIfDirty(catalog);
        return catalog;
    }

    private static Trial New(string id, string name, string text, Kind kind, int target, System.Action<Trial> more = null)
    {
        Trial trial = new Trial { Id = id, Name = name, Text = text, Kind = kind, Target = target };
        more?.Invoke(trial);
        return trial;
    }

    // ------------------------------------------------------------------
    // THE MENU
    // ------------------------------------------------------------------
    private static void BuildInto(CabinetMenu menu, TrialCatalog catalog)
    {
        s_title = Load<TMP_FontAsset>(CardArt + "PC_ArchivoBlack_SDF.asset");
        s_text = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        s_mono = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        s_frame = Load<Sprite>(CardArt + "T_PC_Frame.png");

        Transform screen = menu.ScreenImage.transform;
        Transform page = screen.Find("TrialsPage");
        if (page == null)
        {
            page = Full("TrialsPage", screen);
            page.SetSiblingIndex(menu.IsotopesPage.transform.GetSiblingIndex() + 1);
        }

        TrialsPanel panel = Keep<TrialsPanel>(page);
        panel.Catalog = catalog;
        BuildSlate(panel, page);
        page.gameObject.SetActive(false);

        menu.TrialsPage = page.gameObject;
        menu.TrialsPanel = panel;
        if (menu.TrialsButton == null && menu.Slate == null)   // on the slate, the list is drawn by Pause Menu Slate
        {
            GameObject copy = Object.Instantiate(menu.CoresButton.gameObject, menu.CoresButton.transform.parent);
            copy.name = "TrialsButton";
            copy.transform.SetSiblingIndex(menu.CoresButton.transform.GetSiblingIndex() + 1);
            copy.GetComponentInChildren<TMP_Text>(true).text = "TRIALS";
            menu.TrialsButton = copy.GetComponent<Button>();
        }

        BuildCard(menu, catalog);
    }

    private static T Keep<T>(Transform t) where T : Component
    {
        return t.TryGetComponent(out T part) ? part : t.gameObject.AddComponent<T>();
    }

    // ------------------------------------------------------------------
    // THE PAGE. Positions are pixels from the top left of the slate
    // ------------------------------------------------------------------
    private static void BuildSlate(TrialsPanel panel, Transform page)
    {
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

        panel.MenuText = Label(c, "Menu_Word", panel.MenuWord, 45f, 24f, 400f, 30f, 18f, s_mono, Cyan, TextAlignmentOptions.Left, 6f);
        panel.PathText = Label(c, "Path_Word", panel.PathWord, 1034f, 24f, 400f, 30f, 18f, s_mono, Cyan, TextAlignmentOptions.Right, 6f);
        panel.TitleText = Label(c, "Title", panel.TitleWord, 387f, 43f, 230f, 80f, 57f, s_title, Color.white, TextAlignmentOptions.Left, 0f);
        panel.TitleText.fontSharedMaterial = Load<Material>(ShopArt + "M_UI_Shop_Title.mat");
        panel.SubtitleText = Label(c, "Subtitle", "", 640f, 49f, 520f, 76f, 44f, s_text, Color.white, TextAlignmentOptions.Left, 8f);
        Line(c, "Top_Line", 45f, 133f, 1390f, 1.5f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f));

        panel.Rows = new TrialRow[Lines * 2];
        for (int i = 0; i < panel.Rows.Length; i++)
            panel.Rows[i] = BuildRow(c, i, 45f + 705f * (i % 2), 156f + 112f * (i / 2));

        // only for a list longer than 12
        Image bar = Line(c, "Scroll", 1449f, 156f, 4f, 112f * (Lines - 1) + 98f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.15f));
        panel.ScrollBack = bar.rectTransform;
        panel.ScrollHandle = Line(bar.transform, "Handle", 0f, 0f, 4f, 100f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f)).rectTransform;
        bar.gameObject.SetActive(false);

        // the button names
        RectTransform names = Ui("Buttons", c);
        names.anchorMin = names.anchorMax = new Vector2(0.5f, 1f);
        names.anchoredPosition = new Vector2(0f, -907f);
        names.sizeDelta = new Vector2(800f, 50f);
        HorizontalLayoutGroup row = names.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 36f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;
        panel.SelectText = Label(names, "Select", "[STICK] SELECT", 0f, 0f, 200f, 50f, 27f, s_text, Color.white, TextAlignmentOptions.Center, 6f);
        panel.BackText = Label(names, "Back", "[B] BACK", 0f, 0f, 120f, 50f, 27f, s_text, Color.white, TextAlignmentOptions.Center, 6f);
    }

    private static TrialRow BuildRow(Transform parent, int index, float x, float y)
    {
        const float width = 685f, height = 98f;
        RectTransform root = At("Trial_" + (index + 1).ToString("00"), parent, x, y, width, height);
        TrialRow row = root.gameObject.AddComponent<TrialRow>();
        row.Root = root;

        row.Back = Line(root, "Back", 0f, 0f, width, height, Color.black);
        row.Frame = Border(root, "Frame", 0f, 0f, width, height);
        row.Cursor = Border(root, "Cursor", -5f, -5f, width + 10f, height + 10f);
        row.Cursor.color = new Color(1f, 1f, 1f, 0.8f);
        row.Cursor.enabled = false;

        row.Badge = At("Badge", root, 21f, 20f, 50f, 58f).gameObject.AddComponent<HexBadge>();
        row.Badge.raycastTarget = false;

        row.NameText = Label(root, "Name", "NAME", 94f, 12f, 400f, 34f, 27f, s_text, Color.white, TextAlignmentOptions.Left, 3f);
        row.StateText = Label(root, "State", "0 / 1", 463f, 14f, 200f, 34f, 20f, s_mono, Cyan, TextAlignmentOptions.Right, 1f);
        row.Text = Label(root, "Text", "TEXT", 94f, 43f, 570f, 26f, 18f, s_mono, Color.white, TextAlignmentOptions.Left, 1f);
        row.Text.enableAutoSizing = true;      // a long text gets smaller
        row.Text.fontSizeMin = 12f;
        row.Text.fontSizeMax = 18f;

        row.BarBack = Line(root, "Bar", 94f, 75f, 570f, 8f, new Color(0.12f, 0.18f, 0.21f, 1f)).rectTransform;
        row.BarFill = Line(row.BarBack, "Fill", 0f, 0f, 570f, 8f, Cyan);
        return row;
    }

    private static Image Border(Transform parent, string name, float x, float y, float width, float height)
    {
        Image image = Line(parent, name, x, y, width, height, Color.white);
        image.sprite = s_frame;
        image.type = Image.Type.Sliced;
        image.fillCenter = false;
        return image;
    }

    // ------------------------------------------------------------------
    // THE GOLD CARD: its own canvas, above everything
    // ------------------------------------------------------------------
    private static void BuildCard(CabinetMenu menu, TrialCatalog catalog)
    {
        Transform home = menu.transform.Find("TrialCard");
        if (home == null) home = Full("TrialCard", menu.transform);
        TrialCard card = Keep<TrialCard>(home);
        card.Catalog = catalog;

        Canvas canvas = Keep<Canvas>(home);
        canvas.overrideSorting = true;
        canvas.sortingOrder = CardOrder;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        card.Canvas = canvas;
        card.Group = Keep<CanvasGroup>(home);
        card.Group.interactable = false;
        card.Group.blocksRaycasts = false;

        Remove(home, "Box");
        RectTransform box = Ui("Box", home);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0f);
        box.anchoredPosition = new Vector2(-40f, 30f);
        box.sizeDelta = new Vector2(card.MinWidth, 75f);
        card.Box = box;

        Image back = Full("Back", box).gameObject.AddComponent<Image>();
        back.color = new Color(0.1f, 0.075f, 0.015f, 0.96f);
        back.raycastTarget = false;
        Image frame = Full("Frame", box).gameObject.AddComponent<Image>();
        frame.sprite = s_frame;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.color = Gold;
        frame.raycastTarget = false;

        HexBadge badge = At("Badge", box, 21f, 16f, 40f, 44f).gameObject.AddComponent<HexBadge>();
        badge.raycastTarget = false;
        badge.color = Gold;
        badge.Won = true;
        badge.Outline = 2.5f;

        card.LabelText = Label(box, "Label", card.OneWord, 81f, 10f, 400f, 26f, 18f, s_mono, Gold, TextAlignmentOptions.Left, 1f);
        card.NameText = Label(box, "Name", "COLLECTOR", 81f, 32f, 400f, 34f, 27f, s_text, Color.white, TextAlignmentOptions.Left, 1f);
        canvas.enabled = false;
    }
}
