using UnityEngine;
using UnityEngine.UI;

// The small button box of the Aether rewind (LB, RB, A): a dark box with rounded corners and a bright contour, drawn by code.
[RequireComponent(typeof(CanvasRenderer))]
public class AetherBoxGraphic : MaskableGraphic
{
    public Color Fill = new Color(0.02f, 0.024f, 0.043f, 0.85f);
    public float Corner = 12f;
    public float Line = 2.6f;

    private const int StepsPerCorner = 5;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        Rect rect = rectTransform.rect;
        float corner = Mathf.Min(Corner, Mathf.Min(rect.width, rect.height) * 0.5f);

        mesh.AddVert(rect.center, Fill, Vector4.zero);

        int points = (StepsPerCorner + 1) * 4;

        for (int i = 0; i < points; i++)
        {
            int side = i / (StepsPerCorner + 1);
            float angle = (side * 90f + 90f * (i % (StepsPerCorner + 1)) / StepsPerCorner) * Mathf.Deg2Rad;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // the middle of this corner: right-top, left-top, left-bottom, right-bottom
            bool right = side == 0 || side == 3;
            bool top = side == 0 || side == 1;
            Vector2 center = new Vector2(right ? rect.xMax - corner : rect.xMin + corner, top ? rect.yMax - corner : rect.yMin + corner);

            Vector2 inside = center + way * (corner - Line);
            mesh.AddVert(inside, Fill, Vector4.zero);
            mesh.AddVert(inside, color, Vector4.zero);
            mesh.AddVert(center + way * corner, color, Vector4.zero);
        }

        for (int i = 0; i < points; i++)
        {
            int a = 1 + i * 3;
            int b = 1 + (i + 1) % points * 3;
            mesh.AddTriangle(0, a, b);
            mesh.AddTriangle(a + 1, a + 2, b + 2);
            mesh.AddTriangle(a + 1, b + 2, b + 1);
        }
    }
}
