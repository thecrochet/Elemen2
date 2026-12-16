using UnityEngine;
using UnityEngine.UI;

// One piece of the Core Chip icon (CoreChipTriangle), drawn by code: no texture, no PNG.
// Because it is drawn from numbers, it stays sharp at any size (small in the HUD, big on the End Card).
//
// Shapes:
//   Chip  = a square PC chip: body, optional bright "die" in the middle, outline, pins on the 4 sides
//   Trace = a bundle of parallel circuit lines from "From" to "To", with a small pad at each end
//   Arc   = a piece of the outer ring (StartAngle to EndAngle), shortened by Fill
//   Ticks = the small marks all around the outer ring
//   Glow  = a soft square that fades to nothing at its edges (glow behind a chip, or a spark)
//
// All positions are local to this object (0,0 = its pivot). The CoreChipTriangle sets the numbers for you.
// The mesh is only rebuilt when a value changes. Unity reuses the same vertex lists, so it makes no garbage.
[RequireComponent(typeof(CanvasRenderer))]
public class CoreChipGraphic : MaskableGraphic
{
    public enum ChipShape { Chip, Trace, Arc, Ticks, Glow }

    [Tooltip("What this piece draws.")]
    public ChipShape Shape = ChipShape.Chip;

    [Header("Chip")]
    [Tooltip("Width of the square chip body (pins not included).")]
    public float BodySize = 24f;

    [Tooltip("Pins on each side of the chip.")]
    [Range(0, 8)] public int PinsPerSide = 3;

    public float PinLength = 4f;
    public float PinWidth = 2f;
    public float OutlineWidth = 1.5f;

    [Tooltip("Brightness of the chip body compared to its outline (0 = black, 1 = same as the outline).")]
    [Range(0f, 1f)] public float FillShade = 0.4f;

    [Tooltip("Size of the bright square in the middle, as a part of the body (0 = none).")]
    [Range(0f, 1f)] public float DieSize = 0.45f;

    [Header("Trace")]
    public Vector2 From;
    public Vector2 To;
    [Range(1, 6)] public int Lines = 3;
    public float LineSpacing = 3.5f;
    public float LineWidth = 1.5f;
    public float PadSize = 3f;

    [Header("Arc and Ticks")]
    public float Radius = 56f;
    public float Width = 4f;

    [Tooltip("Degrees, 0 = right, counter-clockwise. The arc is drawn from Start towards End.")]
    public float StartAngle = 30f;
    public float EndAngle = 150f;

    [Range(4, 120)] public int TickCount = 48;
    public float TickLength = 4f;
    public float TickWidth = 1.5f;

    [Header("Glow")]
    public Vector2 GlowSize = new Vector2(30f, 30f);

    [Tooltip("Part of the glow that stays full strength before it fades (0 = soft all the way).")]
    [Range(0f, 1f)] public float GlowCore = 0.35f;

    [Header("Fill")]
    [Tooltip("Arc: how much of it is drawn. Trace: how far the lines go from From to To.")]
    [Range(0f, 1f)] [SerializeField] private float _fill = 1f;

    // The draining ring and the growing traces change this. Setting the same value again does nothing.
    public float Fill
    {
        get => _fill;
        set
        {
            value = Mathf.Clamp01(value);
            if (value == _fill) return;
            _fill = value;
            SetVerticesDirty();
        }
    }

    // a value changed in the Inspector or by the CoreChipTriangle: draw again
    public void Redraw()
    {
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Color32 c = color;

        switch (Shape)
        {
            case ChipShape.Chip: DrawChip(vh, c); break;
            case ChipShape.Trace: DrawTrace(vh, c); break;
            case ChipShape.Arc: DrawArc(vh, c); break;
            case ChipShape.Ticks: DrawTicks(vh, c); break;
            case ChipShape.Glow: DrawGlow(vh, c); break;
        }
    }

    // ------------------------------------------------------------------
    // SHAPES
    // ------------------------------------------------------------------
    private void DrawChip(VertexHelper vh, Color32 c)
    {
        float h = BodySize * 0.5f;

        // body: a darker copy of the color
        Color32 body = Shade(c, FillShade);
        Rect(vh, -h, -h, h, h, body);

        // the bright die in the middle
        if (DieSize > 0f)
        {
            float d = h * DieSize;
            Rect(vh, -d, -d, d, d, c);
        }

        // outline: 4 thin bars
        float o = OutlineWidth;
        if (o > 0f)
        {
            Rect(vh, -h, h - o, h, h, c);
            Rect(vh, -h, -h, h, -h + o, c);
            Rect(vh, -h, -h + o, -h + o, h - o, c);
            Rect(vh, h - o, -h + o, h, h - o, c);
        }

        // pins: spread along the middle 70 % of each side
        if (PinsPerSide <= 0 || PinLength <= 0f) return;

        float span = BodySize * 0.7f;
        float step = PinsPerSide > 1 ? span / (PinsPerSide - 1) : 0f;
        float first = PinsPerSide > 1 ? -span * 0.5f : 0f;
        float w = PinWidth * 0.5f;

        for (int i = 0; i < PinsPerSide; i++)
        {
            float p = first + step * i;
            Rect(vh, p - w, h, p + w, h + PinLength, c);       // top
            Rect(vh, p - w, -h - PinLength, p + w, -h, c);     // bottom
            Rect(vh, -h - PinLength, p - w, -h, p + w, c);     // left
            Rect(vh, h, p - w, h + PinLength, p + w, c);       // right
        }
    }

