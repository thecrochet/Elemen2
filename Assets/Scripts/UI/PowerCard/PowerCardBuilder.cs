#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// GameObject > Elemento > UI > Power Card
//   Makes the "NEW POWER" card system and puts one card in the open scene. Anything already there is never rebuilt.
//
// GameObject > Elemento > UI > Power Card (update look)
//   Redraws the EXISTING card and the Ion Surge rig with the layout written below. The prefabs stay the same files,
//   so every link (scenes, data) survives. Hand-made changes INSIDE these two prefabs are replaced.
//
// GameObject > Elemento > UI > Power Card (Thermal Burst)
//   Makes the Fire card: its data, its diagram rig, its materials, and adds it to the card's list.
//   Run it again to redraw the Fire rig. Data already there is never replaced.
//
// GameObject > Elemento > UI > Power Card (Earth, Air, Water)
//   Makes the Seismic Drop, Vortex Lift and Osmotic Shift cards: data, diagram rigs, materials, and the card's list.
//   Adds the second status row of Thermal Burst. Run it again to redraw the 3 rigs. Data already there is never replaced.
//
// All of them show a list of what they will do first and wait for OK.
//
//   Assets/Prefabs/UI/PowerCard/PowerCard.prefab        the card (Canvas + PowerCard script)
//   Assets/Prefabs/UI/PowerCard/Rig_IonSurge.prefab     the Ion Surge blueprint (ball, wall, arcs, rings, crosshair, camera)
//   Assets/Prefabs/UI/PowerCard/RT_PowerDiagram.renderTexture
//   Assets/Prefabs/UI/PowerCard/Art/                    small generated shapes, line materials, the card's own 3 fonts
//   Assets/ART/Materials/UI/M_UI_PowerCardGrid*.mat     the old-screen look (background, diagram, glass)
//   Assets/ART/Materials/Ball/M_PC_Ball_Base.mat        the base ball skin, with a clock that runs while frozen
//   Assets/Data/PowerCards/PowerCard_IonSurge.asset     the texts of the Ion Surge card (Base gate, 50 %)
public static class PowerCardBuilder
{
    private const string Root = "Assets/Prefabs/UI/PowerCard";
    private const string ArtFolder = Root + "/Art";
    private const string DataFolder = "Assets/Data/PowerCards";
    private const string UiMaterials = "Assets/ART/Materials/UI";
    private const string BallMaterials = "Assets/ART/Materials/Ball";
    private const string FontFolder = "Assets/ART/Fonts";

    private const string CardPath = Root + "/PowerCard.prefab";
    private const string RigPath = Root + "/Rig_IonSurge.prefab";
    private const string RtPath = Root + "/RT_PowerDiagram.renderTexture";
    private const string DataPath = DataFolder + "/PowerCard_IonSurge.asset";

    private const string FireRigPath = Root + "/Rig_ThermalBurst.prefab";
    private const string FireDataPath = DataFolder + "/PowerCard_ThermalBurst.asset";

    private const int RtWidth = 1120;
    private const int RtHeight = 912;

