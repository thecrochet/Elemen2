using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The gamepad of the CONTROLS page, drawn by code as neon line art (no picture), with the lines to the texts:
// double outline, shoulders behind the triggers, double rings and ticks on the sticks, panel lines, a soft glow, a pink curve under it.
//
// The drawing lives in its own units: the pad is about 910 wide, (0,0) is its middle.
// ControlsPanel says which buttons are used and where each line goes. The mesh is rebuilt only then.
// Button names are the ones of the Input System: buttonSouth, leftStick, rightTrigger, start, select...
//
// THE LINES NEVER CROSS A BUTTON: each one goes straight out of the pad (or down between the cross and the right stick),
// and turns only where there is no button any more. Move a button here = check its line too (Spot).
[RequireComponent(typeof(CanvasRenderer))]
public class GamepadGraphic : MaskableGraphic
{
    public enum Side { Left, Right, Bottom }

    // one button: where it is, where its line leaves the pad, and on which side its text goes
    public struct Spot
    {
        public Vector2 Position;
        public Vector2 Edge;      // where the line touches the button (so it never covers its letter)
        public Vector2 Corner;    // a first turn, inside the pad (X, START and SELECT). The other ones: the same as Edge
        public Vector2 Bend;      // the line goes Edge -> Corner -> Bend -> (outside the pad) -> the text
        public Side Side;
    }

    private struct Wire
    {
        public Vector2 From;
        public Vector2 Corner;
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

    [Header("Details")]
    [Tooltip("The second, thin outline: its distance from the first one, in pad units.")]
    [Min(0f)] public float InnerOutline = 13f;
    [Tooltip("Second outline, shoulders, panel lines, ticks of the sticks.")]
    [Range(0f, 1f)] public float DetailAlpha = 0.4f;
    [Min(0.5f)] public float DetailWidth = 1.5f;
    [Tooltip("The light around the outline and around the used buttons.")]
    [Range(0f, 1f)] public float GlowAlpha = 0.1f;
    [Tooltip("How far this light goes.")]
    [Min(0f)] public float GlowSize = 24f;
    [Tooltip("Behind LT, RT, LB and RB: hides the lines of the body under them. Alpha 0 = nothing hidden.")]
    public Color ButtonBack = new Color(0f, 0.03f, 0.05f, 1f);

    [Header("The curve under the pad")]
    public Color CurveColor = new Color(1f, 0.2f, 0.6f, 0.85f);
    [Tooltip("Its middle, in pad units.")]
    public float CurveY = -368f;
    [Tooltip("Half of its length, and how much its two ends go up.")]
    [Min(0f)] public float CurveLength = 400f;
    public float CurveRise = 24f;

    private readonly Dictionary<string, Color> _used = new Dictionary<string, Color>();
    private readonly List<Wire> _wires = new List<Wire>();

    // right half of the body, from the top middle to the bottom middle (the left half is its mirror)
    private static readonly Vector2[] HalfBody =
    {
        new Vector2(0f, 224f), new Vector2(60f, 224f), new Vector2(117f, 225f), new Vector2(200f, 231f), new Vector2(290f, 229f),
        new Vector2(345f, 203f), new Vector2(378f, 152f), new Vector2(402f, 75f), new Vector2(424f, -20f), new Vector2(441f, -112f),
        new Vector2(452f, -200f), new Vector2(442f, -262f), new Vector2(412f, -299f), new Vector2(370f, -309f), new Vector2(330f, -289f),
        new Vector2(286f, -232f), new Vector2(228f, -172f), new Vector2(182f, -150f), new Vector2(120f, -145f), new Vector2(60f, -145f),
        new Vector2(0f, -145f)
    };

    // lines that only decorate, right half (the left half is their mirror)
    private static readonly Vector2[][] Shoulders =
    {
        new[] { new Vector2(112f, 226f), new Vector2(142f, 247f), new Vector2(172f, 274f), new Vector2(214f, 288f) },
        new[] { new Vector2(130f, 227f), new Vector2(156f, 243f), new Vector2(184f, 262f), new Vector2(214f, 272f) },
        new[] { new Vector2(150f, 229f), new Vector2(172f, 240f), new Vector2(192f, 251f), new Vector2(214f, 257f) },
        new[] { new Vector2(326f, 280f), new Vector2(356f, 262f), new Vector2(377f, 232f), new Vector2(385f, 190f), new Vector2(386f, 140f) },
        new[] { new Vector2(326f, 264f), new Vector2(348f, 249f), new Vector2(364f, 222f), new Vector2(370f, 178f) },
        new[] { new Vector2(326f, 248f), new Vector2(339f, 238f), new Vector2(351f, 218f), new Vector2(355f, 196f) }
    };

