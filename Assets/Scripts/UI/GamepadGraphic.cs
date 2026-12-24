using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The gamepad of the CONTROLS page, drawn by code as neon line art (no picture), with the lines to the texts.
//
// The drawing lives in its own units: the pad is about 910 wide, (0,0) is its middle.
// ControlsPanel says which buttons are used and where each line goes. The mesh is rebuilt only then.
// Button names are the ones of the Input System: buttonSouth, leftStick, rightTrigger, start, select...
[RequireComponent(typeof(CanvasRenderer))]
public class GamepadGraphic : MaskableGraphic
{
    public enum Side { Left, Right, Bottom }

    // one button: where it is, where its line leaves the pad, and on which side its text goes
    public struct Spot
    {
        public Vector2 Position;
        public Vector2 Edge;      // where the line touches the button (so it never covers its letter)
        public Vector2 Bend;      // the line goes Edge -> Bend -> (straight across) -> the text
        public Side Side;
    }

    private struct Wire
    {
        public Vector2 From;
        public Vector2 Bend;
        public Vector2 Elbow;
        public Vector2 To;
        public Color Color;
    }

    [Header("Look")]
    [Min(0.5f)] public float LineWidth = 3f;
    [Tooltip("Lines from the buttons to the texts.")]
    [Min(0.5f)] public float WireWidth = 2f;
    [Range(0f, 1f)] public float BodyAlpha = 0.55f;
    [Tooltip("Buttons the game does not use.")]
    [Range(0f, 1f)] public float UnusedAlpha = 0.22f;
    [Tooltip("The soft fill inside a used button.")]
    [Range(0f, 1f)] public float UsedFill = 0.18f;
    [Tooltip("Size of the whole pad (1 = 910 wide).")]
    [Min(0.1f)] public float Zoom = 0.88f;

    private readonly Dictionary<string, Color> _used = new Dictionary<string, Color>();
    private readonly List<Wire> _wires = new List<Wire>();

    // right half of the body, from the top middle to the bottom middle (the left half is its mirror)
    private static readonly Vector2[] HalfBody =
    {
        new Vector2(0f, 158f), new Vector2(110f, 160f), new Vector2(210f, 172f), new Vector2(300f, 164f),
        new Vector2(366f, 112f), new Vector2(406f, 10f), new Vector2(440f, -110f), new Vector2(446f, -205f),
        new Vector2(404f, -255f), new Vector2(344f, -236f), new Vector2(276f, -160f), new Vector2(205f, -112f),
        new Vector2(110f, -100f), new Vector2(0f, -100f)
    };

    private static List<Vector2> _body;   // the smooth outline, made once

    // ------------------------------------------------------------------
    // WHERE THE BUTTONS ARE
    // ------------------------------------------------------------------
    public static bool TryGetSpot(string control, out Spot spot)
    {
        switch (control)
        {
            case "leftTrigger": spot = Make(-270f, 262f, -322f, 262f, -330f, 262f, Side.Left); return true;
            case "leftShoulder": spot = Make(-270f, 205f, -345f, 205f, -350f, 205f, Side.Left); return true;
            case "leftStick":
            case "leftStickPress": spot = Make(-235f, 72f, -289f, 72f, -300f, 72f, Side.Left); return true;
            case "dpad": spot = Make(-125f, -28f, -171f, -28f, -185f, -28f, Side.Left); return true;

            case "rightTrigger": spot = Make(270f, 262f, 322f, 262f, 330f, 262f, Side.Right); return true;
            case "rightShoulder": spot = Make(270f, 205f, 345f, 205f, 350f, 205f, Side.Right); return true;
            // X leaves from above, so its line does not cross Y and B
            case "buttonWest": spot = Make(184f, 72f, 184f, 96f, 184f, 156f, Side.Right); return true;
            case "buttonNorth": spot = Make(235f, 123f, 259f, 123f, 290f, 123f, Side.Right); return true;
            case "buttonEast": spot = Make(286f, 72f, 310f, 72f, 330f, 72f, Side.Right); return true;
            case "buttonSouth": spot = Make(235f, 21f, 259f, 21f, 290f, 21f, Side.Right); return true;
            case "rightStick":
            case "rightStickPress": spot = Make(125f, -28f, 179f, -28f, 190f, -28f, Side.Right); return true;

            case "select": spot = Make(-55f, 82f, -55f, 72f, -55f, -120f, Side.Bottom); return true;
            case "start": spot = Make(55f, 82f, 55f, 72f, 55f, -120f, Side.Bottom); return true;
        }

        spot = default;
        return false;
    }

    private static Spot Make(float x, float y, float edgeX, float edgeY, float bendX, float bendY, Side side)
    {
        return new Spot
        {
            Position = new Vector2(x, y), Edge = new Vector2(edgeX, edgeY), Bend = new Vector2(bendX, bendY), Side = side
        };
    }

