#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// EDITOR ONLY. The page with the 3 save files of the title: one row per file (ball with its skin, progress bar, chips, diamonds, atoms)
// and COPY / ERASE / OPTIONS / QUIT. It is placed on the slate of the title menu by Elemento > UI > Title Menu Slates (MenuSlateBuilder),
// which asks first. The old menu item only says where to go: it cannot bring the old look back.
public static class ElementoFileSlotsBuilder
{
    private const string PageName = "FilesPage";
    private const string BallsName = "FileBalls";
    private const string Art = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string MaterialPath = "Assets/ART/Materials/UI/M_UI_BallPicture.mat";

    // the slate is 1480 x 960, positions from its centre. The content goes from x -695 to 695
    private const float RowWidth = 1390f;
    private const float RowHeight = 172f;
    private const float RowStep = 186f;
    private const float FirstRow = 222f;
    private const float ActionY = -294f;
    private const float ActionWidth = 326f;
    private const float ActionStep = 354.6667f;

    private static TMP_FontAsset s_Font;
    private static Sprite s_Frame;
    private static Material s_BallMaterial;
    private static Color s_Tint;

    [MenuItem("Elemento/UI/Add File Slots To Title Menu")]
    private static void Build()
    {
        EditorUtility.DisplayDialog("File slots", "The save files are now on the slate of the title menu.\n\nUse Elemento > UI > Title Menu Slates. Nothing was changed.", "OK");
    }

    // what is missing in the project, null = nothing
    public static string Problem()
    {
        foreach (string path in new[] { MaterialPath, Art + "PC_Rajdhani_SemiBold_SDF.asset", Art + "T_PC_Frame.png" })
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return "Not found: " + path;
        return FindCatalog() == null ? "No Skin Catalog was found." : null;
    }

    private static SkinCatalog FindCatalog()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:SkinCatalog"))
        {
            SkinCatalog catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(AssetDatabase.GUIDToAssetPath(guid));
            if (catalog != null) return catalog;
        }