    private static readonly Vector2[][] Panel =
    {
        new[] { new Vector2(192f, 204f), new Vector2(160f, 204f), new Vector2(98f, 142f), new Vector2(0f, 142f) },   // the plate under the shoulders
        new[] { new Vector2(150f, 180f), new Vector2(118f, 148f), new Vector2(60f, 148f) },
        new[] { new Vector2(418f, -141f), new Vector2(396f, -164f) },                                                // the grips
        new[] { new Vector2(412f, -156f), new Vector2(378f, -186f) },
        new[] { new Vector2(392f, -181f), new Vector2(372f, -192f) },
        new[] { new Vector2(166f, -123f), new Vector2(212f, -128f), new Vector2(262f, -160f) },
        new[] { new Vector2(0f, -124f), new Vector2(26f, -124f) },
        new[] { new Vector2(0f, -131f), new Vector2(18f, -131f) }
    };

    private static List<Vector2> _body, _inner;   // the smooth outlines, made once
    private static float _innerDistance;

    // ------------------------------------------------------------------
    // WHERE THE BUTTONS ARE
    // ------------------------------------------------------------------
    private const float Out = 366f;       // past this, there is no button on the sides
    private const float Between = 36f;    // START and SELECT go down here, between the cross and the right stick

    public static bool TryGetSpot(string control, out Spot spot)
    {
        switch (control)
        {
            case "leftTrigger": spot = Make(-270f, 262f, -322f, Side.Left); return true;
            case "leftShoulder": spot = Make(-262f, 199f, -330f, Side.Left); return true;
            case "leftStick":
            case "leftStickPress": spot = Make(-235f, 72f, -305f, Side.Left); return true;
            case "dpad": spot = Make(-125f, -28f, -181f, Side.Left); return true;

            case "rightTrigger": spot = Make(270f, 262f, 322f, Side.Right); return true;
            case "rightShoulder": spot = Make(262f, 199f, 330f, Side.Right); return true;
            // X leaves from above and passes between Y and RB
            case "buttonWest":
                spot = Make(184f, 72f, 184f, Side.Right);
                spot.Edge = new Vector2(184f, 96f);
                spot.Corner = new Vector2(184f, 164f);
                spot.Bend = new Vector2(Out, 164f);
                return true;
            case "buttonNorth": spot = Make(235f, 123f, 259f, Side.Right); return true;
            case "buttonEast": spot = Make(286f, 72f, 310f, Side.Right); return true;
            case "buttonSouth": spot = Make(235f, 21f, 259f, Side.Right); return true;
            case "rightStick":
            case "rightStickPress": spot = Make(125f, -28f, 195f, Side.Right); return true;

            case "select": spot = Down(-55f); return true;
            case "start": spot = Down(55f); return true;
        }

        spot = default;
        return false;
    }

    private static Spot Make(float x, float y, float edge, Side side)
    {
        return new Spot
        {
            Position = new Vector2(x, y), Edge = new Vector2(edge, y), Corner = new Vector2(edge, y),
            Bend = new Vector2(side == Side.Left ? -Out : Out, y), Side = side
        };
    }