    // ------------------------------------------------------------------
    // CALLED BY THE CONTROLS PANEL
    // ------------------------------------------------------------------
    public void Clear()
    {
        _used.Clear();
        _wires.Clear();
        SetVerticesDirty();
    }

    public void Use(string control, Color tint)
    {
        _used[Same(control)] = tint;
        SetVerticesDirty();
    }

    // elbow and end: positions inside this object (canvas units)
    public void AddWire(Spot spot, Vector2 elbow, Vector2 end, Color tint)
    {
        _wires.Add(new Wire
        {
            From = spot.Edge * Zoom, Bend = spot.Bend * Zoom, Elbow = elbow, To = end, Color = tint
        });
        SetVerticesDirty();
    }

    // pressing a stick lights the stick
    private static string Same(string control)
    {
        if (control == "leftStickPress") return "leftStick";
        if (control == "rightStickPress") return "rightStick";
        return control;
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (_body == null) _body = SmoothBody();

        // the body: a very soft fill would need triangles across the grips, a line is enough here
        Outline(vh, _body, LineWidth, Fade(color, BodyAlpha));

        Bar(vh, "leftTrigger", -270f, 262f, 104f, 50f, 20f);
        Bar(vh, "rightTrigger", 270f, 262f, 104f, 50f, 20f);
        Bar(vh, "leftShoulder", -270f, 205f, 150f, 34f, 14f);
        Bar(vh, "rightShoulder", 270f, 205f, 150f, 34f, 14f);

        Stick(vh, "leftStick", -235f, 72f);
        Stick(vh, "rightStick", 125f, -28f);
        Cross(vh, "dpad", -125f, -28f, 46f, 16f);

        Round(vh, "buttonNorth", 235f, 123f, 24f);
        Round(vh, "buttonSouth", 235f, 21f, 24f);
        Round(vh, "buttonWest", 184f, 72f, 24f);
        Round(vh, "buttonEast", 286f, 72f, 24f);

        Bar(vh, "select", -55f, 82f, 38f, 20f, 9f);
        Bar(vh, "start", 55f, 82f, 38f, 20f, 9f);

        foreach (Wire wire in _wires)
        {
            Color c = wire.Color;
            Segment(vh, wire.From, wire.Bend, WireWidth, c);
            Segment(vh, wire.Bend, wire.Elbow, WireWidth, c);
            Segment(vh, wire.Elbow, wire.To, WireWidth, c);
            Disc(vh, wire.From, 5f, c);
            Disc(vh, wire.To, 5f, c);
        }
    }

    private bool Look(string control, out Color line)
    {
        bool used = _used.TryGetValue(control, out Color tint);
        line = used ? tint : Fade(color, UnusedAlpha);
        return used;
    }

    private void Round(VertexHelper vh, string control, float x, float y, float radius)
    {
        bool used = Look(control, out Color line);
        Vector2 center = new Vector2(x, y) * Zoom;
        if (used) Disc(vh, center, radius * Zoom, Fade(line, line.a * UsedFill));
        Ring(vh, center, radius * Zoom, LineWidth, line);
    }

    private void Stick(VertexHelper vh, string control, float x, float y)
    {
        bool used = Look(control, out Color line);
        Vector2 center = new Vector2(x, y) * Zoom;
        if (used) Disc(vh, center, 36f * Zoom, Fade(line, line.a * UsedFill));
        Ring(vh, center, 54f * Zoom, LineWidth, line);
        Ring(vh, center, 36f * Zoom, LineWidth * 0.7f, line);
    }

    private void Bar(VertexHelper vh, string control, float x, float y, float width, float height, float corner)
    {
        bool used = Look(control, out Color line);
        List<Vector2> shape = new List<Vector2>(24);
        Vector2 half = new Vector2(width * 0.5f - corner, height * 0.5f - corner);

        for (int side = 0; side < 4; side++)
        {
            Vector2 middle = new Vector2(x + (side == 0 || side == 3 ? half.x : -half.x), y + (side < 2 ? half.y : -half.y));
            for (int i = 0; i <= 5; i++)
            {
                float a = (side * 90f + i * 18f) * Mathf.Deg2Rad;
                shape.Add(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * corner);
            }
        }

        if (used) Fan(vh, new Vector2(x, y), shape, Fade(line, line.a * UsedFill));
        Outline(vh, shape, LineWidth, line);
    }

    private void Cross(VertexHelper vh, string control, float x, float y, float arm, float half)
    {
        bool used = Look(control, out Color line);
        Vector2 c = new Vector2(x, y);
        List<Vector2> shape = new List<Vector2>
        {
            c + new Vector2(half, arm), c + new Vector2(half, half), c + new Vector2(arm, half),
            c + new Vector2(arm, -half), c + new Vector2(half, -half), c + new Vector2(half, -arm),
            c + new Vector2(-half, -arm), c + new Vector2(-half, -half), c + new Vector2(-arm, -half),
            c + new Vector2(-arm, half), c + new Vector2(-half, half), c + new Vector2(-half, arm)
        };

        if (used) Fan(vh, c, shape, Fade(line, line.a * UsedFill));
        Outline(vh, shape, LineWidth, line);
    }

