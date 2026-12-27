using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The shapes of the save file page, drawn by code (no picture): the panel of a row, the progress bar, the ring and the
// wireframe ball, and the small icons (chip, losange, copy, trash, gear, power, cross).
// Every line has soft edges, and an optional glow (overlay canvases get no Bloom, so the glow is drawn here).
// The mesh is only built again when a value changes: nothing runs every frame.
[RequireComponent(typeof(CanvasRenderer))]
public class MenuShapeGraphic : MaskableGraphic
{
    // append only: these values are saved in the prefab
    public enum ShapeType { Panel, Bar, Ring, WireBall, Chip, Diamond, Copy, Trash, Gear, Power, Cross }

    public ShapeType Shape = ShapeType.Panel;
    [Min(0.5f)] public float LineWidth = 2f;
    [Tooltip("Panel: how much of the color fills the inside.")]
    [Range(0f, 1f)] public float FillAlpha = 0.06f;
    [Tooltip("Panel: a dark layer under the color, so the words stay readable over the hub.")]
    [Range(0f, 1f)] public float BackAlpha = 0f;
    public Color BackColor = new Color(0.005f, 0.015f, 0.02f, 1f);
    [Tooltip("How far the light goes around the lines (0 = none).")]
    [Min(0f)] public float GlowSize = 0f;
    [Range(0f, 1f)] public float GlowAlpha = 0.3f;
    [Tooltip("Panel: size of the 2 cut corners.")]
    [Min(0f)] public float Cut = 18f;

    [Header("Bar")]
    [Range(1, 60)] public int Segments = 24;
    [Min(0f)] public float Gap = 3f;
    [Range(0f, 1f)] public float Value = 0f;
    [Tooltip("Brightness of the empty segments.")]
    [Range(0f, 1f)] public float EmptyAlpha = 0.35f;

    private const float Soft = 1f;   // width of the soft edge of every line
    private static readonly List<Vector2> P = new List<Vector2>();

    // null = keep
    public void Set(Color tint, float? value = null, float? fill = null, float? glow = null, float? line = null)
    {
        color = tint;
        if (value.HasValue) Value = value.Value;
        if (fill.HasValue) FillAlpha = fill.Value;
        if (glow.HasValue) GlowSize = glow.Value;
        if (line.HasValue) LineWidth = line.Value;
        SetVerticesDirty();
    }

    public void SetShape(ShapeType shape)
    {
        if (shape == Shape) return;
        Shape = shape;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Vector2 c = r.center;
        float s = Mathf.Min(r.width, r.height);   // the icons are drawn for a 40 unit square
        float k = s / 40f;

        switch (Shape)
        {
            case ShapeType.Panel:
                P.Clear();
                Add(r.xMin + Cut, r.yMax); Add(r.xMax, r.yMax); Add(r.xMax, r.yMin + Cut);
                Add(r.xMax - Cut, r.yMin); Add(r.xMin, r.yMin); Add(r.xMin, r.yMax - Cut);
                if (BackAlpha > 0f)
                {
                    Color back = BackColor;
                    back.a = BackAlpha;
                    Fill(vh, back);
                }
                if (FillAlpha > 0f) Fill(vh, FillAlpha);
                Stroke(vh, true, LineWidth);
                break;

            case ShapeType.Bar:
                DrawBar(vh, r);
                break;

            case ShapeType.Ring:
                Ellipse(c, s * 0.5f, s * 0.5f, 0f, 64);
                Stroke(vh, true, LineWidth);
                break;

            case ShapeType.WireBall:
                float radius = s * 0.5f;
                Ellipse(c, radius, radius, 0f, 64);
                Stroke(vh, true, LineWidth * 1.3f);
                Ellipse(c, radius * 0.35f, radius, 0f, 48);
                Stroke(vh, true, LineWidth);
                Ellipse(c, radius * 0.72f, radius, 0f, 48);
                Stroke(vh, true, LineWidth);
                Line(vh, c.x, c.y + radius, c.x, c.y - radius, LineWidth);
                foreach (float height in Latitudes)
                {
                    float half = radius * Mathf.Sqrt(1f - height * height);
                    Ellipse(c + new Vector2(0f, radius * height), half, half * 0.16f, 0f, 40);
                    Stroke(vh, true, LineWidth);
                }
                break;

            case ShapeType.Chip:
                float body = s * 0.74f;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int pin = -1; pin <= 1; pin += 2)
                    {
                        Box(vh, c + new Vector2(pin * body * 0.24f, side * body * 0.62f), body * 0.15f, body * 0.24f, 1f);
                        Box(vh, c + new Vector2(side * body * 0.62f, pin * body * 0.24f), body * 0.24f, body * 0.15f, 1f);
                    }
                }
                Square(c, body - LineWidth);
                Stroke(vh, true, LineWidth);
                Box(vh, c, body * 0.34f, body * 0.34f, 1f);
                break;

