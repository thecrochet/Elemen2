using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Thin blueprint lines for a power diagram: straight lines, circles and + marks, all drawn as ONE small mesh
// (one draw call, however many lines). Edit the lists in the Inspector: the drawing updates in the Scene view.
// In Play mode the lines appear one after the other, like a plotter drawing the plan (unscaled time).
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DiagramLineArt : MonoBehaviour
{
    [System.Serializable]
    public struct Segment
    {
        public Vector2 From;
        public Vector2 To;

        [Tooltip("Thickness in units (0.016 is about one pixel on the card)")]
        public float Width;

        [Tooltip("Length of each dash in units. 0 = a full line")]
        public float Dash;

        [Range(0f, 1f)] public float Brightness;
    }

    [System.Serializable]
    public struct Ring
    {
        public Vector2 Centre;
        public float Radius;

        [Tooltip("Where the circle starts, in degrees")]
        public float StartAngle;

        [Tooltip("How far it goes, in degrees (360 = a full circle)")]
        public float Sweep;

        public float Width;

        [Tooltip("Length of each dash in units. 0 = a full line")]
        public float Dash;

        [Range(0f, 1f)] public float Brightness;
    }

    [System.Serializable]
    public struct Cross
    {
        public Vector2 Position;
        public float Size;

        [Tooltip("ON = a small circle around the +")]
        public bool Circle;

        [Range(0f, 1f)] public float Brightness;
    }

    [Header("Drawing")]
    public Segment[] Segments;
    public Ring[] Rings;
    public Cross[] Crosses;

    [Tooltip("Thickness of the + marks, in units")]
    [Min(0.001f)] public float CrossWidth = 0.016f;

    [Header("Plotter (the lines appear one by one)")]
    [Min(0f)] public float Delay = 0f;

    [Tooltip("Seconds to draw everything. 0 = all at once")]
    [Min(0f)] public float DrawTime = 0.8f;

    private static readonly List<Vector3> Vertices = new List<Vector3>();
    private static readonly List<Color32> Colours = new List<Color32>();
    private static readonly List<int> Triangles = new List<int>();

    private Mesh _mesh;
    private int _indexCount;
    private int _shown;
    private float _time;
    private bool _rebuild;

    private void OnEnable()
    {
        _time = 0f;
        if (_mesh == null || _rebuild) Build();   // the arrow heads switch on and off all the time: keep their mesh
        Show(Application.isPlaying && DrawTime > 0f ? 0 : _indexCount);
    }

    private void OnDestroy()
    {
        if (_mesh == null) return;

        if (Application.isPlaying) Destroy(_mesh);
        else DestroyImmediate(_mesh);
        _mesh = null;
    }

    private void OnValidate()
    {
        _rebuild = true;   // a mesh can't be made here, the next Update does it
    }

    private void Update()
    {
        if (_rebuild)
        {
            Build();
            if (!Application.isPlaying) _shown = _indexCount;
        }

        if (!Application.isPlaying || _shown >= _indexCount) return;

        _time += Time.unscaledDeltaTime;
        float t = DrawTime > 0f ? Mathf.Clamp01((_time - Delay) / DrawTime) : 1f;
        Show((int)(_indexCount / 6 * t) * 6);   // 6 numbers = one small rectangle
    }

    // only the part of the list that is drawn changes, the mesh itself stays the same (no allocation)
    private void Show(int indices)
    {
        if (_mesh == null || indices == _shown) return;

        _shown = indices;
        SubMeshDescriptor part = new SubMeshDescriptor(0, indices);
        _mesh.SetSubMesh(0, part, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
    }

    private void Build()
    {
        _rebuild = false;

        if (_mesh == null)
        {
            _mesh = new Mesh { name = "Line Art (made at run time)", hideFlags = HideFlags.HideAndDontSave };
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        Vertices.Clear();
        Colours.Clear();
        Triangles.Clear();

        if (Segments != null)
            foreach (Segment s in Segments) AddLine(s.From, s.To, s.Width, s.Dash, s.Brightness);

        if (Rings != null)
            foreach (Ring r in Rings) AddRing(r.Centre, r.Radius, r.StartAngle, r.Sweep, r.Width, r.Dash, r.Brightness);

        if (Crosses != null)
            foreach (Cross c in Crosses)
            {
                Vector2 x = new Vector2(c.Size * 0.5f, 0f);
                Vector2 y = new Vector2(0f, c.Size * 0.5f);
                AddQuad(c.Position - x, c.Position + x, CrossWidth, c.Brightness);
                AddQuad(c.Position - y, c.Position + y, CrossWidth, c.Brightness);
                if (c.Circle) AddRing(c.Position, c.Size * 0.3f, 0f, 360f, CrossWidth, 0f, c.Brightness);
            }

        _mesh.Clear();
        _mesh.SetVertices(Vertices);
        _mesh.SetColors(Colours);
        _mesh.SetTriangles(Triangles, 0, true);

        _indexCount = Triangles.Count;
        _shown = _indexCount;
    }

    private static void AddLine(Vector2 from, Vector2 to, float width, float dash, float brightness)
    {
        float length = (to - from).magnitude;
        if (length < 0.0001f) return;

        if (dash <= 0f)
        {
            AddQuad(from, to, width, brightness);
            return;
        }

        Vector2 dir = (to - from) / length;
        for (float d = 0f; d < length; d += dash * 1.8f)
            AddQuad(from + dir * d, from + dir * Mathf.Min(d + dash, length), width, brightness);
    }

    private static void AddRing(Vector2 centre, float radius, float start, float sweep, float width, float dash, float brightness)
    {
        if (radius <= 0f || Mathf.Approximately(sweep, 0f)) return;

        // a dashed circle is a row of straight dashes; a full circle uses small steps that touch
        float length = Mathf.Abs(sweep) * Mathf.Deg2Rad * radius;
        float step = dash > 0f ? dash * 1.8f : 0.08f;
        int count = Mathf.Max(3, Mathf.RoundToInt(length / step));
        float part = dash > 0f ? 1f / 1.8f : 1.02f;

        for (int i = 0; i < count; i++)
        {
            float a = start + sweep * i / count;
            float b = start + sweep * (i + part) / count;
            AddQuad(centre + Polar(radius, a), centre + Polar(radius, b), width, brightness);
        }
    }

    private static Vector2 Polar(float radius, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(r) * radius, Mathf.Sin(r) * radius);
    }

    private static void AddQuad(Vector2 from, Vector2 to, float width, float brightness)
    {
        Vector2 dir = (to - from).normalized;
        Vector2 side = new Vector2(-dir.y, dir.x) * (width * 0.5f);
        Color32 colour = new Color(1f, 1f, 1f, brightness);
        int first = Vertices.Count;

        Vertices.Add(from - side);
        Vertices.Add(from + side);
        Vertices.Add(to + side);
        Vertices.Add(to - side);
        for (int i = 0; i < 4; i++) Colours.Add(colour);

        Triangles.Add(first);
        Triangles.Add(first + 1);
        Triangles.Add(first + 2);
        Triangles.Add(first);
        Triangles.Add(first + 2);
        Triangles.Add(first + 3);
    }
}
