using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// EDITOR ONLY.  Elemento > UI > Build System Alert Card
// Rebuilds the inside of the boss SYSTEM ALERT card (SystemAlertCard) of the OPEN scene with the new look:
// a dark Backdrop over the screen, and a solid card (Panel) in the middle with the AlertGrid background
// (grid of squares breaking apart, debris, embers, frame) and 4 Montserrat lines with a soft glow.
// It lists everything first and only works after you press Build.
//
// Safe to run again:
//   - it deletes and rebuilds the card's CHILDREN only (the card object, its bell and its timing stay)
//   - the texts you typed are kept (it reads SystemLine, TitleLine, SubLine, EscapeLine before deleting)
//   - the background material on the card is kept (so a boss with its own colors keeps them)
//   - fonts and materials are made once, then kept (change them freely in the Inspector)
// Scene changes can be undone with Ctrl+Z. New assets (fonts, materials) stay: delete them in the Project window.
public static class SystemAlertCardBuilder
{
    private const string Title = "Build System Alert Card";

    private const string GridShaderName = "Elemento/UI/AlertGrid";
    private const string MobileSdfShader = "TextMeshPro/Mobile/Distance Field";

    private const string MaterialFolder = "Assets/ART/Materials/UI";
    private const string GridMaterialPath = MaterialFolder + "/M_UI_AlertGrid_Fire.mat";

    private const string FontFolder = "Assets/ART/Fonts";
    private const string TmpFolder = "Assets/ART/Fonts/TMP";
    private const string SemiBoldPath = TmpFolder + "/Montserrat_SemiBold_SDF.asset";
    private const string MediumPath = TmpFolder + "/Montserrat_Medium_SDF.asset";
    private const string MediumTtf = FontFolder + "/Montserrat-Medium.ttf";
    private const string BoldPath = TmpFolder + "/Montserrat_Bold_SDF.asset";
    private const string BoldTtf = FontFolder + "/Montserrat-Bold.ttf";

    // the glow materials are named after their font, so they show in the TMP "Material Preset" list
    private const string TitleGlowPath = TmpFolder + "/Montserrat_SemiBold_SDF - Alert Glow.mat";
    private const string TextGlowPath = TmpFolder + "/Montserrat_Medium_SDF - Alert Glow.mat";
    private const string EscapeGlowPath = TmpFolder + "/Montserrat_Bold_SDF - Alert Glow.mat";

    // the letters baked into the new font atlases (a static atlas: nothing is generated while playing, light on WebGL)
    private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /\\.:;,-_!?%&'\"#()[]+=*<>";

    // the 4 lines: object name, default text (first build only), y position (canvas units, 1080p)
    private static readonly string[] LineNames = { "SystemLine", "TitleLine", "SubLine", "EscapeLine" };
    private static readonly string[] DefaultTexts = { "SYSTEM ALERT // 001", "OVERHEAT", "THERMAL PROTECTION FAILURE", "ESCAPE SEQUENCE REQUIRED" };

    private const float SystemY = 278f;
    private const float TitleY = 150f;
    private const float SubY = 30f;
    private const float DividerY = -52f;
    private const float EscapeY = -228f;

    // the card in the middle (canvas units, 1080p)
    private static readonly Vector2 PanelSize = new Vector2(1560f, 800f);
    private const float BackdropAlpha = 0.5f;

    private static readonly Color Orange = new Color(1f, 0.43f, 0.04f, 1f);
    private static readonly Color White = new Color(0.93f, 0.93f, 0.93f, 1f);
    private static readonly Color LineRed = new Color(1f, 0.27f, 0.08f, 0.8f);
    private static readonly Color DarkRed = new Color(0.478f, 0.031f, 0.016f, 1f);   // #7A0804
    private static readonly Color DividerRed = new Color(1f, 0.27f, 0.08f, 0.45f);

    [MenuItem("Elemento/UI/Build System Alert Card")]
    public static void Build()
    {
        Run(true);
    }

    // For the agent tools only, AFTER the user has read the same list in the chat and said OK
    // (a dialog would block the command line). The menu above always asks.
    public static void BuildAfterUserOk()
    {
        Run(false);
    }