            case ShapeType.Diamond:   // always a losange in this game, never a cut gem
                Losange(c, s * 0.38f);
                Fill(vh, 0.28f);
                Stroke(vh, true, LineWidth);
                Losange(c, s * 0.17f);
                Fill(vh, 1f);
                break;

            case ShapeType.Copy:
                Icon(vh, c, k, true, -13, 6, -2, 6, 5, -1, 5, -16, -13, -16);
                Icon(vh, c, k, false, -7, 6, -7, 16, 5, 16, 13, 8, 13, -7, 5, -7);
                break;

            case ShapeType.Trash:
                Icon(vh, c, k, false, -15, 10, 15, 10);
                Icon(vh, c, k, false, -5, 10, -5, 16, 5, 16, 5, 10);
                Icon(vh, c, k, false, -11, 10, -9, -16, 9, -16, 11, 10);
                Icon(vh, c, k, false, -4, 3, -4, -9);
                Icon(vh, c, k, false, 4, 3, 4, -9);
                break;

            case ShapeType.Gear:
                P.Clear();
                for (int tooth = 0; tooth < 8; tooth++)
                {
                    Polar(c, 12f * k, tooth * 45f - 15f);
                    Polar(c, 17f * k, tooth * 45f - 10f);
                    Polar(c, 17f * k, tooth * 45f + 10f);
                    Polar(c, 12f * k, tooth * 45f + 15f);
                }
                Stroke(vh, true, LineWidth);
                Ellipse(c, 5.5f * k, 5.5f * k, 0f, 24);
                Stroke(vh, true, LineWidth);
                break;

            case ShapeType.Power:
                P.Clear();
                for (int i = 0; i <= 32; i++) Polar(c, 13f * k, 125f + 290f * i / 32f);
                Stroke(vh, false, LineWidth);
                Icon(vh, c, k, false, 0, 16, 0, 1);
                break;