        return null;
    }

    // ------------------------------------------------------------------
    // THE PAGE
    // ------------------------------------------------------------------
    // parent = the content of the slate. An older page is replaced
    public static void CreatePage(MainMenu menu, Transform parent)
    {
        s_Tint = menu.Slate.TextColor;
        s_Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Art + "PC_Rajdhani_SemiBold_SDF.asset");
        s_Frame = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "T_PC_Frame.png");
        s_BallMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

        if (menu.FilesPage != null) Object.DestroyImmediate(menu.FilesPage);

        RectTransform page = Box(PageName, parent, 0f, 0f, 0f, 0f);
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;

        menu.FilesPage = page.gameObject;
        menu.FilesTitleText = null;   // the slate writes the title
        menu.FilesStatusText = Text("FilesStatus", page, "", 22f, 0f, 327f, RowWidth, 28f, TextAlignmentOptions.Center);
        menu.FilesStatusText.color = new Color(1f, 0.76f, 0.2f, 1f);

        menu.FileRows = new FileRow[SaveFile.Count];
        menu.FileButtons = new Button[SaveFile.Count];

        for (int i = 0; i < SaveFile.Count; i++)
        {
            menu.FileRows[i] = CreateRow(menu, page, i + 1, FirstRow - RowStep * i);
            menu.FileButtons[i] = menu.FileRows[i].GetComponent<Button>();
        }

        menu.CopyButton = CreateAction(page, "CopyButton", MenuShapeGraphic.ShapeType.Copy, "COPY", -1.5f);
        menu.EraseButton = CreateAction(page, "EraseButton", MenuShapeGraphic.ShapeType.Trash, "ERASE", -0.5f);
        menu.FilesOptionsButton = CreateAction(page, "FilesOptionsButton", MenuShapeGraphic.ShapeType.Gear, "OPTIONS", 0.5f);
        menu.FilesQuitButton = CreateAction(page, "FilesQuitButton", MenuShapeGraphic.ShapeType.Power, "QUIT", 1.5f);

        page.gameObject.SetActive(false);   // the script shows it after PRESS START
    }

    private static FileRow CreateRow(MainMenu menu, Transform page, int number, float y)
    {
        RectTransform root = Box("File" + number + "Button", page, 0f, y, RowWidth, RowHeight);
        root.gameObject.AddComponent<CanvasGroup>();
        FileRow row = root.gameObject.AddComponent<FileRow>();

        row.Back = Panel(root, out row.Frame);
        MakeButton(root, row.Back);
        row.Cursor = Text("Cursor", root, ">", 40f, -662f, 0f, 30f, 60f, TextAlignmentOptions.Center);
        row.Cursor.enabled = false;

        row.Ring = Shape("Ring", root, MenuShapeGraphic.ShapeType.Ring, -560f, 0f, 138f, 138f, 2f);
        row.EmptyBall = Shape("EmptyBall", root, MenuShapeGraphic.ShapeType.WireBall, -560f, 0f, 108f, 108f, 1.3f);

        row.Ball = Box("Ball", root, -560f, 0f, 120f, 120f).gameObject.AddComponent<RawImage>();
        row.Ball.material = s_BallMaterial;
        row.Ball.raycastTarget = false;
        row.Ball.enabled = false;   // shown once its picture is drawn

        row.NameText = Text("Name", root, string.Format(menu.EntryName, number), 44f, -350f, 0f, 220f, 60f, TextAlignmentOptions.Left);
        row.EmptyText = Text("Empty", root, menu.NewGameText, 36f, -20f, 0f, 400f, 60f, TextAlignmentOptions.Left);

        RectTransform progress = Box("Progress", root, 0f, 0f, RowWidth, RowHeight);
        row.Progress = progress.gameObject;
        row.Bar = Shape("Bar", progress, MenuShapeGraphic.ShapeType.Bar, -40f, 0f, 360f, 20f, 1.2f);
        row.PercentText = Text("Percent", progress, "0%", 36f, 190f, 0f, 90f, 60f, TextAlignmentOptions.Right);

        Image divider = Box("Divider", progress, 262f, 0f, 1.5f, 104f).gameObject.AddComponent<Image>();
        divider.color = new Color(s_Tint.r, s_Tint.g, s_Tint.b, 0.4f);
        divider.raycastTarget = false;

        row.ChipIcon = Shape("ChipIcon", progress, MenuShapeGraphic.ShapeType.Chip, 318f, 0f, 40f, 40f, 2.2f);
        row.ChipsText = Text("Chips", progress, "0", 36f, 385f, 0f, 74f, 60f, TextAlignmentOptions.Left);
        row.DiamondIcon = Shape("DiamondIcon", progress, MenuShapeGraphic.ShapeType.Diamond, 456f, 0f, 40f, 40f, 2.2f);
        row.DiamondsText = Text("Diamonds", progress, "0", 36f, 520f, 0f, 74f, 60f, TextAlignmentOptions.Left);
        row.AtomIcon = Box("AtomIcon", progress, 590f, 0f, 42f, 42f).gameObject.AddComponent<ProgressIconGraphic>();
        row.AtomIcon.raycastTarget = false;
        row.AtomIcon.LineWidth = 0.05f;
        row.AtomIcon.GlowAlpha = 0.2f;
        row.AtomsText = Text("Atoms", progress, "0", 36f, 655f, 0f, 70f, 60f, TextAlignmentOptions.Left);

        return row;
    }

    private static Button CreateAction(Transform page, string name, MenuShapeGraphic.ShapeType icon, string word, float place)
    {
        RectTransform root = Box(name, page, place * ActionStep, ActionY, ActionWidth, 64f);
        root.gameObject.AddComponent<CanvasGroup>();
        FileActionButton action = root.gameObject.AddComponent<FileActionButton>();

        action.Back = Panel(root, out action.Frame);
        action.Icon = Shape("Icon", root, icon, -46f, 0f, 34f, 34f, 2f);
        action.Label = Text("Label", root, word, 31f, 20f, 0f, 120f, 40f, TextAlignmentOptions.Center);

        return MakeButton(root, action.Back);
    }

    // ------------------------------------------------------------------
    // THE BALLS (far below the hub: no other camera sees them)
    // ------------------------------------------------------------------
    public static void CreateBalls(MainMenu menu, Transform root)
    {
        SkinCatalog catalog = FindCatalog();
        GameObject home = new GameObject(BallsName);
        home.transform.SetParent(root, false);
        home.transform.localPosition = new Vector3(0f, -900f, 0f);
        FileBalls balls = home.AddComponent<FileBalls>();
        balls.Catalog = catalog;

        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        Object.DestroyImmediate(ball.GetComponent<Collider>());
        ball.transform.SetParent(home.transform, false);
        balls.Ball = ball.GetComponent<Renderer>();
        balls.Ball.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        balls.Ball.receiveShadows = false;
        balls.Ball.enabled = false;

        GameObject eye = new GameObject("BallCamera");
        eye.transform.SetParent(home.transform, false);
        eye.transform.localPosition = new Vector3(0f, 0f, -10f);

        Camera camera = eye.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 0.52f;   // the ball fills the picture
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 20f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.depth = -20f;
        camera.enabled = false;

        UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = false;
        extra.renderShadows = false;
        balls.Camera = camera;

        menu.Balls = balls;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    // the fill and the thin border of a box, the same as a line of TRIALS
    private static Image Panel(RectTransform root, out Image frame)
    {
        Image back = Box("Back", root, 0f, 0f, root.sizeDelta.x, root.sizeDelta.y).gameObject.AddComponent<Image>();
        back.color = Color.black;

        frame = Box("Frame", root, 0f, 0f, root.sizeDelta.x, root.sizeDelta.y).gameObject.AddComponent<Image>();
        frame.sprite = s_Frame;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.raycastTarget = false;
        return back;
    }

    private static MenuShapeGraphic Shape(string name, Transform parent, MenuShapeGraphic.ShapeType shape,
                                          float x, float y, float width, float height, float line)
    {
        MenuShapeGraphic graphic = Box(name, parent, x, y, width, height).gameObject.AddComponent<MenuShapeGraphic>();
        graphic.Shape = shape;
        graphic.LineWidth = line;
        graphic.color = s_Tint;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static TMP_Text Text(string name, Transform parent, string words, float size,
                                 float x, float y, float width, float height, TextAlignmentOptions align)
    {
        TextMeshProUGUI text = Box(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = s_Font;
        text.text = words;
        text.fontSize = size;
        text.color = s_Tint;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    // the row draws its own look: the Button only gives the clicks and the cursor
    private static Button MakeButton(RectTransform root, Graphic target)
    {
        target.raycastTarget = true;
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        button.transition = Selectable.Transition.None;
        return button;
    }
}
#endif