    // colours of the reference
    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 0.85f);      // #8FE3FF at 85 %
    private static readonly Color CyanLine = new Color(0.35f, 0.8f, 1f, 0.5f);
    private static readonly Color CyanFaint = new Color(0.35f, 0.8f, 1f, 0.22f);
    private static readonly Color Gold = new Color(1f, 0.851f, 0.4f, 1f);
    private static readonly Color BodyColour = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color PanelColour = new Color(0.02f, 0.06f, 0.09f, 0.55f);

    // ------------------------------------------------------------------
    // MENUS
    // ------------------------------------------------------------------
    [MenuItem("GameObject/Elemento/UI/Power Card", false, 40)]
    private static void Build()
    {
        bool hasCard = File.Exists(CardPath);
        bool hasRig = File.Exists(RigPath);
        bool hasData = File.Exists(DataPath);
        bool inScene = Object.FindFirstObjectByType<PowerCard>(FindObjectsInactive.Include) != null;

        StringBuilder what = new StringBuilder();
        what.AppendLine(Line(hasCard, "PowerCard.prefab (the card canvas + script)"));
        what.AppendLine(Line(hasRig, "Rig_IonSurge.prefab (the blueprint diagram)"));
        what.AppendLine(Line(File.Exists(RtPath), "RT_PowerDiagram (Render Texture)"));
        what.AppendLine(Line(hasData, "PowerCard_IonSurge data (Base gate, fixed 50 %)"));
        what.AppendLine(Line(inScene, "a PowerCard object in this scene"));
        what.AppendLine("  + any missing font, shape or material of the card");
        what.AppendLine();
        what.AppendLine("Things already there are skipped, never replaced.");

        if (!EditorUtility.DisplayDialog("Build the Power Card?", what.ToString(), "Build", "Cancel")) return;

        CreateFolder(Root);
        CreateFolder(ArtFolder);
        CreateFolder(DataFolder);

        Art art = MakeArt();
        RenderTexture rt = MakeRenderTexture();

        if (!hasRig)
        {
            GameObject root = new GameObject("Rig_IonSurge");
            root.AddComponent<PowerDiagramRig>();
            FillIonRig(root, art);
            PrefabUtility.SaveAsPrefabAsset(root, RigPath);
            Object.DestroyImmediate(root);
        }

        PowerCardData data = AssetDatabase.LoadAssetAtPath<PowerCardData>(DataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<PowerCardData>();
            data.Element = PowerUpType.None;
            data.UseFixedCharge = true;
            data.FixedCharge = 50;
            data.DiagramRig = AssetDatabase.LoadAssetAtPath<PowerDiagramRig>(RigPath);
            AssetDatabase.CreateAsset(data, DataPath);
        }

        if (!hasCard)
        {
            GameObject root = new GameObject("PowerCard");
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<PowerCard>().Cards = new[] { data };

            FillCard(root, art, rt);
            PrefabUtility.SaveAsPrefabAsset(root, CardPath);
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();

        if (!inScene)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CardPath));
            Undo.RegisterCreatedObjectUndo(instance, "Create Power Card");
            EditorSceneManager.MarkSceneDirty(instance.scene);
            Selection.activeGameObject = instance;
        }

        Debug.Log("Power Card built. Prefabs in " + Root + ", data in " + DataFolder + ".");
    }

    [MenuItem("GameObject/Elemento/UI/Power Card (update look)", false, 41)]
    private static void UpdateLook()
    {
        if (!File.Exists(CardPath) || !File.Exists(RigPath))
        {
            EditorUtility.DisplayDialog("Power Card", "There is no Power Card yet. Use GameObject > Elemento > UI > Power Card first.", "OK");
            return;
        }

        string what =
            "CHANGED\n"
            + "  PowerCard.prefab: everything inside the 'Card' object is redrawn\n"
            + "  Rig_IonSurge.prefab: everything inside is redrawn (blueprint)\n"
            + "  RT_PowerDiagram: size " + RtWidth + " x " + RtHeight + "\n"
            + "  M_PC_Title, M_PC_LineGold, M_PC_LineCyan, M_PC_LineCyanDash: new colours (only if not done yet)\n\n"
            + "CREATED IF MISSING\n"
            + "  3 fonts only for the card (PC_..._SDF), small generated shapes, M_PC_Subtitle\n"
            + "  M_UI_PowerCardGrid, _Diagram, _Glass, M_PC_Ball_Base\n\n"
            + "DELETED\n"
            + "  No file. But hand-made changes INSIDE the two prefabs are replaced.\n\n"
            + "The scene, the shared fonts and the card's texts and timings are not touched.";

        if (!EditorUtility.DisplayDialog("Update the look of the Power Card?", what, "Update", "Cancel")) return;

        Art art = MakeArt();
        RenderTexture rt = MakeRenderTexture();

        GameObject rig = PrefabUtility.LoadPrefabContents(RigPath);
        ClearChildren(rig.transform);
        FillIonRig(rig, art);
        PrefabUtility.SaveAsPrefabAsset(rig, RigPath);
        PrefabUtility.UnloadPrefabContents(rig);

        GameObject card = PrefabUtility.LoadPrefabContents(CardPath);
        Transform old = card.transform.Find("Card");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        FillCard(card, art, rt);
        PrefabUtility.SaveAsPrefabAsset(card, CardPath);
        PrefabUtility.UnloadPrefabContents(card);

        AssetDatabase.SaveAssets();
        Debug.Log("Power Card: look updated.");
    }

    [MenuItem("GameObject/Elemento/UI/Power Card (Thermal Burst)", false, 42)]
    private static void BuildThermalBurst()
    {
        if (!File.Exists(CardPath))
        {
            EditorUtility.DisplayDialog("Power Card", "There is no Power Card yet. Use GameObject > Elemento > UI > Power Card first.", "OK");
            return;
        }

        bool hasRig = File.Exists(FireRigPath);
        bool hasData = File.Exists(FireDataPath);

        StringBuilder what = new StringBuilder();
        what.AppendLine(hasRig ? "  CHANGED: Rig_ThermalBurst.prefab is redrawn (hand-made changes inside it are replaced)"
            : "  + Rig_ThermalBurst.prefab (fire ball, breakable wall, 3 dash lines, breach burst)");
        what.AppendLine(Line(hasData, "PowerCard_ThermalBurst data"));
        what.AppendLine("  + if missing: M_PC_Title_Fire, M_PC_LineFire, M_PC_Hole, M_PC_Ball_Fire");
        what.AppendLine("  CHANGED: PowerCard.prefab: Thermal Burst added to Cards, colour gradient on the charge bar,");
        what.AppendLine("     a single status row uses the whole space");
        what.AppendLine();
        what.AppendLine("No file is deleted. No scene is touched.");

        if (!EditorUtility.DisplayDialog("Build the Thermal Burst card?", what.ToString(), "Build", "Cancel")) return;

        Art art = MakeArt();

        GameObject rig;
        if (hasRig)
        {
            rig = PrefabUtility.LoadPrefabContents(FireRigPath);
            ClearChildren(rig.transform);
        }
        else
        {
            rig = new GameObject("Rig_ThermalBurst");
            rig.AddComponent<PowerDiagramRig>();
        }
        FillFireRig(rig, art);
        PrefabUtility.SaveAsPrefabAsset(rig, FireRigPath);
        if (hasRig) PrefabUtility.UnloadPrefabContents(rig);
        else Object.DestroyImmediate(rig);

        PowerCardData data = AssetDatabase.LoadAssetAtPath<PowerCardData>(FireDataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<PowerCardData>();
            FillFireData(data, art);
            AssetDatabase.CreateAsset(data, FireDataPath);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(CardPath);
        PowerCard card = root.GetComponent<PowerCard>();
        if (System.Array.IndexOf(card.Cards, data) < 0)
        {
            List<PowerCardData> cards = new List<PowerCardData>(card.Cards) { data };
            card.Cards = cards.ToArray();
        }
        AddFireParts(card);
        PrefabUtility.SaveAsPrefabAsset(root, CardPath);
        PrefabUtility.UnloadPrefabContents(root);

        AssetDatabase.SaveAssets();
        Debug.Log("Power Card: Thermal Burst ready.");
    }

    private static void FillFireData(PowerCardData data, Art art)
    {
        data.Element = PowerUpType.Fire;
        data.Title = "THERMAL BURST";
        data.Subtitle = "// NEW POWER";
        data.FileCode = "FILE: PW-02 / UNSTABLE";
        data.TitleMaterial = art.TitleFire;
        data.DiagramRig = AssetDatabase.LoadAssetAtPath<PowerDiagramRig>(FireRigPath);
        data.StatusTitle = "WALL // BREACH";
        data.ChargeLabel = "COMBUSTION CHARGE";
        data.UseFixedCharge = false;
        data.StatusLines = new[] { new PowerCardData.StatusLine { Label = "CORE IGNITED", Badge = "UNSTABLE", Warning = true } };
        data.Note = "Creates openings through weakened walls.";
        data.Hint = new[]
        {
            new PowerCardData.HintPart { Key = PowerCardData.HintKey.None, Word = "PRESS" },
            // Dash has two keyboard keys (J first, then X): the card shows X. The gamepad key is read from the binding
            new PowerCardData.HintPart { Key = PowerCardData.HintKey.Dash, KeyboardText = "X", Word = "DASH" },
        };
        data.Accent = new Color(1f, 0.478f, 0.18f, 1f);          // #FF7A2E
        data.BarEndColour = new Color(1f, 0.82f, 0.25f, 1f);
    }

    // small additions to the card, harmless for the other powers
    private static void AddFireParts(PowerCard card)
    {
        PowerCardBarGradient gradient = card.ChargeFill.GetComponent<PowerCardBarGradient>();
        if (gradient == null) gradient = card.ChargeFill.gameObject.AddComponent<PowerCardBarGradient>();
        card.ChargeGradient = gradient;
        card.ChargeBack = card.ChargeFill.transform.parent.GetComponent<Image>();

        VerticalLayoutGroup rows = card.StatusRoot.GetComponent<VerticalLayoutGroup>();
        if (rows != null) rows.childForceExpandHeight = true;
    }

    private static string Line(bool exists, string text)
    {
        return (exists ? "  (already there) " : "  + ") + text;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }

    private static void CreateFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        CreateFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------
    // ART: fonts, shapes, materials
    // ------------------------------------------------------------------
    private struct Art
    {
        public TMP_FontAsset TitleFont, BodyFont, MonoFont;
        public Sprite Frame, White, Pill, Warning, Square;
        public Material Title, TitleFire, Subtitle;
        public Material LineGold, LineFire, LineCyan, LineCyanDash, Hole, Ball, BallFire;
        public Material Screen, Diagram, Glass;
    }

    private static Art MakeArt()
    {
        Art art = new Art();

        // the card's own fonts (the shared ones miss the long dash, the arrow and the copyright sign)
        string letters = "";
        for (int c = 32; c < 127; c++) letters += (char)c;
        letters += "\u2014\u00A9";

        art.TitleFont = MakeFont("ArchivoBlack-Regular", "PC_ArchivoBlack_SDF", 72, 12, 1024, 1024, letters + "\u2192");
        art.BodyFont = MakeFont("Rajdhani-SemiBold", "PC_Rajdhani_SemiBold_SDF", 64, 9, 512, 1024, letters);
        art.MonoFont = MakeFont("ShareTechMono-Regular", "PC_ShareTechMono_SDF", 56, 8, 512, 1024, letters);
        // only Archivo Black has the arrow: the other two borrow it
        Borrow(art.BodyFont, art.TitleFont);
        Borrow(art.MonoFont, art.TitleFont);

        art.Frame = MakeSprite("T_PC_Frame", 16, 16, (x, y) =>
            x < 2 || y < 2 || x > 13 || y > 13 ? Color.white : Color.clear, new Vector4(3, 3, 3, 3), FilterMode.Point);
        art.White = MakeSprite("T_PC_White", 4, 4, (x, y) => Color.white, Vector4.zero, FilterMode.Point);
        art.Pill = MakeSprite("T_PC_Pill", 48, 48, PillPixel, new Vector4(23, 23, 23, 23), FilterMode.Bilinear);
        art.Warning = MakeSprite("T_PC_Warning", 64, 64, WarningPixel, Vector4.zero, FilterMode.Bilinear);

        // a small hollow square in a bigger empty picture, so it looks lighter than the warning sign
        art.Square = MakeSprite("T_PC_Square", 48, 48, (x, y) =>
        {
            int d = Mathf.Max(Mathf.Abs(x * 2 - 47), Mathf.Abs(y * 2 - 47)) / 2;
            return d <= 14 && d > 11 ? Color.white : Color.clear;
        }, Vector4.zero, FilterMode.Bilinear);

        Texture2D dash = MakeTexture("T_PC_Dash", 16, 4, (x, y) => x < 9 ? Color.white : Color.clear);

        Shader line = Shader.Find("Sprites/Default");
        art.LineGold = MakeMaterial(ArtFolder, "M_PC_LineGold", line, m => m.color = new Color(3f, 2.4f, 0.9f, 1f));
        art.LineCyan = MakeMaterial(ArtFolder, "M_PC_LineCyan", line, m => m.color = new Color(1f, 2.2f, 2.8f, 1f));
        art.LineCyanDash = MakeMaterial(ArtFolder, "M_PC_LineCyanDash", line, m =>
        {
            m.mainTexture = dash;
            m.color = new Color(0.8f, 1.8f, 2.3f, 0.9f);
        });
        if (art.LineCyanDash != null && art.LineCyanDash.mainTextureScale == Vector2.one)
        {
            art.LineCyanDash.mainTextureScale = new Vector2(2.5f, 1f);   // shorter dashes, like a technical drawing
            EditorUtility.SetDirty(art.LineCyanDash);
        }
        // the first version was near white: blueprint cyan instead. A colour you changed by hand is kept
        Recolour(art.LineGold, new Color(3f, 2.4f, 0.9f, 1f), new Color(1.3f, 1.1f, 0.5f, 1f));
        Recolour(art.LineCyan, new Color(1f, 2.2f, 2.8f, 1f), new Color(0.22f, 0.68f, 1f, 1f));
        Recolour(art.LineCyanDash, new Color(0.8f, 1.8f, 2.3f, 0.9f), new Color(0.5f, 0.9f, 1.1f, 1f));

        art.LineFire = MakeMaterial(ArtFolder, "M_PC_LineFire", line, m => m.color = new Color(1.05f, 0.5f, 0.02f, 1f));   // #FF7A2E, bright
        art.Hole = MakeMaterial(ArtFolder, "M_PC_Hole", line, m => m.color = Color.black);

        Shader screen = Shader.Find("Elemento/UI/PowerCardGrid");
        CreateFolder(UiMaterials);
        art.Screen = MakeMaterial(UiMaterials, "M_UI_PowerCardGrid", screen, m => m.SetFloat("_Job", 0f));
        art.Diagram = MakeMaterial(UiMaterials, "M_UI_PowerCardGrid_Diagram", screen, m => m.SetFloat("_Job", 1f));
        art.Glass = MakeMaterial(UiMaterials, "M_UI_PowerCardGrid_Glass", screen, m => m.SetFloat("_Job", 2f));

        art.Ball = MakeMaterial(BallMaterials, "M_PC_Ball_Base", Shader.Find("Elemento/Ball/BaseSpark Diagram"), m =>
        {
            Material skin = AssetDatabase.LoadAssetAtPath<Material>(BallMaterials + "/M_Ball_BaseSpark.mat");
            if (skin != null) m.CopyPropertiesFromMaterial(skin);   // the values of the real ball
        });

        art.BallFire = MakeMaterial(BallMaterials, "M_PC_Ball_Fire", Shader.Find("Elemento/Ball/Fire Diagram"), m =>
        {
            Material skin = AssetDatabase.LoadAssetAtPath<Material>(BallMaterials + "/M_Ball_Fire.mat");
            if (skin != null) m.CopyPropertiesFromMaterial(skin);
        });

        art.Title = GlowMaterial("M_PC_Title", art.TitleFont, m =>
        {
            m.SetColor("_FaceColor", new Color(1f, 0.973f, 0.839f, 1f));     // #FFF8D6
            m.EnableKeyword("BEVEL_ON");
            m.SetFloat("_Bevel", 0.35f);
            m.SetFloat("_BevelWidth", 0.1f);
            m.SetFloat("_BevelRoundness", 0.4f);
            m.SetFloat("_Diffuse", 0.06f);                                    // was 0.5: it turned the cream face beige
            m.SetFloat("_Ambient", 0.75f);
            m.SetFloat("_SpecularPower", 0.5f);                               // was 2: hard white edges
            m.SetColor("_GlowColor", new Color(1f, 0.914f, 0.478f, 0.6f));    // #FFE97A 60 %
            m.SetFloat("_GlowOffset", 0f);
            m.SetFloat("_GlowInner", 0.03f);
            m.SetFloat("_GlowOuter", 0.55f);
            m.SetFloat("_GlowPower", 0.35f);
        });
        art.TitleFire = GlowMaterial("M_PC_Title_Fire", art.TitleFont, m =>
        {
            m.CopyPropertiesFromMaterial(art.Title);                          // same bevel as the base title
            m.SetColor("_FaceColor", new Color(1f, 0.925f, 0.84f, 1f));
            m.SetColor("_GlowColor", new Color(1f, 0.4f, 0.12f, 0.75f));
        });
        art.Subtitle = GlowMaterial("M_PC_Subtitle", art.BodyFont, m =>
        {
            m.SetColor("_FaceColor", Color.white);
            m.SetColor("_GlowColor", new Color(0.35f, 0.8f, 1f, 0.35f));
            m.SetFloat("_GlowOffset", 0f);
            m.SetFloat("_GlowInner", 0.02f);
            m.SetFloat("_GlowOuter", 0.6f);
            m.SetFloat("_GlowPower", 0.6f);
        });

        return art;
    }

    private static TMP_FontAsset MakeFont(string source, string name, int size, int padding, int width, int height, string letters)
    {
        string path = ArtFolder + "/" + name + ".asset";
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font != null) return font;

        Font ttf = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "/" + source + ".ttf");
        if (ttf == null)
        {
            Debug.LogWarning("PowerCardBuilder: font file missing: " + FontFolder + "/" + source + ".ttf");
            return null;
        }

        font = TMP_FontAsset.CreateFontAsset(ttf, size, padding, GlyphRenderMode.SDFAA, width, height,
            AtlasPopulationMode.Dynamic, false);
        font.name = name;
        AssetDatabase.CreateAsset(font, path);

        font.material.name = name + " Material";
        font.atlasTexture.name = name + " Atlas";
        AssetDatabase.AddObjectToAsset(font.material, font);
        AssetDatabase.AddObjectToAsset(font.atlasTexture, font);

        if (!font.TryAddCharacters(letters, out string missing))
            Debug.LogWarning("PowerCardBuilder: " + name + " has no room or no shape for: " + missing);

        font.atlasPopulationMode = AtlasPopulationMode.Static;   // finished: nothing is added while playing
        EditorUtility.SetDirty(font);
        EditorUtility.SetDirty(font.atlasTexture);
        EditorUtility.SetDirty(font.material);
        AssetDatabase.SaveAssets();
        return font;
    }

    private static void Borrow(TMP_FontAsset font, TMP_FontAsset from)
    {
        if (font == null || from == null) return;
        if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new List<TMP_FontAsset>();
        if (font.fallbackFontAssetTable.Contains(from)) return;

        font.fallbackFontAssetTable.Add(from);
        EditorUtility.SetDirty(font);
    }

    // a text material with glow, tied to one font. Set up only once per font: your later changes are kept
    private static Material GlowMaterial(string name, TMP_FontAsset font, System.Action<Material> setup)
    {
        if (font == null) return null;

        string path = ArtFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null && material.GetTexture("_MainTex") == font.atlasTexture) return material;

        bool isNew = material == null;
        if (isNew) material = new Material(font.material) { name = name };

        material.shader = Shader.Find("TextMeshPro/Distance Field");
        material.SetTexture("_MainTex", font.atlasTexture);
        material.SetFloat("_TextureWidth", font.atlasWidth);
        material.SetFloat("_TextureHeight", font.atlasHeight);
        material.SetFloat("_GradientScale", font.atlasPadding + 1);
        material.SetFloat("_WeightNormal", font.normalStyle);
        material.SetFloat("_WeightBold", font.boldStyle);
        material.EnableKeyword("GLOW_ON");
        setup(material);

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    private static void Recolour(Material material, Color from, Color to)
    {
        if (material == null) return;
        Color now = material.color;
        if (Mathf.Abs(now.r - from.r) + Mathf.Abs(now.g - from.g) + Mathf.Abs(now.b - from.b) > 0.01f) return;

        material.color = to;
        EditorUtility.SetDirty(material);
    }

    private static Material MakeMaterial(string folder, string name, Shader shader, System.Action<Material> setup)
    {
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        if (shader == null)
        {
            Debug.LogWarning("PowerCardBuilder: shader missing for " + name);
            return null;
        }

        material = new Material(shader) { name = name };
        setup(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static RenderTexture MakeRenderTexture()
    {
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RtPath);

        if (rt == null)
        {
            rt = new RenderTexture(RtWidth, RtHeight, 16, RenderTextureFormat.DefaultHDR) { name = "RT_PowerDiagram", antiAliasing = 2 };
            SetUpGlow(rt);
            AssetDatabase.CreateAsset(rt, RtPath);
        }
        else if (rt.width != RtWidth || rt.height != RtHeight || !rt.useMipMap)
        {
            rt.Release();
            rt.width = RtWidth;
            rt.height = RtHeight;
            SetUpGlow(rt);
            EditorUtility.SetDirty(rt);
        }

        return rt;
    }

    // Unity keeps smaller copies of the picture: PowerCardGrid reads them as a soft glow
    private static void SetUpGlow(RenderTexture rt)
    {
        rt.useMipMap = true;
        rt.autoGenerateMips = true;
        rt.filterMode = FilterMode.Trilinear;
    }

    // a rounded box outline, 2.5 px thick
    private static Color PillPixel(int x, int y)
    {
        float d = new Vector2(x - 23.5f, y - 23.5f).magnitude;
        float line = 1f - Mathf.Clamp01(Mathf.Abs(d - 21.5f) - 0.75f);
        return new Color(1f, 1f, 1f, line);
    }

    // a triangle outline with a "!" inside
    private static Color WarningPixel(int x, int y)
    {
        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
        float d = Mathf.Min(Edge(p, new Vector2(4, 7), new Vector2(60, 7)),
            Mathf.Min(Edge(p, new Vector2(4, 7), new Vector2(32, 57)), Edge(p, new Vector2(60, 7), new Vector2(32, 57))));
        d = Mathf.Min(d, Edge(p, new Vector2(32, 25), new Vector2(32, 39)));
        d = Mathf.Min(d, Edge(p, new Vector2(32, 16), new Vector2(32, 17)));
        return new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(d - 2f));
    }

    private static float Edge(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return (p - Vector2.Lerp(a, b, t)).magnitude;
    }

    private static string WritePng(string name, int w, int h, System.Func<int, int, Color> pixel)
    {
        string path = ArtFolder + "/" + name + ".png";
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, pixel(x, y));

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private static Texture2D MakeTexture(string name, int w, int h, System.Func<int, int, Color> pixel)
    {
        string path = ArtFolder + "/" + name + ".png";

        if (!File.Exists(path))
        {
            WritePng(name, w, h, pixel);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> pixel, Vector4 border, FilterMode filter)
    {
        string path = ArtFolder + "/" + name + ".png";

        if (!File.Exists(path))
        {
            WritePng(name, w, h, pixel);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.filterMode = filter;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ------------------------------------------------------------------
    // THE ION SURGE BLUEPRINT (a small flat scene, filmed by an orthographic camera)
    // The picture is 9.58 x 7.8 units: x from -4.79 to 4.79, y from -3.9 to 3.9. 1 unit = 73 px on the card.
    // Everything is cyan line art, except the ball and the main trajectory (the power's colour).
    // ------------------------------------------------------------------
    private static readonly Vector2 BallAt = new Vector2(-1.96f, -0.82f);

    private static void FillIonRig(GameObject root, Art art)
    {
        PowerDiagramRig rig = root.GetComponent<PowerDiagramRig>();
        rig.DiagramCamera = MakeCamera(root.transform);

        // construction lines: axes of the ball, ground, limits, scattered marks
        DiagramLineArt plan = LineArt(root.transform, "Blueprint_Construction", Vector3.forward * 2f, art.LineCyan, 0.1f, 0.6f);
        plan.Segments = new[]
        {
            Seg(BallAt.x - 2.25f, BallAt.y, 1.9f, BallAt.y, 0.014f, 0.1f, 0.35f),
            Seg(BallAt.x, BallAt.y - 2.25f, BallAt.x, BallAt.y + 2.25f, 0.014f, 0.1f, 0.35f),
            Seg(-0.75f, -3.3f, 3.95f, -3.3f, 0.016f, 0.16f, 0.6f),
            Seg(-2.3f, 3.5f, 1.95f, 3.5f, 0.014f, 0.16f, 0.3f),
            Seg(1.07f, -3.7f, 1.07f, 3.5f, 0.014f, 0.16f, 0.22f),
            Seg(BallAt.x, -3.3f, BallAt.x, BallAt.y - 2.25f, 0.014f, 0f, 0.15f),
            Seg(1.9f, 0.75f, 1.2f, 0.75f, 0.014f, 0.06f, 0.5f),
        };
        plan.Crosses = new[]
        {
            Mark(-4.1f, 2.97f, 0.24f, true, 0.5f), Mark(0.11f, 2.97f, 0.24f, true, 0.5f), Mark(-1.96f, 1.56f, 0.28f, true, 0.7f),
            Mark(0.97f, -0.82f, 0.26f, true, 0.7f), Mark(-0.1f, -2.57f, 0.24f, true, 0.6f), Mark(-3.91f, -2.57f, 0.24f, true, 0.6f),
            Mark(-3.7f, 1.75f, 0.1f, false, 0.6f), Mark(-3.3f, -2.3f, 0.12f, false, 0.6f), Mark(-1.0f, -2.2f, 0.1f, false, 0.6f),
            Mark(0.75f, 1.0f, 0.1f, false, 0.5f), Mark(1.5f, -2.2f, 0.12f, false, 0.5f), Mark(-0.4f, 2.1f, 0.1f, false, 0.4f),
        };

        MakeWall(root.transform, art);
        Transform ball = MakeBall(root.transform, "Ball (base skin)", art.Ball, rig);
        MakeRings(root.transform, art, art.LineGold);
        // trajectories: 3 tries in dashes, then the real one
        Vector2[] from = { new Vector2(-1.52f, 0.12f), new Vector2(-1.36f, 0.02f), new Vector2(-1.18f, -0.14f), new Vector2(-1.3f, -1.05f) };
        Vector2[] to = { new Vector2(1.98f, 2.9f), new Vector2(1.98f, 2.2f), new Vector2(1.98f, 1.5f), new Vector2(1.98f, 0.75f) };
        float[] bends = { 0.75f, 0.6f, 0.45f, -0.7f };
        Transform mainHit = null;

        for (int i = 0; i < from.Length; i++)
        {
            bool solid = i == from.Length - 1;
            string id = solid ? "Main" : (i + 1).ToString();
            Transform start = Empty("From_" + id, root.transform, from[i]).transform;
            Transform end = Empty("Hit_" + id, root.transform, to[i]).transform;
            if (solid) mainHit = end;
            MakeArc(root.transform, "Arc_" + id, start, end, bends[i], 0.7f + i * 0.25f, solid, art, art.LineGold);
        }

        // labels and their leader lines (they don't turn with the rings, so they stay readable)
        DiagramLineArt leaders = LineArt(root.transform, "Leader_Lines", Vector3.zero, art.LineCyan, 0.9f, 0.4f);
        leaders.Segments = new[]
        {
            Seg(-3.91f, 2.36f, -1.7f, 2.36f, 0.016f, 0f, 0.6f),
            Seg(0.62f, 0.42f, -0.07f, 0.42f, 0.016f, 0f, 0.8f), Seg(-0.07f, 0.42f, -0.4f, 0.1f, 0.016f, 0f, 0.8f),
            Seg(0.45f, -1.8f, -0.5f, -1.8f, 0.016f, 0f, 0.8f), Seg(-0.5f, -1.8f, -1.0f, -1.38f, 0.016f, 0f, 0.8f),
            Seg(4.7f, 2.52f, 3.45f, 2.52f, 0.016f, 0f, 0.8f), Seg(3.45f, 2.52f, 2.98f, 2.12f, 0.016f, 0f, 0.8f),
        };
        GameObject[] labels =
        {
            Label(root.transform, art, "Label_Ball", "BALL // NEUTRON CORE", new Vector2(-3.83f, 2.53f), 2.2f),
            Label(root.transform, art, "Label_JUMP", "JUMP", new Vector2(0.06f, 0.58f), 2.2f),
            Label(root.transform, art, "Label_CHARGE", "CHARGE", new Vector2(-0.4f, -1.64f), 2.2f),
            Label(root.transform, art, "Label_WallContact", "WALL CONTACT", new Vector2(3.48f, 2.67f), 1.6f),
            Label(root.transform, art, "Label_WallSurface", "WALL // SURFACE", new Vector2(3.75f, -1.6f), 2.3f),
        };
        labels[4].transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        MakeCrosshair(root.transform, art, new[] { (Vector2)BallAt, new Vector2(0.11f, 2.97f), (Vector2)mainHit.localPosition, new Vector2(-3.1f, -1.9f) });
        MakeSparks(root.transform, ball.localPosition, art);

        PowerCardBoot boot = root.GetComponent<PowerCardBoot>();
        if (boot == null) boot = root.AddComponent<PowerCardBoot>();
        boot.Steps = new PowerCardBoot.Step[labels.Length];
        for (int i = 0; i < labels.Length; i++)
            boot.Steps[i] = Step(labels[i], 0.9f + i * 0.12f, 0.3f, PowerCardBoot.Style.Type);
    }

    private static Camera MakeCamera(Transform root)
    {
        GameObject go = Empty("DiagramCamera", root, new Vector3(0f, 0f, -10f));
        Camera cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 3.9f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);     // the card ADDS this picture: black = nothing, so no box is visible
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 30f;
        cam.allowHDR = true;
        cam.enabled = false;
        UniversalAdditionalCameraData extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = false;                  // the glow is drawn by PowerCardGrid, much cheaper than bloom
        extra.renderShadows = false;
        return cam;
    }

    // the rings around the ball: each one turns at its own speed. "hot" = the two rings in the power's colour
    private static void MakeRings(Transform root, Art art, Material hot)
    {
        MakeRings(root, art, hot, new Vector3(BallAt.x, BallAt.y, 0.2f));
    }

    private static void MakeRings(Transform root, Art art, Material hot, Vector3 centre)
    {
        DiagramLineArt core = LineArt(root, "Ring_Core", centre, hot, 0.35f, 0.4f);
        core.Rings = new[]
        {
            Arc(0.9f, 10f, 150f, 0.07f, 0f, 0.6f), Arc(0.9f, 172f, 118f, 0.07f, 0f, 0.6f), Arc(0.9f, 302f, 56f, 0.07f, 0f, 0.6f),
            Arc(0.82f, 0f, 360f, 0.014f, 0f, 0.8f),
        };
        Spin(core, 26f, 0.02f);

        DiagramLineArt arcs = LineArt(root, "Ring_Arcs", centre, hot, 0.5f, 0.4f);
        arcs.Rings = new[]
        {
            Arc(1.05f, 20f, 62f, 0.024f, 0f, 0.8f), Arc(1.05f, 200f, 50f, 0.024f, 0f, 0.8f),
            Arc(1.15f, 112f, 46f, 0.04f, 0f, 0.55f), Arc(1.15f, 292f, 36f, 0.04f, 0f, 0.55f),
        };
        Spin(arcs, -48f, 0f);

        DiagramLineArt dashed = LineArt(root, "Ring_Dashed", centre, art.LineCyan, 0.3f, 0.6f);
        dashed.Rings = new[] { Arc(1.42f, 0f, 360f, 0.016f, 0.09f, 0.75f), Arc(1.5f, 40f, 70f, 0.03f, 0f, 0.6f), Arc(1.5f, 220f, 40f, 0.03f, 0f, 0.6f) };
        Spin(dashed, 14f, 0f);

        DiagramLineArt outer = LineArt(root, "Ring_Outer", centre, art.LineCyan, 0.2f, 0.7f);
        outer.Rings = new[] { Arc(1.95f, 8f, 152f, 0.016f, 0f, 0.6f), Arc(1.95f, 176f, 168f, 0.016f, 0f, 0.6f), Arc(1.7f, 0f, 360f, 0.012f, 0f, 0.25f) };
        outer.Segments = new DiagramLineArt.Segment[36];
        for (int i = 0; i < 36; i++)
        {
            Vector3 dir = Polar(1f, i * 10f);
            float inside = i % 9 == 0 ? 1.76f : (i % 3 == 0 ? 1.84f : 1.89f);
            outer.Segments[i] = Seg(dir.x * inside, dir.y * inside, dir.x * 1.95f, dir.y * 1.95f, 0.014f, 0f, 0.6f);
        }
        Spin(outer, -7f, 0f);
    }

    private static Transform MakeBall(Transform root, string name, Material skin, PowerDiagramRig rig)
    {
        MeshRenderer renderer = MakeBallAt(root, name, skin, BallAt, 1.3f);
        rig.ClockRenderers = new Renderer[] { renderer };
        return renderer.transform;
    }

    private static MeshRenderer MakeBallAt(Transform root, string name, Material skin, Vector2 at, float size)
    {
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = name;
        ball.transform.SetParent(root, false);
        ball.transform.localPosition = at;
        ball.transform.localRotation = Quaternion.Euler(20f, 30f, 0f);
        ball.transform.localScale = Vector3.one * size;
        Object.DestroyImmediate(ball.GetComponent<Collider>());

        MeshRenderer renderer = ball.GetComponent<MeshRenderer>();
        Plain(renderer, skin);
        return renderer;
    }

    // a wireframe block seen a little from the left: side face, front face, hatching, height scale
    private static void MakeWall(Transform root, Art art)
    {
        const float left = 2.04f, mid = 2.65f, right = 3.21f, bottom = -3.3f, topLeft = 3.5f, top = 3.75f;

        GameObject wall = Empty("Wall", root, new Vector3(0f, 0f, 1f));
        DiagramLineArt edges = LineArt(wall.transform, "Edges", Vector3.zero, art.LineCyan, 0.15f, 0.4f);
        edges.Segments = new[]
        {
            Seg(left, bottom, left, topLeft, 0.026f, 0f, 1f), Seg(mid, bottom, mid, top, 0.022f, 0f, 0.95f), Seg(right, bottom, right, top, 0.022f, 0f, 0.9f),
            Seg(left, topLeft, mid, top, 0.022f, 0f, 1f), Seg(mid, top, right, top, 0.022f, 0f, 1f), Seg(left, bottom, right, bottom, 0.022f, 0f, 1f),
        };

        List<DiagramLineArt.Segment> hatch = new List<DiagramLineArt.Segment>();
        const int rows = 30;
        for (int i = 1; i < rows; i++)
        {
            float t = (float)i / rows;
            float a = Mathf.Lerp(bottom, topLeft, t);
            float b = Mathf.Lerp(bottom, top, t);
            float light = i % 5 == 0 ? 0.5f : 0.22f;
            hatch.Add(Seg(left, a, mid, b, 0.013f, 0f, light + 0.1f));
            hatch.Add(Seg(mid, b, right, b, 0.013f, i % 2 == 0 ? 0.05f : 0f, light));
        }
        for (int i = 1; i < 5; i++)
        {
            float t = i / 5f;
            hatch.Add(Seg(Mathf.Lerp(left, mid, t), bottom, Mathf.Lerp(left, mid, t), Mathf.Lerp(topLeft, top, t), 0.013f, 0f, 0.35f));
            if (i % 2 == 1) hatch.Add(Seg(Mathf.Lerp(mid, right, t), bottom, Mathf.Lerp(mid, right, t), top, 0.013f, 0.12f, 0.35f));
        }
        LineArt(wall.transform, "Hatching", Vector3.zero, art.LineCyan, 0.4f, 0.6f).Segments = hatch.ToArray();

        // height scale on the right + small bolts on the front face
        List<DiagramLineArt.Segment> scale = new List<DiagramLineArt.Segment> { Seg(3.45f, bottom, 3.45f, 3.5f, 0.014f, 0.14f, 0.7f) };
        for (int i = 0; i <= 14; i++)
        {
            float y = Mathf.Lerp(bottom, 3.5f, i / 14f);
            float half = i % 7 == 0 ? 0.09f : 0.045f;
            scale.Add(Seg(3.45f - half, y, 3.45f + half, y, 0.016f, 0f, 0.8f));
        }
        DiagramLineArt ruler = LineArt(wall.transform, "Height_Scale", Vector3.zero, art.LineCyan, 0.6f, 0.4f);
        ruler.Segments = scale.ToArray();
        ruler.Crosses = new[]
        {
            Mark(3.07f, 2.9f, 0.16f, true, 0.8f), Mark(3.07f, 1.6f, 0.16f, true, 0.8f), Mark(3.07f, 0.1f, 0.16f, true, 0.8f),
            Mark(3.07f, -0.8f, 0.16f, true, 0.8f), Mark(3.07f, -2.3f, 0.16f, true, 0.8f),
        };
    }

    private static DiagramArc MakeArc(Transform root, string name, Transform from, Transform to, float height, float delay, bool solid, Art art, Material hot)
    {
        GameObject go = Empty(name, root, Vector3.zero);
        LineRenderer lr = SetupLine(go.AddComponent<LineRenderer>(), solid ? 0.036f : 0.022f, solid ? hot : art.LineCyanDash);
        lr.textureMode = LineTextureMode.Tile;
        lr.useWorldSpace = true;

        float size = solid ? 0.22f : 0.15f;
        DiagramLineArt head = LineArt(go.transform, "Head", Vector3.zero, solid ? hot : art.LineCyan, 0f, 0f);
        head.Segments = new[]
        {
            Seg(-size, size * 0.5f, 0.02f, 0f, solid ? 0.055f : 0.032f, 0f, 1f), Seg(-size, -size * 0.5f, 0.02f, 0f, solid ? 0.055f : 0.032f, 0f, 1f),
            Seg(-size * 0.7f, 0f, 0.02f, 0f, solid ? 0.09f : 0.05f, 0f, 1f),
        };

        DiagramArc arc = go.AddComponent<DiagramArc>();
        arc.From = from;
        arc.To = to;
        arc.Height = height;
        arc.Delay = delay;
        arc.DrawTime = solid ? 0.8f : 0.6f;
        arc.HoldTime = solid ? 1.6f : 1.8f;      // all four loops last 2.4 s, so they stay in order
        arc.ArrowHead = head.transform;
        return arc;
    }

    private static void MakeCrosshair(Transform root, Art art, Vector2[] places)
    {
        DiagramLineArt lines = LineArt(root, "Crosshair", new Vector3(places[0].x, places[0].y, -1f), art.LineCyan, 0f, 0f);
        lines.Rings = new[] { Arc(0.2f, 0f, 360f, 0.02f, 0f, 1f), Arc(0.29f, 20f, 50f, 0.02f, 0f, 0.8f), Arc(0.29f, 200f, 50f, 0.02f, 0f, 0.8f) };
        lines.Segments = new[]
        {
            Seg(-0.4f, 0f, -0.1f, 0f, 0.018f, 0f, 1f), Seg(0.1f, 0f, 0.4f, 0f, 0.018f, 0f, 1f),
            Seg(0f, -0.4f, 0f, -0.1f, 0.018f, 0f, 1f), Seg(0f, 0.1f, 0f, 0.4f, 0.018f, 0f, 1f),
        };

        DiagramCrosshair scan = lines.gameObject.AddComponent<DiagramCrosshair>();
        scan.Points = new Transform[places.Length];
        for (int i = 0; i < places.Length; i++)
            scan.Points[i] = Empty("Scan_" + (i + 1), root, new Vector3(places[i].x, places[i].y, -1f)).transform;
    }

    // a few electric sparks leaving the ball. Unscaled time: they live while the game is frozen
    private static void MakeSparks(Transform root, Vector3 at, Art art)
    {
        GameObject go = Empty("FX_BallSparks", root, at);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.useUnscaledTime = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.04f);
        main.maxParticles = 20;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 16f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.62f;
        shape.radiusThickness = 0.1f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2f;
        renderer.velocityScale = 0.08f;
        renderer.sharedMaterial = art.LineGold;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------
    // THE THERMAL BURST BLUEPRINT: the fire ball dashes through a breakable wall
    // ------------------------------------------------------------------
    private static readonly Vector2 BreachAt = new Vector2(2.05f, -0.28f);

    private static void FillFireRig(GameObject root, Art art)
    {
        PowerDiagramRig rig = root.GetComponent<PowerDiagramRig>();
        rig.DiagramCamera = MakeCamera(root.transform);

        DiagramLineArt plan = LineArt(root.transform, "Blueprint_Construction", Vector3.forward * 2f, art.LineCyan, 0.1f, 0.6f);
        plan.Segments = new[]
        {
            Seg(BallAt.x - 2.25f, BallAt.y, 1.3f, BallAt.y, 0.014f, 0.1f, 0.35f),
            Seg(BallAt.x, BallAt.y - 2.25f, BallAt.x, BallAt.y + 2.25f, 0.014f, 0.1f, 0.35f),
            Seg(-0.75f, -3.3f, 3.6f, -3.3f, 0.016f, 0.16f, 0.6f),
            Seg(-2.3f, 3.35f, 1.35f, 3.35f, 0.014f, 0.16f, 0.3f),
            Seg(0.75f, -3.7f, 0.75f, 3.35f, 0.014f, 0.16f, 0.22f),
            Seg(BallAt.x, -3.3f, BallAt.x, BallAt.y - 2.25f, 0.014f, 0f, 0.15f),
        };
        plan.Crosses = new[]
        {
            Mark(-4.1f, 2.97f, 0.24f, true, 0.5f), Mark(0.11f, 2.97f, 0.24f, true, 0.5f), Mark(-1.96f, 1.56f, 0.28f, true, 0.7f),
            Mark(0.5f, -1.9f, 0.26f, true, 0.7f), Mark(-0.1f, -2.57f, 0.24f, true, 0.6f), Mark(-3.91f, -2.57f, 0.24f, true, 0.6f),
            Mark(-3.7f, 1.75f, 0.1f, false, 0.6f), Mark(-1.0f, -2.2f, 0.1f, false, 0.6f), Mark(0.4f, 1.5f, 0.1f, false, 0.5f),
            Mark(3.9f, -1.7f, 0.2f, true, 0.6f), Mark(4.2f, 1.6f, 0.12f, false, 0.5f), Mark(-0.4f, 2.1f, 0.1f, false, 0.4f),
        };

        MakeFlames(root.transform, BallAt, art);
        MakeBall(root.transform, "Ball (fire skin)", art.BallFire, rig);
        MakeRings(root.transform, art, art.LineFire);

        // three dashes, almost straight, through the wall and out of the other side
        Vector2[] from = { new Vector2(-1.0f, -0.52f), new Vector2(-1.0f, -0.94f), new Vector2(-0.98f, -0.72f) };
        Vector2[] to = { new Vector2(4.35f, 0.5f), new Vector2(4.35f, -0.62f), new Vector2(4.5f, -0.06f) };
        string[] ids = { "1", "2", "Main" };
        DiagramArc main = null;
        for (int i = 0; i < from.Length; i++)
        {
            bool solid = i == from.Length - 1;
            Transform start = Empty("From_" + ids[i], root.transform, from[i]).transform;
            Transform end = Empty("Exit_" + ids[i], root.transform, to[i]).transform;
            DiagramArc arc = MakeArc(root.transform, "Dash_" + ids[i], start, end, solid ? 0.06f : 0.04f, 0.7f + i * 0.2f, solid, art, art.LineFire);
            // a dash is fast. Every loop still lasts 2.4 s, so the three stay in order
            arc.DrawTime = solid ? 0.45f : 0.5f;
            arc.HoldTime = 2.4f - arc.DrawTime;
            if (solid) main = arc;
        }

        MakeBreakableWall(root.transform, art, main);

        DiagramLineArt leaders = LineArt(root.transform, "Leader_Lines", Vector3.zero, art.LineCyan, 0.9f, 0.4f);
        leaders.Segments = new[]
        {
            Seg(-3.91f, 2.36f, -1.7f, 2.36f, 0.016f, 0f, 0.6f),
            Seg(0.6f, 0.5f, -0.05f, 0.5f, 0.016f, 0f, 0.8f), Seg(-0.05f, 0.5f, -0.5f, -0.52f, 0.016f, 0f, 0.8f),
            Seg(4.65f, 2.86f, 3.0f, 2.86f, 0.016f, 0f, 0.8f), Seg(3.0f, 2.86f, 2.45f, 2.4f, 0.016f, 0f, 0.8f),
        };
        GameObject[] labels =
        {
            Label(root.transform, art, "Label_Ball", "BALL // IGNITION CORE", new Vector2(-3.83f, 2.53f), 2.2f),
            Label(root.transform, art, "Label_DASH", "DASH", new Vector2(0.06f, 0.66f), 2.2f),
            Label(root.transform, art, "Label_Breach", "WALL // BREACH", new Vector2(3.04f, 3.02f), 1.8f),
            Label(root.transform, art, "Label_BreachSide", "WALL // BREACH", new Vector2(3.3f, -2.95f), 2.2f),
        };
        labels[3].transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        MakeCrosshair(root.transform, art, new[] { BallAt, new Vector2(0.11f, 2.97f), BreachAt, new Vector2(-3.1f, -1.9f) });

        PowerCardBoot boot = root.GetComponent<PowerCardBoot>();
        if (boot == null) boot = root.AddComponent<PowerCardBoot>();
        boot.Steps = new PowerCardBoot.Step[labels.Length];
        for (int i = 0; i < labels.Length; i++)
            boot.Steps[i] = Step(labels[i], 0.9f + i * 0.12f, 0.3f, PowerCardBoot.Style.Type);
    }

    // a column of DashWall blocks (a DashWall is a 1 x 1 x 1 cube with a crack on its face), in wireframe, and its breach
    private static void MakeBreakableWall(Transform root, Art art, DiagramArc breaker)
    {
        const float left = 1.4f, mid = 1.72f, right = 2.68f, bottom = -3.3f, slope = 0.16f;
        const int blocks = 7;
        const float size = 0.96f;

        GameObject wall = Empty("Wall (DashWall blocks)", root, new Vector3(0f, 0f, 1f));
        float top = bottom + blocks * size;

        List<DiagramLineArt.Segment> edges = new List<DiagramLineArt.Segment>
        {
            Seg(left, bottom, left, top - slope, 0.026f, 0f, 1f), Seg(mid, bottom, mid, top, 0.022f, 0f, 1f), Seg(right, bottom, right, top, 0.022f, 0f, 0.95f),
        };
        List<DiagramLineArt.Segment> hatch = new List<DiagramLineArt.Segment>();

        for (int i = 0; i <= blocks; i++)
        {
            float y = bottom + i * size;
            float side = Mathf.Lerp(bottom, top - slope, (float)i / blocks);
            edges.Add(Seg(left, side, mid, y, 0.02f, 0f, 1f));
            edges.Add(Seg(mid, y, right, y, 0.02f, 0f, 1f));
            if (i == blocks) break;

            // each block: an inner square, dashed diagonals, hatching on the side face
            float inset = 0.1f;
            hatch.Add(Seg(mid + inset, y + inset, right - inset, y + inset, 0.013f, 0f, 0.4f));
            hatch.Add(Seg(right - inset, y + inset, right - inset, y + size - inset, 0.013f, 0f, 0.4f));
            hatch.Add(Seg(right - inset, y + size - inset, mid + inset, y + size - inset, 0.013f, 0f, 0.4f));
            hatch.Add(Seg(mid + inset, y + size - inset, mid + inset, y + inset, 0.013f, 0f, 0.4f));
            hatch.Add(Seg(mid + inset, y + inset, right - inset, y + size - inset, 0.013f, 0.06f, 0.28f));
            hatch.Add(Seg(mid + inset, y + size - inset, right - inset, y + inset, 0.013f, 0.06f, 0.28f));
            for (int k = 1; k < 6; k++)
                hatch.Add(Seg(left, side + size * 0.98f * k / 6f, mid, y + size * k / 6f, 0.013f, 0f, 0.3f));
        }
        LineArt(wall.transform, "Edges", Vector3.zero, art.LineCyan, 0.15f, 0.4f).Segments = edges.ToArray();
        LineArt(wall.transform, "Hatching", Vector3.zero, art.LineCyan, 0.4f, 0.6f).Segments = hatch.ToArray();

        List<DiagramLineArt.Segment> scale = new List<DiagramLineArt.Segment> { Seg(2.95f, bottom, 2.95f, top, 0.014f, 0.14f, 0.7f) };
        for (int i = 0; i <= blocks * 2; i++)
        {
            float half = i % 2 == 0 ? 0.09f : 0.045f;
            scale.Add(Seg(2.95f - half, bottom + i * size * 0.5f, 2.95f + half, bottom + i * size * 0.5f, 0.016f, 0f, 0.8f));
        }
        LineArt(wall.transform, "Height_Scale", Vector3.zero, art.LineCyan, 0.6f, 0.4f).Segments = scale.ToArray();

        // the cracks: thin cyan = the weak spot, always there. Fire = the breach. "hole" = the dark opening
        Random.State keep = Random.state;
        Random.InitState(87);
        List<DiagramLineArt.Segment> thin = new List<DiagramLineArt.Segment>();
        List<DiagramLineArt.Segment> hot = new List<DiagramLineArt.Segment>();
        List<DiagramLineArt.Segment> hole = new List<DiagramLineArt.Segment>();
        const int branches = 18;
        Vector2[] rim = new Vector2[branches];
        for (int i = 0; i < branches; i++)
        {
            // one point in, one point out: a torn edge, not a circle
            float angle = i * 360f / branches + Random.Range(-6f, 6f);
            float radius = i % 2 == 0 ? Random.Range(0.46f, 0.7f) : Random.Range(0.36f, 0.5f);
            rim[i] = Squash(Polar(radius, angle));
            hole.Add(Seg(0f, 0f, rim[i].x, rim[i].y, 0.22f, 0f, 1f));
            if (i % 2 != 0) continue;

            // a crack leaves from each outer point, with one short fork
            Vector2 at = rim[i];
            for (int k = 0; k < 3; k++)
            {
                radius += Random.Range(0.1f, 0.24f);
                angle += Random.Range(-14f, 14f);
                Vector2 next = Squash(Polar(radius, angle));
                hot.Add(Seg(at.x, at.y, next.x, next.y, 0.045f - k * 0.012f, 0f, 1f - k * 0.22f));
                thin.Add(Seg(at.x, at.y, next.x, next.y, 0.014f, 0f, 0.5f));
                if (k == 1)
                {
                    Vector2 fork = Squash(Polar(radius + 0.16f, angle + (Random.value < 0.5f ? -22f : 22f)));
                    hot.Add(Seg(at.x, at.y, fork.x, fork.y, 0.022f, 0f, 0.7f));
                }
                at = next;
            }
        }
        for (int i = 0; i < branches; i++)
        {
            Vector2 a = rim[i], b = rim[(i + 1) % branches];
            hot.Add(Seg(a.x, a.y, b.x, b.y, 0.065f, 0f, 1f));
        }
        Random.state = keep;

        GameObject breach = Empty("Breach", root, new Vector3(BreachAt.x, BreachAt.y, 0f));
        LineArt(breach.transform, "Cracks_Weak", new Vector3(0f, 0f, 0.9f), art.LineCyan, 0.8f, 0.3f).Segments = thin.ToArray();
        DiagramLineArt opening = LineArt(breach.transform, "Hole", new Vector3(0f, 0f, 0.6f), art.Hole, 0f, 0f);
        opening.Segments = hole.ToArray();
        DiagramLineArt cracks = LineArt(breach.transform, "Cracks_Fire", new Vector3(0f, 0f, 0.5f), art.LineFire, 0f, 0f);
        cracks.Segments = hot.ToArray();

        ParticleSystem sparks = Particles(breach.transform, "FX_BreachSparks", Vector3.zero, art.LineFire, 140, 0.25f, 0.75f, 1.2f, 4.8f, 0.02f, 0.05f);
        ParticleSystem.VelocityOverLifetimeModule push = sparks.velocityOverLifetime;
        push.enabled = true;
        push.x = new ParticleSystem.MinMaxCurve(0.8f);        // most of it flies out of the far side
        push.y = new ParticleSystem.MinMaxCurve(0f);
        push.z = new ParticleSystem.MinMaxCurve(0f);

        ParticleSystem embers = Particles(breach.transform, "FX_BreachEmbers", Vector3.zero, art.LineFire, 70, 0.8f, 1.7f, 0.15f, 0.9f, 0.02f, 0.045f);
        ParticleSystem.VelocityOverLifetimeModule rise = embers.velocityOverLifetime;
        rise.enabled = true;
        rise.x = new ParticleSystem.MinMaxCurve(0.1f);
        rise.y = new ParticleSystem.MinMaxCurve(0.35f);
        rise.z = new ParticleSystem.MinMaxCurve(0f);

        DiagramBurst burst = breach.AddComponent<DiagramBurst>();
        burst.Arc = breaker;
        burst.HitAt = 0.46f;
        burst.Cracks = cracks.GetComponent<Renderer>();
        burst.Hole = opening.GetComponent<Renderer>();
        burst.Sprays = new[]
        {
            new DiagramBurst.Spray { Particles = sparks, Count = 64 },
            new DiagramBurst.Spray { Particles = embers, Count = 24 },
        };
    }

    // keeps the cracks on the wall: they spread more up and down than sideways
    private static Vector2 Squash(Vector2 p)
    {
        return new Vector2(Mathf.Clamp(p.x * 0.75f, -0.62f, 0.6f), p.y);
    }

    // the fire the ball leaves behind while it charges
    private static void MakeFlames(Transform root, Vector2 at, Art art)
    {
        ParticleSystem ps = Particles(root, "FX_BallFlames", new Vector3(at.x, at.y, 0.6f), art.LineFire, 70, 0.45f, 0.95f, 0f, 0.3f, 0.025f, 0.06f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 48f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.radius = 0.62f;
        shape.radiusThickness = 0.4f;

        ParticleSystem.VelocityOverLifetimeModule wind = ps.velocityOverLifetime;
        wind.enabled = true;
        wind.x = new ParticleSystem.MinMaxCurve(-2.2f, -0.9f);
        wind.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.45f);
        wind.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 1.5f;
        noise.frequency = 1.1f;
        noise.scrollSpeed = 1.5f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        // each particle drags a thin curling thread of fire
        ParticleSystem.TrailModule trails = ps.trails;
        trails.enabled = true;
        trails.ratio = 1f;
        trails.lifetime = 0.45f;
        trails.minVertexDistance = 0.06f;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.8f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        trails.inheritParticleColor = true;
        ps.GetComponent<ParticleSystemRenderer>().trailMaterial = art.LineFire;
    }

    // one small particle system on unscaled time. It emits nothing by itself: give it a rate, or call Emit
    private static ParticleSystem Particles(Transform parent, string name, Vector3 at, Material material, int max,
        float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax)
    {
        GameObject go = Empty(name, parent, at);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.useUnscaledTime = true;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;

        // yellow-white when born, red when it dies
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.8f, 0.7f), 0.5f), new GradientColorKey(new Color(1f, 0.5f, 0.3f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.6f;
        renderer.velocityScale = 0.07f;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    // ------------------------------------------------------------------
    // EARTH, AIR, WATER: one menu for the three cards
    // ------------------------------------------------------------------
    private const string EarthRigPath = Root + "/Rig_SeismicDrop.prefab";
    private const string AirRigPath = Root + "/Rig_VortexLift.prefab";
    private const string WaterRigPath = Root + "/Rig_OsmoticShift.prefab";
    private const string EarthDataPath = DataFolder + "/PowerCard_SeismicDrop.asset";
    private const string AirDataPath = DataFolder + "/PowerCard_VortexLift.asset";
    private const string WaterDataPath = DataFolder + "/PowerCard_OsmoticShift.asset";

    private struct ElementArt
    {
        public Material BallEarth, BallAir, BallWater;
        public Material TitleEarth, TitleAir, TitleWater;
        public Material LineEarth, LineAir, LineWater;
    }

    [MenuItem("GameObject/Elemento/UI/Power Card (Earth, Air, Water)", false, 43)]
    private static void BuildElements()
    {
        PowerCardData fire = AssetDatabase.LoadAssetAtPath<PowerCardData>(FireDataPath);
        if (!File.Exists(CardPath) || fire == null)
        {
            EditorUtility.DisplayDialog("Power Card", "The Power Card and its Thermal Burst card must exist first (GameObject > Elemento > UI).", "OK");
            return;
        }

        StringBuilder what = new StringBuilder();
        what.AppendLine(RigLine(EarthRigPath));
        what.AppendLine(RigLine(AirRigPath));
        what.AppendLine(RigLine(WaterRigPath));
        what.AppendLine(Line(File.Exists(EarthDataPath), "PowerCard_SeismicDrop data"));
        what.AppendLine(Line(File.Exists(AirDataPath), "PowerCard_VortexLift data"));
        what.AppendLine(Line(File.Exists(WaterDataPath), "PowerCard_OsmoticShift data"));
        what.AppendLine(Line(HasExpansionRow(fire), "PowerCard_ThermalBurst data: row THERMAL EXPANSION / LOADED"));
        what.AppendLine("  + if missing: M_PC_Ball, M_PC_Title, M_PC_Line for _Earth, _Air, _Water");
        what.AppendLine("  CHANGED: PowerCard.prefab: the 3 cards added to Cards, long row labels shrink to fit");
        what.AppendLine();
        what.AppendLine("No file is deleted. No scene is touched.");

        if (!EditorUtility.DisplayDialog("Build the Earth, Air and Water cards?", what.ToString(), "Build", "Cancel")) return;

        Art art = MakeArt();
        ElementArt skins = MakeElementArt(art);

        PowerDiagramRig earthRig = SaveRig(EarthRigPath, root => FillEarthRig(root, art, skins));
        PowerDiagramRig airRig = SaveRig(AirRigPath, root => FillAirRig(root, art, skins));
        PowerDiagramRig waterRig = SaveRig(WaterRigPath, root => FillWaterRig(root, art, skins));

        PowerCardData earth = MakeData(EarthDataPath, d => FillEarthData(d, skins, earthRig));
        PowerCardData air = MakeData(AirDataPath, d => FillAirData(d, skins, airRig));
        PowerCardData water = MakeData(WaterDataPath, d => FillWaterData(d, skins, waterRig));

        if (!HasExpansionRow(fire))
        {
            List<PowerCardData.StatusLine> lines = new List<PowerCardData.StatusLine>(fire.StatusLines) { Status("THERMAL EXPANSION", "LOADED", false) };
            fire.StatusLines = lines.ToArray();
            EditorUtility.SetDirty(fire);
        }

        GameObject cardRoot = PrefabUtility.LoadPrefabContents(CardPath);
        PowerCard card = cardRoot.GetComponent<PowerCard>();
        List<PowerCardData> cards = new List<PowerCardData>(card.Cards);
        foreach (PowerCardData data in new[] { earth, air, water })
            if (!cards.Contains(data)) cards.Add(data);
        card.Cards = cards.ToArray();
        FitRowLabel(card.RowTemplate);
        PrefabUtility.SaveAsPrefabAsset(cardRoot, CardPath);
        PrefabUtility.UnloadPrefabContents(cardRoot);

        AssetDatabase.SaveAssets();
        Debug.Log("Power Card: Earth, Air and Water ready.");
    }

    private static string RigLine(string path)
    {
        string name = Path.GetFileName(path);
        return File.Exists(path) ? "  CHANGED: " + name + " is redrawn (hand-made changes inside it are replaced)" : "  + " + name;
    }

    private static bool HasExpansionRow(PowerCardData fire)
    {
        return System.Array.Exists(fire.StatusLines, line => line.Label == "THERMAL EXPANSION");
    }

    // a long label shrinks a little instead of touching its pill
    private static void FitRowLabel(PowerCardRow row)
    {
        if (row.Label.enableAutoSizing) return;   // already done: your own min and max are kept

        row.Label.fontSizeMax = row.Label.fontSize;
        row.Label.fontSizeMin = 24f;
        row.Label.enableAutoSizing = true;
    }

    // the prefab stays the same file when it is redrawn, so the data keeps its link
    private static PowerDiagramRig SaveRig(string path, System.Action<GameObject> fill)
    {
        bool exists = File.Exists(path);
        GameObject rig = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Path.GetFileNameWithoutExtension(path));
        if (exists) ClearChildren(rig.transform);
        else rig.AddComponent<PowerDiagramRig>();

        fill(rig);
        PrefabUtility.SaveAsPrefabAsset(rig, path);

        if (exists) PrefabUtility.UnloadPrefabContents(rig);
        else Object.DestroyImmediate(rig);
        return AssetDatabase.LoadAssetAtPath<PowerDiagramRig>(path);
    }

    private static PowerCardData MakeData(string path, System.Action<PowerCardData> fill)
    {
        PowerCardData data = AssetDatabase.LoadAssetAtPath<PowerCardData>(path);
        if (data != null) return data;

        data = ScriptableObject.CreateInstance<PowerCardData>();
        fill(data);
        AssetDatabase.CreateAsset(data, path);
        return data;
    }

    private static ElementArt MakeElementArt(Art art)
    {
        ElementArt e = new ElementArt();

        Shader line = Shader.Find("Sprites/Default");
        e.LineEarth = MakeMaterial(ArtFolder, "M_PC_LineEarth", line, m => m.color = new Color(0.3f, 1.1f, 0.35f, 1f));
        e.LineAir = MakeMaterial(ArtFolder, "M_PC_LineAir", line, m => m.color = new Color(0.95f, 1.1f, 1.2f, 1f));
        e.LineWater = MakeMaterial(ArtFolder, "M_PC_LineWater", line, m => m.color = new Color(0.4f, 0.85f, 1.3f, 1f));

        // the game's Earth ball is brown: on the card it is dark rock with green energy in its cracks (the reference)
        e.BallEarth = MakeSkin("M_PC_Ball_Earth", "Elemento/Ball/Earth Diagram", "M_Ball_Earth", m =>
        {
            m.SetColor("_TintColor", new Color(0.05f, 0.3f, 0.08f, 1f));
            m.SetColor("_RimColor", new Color(0.35f, 1.7f, 0.45f, 1f));
            m.SetColor("_CrackGlow", new Color(0.45f, 2.2f, 0.55f, 1f));
            m.SetColor("_RockLight", new Color(0.42f, 0.5f, 0.42f, 1f));
            m.SetColor("_RockDark", new Color(0.07f, 0.12f, 0.08f, 1f));
            m.SetFloat("_CoreRadius", 0.86f);
        });
        e.BallAir = MakeSkin("M_PC_Ball_Air", "Elemento/Ball/Air Diagram", "M_Ball_Air", null);
        e.BallWater = MakeSkin("M_PC_Ball_Water", "Elemento/Ball/Water Diagram", "M_Ball_Water", null);

        e.TitleEarth = Title("M_PC_Title_Earth", art, new Color(0.9f, 1f, 0.88f, 1f), new Color(0.25f, 1f, 0.3f, 0.75f));
        e.TitleAir = Title("M_PC_Title_Air", art, Color.white, new Color(0.75f, 0.92f, 1f, 0.6f));
        e.TitleWater = Title("M_PC_Title_Water", art, new Color(0.88f, 0.96f, 1f, 1f), new Color(0.18f, 0.55f, 1f, 0.8f));
        return e;
    }

    // starts with the values of the real ball, then "change" adapts them to the diagram
    private static Material MakeSkin(string name, string shader, string gameBall, System.Action<Material> change)
    {
        return MakeMaterial(ArtFolder, name, Shader.Find(shader), m =>
        {
            Material skin = AssetDatabase.LoadAssetAtPath<Material>(BallMaterials + "/" + gameBall + ".mat");
            if (skin != null) CopyShared(skin, m);
            if (change != null) change(m);
        });
    }

    // CopyPropertiesFromMaterial also empties what only the new shader has (_CrackPower, _CoreGlow, _VaporColor...):
    // this one only writes what both shaders know, the rest keeps the shader's default
    private static void CopyShared(Material from, Material to)
    {
        Shader shader = from.shader;
        for (int i = 0; i < shader.GetPropertyCount(); i++)
        {
            string name = shader.GetPropertyName(i);
            if (!to.HasProperty(name)) continue;

            switch (shader.GetPropertyType(i))
            {
                case UnityEngine.Rendering.ShaderPropertyType.Color: to.SetColor(name, from.GetColor(name)); break;
                case UnityEngine.Rendering.ShaderPropertyType.Vector: to.SetVector(name, from.GetVector(name)); break;
                case UnityEngine.Rendering.ShaderPropertyType.Float:
                case UnityEngine.Rendering.ShaderPropertyType.Range: to.SetFloat(name, from.GetFloat(name)); break;
            }
        }
    }

    private static Material Title(string name, Art art, Color face, Color glow)
    {
        return GlowMaterial(name, art.TitleFont, m =>
        {
            m.CopyPropertiesFromMaterial(art.Title);   // same bevel as the base title
            m.SetColor("_FaceColor", face);
            m.SetColor("_GlowColor", glow);
        });
    }

    // ---- texts (approved, Dec 24) ----
    private static PowerCardData.StatusLine Status(string label, string badge, bool warning)
    {
        return new PowerCardData.StatusLine { Label = label, Badge = badge, Warning = warning };
    }

    private static PowerCardData.HintPart Hint(PowerCardData.HintKey key, string word)
    {
        return new PowerCardData.HintPart { Key = key, Word = word };   // the key's text is read from the Input Action
    }

    private static void FillEarthData(PowerCardData data, ElementArt skins, PowerDiagramRig rig)
    {
        data.Element = PowerUpType.Earth;
        data.Title = "SEISMIC DROP";
        data.FileCode = "FILE: PW-03 / UNSTABLE";
        data.TitleMaterial = skins.TitleEarth;
        data.DiagramRig = rig;
        data.StatusTitle = "FLOOR // BREACH";
        data.ChargeLabel = "GRAVIMETRIC CHARGE";
        data.StatusLines = new[] { Status("DENSITY COLLAPSE", "UNSTABLE", true), Status("IMPACT SLAM", "ARMED", false) };
        data.Note = "Shatters weakened floors from above.";
        data.Hint = new[] { Hint(PowerCardData.HintKey.None, "PRESS"), Hint(PowerCardData.HintKey.GroundPound, "POUND TO BREAK") };
        data.Accent = new Color32(0x5C, 0xFF, 0x6A, 255);
        data.BarEndColour = new Color32(0xC8, 0xFF, 0x7A, 255);
        data.WarningColour = Gold;
    }

    private static void FillAirData(PowerCardData data, ElementArt skins, PowerDiagramRig rig)
    {
        data.Element = PowerUpType.Air;
        data.Title = "VORTEX LIFT";
        data.FileCode = "FILE: PW-04 / UNSTABLE";
        data.TitleMaterial = skins.TitleAir;
        data.DiagramRig = rig;
        data.StatusTitle = "DATA // STATUS";
        data.ChargeLabel = "BUOYANCY CHARGE";
        data.StatusLines = new[] { Status("LAMINAR FLOW", "UNSTABLE", true), Status("BERNOULLI EFFECT", "DEPLOYED", false) };
        data.Note = "Holds lift in open air currents.";
        data.Hint = new[]
        {
            Hint(PowerCardData.HintKey.Jump, "DOUBLE JUMP"), Hint(PowerCardData.HintKey.None, "+"), Hint(PowerCardData.HintKey.Glide, "HOLD TO GLIDE"),
        };
        data.Accent = new Color32(0xE6, 0xF6, 0xFF, 255);
        data.BarEndColour = new Color32(0x9F, 0xE3, 0xFF, 255);
        data.WarningColour = Gold;
    }

    private static void FillWaterData(PowerCardData data, ElementArt skins, PowerDiagramRig rig)
    {
        data.Element = PowerUpType.Water;
        data.Title = "OSMOTIC SHIFT";
        data.FileCode = "FILE: PW-05 / UNSTABLE";
        data.TitleMaterial = skins.TitleWater;
        data.DiagramRig = rig;
        data.StatusTitle = "CEILING // VAPOR";
        data.ChargeLabel = "HYDRO CHARGE";
        data.StatusLines = new[] { Status("VAPOR CONDENSATION", "UNSTABLE", true), Status("PHASE INVERSION", "ACTIVATED", false) };
        data.Note = "Turns the world upside down.";
        data.Hint = new[] { Hint(PowerCardData.HintKey.None, "PRESS"), Hint(PowerCardData.HintKey.GravityFlip, "FLIP GRAVITY") };
        data.Accent = new Color32(0x3F, 0xA9, 0xFF, 255);
        data.BarEndColour = new Color32(0x8F, 0xE3, 0xFF, 255);
        data.WarningColour = Gold;
    }

    // ---- parts shared by the three rigs ----
    private static void MakeGuides(Transform root, Art art, Vector2 ball, float reach, DiagramLineArt.Segment[] more, DiagramLineArt.Cross[] marks)
    {
        DiagramLineArt plan = LineArt(root, "Blueprint_Construction", Vector3.forward * 2f, art.LineCyan, 0.1f, 0.6f);
        List<DiagramLineArt.Segment> lines = new List<DiagramLineArt.Segment>
        {
            Seg(ball.x - reach, ball.y, ball.x + reach + 0.6f, ball.y, 0.014f, 0.1f, 0.35f),
            Seg(ball.x, ball.y - reach, ball.x, ball.y + reach, 0.014f, 0.1f, 0.35f),
        };
        lines.AddRange(more);
        plan.Segments = lines.ToArray();
        plan.Crosses = marks;
    }

    private static DiagramArc MakePath(Transform root, string name, Vector2 from, Vector2 to, float height, float skew,
        float delay, float drawTime, float loop, bool solid, Art art, Material hot)
    {
        Transform start = Empty("From_" + name, root, from).transform;
        Transform end = Empty("To_" + name, root, to).transform;
        DiagramArc arc = MakeArc(root, "Arc_" + name, start, end, height, delay, solid, art, hot);
        arc.Skew = skew;
        arc.DrawTime = drawTime;
        arc.LoopTime = loop;
        if (!solid) arc.GetComponent<LineRenderer>().textureScale = new Vector2(1.8f, 1f);   // short dashes on these long curves
        return arc;
    }

    // the arrow head is replaced by something that travels with the tip
    private static void Ride(DiagramArc arc, Transform rider)
    {
        if (arc.ArrowHead != null) Object.DestroyImmediate(arc.ArrowHead.gameObject);
        arc.ArrowHead = null;
        arc.Rider = rider;
        rider.position = arc.To.position;
    }

    private static void TypeLabels(GameObject root, GameObject[] labels)
    {
        PowerCardBoot boot = root.GetComponent<PowerCardBoot>();
        if (boot == null) boot = root.AddComponent<PowerCardBoot>();
        boot.Steps = new PowerCardBoot.Step[labels.Length];
        for (int i = 0; i < labels.Length; i++)
            boot.Steps[i] = Step(labels[i], 0.9f + i * 0.12f, 0.3f, PowerCardBoot.Style.Type);
    }

    // bright when born, transparent when it dies, always the colour of its material
    private static void PlainFade(ParticleSystem ps)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.color = gradient;
    }

    private static void Push(ParticleSystem ps, Vector2 x, Vector2 y)
    {
        ParticleSystem.VelocityOverLifetimeModule push = ps.velocityOverLifetime;
        push.enabled = true;
        push.x = new ParticleSystem.MinMaxCurve(x.x, x.y);
        push.y = new ParticleSystem.MinMaxCurve(y.x, y.y);
        push.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }

    // each particle drags a thin curling thread behind it
    private static void Threads(ParticleSystem ps, float rate, float noiseStrength, float trailLife, Material material)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = noiseStrength;
        noise.frequency = 0.9f;
        noise.scrollSpeed = 0.8f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        ParticleSystem.TrailModule trails = ps.trails;
        trails.enabled = true;
        trails.ratio = 1f;
        trails.lifetime = trailLife;
        trails.minVertexDistance = 0.06f;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.7f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        trails.inheritParticleColor = true;
        ps.GetComponent<ParticleSystemRenderer>().trailMaterial = material;
    }

    // ------------------------------------------------------------------
    // THE SEISMIC DROP BLUEPRINT: the earth ball rises, then slams through a floor slab
    // ------------------------------------------------------------------
    private static void FillEarthRig(GameObject root, Art art, ElementArt skins)
    {
        Transform t = root.transform;
        PowerDiagramRig rig = root.GetComponent<PowerDiagramRig>();
        rig.DiagramCamera = MakeCamera(t);

        Vector2 ball = new Vector2(-2.05f, 0.75f);
        Vector2 hit = new Vector2(2.35f, -1.85f);

        MakeGuides(t, art, ball, 1.9f, new[]
        {
            Seg(hit.x, -3.75f, hit.x, 2.9f, 0.014f, 0.16f, 0.3f), Seg(-0.6f, 3.2f, 4.4f, 3.2f, 0.014f, 0.16f, 0.25f),
            Seg(-1.7f, -3.55f, 0.7f, -3.55f, 0.014f, 0.16f, 0.3f),
        }, new[]
        {
            Mark(0.1f, 3.2f, 0.24f, true, 0.5f), Mark(4.2f, 3.2f, 0.24f, true, 0.5f), Mark(-4.1f, -0.9f, 0.24f, true, 0.5f), Mark(-0.2f, -0.9f, 0.24f, true, 0.6f),
            Mark(0.7f, -0.5f, 0.12f, false, 0.6f), Mark(3.9f, 1.9f, 0.12f, false, 0.5f), Mark(-0.4f, -3.0f, 0.1f, false, 0.5f),
        });

        MeshRenderer big = MakeBallAt(t, "Ball (earth skin)", skins.BallEarth, ball, 1.12f);
        MakeRings(Rings(t, ball, 0.85f), art, skins.LineEarth, Vector3.zero);

        const float loop = 3.4f;
        MakePath(t, "1", new Vector2(-1.45f, 1.45f), new Vector2(1.95f, -1.75f), 2.25f, 0.62f, 0.7f, 0.6f, loop, false, art, skins.LineEarth);
        MakePath(t, "2", new Vector2(-1.35f, 1.32f), new Vector2(2.12f, -1.75f), 2.1f, 0.68f, 0.85f, 0.6f, loop, false, art, skins.LineEarth);
        DiagramArc main = MakePath(t, "Main", new Vector2(-1.22f, 1.15f), hit, 2f, 0.75f, 1.1f, 0.85f, loop, true, art, skins.LineEarth);
        main.Accelerate = 0.8f;

        MeshRenderer small = MakeBallAt(t, "Ball_Falling", skins.BallEarth, hit, 0.46f);
        Ride(main, small.transform);
        rig.ClockRenderers = new Renderer[] { big, small };

        MakeFloor(t, art, skins, main, hit);

        DiagramLineArt leaders = LineArt(t, "Leader_Lines", Vector3.zero, art.LineCyan, 0.9f, 0.4f);
        leaders.Segments = new[]
        {
            Seg(-3.95f, 2.72f, -1.25f, 2.72f, 0.016f, 0f, 0.6f), Seg(-2.3f, 2.72f, -2.05f, 1.35f, 0.016f, 0f, 0.6f),
            Seg(2.95f, 0.75f, 3.75f, 0.75f, 0.016f, 0f, 0.8f), Seg(2.95f, 0.75f, 2.35f, 0.25f, 0.016f, 0f, 0.8f),
            Seg(2.95f, -0.75f, 4.6f, -0.75f, 0.016f, 0f, 0.8f), Seg(4.1f, -0.75f, 3.75f, -1.7f, 0.016f, 0f, 0.8f),
        };
        TypeLabels(root, new[]
        {
            Label(t, art, "Label_Ball", "BALL // BEDROCK CORE", new Vector2(-3.9f, 2.89f), 2.2f),
            Label(t, art, "Label_POUND", "POUND", new Vector2(3f, 0.92f), 2.2f),
            Label(t, art, "Label_Breach", "FLOOR // BREACH", new Vector2(2.98f, -0.6f), 1.8f),
        });
        MakeCrosshair(t, art, new[] { ball, new Vector2(0.4f, -0.4f), hit, new Vector2(1.0f, 2.6f) });
    }

    // two slabs side by side. The right one is made of two halves that swing open under the hit
    private static void MakeFloor(Transform root, Art art, ElementArt skins, DiagramArc breaker, Vector2 hit)
    {
        const float top = -1.95f, bottom = -2.6f;
        GameObject floor = Empty("Floor (blueprint slabs)", root, new Vector3(0f, 0f, 1f));

        MakeSlab(floor.transform, "Slab_Left", art, new Vector2(-3.95f, top), 4f, bottom - top, 14, 0, 0.15f);
        Transform left = MakeSlab(floor.transform, "Slab_Right_A", art, new Vector2(0.5f, top), hit.x - 0.5f, bottom - top, 6, 1, 0.25f);
        Transform right = MakeSlab(floor.transform, "Slab_Right_B", art, new Vector2(4.2f, top), hit.x - 4.2f, bottom - top, 6, 1, 0.25f);

        // the breach: cracks that run through the slab and under it, a torn dark opening, arcs that spread below
        Random.State keep = Random.state;
        Random.InitState(87);
        List<DiagramLineArt.Segment> thin = new List<DiagramLineArt.Segment>();
        List<DiagramLineArt.Segment> hot = new List<DiagramLineArt.Segment>();
        List<DiagramLineArt.Segment> hole = new List<DiagramLineArt.Segment>();
        const int branches = 15;
        for (int i = 0; i < branches; i++)
        {
            float angle = Mathf.Lerp(188f, 352f, i / (branches - 1f)) + Random.Range(-4f, 4f);
            float down = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
            float radius = 0.12f;
            Vector2 at = Polar(radius, angle);
            hole.Add(Seg(0f, 0.08f, at.x * 2.4f, -0.72f * down, 0.16f, 0f, 1f));

            for (int k = 0; k < 4; k++)
            {
                radius += Random.Range(0.2f, 0.42f);
                angle += Random.Range(-11f, 11f);
                Vector2 next = Polar(radius, angle);
                hot.Add(Seg(at.x, at.y, next.x, next.y, 0.038f - k * 0.008f, 0f, 1f - k * 0.2f));
                if (k < 2) thin.Add(Seg(at.x, at.y, next.x, next.y, 0.014f, 0f, 0.45f));
                if (k == 1 && i % 2 == 0)
                {
                    Vector2 fork = Polar(radius + 0.28f, angle + (Random.value < 0.5f ? -24f : 24f));
                    hot.Add(Seg(next.x, next.y, fork.x, fork.y, 0.02f, 0f, 0.7f));
                }
                at = next;
            }
        }
        Random.state = keep;

        GameObject breach = Empty("Breach", root, new Vector3(hit.x, hit.y, 0f));
        LineArt(breach.transform, "Cracks_Weak", new Vector3(0f, 0f, 0.9f), art.LineCyan, 0.8f, 0.3f).Segments = thin.ToArray();
        DiagramLineArt opening = LineArt(breach.transform, "Hole", new Vector3(0f, 0f, 0.6f), art.Hole, 0f, 0f);
        opening.Segments = hole.ToArray();
        DiagramLineArt cracks = LineArt(breach.transform, "Cracks_Earth", new Vector3(0f, 0f, 0.5f), skins.LineEarth, 0f, 0f);
        cracks.Segments = hot.ToArray();

        float[] radii = { 0.65f, 0.95f, 1.25f, 1.55f };
        Renderer[] waves = new Renderer[radii.Length];
        for (int i = 0; i < radii.Length; i++)
        {
            DiagramLineArt wave = LineArt(breach.transform, "Shockwave_" + (i + 1), new Vector3(0f, -0.35f, 0.4f), skins.LineEarth, 0f, 0f);
            wave.Rings = new[] { Arc(radii[i], 200f, 140f, 0.045f - i * 0.007f, 0f, 1f - i * 0.18f) };
            waves[i] = wave.GetComponent<Renderer>();
        }

        // debris: square bits thrown up that fall back, and a short flash of sparks along the floor
        ParticleSystem debris = Particles(breach.transform, "FX_FloorDebris", new Vector3(0f, 0.1f, -0.2f), skins.LineEarth, 90, 0.5f, 1.1f, 0.1f, 0.6f, 0.03f, 0.1f);
        debris.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        PlainFade(debris);
        Push(debris, new Vector2(-1.5f, 1.5f), new Vector2(1f, 3.4f));
        ParticleSystem.ForceOverLifetimeModule fall = debris.forceOverLifetime;
        fall.enabled = true;
        fall.y = new ParticleSystem.MinMaxCurve(-5f);

        ParticleSystem sparks = Particles(breach.transform, "FX_FloorSparks", new Vector3(0f, 0.05f, -0.2f), skins.LineEarth, 90, 0.2f, 0.5f, 0.3f, 1.2f, 0.02f, 0.045f);
        PlainFade(sparks);
        Push(sparks, new Vector2(-3.2f, 3.2f), new Vector2(0.1f, 1.6f));

        DiagramBurst burst = breach.AddComponent<DiagramBurst>();
        burst.Arc = breaker;
        burst.HitAt = 0.97f;
        burst.Cracks = cracks.GetComponent<Renderer>();
        burst.Hole = opening.GetComponent<Renderer>();
        burst.FlashColour = new Color(1.6f, 4f, 1.8f);
        burst.GlowColour = new Color(0.3f, 1.1f, 0.35f);
        burst.Waves = waves;
        burst.WaveColour = new Color(0.3f, 1.1f, 0.35f);
        burst.Pieces = new[]
        {
            new DiagramBurst.Piece { Part = left, Move = new Vector3(-0.08f, -0.02f, 0f), Turn = -6f },
            new DiagramBurst.Piece { Part = right, Move = new Vector3(0.08f, -0.02f, 0f), Turn = 6f },
        };
        burst.Sprays = new[]
        {
            new DiagramBurst.Spray { Particles = debris, Count = 42 },
            new DiagramBurst.Spray { Particles = sparks, Count = 40 },
        };
    }

    // a wireframe slab seen a little from above (or from below: "side" = the depth goes down).
    // The origin is one end of its top edge; a negative width draws it to the left (so it turns around its right end).
    // jagged: 0 = clean ends, 1 = the far end is torn
    private static Transform MakeSlab(Transform parent, string name, Art art, Vector2 origin, float width, float height, int columns, int jagged,
        float delay, float depthX = 0.38f, float depthY = 0.24f)
    {
        GameObject slab = Empty(name, parent, origin);
        bool flipped = width < 0f;
        float a = 0f, b = width;

        // the torn end: the same zigzag on both halves, so they fit together when closed
        float[] tear = jagged > 0 ? new[] { 0f, 0.09f, -0.07f, 0.06f, -0.03f } : new[] { 0f, 0f, 0f, 0f, 0f };
        float edge = 0f, back = depthY;   // the back edge is always the one that is hidden behind the front face

        List<DiagramLineArt.Segment> edges = new List<DiagramLineArt.Segment>
        {
            Seg(a, edge, b, edge, 0.024f, 0f, 1f), Seg(a, height, b, height, 0.024f, 0f, 1f), Seg(a, edge, a, height, 0.024f, 0f, 1f),
            Seg(a + depthX, back, b + depthX, back, 0.02f, 0f, 0.9f), Seg(a, edge, a + depthX, back, 0.02f, 0f, 0.9f), Seg(b, edge, b + depthX, back, 0.02f, 0f, 0.9f),
        };
        for (int i = 0; i < tear.Length - 1; i++)
            edges.Add(Seg(b + tear[i], height * i / (tear.Length - 1f), b + tear[i + 1] * (i == tear.Length - 2 ? 0f : 1f), height * (i + 1f) / (tear.Length - 1f), 0.024f, 0f, 1f));

        // the face on the right side is only seen on the end that has nothing beside it
        float end = flipped ? a : b;
        if (jagged == 0 || flipped)
        {
            edges.Add(Seg(end + depthX, back, end + depthX, height + back, 0.02f, 0f, 0.9f));
            edges.Add(Seg(end, height, end + depthX, height + back, 0.02f, 0f, 0.9f));
        }
        LineArt(slab.transform, "Edges", Vector3.zero, art.LineCyan, delay, 0.4f).Segments = edges.ToArray();

        List<DiagramLineArt.Segment> hatch = new List<DiagramLineArt.Segment> { Seg(a, height * 0.5f, b, height * 0.5f, 0.013f, 0f, 0.4f) };
        for (int i = 1; i < columns; i++)
        {
            float x = Mathf.Lerp(a, b, (float)i / columns);
            hatch.Add(Seg(x, edge, x, height, 0.013f, 0f, 0.35f));
            hatch.Add(Seg(x, edge, x + depthX, back, 0.013f, 0f, 0.3f));
        }
        LineArt(slab.transform, "Hatching", Vector3.zero, art.LineCyan, delay + 0.25f, 0.6f).Segments = hatch.ToArray();
        return slab.transform;
    }

    // ------------------------------------------------------------------
    // THE VORTEX LIFT BLUEPRINT: jump, double jump, then a long glide under a wing
    // ------------------------------------------------------------------
    private static void FillAirRig(GameObject root, Art art, ElementArt skins)
    {
        Transform t = root.transform;
        PowerDiagramRig rig = root.GetComponent<PowerDiagramRig>();
        rig.DiagramCamera = MakeCamera(t);

        Vector2 ball = new Vector2(-2.75f, -1.3f);
        Vector2 ghost = new Vector2(-0.7f, 0.05f);
        Vector2 peak = new Vector2(0.75f, 1.9f);
        Vector2 landing = new Vector2(3.15f, -0.6f);

        MakeGuides(t, art, ball, 1.65f, new[]
        {
            Seg(-1.9f, -3.3f, 4.5f, -3.3f, 0.016f, 0.16f, 0.6f), Seg(ghost.x, -3.3f, ghost.x, -0.35f, 0.014f, 0.16f, 0.3f),
            Seg(landing.x, -3.3f, landing.x, -1f, 0.014f, 0.16f, 0.3f),
        }, new[]
        {
            Mark(4.3f, 3.2f, 0.24f, true, 0.5f), Mark(ghost.x, -3.3f, 0.24f, true, 0.6f), Mark(landing.x, -3.3f, 0.24f, true, 0.6f),
            Mark(-4.0f, 2.3f, 0.24f, true, 0.5f), Mark(0.9f, -2.2f, 0.12f, false, 0.6f), Mark(4.3f, -2.3f, 0.12f, false, 0.5f), Mark(-0.9f, -1.9f, 0.1f, false, 0.5f),
        });

        MeshRenderer big = MakeBallAt(t, "Ball (air skin)", skins.BallAir, ball, 1f);
        MakeRings(Rings(t, ball, 0.75f), art, skins.LineAir, Vector3.zero);

        // the three moves share one loop: jump, double jump, glide, a short hold, again
        const float loop = 5.6f;
        DiagramArc jump = MakePath(t, "Jump", new Vector2(-2.3f, -0.75f), ghost, 0.85f, 0.1f, 0.7f, 0.6f, loop, false, art, skins.LineAir);
        MeshRenderer ghostBall = MakeBallAt(t, "Ball_Ghost", skins.BallAir, ghost, 0.42f);
        Ride(jump, ghostBall.transform);

        MakePath(t, "DoubleJump", ghost + new Vector2(0.02f, 0.24f), peak, 0.68f, -0.72f, 1.45f, 0.6f, loop, true, art, skins.LineAir);

        DiagramArc glide = MakePath(t, "Glide", peak + new Vector2(0.12f, -0.04f), landing, 0.12f, 0.1f, 2.15f, 2f, loop, false, art, skins.LineAir);
        glide.Wave = -0.3f;                                                              // dips, floats, then sinks to the end
        glide.GetComponent<LineRenderer>().textureScale = new Vector2(4.5f, 1f);         // almost dots
        for (int i = 0; i < 2; i++)
        {
            Vector2 aside = new Vector2(-0.05f, i == 0 ? 0.13f : -0.13f);
            DiagramArc wind = MakePath(t, "Wind_" + (i + 1), glide.From.localPosition + (Vector3)aside, landing + aside * 0.7f, 0.12f, 0.1f, 2.3f + i * 0.12f, 2f, loop, true, art, skins.LineAir);
            wind.Wave = i == 0 ? -0.24f : -0.36f;
            wind.GetComponent<LineRenderer>().widthMultiplier = 0.012f;
            Object.DestroyImmediate(wind.ArrowHead.gameObject);
            wind.ArrowHead = null;
        }

        GameObject glider = Empty("Glider", t, landing);
        MeshRenderer flying = MakeBallAt(glider.transform, "Ball_Gliding", skins.BallAir, Vector2.zero, 0.52f);
        MakeWing(glider.transform, art);

        ParticleSystem wisps = Particles(glider.transform, "FX_WindWisps", new Vector3(0f, 0.18f, 0.4f), skins.LineAir, 60, 0.7f, 1.2f, 0f, 0.15f, 0.015f, 0.035f);
        ParticleSystem.MainModule wispMain = wisps.main;
        wispMain.simulationSpace = ParticleSystemSimulationSpace.World;   // they stay behind, along the glide
        PlainFade(wisps);
        // born just above the ball and always rising: they never pass over the DOUBLE JUMP label below the glide
        ParticleSystem.ShapeModule wispShape = wisps.shape;
        wispShape.radius = 0.1f;
        Push(wisps, new Vector2(-0.5f, -0.15f), new Vector2(0.15f, 0.4f));
        Threads(wisps, 22f, 0.4f, 0.6f, skins.LineAir);
        ParticleSystem.NoiseModule wispNoise = wisps.noise;
        wispNoise.separateAxes = true;
        wispNoise.strengthY = 0.12f;
        wispNoise.strengthZ = 0f;
        Ride(glide, glider.transform);

        rig.ClockRenderers = new Renderer[] { big, ghostBall, flying };

        DiagramLineArt leaders = LineArt(t, "Leader_Lines", Vector3.zero, art.LineCyan, 0.9f, 0.4f);
        leaders.Segments = new[]
        {
            Seg(-4.4f, 0.62f, -1.85f, 0.62f, 0.016f, 0f, 0.6f), Seg(-3.1f, 0.62f, -2.8f, -0.75f, 0.016f, 0f, 0.6f),
            Seg(-2.25f, 1.45f, -1.65f, 1.45f, 0.016f, 0f, 0.8f), Seg(-1.65f, 1.45f, -1.4f, 0.78f, 0.016f, 0f, 0.8f),
            Seg(0.25f, 0.1f, 1.7f, 0.1f, 0.016f, 0f, 0.8f), Seg(0.25f, 0.1f, -0.4f, 0.95f, 0.016f, 0f, 0.8f),
            Seg(2.75f, 2.62f, 4.55f, 2.62f, 0.016f, 0f, 0.8f), Seg(3.9f, 2.62f, 3.5f, 0.9f, 0.016f, 0f, 0.8f),
        };
        TypeLabels(root, new[]
        {
            Label(t, art, "Label_Ball", "BALL // VORTEX CORE", new Vector2(-4.35f, 0.79f), 2.2f),
            Label(t, art, "Label_JUMP", "JUMP", new Vector2(-2.2f, 1.62f), 2.2f),
            Label(t, art, "Label_DOUBLE_JUMP", "DOUBLE JUMP", new Vector2(0.3f, 0.27f), 2.1f),
            Label(t, art, "Label_Canopy", "GLIDE // CANOPY", new Vector2(2.8f, 2.77f), 1.8f),
        });
        MakeCrosshair(t, art, new[] { ball, new Vector2(0.9f, -1.6f), landing, new Vector2(-1.2f, 2.5f) });
    }

    // a paraglider wing seen from the front: a crescent with ribs, and lines that hold the ball (origin = the ball)
    private static void MakeWing(Transform glider, Art art)
    {
        const float half = 1.22f, tips = 0.72f;
        const int ribs = 12;
        List<DiagramLineArt.Segment> wing = new List<DiagramLineArt.Segment>();
        List<DiagramLineArt.Segment> lines = new List<DiagramLineArt.Segment>();
        Vector2 lastTop = Vector2.zero, lastLow = Vector2.zero, lastMiddle = Vector2.zero;

        for (int i = 0; i <= ribs; i++)
        {
            float k = i * 2f / ribs - 1f;                     // -1 = left tip, 1 = right tip
            float arch = Mathf.Sqrt(Mathf.Max(0f, 1f - k * k * 0.98f));
            float x = Mathf.Sin(k * 1.45f) / Mathf.Sin(1.45f) * half;
            Vector2 top = new Vector2(x, tips + 0.72f * arch);
            Vector2 low = new Vector2(x * 0.96f, tips - 0.06f + 0.4f * arch);
            Vector2 middle = (top + low) * 0.5f;

            wing.Add(Seg(top.x, top.y, low.x, low.y, 0.014f, 0f, 0.65f));
            if (i > 0)
            {
                wing.Add(Seg(lastTop.x, lastTop.y, top.x, top.y, 0.032f, 0f, 1f));
                wing.Add(Seg(lastLow.x, lastLow.y, low.x, low.y, 0.024f, 0f, 1f));
                wing.Add(Seg(lastMiddle.x, lastMiddle.y, middle.x, middle.y, 0.012f, 0f, 0.35f));
            }
            if (i % 2 == 0) lines.Add(Seg(low.x, low.y, x * 0.12f, 0.24f, 0.012f, 0f, 0.6f));

            lastTop = top;
            lastLow = low;
            lastMiddle = middle;
        }

        LineArt(glider, "Wing", new Vector3(0f, 0f, 0.3f), art.LineCyan, 0f, 0f).Segments = wing.ToArray();
        LineArt(glider, "Suspension_Lines", new Vector3(0f, 0f, 0.35f), art.LineCyan, 0f, 0f).Segments = lines.ToArray();
    }

    // ------------------------------------------------------------------
    // THE OSMOTIC SHIFT BLUEPRINT: a ball of ice flies up to the ceiling and becomes vapour
    // ------------------------------------------------------------------
    private static void FillWaterRig(GameObject root, Art art, ElementArt skins)
    {
        Transform t = root.transform;
        PowerDiagramRig rig = root.GetComponent<PowerDiagramRig>();
        rig.DiagramCamera = MakeCamera(t);

        Vector2 ball = new Vector2(-1.9f, -1.25f);
        Vector2 top = new Vector2(2.95f, 2.3f);

        MakeGuides(t, art, ball, 1.8f, new[]
        {
            Seg(-1.6f, -3.45f, 4.4f, -3.45f, 0.014f, 0.16f, 0.35f), Seg(top.x, -3.45f, top.x, -0.2f, 0.014f, 0.16f, 0.25f),
            Seg(-4.4f, 1.55f, -2.4f, 1.55f, 0.014f, 0.16f, 0.2f),
        }, new[]
        {
            Mark(top.x, -3.45f, 0.24f, true, 0.6f), Mark(-4.1f, 1.55f, 0.24f, true, 0.5f), Mark(1.2f, -2.3f, 0.24f, true, 0.6f),
            Mark(4.1f, -1.6f, 0.12f, false, 0.6f), Mark(0.4f, -0.2f, 0.12f, false, 0.5f), Mark(-3.9f, -2.6f, 0.1f, false, 0.5f),
        });

        // the ceiling: a slab seen from below
        GameObject ceiling = Empty("Ceiling (blueprint slab)", t, new Vector3(0f, 0f, 1f));
        MakeSlab(ceiling.transform, "Slab", art, new Vector2(0f, 3.05f), 4.15f, 0.48f, 14, 0, 0.15f, 0.36f, -0.26f);

        MeshRenderer big = MakeBallAt(t, "Ball (ice)", skins.BallWater, ball, 1.08f);
        MakeRings(Rings(t, ball, 0.82f), art, skins.LineWater, Vector3.zero);

        const float loop = 4.6f;
        MakePath(t, "1", new Vector2(-1.7f, -0.55f), new Vector2(1.15f, 2.72f), 0.85f, -0.35f, 0.7f, 0.7f, loop, false, art, skins.LineWater);
        MakePath(t, "2", new Vector2(-1.55f, -0.6f), new Vector2(1.85f, 2.72f), 0.65f, -0.25f, 0.9f, 0.7f, loop, false, art, skins.LineWater);
        DiagramArc main = MakePath(t, "Main", new Vector2(-1.2f, -1.05f), top, -1.15f, 0.55f, 1.2f, 1.7f, loop, true, art, skins.LineWater);

        MeshRenderer flying = MakeBallAt(t, "Ball_Ice_To_Vapor", skins.BallWater, top, 0.74f);
        Ride(main, flying.transform);

        // the cloud under the ceiling: three soft puffs, and curling threads that rise from the ball
        Vector2[] puffAt = { new Vector2(2.95f, 2.3f), new Vector2(2.3f, 2.4f), new Vector2(3.65f, 2.35f) };
        float[] puffSize = { 1.7f, 1.15f, 1.05f };
        Renderer[] puffs = new Renderer[puffAt.Length];
        for (int i = 0; i < puffs.Length; i++)
        {
            puffs[i] = MakeBallAt(t, "Vapor_Puff_" + (i + 1), skins.BallWater, puffAt[i], puffSize[i]);
            puffs[i].transform.localPosition += Vector3.forward * (0.95f + i * 0.02f);
            puffs[i].transform.localScale = new Vector3(puffSize[i] * 1.2f, puffSize[i] * 0.72f, 0.1f);
            puffs[i].transform.localRotation = Quaternion.identity;
        }

        DiagramPhaseBlend blend = root.GetComponent<DiagramPhaseBlend>();
        if (blend == null) blend = root.AddComponent<DiagramPhaseBlend>();
        blend.Arc = main;
        blend.Ball = flying;
        blend.Puffs = puffs;
        rig.ClockRenderers = new Renderer[] { big, flying, puffs[0], puffs[1], puffs[2] };

        ParticleSystem steam = Particles(flying.transform, "FX_Vapor", Vector3.zero, skins.LineWater, 40, 0.8f, 1.5f, 0f, 0.2f, 0.015f, 0.03f);
        ParticleSystem.MainModule steamMain = steam.main;
        steamMain.simulationSpace = ParticleSystemSimulationSpace.World;
        PlainFade(steam);
        Push(steam, new Vector2(-0.35f, 0.1f), new Vector2(0.05f, 0.4f));
        Threads(steam, 14f, 0.55f, 0.55f, skins.LineWater);

        // droplets that fall from the ball in the rings
        ParticleSystem drops = Particles(t, "FX_Droplets", new Vector3(ball.x, ball.y, 0.5f), skins.LineWater, 24, 0.6f, 1.2f, 0.1f, 0.4f, 0.02f, 0.045f);
        PlainFade(drops);
        ParticleSystem.EmissionModule dropRate = drops.emission;
        dropRate.rateOverTime = 9f;
        ParticleSystem.ShapeModule dropShape = drops.shape;
        dropShape.radius = 0.62f;
        ParticleSystem.ForceOverLifetimeModule fall = drops.forceOverLifetime;
        fall.enabled = true;
        fall.y = new ParticleSystem.MinMaxCurve(-1.2f);

        MakeShards(t, skins.LineWater);

        DiagramLineArt leaders = LineArt(t, "Leader_Lines", Vector3.zero, art.LineCyan, 0.9f, 0.4f);
        leaders.Segments = new[]
        {
            Seg(-4.35f, 0.78f, -1.65f, 0.78f, 0.016f, 0f, 0.6f), Seg(-2.5f, 0.78f, -2.1f, -0.7f, 0.016f, 0f, 0.6f),
            Seg(-0.05f, -2.5f, 0.4f, -2.5f, 0.016f, 0f, 0.8f), Seg(-0.05f, -2.5f, -1.4f, -1.6f, 0.016f, 0f, 0.8f),
            Seg(3.85f, 1.45f, 4.55f, 1.45f, 0.016f, 0f, 0.8f), Seg(3.85f, 1.45f, 3.4f, 2.0f, 0.016f, 0f, 0.8f),
            Seg(2.75f, 0.1f, 4.35f, 0.1f, 0.016f, 0f, 0.8f), Seg(2.75f, 0.1f, 2.05f, 0.45f, 0.016f, 0f, 0.8f),
            Seg(-3.1f, 2.3f, -1.3f, 2.3f, 0.016f, 0f, 0.8f), Seg(-1.3f, 2.3f, 0.2f, 2.92f, 0.016f, 0f, 0.8f),
        };
        TypeLabels(root, new[]
        {
            Label(t, art, "Label_Ball", "BALL // OSMOTIC CORE", new Vector2(-4.3f, 0.95f), 2.2f),
            Label(t, art, "Label_ICE", "ICE", new Vector2(0f, -2.33f), 2.2f),
            Label(t, art, "Label_GRAVITY_FLIP", "GRAVITY FLIP", new Vector2(2.8f, 0.27f), 2.1f),
            Label(t, art, "Label_VAPOR", "VAPOR", new Vector2(3.9f, 1.6f), 1.9f),
            Label(t, art, "Label_Ceiling", "CEILING // VAPOR", new Vector2(-3.05f, 2.45f), 1.8f),
        });
        MakeCrosshair(t, art, new[] { ball, new Vector2(1.3f, -1.4f), top, new Vector2(-0.4f, 1.2f) });
    }

    // ice shards along the trajectory: small diamonds with one inner facet
    private static void MakeShards(Transform root, Material material)
    {
        Vector3[] shards =   // x, y, size
        {
            new Vector3(1.25f, 1.55f, 0.17f), new Vector3(1.05f, 0.95f, 0.13f), new Vector3(1.75f, 1.25f, 0.1f),
            new Vector3(1.5f, -0.75f, 0.14f), new Vector3(2.0f, -0.35f, 0.1f), new Vector3(3.3f, 1.35f, 0.08f),
        };
        List<DiagramLineArt.Segment> lines = new List<DiagramLineArt.Segment>();
        foreach (Vector3 s in shards)
        {
            Vector2 up = new Vector2(s.x + s.z * 0.25f, s.y + s.z), low = new Vector2(s.x - s.z * 0.25f, s.y - s.z);
            Vector2 left = new Vector2(s.x - s.z * 0.5f, s.y + s.z * 0.1f), right = new Vector2(s.x + s.z * 0.5f, s.y - s.z * 0.1f);
            Vector2 inside = new Vector2(s.x + s.z * 0.1f, s.y - s.z * 0.1f);
            lines.Add(Seg(up.x, up.y, right.x, right.y, 0.026f, 0f, 1f));
            lines.Add(Seg(right.x, right.y, low.x, low.y, 0.026f, 0f, 0.8f));
            lines.Add(Seg(low.x, low.y, left.x, left.y, 0.026f, 0f, 1f));
            lines.Add(Seg(left.x, left.y, up.x, up.y, 0.026f, 0f, 0.8f));
            lines.Add(Seg(up.x, up.y, inside.x, inside.y, 0.016f, 0f, 0.6f));
            lines.Add(Seg(inside.x, inside.y, low.x, low.y, 0.016f, 0f, 0.6f));
        }
        LineArt(root, "Ice_Shards", new Vector3(0f, 0f, 0.3f), material, 1.3f, 0.8f).Segments = lines.ToArray();
    }

    // a holder that makes the rings smaller without changing their drawing
    private static Transform Rings(Transform root, Vector2 at, float scale)
    {
        Transform holder = Empty("Rings", root, new Vector3(at.x, at.y, 0.2f)).transform;
        holder.localScale = new Vector3(scale, scale, 1f);
        return holder;
    }

    // ---- small rig helpers ----
    private static DiagramLineArt.Segment Seg(float x1, float y1, float x2, float y2, float width, float dash, float light)
    {
        return new DiagramLineArt.Segment { From = new Vector2(x1, y1), To = new Vector2(x2, y2), Width = width, Dash = dash, Brightness = light };
    }

    private static DiagramLineArt.Ring Arc(float radius, float start, float sweep, float width, float dash, float light)
    {
        return new DiagramLineArt.Ring { Radius = radius, StartAngle = start, Sweep = sweep, Width = width, Dash = dash, Brightness = light };
    }

    private static DiagramLineArt.Cross Mark(float x, float y, float size, bool circle, float light)
    {
        return new DiagramLineArt.Cross { Position = new Vector2(x, y), Size = size, Circle = circle, Brightness = light };
    }

    private static DiagramLineArt LineArt(Transform parent, string name, Vector3 position, Material material, float delay, float drawTime)
    {
        GameObject go = Empty(name, parent, position);
        go.AddComponent<MeshFilter>();
        Plain(go.AddComponent<MeshRenderer>(), material);
        DiagramLineArt art = go.AddComponent<DiagramLineArt>();
        art.Delay = delay;
        art.DrawTime = drawTime;
        return art;
    }

    private static void Plain(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static void Spin(DiagramLineArt ring, float degreesPerSecond, float pulse)
    {
        DiagramSpinner spinner = ring.gameObject.AddComponent<DiagramSpinner>();
        spinner.DegreesPerSecond = degreesPerSecond;
        spinner.PulseAmount = pulse;
    }

    private static Vector3 Polar(float radius, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(r) * radius, Mathf.Sin(r) * radius, 0f);
    }

    private static GameObject Empty(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go;
    }

    private static LineRenderer SetupLine(LineRenderer lr, float width, Material material)
    {
        lr.sharedMaterial = material;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startColor = lr.endColor = Color.white;
        return lr;
    }

    private static GameObject Label(Transform parent, Art art, string name, string text, Vector2 position, float size)
    {
        GameObject go = Empty(name, parent, new Vector3(position.x, position.y, -0.5f));
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (art.MonoFont != null) tmp.font = art.MonoFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = Cyan;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.characterSpacing = 6f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(4f, 0.4f);
        tmp.rectTransform.pivot = new Vector2(0f, 0.5f);
        tmp.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ------------------------------------------------------------------
    // THE CARD (Canvas 1920 x 1080). Positions are pixels from the corner of the 1480 x 914 frame.
    // ------------------------------------------------------------------
    private static void FillCard(GameObject root, Art art, RenderTexture rt)
    {
        PowerCard card = root.GetComponent<PowerCard>();
        card.DiagramTexture = rt;
        card.TitleFont = art.TitleFont;
        card.TitleMaterial = art.Title;
        card.SubtitleMaterial = art.Subtitle;
        card.BodyFont = art.BodyFont;
        card.MonoFont = art.MonoFont;

        List<PowerCardBoot.Step> steps = new List<PowerCardBoot.Step>();

        // everything that shows/hides
        RectTransform cardRect = Ui("Card", root.transform);
        Stretch(cardRect);
        card.CardGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
        card.CardGroup.interactable = false;
        card.CardGroup.blocksRaycasts = false;

        // the old screen: dark level behind, grid, frame, corners (all drawn by one shader)
        Image screen = Ui("Screen (PowerCardGrid)", cardRect).gameObject.AddComponent<Image>();
        Stretch(screen.rectTransform);
        screen.material = art.Screen;
        screen.raycastTarget = false;

        RectTransform frame = Ui("Frame", cardRect);
        Place(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1480f, 914f));

        // ---- header ----
        GameObject bullet = Bar(frame, art, "Bullet", TL(37, -25, 9, 9), Cyan).gameObject;
        card.LabCodeText = Text(frame, "LabCode", "LAB // ARCADE_02", 18f, Cyan, TextAlignmentOptions.Left, 8f, TL(56, -15, 500, 30));
        card.FileCodeText = Text(frame, "FileCode", "FILE: PW-01 / UNSTABLE", 18f, Cyan, TextAlignmentOptions.Right, 8f, TR(-56, -15, 500, 30));

        RectTransform titleRow = Ui("TitleRow", frame);
        Place(titleRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -88f), new Vector2(1380f, 90f));
        HorizontalLayoutGroup titleLayout = Row(titleRow, 26f, TextAnchor.MiddleCenter);
        titleLayout.childForceExpandWidth = false;
        card.TitleText = Text(titleRow, "Title", "ION SURGE", 68f, Color.white, TextAlignmentOptions.Center, -0.5f, null);
        card.SubtitleText = Text(titleRow, "Subtitle", "// NEW POWER", 48f, BodyColour, TextAlignmentOptions.Center, 20f, null);

        RectTransform ruleTop = Rule(frame, art, "RuleTop", 131f);

        // ---- left: the diagram, drawn on the card (no box) ----
        RawImage diagram = Ui("Diagram", frame).gameObject.AddComponent<RawImage>();
        SetRect(diagram.rectTransform, TL(30, -190, 700, 570));
        diagram.texture = rt;
        diagram.material = art.Diagram;
        diagram.raycastTarget = false;
        card.DiagramImage = diagram;

        card.FigureText = Text(frame, "Figure", "FIG.01 \u2014 POWER DIAGRAM", 20f, Cyan, TextAlignmentOptions.Left, 8f, TL(74, -187, 500, 30));
        RectTransform figureLine = Bar(frame, art, "FigureLine", TL(74, -218, 272, 1.5f), CyanLine).rectTransform;

        RectTransform scale = Group(frame, "Scale", TL(94, -694, 160, 40));
        TMP_Text scaleText = Text(scale, "ScaleText", "SCALE 1:1", 16f, Cyan, TextAlignmentOptions.Left, 8f, TL(0, 0, 160, 22));
        Bar(scale, art, "Ruler", TL(0, -31, 100, 1.5f), Cyan);
        for (int i = 0; i <= 10; i++)
        {
            float height = i % 5 == 0 ? 14f : 7f;
            Bar(scale, art, "Tick" + i, TL(i * 10f - 0.75f, -31.75f + height * 0.5f, 1.5f, height), Cyan);
        }

        RectTransform divider = Group(frame, "Divider", TL(730, -169, 20, 559));
        Bar(divider, art, "Line", TL(9.25f, 0, 1.5f, 559), CyanLine);
        Bar(divider, art, "TickTop", TL(5, 0, 10, 1.5f), Cyan);
        Bar(divider, art, "TickMiddle", TL(3, -279, 14, 1.5f), Cyan);
        Bar(divider, art, "TickBottom", TL(5, -557.5f, 10, 1.5f), Cyan);

        // ---- right: data / status ----
        card.StatusTitleText = Text(frame, "StatusTitle", "DATA // STATUS", 20f, Cyan, TextAlignmentOptions.Left, 8f, TL(841, -191, 500, 30));
        RectTransform statusLine = Bar(frame, art, "StatusLine", TL(841, -222, 176, 1.5f), CyanLine).rectTransform;

        RectTransform panel = Group(frame, "StatusPanel", TL(838, -252, 546, 342));
        Image panelFill = panel.gameObject.AddComponent<Image>();
        panelFill.color = PanelColour;
        panelFill.raycastTarget = false;
        Border(panel, art, CyanFaint);
        Brackets(panel, art, 10f, CyanLine);

        Image chargeIcon = Bar(panel, art, "ChargeIcon", TL(20, -38, 24, 24), Cyan);
        chargeIcon.sprite = art.Square;
        card.ChargeLabelText = Text(panel, "ChargeLabel", "NEUTRON CHARGE", 31f, BodyColour, TextAlignmentOptions.Left, 12f, TL(58, -26, 340, 48));
        card.ChargePercentText = Text(panel, "ChargePercent", "0%", 54f, Gold, TextAlignmentOptions.Right, 2f, TR(-24, -14, 180, 68));

        RectTransform bar = Group(panel, "ChargeBar", TL(58, -90, 464, 18));
        Image barBack = bar.gameObject.AddComponent<Image>();
        barBack.sprite = art.White;
        barBack.color = new Color(1f, 0.851f, 0.4f, 0.1f);
        barBack.raycastTarget = false;
        Border(bar, art, CyanLine);
        Image fill = Ui("ChargeFill", bar).gameObject.AddComponent<Image>();
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = new Vector2(4f, 4f);
        fill.rectTransform.offsetMax = new Vector2(-4f, -4f);
        fill.sprite = art.White;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.5f;
        fill.color = Gold;
        fill.raycastTarget = false;
        card.ChargeFill = fill;
        card.ChargeBack = barBack;
        card.ChargeGradient = fill.gameObject.AddComponent<PowerCardBarGradient>();

        Bar(panel, art, "RuleCharge", TL(12, -136, 522, 1.5f), CyanFaint);

        RectTransform rows = Ui("StatusRows", panel);
        SetRect(rows, TL(12, -138, 522, 204));
        VerticalLayoutGroup rowLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;      // one row alone takes the whole space
        card.StatusRoot = rows;
        card.RowTemplate = MakeRow(rows, art);

        // ---- note ----
        RectTransform note = Group(frame, "NoteBox", TL(838, -628, 546, 100));
        Border(note, art, CyanFaint);
        Brackets(note, art, 16f, CyanLine);
        TMP_Text noteTitle = Text(note, "NoteTitle", "NOTE", 15f, Cyan, TextAlignmentOptions.Left, 8f, TL(18, -10, 200, 22));
        card.NoteText = Text(note, "Note", "Maintains charge on conductive surfaces.", 20f, Cyan, TextAlignmentOptions.TopLeft, 6f, TL(38, -40, 490, 52));
        card.NoteText.textWrappingMode = TextWrappingModes.Normal;

        // ---- bottom: control hint ----
        RectTransform ruleBottom = Rule(frame, art, "RuleBottom", 756f);

        RectTransform hint = Ui("HintBox", frame);
        Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(480f, 66f));
        CanvasGroup hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        Image hintFill = hint.gameObject.AddComponent<Image>();
        hintFill.color = new Color(0.02f, 0.08f, 0.12f, 0.9f);
        hintFill.raycastTarget = false;
        Border(hint, art, CyanLine);
        Brackets(hint, art, 16f, new Color(0.561f, 0.89f, 1f, 1f));
        HorizontalLayoutGroup hintLayout = Row(hint, 16f, TextAnchor.MiddleCenter);
        hintLayout.padding = new RectOffset(28, 28, 10, 10);
        ContentSizeFitter hintFit = hint.gameObject.AddComponent<ContentSizeFitter>();
        hintFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        hintFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        card.HintRoot = hint;

        RectTransform key = Ui("KeyTemplate", hint);
        Image keyFrame = key.gameObject.AddComponent<Image>();
        keyFrame.sprite = art.Frame;
        keyFrame.type = Image.Type.Sliced;
        keyFrame.color = Cyan;
        keyFrame.raycastTarget = false;
        Row(key, 0f, TextAnchor.MiddleCenter).padding = new RectOffset(12, 12, 4, 4);
        LayoutElement keySize = key.gameObject.AddComponent<LayoutElement>();
        keySize.minWidth = 46f;
        keySize.minHeight = 46f;
        Text(key, "Key", "A", 26f, BodyColour, TextAlignmentOptions.Center, 0f, null);
        card.KeyTemplate = key.gameObject;

        card.WordTemplate = Text(hint, "WordTemplate", "JUMP ON WALL", 32f, BodyColour, TextAlignmentOptions.Center, 8f, null);

        RectTransform control = Group(frame, "ControlHint", TL(268, -826, 170, 30));
        TMP_Text controlText = Text(control, "ControlHintText", "CONTROL HINT", 16f, Cyan, TextAlignmentOptions.Left, 8f, TL(4, 0, 166, 22));
        Bar(control, art, "Leader", TL(0, -25, 170, 1.5f), CyanLine);
        Bar(control, art, "LeaderDot", TL(168, -23, 6, 6), Cyan);

        card.ContinueText = Text(frame, "Continue", "JUMP TO CONTINUE", 24f, BodyColour, TextAlignmentOptions.Right, 12f, TR(-56, -798, 340, 32));

        // ---- footer ----
        card.FooterLeftText = Text(frame, "FooterLeft", "NEON ARCADE LAB \u2014 EXPERIMENTAL DIVISION", 15f, Cyan, TextAlignmentOptions.Left, 8f, BL(40, 8, 600, 26));
        card.FooterRightText = Text(frame, "FooterRight", "\u00A9 LAB SYSTEM v2.4 // STABLE", 15f, Cyan, TextAlignmentOptions.Right, 8f, BR(-40, 8, 600, 26));

        RectTransform dots = Group(frame, "PageDots", TL(708, -887, 64, 12));
        Bar(dots, art, "Dot1", TL(0, 0, 11, 11), new Color(0.35f, 0.9f, 1f, 1f));
        for (int i = 1; i < 3; i++)
        {
            Image dot = Bar(dots, art, "Dot" + (i + 1), TL(i * 26f, 0, 11, 11), CyanLine);
            dot.sprite = art.Frame;
            dot.type = Image.Type.Sliced;
        }

        // ---- glass: scanlines over everything ----
        Image glass = Ui("Glass (PowerCardGrid)", frame).gameObject.AddComponent<Image>();
        Stretch(glass.rectTransform);
        glass.material = art.Glass;
        glass.raycastTarget = false;

        card.ScreenGraphics = new Graphic[] { screen, diagram, glass };
        card.BodyTexts = new TMP_Text[0];
        card.MonoTexts = new[] { noteTitle, scaleText, controlText };

        // ---- boot-up order ----
        steps.Add(Step(ruleTop.gameObject, 0.3f, 0.35f, PowerCardBoot.Style.Stretch));
        steps.Add(Step(card.TitleText.gameObject, 0.35f, 0.35f, PowerCardBoot.Style.Fade));
        steps.Add(Step(card.SubtitleText.gameObject, 0.5f, 0.35f, PowerCardBoot.Style.Type));
        steps.Add(Step(bullet, 0.3f, 0.1f, PowerCardBoot.Style.Stretch));
        steps.Add(Step(card.LabCodeText.gameObject, 0.35f, 0.35f, PowerCardBoot.Style.Type));
        steps.Add(Step(card.FileCodeText.gameObject, 0.45f, 0.35f, PowerCardBoot.Style.Type));
        steps.Add(Step(divider.gameObject, 0.5f, 0.3f, PowerCardBoot.Style.Fade));
        steps.Add(Step(figureLine.gameObject, 0.5f, 0.3f, PowerCardBoot.Style.Stretch));
        steps.Add(Step(card.FigureText.gameObject, 0.5f, 0.4f, PowerCardBoot.Style.Type));
        steps.Add(Step(statusLine.gameObject, 0.6f, 0.3f, PowerCardBoot.Style.Stretch));
        steps.Add(Step(card.StatusTitleText.gameObject, 0.6f, 0.3f, PowerCardBoot.Style.Type));
        steps.Add(Step(panel.gameObject, 0.6f, 0.3f, PowerCardBoot.Style.Fade));
        steps.Add(Step(rows.gameObject, 0.85f, 0.25f, PowerCardBoot.Style.ChildrenFade));
        steps.Add(Step(note.gameObject, 1.0f, 0.25f, PowerCardBoot.Style.Fade));
        steps.Add(Step(card.NoteText.gameObject, 1.1f, 0.5f, PowerCardBoot.Style.Type));
        steps.Add(Step(scale.gameObject, 0.9f, 0.25f, PowerCardBoot.Style.Fade));
        steps.Add(Step(ruleBottom.gameObject, 0.4f, 0.35f, PowerCardBoot.Style.Stretch));
        steps.Add(Step(control.gameObject, 1.0f, 0.25f, PowerCardBoot.Style.Fade));
        steps.Add(Step(hintGroup.gameObject, 1.05f, 0.3f, PowerCardBoot.Style.Fade));
        steps.Add(Step(card.FooterLeftText.gameObject, 0.6f, 0.5f, PowerCardBoot.Style.Type));
        steps.Add(Step(card.FooterRightText.gameObject, 0.7f, 0.4f, PowerCardBoot.Style.Type));
        steps.Add(Step(dots.gameObject, 0.8f, 0.2f, PowerCardBoot.Style.Fade));
        cardRect.gameObject.AddComponent<PowerCardBoot>().Steps = steps.ToArray();

        card.ApplyFonts();   // so the prefab already shows its fonts
        cardRect.gameObject.SetActive(false);
    }

    private static PowerCardRow MakeRow(Transform parent, Art art)
    {
        RectTransform row = Ui("RowTemplate", parent);
        row.gameObject.AddComponent<CanvasGroup>();
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 102f;
        HorizontalLayoutGroup layout = Row(row, 16f, TextAnchor.MiddleLeft);
        layout.padding = new RectOffset(8, 12, 0, 0);

        PowerCardRow script = row.gameObject.AddComponent<PowerCardRow>();

        Image icon = Ui("Icon", row).gameObject.AddComponent<Image>();
        icon.sprite = art.Square;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        LayoutElement iconSize = icon.gameObject.AddComponent<LayoutElement>();
        iconSize.preferredWidth = iconSize.minWidth = 24f;
        iconSize.preferredHeight = iconSize.minHeight = 24f;
        script.Icon = icon;
        script.NormalIcon = art.Square;
        script.WarningIcon = art.Warning;

        script.Label = Text(row, "Label", "SURFACE ADHESION", 31f, BodyColour, TextAlignmentOptions.Left, 12f, null);
        script.Label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        FitRowLabel(script);

        RectTransform badge = Ui("Badge", row);
        Image badgeFrame = badge.gameObject.AddComponent<Image>();
        badgeFrame.sprite = art.Pill;
        badgeFrame.type = Image.Type.Sliced;
        badgeFrame.pixelsPerUnitMultiplier = 1.4f;
        badgeFrame.raycastTarget = false;
        Row(badge, 0f, TextAnchor.MiddleCenter).padding = new RectOffset(20, 20, 5, 5);
        LayoutElement badgeSize = badge.gameObject.AddComponent<LayoutElement>();
        badgeSize.minWidth = 92f;
        badgeSize.minHeight = 34f;
        script.BadgeFrame = badgeFrame;
        script.Badge = Text(badge, "BadgeText", "ON", 18f, Cyan, TextAlignmentOptions.Center, 8f, null);

        // thin line under the row
        Image line = Ui("Separator", row).gameObject.AddComponent<Image>();
        line.sprite = art.White;
        line.color = CyanFaint;
        line.raycastTarget = false;
        line.rectTransform.anchorMin = Vector2.zero;
        line.rectTransform.anchorMax = new Vector2(1f, 0f);
        line.rectTransform.pivot = new Vector2(0.5f, 0f);
        line.rectTransform.sizeDelta = new Vector2(0f, 1.5f);
        line.rectTransform.anchoredPosition = Vector2.zero;
        line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        return script;
    }

    // ------------------------------------------------------------------
    // UI helpers. Rects are (x, y, width, height) from a corner of the parent.
    // ------------------------------------------------------------------
    private struct R { public Vector2 Anchor, Pivot, Pos, Size; }

    private static R TL(float x, float y, float w, float h) => new R { Anchor = new Vector2(0, 1), Pivot = new Vector2(0, 1), Pos = new Vector2(x, y), Size = new Vector2(w, h) };
    private static R TR(float x, float y, float w, float h) => new R { Anchor = new Vector2(1, 1), Pivot = new Vector2(1, 1), Pos = new Vector2(x, y), Size = new Vector2(w, h) };
    private static R BL(float x, float y, float w, float h) => new R { Anchor = new Vector2(0, 0), Pivot = new Vector2(0, 0), Pos = new Vector2(x, y), Size = new Vector2(w, h) };
    private static R BR(float x, float y, float w, float h) => new R { Anchor = new Vector2(1, 0), Pivot = new Vector2(1, 0), Pos = new Vector2(x, y), Size = new Vector2(w, h) };

    private static PowerCardBoot.Step Step(GameObject target, float delay, float duration, PowerCardBoot.Style how)
    {
        return new PowerCardBoot.Step { Target = target, Delay = delay, Duration = duration, How = how };
    }

    private static RectTransform Ui(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // a box with a Canvas Group, so the boot-up can fade it as one piece
    private static RectTransform Group(Transform parent, string name, R rect)
    {
        RectTransform rt = Ui(name, parent);
        SetRect(rt, rect);
        rt.gameObject.AddComponent<CanvasGroup>();
        return rt;
    }

    private static void SetRect(RectTransform rect, R r)
    {
        rect.anchorMin = rect.anchorMax = r.Anchor;
        rect.pivot = r.Pivot;
        rect.anchoredPosition = r.Pos;
        rect.sizeDelta = r.Size;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static HorizontalLayoutGroup Row(RectTransform rect, float spacing, TextAnchor align)
    {
        HorizontalLayoutGroup layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = align;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        return layout;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color colour,
        TextAlignmentOptions align, float spacing, R? rect)
    {
        RectTransform rt = Ui(name, parent);
        if (rect.HasValue) SetRect(rt, rect.Value);

        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = colour;
        tmp.alignment = align;
        tmp.characterSpacing = spacing;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Image Bar(Transform parent, Art art, string name, R rect, Color colour)
    {
        Image image = Ui(name, parent).gameObject.AddComponent<Image>();
        SetRect(image.rectTransform, rect);
        image.sprite = art.White;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    // a long horizontal line with end ticks and a small diamond in the middle. It stretches from its centre
    private static RectTransform Rule(Transform frame, Art art, string name, float y)
    {
        RectTransform rule = Ui(name, frame);
        Place(rule, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -y), new Vector2(1420f, 16f));

        Centre(rule, art, "Line", 0f, 1420f, 1.5f, CyanLine);
        Centre(rule, art, "Middle", 0f, 130f, 2.5f, Cyan);
        float[] ticks = { -709f, -680f, -490f, 250f, 440f, 680f, 709f };
        foreach (float x in ticks) Centre(rule, art, "Tick", x, 1.5f, Mathf.Abs(x) > 700f ? 16f : 9f, Cyan);

        Image diamond = Centre(rule, art, "Diamond", 0f, 11f, 11f, new Color(0.561f, 0.89f, 1f, 1f));
        diamond.sprite = art.Frame;
        diamond.type = Image.Type.Sliced;
        diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return rule;
    }

    private static Image Centre(RectTransform parent, Art art, string name, float x, float w, float h, Color colour)
    {
        Image image = Bar(parent, art, name, default, colour);
        Place(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(w, h));
        return image;
    }

    // a thin frame drawn over a box (a child, so the box keeps its own fill)
    private static void Border(RectTransform box, Art art, Color colour)
    {
        Image border = Ui("Border", box).gameObject.AddComponent<Image>();
        Stretch(border.rectTransform);
        border.sprite = art.Frame;
        border.type = Image.Type.Sliced;
        border.pixelsPerUnitMultiplier = 1.4f;
        border.color = colour;
        border.raycastTarget = false;
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
    }

    // four small bright L corners, just outside a box
    private static void Brackets(RectTransform box, Art art, float length, Color colour)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = new Vector2(i % 2, i / 2 % 2);
            bool flat = i < 4;
            Vector2 outside = new Vector2(a.x == 0 ? -3f : 3f, a.y == 0 ? -3f : 3f);
            Image part = Bar(box, art, "Bracket" + i, new R
            {
                Anchor = a, Pivot = a, Pos = outside, Size = flat ? new Vector2(length, 2f) : new Vector2(2f, length)
            }, colour);
            part.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
    }
}
#endif