    private void DrawTrace(VertexHelper vh, Color32 c)
    {
        if (_fill <= 0f) return;

        Vector2 along = To - From;
        float length = along.magnitude;
        if (length < 0.01f) return;

        Vector2 dir = along / length;
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 end = From + along * _fill;
        float first = -(Lines - 1) * 0.5f * LineSpacing;

        for (int i = 0; i < Lines; i++)
        {
            Vector2 offset = side * (first + LineSpacing * i);
            Line(vh, From + offset, end + offset, LineWidth, c);

            // end pads: always at the start, at the end only once the line has arrived
            Square(vh, From + offset, PadSize, c);
            if (_fill >= 1f) Square(vh, To + offset, PadSize, c);
        }
    }

    private void DrawArc(VertexHelper vh, Color32 c)
    {
        if (_fill <= 0f) return;

        float span = (EndAngle - StartAngle) * _fill;
        int segments = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(span) / 4f));
        float inner = Radius - Width * 0.5f;
        float outer = Radius + Width * 0.5f;
        int start = vh.currentVertCount;

        for (int i = 0; i <= segments; i++)
        {
            float a = (StartAngle + span * i / segments) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            vh.AddVert(d * inner, c, Vector4.zero);
            vh.AddVert(d * outer, c, Vector4.zero);
        }

        for (int i = 0; i < segments; i++)
        {
            int v = start + i * 2;
            vh.AddTriangle(v, v + 1, v + 3);
            vh.AddTriangle(v, v + 3, v + 2);
        }
    }

    private void DrawTicks(VertexHelper vh, Color32 c)
    {
        for (int i = 0; i < TickCount; i++)
        {
            float a = (360f * i / TickCount) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Line(vh, d * Radius, d * (Radius + TickLength), TickWidth, c);
        }
    }

    private void DrawGlow(VertexHelper vh, Color32 c)
    {
        // a soft round glow: full color in the middle (up to GlowCore), then it fades to nothing at the edge
        const int Segments = 24;
        Vector2 outer = GlowSize * 0.5f;
        Vector2 inner = outer * GlowCore;
        Color32 clear = c;
        clear.a = 0;

        int center = vh.currentVertCount;
        vh.AddVert(Vector3.zero, c, Vector4.zero);

        for (int i = 0; i < Segments; i++)
        {
            float a = (360f * i / Segments) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(a);
            float sin = Mathf.Sin(a);
            vh.AddVert(new Vector3(cos * inner.x, sin * inner.y), c, Vector4.zero);
            vh.AddVert(new Vector3(cos * outer.x, sin * outer.y), clear, Vector4.zero);
        }

        for (int i = 0; i < Segments; i++)
        {
            int inA = center + 1 + i * 2;
            int outA = inA + 1;
            int inB = center + 1 + ((i + 1) % Segments) * 2;
            int outB = inB + 1;

            vh.AddTriangle(center, inA, inB);
            vh.AddTriangle(inA, outA, outB);
            vh.AddTriangle(inA, outB, inB);
        }
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static Color32 Shade(Color32 c, float shade)
    {
        return new Color32((byte)(c.r * shade), (byte)(c.g * shade), (byte)(c.b * shade), c.a);
    }

    private static void Rect(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 c)
    {
        int v = vh.currentVertCount;
        vh.AddVert(new Vector3(x0, y0), c, Vector4.zero);
        vh.AddVert(new Vector3(x0, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y0), c, Vector4.zero);
        vh.AddTriangle(v, v + 1, v + 2);
        vh.AddTriangle(v, v + 2, v + 3);
    }

    private static void Square(VertexHelper vh, Vector2 center, float size, Color32 c)
    {
        float h = size * 0.5f;
        Rect(vh, center.x - h, center.y - h, center.x + h, center.y + h, c);
    }

    // a straight bar of the given width from a to b
    private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 c)
    {
        Vector2 d = b - a;
        float length = d.magnitude;
        if (length < 0.001f) return;

        Vector2 n = new Vector2(-d.y, d.x) / length * (width * 0.5f);
        int v = vh.currentVertCount;
        vh.AddVert(a - n, c, Vector4.zero);
        vh.AddVert(a + n, c, Vector4.zero);
        vh.AddVert(b + n, c, Vector4.zero);
        vh.AddVert(b - n, c, Vector4.zero);
        vh.AddTriangle(v, v + 1, v + 2);
        vh.AddTriangle(v, v + 2, v + 3);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }
#endif
}
