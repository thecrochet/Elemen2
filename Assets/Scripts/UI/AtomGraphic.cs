using UnityEngine;
using UnityEngine.UI;

// The big atom of the archive, drawn by code (no picture). It is made of 30 pieces:
//   notes  1 to  6 : the six particles of the nucleus
//   notes  7 to 14 : first orbit (8 arcs)
//   notes 15 to 22 : second orbit
//   notes 23 to 30 : third orbit
// A recovered piece is bright, a missing one is faint, the selected one is white.
[RequireComponent(typeof(CanvasRenderer))]
public class AtomGraphic : MaskableGraphic
{
    [Range(0f, 1f)] public float MissingAlpha = 0.14f;
    public Color SelectedColor = Color.white;

    private readonly bool[] _found = new bool[NoteLibrary.NoteCount];
    private int _selected = -1;   // 0 to 29, -1 = none

    // selectedNumber: 1 to 30, 0 = none
    public void Refresh(int selectedNumber)
    {
        for (int i = 0; i < _found.Length; i++)
            _found[i] = NoteLibrary.IsRecovered(i + 1);

        _selected = selectedNumber - 1;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        Rect rect = rectTransform.rect;
        Vector2 centre = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;

        // nucleus
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            Vector2 position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.13f;
            Disc(mesh, position, radius * 0.062f, PieceColor(i));
        }

        // three orbits, 60 degrees apart
        for (int orbit = 0; orbit < 3; orbit++)
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, 60f * orbit);

            for (int part = 0; part < 8; part++)
            {
                int piece = 6 + orbit * 8 + part;
                float width = radius * (piece == _selected ? 0.06f : 0.035f);

                // a small gap between two arcs so the 30 pieces can be counted
                float start = (part + 0.08f) / 8f * Mathf.PI * 2f;
                float end = (part + 0.92f) / 8f * Mathf.PI * 2f;

                Arc(mesh, centre, turn, radius * 0.95f, radius * 0.34f, start, end, width, PieceColor(piece));
            }
        }
    }

    private Color PieceColor(int piece)
    {
        if (piece == _selected) return SelectedColor;

        Color c = color;
        if (!_found[piece]) c.a *= MissingAlpha;
        return c;
    }

    private static void Disc(VertexHelper mesh, Vector2 centre, float radius, Color c)
    {
        const int sides = 20;
        int first = mesh.currentVertCount;
        mesh.AddVert(centre, c, Vector4.zero);

        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            mesh.AddVert(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, c, Vector4.zero);
        }

        for (int i = 0; i < sides; i++)
            mesh.AddTriangle(first, first + i + 2, first + i + 1);
    }

    private static void Arc(VertexHelper mesh, Vector2 centre, Quaternion turn, float a, float b,
                            float start, float end, float width, Color c)
    {
        const int steps = 12;
        int first = mesh.currentVertCount;

        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.Lerp(start, end, i / (float)steps);
            Vector2 point = new Vector2(Mathf.Cos(t) * a, Mathf.Sin(t) * b);
            Vector2 normal = new Vector2(Mathf.Cos(t) * b, Mathf.Sin(t) * a).normalized * width * 0.5f;

            mesh.AddVert(centre + (Vector2)(turn * (point + normal)), c, Vector4.zero);
            mesh.AddVert(centre + (Vector2)(turn * (point - normal)), c, Vector4.zero);
        }

        for (int i = 0; i < steps; i++)
        {
            int v = first + i * 2;
            mesh.AddTriangle(v, v + 2, v + 1);
            mesh.AddTriangle(v + 1, v + 2, v + 3);
        }
    }
}
