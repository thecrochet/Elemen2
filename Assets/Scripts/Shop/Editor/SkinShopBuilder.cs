using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// GameObject > Elemento > Hub > Skin Shop
// Lists what it will create, asks, then builds the shop in the open scene.
// Existing materials and the existing catalog are never overwritten (your edits stay).
public static class SkinShopBuilder
{
    private const string MaterialFolder = "Assets/ART/Materials/Skins";
    private const string CatalogPath = "Assets/Data/SkinCatalog.asset";
    private const string StockPath = "Assets/ART/Materials/Ball/M_Ball_BaseSpark.mat";

    private class Look
    {
        public string Material, Id, Name, Description;
        public int Style, Price;
        public Color Tint, Rim, A, B;
        public float Glass, Scale, Speed, Width;
    }

    // starting values only: change them afterwards on the materials and on the catalog
    private static readonly Look[] Looks =
    {
        new Look { Material = "M_Skin_Wireframe", Id = "wireframe", Name = "WIREFRAME.OBJ", Style = 0, Price = 1,
            Description = "UNTEXTURED. UNFINISHED. UNBOTHERED.",
            Tint = new Color(0.04f, 0.04f, 0.05f), Rim = new Color(1.6f, 1.6f, 1.6f),
            A = new Color(2.6f, 2.6f, 2.6f), B = new Color(1.2f, 1.2f, 1.2f), Glass = 0.45f, Scale = 5f, Speed = 0.6f, Width = 0.05f },
        new Look { Material = "M_Skin_Synthwave", Id = "synthwave", Name = "SYNTHWAVE.BMP", Style = 1, Price = 1,
            Description = "SUNSET SAVED IN 256 COLOURS.",
            Tint = new Color(0.18f, 0.02f, 0.2f), Rim = new Color(2.4f, 0.4f, 1.8f),
            A = new Color(3f, 2f, 0.5f), B = new Color(2.6f, 0.2f, 1.6f), Glass = 0.55f, Scale = 3f, Speed = 0.5f, Width = 0.04f },
        new Look { Material = "M_Skin_Circuit", Id = "circuit", Name = "CIRCUIT.PCB", Style = 2, Price = 2,
            Description = "SALVAGED FROM A DEAD MOTHERBOARD.",
            Tint = new Color(0.2f, 0.01f, 0.03f), Rim = new Color(2.2f, 0.3f, 0.4f),
            A = new Color(3.5f, 2.2f, 1.4f), B = new Color(1.8f, 0.15f, 0.25f), Glass = 0.6f, Scale = 4f, Speed = 0.7f, Width = 0.04f },
        new Look { Material = "M_Skin_Glitch", Id = "glitch", Name = "GLITCH.TMP", Style = 3, Price = 2,
            Description = "DO NOT DELETE. IT NOTICES.",
            Tint = new Color(0.08f, 0.08f, 0.08f), Rim = new Color(1.8f, 1.8f, 1.8f),
            A = new Color(3f, 0.2f, 0.5f), B = new Color(0.2f, 2.8f, 2.8f), Glass = 0.5f, Scale = 4f, Speed = 0.7f, Width = 0.04f },
        new Look { Material = "M_Skin_Galaxy", Id = "galaxy", Name = "GALAXY.DAT", Style = 4, Price = 3,
            Description = "AN ENTIRE SKY, COMPRESSED.",
            Tint = new Color(0.02f, 0.02f, 0.1f), Rim = new Color(1.2f, 0.9f, 2.6f),
            A = new Color(4f, 4f, 4f), B = new Color(2.2f, 0.5f, 1.6f), Glass = 0.8f, Scale = 4f, Speed = 0.5f, Width = 0.04f },
    };

    [MenuItem("GameObject/Elemento/Hub/Skin Shop", false, 70)]
    private static void Build(MenuCommand command)
    {
        // Unity calls this once per selected object: build only once
        if (command.context != null && command.context != Selection.activeObject) return;

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Skin Shop", "Stop Play mode first.", "OK");
            return;
        }

