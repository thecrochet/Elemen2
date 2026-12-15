using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// TitleTrace: the glowing lines of the world reveal, drawn ON like a pen: straight, horizontal or vertical pieces that
// grow at a constant speed with a bright head. Put it on a full-screen RectTransform (pivot in the middle) of a Screen
// Space Overlay canvas, with the material M_Title_Trace (shader Elemento/Title/TitleTrace).
//
// Begin() -> Line() / Dot() for every piece (each knows when it starts and how fast it grows) -> Build().
// The mesh is built ONCE. While it plays only SetTime() changes (a few numbers of the material): no garbage per frame.
// Points are in canvas units from the middle of the screen, like the TitleFrame shader, so the lines land on its frame.
[RequireComponent(typeof(CanvasRenderer))]
public class TitleTrace : MaskableGraphic
{
    // how a piece looks: the same 5 kinds of light as the TitleFrame shader
    public enum Style { Outer = 0, Inner = 1, Faint = 2, Tick = 3, Dot = 4 }

    private struct Piece
    {
        public Vector2 A, B;     // from A (where it starts growing) to B
        public float Start;      // seconds on the trace clock
        public float Duration;   // seconds to grow from A to B
        public Style Style;
        public bool Lead;        // a lead-in line from the level (fades away with the frozen picture)
    }

    private static readonly int TimeId = Shader.PropertyToID("_TraceTime");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int LeadAlphaId = Shader.PropertyToID("_LeadAlpha");
    private static readonly int HeadGlowId = Shader.PropertyToID("_HeadGlow");
    private static readonly int HeadSizeId = Shader.PropertyToID("_HeadSize");

    // the look is copied from the frame material, so a traced line and a frame line are the same line
    private static readonly string[] LookFloats = { "_LineWidth", "_Glow", "_GlowStrength", "_AxisAlpha", "_TickAlpha" };
    private static readonly string[] LookColors = { "_LineColor", "_CoreColor" };

    private readonly List<Piece> _pieces = new List<Piece>(512);
    private Material _copy;      // our own copy, so the asset never changes
    private float _lineWidth = 2f;
    private float _glow = 14f;
    private float _headSize = 10f;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;

        // the shader reads 2 extra channels of the vertices
        if (canvas != null)
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                                               | AdditionalCanvasShaderChannels.TexCoord2;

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

    // Start a new drawing. look = the frame material (M_Title_Frame): width, glow and colours are taken from it.
    public void Begin(Material look)
    {
        _pieces.Clear();
        if (_copy == null || look == null) return;

        foreach (string name in LookFloats) _copy.SetFloat(name, look.GetFloat(name));
        foreach (string name in LookColors) _copy.SetColor(name, look.GetColor(name));
        _lineWidth = look.GetFloat("_LineWidth");
        _glow = look.GetFloat("_Glow");
    }

    // A straight piece from a to b (keep it horizontal or vertical), starting at "start" seconds and growing at
    // "speed" canvas units per second. Returns the time it is complete: the next piece of a path starts there.
    public float Line(Vector2 a, Vector2 b, float start, float speed, Style style, bool lead = false)
    {
        float duration = Vector2.Distance(a, b) / Mathf.Max(speed, 1f);
        _pieces.Add(new Piece { A = a, B = b, Start = start, Duration = duration, Style = style, Lead = lead });
        return start + duration;
    }

    // A glow dot (where the crosshairs cross the frame), lighting up at "start"
    public void Dot(Vector2 at, float start)
    {
        _pieces.Add(new Piece { A = at, B = at, Start = start, Duration = 0.15f, Style = Style.Dot });
    }

    // Build the mesh once all pieces are given
    public void Build()
    {
        SetVerticesDirty();
    }

    // time: the trace clock (seconds). alpha: all lines. leadAlpha: the lead-in lines from the level.
    public void SetTime(float time, float alpha, float leadAlpha)
    {
        if (_copy == null) return;
        _copy.SetFloat(TimeId, time);
        _copy.SetFloat(AlphaId, alpha);
        _copy.SetFloat(LeadAlphaId, leadAlpha);
    }

    // glow: how bright the growing tip is (0 = none). size: how far its light reaches (canvas units).
    public void SetHead(float glow, float size)
    {
        _headSize = Mathf.Max(size, 0.5f);
        if (_copy == null) return;
        _copy.SetFloat(HeadGlowId, glow);
        _copy.SetFloat(HeadSizeId, _headSize);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        foreach (Piece piece in _pieces)
        {
            Vector2 span = piece.B - piece.A;
            float length = span.magnitude;
            Vector2 along = length > 1e-4f ? span / length : Vector2.right;
            Vector2 across = new Vector2(-along.y, along.x);

            // how far the light of this piece reaches (the quad is that much larger than the line)
            float reach = Mathf.Max(_lineWidth * 0.5f + _glow * 4f, _headSize * 4f, 16f);
            float lead = piece.Lead ? 1f : 0f;

            int first = vh.currentVertCount;
            for (int corner = 0; corner < 4; corner++)
            {
                float u = corner == 0 || corner == 3 ? -reach : length + reach;   // along the piece, from A
                float v = corner < 2 ? -reach : reach;                            // across it
                Vector2 p = piece.A + along * u + across * v;

                vh.AddVert(new Vector3(p.x, p.y, 0f), Color.white,
                    new Vector4(u, v, 0f, 0f),
                    new Vector4(length, piece.Start, piece.Duration, (float)piece.Style),
                    new Vector4(lead, reach, 0f, 0f),
                    Vector4.zero, Vector3.back, Vector4.zero);
            }
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first + 2, first + 3, first);
        }
    }
}
