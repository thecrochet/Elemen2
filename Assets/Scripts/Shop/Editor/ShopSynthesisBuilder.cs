using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SkinShopBuilder;

// GameObject > Elemento > Hub > Skin Shop Buying Animation
// Adds the parts of the show of ISO.EXE when a skin is bought (ShopSynthesis) to the skin shop prefab,
// and the material of the missing pieces of a skin that is not bought (ShopStage).
//
// It lists what it will do and asks first. Safe to run again: it only redraws the two objects it made,
// both named "Synthesis" (under ShopKiosk and under ShopCanvas). The shop itself is not redrawn.
// The values of ShopSynthesis stay as you set them, unless you choose "Default values". Materials are only made if missing.
public static class ShopSynthesisBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Hub/Places/SkinShop.prefab";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string DiamondPath = "Assets/ART/UI/Neon/HUD_Diamond.png";
    private const string Name = "Synthesis";
    private const int DiamondCount = 12;
    private const float FarBelow = -400f;      // the photographed ball: nobody else sees it

    private static readonly Color Gold = new Color(1f, 0.82f, 0.32f, 1f);
    private static readonly Color Pink = new Color(1f, 0.608f, 0.933f, 1f);

    [MenuItem("GameObject/Elemento/Hub/Skin Shop Buying Animation", false, 71)]
    private static void Menu(MenuCommand command)
    {
        // Unity calls this once per selected object: build only once
        if (command.context != null && command.context != Selection.activeObject) return;

        string problem = FindProblem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Skin Shop Buying Animation", problem, "OK");
            return;
        }

        const string message =
            "CHANGED: SkinShop.prefab\n" +
            "MADE (or made again)\n" +
            "  - ShopKiosk / Synthesis: the photographed ball and its camera, the 384 pieces, the light, the dark veil, the ring and the sparks\n" +
            "  - ShopCanvas / Synthesis: the 12 diamonds, the gold bar, the stamp\n" +
            "  Hand-made changes INSIDE these two objects are replaced.\n\n" +
            "REMOVED if it is there: ShopKiosk / Look / Orbits_Grey (replaced by the missing pieces)\n\n" +
            "ADDED if missing: ShopSynthesis on ShopKiosk\n" +
            "  Keep my values = the times, sizes and sounds stay as you set them.\n" +
            "  Default values = all of them go back to the values of the script (the Riser too becomes empty).\n\n" +
            "CREATED if missing: 4 materials (M_Shop_Glitch, M_Shop_Pieces, M_Shop_Veil, M_Shop_Burst) in Assets/ART/Materials/Hub/Shop\n\n" +
            "NOT TOUCHED: the building, the list, the plate, the skins, the purchases, the scene.";
        int choice = EditorUtility.DisplayDialogComplex("Add the buying animation?", message, "Keep my values", "Cancel", "Default values");
        if (choice == 1) return;

        Build(choice == 2);
    }

    private static string FindProblem()
    {
        if (Application.isPlaying) return "Stop Play mode first.";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "Not found: " + PrefabPath;
        if (prefab.GetComponentInChildren<ShopStage>(true) == null) return "The showroom is missing. Run GameObject > Elemento > Hub > Skin Shop first.";
        foreach (string shader in new[] { "ShopGlitch", "ShopPieces", "ShopVeil", "ShopBurst" })
            if (Shader.Find("Elemento/Hub/" + shader) == null) return "Add " + shader + ".shader first (Assets/ART/Shaders/Hub).";
        return null;
    }

    private static void Build(bool defaults)
    {
        Material glitch = Make("M_Shop_Glitch", () => new Material(Shader.Find("Elemento/Hub/ShopGlitch")));
        Material pieces = Make("M_Shop_Pieces", () => new Material(Shader.Find("Elemento/Hub/ShopPieces")));
        Material veil = Make("M_Shop_Veil", () => new Material(Shader.Find("Elemento/Hub/ShopVeil")));
        Material burst = Make("M_Shop_Burst", () => new Material(Shader.Find("Elemento/Hub/ShopBurst")));

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            ShopStage stage = root.GetComponentInChildren<ShopStage>(true);
            ShopTerminal terminal = root.GetComponentInChildren<ShopTerminal>(true);
            if (!stage.TryGetComponent(out ShopSynthesis synthesis)) synthesis = stage.gameObject.AddComponent<ShopSynthesis>();
            else if (defaults) Unsupported.SmartReset(synthesis);   // like Reset in the Inspector. The links are written again below
            synthesis.Terminal = terminal;
            terminal.Synthesis = synthesis;

            stage.PiecesLook = pieces;
            Transform look = stage.transform.Find("Look");
            if (look != null) Remove(look, "Orbits_Grey");

            BuildRoom(synthesis, stage, glitch, pieces, veil, burst);
            BuildScreen(synthesis, terminal);

            EditorUtility.SetDirty(synthesis);
            EditorUtility.SetDirty(stage);
            EditorUtility.SetDirty(terminal);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Skin Shop Buying Animation: done. Prefab: " + PrefabPath);
    }

    // ------------------------------------------------------------------
    // IN THE HUB
    // ------------------------------------------------------------------
    private static void BuildRoom(ShopSynthesis synthesis, ShopStage stage, Material glitch, Material pieces, Material veil, Material burst)
    {
        Remove(stage.transform, Name);
        Transform home = Empty(Name, stage.transform, Vector3.zero);

        Transform photo = Empty("Photo", home, new Vector3(0f, FarBelow, 0f));
        synthesis.Twin = Hidden(Primitive(PrimitiveType.Sphere, photo, "Twin", Vector3.zero, Vector3.one, stage.Portal.DisplayBall.sharedMaterial, false));

        Camera camera = Empty("TwinCamera", photo, new Vector3(0f, 0f, -10f)).gameObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.depth = -10f;                 // before the picture of the game
        camera.useOcclusionCulling = false;
        camera.enabled = false;
        UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = false;
        extra.renderShadows = false;
        extra.requiresColorOption = CameraOverrideOption.Off;
        extra.requiresDepthOption = CameraOverrideOption.Off;
        synthesis.TwinCamera = camera;

        synthesis.Picture = Hidden(Primitive(PrimitiveType.Quad, home, "Picture", new Vector3(0f, 4.5f, 0f), Vector3.one, glitch, false));
        synthesis.Pieces = Hidden(Empty("Pieces", home, new Vector3(0f, 4.5f, 0f)).gameObject.AddComponent<MeshFilter>().gameObject.AddComponent<MeshRenderer>().gameObject);
        synthesis.Pieces.sharedMaterial = pieces;            // its mesh is made by the script
        synthesis.Pieces.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        synthesis.Pieces.receiveShadows = false;
        synthesis.Veil = Hidden(Primitive(PrimitiveType.Quad, home, "Veil", new Vector3(0f, 4.5f, 0f), Vector3.one, veil, false));

        GameObject ring = Empty("Burst", home, new Vector3(0f, 4.5f, 0f)).gameObject;
        synthesis.Burst = ring.AddComponent<ShopBurst>();   // also adds the Mesh Filter and the Mesh Renderer
        MeshRenderer renderer = ring.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = burst;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
    }

    private static Renderer Hidden(GameObject part)
    {
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.enabled = false;
        return renderer;
    }

    // ------------------------------------------------------------------
    // ON THE SCREEN. Positions are pixels of the 1920 x 1080 reference picture, from its top left
    // ------------------------------------------------------------------
    private static void BuildScreen(ShopSynthesis synthesis, ShopTerminal terminal)
    {
        TMP_FontAsset title = Load<TMP_FontAsset>(CardArt + "PC_ArchivoBlack_SDF.asset");
        TMP_FontAsset text = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        TMP_FontAsset mono = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        Material goldTitle = Load<Material>(CardArt + "M_PC_Title.mat");
        Sprite diamond = Load<Sprite>(DiamondPath);

        Remove(terminal.transform, Name);
        RectTransform home = Full(Name, terminal.transform);
        synthesis.Overlay = home.gameObject.AddComponent<Canvas>();   // its own canvas: the list is not redrawn while the diamonds fly
        synthesis.Overlay.enabled = false;

        // ---------------- the stamp: from the slate to the right edge of the screen, whatever its shape
        RectTransform stamp = Full("Stamp", home);
        synthesis.Stamp = Group(stamp);
        RectTransform band = Ui("Band", stamp);
        band.anchorMin = new Vector2(0.5f, 0.5f);
        band.anchorMax = new Vector2(1f, 0.5f);
        band.offsetMin = new Vector2(-108f, 298f);
        band.offsetMax = new Vector2(0f, 456f);
        synthesis.StampBand = band;
        Strip(band, "Back", 0f, 1f, 0f, new Color(0.012f, 0.008f, 0.001f, 0.97f));
        Strip(band, "Line_Top", 1f, 1f, 3f, Gold);
        Strip(band, "Line_Bottom", 0f, 0f, 3f, Gold);

        RectTransform words = Ui("Words", stamp);
        words.sizeDelta = new Vector2(900f, 158f);
        words.anchoredPosition = new Vector2(426f, 377f);
        synthesis.StampWords = words;
        TMP_Text stable = Label(words, "Stable", terminal.StableWord, 0f, 8f, 900f, 100f, 84f, title, Color.white, TextAlignmentOptions.Center, 0f);
        if (goldTitle != null) stable.fontSharedMaterial = goldTitle;
        synthesis.StableText = stable;
        synthesis.SecuredText = Label(words, "Secured", "SAMPLE 6 / 16 SECURED", 0f, 106f, 900f, 38f, 30f, mono, new Color(1f, 0.91f, 0.66f), TextAlignmentOptions.Center, 8f);

        RectTransform picture = Ui("Picture_1920x1080", home);
        picture.sizeDelta = new Vector2(1920f, 1080f);

        // ---------------- the bar, on the lower edge of the plate
        RectTransform bar = Full("Bar", picture);
        synthesis.Bar = Group(bar);
        Line(bar, "Back", 940f, 1009f, 830f, 10f, new Color(0.23f, 0.17f, 0.02f, 1f));
        RectTransform fill = At("Fill", bar, 940f, 1009f, 830f, 10f);
        Line(fill, "Glow_Big", 0f, -7f, 830f, 24f, new Color(Gold.r, Gold.g, Gold.b, 0.035f));
        Line(fill, "Glow", 0f, -3f, 830f, 16f, new Color(Gold.r, Gold.g, Gold.b, 0.09f));
        Line(fill, "Light", 0f, 0f, 830f, 10f, new Color(1f, 0.85f, 0.4f, 1f));
        synthesis.BarFill = fill;

        synthesis.StateText = Label(picture, "State", terminal.StabilizingWord, 1060f, 954f, 400f, 46f, 28f, text, Pink, TextAlignmentOptions.Left, 2f);

        // ---------------- the diamonds
        synthesis.Diamonds = new RectTransform[DiamondCount];
        for (int i = 0; i < DiamondCount; i++)
        {
            Image icon = Icon(picture, "Diamond_" + (i + 1).ToString("00"), 741f, 130f, 34f, diamond);
            icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.enabled = false;
            synthesis.Diamonds[i] = icon.rectTransform;
        }

        foreach (Transform t in home.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = LayerMask.NameToLayer("UI");
    }

    // a line across the whole band. from, to = heights of the band, thick = more pixels
    private static void Strip(RectTransform band, string name, float from, float to, float thick, Color colour)
    {
        RectTransform rect = Ui(name, band);
        rect.anchorMin = new Vector2(0f, from);
        rect.anchorMax = new Vector2(1f, to);
        rect.offsetMin = new Vector2(0f, thick * -0.5f);
        rect.offsetMax = new Vector2(0f, thick * 0.5f);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = false;
    }
}