    private static void Run(bool ask)
    {
        // ---- find the card ----
        SystemAlertCard card = null;

        if (Selection.activeGameObject != null)
            card = Selection.activeGameObject.GetComponentInParent<SystemAlertCard>(true);

        if (card == null)
        {
            SystemAlertCard[] all = Object.FindObjectsByType<SystemAlertCard>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (all.Length == 1) card = all[0];
            else if (all.Length > 1)
            {
                Tell(ask, "There are " + all.Length + " System Alert Cards in the open scenes. Select the one to build, then run it again.");
                return;
            }
        }

        if (card == null)
        {
            Tell(ask, "No System Alert Card in the open scene. Open the boss level (W1_L20) first.");
            return;
        }

        if (EditorUtility.IsPersistent(card))
        {
            Tell(ask, "Open the scene and select the card in the Hierarchy (not a prefab in the Project window).");
            return;
        }

        Shader gridShader = Shader.Find(GridShaderName);
        TMP_FontAsset semiBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SemiBoldPath);

        if (gridShader == null || semiBold == null)
        {
            Tell(ask, "Needs the shader " + GridShaderName + " (AlertGrid.shader in Assets/ART/Shaders/UI, with no errors in the Console) " +
                      "and " + SemiBoldPath + ". One is missing.");
            return;
        }