    private static Spot Down(float x)
    {
        float middle = Mathf.Sign(x) * Between;
        return new Spot
        {
            Position = new Vector2(x, 82f), Edge = new Vector2(x, 72f), Corner = new Vector2(middle, 52f),
            Bend = new Vector2(middle, -112f), Side = Side.Bottom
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
            From = spot.Edge * Zoom, Corner = spot.Corner * Zoom, Bend = spot.Bend * Zoom, Elbow = elbow, To = end, Color = tint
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
        MakeBody();

        Color body = Fade(color, BodyAlpha);
        Color detail = Fade(color, DetailAlpha);

        // the light first, everything else over it
        Glow(vh, _body, Fade(color, GlowAlpha), true);
        DrawCurve(vh);

        Line(vh, _body, true, LineWidth, body);
        Line(vh, _inner, true, DetailWidth, detail);
        for (int side = -1; side <= 1; side += 2)
        {
            foreach (Vector2[] line in Shoulders) Line(vh, Smooth(Mirror(line, side), false), false, DetailWidth, detail);
            foreach (Vector2[] line in Panel) Line(vh, Mirror(line, side), false, DetailWidth, detail);
        }

        Bar(vh, "leftTrigger", -270f, 262f, 104f, 50f, 20f);
        Bar(vh, "rightTrigger", 270f, 262f, 104f, 50f, 20f);
        Bar(vh, "leftShoulder", -262f, 199f, 136f, 34f, 14f);
        Bar(vh, "rightShoulder", 262f, 199f, 136f, 34f, 14f);

        Stick(vh, "leftStick", -235f, 72f);
        Stick(vh, "rightStick", 125f, -28f);
        Cross(vh, "dpad", -125f, -28f);

        Round(vh, "buttonNorth", 235f, 123f, 24f);
        Round(vh, "buttonSouth", 235f, 21f, 24f);
        Round(vh, "buttonWest", 184f, 72f, 24f);
        Round(vh, "buttonEast", 286f, 72f, 24f);

        Bar(vh, "select", -55f, 82f, 38f, 20f, 9f);
        Bar(vh, "start", 55f, 82f, 38f, 20f, 9f);

        foreach (Wire wire in _wires)
        {
            // already in canvas units
            Strip(vh, new[] { wire.From, wire.Corner, wire.Bend, wire.Elbow, wire.To }, false, WireWidth - 1f, 1f, wire.Color, 1f, false);
            Disc(vh, wire.From, 5f, wire.Color);
            Disc(vh, wire.To, 5f, wire.Color);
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
        Vector2 center = new Vector2(x, y);
        if (used) Fill(vh, center, Circle(center, radius), line);
        Line(vh, Circle(center, radius), true, LineWidth, line);
        Line(vh, Circle(center, radius - 5f), true, DetailWidth, Fade(line, line.a * 0.45f));
    }

    // from the outside: a thin ring with its ticks, the big ring, the ring of the cap, the cap
    private void Stick(VertexHelper vh, string control, float x, float y)
    {
        bool used = Look(control, out Color line);
        Vector2 center = new Vector2(x, y);
        Color thin = Fade(line, line.a * 0.55f);

        if (used) Fill(vh, center, Circle(center, 60f), line);
        else FillFlat(vh, center, Circle(center, 33f), Fade(line, line.a * 0.3f));

        Line(vh, Circle(center, 68f), true, DetailWidth, thin);
        Line(vh, Circle(center, 59f), true, LineWidth, line);
        Line(vh, Circle(center, 41f), true, LineWidth, line);
        Line(vh, Circle(center, 34f), true, DetailWidth, thin);

        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            bool big = i % 2 == 0;
            Line(vh, new[] { center + way * (big ? 46f : 62f), center + way * (big ? 69f : 71f) }, false, DetailWidth, thin);
        }
    }

    private void Bar(VertexHelper vh, string control, float x, float y, float width, float height, float corner)
    {
        bool used = Look(control, out Color line);
        Vector2 center = new Vector2(x, y);
        List<Vector2> shape = RoundBox(center, width, height, corner);

        if (height > 30f && ButtonBack.a > 0f) FillFlat(vh, center, shape, ButtonBack);
        if (used) Fill(vh, center, shape, line);
        Line(vh, shape, true, LineWidth, line);
        if (height > 30f) Line(vh, RoundBox(center, width - 10f, height - 10f, corner - 5f), true, DetailWidth, Fade(line, line.a * 0.35f));
    }

    private void Cross(VertexHelper vh, string control, float x, float y)
    {
        bool used = Look(control, out Color line);
        Vector2 center = new Vector2(x, y);
        List<Vector2> shape = Plus(center, 54f, 21f);

        if (used) Fill(vh, center, shape, line);
        Line(vh, shape, true, LineWidth, line);
        Line(vh, Plus(center, 46f, 13f), true, DetailWidth, Fade(line, line.a * 0.55f));
    }

    // a thin smile of light, that disappears at its two ends
    private void DrawCurve(VertexHelper vh)
    {
        if (CurveColor.a <= 0f || CurveLength <= 0f) return;

        const int steps = 40;
        Vector2[] points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = i * 2f / steps - 1f;
            points[i] = new Vector2(t * CurveLength, CurveY + t * t * CurveRise);
        }

        Strip(vh, points, false, 0f, GlowSize * 0.7f, Fade(CurveColor, CurveColor.a * 0.05f), Zoom, true);
        Strip(vh, points, false, 0f, GlowSize * 0.3f, Fade(CurveColor, CurveColor.a * 0.15f), Zoom, true);
        Strip(vh, points, false, LineWidth - 1.5f, 1f, CurveColor, Zoom, true);
    }

