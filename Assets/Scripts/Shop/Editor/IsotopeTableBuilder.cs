using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SkinShopBuilder;

// Makes the parts of the periodic table of the skins (IsotopeTable): the empty table, the squares of the skins,
// the card of the selected element, and the small balls that are photographed for the squares.
// It was the menu of the skin shop. It is kept for the page ISOTOPES of the player menu: no menu calls it yet.
public static class IsotopeTableBuilder
{
    private const string Folder = "Assets/ART/Materials/Hub/Shop/";
    private const string CardArt = "Assets/Prefabs/UI/PowerCard/Art/";

    private const int ThumbSide = 6;                         // 6 x 6 = 36 small balls
    private const int CellCount = ThumbSide * ThumbSide;     // 16 skins today + 15 secret ones + the ultimate one = 32

    private static readonly Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);        // #8FE3FF
    private static readonly Color CyanLine = new Color(0.561f, 0.89f, 1f, 0.42f);
    private static readonly Color CyanFaint = new Color(0.561f, 0.89f, 1f, 0.18f);
    private static readonly Color Body = new Color(0.9f, 0.96f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.42f, 0.9f, 1f);

    // home = where the small balls stand: far from everything, they are only seen by their own camera
    public static void BuildThumbs(IsotopeTable table, Transform home)
    {
        Remove(home, "Thumbs");

        const float cell = 1.16f;
        Transform thumbs = Empty("Thumbs", home, new Vector3(0f, 40f, 0f));
        table.ThumbBalls = new Renderer[CellCount];

        for (int i = 0; i < CellCount; i++)
        {
            // a 6 x 6 block, from the top left
            const float middle = (ThumbSide - 1) * 0.5f;
            Vector3 at = new Vector3((i % ThumbSide - middle) * cell, (middle - i / ThumbSide) * cell, 0f);
            table.ThumbBalls[i] = Primitive(PrimitiveType.Sphere, thumbs, "Thumb_" + (i + 1).ToString("00"), at, Vector3.one, null, false)
                .GetComponent<Renderer>();
            table.ThumbBalls[i].enabled = false;   // only visible while the picture is taken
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
        table.ThumbCamera = camera;
    }

    // c = a RectTransform as big as the slate (1480 x 960). Positions are pixels from its top left.
    public static void BuildTable(IsotopeTable table, RectTransform c)
    {
        TMP_FontAsset textFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CardArt + "PC_Rajdhani_SemiBold_SDF.asset");
        TMP_FontAsset monoFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CardArt + "PC_ShareTechMono_SDF.asset");
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(CardArt + "T_PC_Frame.png");

        // the left tile (behind the ball)
        Line(c, "Tile", 44f, 170f, 324f, 532f, new Color(0.024f, 0.094f, 0.14f, 1f));

        // the big ball
        Vector2 centre = new Vector2(206f, 408f);
        RawImage preview = Centre("Preview", c, centre, 316f).gameObject.AddComponent<RawImage>();
        preview.material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "M_UI_Shop_Preview.mat");
        preview.raycastTarget = false;
        table.PreviewImage = preview;

        // the rings turn all the time: their own small Canvas, so the rest of the slate is not redrawn with them
        RectTransform rings = Full("Rings", c);
        rings.gameObject.AddComponent<Canvas>();
        Ring(rings, "Ring_Dashed", centre, 292f, 1.4f, 60, 0.5f, 6f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        Ring(rings, "Ring_Arcs", centre, 276f, 3.5f, 4, 0.55f, -18f, Pink);

        // left tile
        Box2(c, "Tile_Frame", 44f, 170f, 324f, 532f, frame, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f));
        table.SymbolText = Label(c, "Symbol", "Xe", 64f, 178f, 206f, 92f, 96f, textFont, Color.white, TextAlignmentOptions.Left, 0f);
        table.SymbolText.enableAutoSizing = true;      // a long formula gets smaller
        table.SymbolText.fontSizeMin = 24f;
        table.SymbolText.fontSizeMax = 96f;
        table.NumberText = Label(c, "Number", "54", 258f, 182f, 90f, 44f, 38f, monoFont, Cyan, TextAlignmentOptions.Right, 0f);
        table.NameText = Label(c, "Name", "XENON", 64f, 560f, 284f, 44f, 36f, textFont, Color.white, TextAlignmentOptions.Left, 3f);
        Label(c, "Status_Label", "STATUS", 64f, 612f, 120f, 30f, 18f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        table.StatusText = Label(c, "Status", "SYNTHESIZED", 164f, 612f, 184f, 30f, 18f, monoFont, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Status_Line", 64f, 642f, 284f, 1f, CyanLine);
        Label(c, "Price_Label", "DIAMONDS", 64f, 648f, 140f, 30f, 18f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        table.PriceText = Label(c, "Price", "-", 204f, 648f, 144f, 30f, 18f, monoFont, Body, TextAlignmentOptions.Right, 2f);
        Line(c, "Price_Line", 64f, 678f, 284f, 1f, CyanLine);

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
                table.SquareSize, table.SquareSize, 20f, textFont, new Color(0.5f, 0.62f, 0.68f, 1f), TextAlignmentOptions.Center, 0f);
        }

        // the row under the table
        Label(c, "Mystery_Label", "UNDISCOVERED", 486f, 640f, 280f, 28f, 22f, textFont, Body, TextAlignmentOptions.Left, 2f);
        Label(c, "Mystery_Hint", "BELOW FRANCIUM", 486f, 668f, 280f, 24f, 16f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);
        Label(c, "Molecule_Label", "MOLECULES", 800f, 640f, 170f, 28f, 22f, textFont, Body, TextAlignmentOptions.Left, 2f);
        Label(c, "Molecule_Hint", "ATOMS, TOGETHER", 800f, 668f, 176f, 24f, 16f, monoFont, Cyan, TextAlignmentOptions.Left, 2f);

        // the squares of the skins: the script sends each one to its place when the menu opens
        RectTransform squares = Full("Skins", c);
        table.Cells = new IsotopeTable.Cell[CellCount];
        for (int i = 0; i < CellCount; i++)
            table.Cells[i] = MakeCell(squares, i, table, textFont, frame);
    }

    private static IsotopeTable.Cell MakeCell(Transform parent, int i, IsotopeTable table, TMP_FontAsset textFont, Sprite frame)
    {
        IsotopeTable.Cell cell = new IsotopeTable.Cell();
        cell.Root = At("Skin_" + (i + 1).ToString("00"), parent, 0f, 0f, table.SquareSize, table.SquareSize);

        cell.Fill = Full("Fill", cell.Root).gameObject.AddComponent<Image>();
        cell.Fill.raycastTarget = false;

        cell.Thumb = At("Ball", cell.Root, 0f, 0f, 38f, 38f).gameObject.AddComponent<RawImage>();
        cell.Thumb.raycastTarget = false;

        TextMeshProUGUI letters = Full("Symbol", cell.Root).gameObject.AddComponent<TextMeshProUGUI>();
        if (textFont != null) letters.font = textFont;
        letters.margin = new Vector4(5f, 2f, 5f, 4f);
        letters.fontSize = 18f;
        letters.color = Color.white;
        letters.textWrappingMode = TextWrappingModes.NoWrap;
        letters.raycastTarget = false;
        cell.Symbol = letters;

        cell.Outline = Full("Outline", cell.Root).gameObject.AddComponent<Image>();
        cell.Outline.sprite = frame;
        cell.Outline.type = Image.Type.Sliced;
        cell.Outline.fillCenter = false;
        cell.Outline.raycastTarget = false;
        return cell;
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
}
