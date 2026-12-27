using UnityEngine;
using UnityEngine.UI;

// A flat ring drawn by code for the menus (no picture): a full circle, one or more arcs, or a dashed circle.
// It can turn by itself, also while the game is frozen (unscaled time).
// The ring fills the RectTransform: change Width / Height there to resize it.
[RequireComponent(typeof(CanvasRenderer))]
public class ShopRing : MaskableGraphic
{
    [Tooltip("Thickness of the line (canvas pixels).")]
    [Min(0.5f)] public float LineWidth = 2f;

    [Tooltip("How many equal pieces the circle is cut into. 1 = one piece.")]
    [Range(1, 90)] public int Pieces = 1;

    [Tooltip("How much of each piece is drawn. 1 = a closed circle, 0.5 = half line, half gap.")]
    [Range(0.05f, 1f)] public float Filled = 1f;

    [Tooltip("Degrees per second (0 = still, negative = the other way).")]
    public float SpinSpeed = 0f;

    private const int Smoothness = 120;   // small steps for a full circle

    private void Update()
    {
        if (SpinSpeed != 0f && Application.isPlaying)
            rectTransform.Rotate(0f, 0f, SpinSpeed * Time.unscaledDeltaTime);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        Vector2 centre = rect.center;
        float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
        float inner = Mathf.Max(0f, outer - LineWidth);
        float piece = Mathf.PI * 2f / Pieces;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Smoothness * Filled / Pieces));

        for (int p = 0; p < Pieces; p++)
        {
            int first = vh.currentVertCount;

            for (int i = 0; i <= steps; i++)
            {
                float angle = piece * (p + Filled * i / steps);
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vh.AddVert(centre + direction * outer, color, Vector4.zero);
                vh.AddVert(centre + direction * inner, color, Vector4.zero);
            }

            for (int i = 0; i < steps; i++)
            {
                int v = first + i * 2;
                vh.AddTriangle(v, v + 2, v + 1);
                vh.AddTriangle(v + 1, v + 2, v + 3);
            }
        }
    }
}
