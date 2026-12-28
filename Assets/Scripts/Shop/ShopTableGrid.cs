using UnityEngine;
using UnityEngine.UI;

// The empty squares of the periodic table, drawn by code in one go (one object instead of about 90).
// Put it on a RectTransform as big as the slate. Same values as the "Places" of ShopTerminal.
[RequireComponent(typeof(CanvasRenderer))]
public class ShopTableGrid : MaskableGraphic
{
    [Tooltip("Hydrogen's square, from the top left.")]
    public Vector2 TableStart = new Vector2(402f, 210f);
    [Tooltip("From one square to the next.")]
    public float TableStep = 57.6f;
    public float SquareSize = 54f;
    [Min(0.5f)] public float LineWidth = 1f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect area = rectTransform.rect;
        float line = ShopDashes.OnePixel(canvas, LineWidth);

        for (int number = 1; number <= PeriodicTable.Last; number++)
        {
            if (!PeriodicTable.IsDrawn(number)) continue;

            Vector2Int place = PeriodicTable.Place(number);
            float x = area.xMin + TableStart.x + place.x * TableStep;
            float y = area.yMax - TableStart.y - place.y * TableStep;

            Quad(vh, x, y, SquareSize, line);
            Quad(vh, x, y - SquareSize + line, SquareSize, line);
            Quad(vh, x, y - line, line, SquareSize - line * 2f);
            Quad(vh, x + SquareSize - line, y - line, line, SquareSize - line * 2f);
        }
    }

    // x, y = the top left corner
    private void Quad(VertexHelper vh, float x, float y, float width, float height)
    {
        int first = vh.currentVertCount;
        vh.AddVert(new Vector3(x, y), color, Vector4.zero);
        vh.AddVert(new Vector3(x + width, y), color, Vector4.zero);
        vh.AddVert(new Vector3(x + width, y - height), color, Vector4.zero);
        vh.AddVert(new Vector3(x, y - height), color, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
