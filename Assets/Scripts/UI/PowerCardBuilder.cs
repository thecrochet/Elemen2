#if UNITY_EDITOR
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// GameObject > Elemento > UI > Power Card
//
// Builds the "NEW POWER" card system. It first shows a list of what it will make and asks.
// Anything that already exists is NEVER rebuilt (your edits are safe): delete a file to rebuild it.
//
//   Assets/Prefabs/UI/PowerCard/PowerCard.prefab        the card (Canvas + PowerCard script)
//   Assets/Prefabs/UI/PowerCard/Rig_IonSurge.prefab     the Ion Surge diagram (ball, wall, arcs, rings, crosshair, camera)
//   Assets/Prefabs/UI/PowerCard/RT_PowerDiagram.renderTexture
//   Assets/Prefabs/UI/PowerCard/Art/                    4 small textures (frame, white, dash, grid) + 6 materials
//                                                       + M_PC_Title (bevel + glow) if Archivo Black is found
//   Assets/Data/PowerCards/PowerCard_IonSurge.asset     the texts of the Ion Surge card (Base gate, 50 %)
//   + one PowerCard in the open scene (if it has none)
public static class PowerCardBuilder
{
    private const string Root = "Assets/Prefabs/UI/PowerCard";
    private const string ArtFolder = Root + "/Art";
    private const string DataFolder = "Assets/Data/PowerCards";

    private const string CardPath = Root + "/PowerCard.prefab";
    private const string RigPath = Root + "/Rig_IonSurge.prefab";
    private const string RtPath = Root + "/RT_PowerDiagram.renderTexture";
    private const string DataPath = DataFolder + "/PowerCard_IonSurge.asset";

