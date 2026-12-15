using UnityEngine;

// TitleLayout: where the title frame is on the screen. The numbers live in ONE material (M_Title_Frame, shader
// Elemento/Title/TitleFrame), in screen heights from the middle of the screen. The HUB title draws the frame from them,
// and the world reveal of the tutorial lands its traced lines on them: change the material, both follow.
public static class TitleLayout
{
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int HalfSizeId = Shader.PropertyToID("_HalfSize");
    private static readonly int InsetId = Shader.PropertyToID("_Inset");

    // The outer and inner rectangles of the frame, in screen shares (0..1, 0 = bottom left), for a screen shape (width / height)
    public static void FrameRects(Material frame, float aspect, out Rect outer, out Rect inner)
    {
        Vector2 center = Vector2.zero;
        Vector2 half = new Vector2(0.64f, 0.36f);
        float inset = 0.022f;

        if (frame != null)
        {
            center = frame.GetVector(CenterId);
            half = frame.GetVector(HalfSizeId);
            inset = frame.GetFloat(InsetId);
        }

        outer = ToScreen(center, half, aspect);
        inner = ToScreen(center, half - Vector2.one * inset, aspect);
    }

    private static Rect ToScreen(Vector2 center, Vector2 half, float aspect)
    {
        float a = Mathf.Max(aspect, 0.1f);
        return Rect.MinMaxRect(0.5f + (center.x - half.x) / a, 0.5f + center.y - half.y,
                               0.5f + (center.x + half.x) / a, 0.5f + center.y + half.y);
    }
}
