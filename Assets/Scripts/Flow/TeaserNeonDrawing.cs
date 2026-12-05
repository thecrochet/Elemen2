using System;
using System.Collections.Generic;
using UnityEngine;

// A neon line drawing: a list of strokes (lists of points). Timeline animates Reveal, Opacity and Palette Index.
// Edit the points, colours or width here in the Inspector: the lines update by themselves.
// If you ADD or REMOVE a stroke, right-click the component title > Rebuild Lines.
[ExecuteAlways]
public class TeaserNeonDrawing : MonoBehaviour
{
    [Serializable]
    public class Stroke
    {
        public Vector3[] points;
        public bool closed;
    }

    [Header("Animated by Timeline")]
    [Tooltip("0 = nothing drawn, 1 = fully drawn.")]
    [Range(0f, 1f)] public float reveal = 1f;
    [Range(0f, 1f)] public float opacity = 1f;
    [Tooltip("Only used when the Palette is empty. 0 = Color, 1 = Alt Color.")]
    [Range(0f, 1f)] public float tintBlend = 0f;
    [Tooltip("Only used when the Palette is filled. 0 = first colour, 1 = second colour, 2 = third... Values in between blend.")]
    public float paletteIndex = 0f;

    [Header("Look")]
    [ColorUsage(true, true)] public Color color = new Color(0f, 2f, 3f, 1f);
    [ColorUsage(true, true)] public Color altColor = new Color(3f, 1f, 0.1f, 1f);
    [Tooltip("Optional. If filled, Palette Index picks and blends these colours, and Color / Alt Color are ignored.")]
    [ColorUsage(true, true)] public Color[] palette;
    public float width = 0.05f;
    public Material material;

    [Header("Shape")]
    public List<Stroke> strokes = new List<Stroke>();

    [SerializeField, HideInInspector] private List<LineRenderer> lines = new List<LineRenderer>();

    private MaterialPropertyBlock _block;
    private readonly List<Vector3> _visible = new List<Vector3>();
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [ContextMenu("Rebuild Lines")]
    public void RebuildLines()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name.StartsWith("Line_")) DestroyImmediate(child.gameObject);
        }
        lines.Clear();

        for (int i = 0; i < strokes.Count; i++)
        {
            GameObject go = new GameObject("Line_" + i);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.numCapVertices = 4;
            line.numCornerVertices = 3;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            lines.Add(line);
        }
        Apply();
    }

    private void OnEnable() { Apply(); }
    private void LateUpdate() { Apply(); }
    private void OnDidApplyAnimationProperties() { Apply(); }

    private Color CurrentColor()
    {
        if (palette != null && palette.Length > 0)
        {
            float p = Mathf.Clamp(paletteIndex, 0f, palette.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(p), palette.Length - 1);
            int j = Mathf.Min(i + 1, palette.Length - 1);
            return Color.Lerp(palette[i], palette[j], p - i);
        }
        return Color.Lerp(color, altColor, tintBlend);
    }

    public void Apply()
    {
        if (_block == null) _block = new MaterialPropertyBlock();
        Color c = CurrentColor();
        c.a *= opacity;
        _block.SetColor(ColorId, c);

        for (int i = 0; i < lines.Count && i < strokes.Count; i++)
        {
            LineRenderer line = lines[i];
            if (line == null) continue;
            FillVisible(strokes[i]);
            line.enabled = _visible.Count > 1 && opacity > 0.001f;
            line.positionCount = _visible.Count;
            for (int p = 0; p < _visible.Count; p++) line.SetPosition(p, _visible[p]);
            line.widthMultiplier = width;
            line.SetPropertyBlock(_block);
        }
    }

    // Keeps only the first "reveal" part of the stroke, measured by length.
    private void FillVisible(Stroke stroke)
    {
        _visible.Clear();
        Vector3[] pts = stroke.points;
        if (pts == null || pts.Length < 2 || reveal <= 0f) return;

        int segments = stroke.closed ? pts.Length : pts.Length - 1;
        float total = 0f;
        for (int i = 0; i < segments; i++) total += Vector3.Distance(pts[i], pts[(i + 1) % pts.Length]);

        float left = total * reveal;
        _visible.Add(pts[0]);
        for (int i = 0; i < segments; i++)
        {
            Vector3 a = pts[i];
            Vector3 b = pts[(i + 1) % pts.Length];
            float length = Vector3.Distance(a, b);
            if (length <= left + 0.0001f)
            {
                _visible.Add(b);
                left -= length;
            }
            else
            {
                if (left > 0f) _visible.Add(Vector3.Lerp(a, b, left / length));
                break;
            }
        }
    }
}