            case ShapeType.Cross:
                Icon(vh, c, k, false, -10, 10, 10, -10);
                Icon(vh, c, k, false, 10, 10, -10, -10);
                break;
        }
    }

    private static readonly float[] Latitudes = { 0.6f, 0.25f, -0.15f, -0.5f };

    private void DrawBar(VertexHelper vh, Rect r)
    {
        float width = (r.width - (Segments - 1) * Gap) / Segments;
        int full = Value <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(Value * Segments), 1, Segments);
        if (Value < 1f) full = Mathf.Min(full, Segments - 1);   // full only at 100%

        // one glow behind all the full segments
        if (GlowSize > 0f && full > 0)
        {
            float x = r.xMin + (full * (width + Gap) - Gap) * 0.5f;
            Square(new Vector2(x, r.center.y), full * (width + Gap) - Gap, r.height);
            Glow(vh, true, 0f);
        }

        for (int i = 0; i < Segments; i++)
        {
            Vector2 middle = new Vector2(r.xMin + i * (width + Gap) + width * 0.5f, r.center.y);
            if (i < full) { Box(vh, middle, width, r.height, 1f); continue; }

            Square(middle, width - LineWidth, r.height - LineWidth);
            Band(vh, true, LineWidth, 0f, EmptyAlpha);
        }
    }

    // ------------------------------------------------------------------
    // THE POINTS
    // ------------------------------------------------------------------
    private static void Add(float x, float y) => P.Add(new Vector2(x, y));

    private static void Polar(Vector2 c, float radius, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        P.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
    }

    private static void Ellipse(Vector2 c, float a, float b, float start, int steps)
    {
        P.Clear();
        for (int i = 0; i < steps; i++)
        {
            float t = start + i / (float)steps * Mathf.PI * 2f;
            P.Add(c + new Vector2(Mathf.Cos(t) * a, Mathf.Sin(t) * b));
        }
    }

    private static void Square(Vector2 c, float size) => Square(c, size, size);

    private static void Square(Vector2 c, float width, float height)
    {
        P.Clear();
        float x = width * 0.5f, y = height * 0.5f;
        Add(c.x - x, c.y + y); Add(c.x + x, c.y + y); Add(c.x + x, c.y - y); Add(c.x - x, c.y - y);
    }

    private static void Losange(Vector2 c, float half)
    {
        P.Clear();
        float tall = half * 1.25f;
        Add(c.x, c.y + tall); Add(c.x + half, c.y); Add(c.x, c.y - tall); Add(c.x - half, c.y);
    }

    private void Icon(VertexHelper vh, Vector2 c, float k, bool closed, params float[] xy)
    {
        P.Clear();
        for (int i = 0; i + 1 < xy.Length; i += 2) Add(c.x + xy[i] * k, c.y + xy[i + 1] * k);
        Stroke(vh, closed, LineWidth);
    }

    private void Line(VertexHelper vh, float x1, float y1, float x2, float y2, float width)
    {
        P.Clear();
        Add(x1, y1);
        Add(x2, y2);
        Stroke(vh, false, width);
    }

    // ------------------------------------------------------------------
    // THE MESH
    // ------------------------------------------------------------------
    private void Stroke(VertexHelper vh, bool closed, float width)
    {
        if (GlowSize > 0f) Glow(vh, closed, width);
        Band(vh, closed, width, Soft, 1f);
    }

    // strong at the line, nothing at the end
    private void Glow(VertexHelper vh, bool closed, float width)
    {
        Band(vh, closed, width, GlowSize, GlowAlpha);
    }

    // The line through the points of P: 4 vertices at each point (soft edge, side, side, soft edge)
    private void Band(VertexHelper vh, bool closed, float width, float soft, float alpha)
    {
        int count = P.Count;
        if (count < 2) return;

        Color32 solid = Tint(alpha);
        Color32 clear = Tint(0f);
        int first = vh.currentVertCount;
        float half = width * 0.5f;

        for (int i = 0; i < count; i++)
        {
            Vector2 before = i > 0 ? P[i - 1] : closed ? P[count - 1] : P[0] * 2f - P[1];
            Vector2 after = i < count - 1 ? P[i + 1] : closed ? P[0] : P[count - 1] * 2f - P[count - 2];
            Vector2 a = Side(P[i] - before), b = Side(after - P[i]);
            Vector2 side = (a + b).normalized;
            float cosine = Vector2.Dot(side, b);
            side /= Mathf.Max(cosine, 0.4f);   // sharp corners keep the same line width

            vh.AddVert(P[i] + side * (half + soft), clear, Vector4.zero);
            vh.AddVert(P[i] + side * half, solid, Vector4.zero);
            vh.AddVert(P[i] - side * half, solid, Vector4.zero);
            vh.AddVert(P[i] - side * (half + soft), clear, Vector4.zero);
        }

        int links = closed ? count : count - 1;
        for (int i = 0; i < links; i++)
        {
            int a = first + i * 4;
            int b = first + (i + 1) % count * 4;
            for (int strip = 0; strip < 3; strip++)
            {
                vh.AddTriangle(a + strip, b + strip, b + strip + 1);
                vh.AddTriangle(a + strip, b + strip + 1, a + strip + 1);
            }
        }
    }

    private static Vector2 Side(Vector2 along)
    {
        along = along.normalized;
        return new Vector2(-along.y, along.x);
    }

    // the inside of the points of P (a shape with no hollow)
    private void Fill(VertexHelper vh, float alpha) => Fill(vh, Tint(alpha));

    private static void Fill(VertexHelper vh, Color32 tint)
    {
        int first = vh.currentVertCount;
        foreach (Vector2 point in P) vh.AddVert(point, tint, Vector4.zero);
        for (int i = 2; i < P.Count; i++) vh.AddTriangle(first, first + i - 1, first + i);
    }

    private void Box(VertexHelper vh, Vector2 c, float width, float height, float alpha)
    {
        Square(c, width, height);
        Fill(vh, alpha);
    }

    private Color32 Tint(float alpha)
    {
        Color tint = color;
        tint.a *= alpha;
        return tint;
    }
}
