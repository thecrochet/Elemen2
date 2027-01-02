using UnityEngine;
using UnityEngine.UI;

// The big atom of the archive, drawn by code (no picture). It is made of 30 pieces:
//   the nucleus : 6 particles = the 6 notes of the secret portals (the "Nucleus" list, in the order of the portals A to F)
//   3 orbits    : 8 arcs each = the 24 other notes, from the smallest number to the biggest
// Only the DRAWING changes with the list: the numbers, the tiles of the Archive and the saves stay the same.
// A recovered piece is bright, a missing one is dim, the selected one is white, thicker, with a soft glow.
[RequireComponent(typeof(CanvasRenderer))]
public class AtomGraphic : MaskableGraphic
{
    [Tooltip("The 6 notes drawn in the middle: the ones of the secret portals A, B, C, D, E, F. Each number from 1 to 30, only once.")]
    public int[] Nucleus = { 22, 14, 7, 6, 10, 23 };

    [Range(0f, 1f)] public float MissingAlpha = 0.2f;
    public Color SelectedColor = Color.white;

    [Tooltip("Thickness of a piece, and of the selected one, as a part of the radius.")]
    [Range(0.01f, 0.15f)] public float LineWidth = 0.035f;
    [Range(0.01f, 0.15f)] public float SelectedWidth = 0.068f;
    [Tooltip("The light around the selected piece. 0 = none.")]
    [Range(0f, 1f)] public float SelectedGlow = 0.18f;
    [Tooltip("How far that light goes, as a part of the radius.")]
    [Range(0f, 0.4f)] public float GlowSize = 0.12f;

    private readonly bool[] _found = new bool[NoteLibrary.NoteCount];
    private readonly int[] _places = new int[NoteLibrary.NoteCount];   // note - 1 -> its place: 0 to 5 = nucleus, 6 to 29 = orbits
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
        FindPlaces();

        Rect rect = rectTransform.rect;
        Vector2 centre = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;

        bool any = _selected >= 0 && _selected < _found.Length;
        if (any && SelectedGlow > 0f)
        {
            // the light under everything, stronger near the piece
            Piece(mesh, centre, radius, _selected, GlowSize, SelectedGlow * 0.3f);
            Piece(mesh, centre, radius, _selected, GlowSize * 0.45f, SelectedGlow * 0.7f);
        }

        for (int piece = 0; piece < _found.Length; piece++)
            if (piece != _selected) Piece(mesh, centre, radius, piece, 0f, 1f);

        if (any) Piece(mesh, centre, radius, _selected, 0f, 1f);   // over the other ones
    }

    // the notes of the list go in the nucleus, the others fill the orbits in order.
    // A wrong number or a number written twice is skipped: nothing is drawn twice, nothing is lost.
    private void FindPlaces()
    {
        for (int i = 0; i < _places.Length; i++) _places[i] = -1;

        int place = 0;
        for (int i = 0; Nucleus != null && i < Nucleus.Length && place < 6; i++)
        {
            int note = Nucleus[i] - 1;
            if (note < 0 || note >= _places.Length || _places[note] >= 0) continue;
            _places[note] = place++;
        }

        for (int note = 0; note < _places.Length; note++)
            if (_places[note] < 0) _places[note] = place++;
    }

    // glow: 0 = the piece, more = only its light
    private void Piece(VertexHelper mesh, Vector2 centre, float radius, int piece, float glow, float strength)
    {
        bool selected = piece == _selected;
        Color c = PieceColor(piece);
        c.a *= strength;
        float soft = glow > 0f ? radius * glow : 1.5f;

        int place = _places[piece];

        // nucleus
        if (place < 6)
        {
            float a = place * Mathf.PI / 3f;
            Vector2 position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.13f;
            float size = radius * (selected ? 0.075f : 0.062f);
            Disc(mesh, position, size - 1f, soft, c);
            return;
        }

        // three orbits, 60 degrees apart. A small gap between two arcs so the 30 pieces can be counted
        int orbit = (place - 6) / 8;
        int part = (place - 6) % 8;
        Quaternion turn = Quaternion.Euler(0f, 0f, 60f * orbit);
        float start = (part + 0.08f) / 8f * Mathf.PI * 2f;
        float end = (part + 0.92f) / 8f * Mathf.PI * 2f;

        // the light goes a little past the two ends of the piece, and fades out there
        float past = glow * 0.9f;
        Arc(mesh, centre, turn, radius, start - past, end + past, radius * (selected ? SelectedWidth : LineWidth) - 1.5f, soft, c, past * 2f);
    }

    private Color PieceColor(int piece)
    {
        if (piece == _selected) return SelectedColor;

        Color c = color;
        if (!_found[piece]) c.a *= MissingAlpha;
        return c;
    }

    // soft = the size of the border that fades out (small = a smooth edge, big = a light)
    private static void Disc(VertexHelper mesh, Vector2 centre, float radius, float soft, Color c)
    {
        const int sides = 28;
        int first = mesh.currentVertCount;
        Color clear = c;
        clear.a = 0f;
        mesh.AddVert(centre, c, Vector4.zero);

        for (int i = 0; i <= sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            mesh.AddVert(centre + way * radius, c, Vector4.zero);
            mesh.AddVert(centre + way * (radius + soft), clear, Vector4.zero);
        }

        for (int i = 0; i < sides; i++)
        {
            int v = first + 1 + i * 2;
            mesh.AddTriangle(first, v + 2, v);
            mesh.AddTriangle(v, v + 2, v + 3);
            mesh.AddTriangle(v, v + 3, v + 1);
        }
    }

    // across the line: nothing, full, full, nothing
    private static void Arc(VertexHelper mesh, Vector2 centre, Quaternion turn, float radius, float start, float end,
                            float width, float soft, Color c, float fade)
    {
        const int steps = 14;
        float a = radius * 0.95f, b = radius * 0.34f;
        int first = mesh.currentVertCount;
        Color clear = c;
        clear.a = 0f;

        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.Lerp(start, end, i / (float)steps);
            Color here = c;
            if (fade > 0f) here.a *= Mathf.SmoothStep(0f, 1f, Mathf.Min(t - start, end - t) / fade);
            Vector2 point = new Vector2(Mathf.Cos(t) * a, Mathf.Sin(t) * b);
            Vector2 way = new Vector2(Mathf.Cos(t) * b, Mathf.Sin(t) * a).normalized;

            for (int k = 0; k < 4; k++)
            {
                float far = k == 0 ? width * 0.5f + soft : k == 1 ? width * 0.5f : k == 2 ? -width * 0.5f : -width * 0.5f - soft;
                mesh.AddVert(centre + (Vector2)(turn * (point + way * far)), k == 0 || k == 3 ? clear : here, Vector4.zero);
            }
        }

        for (int i = 0; i < steps; i++)
        {
            for (int k = 0; k < 3; k++)
            {
                int v = first + i * 4 + k;
                mesh.AddTriangle(v, v + 4, v + 1);
                mesh.AddTriangle(v + 1, v + 4, v + 5);
            }
        }
    }
}