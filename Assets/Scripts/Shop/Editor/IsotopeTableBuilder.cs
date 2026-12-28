using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SkinShopBuilder;

// Makes the parts of the periodic table of the skins (IsotopeTable) and their photo place (IsotopesStage): the empty table,
// the squares of the skins, the card of the selected element, the cursor, the small balls and the big one.
// Called by IsotopesPageBuilder (the page ISOTOPES of the player menu).
public static class IsotopeTableBuilder
{
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";

    private const int ThumbSide = 6;                         // 6 x 6 = 36 small balls
    private const int CellCount = ThumbSide * ThumbSide;     // 17 skins today + 15 secret ones = 32
    private const float BigPicture = 294f;                   // on the card

    internal static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);        // #8FE3FF
    private static readonly Color CyanLine = new Color(0.561f, 0.89f, 1f, 0.42f);
    private static readonly Color CyanFaint = new Color(0.561f, 0.89f, 1f, 0.07f);
    internal static readonly Color Body = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color Dark = new Color(0.5f, 0.62f, 0.68f, 1f);

    // ------------------------------------------------------------------
    // THE PHOTO PLACE. Its children are made again, its values stay
    // ------------------------------------------------------------------
    public static void BuildStage(IsotopesStage stage)
    {
        Transform home = stage.transform;
        Remove(home, "Small");
        Remove(home, "Big");

        Material pieces = Load<Material>("Assets/ART/Materials/Hub/Shop/M_Shop_Pieces.mat");
        const float cell = IsotopesStage.PictureOverBall;

        Transform small = Empty("Small", home, Vector3.zero);
        stage.SmallBalls = new Renderer[CellCount];
        stage.Holes = new MeshFilter[CellCount];
        for (int i = 0; i < CellCount; i++)
        {
            // a 6 x 6 block, from the top left
            const float middle = (ThumbSide - 1) * 0.5f;
            Vector3 at = new Vector3((i % ThumbSide - middle) * cell, (middle - i / ThumbSide) * cell, 0f);
            stage.SmallBalls[i] = Primitive(PrimitiveType.Sphere, small, "Ball_" + (i + 1).ToString("00"), at, Vector3.one, null, false)
                .GetComponent<Renderer>();
            stage.SmallBalls[i].enabled = false;   // only visible while the picture is taken

            Transform holes = Empty("Holes", stage.SmallBalls[i].transform, Vector3.zero);
            stage.Holes[i] = holes.gameObject.AddComponent<MeshFilter>();
            MeshRenderer look = holes.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterial = pieces;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;
            look.enabled = false;
        }
        stage.SmallCamera = PhotoCamera(small, cell * ThumbSide * 0.5f);

        // far enough on the side: the two cameras never see each other's balls
        Transform big = Empty("Big", home, new Vector3(30f, 0f, 0f));
        stage.BigBall = Primitive(PrimitiveType.Sphere, big, "Ball", Vector3.zero, Vector3.one, null, false).GetComponent<MeshFilter>();
        stage.BigCamera = PhotoCamera(big, cell * 0.5f);

        stage.gameObject.SetActive(false);
    }

    private static Camera PhotoCamera(Transform parent, float halfSize)
    {
        Camera camera = Empty("Camera", parent, new Vector3(0f, 0f, -40f)).gameObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = halfSize;
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 50f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.enabled = false;

        UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = false;
        extra.renderShadows = false;
        extra.requiresColorOption = CameraOverrideOption.Off;
        extra.requiresDepthOption = CameraOverrideOption.Off;
        return camera;
    }

    // ------------------------------------------------------------------
    // THE CARD AND THE TABLE
    // ------------------------------------------------------------------
    // c = a RectTransform as big as the slate (1480 x 960). Positions are pixels from its top left.
    public static void BuildTable(IsotopeTable table, IsotopesPanel panel, RectTransform c)
    {
        TMP_FontAsset textFont = Load<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        TMP_FontAsset monoFont = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        Sprite frame = Load<Sprite>(CardArt + "T_PC_Frame.png");

        // the balls in the menu: in colour, and grey for a skin that is not bought
        table.ColourLook = Make("M_UI_Iso_Ball", () => new Material(Shader.Find("Elemento/UI/IsotopeBall")));
        table.GreyLook = Make("M_UI_Iso_BallGrey", () =>
        {
            Material m = new Material(Shader.Find("Elemento/UI/IsotopeBall"));
            m.SetFloat("_Grey", 1f);
            m.SetFloat("_Exposure", 0.55f);
            m.SetFloat("_HotWhite", 0f);
            return m;
        });

        // the card: the big ball between the symbol and the name
        Line(c, "Card", 44f, 170f, 324f, 532f, new Color(0.012f, 0.055f, 0.085f, 1f));
        RawImage preview = Centre("Card_Ball", c, new Vector2(206f, 406f), BigPicture).gameObject.AddComponent<RawImage>();
        preview.material = table.ColourLook;
        preview.raycastTarget = false;
        table.PreviewImage = preview;

        Box2(c, "Card_Frame", 44f, 170f, 324f, 532f, frame, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f));
        table.SymbolText = Label(c, "Symbol", "Xe", 68f, 178f, 210f, 104f, 104f, textFont, Color.white, TextAlignmentOptions.Left, 0f);
        table.SymbolText.enableAutoSizing = true;      // a long formula gets smaller
        table.SymbolText.fontSizeMin = 24f;
        table.SymbolText.fontSizeMax = 104f;
        table.NumberText = Label(c, "Number", "54", 254f, 186f, 90f, 44f, 38f, monoFont, Cyan, TextAlignmentOptions.Right, 0f);
        table.NameText = Label(c, "Name", "XENON", 68f, 542f, 276f, 44f, 36f, textFont, Color.white, TextAlignmentOptions.Left, 3f);
        table.NameText.enableAutoSizing = true;        // a long name too
        table.NameText.fontSizeMin = 20f;
        table.NameText.fontSizeMax = 36f;
        panel.StatusLabel = Label(c, "Status_Label", "STATUS", 68f, 588f, 120f, 30f, 18f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        table.StatusText = Label(c, "Status", "SYNTHESIZED", 164f, 588f, 180f, 30f, 18f, monoFont, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Status_Line", 68f, 619f, 276f, 1.5f, CyanLine);
        panel.PriceLabel = Label(c, "Price_Label", "DIAMONDS", 68f, 620f, 140f, 30f, 18f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        table.PriceText = Label(c, "Price", "-", 204f, 620f, 140f, 30f, 18f, monoFont, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Price_Line", 68f, 650f, 276f, 1.5f, CyanLine);

        // the table: the empty squares and their letters
        ShopTableGrid grid = Full("Table_Squares", c).gameObject.AddComponent<ShopTableGrid>();
        grid.TableStart = table.TableStart;
        grid.TableStep = table.TableStep;
        grid.SquareSize = table.SquareSize;
        grid.color = CyanFaint;
        grid.raycastTarget = false;

        RectTransform letters = Full("Table_Letters", c);
        for (int number = 1; number <= PeriodicTable.Last; number++)
        {
            if (!PeriodicTable.IsDrawn(number)) continue;
            Vector2Int place = PeriodicTable.Place(number);
            Label(letters, PeriodicTable.Symbol(number), PeriodicTable.Symbol(number),
                table.TableStart.x + place.x * table.TableStep, table.TableStart.y + place.y * table.TableStep,
                table.SquareSize, table.SquareSize, 20f, textFont, Dark, TextAlignmentOptions.Center, 0f);
        }

        // the row under the table
        panel.MysteryText = Label(c, "Mystery_Label", "UNDISCOVERED", 486f, 640f, 280f, 28f, 22f, textFont, Body, TextAlignmentOptions.Left, 2f);
        panel.MysteryHintText = Label(c, "Mystery_Hint", "BELOW FRANCIUM", 486f, 668f, 280f, 24f, 16f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        panel.MoleculeText = Label(c, "Molecule_Label", "MOLECULES", 805f, 640f, 170f, 28f, 22f, textFont, Body, TextAlignmentOptions.Left, 2f);
        panel.MoleculeHintText = Label(c, "Molecule_Hint", "ATOMS, TOGETHER", 805f, 668f, 170f, 24f, 16f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);

        // the squares of the skins: the script sends each one to its place when the page opens
        RectTransform squares = Full("Skins", c);
        table.Cells = new IsotopeTable.Cell[CellCount];
        for (int i = 0; i < CellCount; i++)
            table.Cells[i] = MakeCell(squares, i, table, textFont);

        table.Cursor = MakeCursor(c);
    }

    // The counter and its legend, in the empty middle of the table
    public static void BuildLegend(IsotopeTable table, IsotopesPanel panel, RectTransform c)
    {
        TMP_FontAsset monoFont = Load<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        panel.CountText = Label(c, "Count", "STABLE SAMPLES 5 / 16", 641f, 210f, 420f, 32f, 21f, monoFont, Cyan, TextAlignmentOptions.Left, 8f);

        LegendSquare(c, "Legend_Active", 641f, table.OwnedFill, table.WornBorder);
        panel.LegendActiveText = Label(c, "Legend_Active_Text", "ACTIVE", 670f, 248f, 90f, 28f, 17f, monoFont, table.WornBorder, TextAlignmentOptions.Left, 2f);
        LegendSquare(c, "Legend_Owned", 747f, table.OwnedFill, table.OwnedBorder);
        panel.LegendOwnedText = Label(c, "Legend_Owned_Text", "SYNTHESIZED", 776f, 248f, 130f, 28f, 17f, monoFont, Color.white, TextAlignmentOptions.Left, 2f);

        // a full disc: a ring without a hole
        ShopRing dot = At("Legend_Sale", c, 899f, 252f, 20f, 20f).gameObject.AddComponent<ShopRing>();
        dot.LineWidth = 10f;
        dot.Pieces = 1;
        dot.Filled = 1f;
        dot.color = new Color(0.33f, 0.38f, 0.41f, 1f);
        dot.raycastTarget = false;
        panel.LegendSaleText = Label(c, "Legend_Sale_Text", "UNSTABLE", 928f, 248f, 120f, 28f, 17f, monoFont, new Color(0.72f, 0.8f, 0.84f, 1f), TextAlignmentOptions.Left, 2f);
    }

    private static void LegendSquare(RectTransform c, string name, float x, Color fill, Color border)
    {
        Image square = Line(c, name, x, 252f, 20f, 20f, fill);
        Border(Full("Border", square.transform)).Set(border, 2.5f, 0f, 0f, Color.clear);
    }

    private static ShopDashes Border(RectTransform rect)
    {
        ShopDashes border = rect.gameObject.AddComponent<ShopDashes>();
        border.raycastTarget = false;
        return border;
    }

    private static IsotopeTable.Cell MakeCell(Transform parent, int i, IsotopeTable table, TMP_FontAsset textFont)
    {
        IsotopeTable.Cell cell = new IsotopeTable.Cell();
        cell.Root = At("Skin_" + (i + 1).ToString("00"), parent, 0f, 0f, table.SquareSize, table.SquareSize);

        cell.Fill = Full("Fill", cell.Root).gameObject.AddComponent<Image>();
        cell.Fill.raycastTarget = false;
        cell.Border = Border(Full("Border", cell.Root));

        cell.Thumb = At("Ball", cell.Root, 0f, 0f, 38f, 38f).gameObject.AddComponent<RawImage>();
        cell.Thumb.raycastTarget = false;

        TextMeshProUGUI letters = Full("Symbol", cell.Root).gameObject.AddComponent<TextMeshProUGUI>();
        if (textFont != null) letters.font = textFont;
        letters.margin = new Vector4(6f, 2f, 5f, 4f);
        letters.fontSize = 18f;
        letters.color = Color.white;
        letters.textWrappingMode = TextWrappingModes.NoWrap;
        letters.raycastTarget = false;
        cell.Symbol = letters;
        return cell;
    }

    // 4 white corners. They follow the size of their parent
    private static RectTransform MakeCursor(Transform c)
    {
        const float length = 16f, width = 4f;
        RectTransform cursor = At("Cursor", c, 0f, 0f, 68f, 68f);
        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = new Vector2(i % 2, i / 2);
            foreach (Vector2 size in new[] { new Vector2(length, width), new Vector2(width, length) })
            {
                RectTransform line = Ui("Corner", cursor);
                line.anchorMin = line.anchorMax = line.pivot = corner;
                line.anchoredPosition = Vector2.zero;
                line.sizeDelta = size;
                line.gameObject.AddComponent<Image>().raycastTarget = false;
            }
        }
        return cursor;
    }

    private static RectTransform Centre(string name, Transform parent, Vector2 centre, float size)
    {
        RectTransform rect = Ui(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(centre.x, -centre.y);
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }
}
