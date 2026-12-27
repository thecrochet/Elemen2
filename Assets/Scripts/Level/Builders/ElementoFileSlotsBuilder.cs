#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// EDITOR ONLY. Elemento > UI > Add File Slots To Title Menu
// Builds the page with the 3 save files in the title prefab (the prefab that has a TitleScreen AND a MainMenu):
// one row per file (ball with its skin, progress bar, chips, diamonds, atoms) and COPY / ERASE / OPTIONS / QUIT.
// Says what it creates and asks first.
// Run it again to rebuild: only its own objects (FilesPage, FilesBackdrop, FileBalls) are replaced, so your changes inside them are lost.
public static class ElementoFileSlotsBuilder
{
    private const string PageName = "FilesPage";
    private const string BackdropName = "FilesBackdrop";
    private const string BallsName = "FileBalls";
    private const string FontPath = "Assets/ART/Fonts/TMP/Rajdhani_SemiBold_SDF.asset";
    private const string MaterialPath = "Assets/ART/Materials/UI/M_UI_BallPicture.mat";
    private const string ShaderName = "Elemento/UI/BallPicture";
    private const float TitleStrength = 0.25f;

    // canvas 1920 x 1080, from the centre. The inner frame of the title is 1334 x 730: everything stays inside.
    private const float RowWidth = 1240f;
    private const float RowHeight = 156f;
    private const float RowStep = 176f;
    private const float FirstRow = 172f;
    private const float ActionY = -306f;

    private static TMP_FontAsset s_Font;
    private static Material s_BallMaterial;
    private static Color s_Tint;

    [MenuItem("Elemento/UI/Add File Slots To Title Menu")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("File slots", "Stop Play mode first.", "OK");
            return;
        }

