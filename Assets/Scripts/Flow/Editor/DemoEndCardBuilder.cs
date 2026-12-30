using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Elemento > Hub > Build Demo End Card
// Makes the prefab of the end of the web demo and places it in HUB.unity, linked to Lock_Earth. Lists everything first and asks.
public static class DemoEndCardBuilder
{
    private const string MenuName = "Elemento/Hub/Build Demo End Card";
    private const string DialogTitle = "Build Demo End Card";
    private const string RootName = "DemoEndCard";
    private const string PrefabFolder = "Assets/Prefabs/Hub/UI";
    private const string PrefabPath = PrefabFolder + "/DemoEndCard.prefab";
    private const string FontFolder = "Assets/ART/Fonts/TMP/";
    private const string WorldFolder = "Assets/Data/Worlds/";
    private const string LockId = "Earth";
    // the other fonts have no @
    private const string ContactFontPath = "Assets/Prefabs/UI/PowerCard/Art/PC_ShareTechMono_SDF.asset";
    private const string AuthorName = "ALEXANDRE GIBAULT";
    private const string AuthorMail = "alexandregibault@hotmail.com";

    private static readonly string[] Names = { "WORLD 1", "WORLD 2", "???", "???", "???" };   // the real names come later, on the prefab
    private const float WorldStep = 230f;   // distance between two worlds
    private const float WorldY = 10f;

    private static readonly Color Ink = new Color(0.92f, 0.95f, 1f, 1f);
    private static readonly Color Cyan = new Color(0.35f, 0.95f, 1f, 1f);

