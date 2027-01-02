using UnityEngine;
using UnityEngine.UI;

// One help item on the HUD: the diamond frame, its icon and the ring that fills while the button is held.
// Drawn by code, no texture, so it is sharp at any size. The mesh is only rebuilt when something changes.
[RequireComponent(typeof(CanvasRenderer))]
public class HelpItemGraphic : MaskableGraphic
{
    public HelpItem Item = HelpItem.Checkpoint;

    [Header("Sizes")]
    public float FrameRadius = 25f;
    public float FrameWidth = 1.8f;
    public float ActiveFrameWidth = 3.4f;
    [Tooltip("Gap between the frame and the second frame of an active item.")]
    public float SecondFrameGap = 6f;
    public float IconScale = 0.8f;
    public float RingRadius = 34f;
    public float RingWidth = 4f;
    public float DotRadius = 3f;

    [Header("Colors")]
    public Color ReadyColor = new Color(0.35f, 0.85f, 1f, 1f);
    public Color ActiveIconColor = Color.white;
    public Color UsedColor = new Color(0.35f, 0.4f, 0.52f, 0.75f);
    public Color InsideColor = new Color(0.02f, 0.03f, 0.05f, 0.8f);
    public Color RingColor = Color.white;

    [SerializeField] private HelpItemState _state = HelpItemState.Ready;
    private float _hold;

    // called every frame by HelpItemsHud: does nothing when nothing changed
    public void Show(HelpItemState state, float hold)
    {
        if (state == _state && Mathf.Approximately(hold, _hold)) return;
        _state = state;
        _hold = hold;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        if (_state == HelpItemState.NotOwned)
        {
            Arc(vh, Vector2.zero, DotRadius, DotRadius * 0.5f, 0f, 360f, UsedColor);
            return;
        }

        bool active = _state == HelpItemState.Active;
        Color line = _state == HelpItemState.Used ? UsedColor : ReadyColor;
        Color icon = active ? ActiveIconColor : line;

        float r = FrameRadius;
        Triangle(vh, new Vector2(0f, r), new Vector2(r, 0f), new Vector2(0f, -r), InsideColor);
        Triangle(vh, new Vector2(0f, r), new Vector2(0f, -r), new Vector2(-r, 0f), InsideColor);
        Frame(vh, r, active ? ActiveFrameWidth : FrameWidth, line);

        if (active)
        {
            Color soft = line;
            soft.a *= 0.55f;
            Frame(vh, r + SecondFrameGap, FrameWidth, soft);
        }

        DrawIcon(vh, IconScale * r / 25f, icon);

        if (_hold > 0f)
        {
            Color back = RingColor;
            back.a *= 0.18f;
            Arc(vh, Vector2.zero, RingWidth, RingRadius, 0f, 360f, back);
            Arc(vh, Vector2.zero, RingWidth, RingRadius, 90f, 90f - 360f * _hold, RingColor);
        }
    }

    private void DrawIcon(VertexHelper vh, float s, Color c)
    {
        switch (Item)
        {
            case HelpItem.Checkpoint:   // a flag
                Line(vh, new Vector2(-6f, -13f) * s, new Vector2(-6f, 13f) * s, 2.4f * s, c);
                Line(vh, new Vector2(-13f, -13f) * s, new Vector2(9f, -13f) * s, 2.4f * s, c);
                Triangle(vh, new Vector2(-6f, 13f) * s, new Vector2(10f, 7f) * s, new Vector2(-6f, 1f) * s, c);
                break;

            case HelpItem.Shield:       // half a shell around a dot
                Arc(vh, Vector2.zero, 5.5f * s, 2.75f * s, 0f, 360f, c);
                Arc(vh, Vector2.zero, 3.4f * s, 13f * s, 90f, 270f, c);
                for (int i = 0; i < 5; i++)
                    Arc(vh, Vector2.zero, 1.6f * s, 13f * s, -78f + i * 34f, -60f + i * 34f, c);
                break;

            case HelpItem.Reboot:       // a turning arrow
                Arc(vh, Vector2.zero, 3f * s, 11f * s, 50f, -235f, c);
                Vector2 tip = new Vector2(Mathf.Cos(50f * Mathf.Deg2Rad), Mathf.Sin(50f * Mathf.Deg2Rad)) * 11f * s;
                Triangle(vh, tip + new Vector2(-8f, 1.5f) * s, tip + new Vector2(3f, 6.5f) * s, tip + new Vector2(2f, -5f) * s, c);
                break;
        }
    }

    // ------------------------------------------------------------------
    // SHAPES
    // ------------------------------------------------------------------
    private static void Frame(VertexHelper vh, float radius, float width, Color c)
    {
        // 4 flat pieces that meet exactly at the corners
        float a = radius + width * 0.7071f, b = radius - width * 0.7071f;
        Vector2[] d = Directions;

        for (int i = 0; i < 4; i++)
        {
            Vector2 from = d[i], to = d[(i + 1) % 4];
            Quad(vh, from * a, to * a, to * b, from * b, c);
        }
    }

    private static readonly Vector2[] Directions = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

    private static void Line(VertexHelper vh, Vector2 from, Vector2 to, float width, Color c)
    {
        Vector2 along = (to - from).normalized;
        Vector2 side = new Vector2(-along.y, along.x) * (width * 0.5f);
        Quad(vh, from + side, to + side, to - side, from - side, c);
    }

    // degrees, 0 = right, counter-clockwise. "radius" is the middle of the line.
    private static void Arc(VertexHelper vh, Vector2 center, float width, float radius, float from, float to, Color c)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f));
        float inner = Mathf.Max(0f, radius - width * 0.5f), outer = radius + width * 0.5f;
        Vector2 before = Direction(from);

        for (int i = 1; i <= steps; i++)
        {
            Vector2 now = Direction(Mathf.Lerp(from, to, i / (float)steps));
            Quad(vh, center + before * outer, center + now * outer, center + now * inner, center + before * inner, c);
            before = now;
        }
    }

    private static Vector2 Direction(float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a, color, Vector4.zero);
        vh.AddVert(b, color, Vector4.zero);
        vh.AddVert(c, color, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a, color, Vector4.zero);
        vh.AddVert(b, color, Vector4.zero);
        vh.AddVert(c, color, Vector4.zero);
        vh.AddVert(d, color, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