    // colours of the reference
    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 0.85f);
    private static readonly Color CyanLine = new Color(0.561f, 0.89f, 1f, 0.45f);
    private static readonly Color Gold = new Color(1f, 0.851f, 0.4f, 1f);
    private static readonly Color BodyColour = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color PanelColour = new Color(0.024f, 0.043f, 0.063f, 0.95f);

    private static TMP_FontAsset _title, _body, _mono;

    [MenuItem("GameObject/Elemento/UI/Power Card", false, 40)]
    private static void Build()
    {
        FindFonts();

        bool hasCard = File.Exists(CardPath);
        bool hasRig = File.Exists(RigPath);
        bool hasRt = File.Exists(RtPath);
        bool hasData = File.Exists(DataPath);
        bool inScene = Object.FindFirstObjectByType<PowerCard>(FindObjectsInactive.Include) != null;

        StringBuilder what = new StringBuilder();
        what.AppendLine(Line(hasCard, "PowerCard.prefab (the card canvas + script)"));
        what.AppendLine(Line(hasRig, "Rig_IonSurge.prefab (ball, wall, 4 arcs, 2 rings, crosshair, labels, camera)"));
        what.AppendLine(Line(hasRt, "RT_PowerDiagram (960 x 640 Render Texture)"));
        what.AppendLine(Line(File.Exists(ArtFolder + "/M_PC_Grid.mat"), "Art: 4 textures + 6 materials (+ title bevel/glow material)"));
        what.AppendLine(Line(hasData, "PowerCard_IonSurge data (Base gate, fixed 50 %)"));
        what.AppendLine(Line(inScene, "a PowerCard object in this scene"));
        what.AppendLine();
        what.AppendLine("Fonts found:");
        what.AppendLine("  Title (Archivo Black): " + (_title != null ? _title.name : "NOT FOUND"));
        what.AppendLine("  Body (Rajdhani SemiBold): " + (_body != null ? _body.name : "NOT FOUND"));
        what.AppendLine("  Mono (Share Tech Mono): " + (_mono != null ? _mono.name : "NOT FOUND"));
        what.AppendLine();
        what.AppendLine("Things already there are skipped, never replaced. Missing fonts can be dragged into the PowerCard later.");

        if (!EditorUtility.DisplayDialog("Build the Power Card?", what.ToString(), "Build", "Cancel")) return;

        CreateFolder(Root);
        CreateFolder(ArtFolder);
        CreateFolder(DataFolder);

        Art art = MakeArt();

        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RtPath);
        if (rt == null)
        {
            rt = new RenderTexture(960, 640, 16, RenderTextureFormat.DefaultHDR) { name = "RT_PowerDiagram", antiAliasing = 2 };
            AssetDatabase.CreateAsset(rt, RtPath);
        }

        PowerDiagramRig rig = hasRig ? AssetDatabase.LoadAssetAtPath<PowerDiagramRig>(RigPath) : MakeRig(art);

        PowerCardData data = AssetDatabase.LoadAssetAtPath<PowerCardData>(DataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<PowerCardData>();
            data.Element = PowerUpType.None;
            data.UseFixedCharge = true;
            data.FixedCharge = 50;
            data.DiagramRig = rig;
            AssetDatabase.CreateAsset(data, DataPath);
        }

        GameObject cardPrefab = hasCard ? AssetDatabase.LoadAssetAtPath<GameObject>(CardPath) : MakeCard(art, rt, data);

        AssetDatabase.SaveAssets();

        if (!inScene && cardPrefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab);
            Undo.RegisterCreatedObjectUndo(instance, "Create Power Card");
            EditorSceneManager.MarkSceneDirty(instance.scene);
            Selection.activeGameObject = instance;
        }

        Debug.Log("Power Card built. Prefabs in " + Root + ", data in " + DataFolder + ".");
    }

    private static string Line(bool exists, string text)
    {
        return (exists ? "  (already there) " : "  + ") + text;
    }

    private static void CreateFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        CreateFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------
    // FONTS (searched by name in the whole project)
    // ------------------------------------------------------------------
    private static void FindFonts()
    {
        _title = _body = _mono = null;

        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font == null) continue;

            string name = font.name.ToLowerInvariant().Replace(" ", "").Replace("-", "").Replace("_", "");

            if (name.Contains("archivo") && name.Contains("black")) _title = font;
            else if (name.Contains("rajdhani") && (_body == null || name.Contains("semibold"))) _body = font;
            else if (name.Contains("sharetech")) _mono = font;
        }
    }

    // ------------------------------------------------------------------
    // ART: textures + materials
    // ------------------------------------------------------------------
    private struct Art
    {
        public Sprite Frame, White;
        public Material LineGold, LineCyan, LineCyanDash, Ball, Grid, Wall, Title;
    }

    private static Art MakeArt()
    {
        Art art = new Art();

        // 16 x 16, 2 px border: a sliced frame for every box of the card
        art.Frame = MakeSprite("T_PC_Frame", 16, 16, (x, y) =>
            x < 2 || y < 2 || x > 13 || y > 13 ? Color.white : Color.clear, new Vector4(3, 3, 3, 3));

        art.White = MakeSprite("T_PC_White", 4, 4, (x, y) => Color.white, Vector4.zero);

        Texture2D dash = MakeTexture("T_PC_Dash", 16, 4, (x, y) => x < 9 ? Color.white : Color.clear);

        Color dark = new Color(0.024f, 0.043f, 0.063f, 1f);
        Color line = new Color(0.07f, 0.19f, 0.24f, 1f);
        Texture2D grid = MakeTexture("T_PC_Grid", 64, 64, (x, y) => x == 0 || y == 0 ? line : dark);

        Shader lineShader = Shader.Find("Sprites/Default");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");

        art.LineGold = MakeMaterial("M_PC_LineGold", lineShader, m => m.color = new Color(3f, 2.4f, 0.9f, 1f));
        art.LineCyan = MakeMaterial("M_PC_LineCyan", lineShader, m => m.color = new Color(1f, 2.2f, 2.8f, 1f));
        art.LineCyanDash = MakeMaterial("M_PC_LineCyanDash", lineShader, m =>
        {
            m.mainTexture = dash;
            m.color = new Color(0.8f, 1.8f, 2.3f, 0.9f);
        });
        art.Ball = MakeMaterial("M_PC_Ball", unlit, m => m.SetColor("_BaseColor", new Color(4f, 3f, 1.1f, 1f)));
        art.Grid = MakeMaterial("M_PC_Grid", unlit, m =>
        {
            m.SetTexture("_BaseMap", grid);
            m.SetTextureScale("_BaseMap", new Vector2(15f, 10f));
        });
        art.Wall = MakeMaterial("M_PC_Wall", unlit, m =>
        {
            m.SetTexture("_BaseMap", grid);
            m.SetTextureScale("_BaseMap", new Vector2(2f, 12f));
            m.SetColor("_BaseColor", new Color(1.6f, 2.6f, 3.2f, 1f));
        });

        if (_title != null)
        {
            string path = ArtFolder + "/M_PC_Title.mat";
            art.Title = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (art.Title == null)
            {
                // a copy of the font's own material (same atlas), with the reference's bevel + glow
                art.Title = new Material(_title.material) { name = "M_PC_Title" };
                Shader full = Shader.Find("TextMeshPro/Distance Field");
                if (full != null) art.Title.shader = full;

                art.Title.SetColor("_FaceColor", new Color(1f, 0.973f, 0.839f, 1f));   // #FFF8D6

                art.Title.EnableKeyword("BEVEL_ON");
                art.Title.SetFloat("_Bevel", 0.6f);
                art.Title.SetFloat("_BevelOffset", 0f);
                art.Title.SetFloat("_BevelWidth", 0.12f);
                art.Title.SetFloat("_BevelClamp", 0f);
                art.Title.SetFloat("_BevelRoundness", 0.2f);

                art.Title.EnableKeyword("GLOW_ON");
                art.Title.SetColor("_GlowColor", new Color(1f, 0.914f, 0.478f, 0.6f)); // #FFE97A 60 %
                art.Title.SetFloat("_GlowOffset", 0f);
                art.Title.SetFloat("_GlowInner", 0.05f);
                art.Title.SetFloat("_GlowOuter", 0.35f);
                art.Title.SetFloat("_GlowPower", 0.75f);

                AssetDatabase.CreateAsset(art.Title, path);
            }
        }

        return art;
    }

    private static Texture2D MakeTexture(string name, int w, int h, System.Func<int, int, Color> pixel)
    {
        string path = ArtFolder + "/" + name + ".png";

        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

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

    private static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> pixel, Vector4 border)
    {
        string path = ArtFolder + "/" + name + ".png";

        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Material MakeMaterial(string name, Shader shader, System.Action<Material> setup)
    {
        string path = ArtFolder + "/" + name + ".mat";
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

    // ------------------------------------------------------------------
    // THE ION SURGE RIG (a small 3D scene, units: the ball is about 1)
    // camera: orthographic size 3.2 for a 960 x 640 texture = x from -4.8 to 4.8, y from -3.2 to 3.2
    // ------------------------------------------------------------------
    private static PowerDiagramRig MakeRig(Art art)
    {
        GameObject root = new GameObject("Rig_IonSurge");
        PowerDiagramRig rig = root.AddComponent<PowerDiagramRig>();

        // camera
        GameObject camObject = new GameObject("DiagramCamera");
        camObject.transform.SetParent(root.transform, false);
        camObject.transform.localPosition = new Vector3(0f, 0f, -10f);
        Camera cam = camObject.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 3.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.016f, 0.031f, 0.047f, 1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 30f;
        cam.allowHDR = true;
        cam.enabled = false;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;   // bloom from your global volume
        rig.DiagramCamera = cam;

        // blueprint grid behind everything
        Primitive(PrimitiveType.Quad, "GridBackdrop", root.transform, new Vector3(0f, 0f, 5f), new Vector3(10f, 6.8f, 1f), art.Grid);

        // ball
        GameObject ball = Primitive(PrimitiveType.Sphere, "Ball (swap for your ball)", root.transform,
            new Vector3(-2.7f, -1.4f, 0f), Vector3.one * 0.9f, art.Ball);

        // rings around the ball
        GameObject inner = Empty("RingInner", root.transform, ball.transform.localPosition);
        Line(inner.transform, "Circle", Circle(0.75f, 48), true, 0.035f, art.LineGold);
        Line(inner.transform, "Tick", new[] { new Vector3(0.62f, 0f, 0f), new Vector3(0.9f, 0f, 0f) }, false, 0.03f, art.LineGold);
        DiagramSpinner innerSpin = inner.AddComponent<DiagramSpinner>();
        innerSpin.DegreesPerSecond = 70f;
        innerSpin.PulseAmount = 0.04f;

        GameObject outer = Empty("RingOuter", root.transform, ball.transform.localPosition);
        Line(outer.transform, "Circle", Circle(1.1f, 64), true, 0.025f, art.LineCyanDash).textureMode = LineTextureMode.Tile;
        Transform jump = Label(outer.transform, "Label_JUMP", "JUMP", Polar(1.45f, 55f), 2f, TextAlignmentOptions.Center).transform;
        Transform charge = Label(outer.transform, "Label_CHARGE", "CHARGE", Polar(1.5f, -35f), 2f, TextAlignmentOptions.Center).transform;
        DiagramSpinner outerSpin = outer.AddComponent<DiagramSpinner>();
        outerSpin.DegreesPerSecond = -18f;
        outerSpin.KeepUpright = new[] { jump, charge };

        // wall (the block is the part to swap for a prop)
        GameObject wall = Empty("Wall", root.transform, new Vector3(2.9f, 0f, 0f));
        Primitive(PrimitiveType.Cube, "Block (swap for a prop)", wall.transform, Vector3.zero, new Vector3(0.9f, 6f, 0.9f), art.Wall);
        Line(wall.transform, "Outline", new[]
        {
            new Vector3(-0.45f, -3f, -0.46f), new Vector3(-0.45f, 3f, -0.46f),
            new Vector3(0.45f, 3f, -0.46f), new Vector3(0.45f, -3f, -0.46f),
        }, true, 0.025f, art.LineCyan);

        // where the arcs land on the wall face
        float face = 2.9f - 0.45f - 0.03f;
        float[] heights = { 2.1f, 1.4f, 0.7f, -0.1f };
        float[] bends = { 1.7f, 1.35f, 1.0f, 0.85f };
        Transform[] hits = new Transform[heights.Length];

        for (int i = 0; i < heights.Length; i++)
        {
            hits[i] = Empty("Hit_" + (i + 1), root.transform, new Vector3(face, heights[i], 0f)).transform;

            bool solid = i == heights.Length - 1;
            GameObject arcObject = new GameObject(solid ? "Arc_Main" : "Arc_" + (i + 1));
            arcObject.transform.SetParent(root.transform, false);

            LineRenderer lr = SetupLine(arcObject.AddComponent<LineRenderer>(), solid ? 0.045f : 0.025f, solid ? art.LineGold : art.LineCyanDash);
            lr.textureMode = LineTextureMode.Tile;
            lr.useWorldSpace = true;

            GameObject head = Empty("Head", arcObject.transform, Vector3.zero);
            float size = solid ? 0.2f : 0.13f;
            Line(head.transform, "Chevron", new[]
            {
                new Vector3(-size, size * 0.7f, 0f), Vector3.zero, new Vector3(-size, -size * 0.7f, 0f),
            }, false, solid ? 0.045f : 0.03f, solid ? art.LineGold : art.LineCyan);

            DiagramArc arc = arcObject.AddComponent<DiagramArc>();
            arc.From = ball.transform;
            arc.To = hits[i];
            arc.Height = bends[i];
            arc.Delay = i * 0.2f;
            arc.DrawTime = solid ? 0.8f : 0.6f;
            arc.HoldTime = solid ? 1.2f : 1.4f;
            arc.ArrowHead = head.transform;
        }

        // labels
        Label(root.transform, "Label_Ball", "BALL // NEUTRON CORE", new Vector3(-3.5f, 0.2f, 0f), 2.2f, TextAlignmentOptions.Left);
        Label(root.transform, "Label_WallContact", "WALL CONTACT", new Vector3(0.6f, 2.75f, 0f), 2.2f, TextAlignmentOptions.Left);
        Line(root.transform, "Leader_WallContact", new[] { new Vector3(1.9f, 2.6f, 0f), new Vector3(face, hits[0].localPosition.y + 0.05f, 0f) },
            false, 0.02f, art.LineCyan);
        GameObject side = Label(root.transform, "Label_WallSurface", "WALL // SURFACE", new Vector3(3.65f, 0f, 0f), 2.2f, TextAlignmentOptions.Center);
        side.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // crosshair that scans the drawing
        GameObject cross = Empty("Crosshair", root.transform, ball.transform.localPosition);
        Line(cross.transform, "Ring", Circle(0.2f, 24), true, 0.02f, art.LineCyan);
        Line(cross.transform, "H", new[] { new Vector3(-0.32f, 0f, -0.1f), new Vector3(0.32f, 0f, -0.1f) }, false, 0.02f, art.LineCyan);
        Line(cross.transform, "V", new[] { new Vector3(0f, -0.32f, -0.1f), new Vector3(0f, 0.32f, -0.1f) }, false, 0.02f, art.LineCyan);
        DiagramCrosshair crosshair = cross.AddComponent<DiagramCrosshair>();
        crosshair.Points = new[]
        {
            Empty("Scan_1", root.transform, new Vector3(-2.7f, -1.4f, -1f)).transform,
            Empty("Scan_2", root.transform, new Vector3(-0.2f, 1.8f, -1f)).transform,
            Empty("Scan_3", root.transform, new Vector3(face, -0.1f, -1f)).transform,
            Empty("Scan_4", root.transform, new Vector3(-1.2f, -2.4f, -1f)).transform,
        };

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, RigPath);
        Object.DestroyImmediate(root);

        return saved.GetComponent<PowerDiagramRig>();
    }

    private static Vector3 Polar(float radius, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(r) * radius, Mathf.Sin(r) * radius, 0f);
    }

    private static Vector3[] Circle(float radius, int count)
    {
        Vector3[] points = new Vector3[count];
        for (int i = 0; i < count; i++)
            points[i] = Polar(radius, i * 360f / count);
        return points;
    }

    private static GameObject Empty(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go;
    }

    private static LineRenderer Line(Transform parent, string name, Vector3[] points, bool loop, float width, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        LineRenderer lr = SetupLine(go.AddComponent<LineRenderer>(), width, material);
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.positionCount = points.Length;
        lr.SetPositions(points);
        return lr;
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

    private static GameObject Label(Transform parent, string name, string text, Vector3 position, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(position.x, position.y, -0.5f);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (_mono != null) tmp.font = _mono;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = Cyan;
        tmp.alignment = align;
        tmp.characterSpacing = 8f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
        tmp.rectTransform.pivot = align == TextAlignmentOptions.Left ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
        tmp.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ------------------------------------------------------------------
    // THE CARD (Canvas 1920 x 1080)
    // ------------------------------------------------------------------
    private static GameObject MakeCard(Art art, RenderTexture rt, PowerCardData data)
    {
        GameObject root = new GameObject("PowerCard");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        PowerCard card = root.AddComponent<PowerCard>();
        card.Cards = new[] { data };
        card.DiagramTexture = rt;
        card.TitleFont = _title;
        card.TitleMaterial = art.Title;
        card.BodyFont = _body;
        card.MonoFont = _mono;

        // everything that shows/hides
        RectTransform cardRect = Ui("Card", root.transform);
        Stretch(cardRect);
        card.CardGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
        card.CardGroup.interactable = false;
        card.CardGroup.blocksRaycasts = false;

        Image dim = Ui("Dim", cardRect).gameObject.AddComponent<Image>();
        Stretch(dim.rectTransform);
        dim.color = new Color(0f, 0f, 0f, 0.72f);

        RectTransform frame = Ui("Frame", cardRect);
        Place(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 920f));
        frame.gameObject.AddComponent<Image>().color = PanelColour;
        Border(frame, art, CyanLine);
        Corners(frame, art);

        // header
        card.LabCodeText = Text(frame, "LabCode", "LAB // ARCADE_02", 22f, Cyan, TextAlignmentOptions.Left, 8f, TL(40, -28, 600, 30));
        card.FileCodeText = Text(frame, "FileCode", "FILE: PW-01 / UNSTABLE", 22f, Cyan, TextAlignmentOptions.Right, 8f, TR(-40, -28, 600, 30));

        RectTransform titleRow = Ui("TitleRow", frame);
        Place(titleRow, new Vector2(0.5f, 1f), new Vector2(0f, -125f), new Vector2(1500f, 120f));
        HorizontalLayoutGroup titleLayout = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        titleLayout.childAlignment = TextAnchor.MiddleCenter;
        titleLayout.spacing = 28f;
        titleLayout.childControlWidth = titleLayout.childControlHeight = true;
        titleLayout.childForceExpandWidth = titleLayout.childForceExpandHeight = false;

        card.TitleText = Text(titleRow, "Title", "ION SURGE", 96f, Color.white, TextAlignmentOptions.Center, -0.5f, null);
        card.SubtitleText = Text(titleRow, "Subtitle", "// NEW POWER", 66f, BodyColour, TextAlignmentOptions.Center, 20f, null);

        Bar(frame, art, "RuleTop", TL(40, -195, 1520, 2), CyanLine);

        // left: diagram
        card.FigureText = Text(frame, "Figure", "FIG.01 — POWER DIAGRAM", 22f, Cyan, TextAlignmentOptions.Left, 8f, TL(60, -222, 700, 30));
        RawImage diagram = Ui("Diagram", frame).gameObject.AddComponent<RawImage>();
        SetRect(diagram.rectTransform, TL(40, -262, 760, 507));
        diagram.texture = rt;
        Border(diagram.rectTransform, art, new Color(0.561f, 0.89f, 1f, 0.25f));
        card.DiagramImage = diagram;

        Bar(frame, art, "RuleMiddle", TL(830, -222, 2, 560), CyanLine);

        // right: data / status
        TMP_Text dataTitle = Text(frame, "DataTitle", "DATA // STATUS", 30f, Cyan, TextAlignmentOptions.Left, 12f, TL(870, -218, 650, 40));

        RectTransform panel = Ui("StatusPanel", frame);
        SetRect(panel, TL(870, -268, 690, 370));
        panel.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.075f, 0.1f, 0.85f);
        Border(panel, art, new Color(0.561f, 0.89f, 1f, 0.3f));

        card.ChargeLabelText = Text(panel, "ChargeLabel", "NEUTRON CHARGE", 34f, BodyColour, TextAlignmentOptions.Left, 12f, TL(30, -28, 420, 50));
        card.ChargePercentText = Text(panel, "ChargePercent", "0%", 64f, Gold, TextAlignmentOptions.Right, 2f, TR(-30, -14, 220, 76));

        Image barBack = Bar(panel, art, "ChargeBarBack", TL(30, -104, 630, 14), new Color(1f, 0.851f, 0.4f, 0.15f));
        Image fill = Ui("ChargeFill", barBack.rectTransform).gameObject.AddComponent<Image>();
        Stretch(fill.rectTransform);
        fill.sprite = art.White;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.5f;
        fill.color = Gold;
        card.ChargeFill = fill;

        Bar(panel, art, "RuleCharge", TL(30, -140, 630, 1), new Color(0.561f, 0.89f, 1f, 0.2f));

        RectTransform rows = Ui("StatusRows", panel);
        SetRect(rows, TL(30, -158, 630, 200));
        VerticalLayoutGroup rowLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.spacing = 16f;
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;
        card.StatusRoot = rows;
        card.RowTemplate = MakeRow(rows, art);

        // note
        RectTransform note = Ui("NoteBox", frame);
        SetRect(note, TL(870, -660, 690, 110));
        Border(note, art, new Color(0.561f, 0.89f, 1f, 0.3f));
        TMP_Text noteTitle = Text(note, "NoteTitle", "NOTE", 18f, Cyan, TextAlignmentOptions.Left, 8f, TL(22, -12, 200, 24));
        card.NoteText = Text(note, "Note", "Maintains charge on conductive surfaces.", 24f, Cyan, TextAlignmentOptions.TopLeft, 4f, TL(48, -44, 620, 56));
        card.NoteText.textWrappingMode = TextWrappingModes.Normal;

        Bar(frame, art, "RuleBottom", TL(40, -785, 1520, 2), CyanLine);

        // bottom: control hint
        RectTransform hint = Ui("HintBox", frame);
        Place(hint, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(400f, 76f));
        hint.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.075f, 0.1f, 0.9f);
        Border(hint, art, new Color(0.561f, 0.89f, 1f, 0.6f));
        HorizontalLayoutGroup hintLayout = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
        hintLayout.padding = new RectOffset(32, 32, 10, 10);
        hintLayout.spacing = 18f;
        hintLayout.childAlignment = TextAnchor.MiddleCenter;
        hintLayout.childControlWidth = hintLayout.childControlHeight = true;
        hintLayout.childForceExpandWidth = hintLayout.childForceExpandHeight = false;
        ContentSizeFitter hintFit = hint.gameObject.AddComponent<ContentSizeFitter>();
        hintFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        hintFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        card.HintRoot = hint;

        RectTransform key = Ui("KeyTemplate", hint);
        Image keyFrame = key.gameObject.AddComponent<Image>();
        keyFrame.sprite = art.Frame;
        keyFrame.type = Image.Type.Sliced;
        keyFrame.color = Cyan;
        HorizontalLayoutGroup keyLayout = key.gameObject.AddComponent<HorizontalLayoutGroup>();
        keyLayout.padding = new RectOffset(14, 14, 6, 6);
        keyLayout.childAlignment = TextAnchor.MiddleCenter;
        keyLayout.childControlWidth = keyLayout.childControlHeight = true;
        keyLayout.childForceExpandWidth = keyLayout.childForceExpandHeight = false;
        LayoutElement keySize = key.gameObject.AddComponent<LayoutElement>();
        keySize.minWidth = 56f;
        keySize.minHeight = 56f;
        Text(key, "Key", "A", 30f, BodyColour, TextAlignmentOptions.Center, 0f, null);
        card.KeyTemplate = key.gameObject;

        card.WordTemplate = Text(hint, "WordTemplate", "JUMP ON WALL", 36f, BodyColour, TextAlignmentOptions.Center, 8f, null);

        // footer
        TMP_Text footer = Text(frame, "Footer", "NEON ARCADE LAB — EXPERIMENTAL DIVISION", 18f, Cyan, TextAlignmentOptions.Left, 8f, BL(40, 22, 700, 26));
        card.ContinueText = Text(frame, "Continue", "JUMP TO CONTINUE", 24f, Cyan, TextAlignmentOptions.Right, 12f, BR(-40, 20, 500, 30));

        card.BodyTexts = new[] { dataTitle };
        card.MonoTexts = new[] { noteTitle, footer };

        card.ApplyFonts();   // so the prefab already shows your fonts
        cardRect.gameObject.SetActive(false);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, CardPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    private static PowerCardRow MakeRow(Transform parent, Art art)
    {
        RectTransform row = Ui("RowTemplate", parent);
        LayoutElement rowSize = row.gameObject.AddComponent<LayoutElement>();
        rowSize.preferredHeight = 52f;
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 18f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        PowerCardRow script = row.gameObject.AddComponent<PowerCardRow>();

        Image icon = Ui("Icon", row).gameObject.AddComponent<Image>();
        icon.sprite = art.Frame;
        icon.type = Image.Type.Sliced;
        LayoutElement iconSize = icon.gameObject.AddComponent<LayoutElement>();
        iconSize.preferredWidth = iconSize.minWidth = 16f;
        iconSize.preferredHeight = iconSize.minHeight = 16f;
        script.Icon = icon;

        script.Label = Text(row, "Label", "SURFACE ADHESION", 32f, Cyan, TextAlignmentOptions.Left, 12f, null);
        script.Label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        RectTransform badge = Ui("Badge", row);
        Image badgeFrame = badge.gameObject.AddComponent<Image>();
        badgeFrame.sprite = art.Frame;
        badgeFrame.type = Image.Type.Sliced;
        HorizontalLayoutGroup badgeLayout = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeLayout.padding = new RectOffset(16, 16, 4, 4);
        badgeLayout.childAlignment = TextAnchor.MiddleCenter;
        badgeLayout.childControlWidth = badgeLayout.childControlHeight = true;
        badgeLayout.childForceExpandWidth = badgeLayout.childForceExpandHeight = false;
        script.BadgeFrame = badgeFrame;
        script.Badge = Text(badge, "BadgeText", "ON", 20f, Cyan, TextAlignmentOptions.Center, 8f, null);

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

    private static RectTransform Ui(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void SetRect(RectTransform rect, R r)
    {
        rect.anchorMin = rect.anchorMax = r.Anchor;
        rect.pivot = r.Pivot;
        rect.anchoredPosition = r.Pos;
        rect.sizeDelta = r.Size;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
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

    // a thin frame drawn over a box (a child, so the box keeps its own fill)
    private static void Border(RectTransform box, Art art, Color colour)
    {
        Image border = Ui("Border", box).gameObject.AddComponent<Image>();
        Stretch(border.rectTransform);
        border.sprite = art.Frame;
        border.type = Image.Type.Sliced;
        border.color = colour;
        border.raycastTarget = false;
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
    }

    // the four bright L corners of the frame
    private static void Corners(RectTransform frame, Art art)
    {
        Color bright = new Color(0.561f, 0.89f, 1f, 1f);
        Vector2[] anchors = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };

        for (int i = 0; i < anchors.Length; i++)
        {
            Vector2 a = anchors[i];
            float sx = a.x == 0 ? 1f : -1f;
            float sy = a.y == 0 ? 1f : -1f;

            Bar(frame, art, "Corner" + i + "_H", new R { Anchor = a, Pivot = a, Pos = new Vector2(-6f * sx, -6f * sy), Size = new Vector2(48f, 3f) }, bright);
            Bar(frame, art, "Corner" + i + "_V", new R { Anchor = a, Pivot = a, Pos = new Vector2(-6f * sx, -6f * sy), Size = new Vector2(3f, 48f) }, bright);
        }
    }
}
#endif