        bool makeMedium = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MediumPath) == null;
        bool makeBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldPath) == null;

        if ((makeMedium && AssetDatabase.LoadAssetAtPath<Font>(MediumTtf) == null) || (makeBold && AssetDatabase.LoadAssetAtPath<Font>(BoldTtf) == null))
        {
            Tell(ask, "Needs " + MediumTtf + " and " + BoldTtf + " to make the missing font assets. One is missing.");
            return;
        }

        // ---- what we keep from the old card ----
        string[] texts = (string[])DefaultTexts.Clone();
        for (int i = 0; i < LineNames.Length; i++)
        {
            Transform t = FindDeep(card.transform, LineNames[i]);
            TMP_Text old = t != null ? t.GetComponent<TMP_Text>() : null;
            if (old != null && !string.IsNullOrEmpty(old.text)) texts[i] = old.text;
        }

        Material keptGrid = null;
        if (card.Background != null && card.Background.material != null && card.Background.material.shader == gridShader)
            keptGrid = card.Background.material;

        bool makeGrid = keptGrid == null && AssetDatabase.LoadAssetAtPath<Material>(GridMaterialPath) == null;

        List<Transform> children = new List<Transform>();
        foreach (Transform child in card.transform) children.Add(child);

        foreach (Transform child in children)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(child.gameObject))
            {
                Tell(ask, "The child " + child.name + " belongs to a prefab, so the builder can't delete it. Unpack it or remove it first.");
                return;
            }
        }

        Image rootImage = card.GetComponent<Image>();

        // ---- the list of changes, shown before anything happens ----
        StringBuilder list = new StringBuilder();
        list.Append("ASSETS (made once, then kept):\n");
        list.Append(makeMedium ? "- CREATE " : "- KEEP ").Append(MediumPath).Append(makeMedium ? " (from Montserrat-Medium.ttf, static atlas)\n" : "\n");
        list.Append(makeBold ? "- CREATE " : "- KEEP ").Append(BoldPath).Append(makeBold ? " (from Montserrat-Bold.ttf, static atlas)\n" : "\n");
        AppendKeep(list, TitleGlowPath, "orange glow for OVERHEAT");
        AppendKeep(list, TextGlowPath, "soft dark shadow behind the white lines");
        AppendKeep(list, EscapeGlowPath, "orange glow for the alarm line");
        if (keptGrid != null) list.Append("- KEEP the card's background material ").Append(keptGrid.name).Append("\n");
        else AppendKeep(list, GridMaterialPath, "the grid background, shader " + GridShaderName);

        list.Append("\nIN THE SCENE, card \"").Append(card.name).Append("\":\n");
        if (children.Count > 0)
        {
            list.Append("- DELETE its children: ");
            for (int i = 0; i < children.Count; i++) list.Append(i > 0 ? ", " : "").Append(children[i].name);
            list.Append("\n");
        }
        if (rootImage != null && rootImage.enabled) list.Append("- TURN OFF its own dark Image (the Panel draws the card now)\n");
        list.Append("- CREATE Backdrop (full screen, black, alpha ").Append(BackdropAlpha).Append(", with a Canvas Group)\n")
            .Append("- CREATE Panel (the card, ").Append(PanelSize.x).Append(" x ").Append(PanelSize.y).Append(", centred) with inside:\n")
            .Append("    Background (grid image), Texts (blinks softly): SystemLine + 2 lines, TitleLine, SubLine, Divider + square,\n")
            .Append("    AlarmLine (blinks hard): EscapeLine + 2 lines + 2 squares\n")
            .Append("- SET the grid material Card Opacity to 1 (solid card)\n")
            .Append("- FILL the card slots: Panel, Backdrop, Background, Blink Group, Alarm Line. Flash Group emptied.\n")
            .Append("  Show On First Move, Open Time 0.35, Fade Time 0.8, Shatter Time 1.5, Shatter Speed Up 6,\n")
            .Append("  Pulse Breathe, Flashes Per Second 0.4, Blink Min Alpha 0.75,\n")
            .Append("  Alarm Line: Min Alpha 0.85, 1.6 blinks per second, orange <-> dark red #7A0804,\n")
            .Append("  Tints = the ESCAPE text (size 60, spacing 4), its lines and squares\n")
            .Append("- SET ").Append(Path.GetFileName(EscapeGlowPath)).Append(": black outline 0.18 + soft black halo (underlay)\n")
            .Append("- KEEP Hold Time, Skip After, Bell, Bell Rings, the input actions\n")
            .Append("\nTexts: ").Append(string.Join(" | ", texts)).Append("\n")
            .Append("\nCtrl+Z undoes the scene part. Save the scene after (Ctrl+S).");

        if (ask && !EditorUtility.DisplayDialog(Title, list.ToString(), "Build", "Cancel"))
            return;

        if (!ask) Debug.Log(Title + " (confirmed by the user in the chat):\n" + list);

        // ---- assets ----
        EnsureFolder(MaterialFolder);

        TMP_FontAsset medium = makeMedium ? MakeFont(MediumTtf, MediumPath) : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MediumPath);
        TMP_FontAsset bold = makeBold ? MakeFont(BoldTtf, BoldPath) : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldPath);

        if (medium == null) medium = semiBold;   // never stop half way: fall back to SemiBold and say it
        if (bold == null) bold = semiBold;

        Material titleGlow = GetOrMakeGlow(semiBold, TitleGlowPath, new Color(1f, 0.32f, 0.02f, 0.3f), 0.1f, 0.45f);
        Material textGlow = GetOrMakeGlow(medium, TextGlowPath, new Color(0f, 0f, 0f, 0.6f), 0.15f, 0.35f);
        Material escapeGlow = GetOrMakeGlow(bold, EscapeGlowPath, new Color(0f, 0f, 0f, 0.6f), 0.2f, 0.4f);
        ApplyEscapeOutline(escapeGlow);

        Material grid = keptGrid;
        if (grid == null)
        {
            grid = AssetDatabase.LoadAssetAtPath<Material>(GridMaterialPath);
            if (grid == null)
            {
                grid = new Material(gridShader) { name = Path.GetFileNameWithoutExtension(GridMaterialPath) };
                AssetDatabase.CreateAsset(grid, GridMaterialPath);
            }
        }

        if (grid.HasProperty("_BgAlpha"))
        {
            grid.SetFloat("_BgAlpha", 1f);
            EditorUtility.SetDirty(grid);
        }

        AssetDatabase.SaveAssets();

        // ---- scene ----
        Undo.SetCurrentGroupName(Title);
        int undoGroup = Undo.GetCurrentGroup();

        foreach (Transform child in children)
            Undo.DestroyObjectImmediate(child.gameObject);

        if (rootImage != null)
        {
            Undo.RecordObject(rootImage, Title);
            rootImage.enabled = false;
        }

        Transform root = card.transform;

        // the dark layer around the card
        RectTransform backdropRect = NewChild(root, "Backdrop");
        Stretch(backdropRect);
        Image backdropImage = Undo.AddComponent<Image>(backdropRect.gameObject);
        backdropImage.sprite = null;
        backdropImage.color = Color.black;
        backdropImage.raycastTarget = false;
        CanvasGroup backdrop = Undo.AddComponent<CanvasGroup>(backdropRect.gameObject);
        backdrop.alpha = BackdropAlpha;
        NoInput(backdrop);

        // the card in the middle
        RectTransform panel = NewChild(root, "Panel");
        Centered(panel, Vector2.zero, PanelSize);
        root = panel;

        // background
        RectTransform bgRect = NewChild(root, "Background");
        Stretch(bgRect);
        Image bg = Undo.AddComponent<Image>(bgRect.gameObject);
        bg.sprite = null;
        bg.color = Color.white;
        bg.material = grid;
        bg.raycastTarget = false;

        // texts that blink softly
        RectTransform textsRect = NewChild(root, "Texts");
        Stretch(textsRect);
        CanvasGroup textsGroup = Undo.AddComponent<CanvasGroup>(textsRect.gameObject);
        NoInput(textsGroup);

        MakeText(textsRect, LineNames[0], texts[0], medium, textGlow, 42f, White, SystemY, 4f);
        MakeLine(textsRect, "SystemLineLeft", -510f, -250f, SystemY, 2f, LineRed);
        MakeLine(textsRect, "SystemLineRight", 250f, 510f, SystemY, 2f, LineRed);
        MakeText(textsRect, LineNames[1], texts[1], semiBold, titleGlow, 150f, Orange, TitleY, 2f);
        MakeText(textsRect, LineNames[2], texts[2], medium, textGlow, 50f, White, SubY, 1f);
        MakeLine(textsRect, "Divider", -470f, 470f, DividerY, 2f, DividerRed);
        MakeSquare(textsRect, "DividerSquare", 0f, DividerY, 10f, LineRed);

        // the alarm line that blinks hard
        RectTransform alarmRect = NewChild(root, "AlarmLine");
        Stretch(alarmRect);
        CanvasGroup alarmGroup = Undo.AddComponent<CanvasGroup>(alarmRect.gameObject);
        NoInput(alarmGroup);

        Graphic[] alarmTints =
        {
            MakeText(alarmRect, LineNames[3], texts[3], bold, escapeGlow, 60f, Orange, EscapeY, 4f),
            MakeLine(alarmRect, "EscapeLineLeft", -740f, -550f, EscapeY, 2f, LineRed),
            MakeLine(alarmRect, "EscapeLineRight", 550f, 740f, EscapeY, 2f, LineRed),
            MakeSquare(alarmRect, "EscapeSquareLeft", -550f, EscapeY, 8f, LineRed),
            MakeSquare(alarmRect, "EscapeSquareRight", 550f, EscapeY, 8f, LineRed)
        };

        // the card slots
        Undo.RecordObject(card, Title);
        card.Show = SystemAlertCard.ShowMode.OnFirstMove;
        card.OpenTime = 0.35f;
        card.Panel = panel;
        card.Backdrop = backdrop;
        card.Background = bg;
        card.BlinkGroup = textsGroup;
        card.Pulse = SystemAlertCard.PulseShape.Breathe;
        card.FlashesPerSecond = 0.4f;
        card.BlinkMinAlpha = 0.75f;
        card.FlashGroup = null;
        card.AlarmLine = alarmGroup;
        card.BlinkAlarmLine = true;
        card.AlarmLineMinAlpha = 0.85f;
        card.AlarmLineBlinksPerSecond = 1.6f;
        card.AlarmLineColorA = Orange;
        card.AlarmLineColorB = DarkRed;
        card.AlarmLineTints = alarmTints;
        card.FadeTime = 0.8f;
        card.ShatterTime = 1.5f;
        card.ShatterSpeedUp = 6f;

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(card.gameObject.scene);
        Selection.activeGameObject = card.gameObject;

        string fontNote = (medium == semiBold || bold == semiBold)
            ? " (a Montserrat font asset could not be made: SemiBold used instead, see the guide)"
            : "";
        Debug.Log(Title + ": done in " + card.gameObject.scene.name + fontNote + ". Save the scene (Ctrl+S).");
    }

    // ---------------- assets ----------------

    // A TMP font asset with every letter of Characters baked in, then locked (static), like Montserrat_SemiBold_SDF.
    private static TMP_FontAsset MakeFont(string ttfPath, string assetPath)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (font == null) return null;

        // same settings as Montserrat_SemiBold_SDF: 64 pt, padding 10
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 64, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        if (asset == null) return null;

        asset.TryAddCharacters(Characters, out string missing);
        if (!string.IsNullOrEmpty(missing))
            Debug.LogWarning(Title + ": " + Path.GetFileName(assetPath) + " has no glyph for: " + missing);

        asset.name = Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(asset, assetPath);

        Texture2D atlas = asset.atlasTextures[0];
        atlas.name = asset.name + " Atlas";
        AssetDatabase.AddObjectToAsset(atlas, asset);

        asset.material.name = asset.name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);

        // locked: the letters above are all there is, nothing is generated in the WebGL build
        asset.atlasPopulationMode = AtlasPopulationMode.Static;

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(assetPath);

        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
    }

    // The cheap glow: the Mobile SDF shader with a soft Underlay right under the letters (no offset).
    private static Material GetOrMakeGlow(TMP_FontAsset font, string path, Color color, float dilate, float softness)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Material m = new Material(font.material);
        Shader mobile = Shader.Find(MobileSdfShader);
        if (mobile != null) m.shader = mobile;

        m.name = Path.GetFileNameWithoutExtension(path);
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", color);
        m.SetFloat("_UnderlayOffsetX", 0f);
        m.SetFloat("_UnderlayOffsetY", 0f);
        m.SetFloat("_UnderlayDilate", dilate);
        m.SetFloat("_UnderlaySoftness", softness);

        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // the ESCAPE line reads on any color: a black outline plus a soft black halo under it.
    // Applied on every build (this material is only used by the ESCAPE line).
    private static void ApplyEscapeOutline(Material m)
    {
        if (m == null) return;

        m.EnableKeyword("OUTLINE_ON");
        m.SetColor("_OutlineColor", Color.black);
        m.SetFloat("_OutlineWidth", 0.18f);

        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.6f));
        m.SetFloat("_UnderlayOffsetX", 0f);
        m.SetFloat("_UnderlayOffsetY", 0f);
        m.SetFloat("_UnderlayDilate", 0.2f);
        m.SetFloat("_UnderlaySoftness", 0.4f);

        EditorUtility.SetDirty(m);
    }

    private static void AppendKeep(StringBuilder list, string path, string what)
    {
        bool exists = AssetDatabase.LoadAssetAtPath<Material>(path) != null;
        list.Append(exists ? "- KEEP " : "- CREATE ").Append(path).Append(exists ? "\n" : " (" + what + ")\n");
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    // ---------------- scene objects ----------------

    private static RectTransform NewChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, Title);
        go.layer = parent.gameObject.layer;

        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Centered(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void NoInput(CanvasGroup group)
    {
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    private static Graphic MakeText(Transform parent, string name, string text, TMP_FontAsset font, Material material,
                                 float size, Color color, float y, float spacing)
    {
        RectTransform rt = NewChild(parent, name);
        Centered(rt, new Vector2(0f, y), new Vector2(1500f, size * 1.4f));

        TextMeshProUGUI t = Undo.AddComponent<TextMeshProUGUI>(rt.gameObject);
        t.font = font;
        if (material != null) t.fontSharedMaterial = material;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;   // the weight comes from the font itself (no fake bold)
        t.color = color;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static Graphic MakeLine(Transform parent, string name, float x0, float x1, float y, float thickness, Color color)
    {
        RectTransform rt = NewChild(parent, name);
        Centered(rt, new Vector2((x0 + x1) * 0.5f, y), new Vector2(Mathf.Abs(x1 - x0), thickness));

        Image img = Undo.AddComponent<Image>(rt.gameObject);
        img.sprite = null;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Graphic MakeSquare(Transform parent, string name, float x, float y, float size, Color color)
    {
        RectTransform rt = NewChild(parent, name);
        Centered(rt, new Vector2(x, y), new Vector2(size, size));

        Image img = Undo.AddComponent<Image>(rt.gameObject);
        img.sprite = null;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static void Tell(bool ask, string message)
    {
        if (ask) EditorUtility.DisplayDialog(Title, message, "OK");
        else Debug.LogWarning(Title + ": " + message);
    }
}