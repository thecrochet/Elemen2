using UnityEngine;
using UnityEngine.UI;

// The border of one square of the ISOTOPES page, drawn by code: a thin dashed line (for sale) or a full line (owned),
// with an optional soft light around it (worn). No picture needed, and always sharp, whatever the size of the square.
[RequireComponent(typeof(CanvasRenderer))]
public class ShopDashes : MaskableGraphic
{
    [Min(0.5f)] public float LineWidth = 1f;
    [Tooltip("Length of one dash (pixels). They are stretched a little, so that every side starts and ends with a dash.")]
    [Min(1f)] public float Dash = 4f;
    [Tooltip("Space between two dashes. 0 = a full line.")]
    [Min(0f)] public float Gap = 3f;
    [Tooltip("Pixels of soft light around the square. 0 = none.")]
    [Min(0f)] public float Glow = 0f;
    public Color GlowColor = new Color(1f, 0.4f, 0.9f, 0.7f);

    private float _width;   // the real width of the line

    // On a small screen a thin line would fall between two pixels and disappear: never thinner than one real pixel
    public static float OnePixel(Canvas canvas, float width)
    {
        return canvas != null && canvas.scaleFactor > 0f ? Mathf.Max(width, 1f / canvas.scaleFactor) : width;
    }

    public void Set(Color line, float lineWidth, float gap, float glow, Color glowColor)
    {
        color = line;
        LineWidth = lineWidth;
        Gap = gap;
        Glow = glow;
        GlowColor = glowColor;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float w = _width = OnePixel(canvas, LineWidth);

        if (Glow > 0f)
        {
            // two steps: the light falls quickly, then slowly
            Color strong = GlowColor * color.a, middle = strong, none = strong;
            strong.a = GlowColor.a * color.a;
            middle.a = strong.a * 0.35f;
            none.a = 0f;
            Ring(vh, r, 0f, Glow * 0.4f, strong, middle);
            Ring(vh, r, Glow * 0.4f, Glow, middle, none);
        }

        // top and bottom, then the two sides between them
        Side(vh, r.xMin, r.xMax, r.yMax - w, true);
        Side(vh, r.xMin, r.xMax, r.yMin, true);
        Side(vh, r.yMin + w, r.yMax - w, r.xMin, false);
        Side(vh, r.yMin + w, r.yMax - w, r.xMax - w, false);
    }

    private void Side(VertexHelper vh, float from, float to, float place, bool flat)
    {
        float length = to - from;
        if (length <= 0f) return;

        int count = Gap > 0f ? Mathf.Max(1, Mathf.RoundToInt((length + Gap) / (Dash + Gap))) : 1;
        float dash = (length - Gap * (count - 1)) / count;

        for (int i = 0; i < count; i++)
        {
            float a = from + i * (dash + Gap);
            Rect piece = flat ? new Rect(a, place, dash, _width) : new Rect(place, a, _width, dash);
            Quad(vh, new Vector2(piece.xMin, piece.yMin), new Vector2(piece.xMin, piece.yMax),
                 new Vector2(piece.xMax, piece.yMax), new Vector2(piece.xMax, piece.yMin), color, color, color, color);
        }
    }

    // the light between two distances from the square
    private static void Ring(VertexHelper vh, Rect r, float near, float far, Color nearColor, Color farColor)
    {
        for (int i = 0; i < 4; i++)
        {
            // each side, and the corner after it. "along" and "away" turn around the square
            Vector2 away = i == 0 ? Vector2.up : i == 1 ? Vector2.right : i == 2 ? Vector2.down : Vector2.left;
            Vector2 along = new Vector2(away.y, -away.x);
            Vector2 half = r.size * 0.5f;
            float reach = Mathf.Abs(Vector2.Dot(half, away)), side = Mathf.Abs(Vector2.Dot(half, along));

            Vector2 start = r.center + away * reach - along * side, end = r.center + away * reach + along * side;
            Quad(vh, start + away * near, start + away * far, end + away * far, end + away * near,
                 nearColor, farColor, farColor, nearColor);

            // a round corner, in 4 pieces
            const int pieces = 4;
            for (int p = 0; p < pieces; p++)
            {
                Vector2 a = Turn(away, along, p / (float)pieces), b = Turn(away, along, (p + 1) / (float)pieces);
                Quad(vh, end + a * near, end + a * far, end + b * far, end + b * near, nearColor, farColor, farColor, nearColor);
            }
        }
    }

    private static Vector2 Turn(Vector2 away, Vector2 along, float amount)
    {
        float angle = amount * Mathf.PI * 0.5f;
        return away * Mathf.Cos(angle) + along * Mathf.Sin(angle);
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a, ca, Vector4.zero);
        vh.AddVert(b, cb, Vector4.zero);
        vh.AddVert(c, cc, Vector4.zero);
        vh.AddVert(d, cd, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