        string path = FindTitlePrefab();
        if (path == null)
        {
            EditorUtility.DisplayDialog("File slots", "No prefab with a TitleScreen and a MainMenu was found. Nothing was changed.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            MainMenu menu = root.GetComponentInChildren<MainMenu>(true);

            if (menu.MainPage == null)
            {
                EditorUtility.DisplayDialog("File slots", "The MainMenu of " + path + " has no Main Page link. " +
                                            "Nothing was changed.", "OK");
                return;
            }

            s_Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Shader shader = Shader.Find(ShaderName);
            SkinCatalog catalog = FindCatalog();

            if (s_Font == null || shader == null || catalog == null)
            {
                EditorUtility.DisplayDialog("File slots", "Missing: " + (s_Font == null ? FontPath + "  " : "") +
                                            (shader == null ? "the shader " + ShaderName + "  " : "") +
                                            (catalog == null ? "a Skin Catalog" : "") + "\nNothing was changed.", "OK");
                return;
            }

            Transform oldPage = menu.MainPage.transform.parent.Find(PageName);
            Transform oldBackdrop = menu.MainPage.transform.parent.Find(BackdropName);
            Transform oldBalls = root.transform.Find(BallsName);
            TitleScreen title = root.GetComponentInChildren<TitleScreen>(true);
            s_BallMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

            string message =
                "Prefab: " + path + "\n\n" +
                "This creates inside it:\n" +
                "- " + PageName + ": a title, 3 file rows (ball, progress bar, chips, diamonds, atoms), COPY / ERASE / OPTIONS / QUIT, a message line\n" +
                "- " + BackdropName + ": the dark layer behind the files, the options and the question\n" +
                "- " + BallsName + ": one ball and one camera, far below the hub, for the pictures of the skins\n" +
                (s_BallMaterial == null ? "- the material " + MaterialPath + "\n" : "") + "\n" +
                "The colors and brightness you changed on MainMenu are kept.\n" +
                "It fills the links of the MainMenu script (Save files page), and sets:\n" +
                "- Title Screen > Menu Title Strength: " + title.MenuTitleStrength.ToString("0.##") + " -> " + TitleStrength.ToString("0.##") + " (EKA-87 is seen through the dark layer: faint)\n\n" +
                (oldPage != null || oldBackdrop != null || oldBalls != null ? "The " + PageName + " / " + BackdropName + " / " + BallsName + " already there are DELETED and built again.\n" : "") +
                "Nothing else is changed. Ctrl+Z does not undo a prefab file: commit first.";

            if (!EditorUtility.DisplayDialog("Build the save files page?", message, "Create", "Cancel")) return;

            if (s_BallMaterial == null)
            {
                s_BallMaterial = new Material(shader);
                AssetDatabase.CreateAsset(s_BallMaterial, MaterialPath);
            }

            if (oldPage != null) Object.DestroyImmediate(oldPage.gameObject);
            if (oldBackdrop != null) Object.DestroyImmediate(oldBackdrop.gameObject);
            if (oldBalls != null) Object.DestroyImmediate(oldBalls.gameObject);

            title.MenuTitleStrength = TitleStrength;
            EditorUtility.SetDirty(title);
            CreatePage(menu);
            CreateBalls(menu, root.transform, catalog);
            EditorUtility.SetDirty(menu);

            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (saved) Debug.Log("File slots: " + PageName + " and " + BallsName + " added to " + path + ".", AssetDatabase.LoadAssetAtPath<GameObject>(path));
            else Debug.LogError("File slots: the prefab could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string FindTitlePrefab()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null && prefab.GetComponentInChildren<TitleScreen>(true) != null
                               && prefab.GetComponentInChildren<MainMenu>(true) != null) return path;
        }

        return null;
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
    public static void CreatePage(MainMenu menu)
    {
        s_Tint = menu.TextColor;

        // inside the inner frame of the title, behind every page
        RectTransform backdrop = Box(BackdropName, menu.MainPage.transform.parent, 0f, 0f, 1332f, 728f);
        backdrop.SetSiblingIndex(0);
        Image dark = backdrop.gameObject.AddComponent<Image>();
        dark.color = new Color(0f, 0f, 0f, menu.BackdropAlpha);
        dark.raycastTarget = false;
        backdrop.gameObject.SetActive(false);
        menu.Backdrop = dark;

        RectTransform page = Box(PageName, menu.MainPage.transform.parent, 0f, 0f, 0f, 0f);
        page.SetSiblingIndex(menu.MainPage.transform.GetSiblingIndex() + 1);
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;

        menu.FilesPage = page.gameObject;
        menu.FilesTitleText = Text("FilesTitle", page, menu.PickTitle, 50f, 0f, 318f, 1000f, 60f, TextAlignmentOptions.Center);
        menu.FilesTitleText.characterSpacing = 6f;
        menu.FilesStatusText = Text("FilesStatus", page, "", 24f, 0f, 272f, RowWidth, 30f, TextAlignmentOptions.Center);

        menu.FileRows = new FileRow[SaveFile.Count];
        menu.FileButtons = new Button[SaveFile.Count];

        for (int i = 0; i < SaveFile.Count; i++)
        {
            menu.FileRows[i] = CreateRow(page, i + 1, FirstRow - RowStep * i);
            menu.FileButtons[i] = menu.FileRows[i].GetComponent<Button>();
        }

        menu.CopyButton = CreateAction(page, "CopyButton", MenuShapeGraphic.ShapeType.Copy, "COPY", -333f);
        menu.EraseButton = CreateAction(page, "EraseButton", MenuShapeGraphic.ShapeType.Trash, "ERASE", -111f);
        menu.FilesOptionsButton = CreateAction(page, "FilesOptionsButton", MenuShapeGraphic.ShapeType.Gear, "OPTIONS", 111f);
        menu.FilesQuitButton = CreateAction(page, "FilesQuitButton", MenuShapeGraphic.ShapeType.Power, "QUIT", 333f);

        page.gameObject.SetActive(false);   // the script shows it after PRESS START
    }

    private static FileRow CreateRow(Transform page, int number, float y)
    {
        RectTransform root = Box("File" + number + "Button", page, 0f, y, RowWidth, RowHeight);
        root.gameObject.AddComponent<CanvasGroup>();
        FileRow row = root.gameObject.AddComponent<FileRow>();

        row.Panel = Shape("Panel", root, MenuShapeGraphic.ShapeType.Panel, 0f, 0f, RowWidth, RowHeight, 1.5f);
        MakeButton(root, row.Panel);

        row.Ring = Shape("Ring", root, MenuShapeGraphic.ShapeType.Ring, -520f, 0f, 128f, 128f, 2f);
        row.EmptyBall = Shape("EmptyBall", root, MenuShapeGraphic.ShapeType.WireBall, -520f, 0f, 100f, 100f, 1.3f);

        row.Ball = Box("Ball", root, -520f, 0f, 112f, 112f).gameObject.AddComponent<RawImage>();
        row.Ball.material = s_BallMaterial;
        row.Ball.raycastTarget = false;
        row.Ball.enabled = false;   // shown once its picture is drawn

        row.NameText = Text("Name", root, "FILE " + number, 42f, -340f, 0f, 160f, 60f, TextAlignmentOptions.Left);
        row.EmptyText = Text("Empty", root, "NEW GAME", 34f, -60f, 0f, 400f, 60f, TextAlignmentOptions.Left);

        RectTransform progress = Box("Progress", root, 0f, 0f, RowWidth, RowHeight);
        row.Progress = progress.gameObject;
        row.Bar = Shape("Bar", progress, MenuShapeGraphic.ShapeType.Bar, -95f, 0f, 330f, 20f, 1.2f);
        row.PercentText = Text("Percent", progress, "0%", 34f, 112f, 0f, 90f, 60f, TextAlignmentOptions.Right);

        Image divider = Box("Divider", progress, 190f, 0f, 1.5f, 96f).gameObject.AddComponent<Image>();
        divider.color = new Color(s_Tint.r, s_Tint.g, s_Tint.b, 0.4f);
        divider.raycastTarget = false;

        row.ChipIcon = Shape("ChipIcon", progress, MenuShapeGraphic.ShapeType.Chip, 248f, 0f, 40f, 40f, 2.2f);
        row.ChipsText = Text("Chips", progress, "0", 34f, 313f, 0f, 74f, 60f, TextAlignmentOptions.Left);
        row.DiamondIcon = Shape("DiamondIcon", progress, MenuShapeGraphic.ShapeType.Diamond, 384f, 0f, 40f, 40f, 2.2f);
        row.DiamondsText = Text("Diamonds", progress, "0", 34f, 446f, 0f, 74f, 60f, TextAlignmentOptions.Left);
        row.AtomIcon = Box("AtomIcon", progress, 514f, 0f, 42f, 42f).gameObject.AddComponent<ProgressIconGraphic>();
        row.AtomIcon.raycastTarget = false;
        row.AtomIcon.LineWidth = 0.05f;
        row.AtomIcon.GlowAlpha = 0.2f;
        row.AtomsText = Text("Atoms", progress, "0", 34f, 577f, 0f, 70f, 60f, TextAlignmentOptions.Left);

        return row;
    }

    private static Button CreateAction(Transform page, string name, MenuShapeGraphic.ShapeType icon, string word, float x)
    {
        RectTransform root = Box(name, page, x, ActionY, 196f, 52f);
        root.gameObject.AddComponent<CanvasGroup>();
        FileActionButton action = root.gameObject.AddComponent<FileActionButton>();

        action.Panel = Shape("Panel", root, MenuShapeGraphic.ShapeType.Panel, 0f, 0f, 196f, 52f, 1.8f);
        action.Panel.Cut = 10f;
        action.Panel.BackAlpha = 0.85f;
        action.Icon = Shape("Icon", root, icon, -46f, 0f, 34f, 34f, 2f);
        action.Label = Text("Label", root, word, 31f, 20f, 0f, 120f, 40f, TextAlignmentOptions.Center);

        return MakeButton(root, action.Panel);
    }

    // ------------------------------------------------------------------
    // THE BALLS (far below the hub: no other camera sees them)
    // ------------------------------------------------------------------
    private static void CreateBalls(MainMenu menu, Transform root, SkinCatalog catalog)
    {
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