    [MenuItem(MenuName)]
    private static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Say("Stop Play mode first."); return; }

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.EndsWith("/HUB.unity")) { Say("Open Assets/Scenes/Hub/HUB.unity first."); return; }
        if (Object.FindFirstObjectByType<DemoEndCard>(FindObjectsInactive.Include) != null)
        {
            Say("A DemoEndCard is already in the scene. Nothing was changed.\n\nTo start again: delete it from the Hierarchy, delete " + PrefabPath + ", then run this again.");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Say(PrefabPath + " already exists. Nothing was changed.\n\nDrag it into the scene and link Wait For to Lock_Earth, or delete it and run this again.");
            return;
        }

        HubLock earth = null;
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hubLock.Id == LockId) earth = hubLock;
        if (earth == null) { Say("No HubLock with the Id '" + LockId + "' in the scene."); return; }

        TMP_FontAsset titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "Montserrat_Bold_SDF.asset");
        TMP_FontAsset textFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "Montserrat_Medium_SDF.asset");
        TMP_FontAsset monoFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "ShareTechMono_SDF.asset");
        TMP_FontAsset contactFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ContactFontPath);
        WorldData fireData = AssetDatabase.LoadAssetAtPath<WorldData>(WorldFolder + "World_Fire.asset");
        WorldData earthData = AssetDatabase.LoadAssetAtPath<WorldData>(WorldFolder + "World_Earrth.asset");   // the file has 2 r
        if (titleFont == null || textFont == null || monoFont == null || contactFont == null) { Say("A font is missing in " + FontFolder + "\nor " + ContactFontPath); return; }
        if (fireData == null || earthData == null) { Say("World_Fire or World_Earrth is missing in " + WorldFolder); return; }

        string list =
            "CREATE the prefab " + PrefabPath + ":\n" +
            "  - DemoEndCard (canvas, switched off until it is needed)\n" +
            "  - Backdrop, 4 corner brackets, 6 texts (your name and mail included), 5 world chips with their names, the trace, the ball, the skip hint\n\n" +
            "PLACE it in HUB.unity:\n" +
            "  - Wait For = " + earth.name + "\n" +
            "  - Only In Web Build = on (PC builds do not change)\n\n" +
            "Nothing else is changed or deleted. The scene is NOT saved: press Ctrl+S if you like it.";
        if (!EditorUtility.DisplayDialog(DialogTitle, list, "Build", "Cancel")) return;

        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs/Hub", "UI");

        GameObject root = Make(titleFont, textFont, monoFont, contactFont, fireData, earthData);
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(root, DialogTitle);

        // a scene link: on the instance, not in the prefab
        DemoEndCard card = root.GetComponent<DemoEndCard>();
        card.WaitFor = earth;
        PrefabUtility.RecordPrefabInstancePropertyModifications(card);
        EditorUtility.SetDirty(card);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeObject = root;
        Debug.Log("Build Demo End Card: done.\n" + list, root);
    }

    private static void Say(string message) => EditorUtility.DisplayDialog(DialogTitle, message, "OK");

    // ------------------------------------------------------------------
    // THE CARD (1920 x 1080, everything from the centre)
    // ------------------------------------------------------------------
    private static GameObject Make(TMP_FontAsset titleFont, TMP_FontAsset textFont, TMP_FontAsset monoFont, TMP_FontAsset contactFont, WorldData fire, WorldData earth)
    {
        var root = new GameObject(RootName, typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // over every HUD and menu
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        DemoEndCard card = root.AddComponent<DemoEndCard>();
        card.Canvas = canvas;
        card.FirstWorld = fire;
        card.SecondWorld = earth;

        card.Backdrop = Add<Image>("Backdrop", root.transform);
        Stretch(card.Backdrop.rectTransform);
        card.Backdrop.color = new Color(0f, 0f, 0f, 0f);

        RectTransform panel = Node("Card", root.transform);
        Stretch(panel);
        card.CardGroup = panel.gameObject.AddComponent<CanvasGroup>();
        card.CardGroup.interactable = false;
        card.CardGroup.blocksRaycasts = false;

        Brackets(panel, new Vector2(1500f, 860f), 60f, 3f);

        card.TopLine = Text("TopLine", panel, 340f, monoFont, 34f, Cyan, "WORLD 1 CLEARED  //  WORLD 2 ONLINE");
        card.TopLine.characterSpacing = 8f;
        card.Title = Text("Title", panel, 235f, titleFont, 110f, Color.white, "THANKS FOR PLAYING");

        // the worlds
        float left = -WorldStep * (Names.Length - 1) * 0.5f;
        Image line = Add<Image>("Line", panel);
        Place(line.rectTransform, 0f, WorldY, WorldStep * (Names.Length - 1), 2f);
        line.color = new Color(0.42f, 0.46f, 0.54f, 0.3f);

        card.Trace = Add<Image>("Trace", panel);
        card.Trace.rectTransform.pivot = new Vector2(0f, 0.5f);   // it grows from the first world
        Place(card.Trace.rectTransform, left, WorldY, WorldStep, 4f);

        card.Worlds = new MenuShapeGraphic[Names.Length];
        card.WorldNames = new TMP_Text[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            float x = left + WorldStep * i;

            // hides the line behind the chip
            Image hole = Add<Image>("Hole_" + (i + 1), panel);
            Place(hole.rectTransform, x, WorldY, 112f, 20f);
            hole.color = new Color(0.01f, 0.012f, 0.02f, 1f);

            MenuShapeGraphic chip = Add<MenuShapeGraphic>("World_" + (i + 1), panel);
            Place(chip.rectTransform, x, WorldY, 96f, 96f);
            chip.Shape = MenuShapeGraphic.ShapeType.Chip;
            chip.LineWidth = 4f;
            chip.color = card.ClosedColor;
            card.Worlds[i] = chip;

            TMP_Text name = Text("Name_" + (i + 1), panel, WorldY - 80f, textFont, 26f, card.ClosedColor, Names[i]);
            name.rectTransform.anchoredPosition = new Vector2(x, WorldY - 80f);
            name.rectTransform.sizeDelta = new Vector2(WorldStep, 40f);
            name.characterSpacing = 6f;
            card.WorldNames[i] = name;
        }

        card.Ball = Add<MenuShapeGraphic>("Ball", panel);
        Place(card.Ball.rectTransform, left, WorldY + 88f, 56f, 56f);
        card.Ball.Shape = MenuShapeGraphic.ShapeType.WireBall;
        card.Ball.LineWidth = 2f;
        card.Ball.GlowSize = 10f;
        card.Ball.color = Color.white;

        card.Line = Text("Line2", panel, -150f, textFont, 34f, Ink, "The demo ends here. The machine is still waking up.");
        Text("AuthorName", panel, -225f, titleFont, 30f, Color.white, AuthorName).characterSpacing = 8f;
        Text("AuthorMail", panel, -268f, contactFont, 28f, Cyan, AuthorMail);

        card.Prompt = Text("Prompt", panel, -360f, monoFont, 32f, Cyan, "PRESS SPACE TO RETURN TO THE HUB");
        card.Prompt.characterSpacing = 6f;

        card.SkipHint = Text("SkipHint", root.transform, 0f, monoFont, 24f, new Color(1f, 1f, 1f, 0.55f), "ESC / START : SKIP");
        RectTransform hint = card.SkipHint.rectTransform;
        hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(1f, 0f);
        hint.anchoredPosition = new Vector2(-50f, 36f);
        hint.sizeDelta = new Vector2(500f, 40f);
        card.SkipHint.alignment = TextAlignmentOptions.MidlineRight;
        card.SkipHint.enabled = false;

        canvas.enabled = false;
        return root;
    }

    private static RectTransform Node(string name, Transform parent)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        return (RectTransform)item.transform;
    }

    private static T Add<T>(string name, Transform parent) where T : Graphic
    {
        T graphic = Node(name, parent).gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static TMP_Text Text(string name, Transform parent, float y, TMP_FontAsset font, float size, Color color, string value)
    {
        TextMeshProUGUI text = Add<TextMeshProUGUI>(name, parent);
        Place(text.rectTransform, 0f, y, 1400f, size * 1.5f);
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = value;
        return text;
    }

    private static void Brackets(RectTransform parent, Vector2 size, float length, float thickness)
    {
        RectTransform frame = Node("Brackets", parent);
        Place(frame, 0f, 0f, size.x, size.y);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 anchor = new Vector2(corner % 2, corner / 2);
            for (int arm = 0; arm < 2; arm++)
            {
                Image image = Add<Image>("Corner" + corner + (arm == 0 ? "H" : "V"), frame);
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = arm == 0 ? new Vector2(length, thickness) : new Vector2(thickness, length);
                image.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f);
            }
        }
    }
}
