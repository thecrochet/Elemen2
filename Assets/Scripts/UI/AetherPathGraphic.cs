using UnityEngine;
using UnityEngine.UI;

// The coloured line of the past during an Aether rewind: soft round dots and a cross, drawn by code (no picture).
// AetherRewindView fills it. The lists are made once, so a rewind creates no garbage.
[RequireComponent(typeof(CanvasRenderer))]
public class AetherPathGraphic : MaskableGraphic
{
    private const int MaxDots = 256;
    private const int Sides = 10;

    private readonly Vector2[] _places = new Vector2[MaxDots];
    private readonly float[] _sizes = new float[MaxDots];
    private readonly Color[] _colors = new Color[MaxDots];
    private int _count;

    private bool _cross;
    private Vector2 _crossPlace;
    private float _crossSize;
    private Color _crossColor;

    public void Begin()
    {
        _count = 0;
        _cross = false;
    }

    public void Dot(Vector2 place, float size, Color dotColor)
    {
        if (_count >= MaxDots) return;

        _places[_count] = place;
        _sizes[_count] = size;
        _colors[_count] = dotColor;
        _count++;
    }

    public void Cross(Vector2 place, float size, Color crossColor)
    {
        _cross = true;
        _crossPlace = place;
        _crossSize = size;
        _crossColor = crossColor;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        for (int i = 0; i < _count; i++)
        {
            Color glow = _colors[i];
            glow.a *= 0.35f;
            Disc(mesh, _places[i], _sizes[i] * 2.4f, glow, 0f);        // the light around it
            Disc(mesh, _places[i], _sizes[i], _colors[i], _colors[i].a);
        }

        if (!_cross) return;

        Vector2 a = new Vector2(_crossSize, _crossSize);
        Vector2 b = new Vector2(_crossSize, -_crossSize);
        Line(mesh, _crossPlace - a, _crossPlace + a, 4f, _crossColor);
        Line(mesh, _crossPlace - b, _crossPlace + b, 4f, _crossColor);
    }

    // edgeAlpha = the opacity on the outside (0 = it fades out)
    public static void Disc(VertexHelper mesh, Vector2 center, float radius, Color discColor, float edgeAlpha)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(center, discColor, Vector4.zero);

        Color edge = discColor;
        edge.a = edgeAlpha;

        for (int i = 0; i < Sides; i++)
        {
            float angle = i * Mathf.PI * 2f / Sides;
            mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, edge, Vector4.zero);
        }

        for (int i = 0; i < Sides; i++)
            mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % Sides);
    }

    public static void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color lineColor)
    {
        Vector2 along = (to - from).normalized;
        Vector2 side = new Vector2(-along.y, along.x) * (width * 0.5f);

        int first = mesh.currentVertCount;
        mesh.AddVert(from - side, lineColor, Vector4.zero);
        mesh.AddVert(from + side, lineColor, Vector4.zero);
        mesh.AddVert(to + side, lineColor, Vector4.zero);
        mesh.AddVert(to - side, lineColor, Vector4.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    // part of a ring, angles in degrees (0 = right, counter-clockwise)
    public static void Arc(VertexHelper mesh, Vector2 center, float radius, float width, float from, float to, Color arcColor)
    {
        int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f));
        int first = mesh.currentVertCount;

        for (int i = 0; i <= steps; i++)
        {
            float angle = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(center + way * (radius - width * 0.5f), arcColor, Vector4.zero);
            mesh.AddVert(center + way * (radius + width * 0.5f), arcColor, Vector4.zero);

            if (i == 0) continue;
            int v = first + i * 2;
            mesh.AddTriangle(v - 2, v - 1, v + 1);
            mesh.AddTriangle(v - 2, v + 1, v);
        }
    }
}
