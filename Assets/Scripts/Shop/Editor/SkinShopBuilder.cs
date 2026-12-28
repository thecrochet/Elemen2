using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// GameObject > Elemento > Hub > Skin Shop
// Redraws the skin shop prefab, ISO.EXE: the CPU SOCKET in the hub (chip, pylons, orbits, podium, rails, two info screens),
// and its menu: the slate with the list of the skins, and the plate under the big ball. It gives every new skin its element.
// If the open scene has no shop, it places one.
//
// It lists what it will do and asks first. Safe to run again: it only redraws the parts it made
// ("Look", "RollBall" and "ShopView" under ShopKiosk, "Panel" under ShopCanvas).
// The values of ShopStage, ShopCamera, ShopTerminal and ShopPortal stay as you set them.
// Prices and purchases are never touched. Materials are only made if missing. A skin that already has a Number,
// a Symbol or a Kind in the catalog is left alone.
// The periodic table is no longer in the shop: see IsotopeTableBuilder.
public static class SkinShopBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Hub/Places/SkinShop.prefab";
    private const string BackupPath = "Assets/Prefabs/Hub/Places/SkinShop_Before.prefab";
    private const string Folder = "Assets/ART/Materials/Hub/Shop";
    private const string GridSource = "Assets/ART/Materials/Hub/M_Hub_Core.mat";
    private const string UiMaterials = "Assets/ART/Materials/UI/";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";
    private const string DiamondPath = "Assets/ART/UI/Neon/HUD_Diamond.png";

    private const string ElementFolder = "Assets/ART/Materials/Ball/Elements";

    private const float PodiumRadius = 1.85f;
    private const int RowCount = 20;
    private const float RowStep = 37.8f;
    private const float SlateWidth = 780f;
    private const float SlateHeight = 960f;
    private const float SlateGlow = 20f;                     // room around the slate for the light of its frame

    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);        // #8FE3FF
    private static readonly Color CyanLine = new Color(0.561f, 0.89f, 1f, 0.42f);
    private static readonly Color Body = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.42f, 0.9f, 1f);
    private static readonly Color PlateBack = new Color(0.008f, 0.024f, 0.04f, 0.996f);   // see _ScreenAlpha below
    private static readonly Color RowBack = new Color(0.36f, 0.09f, 0.32f, 1f);
    private static readonly Color ButtonBack = new Color(0.36f, 0.09f, 0.32f, 1f);

    private struct Art
    {
        public Material Gold, Cyan, Steel, Pink, Screen, Beam, Sign, RailFeet, Electron, OrbitGold, OrbitGrey, PodiumSide, PodiumTop, PodiumCentre, PodiumGlow;
        public Material UiSlate, UiTitle;
        public TMP_FontAsset Title, Text, Mono;
        public Sprite Frame, Diamond;
    }

    // ------------------------------------------------------------------
    // THE MENU
    // ------------------------------------------------------------------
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

        string problem = FindProblem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Skin Shop", problem, "OK");
            return;
        }

        bool backup = File.Exists(BackupPath);
        string message =
            "CHANGED: SkinShop.prefab\n" +
            "DELETED, THEN MADE AGAIN\n" +
            "  - ShopKiosk / Look: the whole building (+ podium, rails, grey orbits, sign ISO.EXE)\n" +
            "  - ShopKiosk / RollBall and ShopView: the second ball, the camera\n" +
            "  - ShopCanvas / Panel: the periodic table goes, the list and the plate come\n" +
            "  Hand-made changes INSIDE these objects are replaced.\n\n" +
            "DELETED FOR GOOD\n" +
            "  - ShopPreview: the old preview ball, its camera, the 36 small balls\n\n" +
            "ADDED: ShopStage on ShopKiosk, ShopCamera on ShopCanvas (kept if they are there)\n\n" +
            "CREATED if missing: materials in " + Folder + "\n" +
            (backup ? "" : "  and SkinShop_Before.prefab, a copy of the shop as it is now\n") +
            "\nNOT TOUCHED\n" +
            "  - purchases, prices, skins that already have an element\n" +
            "  - the place of the shop in the scene, the shop path, the hub layout";

        if (!EditorUtility.DisplayDialog("Redraw the Skin Shop?", message, "Redraw", "Cancel")) return;

        // a shop that is already in the scene stays where it is
        int place = 1;
        if (Object.FindFirstObjectByType<ShopPortal>(FindObjectsInactive.Include) == null)
            place = EditorUtility.DisplayDialogComplex("Where does the shop go?",
                "NEW SPOT: full size, on its own chip behind the shop's island (0, 0, -84).\n\n" +
                "SAME ISLAND: half size, on the front half of the island, in front of the shaft.\n\n" +
                "You can move ShopKiosk by hand afterwards.",
                "New spot", "Don't move it", "Same island (half size)");

        if (!backup) AssetDatabase.CopyAsset(PrefabPath, BackupPath);

        Art art = MakeArt();
        SkinCatalog catalog = RedrawPrefab(art);
        if (catalog != null) FillCatalog(catalog);
        Place(place);
        Debug.Log("Skin Shop: done. Prefab: " + PrefabPath + ", materials: " + Folder + ". Save the scene to keep its new place.");
    }

    private static string FindProblem()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return "Not found: " + PrefabPath;
        if (AssetDatabase.LoadAssetAtPath<Material>(GridSource) == null) return "Not found: " + GridSource;
        if (AssetDatabase.LoadAssetAtPath<Material>(UiMaterials + "M_UI_PowerCardGrid.mat") == null)
            return "The power card materials are missing. Run GameObject > Elemento > UI > Power Card first.";
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset") == null)
            return "The power card fonts are missing. Run GameObject > Elemento > UI > Power Card first.";
        if (Shader.Find("Elemento/Hub/ShopBeam") == null) return "Add ShopBeam.shader first (Assets/ART/Shaders/Hub).";
        if (Shader.Find("Elemento/Ball/Element") == null) return "Add Ball_Element.shader first (Assets/ART/Shaders/Ball).";
        if (Shader.Find("Elemento/Hub/ShopOrbit") == null) return "Add ShopOrbit.shader first (Assets/ART/Shaders/Hub).";
        return null;
    }

    private static SkinCatalog RedrawPrefab(Art art)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        SkinCatalog catalog;

        try
        {
            ShopPortal portal = root.GetComponentInChildren<ShopPortal>(true);
            ShopTerminal terminal = root.GetComponentInChildren<ShopTerminal>(true);
            if (portal == null || terminal == null)
            {
                Debug.LogError("Skin Shop: ShopPortal or ShopTerminal is missing in " + PrefabPath + ". Nothing changed.");
                return null;
            }

            catalog = terminal.Catalog;
            BuildKiosk(portal, art);
            BuildShowroom(portal, terminal, art);
            Remove(root.transform, "ShopPreview");
            BuildSlate(terminal, art);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        return catalog;
    }

    // ------------------------------------------------------------------
    // THE CATALOG: an element or a molecule for every skin
    // ------------------------------------------------------------------
    private struct Entry
    {
        public string Id, Name, Description, Symbol;
        public int Number, Price;
        public SkinCatalog.SkinKind Kind;

        public Entry(string id, int number, string name, string description, int price = 0)
        {
            Id = id; Number = number; Name = name; Description = description; Price = price;
            Symbol = "";
            Kind = SkinCatalog.SkinKind.Element;
        }

        public Entry(string id, string formula, string name, string description)
        {
            Id = id; Number = 0; Name = name; Description = description; Price = 0;
            Symbol = formula;
            Kind = SkinCatalog.SkinKind.Molecule;
        }
    }

    private static readonly Entry[] Known =
    {
        new Entry("stock", 54, "XENON", "Lightning in a bottle. Its name means stranger."),
        new Entry("wireframe", 1, "HYDROGEN", "Element number one. Nothing simpler exists."),
        new Entry("synthwave", 10, "NEON", "Every sign on every arcade."),
        new Entry("circuit", 32, "GERMANIUM", "The first transistor was made of it."),
        new Entry("glitch", 85, "ASTATINE", "So unstable that nobody has ever seen a piece."),
        new Entry("galaxy", 77, "IRIDIUM", "It came to Earth on an asteroid."),
        new Entry("SnowGlobe", "SiO<sub>2</sub>", "GLASS", "Shake me."),
        new Entry("Christmas", "C<sub>10</sub>H<sub>16</sub>", "PINENE", "The smell of a Christmas tree."),
        new Entry("Snow", "H<sub>2</sub>O", "ICE", "Brrrr... don't get cold."),
        new Entry("SnowMan", "C<sub>40</sub>H<sub>56</sub>", "CAROTENE", "Take a carrot!")
    };

    // the prices are placeholders: change them in the catalog
    private static readonly Entry[] Added =
    {
        new Entry("carbon", 6, "CARBON", "Same atoms as pencil lead. Better arranged.", 40),
        new Entry("copper", 29, "COPPER", "Turning green, like old roofs.", 10),
        new Entry("gold", 79, "GOLD", "Alchemists wasted their lives on it.", 100),
        new Entry("mercury", 80, "MERCURY", "A metal that never sits still.", 60),
        new Entry("bismuth", 83, "BISMUTH", "Grows rainbow staircases by itself.", 30),
        new Entry("uranium", 92, "URANIUM", "Completely safe. Probably.", 50)
    };

    private static void FillCatalog(SkinCatalog catalog)
    {
        Undo.RecordObject(catalog, "Skins as elements");
        List<SkinCatalog.Skin> skins = new List<SkinCatalog.Skin>(catalog.Skins);

        foreach (SkinCatalog.Skin skin in skins)
        {
            bool mine = skin.Number != 0 || !string.IsNullOrEmpty(skin.Symbol) || skin.Kind != SkinCatalog.SkinKind.Element;
            if (mine) continue;   // already placed, by a first run or by hand

            foreach (Entry entry in Known)
            {
                if (entry.Id != skin.Id) continue;
                skin.Name = entry.Name;
                skin.Description = entry.Description;
                skin.Number = entry.Number;
                skin.Symbol = entry.Symbol;
                skin.Kind = entry.Kind;
            }
        }

        for (int i = 0; i < Added.Length; i++)
        {
            Entry entry = Added[i];
            if (skins.Exists(s => s.Id == entry.Id)) continue;
            skins.Add(new SkinCatalog.Skin
            {
                Id = entry.Id, Name = entry.Name, Description = entry.Description, Price = entry.Price,
                Number = entry.Number, Material = ElementMaterial(i)
            });
        }

        if (!skins.Exists(s => s.Source == SkinCatalog.SkinSource.AllSecretLevels))
        {
            skins.Add(new SkinCatalog.Skin
            {
                Id = "eka", Name = "EKA-87", Description = "The element that was missing.", Price = 0,
                Number = 119, Symbol = "Eka", Source = SkinCatalog.SkinSource.AllSecretLevels
            });
        }

        catalog.Skins = skins.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    // same order as "Added" and as the Element list of the shader
    private static Material ElementMaterial(int element)
    {
        switch (element)
        {
            case 0: return Ball("M_Element_Carbon", 0, new Color(0.9f, 0.95f, 1.1f), new Color(0.45f, 0.55f, 0.65f), new Color(0.6f, 0.7f, 0.9f), 2.6f);
            case 1: return Ball("M_Element_Copper", 1, new Color(1.05f, 0.45f, 0.2f), new Color(0.09f, 0.5f, 0.4f), new Color(0.8f, 0.35f, 0.15f), 3.1f);
            case 2: return Ball("M_Element_Gold", 2, new Color(1.3f, 0.78f, 0.14f), new Color(1.4f, 0.95f, 0.3f), new Color(1f, 0.7f, 0.2f), 4.6f);
            case 3: return Ball("M_Element_Mercury", 3, new Color(1.1f, 1.15f, 1.25f), new Color(0.03f, 0.036f, 0.045f), new Color(0.6f, 0.7f, 0.8f), 2.2f);
            case 4: return Ball("M_Element_Bismuth", 4, Color.white, Color.white, new Color(0.9f, 0.45f, 0.65f), 3f);
            default: return Ball("M_Element_Uranium", 5, new Color(0.85f, 0.92f, 0.05f), new Color(2.2f, 2.3f, 0.45f), new Color(1.5f, 1.6f, 0.15f), 3.4f);
        }
    }

    private static Material Ball(string name, int element, Color main, Color second, Color rim, float scale)
    {
        MakeFolder(ElementFolder);
        return Make(name, () =>
        {
            Material m = new Material(Shader.Find("Elemento/Ball/Element"));
            m.SetFloat("_Element", element);
            m.SetColor("_MainColor", main);
            m.SetColor("_SecondColor", second);
            m.SetColor("_RimColor", rim);
            m.SetFloat("_Scale", scale);
            return m;
        }, ElementFolder);
    }

    // 0 = new spot, 1 = don't move, 2 = same island at half size
    private static void Place(int choice)
    {
        ShopPortal portal = Object.FindFirstObjectByType<ShopPortal>(FindObjectsInactive.Include);

        if (portal == null)
        {
            GameObject shop = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            Undo.RegisterCreatedObjectUndo(shop, "Create Skin Shop");
            portal = shop.GetComponentInChildren<ShopPortal>(true);
        }

        Transform kiosk = portal.transform;

        if (choice != 1)
        {
            Undo.RecordObject(kiosk, "Place Skin Shop");

            // the front of the shop looks along -Z: half a turn makes it face the middle of the hub.
            // Its base slab is 0.7 high: sunk, so its top is level with the other islands
            kiosk.rotation = Quaternion.Euler(0f, 180f, 0f);
            kiosk.localScale = Vector3.one * (choice == 0 ? 1f : 0.5f);
            kiosk.position = choice == 0 ? new Vector3(0f, -0.7f, -84f) : new Vector3(0f, -0.34f, -52.4f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(kiosk);
        }

        if (choice != 1) EditorSceneManager.MarkSceneDirty(kiosk.gameObject.scene);
        Selection.activeGameObject = kiosk.gameObject;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
    }

    // ------------------------------------------------------------------
    // MATERIALS (only made if missing, so your changes stay)
    // ------------------------------------------------------------------
    private static Art MakeArt()
    {
        MakeFolder(Folder);
        Material grid = AssetDatabase.LoadAssetAtPath<Material>(GridSource);

        Art art = new Art();
        art.Gold = Neon("M_Shop_Gold", grid, new Color(2.1f, 1.5f, 0.5f), 0.12f);
        art.Cyan = Neon("M_Shop_Cyan", grid, new Color(0.2f, 1.5f, 2f), 0.3f);
        art.Steel = Neon("M_Shop_Steel", grid, new Color(1.2f, 1.55f, 1.75f), 0.25f);
        art.RailFeet = Neon("M_Shop_RailFeet", grid, new Color(0.16f, 0.22f, 0.27f), 0.1f);   // dark: the ball stays the brightest
        art.Pink = Neon("M_Shop_Pink", grid, new Color(2.1f, 0.5f, 1.8f), 0.15f);
        art.Screen = Neon("M_Shop_Screen", grid, new Color(0.15f, 0.9f, 1.2f), 0.06f);

        art.Beam = Make("M_Shop_Beam", () => new Material(Shader.Find("Elemento/Hub/ShopBeam")));

        art.Title = Load<TMP_FontAsset>(CardArt + "PC_ArchivoBlack_SDF.asset");
        art.Text = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        art.Mono = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");

        art.Sign = Make("M_Shop_Sign", () =>
        {
            Material m = new Material(art.Text.material);
            m.SetColor("_FaceColor", new Color(2.2f, 0.75f, 1.95f, 1f));   // brighter than 1: it glows in the hub
            return m;
        });

        art.OrbitGrey = Make("M_Shop_OrbitGrey", () => new Material(Shader.Find("Elemento/Hub/ShopOrbit")));
        // brighter than 1 = it glows
        art.Electron = Plain("M_Shop_Electron", new Color(2.4f, 2f, 1.15f));
        art.OrbitGold = Plain("M_Shop_OrbitGold", new Color(1.35f, 0.92f, 0.36f));
        art.PodiumSide = Plain("M_Shop_PodiumSide", new Color(0.13f, 0.06f, 0.17f));
        art.PodiumTop = Plain("M_Shop_PodiumTop", new Color(0.5f, 0.28f, 0.6f));
        art.PodiumCentre = Plain("M_Shop_PodiumCentre", new Color(0.12f, 0.3f, 0.42f));
        art.PodiumGlow = Plain("M_Shop_PodiumGlow", new Color(2.2f, 0.75f, 2f));

        art.UiSlate = Make("M_UI_Iso_Slate", () =>
        {
            Material m = new Material(Load<Material>(UiMaterials + "M_UI_PowerCardGrid.mat"));
            m.SetVector("_FrameSize", new Vector4(SlateWidth, SlateHeight, 0f, 0f));
            m.SetVector("_InnerInset", new Vector4(-100f, -100f, -100f, 0f));  // no second frame: it falls outside the picture
            m.SetColor("_ScreenColor", new Color(0.004f, 0.014f, 0.027f, 1f));
            m.SetFloat("_DimAlpha", 0f);            // around the slate, the shop stays bright
            m.SetFloat("_OutsideAlpha", 0f);
            m.SetFloat("_ScreenAlpha", 0.996f);     // looks like 95 %: the rails are very bright, 5 % of them is still a lot of light
            m.SetFloat("_MinorAlpha", 0.006f);
            m.SetFloat("_MajorAlpha", 0.012f);
            m.SetFloat("_PulseAmount", 0.08f);
            m.SetFloat("_BandAmount", 0.004f);
            m.SetFloat("_FrameGlow", 0.02f);
            m.SetFloat("_InnerAlpha", 0f);
            m.SetFloat("_MarkGap", 60f);            // no + marks: outside the picture too
            m.SetFloat("_CornerLength", 40f);
            m.SetFloat("_Curvature", 0f);
            return m;
        });

        Material goldTitle = Load<Material>(CardArt + "M_PC_Title.mat");
        art.UiTitle = Make("M_UI_Shop_Title", () =>
        {
            Material m = new Material(goldTitle != null ? goldTitle : art.Title.material);
            m.SetColor("_FaceColor", new Color(1f, 0.95f, 0.99f, 1f));
            m.SetColor("_GlowColor", new Color(1f, 0.35f, 0.9f, 0.75f));
            return m;
        });

        art.Frame = Load<Sprite>(CardArt + "T_PC_Frame.png");
        art.Diamond = Load<Sprite>(DiamondPath);
        return art;
    }

    internal static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogWarning("Skin Shop: not found: " + path);
        return asset;
    }

    internal static Material Make(string name, Func<Material> create, string folder = Folder)
    {
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = create();
        material.name = name;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // one flat colour, for the round shapes seen from very close (NeonGrid would show the small pieces they are made of)
    private static Material Plain(string name, Color colour)
    {
        return Make(name, () =>
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", colour);
            return m;
        });
    }

    // a copy of the lobby's NeonGrid material in another colour, with its own light in the dark hub
    private static Material Neon(string name, Material source, Color edge, float grid)
    {
        return Make(name, () =>
        {
            Material m = new Material(source);
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_GridColor", new Color(edge.r * 0.36f, edge.g * 0.36f, edge.b * 0.36f, 1f));
            m.SetColor("_FillColor", new Color(edge.r * 0.007f, edge.g * 0.007f, edge.b * 0.007f, 1f));
            m.SetFloat("_GridAmount", grid);
            m.SetFloat("_GridSize", 1f);
            m.SetFloat("_EdgeWidth", 0.03f);
            m.SetFloat("_ZoneLight", 0.85f);
            return m;
        });
    }

    internal static void MakeFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        MakeFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------
    // THE CPU SOCKET. Front = -Z, 1 unit = the ball. The slab is 0.7 high, the chip on it 0.5.
    // ------------------------------------------------------------------
    private static void BuildKiosk(ShopPortal portal, Art art)
    {
        Transform kiosk = portal.transform;

        foreach (string old in new[] { "Pedestal", "Sign", "Look" })
            Remove(kiosk, old);

        Transform look = Empty("Look", kiosk, Vector3.zero);

        // the chip: slab, lid, gold die. The slab and the lid are solid, the die is only a picture
        Box(look, "Slab", new Vector3(0f, 0.35f, 0f), new Vector3(14f, 0.7f, 13f), art.Cyan, true);
        Box(look, "Lid", new Vector3(0f, 0.95f, 0f), new Vector3(9.4f, 0.5f, 9.4f), art.Steel, true);
        Box(look, "Die", new Vector3(0f, 1.21f, 0f), new Vector3(5.2f, 0.06f, 5.2f), art.Gold, false);
        Ramp(look, art);

        // gold pins: one row per side
        Pins(look, "Pins_Front", new Vector3(0f, 0.7f, -5.25f), 0f, art.Gold);
        Pins(look, "Pins_Back", new Vector3(0f, 0.7f, 5.25f), 0f, art.Gold);
        Pins(look, "Pins_Left", new Vector3(-5.25f, 0.7f, 0f), 90f, art.Gold);
        Pins(look, "Pins_Right", new Vector3(5.25f, 0.7f, 0f), 90f, art.Gold);

        // four leaning pylons
        Pylon(look, "Pylon_FrontLeft", new Vector3(-7.6f, 0f, -3.4f), art);
        Pylon(look, "Pylon_FrontRight", new Vector3(7.6f, 0f, -3.4f), art);
        Pylon(look, "Pylon_BackLeft", new Vector3(-7f, 0f, 6.2f), art);
        Pylon(look, "Pylon_BackRight", new Vector3(7f, 0f, 6.2f), art);

        // the hanging frames, their cables and the sign
        Hoop(look, "Frame_Pink", 9.4f, 5.4f, art.Pink);
        Hoop(look, "Frame_Cyan", 8.7f, 4.2f, art.Cyan);
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                Cable(look, new Vector3(x * 2.7f, 9.5f, z * 2.7f), new Vector3(x * 1.4f, 16f, z * 1.4f), art.Steel);

        TextMeshPro sign = WorldText(look, "Sign", "ISO.EXE", new Vector3(0f, 10.35f, -2.8f), new Vector2(8f, 1.4f), 11f, art.Text, Color.white);
        sign.fontSharedMaterial = art.Sign;
        sign.alignment = TextAlignmentOptions.Center;
        sign.characterSpacing = 6f;

        // the light column
        Primitive(PrimitiveType.Cylinder, look, "Beam", new Vector3(0f, 4.85f, 0f), new Vector3(3.4f, 3.6f, 3.4f), art.Beam, false);

        // the ball you are wearing
        Transform ball;
        if (portal.DisplayBall != null) ball = portal.DisplayBall.transform;
        else
        {
            ball = Primitive(PrimitiveType.Sphere, kiosk, "DisplayBall", Vector3.zero, Vector3.one, null, false).transform;
            portal.DisplayBall = ball.GetComponent<Renderer>();
        }
        ball.localPosition = new Vector3(0f, 4.5f, 0f);
        ball.localScale = Vector3.one * 3f;

        // the atom: three orbits with one electron each
        portal.Orbits = new Transform[3];
        Transform gold = Empty("Orbits_Gold", look, new Vector3(0f, 4.5f, 0f));
        Vector3[] tilts = { new Vector3(28f, 0f, 24f), new Vector3(-20f, 40f, -30f), new Vector3(8f, 80f, 52f) };
        for (int i = 0; i < 3; i++)
        {
            Transform orbit = Empty("Orbit_" + (i + 1), gold, Vector3.zero);
            orbit.localRotation = Quaternion.Euler(tilts[i]);
            Disc(orbit, "Ring", 2.348f, 2.322f, 0.026f, art.OrbitGold).transform.localPosition = new Vector3(0f, -0.013f, 0f);
            Primitive(PrimitiveType.Sphere, orbit, "Electron", new Vector3(2.335f, 0f, 0f), Vector3.one * 0.18f, art.Electron, false);
            portal.Orbits[i] = orbit;
        }

        // left: the element tile of the skin you wear. Right: your money
        portal.SkinScreen = InfoScreen(look, "Tile_Skin", new Vector3(-4.7f, 4.4f, -1.7f), -26f, new Vector2(2.7f, 1.45f), -0.85f, art);
        Transform tile = portal.SkinScreen.transform.parent;
        TextMeshPro symbol = WorldText(tile, "Symbol", "Xe", new Vector3(-0.4f, 0.85f, -0.07f), new Vector2(1.9f, 1.5f), 15f, art.Text, Color.white);
        symbol.alignment = TextAlignmentOptions.Left;
        symbol.enableAutoSizing = true;     // a long formula gets smaller
        symbol.fontSizeMin = 3f;
        symbol.fontSizeMax = 15f;
        TextMeshPro number = WorldText(tile, "Number", "54", new Vector3(0.85f, 1.35f, -0.07f), new Vector2(1f, 0.5f), 4f, art.Mono, Cyan);
        number.alignment = TextAlignmentOptions.Right;
        portal.SymbolScreen = symbol;
        portal.NumberScreen = number;

        portal.BankScreen = InfoScreen(look, "Screen_Bank", new Vector3(4.7f, 4.4f, -1.7f), 26f, new Vector2(2.7f, 3.2f), 0f, art);

        // roll onto the gold die = open
        if (portal.TryGetComponent(out BoxCollider trigger))
        {
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2.5f, 0f);
            trigger.size = new Vector3(4.8f, 2.6f, 4.8f);
        }
    }

    private static void Ramp(Transform look, Art art)
    {
        // a Wedge rises toward its +X: turned so it rises toward the middle of the chip
        GameObject ramp = Shape(look, "Ramp", new Vector3(0f, 0.7f, -5.55f), art.Pink, s =>
        {
            s.Shape = NeonShapeMesh.ShapeType.Wedge;
            s.WedgeSize = new Vector3(1.7f, 0.5f, 3.2f);
        }, true);
        ramp.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
    }

    private static void Pins(Transform look, string name, Vector3 position, float turn, Material material)
    {
        // a square column with a flat side in front: radius = half a side x 1.414
        GameObject pins = Shape(look, name, position, material, s =>
        {
            s.Shape = NeonShapeMesh.ShapeType.Prism;
            s.Sides = 4;
            s.RotationOffset = 45f;
            s.Radius = 0.17f;
            s.Height = 0.12f;
            s.Count = 13;
            s.Spacing = 0.44f;
        });
        pins.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        pins.transform.localScale = new Vector3(1f, 1f, 4.6f);
    }

    private static void Pylon(Transform look, string name, Vector3 position, Art art)
    {
        // the top leans toward the middle of the chip
        Transform pylon = Empty(name, look, position);
        pylon.localRotation = Quaternion.Euler(-Mathf.Sign(position.z) * 5.7f, 0f, Mathf.Sign(position.x) * 9.7f);
        Box(pylon, "Foot", new Vector3(0f, 1.3f, 0f), new Vector3(2.3f, 2.6f, 2.3f), art.Pink, true);
        Box(pylon, "Column", new Vector3(0f, 5.4f, 0f), new Vector3(1.25f, 5.8f, 1.25f), art.Gold, true);
    }

    private static void Hoop(Transform look, string name, float height, float width, Material material)
    {
        Transform hoop = Empty(name, look, new Vector3(0f, height, 0f));
        float half = width * 0.5f;
        const float bar = 0.26f;
        Box(hoop, "Front", new Vector3(0f, 0f, -half), new Vector3(width + bar, bar, bar), material, false);
        Box(hoop, "Back", new Vector3(0f, 0f, half), new Vector3(width + bar, bar, bar), material, false);
        Box(hoop, "Left", new Vector3(-half, 0f, 0f), new Vector3(bar, bar, width - bar), material, false);
        Box(hoop, "Right", new Vector3(half, 0f, 0f), new Vector3(bar, bar, width - bar), material, false);
    }

    private static void Cable(Transform look, Vector3 from, Vector3 to, Material material)
    {
        GameObject cable = Box(look, "Cable", (from + to) * 0.5f, new Vector3(0.035f, (to - from).magnitude, 0.035f), material, false);
        cable.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
    }

    private static TMP_Text InfoScreen(Transform look, string name, Vector3 position, float turn, Vector2 textSize, float textHeight, Art art)
    {
        Transform screen = Empty(name, look, position);
        screen.localRotation = Quaternion.Euler(0f, turn, 0f);
        Box(screen, "Glass", Vector3.zero, new Vector3(3.1f, 3.7f, 0.08f), art.Screen, false);

        TextMeshPro text = WorldText(screen, "Text", "", new Vector3(0f, textHeight, -0.07f), textSize, 2.1f, art.Mono, Body);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.enableAutoSizing = true;      // a long description gets a little smaller instead of leaving the screen
        text.fontSizeMin = 1.2f;
        text.fontSizeMax = 2.1f;
        text.lineSpacing = 12f;
        return text;
    }

    // ------------------------------------------------------------------
    // THE SHOWROOM: what the shop needs while it is open (podium, rails, second ball, grey orbits, camera)
    // ------------------------------------------------------------------
    private static void BuildShowroom(ShopPortal portal, ShopTerminal terminal, Art art)
    {
        Transform kiosk = portal.transform;
        Transform look = kiosk.Find("Look");
        foreach (string old in new[] { "RollBall", "ShopView" })
            Remove(kiosk, old);

        // these two keep the values you set in the Inspector: only their links are written again
        if (!portal.TryGetComponent(out ShopStage stage)) stage = portal.gameObject.AddComponent<ShopStage>();
        if (!terminal.TryGetComponent(out ShopCamera view)) view = terminal.gameObject.AddComponent<ShopCamera>();
        portal.Stage = stage;
        portal.Shop = terminal;
        terminal.Stage = stage;
        terminal.View = view;
        stage.Portal = portal;

        // the show of a purchase has its own builder (ShopSynthesisBuilder): its objects are not touched here, only linked again
        if (portal.TryGetComponent(out ShopSynthesis synthesis))
        {
            terminal.Synthesis = synthesis;
            synthesis.Terminal = terminal;
        }

        // the next ball
        Transform display = portal.DisplayBall.transform;
        stage.RollBall = Primitive(PrimitiveType.Sphere, kiosk, "RollBall", display.localPosition, display.localScale,
            portal.DisplayBall.sharedMaterial, false).GetComponent<Renderer>();
        stage.RollBall.enabled = false;

        // the podium: 1 unit high here, ShopStage gives it its height. Only a picture: nothing to bump into
        Transform podium = Empty("Podium", look, new Vector3(0f, 1.24f, 0f));
        Disc(podium, "Side", PodiumRadius, PodiumRadius - 0.1f, 0.93f, art.PodiumSide);
        Disc(podium, "Top", PodiumRadius, 1.47f, 0.07f, art.PodiumTop).transform.localPosition = new Vector3(0f, 0.93f, 0f);
        Disc(podium, "Glow", 1.47f, 1.38f, 1.005f, art.PodiumGlow);
        Disc(podium, "Centre", 1.38f, 0.02f, 0.99f, art.PodiumCentre);
        podium.localScale = new Vector3(1f, 0.03f, 1f);
        stage.Podium = podium;

        BuildRail(look, "Rail_Left", -1f, art);
        BuildRail(look, "Rail_Right", 1f, art);

        // the broken orbits of a skin that is not bought
        Transform grey = Empty("Orbits_Grey", look, new Vector3(0f, 4.5f, 0f));
        Vector3[] tilts = { new Vector3(24f, 10f, 30f), new Vector3(-26f, 50f, -22f), new Vector3(12f, 95f, 60f) };
        for (int i = 0; i < 3; i++)
        {
            Transform orbit = Empty("Grey_" + (i + 1), grey, Vector3.zero);
            orbit.localRotation = Quaternion.Euler(tilts[i]);
            float radius = 2.2f + i * 0.17f;
            Disc(orbit, "Ring", radius, radius - 0.03f, 0.03f, art.OrbitGrey).GetComponent<Renderer>().enabled = false;
        }
        stage.GoldOrbits = look.Find("Orbits_Gold");
        stage.GreyOrbits = grey;
        stage.Beam = look.Find("Beam").GetComponent<Renderer>();
        stage.Beam.sortingOrder = -1;   // drawn before the balls: the light is behind them, never on them

        List<GameObject> hide = new List<GameObject>();
        foreach (string part in new[] { "Pylon_FrontLeft", "Pylon_FrontRight", "Tile_Skin", "Screen_Bank", "Sign" })
            hide.Add(look.Find(part).gameObject);
        stage.HideWhileOpen = hide.ToArray();

        // the camera: the component is off, not its object
        CinemachineCamera camera = Empty("ShopView", kiosk, new Vector3(0f, 5f, -9.5f)).gameObject.AddComponent<CinemachineCamera>();
        camera.Priority = 100;
        camera.enabled = false;
        view.ShotCamera = camera;
        view.Kiosk = kiosk;

        // the words of the outside screens
        portal.TileFormat = portal.TileFormat.Replace("<color=#FFD966>EQUIPPED</color>", "<color=#FF9BEE>ACTIVE</color>");
        portal.MoneyFormat = portal.MoneyFormat.Replace("SKINS {1}", "SAMPLES {1}");
        portal.MoneyCompleteFormat = portal.MoneyCompleteFormat.Replace("SKINS {1}", "SAMPLES {1}");

        EditorUtility.SetDirty(stage);
        EditorUtility.SetDirty(view);
        EditorUtility.SetDirty(portal);
    }

    private static GameObject Disc(Transform parent, string name, float radius, float inner, float height, Material material)
    {
        return Shape(parent, name, Vector3.zero, material, s =>
        {
            s.Shape = NeonShapeMesh.ShapeType.Ring;
            s.Sides = 64;
            s.Radius = radius;
            s.InnerRadius = inner;
            s.Height = height;
        });
    }

    // From the podium out of the picture. NO collider anywhere: it never blocks the way in, and never catches the ball.
    // The big ball (radius 2.2) sinks a little between the two rails, so their top is a little above its lowest point.
    private static void BuildRail(Transform look, string name, float side, Art art)
    {
        const float from = 2.1f, to = 20f, half = 0.95f, bar = 0.14f, top = 2.66f;
        float length = to - from;

        Transform rail = Empty(name, look, new Vector3(side * (from + to) * 0.5f, 0f, 0f));
        Box(rail, "Bar_Front", new Vector3(0f, top - bar * 0.5f, -half), new Vector3(length, bar, bar), art.Gold, false);
        Box(rail, "Bar_Back", new Vector3(0f, top - bar * 0.5f, half), new Vector3(length, bar, bar), art.Gold, false);

        // the sleepers and the feet: one row = one mesh
        Row(rail, "Sleepers", new Vector3(0f, top - bar - 0.1f, 0f), 15, length / 15f, 0.22f, 0.1f, 11f, art.Gold);
        Row(rail, "Feet_Front", new Vector3(0f, 0.2f, -half), 5, length / 5f, 0.2f, top - bar - 0.3f, 1f, art.RailFeet);
        Row(rail, "Feet_Back", new Vector3(0f, 0.2f, half), 5, length / 5f, 0.2f, top - bar - 0.3f, 1f, art.RailFeet);
    }

    // square posts along X: width = one side, stretch = how much longer they are along Z
    private static void Row(Transform parent, string name, Vector3 position, int count, float step, float width, float height, float stretch, Material material)
    {
        GameObject row = Shape(parent, name, position, material, s =>
        {
            s.Shape = NeonShapeMesh.ShapeType.Prism;
            s.Sides = 4;
            s.RotationOffset = 45f;
            s.Radius = width * 0.7071f;
            s.Height = height;
            s.Count = count;
            s.Spacing = step - width;
        });
        row.transform.localScale = new Vector3(1f, 1f, stretch);
    }

    // ------------------------------------------------------------------
    // SMALL 3D HELPERS
    // ------------------------------------------------------------------
    internal static void Remove(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
    }

    internal static Transform Empty(string name, Transform parent, Vector3 position)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        return t;
    }

    private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
    {
        return Primitive(PrimitiveType.Cube, parent, name, position, size, material, solid);
    }

    internal static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        NoShadow(go.GetComponent<Renderer>(), material);
        return go;
    }

    private static GameObject Shape(Transform parent, string name, Vector3 position, Material material, Action<NeonShapeMesh> setup, bool solid = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        if (solid) go.AddComponent<MeshCollider>().convex = true;

        NeonShapeMesh shape = go.AddComponent<NeonShapeMesh>();   // also adds the Mesh Filter and the Mesh Renderer
        setup(shape);
        shape.Build();
        NoShadow(go.GetComponent<MeshRenderer>(), material);
        return go;
    }

    private static void NoShadow(Renderer renderer, Material material)
    {
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (material != null) renderer.sharedMaterial = material;
    }

    private static TextMeshPro WorldText(Transform parent, string name, string words, Vector3 position, Vector2 size, float fontSize, TMP_FontAsset font, Color ink)
    {
        TextMeshPro text = Empty(name, parent, position).gameObject.AddComponent<TextMeshPro>();
        if (font != null) text.font = font;
        text.text = words;
        text.fontSize = fontSize;
        text.color = ink;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = size;
        text.rectTransform.localPosition = position;
        text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return text;
    }

    // ------------------------------------------------------------------
    // THE SLATE, ON THE LEFT, AND THE PLATE UNDER THE BALL
    // Positions are pixels of the 1920 x 1080 reference picture, from its top left. The picture always fits whole in the screen.
    // ------------------------------------------------------------------
    private static void BuildSlate(ShopTerminal terminal, Art art)
    {
        if (terminal.Panel != null) Object.DestroyImmediate(terminal.Panel);
        Remove(terminal.transform, "Panel");

        if (terminal.TryGetComponent(out CanvasScaler scaler))
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // nothing is ever cut, whatever the screen
        }

        RectTransform panel = Full("Panel", terminal.transform);
        terminal.Panel = panel.gameObject;
        RectTransform picture = Ui("Picture_1920x1080", panel);
        picture.sizeDelta = new Vector2(1920f, 1080f);

        // the slate: 20 px more on each side for the glow of its frame
        Image slate = At("Slate", picture, 70f - SlateGlow, 60f - SlateGlow, SlateWidth + SlateGlow * 2f, SlateHeight + SlateGlow * 2f)
            .gameObject.AddComponent<Image>();
        slate.material = art.UiSlate;
        slate.raycastTarget = false;
        terminal.ScreenGraphics = new Graphic[] { slate };

        // ---------------- the list
        RectTransform c = Full("List", picture);
        terminal.Content = Group(c);

        terminal.ArchiveText = Label(c, "Archive", terminal.ArchiveWord, 106f, 82f, 340f, 26f, 18f, art.Mono, Cyan, TextAlignmentOptions.Left, 4f);
        terminal.CountText = Label(c, "Count", "SAMPLES 1 / 16", 514f, 82f, 300f, 26f, 18f, art.Mono, Cyan, TextAlignmentOptions.Right, 4f);
        TMP_Text title = Label(c, "Title", terminal.TitleWord, 106f, 108f, 480f, 76f, 62f, art.Title, Color.white, TextAlignmentOptions.Left, 0f);
        if (art.UiTitle != null) title.fontSharedMaterial = art.UiTitle;
        terminal.TitleText = title;
        terminal.BankIcon = Icon(c, "Bank_Icon", 741f, 130f, 32f, art.Diamond).rectTransform;
        terminal.BankText = Label(c, "Bank", "0", 614f, 122f, 200f, 48f, 38f, art.Text, Color.white, TextAlignmentOptions.Right, 0f);
        Line(c, "Rule_Top", 106f, 190f, 709f, 1.5f, CyanLine);

        terminal.Rows = new ShopRow[RowCount];
        RectTransform rows = Full("Rows", c);
        for (int i = 0; i < RowCount; i++)
            terminal.Rows[i] = MakeRow(rows, i, art);

        // only there when the list is longer than the slate
        Image track = Line(c, "Scroll_Track", 828f, 198f, 4f, RowCount * RowStep - 4f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.15f));
        Image handle = Line(track.transform, "Handle", 0f, 0f, 4f, 100f, Pink);
        terminal.ScrollTrack = track.rectTransform;
        terminal.ScrollHandle = handle.rectTransform;
        track.gameObject.SetActive(false);

        Line(c, "Rule_Bottom", 106f, 958f, 709f, 1.5f, CyanLine);
        TMP_Text note = Label(c, "Note", "", 106f, 966f, 709f, 36f, 20f, art.Mono, Body, TextAlignmentOptions.Left, 0f);
        Shrinks(note, 13f, 20f);
        terminal.NoteText = note;

        // ---------------- the plate
        RectTransform p = Full("Plate", picture);
        terminal.Plate = Group(p);
        Line(p, "Plate_Back", 940f, 868f, 830f, 152f, PlateBack);
        Box2(p, "Plate_Frame", 940f, 868f, 830f, 152f, art.Frame, CyanLine);

        TMP_Text name = Label(p, "Name", "XENON", 968f, 880f, 350f, 80f, 56f, art.Text, Color.white, TextAlignmentOptions.Left, 2f);
        Shrinks(name, 24f, 56f);
        terminal.NameText = name;
        terminal.NumberText = Label(p, "Number", "No. 54", 1216f, 914f, 160f, 32f, 22f, art.Mono, Cyan, TextAlignmentOptions.Left, 0f);
        terminal.PriceIcon = Icon(p, "Price_Icon", 966f, 963f, 28f, art.Diamond);
        terminal.PriceText = Label(p, "Price", "0", 1000f, 954f, 200f, 46f, 36f, art.Text, Color.white, TextAlignmentOptions.Left, 0f);
        terminal.StateText = Label(p, "State", "", 968f, 954f, 480f, 46f, 28f, art.Text, Cyan, TextAlignmentOptions.Left, 2f);

        // the button grows to the left with its words
        RectTransform button = At("Button", p, 1743f, 914f, 261f, 60f);
        button.pivot = new Vector2(1f, 1f);
        Fill(button, ButtonBack);
        Outline(button, art.Frame, Pink);
        terminal.Button = button;
        TextMeshProUGUI action = Full("Words", button).gameObject.AddComponent<TextMeshProUGUI>();
        Style(action, "[A] SYNTHESIZE", 28f, art.Text, Color.white, TextAlignmentOptions.Center, 4f);
        terminal.ButtonText = action;

        Line(p, "Hint_Back_Bar", 940f, 1030f, 830f, 36f, PlateBack);
        terminal.UpHint = Label(p, "Hint_Up", "[UP] ROLL BACK", 962f, 1030f, 170f, 36f, 19f, art.Mono, Body, TextAlignmentOptions.Left, 0f);
        terminal.DownHint = Label(p, "Hint_Down", "[DOWN] ROLL NEXT", 1140f, 1030f, 180f, 36f, 19f, art.Mono, Body, TextAlignmentOptions.Left, 0f);
        terminal.SpinHint = Label(p, "Hint_Spin", "[RIGHT STICK] SPIN", 1332f, 1030f, 195f, 36f, 19f, art.Mono, Body, TextAlignmentOptions.Left, 0f);
        terminal.BackHint = Label(p, "Hint_Leave", "[B] LEAVE", 1537f, 1030f, 210f, 36f, 19f, art.Mono, Body, TextAlignmentOptions.Left, 0f);

        foreach (Transform t in panel.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = LayerMask.NameToLayer("UI");

        EditorUtility.SetDirty(terminal);
    }

    private static ShopRow MakeRow(Transform parent, int i, Art art)
    {
        RectTransform root = At("Row_" + (i + 1).ToString("00"), parent, 106f, 195f + i * RowStep, 709f, RowStep);
        ShopRow row = root.gameObject.AddComponent<ShopRow>();
        row.Fill = Fill(root, RowBack);
        row.Outline = Outline(root, art.Frame, Pink);
        row.Cursor = Label(root, "Cursor", ">", 9f, 0f, 20f, RowStep, 20f, art.Mono, new Color(1f, 0.608f, 0.933f), TextAlignmentOptions.Left, 0f);
        row.Symbol = Label(root, "Symbol", "", 32f, 0f, 92f, RowStep, 20f, art.Mono, Body, TextAlignmentOptions.Left, 0f);
        row.Name = Label(root, "Name", "", 124f, 0f, 370f, RowStep, 25f, art.Text, Body, TextAlignmentOptions.Left, 2f);
        row.State = Label(root, "State", "", 494f, 0f, 199f, RowStep, 20f, art.Mono, Body, TextAlignmentOptions.Right, 0f);
        row.Diamond = Icon(root, "Diamond", 631f, 10f, 18f, art.Diamond);
        row.Title = Label(root, "Title", "", 7f, 0f, 500f, RowStep, 18f, art.Mono, new Color(1f, 0.608f, 0.933f), TextAlignmentOptions.Left, 6f);
        return row;
    }

    internal static CanvasGroup Group(RectTransform rect)
    {
        CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        return group;
    }

    private static Image Fill(Transform parent, Color colour)
    {
        Image fill = Full("Fill", parent).gameObject.AddComponent<Image>();
        fill.color = colour;
        fill.raycastTarget = false;
        return fill;
    }

    private static Image Outline(Transform parent, Sprite frame, Color colour)
    {
        Image outline = Full("Outline", parent).gameObject.AddComponent<Image>();
        outline.sprite = frame;
        outline.type = Image.Type.Sliced;
        outline.fillCenter = false;
        outline.color = colour;
        outline.raycastTarget = false;
        return outline;
    }

    // long words get a little smaller instead of leaving their place
    private static void Shrinks(TMP_Text text, float smallest, float biggest)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = smallest;
        text.fontSizeMax = biggest;
    }

    // ------------------------------------------------------------------
    // SMALL UI HELPERS
    // ------------------------------------------------------------------
    internal static RectTransform Ui(string name, Transform parent)
    {
        RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    internal static RectTransform Full(string name, Transform parent)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    // x and y = the top left corner, from the top left of the parent
    internal static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    internal static Image Line(Transform parent, string name, float x, float y, float width, float height, Color colour)
    {
        Image image = At(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    internal static void Box2(Transform parent, string name, float x, float y, float width, float height, Sprite frame, Color colour)
    {
        Image image = Line(parent, name, x, y, width, height, colour);
        image.sprite = frame;
        image.type = Image.Type.Sliced;
        image.fillCenter = false;
    }

    internal static Image Icon(Transform parent, string name, float x, float y, float size, Sprite sprite)
    {
        Image image = Line(parent, name, x, y, size, size, new Color(0.56f, 0.89f, 1f, 1f));
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
    }

    internal static TextMeshProUGUI Label(Transform parent, string name, string words, float x, float y, float width, float height,
        float size, TMP_FontAsset font, Color ink, TextAlignmentOptions align, float spacing)
    {
        TextMeshProUGUI text = At(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        Style(text, words, size, font, ink, align, spacing);
        return text;
    }

    private static void Style(TMP_Text text, string words, float size, TMP_FontAsset font, Color ink, TextAlignmentOptions align, float spacing)
    {
        if (font != null) text.font = font;
        text.text = words;
        text.fontSize = size;
        text.color = ink;
        text.alignment = align;
        text.characterSpacing = spacing;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }
}