    // ------------------------------------------------------------------
    // SHAPES (pad units)
    // ------------------------------------------------------------------
    private void MakeBody()
    {
        if (_body == null)
        {
            List<Vector2> points = new List<Vector2>(HalfBody);
            for (int i = HalfBody.Length - 2; i > 0; i--) points.Add(new Vector2(-HalfBody[i].x, HalfBody[i].y));
            _body = Smooth(points, true);
            _inner = null;
        }

        if (_inner != null && _innerDistance == InnerOutline) return;
        _innerDistance = InnerOutline;
        _inner = new List<Vector2>(_body.Count);
        for (int i = 0; i < _body.Count; i++) _inner.Add(_body[i] - Normal(_body, i, true) * InnerOutline);   // the points turn like a clock: the normal looks outside
    }

    private static List<Vector2> Mirror(Vector2[] line, int side)
    {
        List<Vector2> points = new List<Vector2>(line.Length);
        foreach (Vector2 p in line) points.Add(new Vector2(p.x * side, p.y));
        return points;
    }

    // a soft curve through the points
    private static List<Vector2> Smooth(List<Vector2> points, bool closed)
    {
        const int cuts = 6;
        int count = points.Count;
        List<Vector2> smooth = new List<Vector2>(count * cuts);

        for (int i = 0; i < (closed ? count : count - 1); i++)
        {
            Vector2 a = points[closed ? (i - 1 + count) % count : Mathf.Max(i - 1, 0)];
            Vector2 b = points[i];
            Vector2 c = points[(i + 1) % count];
            Vector2 d = points[closed ? (i + 2) % count : Mathf.Min(i + 2, count - 1)];

            for (int s = 0; s < cuts; s++)
            {
                float t = s / (float)cuts;
                smooth.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t)
                                   + (3f * b - a - 3f * c + d) * (t * t * t)));
            }
        }

        if (!closed) smooth.Add(points[count - 1]);
        return smooth;
    }

    private static List<Vector2> Circle(Vector2 center, float radius)
    {
        const int parts = 48;
        List<Vector2> points = new List<Vector2>(parts);
        for (int i = 0; i < parts; i++)
        {
            float a = -i * Mathf.PI * 2f / parts;
            points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        return points;
    }

    private static List<Vector2> RoundBox(Vector2 center, float width, float height, float corner)
    {
        List<Vector2> shape = new List<Vector2>(28);
        Vector2 half = new Vector2(width * 0.5f - corner, height * 0.5f - corner);

        for (int side = 0; side < 4; side++)
        {
            Vector2 middle = center + new Vector2(side == 0 || side == 3 ? half.x : -half.x, side < 2 ? half.y : -half.y);
            for (int i = 0; i <= 6; i++)
            {
                float a = (side * 90f + i * 15f) * Mathf.Deg2Rad;
                shape.Add(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * corner);
            }
        }
        return shape;
    }

    private static List<Vector2> Plus(Vector2 c, float arm, float half)
    {
        return new List<Vector2>
        {
            c + new Vector2(half, arm), c + new Vector2(half, half), c + new Vector2(arm, half),
            c + new Vector2(arm, -half), c + new Vector2(half, -half), c + new Vector2(half, -arm),
            c + new Vector2(-half, -arm), c + new Vector2(-half, -half), c + new Vector2(-arm, -half),
            c + new Vector2(-arm, half), c + new Vector2(-half, half), c + new Vector2(-half, arm)
        };
    }

    // ------------------------------------------------------------------
    // MESH
    // ------------------------------------------------------------------
    private static Color Fade(Color c, float alpha)
    {
        c.a = alpha;
        return c;
    }

    // points in pad units
    private void Line(VertexHelper vh, IList<Vector2> points, bool closed, float width, Color c)
    {
        Strip(vh, points, closed, Mathf.Max(0f, width - 1f), 1f, c, Zoom, false);
    }

    // the light of a closed shape: stronger near the line. inside = on its two sides (a small shape has no room for that)
    private void Glow(VertexHelper vh, IList<Vector2> points, Color c, bool inside)
    {
        if (GlowSize <= 0f || c.a <= 0f) return;
        Strip(vh, points, true, 0f, GlowSize, Fade(c, c.a * 0.3f), Zoom, false, inside);
        Strip(vh, points, true, 0f, GlowSize * 0.4f, Fade(c, c.a * 0.7f), Zoom, false, inside);
    }

    // a used button: its light around it, then its soft fill
    private void Fill(VertexHelper vh, Vector2 middle, List<Vector2> points, Color line)
    {
        Glow(vh, points, Fade(line, line.a * GlowAlpha * 1.6f), false);
        FillFlat(vh, middle, points, Fade(line, line.a * UsedFill));
    }

    private void FillFlat(VertexHelper vh, Vector2 middle, List<Vector2> points, Color c)
    {
        int center = vh.currentVertCount;
        Color32 tint = c;
        vh.AddVert(middle * Zoom, tint, Vector4.zero);
        foreach (Vector2 p in points) vh.AddVert(p * Zoom, tint, Vector4.zero);

        for (int i = 0; i < points.Count; i++)
            vh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % points.Count);
    }

    // the direction across the line at one of its points, a little longer in a corner so the line keeps its width
    private static Vector2 Normal(IList<Vector2> points, int i, bool closed)
    {
        int count = points.Count;
        Vector2 before = Vector2.zero, after = Vector2.zero;

        // two points can be at the same place (a line with no corner): look further
        for (int k = 1; k < count && before == Vector2.zero; k++)
        {
            if (!closed && i - k < 0) break;
            before = points[i] - points[(i - k + count) % count];
        }
        for (int k = 1; k < count && after == Vector2.zero; k++)
        {
            if (!closed && i + k >= count) break;
            after = points[(i + k) % count] - points[i];
        }

        before.Normalize();
        after.Normalize();
        if (before == Vector2.zero) before = after;
        if (after == Vector2.zero) after = before;

        Vector2 n = new Vector2(-(before.y + after.y), before.x + after.x);
        if (n.sqrMagnitude < 0.0001f) n = new Vector2(-after.y, after.x);
        n.Normalize();
        return n / Mathf.Max(0.5f, Vector2.Dot(n, new Vector2(-after.y, after.x)));
    }

    // A line of any shape. Across it: nothing, full, full, nothing. A small soft border = a smooth line, a big one = a light.
    // width and soft are in canvas units, the points are multiplied by scale. fadeEnds = it disappears at its two ends
    private static void Strip(VertexHelper vh, IList<Vector2> points, bool closed, float width, float soft, Color c, float scale, bool fadeEnds, bool bothSides = true)
    {
        // which side is outside: it depends on the way the points turn
        float turn = 0f;
        if (!bothSides) for (int i = 0; i < points.Count; i++) turn += points[i].x * points[(i + 1) % points.Count].y - points[(i + 1) % points.Count].x * points[i].y;
        float softBack = turn < 0f ? 0f : soft, softFront = turn > 0f ? 0f : soft;

        int count = points.Count;
        int first = vh.currentVertCount;

        for (int i = 0; i < count; i++)
        {
            Vector2 n = Normal(points, i, closed);
            Vector2 p = points[i] * scale;
            Color full = c;
            if (fadeEnds) full.a *= Mathf.Sin(Mathf.PI * i / (count - 1));
            Color clear = Fade(full, 0f);

            vh.AddVert(p - n * (width * 0.5f + softBack), clear, Vector4.zero);
            vh.AddVert(p - n * (width * 0.5f), full, Vector4.zero);
            vh.AddVert(p + n * (width * 0.5f), full, Vector4.zero);
            vh.AddVert(p + n * (width * 0.5f + softFront), clear, Vector4.zero);
        }

        for (int i = 0; i < (closed ? count : count - 1); i++)
        {
            int a = first + i * 4;
            int b = first + (i + 1) % count * 4;
            for (int k = 0; k < 3; k++)
            {
                vh.AddTriangle(a + k, a + k + 1, b + k + 1);
                vh.AddTriangle(a + k, b + k + 1, b + k);
            }
        }
    }

    // canvas units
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
}