    // a soft curve through the points of the body, then its mirror
    private static List<Vector2> SmoothBody()
    {
        List<Vector2> points = new List<Vector2>(HalfBody);
        for (int i = HalfBody.Length - 2; i > 0; i--)
            points.Add(new Vector2(-HalfBody[i].x, HalfBody[i].y));

        List<Vector2> smooth = new List<Vector2>(points.Count * 6);
        int count = points.Count;

        for (int i = 0; i < count; i++)
        {
            Vector2 a = points[(i - 1 + count) % count];
            Vector2 b = points[i];
            Vector2 c = points[(i + 1) % count];
            Vector2 d = points[(i + 2) % count];

            for (int s = 0; s < 6; s++)
            {
                float t = s / 6f;
                smooth.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t)
                                   + (3f * b - a - 3f * c + d) * (t * t * t)));
            }
        }

        return smooth;
    }

    // ------------------------------------------------------------------
    // SMALL SHAPES
    // ------------------------------------------------------------------
    private static Color Fade(Color c, float alpha)
    {
        c.a = alpha;
        return c;
    }

    // a closed line. Points are in pad units.
    private void Outline(VertexHelper vh, List<Vector2> points, float width, Color c)
    {
        int count = points.Count;
        int first = vh.currentVertCount;
        Color32 tint = c;

        for (int i = 0; i < count; i++)
        {
            Vector2 before = (points[i] - points[(i - 1 + count) % count]).normalized;
            Vector2 after = (points[(i + 1) % count] - points[i]).normalized;
            Vector2 n = new Vector2(-(before.y + after.y), before.x + after.x);
            if (n.sqrMagnitude < 0.0001f) n = new Vector2(-after.y, after.x);
            n.Normalize();

            // corners: a little longer so the line keeps its width
            float straight = Mathf.Max(0.5f, Vector2.Dot(n, new Vector2(-after.y, after.x)));
            Vector2 offset = n * (width * 0.5f / straight);
            Vector2 p = points[i] * Zoom;
            vh.AddVert(p - offset, tint, Vector4.zero);
            vh.AddVert(p + offset, tint, Vector4.zero);
        }

        for (int i = 0; i < count; i++)
        {
            int a = first + i * 2;
            int b = first + (i + 1) % count * 2;
            vh.AddTriangle(a, a + 1, b + 1);
            vh.AddTriangle(a, b + 1, b);
        }
    }

    private void Fan(VertexHelper vh, Vector2 middle, List<Vector2> points, Color c)
    {
        int center = vh.currentVertCount;
        Color32 tint = c;
        vh.AddVert(middle * Zoom, tint, Vector4.zero);
        foreach (Vector2 p in points) vh.AddVert(p * Zoom, tint, Vector4.zero);

        for (int i = 0; i < points.Count; i++)
            vh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % points.Count);
    }

    private static void Disc(VertexHelper vh, Vector2 center, float radius, Color c)
    {
        const int Parts = 28;
        int first = vh.currentVertCount;
        Color32 tint = c;
        vh.AddVert(center, tint, Vector4.zero);

        for (int i = 0; i < Parts; i++)
        {
            float a = i * Mathf.PI * 2f / Parts;
            vh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, tint, Vector4.zero);
        }

        for (int i = 0; i < Parts; i++)
            vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % Parts);
    }

    private static void Ring(VertexHelper vh, Vector2 center, float radius, float width, Color c)
    {
        const int Parts = 40;
        int first = vh.currentVertCount;
        Color32 tint = c;

        for (int i = 0; i < Parts; i++)
        {
            float a = i * Mathf.PI * 2f / Parts;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            vh.AddVert(center + d * (radius - width * 0.5f), tint, Vector4.zero);
            vh.AddVert(center + d * (radius + width * 0.5f), tint, Vector4.zero);
        }

        for (int i = 0; i < Parts; i++)
        {
            int a = first + i * 2;
            int b = first + (i + 1) % Parts * 2;
            vh.AddTriangle(a, a + 1, b + 1);
            vh.AddTriangle(a, b + 1, b);
        }
    }

    private static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 c)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.01f) return;

        Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
        int v = vh.currentVertCount;
        vh.AddVert(a - n, c, Vector4.zero);
        vh.AddVert(a + n, c, Vector4.zero);
        vh.AddVert(b + n, c, Vector4.zero);
        vh.AddVert(b - n, c, Vector4.zero);
        vh.AddTriangle(v, v + 1, v + 2);
        vh.AddTriangle(v, v + 2, v + 3);
    }
}
