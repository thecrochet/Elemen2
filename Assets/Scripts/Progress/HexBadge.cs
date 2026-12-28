using UnityEngine;
using UnityEngine.UI;

// The hexagon of a trial, drawn by code (no picture): an empty outline, or a filled one with a white tick.
// The mesh is only rebuilt when Set changes something.
[RequireComponent(typeof(CanvasRenderer))]
public class HexBadge : MaskableGraphic
{
    [Tooltip("Thickness of the outline, in pixels.")]
    [Min(0.5f)] public float Outline = 3f;
    public Color Fill = new Color(0.52f, 0.4f, 0.08f, 1f);
    public Color Tick = Color.white;
    [Tooltip("Thickness of the tick, as a part of the height.")]
    [Range(0.02f, 0.3f)] public float TickWidth = 0.1f;
    public bool Won;

    public void Set(bool won, Color line, float outline)
    {
        if (won == Won && line == color && Mathf.Approximately(outline, Outline)) return;
        Won = won;
        Outline = outline;
        color = line;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 centre = rect.center;
        float radius = Mathf.Min(rect.height * 0.5f, rect.width / 1.732f);

        if (Won)
        {
            int middle = vh.currentVertCount;
            vh.AddVert(centre, Fill, Vector2.zero);
            for (int i = 0; i < 6; i++) vh.AddVert(centre + Corner(i) * radius, Fill, Vector2.zero);
            for (int i = 0; i < 6; i++) vh.AddTriangle(middle, middle + 1 + i, middle + 1 + (i + 1) % 6);
        }

        for (int i = 0; i < 6; i++)
        {
            Vector2 a = Corner(i), b = Corner(i + 1);
            float inner = radius - Outline * 1.155f;   // the same thickness on each side
            Quad(vh, centre + a * radius, centre + b * radius, centre + b * inner, centre + a * inner, color);
        }

        if (!Won) return;
        float half = radius * TickWidth;
        Vector2 left = centre + new Vector2(-0.42f, 0.02f) * radius;
        Vector2 low = centre + new Vector2(-0.12f, -0.3f) * radius;
        Vector2 right = centre + new Vector2(0.44f, 0.34f) * radius;
        Stroke(vh, left, low, half);
        Stroke(vh, low, right, half);
    }

    private static Vector2 Corner(int i)
    {
        float angle = (90f + 60f * i) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private void Stroke(VertexHelper vh, Vector2 from, Vector2 to, float half)
    {
        Vector2 way = (to - from).normalized * half;
        Vector2 side = new Vector2(-way.y, way.x);
        from -= way;
        to += way;
        Quad(vh, from + side, to + side, to - side, from - side, Tick);
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ink)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a, ink, Vector2.zero);
        vh.AddVert(b, ink, Vector2.zero);
        vh.AddVert(c, ink, Vector2.zero);
        vh.AddVert(d, ink, Vector2.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