        Shader shader = Shader.Find("Elemento/Ball/Skin");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Skin Shop", "Shader 'Elemento/Ball/Skin' was not found. Add Ball_Skin.shader first.", "OK");
            return;
        }

        if (Object.FindFirstObjectByType<ShopTerminal>(FindObjectsInactive.Include) != null)
        {
            EditorUtility.DisplayDialog("Skin Shop", "This scene already has a skin shop.", "OK");
            return;
        }

        string message =
            "ASSETS (only if missing):\n" +
            "  - 5 materials in " + MaterialFolder + "\n" +
            "  - M_Shop_Kiosk in the same folder\n" +
            "  - " + CatalogPath + "\n\n" +
            "IN THIS SCENE, under one object 'SkinShop':\n" +
            "  - ShopKiosk: trigger, pedestal, display ball, sign\n" +
            "  - ShopCanvas: the shop screen\n" +
            "  - ShopPreview: a camera and a ball far below the level\n\n" +
            "It does NOT touch the Player or any existing object.";

        if (!EditorUtility.DisplayDialog("Skin Shop will create", message, "Create", "Cancel"))
            return;

        Material stock = AssetDatabase.LoadAssetAtPath<Material>(StockPath);
        if (stock == null)
            Debug.LogWarning("Skin Shop: " + StockPath + " not found. Drag the stock ball material into the first catalog entry.");

        EnsureFolder(MaterialFolder);
        SkinCatalog catalog = LoadOrCreateCatalog(shader, stock);
        Material kioskMaterial = LoadOrCreateKioskMaterial();

        GameObject root = new GameObject("SkinShop");
        Undo.RegisterCreatedObjectUndo(root, "Create Skin Shop");

        ShopTerminal terminal = BuildCanvas(root.transform, catalog);
        BuildPreview(root.transform, terminal, stock);
        GameObject kiosk = BuildKiosk(root.transform, terminal, kioskMaterial, stock);

        EditorUtility.SetDirty(terminal);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = kiosk;
    }

    // ------------------------------------------------------------------
    // ASSETS
    // ------------------------------------------------------------------
    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string path = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = path + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(path, parts[i]);
            path = next;
        }
    }

    private static Material LoadOrCreate(string name, Shader shader, System.Action<Material> setup)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(shader);
        setup(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static SkinCatalog LoadOrCreateCatalog(Shader shader, Material stock)
    {
        SkinCatalog.Skin[] skins = new SkinCatalog.Skin[Looks.Length + 1];
        skins[0] = new SkinCatalog.Skin { Id = "stock", Name = "BASE_SPARK.SYS", Price = 0,
            Description = "FACTORY SHELL.", Material = stock };

        for (int i = 0; i < Looks.Length; i++)
        {
            Look look = Looks[i];

            Material material = LoadOrCreate(look.Material, shader, m =>
            {
                m.SetFloat("_Style", look.Style);
                m.SetColor("_TintColor", look.Tint);
                m.SetColor("_RimColor", look.Rim);
                m.SetColor("_ColorA", look.A);
                m.SetColor("_ColorB", look.B);
                m.SetFloat("_GlassAlpha", look.Glass);
                m.SetFloat("_Scale", look.Scale);
                m.SetFloat("_Speed", look.Speed);
                m.SetFloat("_LineWidth", look.Width);
            });

            skins[i + 1] = new SkinCatalog.Skin { Id = look.Id, Name = look.Name, Price = look.Price,
                Description = look.Description, Material = material };
        }

        SkinCatalog catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        if (catalog != null) return catalog;

        EnsureFolder("Assets/Data");
        catalog = ScriptableObject.CreateInstance<SkinCatalog>();
        catalog.Skins = skins;
        AssetDatabase.CreateAsset(catalog, CatalogPath);
        return catalog;
    }

    private static Material LoadOrCreateKioskMaterial()
    {
        return LoadOrCreate("M_Shop_Kiosk", Shader.Find("Universal Render Pipeline/Unlit"),
            m => m.SetColor("_BaseColor", new Color(0.12f, 0.02f, 0.14f)));
    }

    // ------------------------------------------------------------------
    // SCENE OBJECTS
    // ------------------------------------------------------------------
    private static GameObject Primitive(PrimitiveType type, string name, Transform parent,
        Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());   // visuals only
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;

        Renderer renderer = go.GetComponent<Renderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (material != null) renderer.sharedMaterial = material;
        return go;
    }

    private static GameObject BuildKiosk(Transform root, ShopTerminal terminal, Material body, Material stock)
    {
        GameObject kiosk = new GameObject("ShopKiosk");
        kiosk.transform.SetParent(root, false);

        // at the middle of the Scene view; move it onto your floor afterwards
        if (SceneView.lastActiveSceneView != null)
            kiosk.transform.position = SceneView.lastActiveSceneView.pivot;

        BoxCollider trigger = kiosk.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(2f, 2f, 2f);

        Primitive(PrimitiveType.Cylinder, "Pedestal", kiosk.transform, new Vector3(0f, 0.05f, 0f), new Vector3(2f, 0.05f, 2f), body);
        GameObject ball = Primitive(PrimitiveType.Sphere, "DisplayBall", kiosk.transform, new Vector3(0f, 2.6f, 0f), Vector3.one * 1.2f, stock);

        GameObject sign = new GameObject("Sign");
        sign.transform.SetParent(kiosk.transform, false);
        sign.transform.localPosition = new Vector3(0f, 3.8f, 0f);
        TextMeshPro label = sign.AddComponent<TextMeshPro>();
        label.text = "SKINS.EXE";
        label.fontSize = 6f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.35f, 0.9f);
        label.rectTransform.sizeDelta = new Vector2(6f, 1f);

        ShopPortal portal = kiosk.AddComponent<ShopPortal>();
        portal.Shop = terminal;
        portal.DisplayBall = ball.GetComponent<Renderer>();
        return kiosk;
    }

    private static RectTransform UiObject(string name, Transform parent, Vector2 min, Vector2 max)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static ShopTerminal BuildCanvas(Transform root, SkinCatalog catalog)
    {
        GameObject canvasObject = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(root, false);
        canvasObject.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panel = UiObject("Panel", canvasObject.transform, Vector2.zero, Vector2.one);
        Image background = panel.gameObject.AddComponent<Image>();
        background.color = new Color(0.01f, 0.01f, 0.03f, 0.97f);

        RectTransform textRect = UiObject("ShopText", panel, new Vector2(0.06f, 0.1f), new Vector2(0.54f, 0.9f));
        TextMeshProUGUI text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 36f;
        text.color = new Color(0.85f, 0.86f, 0.9f);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.text = "SKINS.EXE";

        // a square box on the right, 700 x 700 on a 1920 x 1080 screen
        RectTransform previewRect = UiObject("Preview", panel, new Vector2(0.76f, 0.5f), new Vector2(0.76f, 0.5f));
        previewRect.sizeDelta = new Vector2(700f, 700f);
        RawImage preview = previewRect.gameObject.AddComponent<RawImage>();
        preview.raycastTarget = false;

        ShopTerminal terminal = canvasObject.AddComponent<ShopTerminal>();
        terminal.Catalog = catalog;
        terminal.Panel = panel.gameObject;
        terminal.ScreenText = text;
        terminal.PreviewImage = preview;

        panel.gameObject.SetActive(false);
        return terminal;
    }

    private static void BuildPreview(Transform root, ShopTerminal terminal, Material stock)
    {
        GameObject rig = new GameObject("ShopPreview");
        rig.transform.SetParent(root, false);
        rig.transform.position = new Vector3(0f, -500f, 0f);

        GameObject ball = Primitive(PrimitiveType.Sphere, "PreviewBall", rig.transform, Vector3.zero, Vector3.one, stock);

        GameObject cameraObject = new GameObject("PreviewCamera");
        cameraObject.transform.SetParent(rig.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -2.6f);

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 28f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 8f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.05f, 1f);
        camera.enabled = false;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;   // same glow as in game

        terminal.PreviewCamera = camera;
        terminal.PreviewBall = ball.GetComponent<Renderer>();
    }
}
