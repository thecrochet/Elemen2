using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// GameObject > Elemento > Hub > Skin Shop
// Redraws the skin shop prefab: the CPU SOCKET in the hub (chip, pylons, orbits, two info screens)
// and its menu, a slate with the PERIODIC TABLE of the skins. It gives every skin its element, and makes 6 new ones.
// Then it places the shop in the open scene.
//
// It lists what it will do and asks first. Safe to run again: it only redraws the parts it made
// ("Look" under ShopKiosk, "Panel" under ShopCanvas, "Thumbs" under ShopPreview).
// Prices and purchases are never touched. Materials are only made if missing. A skin that already has a Number,
// a Symbol or a Kind in the catalog is left alone.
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

    private const int ThumbSide = 6;                         // 6 x 6 = 36 small balls
    private const int CellCount = ThumbSide * ThumbSide;     // 16 skins today + 15 secret ones + the ultimate one = 32
    private const float FrameWidth = 1480f;
    private const float FrameHeight = 960f;

    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);        // #8FE3FF
    private static readonly Color CyanLine = new Color(0.561f, 0.89f, 1f, 0.42f);
    private static readonly Color CyanFaint = new Color(0.561f, 0.89f, 1f, 0.18f);
    private static readonly Color Body = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.42f, 0.9f, 1f);

    private struct Art
    {
        public Material Gold, Cyan, Steel, Pink, Screen, Beam, Sign;
        public Material UiScreen, UiPreview, UiGlass, UiTitle;
        public TMP_FontAsset Title, Text, Mono;
        public Sprite Frame, Pill, Diamond;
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
            "  - ShopKiosk: the old disc and sign go, the CPU socket comes (object 'Look')\n" +
            "  - ShopCanvas: the old text screen goes, the periodic table comes (object 'Panel')\n" +
            "  - ShopPreview: 36 small balls and a camera for the table (object 'Thumbs')\n" +
            "  Hand-made changes INSIDE these 3 objects are replaced.\n\n" +
            "CHANGED: the skin catalog\n" +
            "  - your 10 skins get an element or a molecule: new name, new description\n" +
            "  - 7 skins are added: carbon, copper, gold, mercury, bismuth, uranium, EKA-87\n" +
            "  - prices and Ids of your 10 skins stay\n\n" +
            "CREATED if missing\n" +
            "  - 11 materials in " + Folder + "\n" +
            "  - 6 ball materials in " + ElementFolder + "\n" +
            (backup ? "" : "  - SkinShop_Before.prefab, a copy of the shop as it is now\n") +
            "\nNOT TOUCHED\n" +
            "  - purchases, prices, the look of your 10 skins\n" +
            "  - the power cards, the hub layout, the gravity shaft\n\n" +
            "Next question: where to put it in this scene.";

        if (!EditorUtility.DisplayDialog("Redraw the Skin Shop?", message, "Redraw", "Cancel")) return;

        int place = EditorUtility.DisplayDialogComplex("Where does the shop go?",
            "The shop's island (z -57) is shared with the gravity shaft of secret door E, so the full-size shop does not fit there.\n\n" +
            "NEW SPOT: full size, on its own chip behind that island (0, 0, -84). Your step blocks already lead there.\n\n" +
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
            BuildThumbs(terminal);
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

        EditorSceneManager.MarkSceneDirty(kiosk.gameObject.scene);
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

        art.UiScreen = Make("M_UI_Shop_Screen", () =>
        {
            Material m = new Material(Load<Material>(UiMaterials + "M_UI_PowerCardGrid.mat"));
            m.SetVector("_FrameSize", new Vector4(FrameWidth, FrameHeight, 0f, 0f));
            m.SetFloat("_DimAlpha", 0.86f);        // the hub is just visible around the slate
            m.SetFloat("_ScreenAlpha", 0.97f);
            return m;
        });
        art.UiPreview = Make("M_UI_Shop_Preview", () =>
        {
            Material m = new Material(Load<Material>(UiMaterials + "M_UI_PowerCardGrid_Diagram.mat"));
            m.SetFloat("_HaloAmount", 0.3f);
            return m;
        });
        art.UiGlass = Load<Material>(UiMaterials + "M_UI_PowerCardGrid_Glass.mat");

        Material goldTitle = Load<Material>(CardArt + "M_PC_Title.mat");
        art.UiTitle = Make("M_UI_Shop_Title", () =>
        {
            Material m = new Material(goldTitle != null ? goldTitle : art.Title.material);
            m.SetColor("_FaceColor", new Color(1f, 0.95f, 0.99f, 1f));
            m.SetColor("_GlowColor", new Color(1f, 0.35f, 0.9f, 0.75f));
            return m;
        });

        art.Frame = Load<Sprite>(CardArt + "T_PC_Frame.png");
        art.Pill = Load<Sprite>(CardArt + "T_PC_Pill.png");
        art.Diamond = Load<Sprite>(DiamondPath);
        return art;
    }

    private static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogWarning("Skin Shop: not found: " + path);
        return asset;
    }

    private static Material Make(string name, Func<Material> create, string folder = Folder)
    {
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = create();
        material.name = name;
        AssetDatabase.CreateAsset(material, path);
        return material;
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

    private static void MakeFolder(string path)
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

        TextMeshPro sign = WorldText(look, "Sign", "SKINS.EXE", new Vector3(0f, 10.35f, -2.8f), new Vector2(8f, 1.4f), 11f, art.Text, Color.white);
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

        // the atom: three orbits with one small cube each
        portal.Orbits = new Transform[3];
        Vector3[] tilts = { new Vector3(28f, 0f, 24f), new Vector3(-20f, 40f, -30f), new Vector3(8f, 80f, 52f) };
        for (int i = 0; i < 3; i++)
        {
            Transform orbit = Empty("Orbit_" + (i + 1), look, new Vector3(0f, 4.5f, 0f));
            orbit.localRotation = Quaternion.Euler(tilts[i]);
            Shape(orbit, "Ring", new Vector3(0f, -0.02f, 0f), art.Gold, s =>
            {
                s.Shape = NeonShapeMesh.ShapeType.Ring;
                s.Sides = 32;
                s.Radius = 2.36f;
                s.InnerRadius = 2.31f;
                s.Height = 0.04f;
            });
            GameObject dot = Box(orbit, "Electron", new Vector3(2.335f, 0f, 0f), Vector3.one * 0.17f, art.Gold, false);
            dot.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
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
    // SMALL 3D HELPERS
    // ------------------------------------------------------------------
    private static void Remove(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
    }

    private static Transform Empty(string name, Transform parent, Vector3 position)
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

    private static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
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
    // THE SMALL BALLS OF THE LIST (far below the hub, next to the preview ball)
    // ------------------------------------------------------------------
    private static void BuildThumbs(ShopTerminal terminal)
    {
        if (terminal.PreviewCamera != null)
        {
            // the slate ADDS this picture: black = nothing, so no box is visible around the ball
            terminal.PreviewCamera.clearFlags = CameraClearFlags.SolidColor;
            terminal.PreviewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        }

        Transform home = terminal.PreviewCamera != null ? terminal.PreviewCamera.transform.parent : terminal.transform.parent;
        Remove(home, "Thumbs");

        const float cell = 1.16f;
        Transform thumbs = Empty("Thumbs", home, new Vector3(0f, 40f, 0f));
        terminal.ThumbBalls = new Renderer[CellCount];

        for (int i = 0; i < CellCount; i++)
        {
            // a 6 x 6 block, from the top left
            const float middle = (ThumbSide - 1) * 0.5f;
            Vector3 at = new Vector3((i % ThumbSide - middle) * cell, (middle - i / ThumbSide) * cell, 0f);
            terminal.ThumbBalls[i] = Primitive(PrimitiveType.Sphere, thumbs, "Thumb_" + (i + 1).ToString("00"), at, Vector3.one, null, false)
                .GetComponent<Renderer>();
            terminal.ThumbBalls[i].enabled = false;   // only visible while the picture is taken
        }

        Camera camera = Empty("ThumbCamera", thumbs, new Vector3(0f, 0f, -40f)).gameObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = cell * ThumbSide * 0.5f;
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 50f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.enabled = false;

        UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = false;
        extra.renderShadows = false;
        terminal.ThumbCamera = camera;
    }

    // ------------------------------------------------------------------
    // THE SLATE (1920 x 1080 canvas). Positions are measured from the TOP LEFT of the frame, like in the mockup.
    // ------------------------------------------------------------------
    private static void BuildSlate(ShopTerminal terminal, Art art)
    {
        if (terminal.Panel != null) Object.DestroyImmediate(terminal.Panel);
        Remove(terminal.transform, "Panel");

        RectTransform panel = Full("Panel", terminal.transform);
        terminal.Panel = panel.gameObject;

        Image background = Full("Background", panel).gameObject.AddComponent<Image>();
        background.material = art.UiScreen;
        background.raycastTarget = false;

        RectTransform frame = Ui("Frame", panel);
        frame.sizeDelta = new Vector2(FrameWidth, FrameHeight);

        // the left tile (behind the ball)
        Line(frame, "Tile", 44f, 170f, 324f, 532f, new Color(0.024f, 0.094f, 0.14f, 1f));

        // the big ball
        Vector2 centre = new Vector2(206f, 408f);
        RawImage preview = Centre("Preview", frame, centre, 316f).gameObject.AddComponent<RawImage>();
        preview.material = art.UiPreview;
        preview.raycastTarget = false;
        terminal.PreviewImage = preview;

        RectTransform contentRect = Full("Content", frame);
        CanvasGroup content = contentRect.gameObject.AddComponent<CanvasGroup>();
        content.blocksRaycasts = false;
        terminal.Content = content;
        Transform c = contentRect;

        // the rings turn all the time: their own small Canvas, so the rest of the slate is not redrawn with them
        RectTransform rings = Full("Rings", c);
        rings.gameObject.AddComponent<Canvas>();
        Ring(rings, "Ring_Dashed", centre, 292f, 1.4f, 60, 0.5f, 6f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        Ring(rings, "Ring_Arcs", centre, 276f, 3.5f, 4, 0.55f, -18f, Pink);

        // header
        Line(c, "Bullet", 46f, 38f, 8f, 8f, new Color(0.37f, 0.88f, 1f, 1f));
        Label(c, "LabCode", "LAB // ARCADE_02", 66f, 28f, 500f, 28f, 18f, art.Mono, Cyan, TextAlignmentOptions.Left, 6f);
        Label(c, "FileCode", "FILE: SKINS.EXE / RUNNING", 936f, 28f, 500f, 28f, 18f, art.Mono, Cyan, TextAlignmentOptions.Right, 6f);

        TMP_Text title = Label(c, "Title", "SKINS.EXE", 130f, 58f, 560f, 76f, 58f, art.Title, Color.white, TextAlignmentOptions.Right, 0f);
        if (art.UiTitle != null) title.fontSharedMaterial = art.UiTitle;
        Label(c, "Subtitle", "<color=#5FE0FF>//</color> SELECT ELEMENT", 714f, 58f, 640f, 76f, 44f, art.Text, Color.white, TextAlignmentOptions.Left, 12f);
        Rule(c, "Rule_Top", 146f);

        // left tile
        Box2(c, "Tile_Frame", 44f, 170f, 324f, 532f, art.Frame, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f));
        terminal.SymbolText = Label(c, "Symbol", "Xe", 64f, 178f, 206f, 92f, 96f, art.Text, Color.white, TextAlignmentOptions.Left, 0f);
        terminal.SymbolText.enableAutoSizing = true;      // a long formula gets smaller
        terminal.SymbolText.fontSizeMin = 24f;
        terminal.SymbolText.fontSizeMax = 96f;
        terminal.NumberText = Label(c, "Number", "54", 258f, 182f, 90f, 44f, 38f, art.Mono, Cyan, TextAlignmentOptions.Right, 0f);
        terminal.NameText = Label(c, "Name", "XENON", 64f, 560f, 284f, 44f, 36f, art.Text, Color.white, TextAlignmentOptions.Left, 3f);
        Label(c, "Status_Label", "STATUS", 64f, 612f, 120f, 30f, 18f, art.Mono, Cyan, TextAlignmentOptions.Left, 2f);
        terminal.StatusText = Label(c, "Status", "OWNED", 164f, 612f, 184f, 30f, 18f, art.Mono, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Status_Line", 64f, 642f, 284f, 1f, CyanLine);
        Label(c, "Price_Label", "DIAMONDS", 64f, 648f, 140f, 30f, 18f, art.Mono, Cyan, TextAlignmentOptions.Left, 2f);
        terminal.PriceText = Label(c, "Price", "-", 204f, 648f, 144f, 30f, 18f, art.Mono, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Price_Line", 64f, 678f, 284f, 1f, CyanLine);

        // the count and the money, in the gap at the top of the table
        terminal.CountText = Label(c, "Count", "DATA // SKINS 1 / 16", 560f, 218f, 340f, 36f, 20f, art.Mono, Cyan, TextAlignmentOptions.Left, 5f);
        Icon(c, "Bank_Icon", 940f, 220f, 32f, art.Diamond);
        terminal.BankText = Label(c, "Bank", "0", 982f, 216f, 110f, 40f, 34f, art.Text, Color.white, TextAlignmentOptions.Left, 0f);

        // the table: the empty squares and their letters
        ShopTableGrid grid = Full("Table_Squares", c).gameObject.AddComponent<ShopTableGrid>();
        grid.TableStart = terminal.TableStart;
        grid.TableStep = terminal.TableStep;
        grid.SquareSize = terminal.SquareSize;
        grid.color = CyanFaint;
        grid.raycastTarget = false;

        RectTransform letters = Full("Table_Letters", c);
        for (int number = 1; number <= PeriodicTable.Last; number++)
        {
            if (!PeriodicTable.IsDrawn(number)) continue;
            Vector2Int place = PeriodicTable.Place(number);
            Label(letters, PeriodicTable.Symbol(number), PeriodicTable.Symbol(number),
                terminal.TableStart.x + place.x * terminal.TableStep, terminal.TableStart.y + place.y * terminal.TableStep,
                terminal.SquareSize, terminal.SquareSize, 20f, art.Text, new Color(0.5f, 0.62f, 0.68f, 1f), TextAlignmentOptions.Center, 0f);
        }

        // the row under the table
        Label(c, "Mystery_Label", "UNDISCOVERED", 486f, 640f, 280f, 28f, 22f, art.Text, Body, TextAlignmentOptions.Left, 2f);
        Label(c, "Mystery_Hint", "BELOW FRANCIUM", 486f, 668f, 280f, 24f, 16f, art.Mono, Cyan, TextAlignmentOptions.Left, 2f);
        Label(c, "Molecule_Label", "MOLECULES", 800f, 640f, 170f, 28f, 22f, art.Text, Body, TextAlignmentOptions.Left, 2f);
        Label(c, "Molecule_Hint", "ATOMS, TOGETHER", 800f, 668f, 176f, 24f, 16f, art.Mono, Cyan, TextAlignmentOptions.Left, 2f);

        // the squares of the skins: the script sends each one to its place when the menu opens
        RectTransform squares = Full("Skins", c);
        terminal.Cells = new ShopTerminal.Cell[CellCount];
        for (int i = 0; i < CellCount; i++)
            terminal.Cells[i] = MakeCell(squares, i, terminal, art);

        // note
        Box2(c, "Note_Frame", 44f, 720f, 1392f, 78f, art.Frame, CyanLine);
        Label(c, "Note_Title", "NOTE", 62f, 726f, 200f, 22f, 16f, art.Mono, Cyan, TextAlignmentOptions.Left, 6f);
        terminal.NoteText = Label(c, "Note", "", 62f, 750f, 1356f, 40f, 22f, art.Mono, Body, TextAlignmentOptions.TopLeft, 0f);

        // buttons
        Rule(c, "Rule_Bottom", 814f);
        Box2(c, "Hint_Frame", 330f, 836f, 820f, 62f, art.Frame, CyanLine);
        terminal.BuyHint = Label(c, "Hint_Buy", "[ENTER] BUY", 346f, 840f, 270f, 54f, 26f, art.Text, Body, TextAlignmentOptions.Center, 6f);
        terminal.SpinHint = Label(c, "Hint_Spin", "[Q / E] SPIN", 616f, 840f, 330f, 54f, 26f, art.Text, Body, TextAlignmentOptions.Center, 6f);
        terminal.BackHint = Label(c, "Hint_Back", "[ESC] BACK", 946f, 840f, 190f, 54f, 26f, art.Text, Body, TextAlignmentOptions.Center, 6f);

        Label(c, "Footer_Left", "NEON ARCADE LAB — EXPERIMENTAL DIVISION", 46f, 921f, 700f, 26f, 16f, art.Mono, Cyan, TextAlignmentOptions.Left, 4f);
        Label(c, "Footer_Right", "© LAB SYSTEM v2.4 // STABLE", 834f, 921f, 600f, 26f, 16f, art.Mono, Cyan, TextAlignmentOptions.Right, 4f);

        // scanlines over everything
        Graphic[] screens = { background, preview, null };
        if (art.UiGlass != null)
        {
            Image glass = Full("Glass", panel).gameObject.AddComponent<Image>();
            glass.material = art.UiGlass;
            glass.raycastTarget = false;
            screens[2] = glass;
        }
        terminal.ScreenGraphics = screens;

        foreach (Transform t in panel.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = LayerMask.NameToLayer("UI");

        EditorUtility.SetDirty(terminal);
    }

    private static ShopTerminal.Cell MakeCell(Transform parent, int i, ShopTerminal terminal, Art art)
    {
        ShopTerminal.Cell cell = new ShopTerminal.Cell();
        cell.Root = At("Skin_" + (i + 1).ToString("00"), parent, 0f, 0f, terminal.SquareSize, terminal.SquareSize);

        cell.Fill = Full("Fill", cell.Root).gameObject.AddComponent<Image>();
        cell.Fill.raycastTarget = false;

        cell.Thumb = At("Ball", cell.Root, 0f, 0f, 38f, 38f).gameObject.AddComponent<RawImage>();
        cell.Thumb.raycastTarget = false;

        TextMeshProUGUI letters = Full("Symbol", cell.Root).gameObject.AddComponent<TextMeshProUGUI>();
        if (art.Text != null) letters.font = art.Text;
        letters.margin = new Vector4(5f, 2f, 5f, 4f);
        letters.fontSize = 18f;
        letters.color = Color.white;
        letters.textWrappingMode = TextWrappingModes.NoWrap;
        letters.raycastTarget = false;
        cell.Symbol = letters;

        cell.Outline = Full("Outline", cell.Root).gameObject.AddComponent<Image>();
        cell.Outline.sprite = art.Frame;
        cell.Outline.type = Image.Type.Sliced;
        cell.Outline.fillCenter = false;
        cell.Outline.raycastTarget = false;
        return cell;
    }

    // ------------------------------------------------------------------
    // SMALL UI HELPERS
    // ------------------------------------------------------------------
    private static RectTransform Ui(string name, Transform parent)
    {
        RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Full(string name, Transform parent)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    // x and y = the top left corner, from the top left of the parent
    private static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform Centre(string name, Transform parent, Vector2 centre, float size)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(centre.x, -centre.y);
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }

    private static void Ring(Transform parent, string name, Vector2 centre, float size, float line, int pieces, float filled, float spin, Color colour)
    {
        ShopRing ring = Centre(name, parent, centre, size).gameObject.AddComponent<ShopRing>();
        ring.LineWidth = line;
        ring.Pieces = pieces;
        ring.Filled = filled;
        ring.SpinSpeed = spin;
        ring.color = colour;
        ring.raycastTarget = false;
    }

    private static Image Line(Transform parent, string name, float x, float y, float width, float height, Color colour)
    {
        Image image = At(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    private static void Rule(Transform parent, string name, float y)
    {
        Line(parent, name, 32f, y, FrameWidth - 64f, 1.5f, CyanLine);
        foreach (float x in new[] { 32f, 250f, 1230f, FrameWidth - 33f })
            Line(parent, name + "_Tick", x, y - 6f, 1.5f, 13f, Cyan);

        Image diamond = Line(parent, name + "_Diamond", FrameWidth * 0.5f, y, 9f, 9f, Cyan);
        diamond.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
    }

    private static void Box2(Transform parent, string name, float x, float y, float width, float height, Sprite frame, Color colour)
    {
        Image image = Line(parent, name, x, y, width, height, colour);
        image.sprite = frame;
        image.type = Image.Type.Sliced;
        image.fillCenter = false;
    }

    private static Image Icon(Transform parent, string name, float x, float y, float size, Sprite sprite)
    {
        Image image = Line(parent, name, x, y, size, size, new Color(0.56f, 0.89f, 1f, 1f));
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
    }

    private static TextMeshProUGUI Label(Transform parent, string name, string words, float x, float y, float width, float height,
        float size, TMP_FontAsset font, Color ink, TextAlignmentOptions align, float spacing)
    {
        TextMeshProUGUI text = At(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = words;
        text.fontSize = size;
        text.color = ink;
        text.alignment = align;
        text.characterSpacing = spacing;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
