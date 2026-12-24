using UnityEngine;
using UnityEngine.UI;

// The small ATOM mark of the level list, drawn by code (no picture): 3 orbits and a nucleus,
// with the same proportions as the atom of the level end card.
//   Found   = bright, in the tint, with a soft glow behind (overlay canvases get no Bloom, so the glow is drawn here)
//   Missing = a thin grey outline
// The mesh is only rebuilt when Set() changes something.
[RequireComponent(typeof(CanvasRenderer))]
public class ProgressIconGraphic : MaskableGraphic
{
    [Tooltip("Line width of the orbits, as a part of the icon size (end card: 2.6 / 40).")]
    [Range(0.01f, 0.2f)] public float LineWidth = 0.065f;
    [Tooltip("Missing atom: the outline is this much thinner than a found one.")]
    [Range(0.2f, 1f)] public float MissingWidth = 0.55f;
    [Tooltip("Color of a missing atom.")]
    public Color MissingColor = new Color(0.62f, 0.65f, 0.72f, 0.9f);
    [Tooltip("Brightness of the soft glow behind a found atom (0 = none).")]
    [Range(0f, 1f)] public float GlowAlpha = 0.35f;
    [Tooltip("Size of the glow, as a part of the icon size.")]
    [Range(0.3f, 1.5f)] public float GlowSize = 0.75f;

    [Tooltip("Shown as found (bright) or missing (grey outline). Set by the level list.")]
    public bool Found = true;

    private const float OrbitRadius = 17f / 40f;   // end card: radius 17 in a 40 px icon
    private const float OrbitSquash = 0.38f;
    private const float NucleusRadius = 0.09f;
    private const int OrbitSteps = 40;

    public void Set(bool found, Color tint)
    {
        if (found == Found && tint == color) return;

        Found = found;
        color = tint;   // marks the mesh dirty
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        Vector2 centre = rect.center;
        float size = Mathf.Min(rect.width, rect.height);
        Color c = Found ? color : MissingColor;
        float width = size * LineWidth * (Found ? 1f : MissingWidth);

        if (Found && GlowAlpha > 0f)
        {
            Color glow = color;
            glow.a *= GlowAlpha;
            SoftDisc(vh, centre, size * GlowSize * 0.5f, glow);
        }

        for (int orbit = 0; orbit < 3; orbit++)
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, 60f * orbit);
            Ellipse(vh, centre, turn, size * OrbitRadius, size * OrbitRadius * OrbitSquash, width, c);
        }

        float nucleus = size * NucleusRadius;
        if (Found) Disc(vh, centre, nucleus, c);
        else Ellipse(vh, centre, Quaternion.identity, nucleus, nucleus, width, c);
    }

    private static void Ellipse(VertexHelper vh, Vector2 centre, Quaternion turn, float a, float b, float width, Color c)
    {
        int first = vh.currentVertCount;

        for (int i = 0; i <= OrbitSteps; i++)
        {
            float t = i / (float)OrbitSteps * Mathf.PI * 2f;
            Vector2 point = new Vector2(Mathf.Cos(t) * a, Mathf.Sin(t) * b);
            Vector2 normal = new Vector2(Mathf.Cos(t) * b, Mathf.Sin(t) * a).normalized * width * 0.5f;

            vh.AddVert(centre + (Vector2)(turn * (point + normal)), c, Vector4.zero);
            vh.AddVert(centre + (Vector2)(turn * (point - normal)), c, Vector4.zero);
        }

        for (int i = 0; i < OrbitSteps; i++)
        {
            int v = first + i * 2;
            vh.AddTriangle(v, v + 2, v + 1);
            vh.AddTriangle(v + 1, v + 2, v + 3);
        }
    }

    private static void Disc(VertexHelper vh, Vector2 centre, float radius, Color c)
    {
        const int sides = 20;
        int first = vh.currentVertCount;
        vh.AddVert(centre, c, Vector4.zero);

        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            vh.AddVert(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, c, Vector4.zero);
        }

        for (int i = 0; i < sides; i++)
            vh.AddTriangle(first, first + i + 2, first + i + 1);
    }

    // full color in the middle, fading to nothing at the edge
    private static void SoftDisc(VertexHelper vh, Vector2 centre, float radius, Color c)
    {
        const int sides = 24;
        Color clear = c;
        clear.a = 0f;
        int first = vh.currentVertCount;
        vh.AddVert(centre, c, Vector4.zero);

        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            vh.AddVert(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, clear, Vector4.zero);
        }

        for (int i = 0; i < sides; i++)
            vh.AddTriangle(first, first + i + 2, first + i + 1);
    }
}
