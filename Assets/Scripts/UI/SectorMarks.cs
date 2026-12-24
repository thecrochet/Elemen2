using UnityEngine;
using UnityEngine.UI;

// A small row of marks drawn by code (no picture): small PC chips for Chips, diamonds for Diamonds.
// The ones you have are solid, the missing ones are only an outline.
[RequireComponent(typeof(CanvasRenderer))]
public class SectorMarks : MaskableGraphic
{
    public enum MarkShape { Chip, Diamond, Square }

    public MarkShape Shape = MarkShape.Chip;
    [Range(1, 6)] public int Count = 3;
    [Range(0, 6)] public int Filled;

    [Tooltip("Width of one mark.")]
    [Min(2f)] public float Size = 20f;
    [Tooltip("From the middle of one mark to the next.")]
    [Min(2f)] public float Spacing = 30f;
    [Tooltip("Chip only: how far the pins stick out, as a part of the size.")]
    [Range(0f, 0.6f)] public float PinLength = 0.24f;
    [Tooltip("Chip only: thickness of a pin, as a part of the size.")]
    [Range(0.05f, 0.3f)] public float PinWidth = 0.15f;
    [Min(0.5f)] public float LineWidth = 2f;
    [Tooltip("Brightness of the missing marks.")]
    [Range(0f, 1f)] public float MissingAlpha = 0.45f;

    public void Set(int filled, Color tint)
    {
        Filled = filled;
        color = tint;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Color missing = color;
        missing.a *= MissingAlpha;

        for (int i = 0; i < Count; i++)
        {
            Vector2 center = new Vector2((i - (Count - 1) * 0.5f) * Spacing, 0f);
            bool full = i < Filled;

            // half size of the outside and of the hole (0 = no hole)
            float outside = (Shape == MarkShape.Chip ? ChipBody : Size) * 0.5f;
            float hole = full ? 0f : outside - LineWidth * (Shape == MarkShape.Diamond ? 1.414f : 1f);
            Color32 tint = full ? color : missing;
            if (Shape == MarkShape.Chip) DrawPins(vh, center, tint);
            Draw(vh, center, outside, Mathf.Max(0f, hole), tint);
        }
    }

    private void Draw(VertexHelper vh, Vector2 center, float outside, float hole, Color32 c)
    {
        int first = vh.currentVertCount;

        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = Corner(i);
            vh.AddVert(center + corner * outside, c, Vector4.zero);
            vh.AddVert(center + corner * hole, c, Vector4.zero);
        }

        for (int i = 0; i < 4; i++)
        {
            int a = first + i * 2;
            int b = first + (i + 1) % 4 * 2;
            vh.AddTriangle(a, b, b + 1);
            vh.AddTriangle(a, b + 1, a + 1);
        }
    }

    // the body is smaller than the mark, so the pins of two chips never touch
    private float ChipBody => Size * 1.15f / (1f + PinLength * 2f);

    // two pins on each side: a chip, close to a # sign
    private void DrawPins(VertexHelper vh, Vector2 center, Color32 c)
    {
        float body = ChipBody;
        float half = body * 0.5f;
        float length = body * PinLength;
        float width = body * PinWidth;
        float middle = half + length * 0.5f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int pin = -1; pin <= 1; pin += 2)
            {
                float along = pin * body * 0.24f;
                Box(vh, center + new Vector2(along, side * middle), width, length, c);
                Box(vh, center + new Vector2(side * middle, along), length, width, c);
            }
        }
    }

    private static void Box(VertexHelper vh, Vector2 middle, float width, float height, Color32 c)
    {
        int first = vh.currentVertCount;
        float x = width * 0.5f;
        float y = height * 0.5f;
        vh.AddVert(middle + new Vector2(-x, -y), c, Vector4.zero);
        vh.AddVert(middle + new Vector2(-x, y), c, Vector4.zero);
        vh.AddVert(middle + new Vector2(x, y), c, Vector4.zero);
        vh.AddVert(middle + new Vector2(x, -y), c, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }

    private Vector2 Corner(int i)
    {
        if (Shape == MarkShape.Diamond)
            return new Vector2(i == 1 ? 1f : (i == 3 ? -1f : 0f), i == 0 ? 1.15f : (i == 2 ? -1.15f : 0f));

        return new Vector2(i == 1 || i == 2 ? 1f : -1f, i < 2 ? 1f : -1f);
    }
}
