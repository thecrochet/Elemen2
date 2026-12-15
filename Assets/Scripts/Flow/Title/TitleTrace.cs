using UnityEngine;
using UnityEngine.UI;

// TitleTrace: the glowing lines of the world reveal. They run along the outline of the lit route, then straighten into
// the double title frame. Put it on a full-screen RectTransform (pivot in the middle) of a Screen Space Overlay canvas,
// with the material M_Title_Trace (shader Elemento/Title/TitleTrace).
//
// SetShape() gives the outline (top and bottom edge of the route, in screen shares) and the frame: the mesh is built
// ONCE, each piece of line knowing both places. SetState() then only changes 3 numbers of the material: the shader
// moves the lines, nothing is rebuilt and no garbage is made while it plays.
public class TitleTrace : MaskableGraphic
{
    [Tooltip("The inner frame line starts this far inside the route outline (screen heights), so the two lines do not overlap at the start.")]
    [Min(0f)] public float InnerOffset = 0.006f;

    private static readonly int DrawId = Shader.PropertyToID("_Draw");
    private static readonly int MorphId = Shader.PropertyToID("_Morph");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");

    private Vector2[] _top;      // the top edge of the route, left to right (screen shares)
    private Vector2[] _bottom;   // the bottom edge of the route, left to right
    private Vector2[] _path;     // scratch: one half of a frame rectangle
    private Rect _outer;
    private Rect _inner;
    private float _aspect = 16f / 9f;
    private bool _hasShape;
    private Material _copy;      // our own copy, so the asset never changes
    private Vector2 _sentSize;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;

        // the shader reads 3 extra channels of the vertices
        if (canvas != null)
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                                               | AdditionalCanvasShaderChannels.TexCoord2
                                               | AdditionalCanvasShaderChannels.TexCoord3;

        if (Application.isPlaying && m_Material != null)
        {
            _copy = new Material(m_Material);
            material = _copy;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_copy != null) Destroy(_copy);
    }

    // top / bottom: the same number of points (at least 2), left to right. outer / inner: the frame (screen shares).
    public void SetShape(Vector2[] top, Vector2[] bottom, Rect outer, Rect inner, float aspect)
    {
        if (top == null || bottom == null || top.Length < 2 || top.Length != bottom.Length) return;

        _top = top;
        _bottom = bottom;
        _outer = outer;
        _inner = inner;
        _aspect = Mathf.Max(aspect, 0.1f);
        _path = new Vector2[top.Length];
        _hasShape = true;
        SetVerticesDirty();
    }

    // draw: how much of the route is traced (0..1), morph: route -> frame (0..1), alpha: strength (0..1)
    public void SetState(float draw, float morph, float alpha)
    {
        if (_copy == null) return;
        _copy.SetFloat(DrawId, draw);
        _copy.SetFloat(MorphId, morph);
        _copy.SetFloat(AlphaId, alpha);
    }

    private void LateUpdate()
    {
        if (_copy == null) return;

        Vector2 size = rectTransform.rect.size;
        if (size == _sentSize) return;

        _sentSize = size;
        _copy.SetVector(RectSizeId, size);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!_hasShape) return;

        Vector2 size = rectTransform.rect.size;
        AddHalf(vh, _top, 0f, _outer, true, 0f, size);
        AddHalf(vh, _bottom, 0f, _outer, false, 0f, size);
        AddHalf(vh, _top, -InnerOffset, _inner, true, 1f, size);
        AddHalf(vh, _bottom, InnerOffset, _inner, false, 1f, size);
    }

    // One edge of the route -> one half of a frame rectangle (left middle -> corner -> corner -> right middle)
    private void AddHalf(VertexHelper vh, Vector2[] route, float offsetY, Rect frame, bool top, float loop, Vector2 size)
    {
        int n = route.Length - 1;
        FramePath(frame, top, _path);

        for (int i = 0; i < n; i++)
        {
            Vector2 r0 = route[i] + new Vector2(0f, offsetY);
            Vector2 r1 = route[i + 1] + new Vector2(0f, offsetY);
            Vector2 f0 = _path[i];
            Vector2 f1 = _path[i + 1];
            Vector2 routeDir = Direction(r0, r1);
            Vector2 frameDir = Direction(f0, f1);
            float place = i / (float)n;

            int first = vh.currentVertCount;
            AddVertex(vh, r0, f0, routeDir, frameDir, -1f, -1f, place, loop, size);
            AddVertex(vh, r0, f0, routeDir, frameDir, 1f, -1f, place, loop, size);
            AddVertex(vh, r1, f1, routeDir, frameDir, 1f, 1f, place, loop, size);
            AddVertex(vh, r1, f1, routeDir, frameDir, -1f, 1f, place, loop, size);
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first + 2, first + 3, first);
        }
    }

    private static void AddVertex(VertexHelper vh, Vector2 route, Vector2 frame, Vector2 routeDir, Vector2 frameDir,
                                  float side, float along, float place, float loop, Vector2 size)
    {
        Vector3 position = new Vector3((route.x - 0.5f) * size.x, (route.y - 0.5f) * size.y, 0f);   // only for the bounds
        vh.AddVert(position, Color.white, Vector4.zero,
            new Vector4(route.x, route.y, frame.x, frame.y),
            new Vector4(routeDir.x, routeDir.y, frameDir.x, frameDir.y),
            new Vector4(side, along, place, loop),
            Vector3.back, Vector4.zero);
    }

    // direction of a piece of line, measured in pixels (a screen share across is wider than a screen share up)
    private Vector2 Direction(Vector2 a, Vector2 b)
    {
        Vector2 d = new Vector2((b.x - a.x) * _aspect, b.y - a.y);
        return d.sqrMagnitude > 1e-12f ? d.normalized : Vector2.right;
    }

    // The points of one half of the frame, spread evenly along it, with the 2 corners exactly on a point
    private void FramePath(Rect r, bool top, Vector2[] into)
    {
        int n = into.Length - 1;
        float y = top ? r.yMax : r.yMin;
        Vector2 start = new Vector2(r.xMin, r.center.y);
        Vector2 corner1 = new Vector2(r.xMin, y);
        Vector2 corner2 = new Vector2(r.xMax, y);
        Vector2 end = new Vector2(r.xMax, r.center.y);

        float side = r.height * 0.5f;
        float across = r.width * _aspect;
        float total = 2f * side + across;
        int c1 = Mathf.Clamp(Mathf.RoundToInt(n * side / total), 1, n - 2);
        int c2 = Mathf.Clamp(Mathf.RoundToInt(n * (side + across) / total), c1 + 1, n - 1);

        for (int i = 0; i <= n; i++)
        {
            if (i <= c1) into[i] = Vector2.Lerp(start, corner1, i / (float)c1);
            else if (i <= c2) into[i] = Vector2.Lerp(corner1, corner2, (i - c1) / (float)(c2 - c1));
            else into[i] = Vector2.Lerp(corner2, end, (i - c2) / (float)(n - c2));
        }
    }
}
