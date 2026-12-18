using UnityEngine;
using UnityEngine.UI;

// A live neon oscilloscope for the Archive window, drawn by code (no picture).
// It reads the sound of an AudioSource while it plays (old lab equipment look):
// a bright line, a faint wide glow under it, and a dim centre line.
//
// It works while the game is paused (it only reads the sound, it uses no game clock).
// The colour of the line is the Color of this Graphic (the CabinetMenu gives it the menu colour).
[RequireComponent(typeof(CanvasRenderer))]
public class OscilloscopeGraphic : MaskableGraphic
{
    [Tooltip("The sound to draw. The Archive window fills it.")]
    public AudioSource Source;

    [Tooltip("Points on the line. More = finer wave, a bit more work each frame.")]
    [Range(32, 1024)] public int Samples = 256;

    [Tooltip("How tall the wave is. A quiet voice needs more.")]
    [Range(0.5f, 12f)] public float Gain = 3f;

    [Tooltip("Thickness of the bright line, in canvas pixels.")]
    [Range(1f, 12f)] public float Thickness = 3f;

    [Tooltip("Thickness of the faint glow under the line. 0 = no glow.")]
    [Range(0f, 40f)] public float GlowThickness = 14f;

    [Range(0f, 1f)] public float GlowAlpha = 0.18f;

    [Tooltip("Strength of the flat centre line. 0 = hidden.")]
    [Range(0f, 1f)] public float CentreLineAlpha = 0.15f;

    [Tooltip("How fast the wave follows the sound. 1 = raw, lower = calmer.")]
    [Range(0.05f, 1f)] public float Response = 0.6f;

    private float[] _raw;
    private float[] _shown;
    private bool _wasPlaying;

    protected override void Awake()
    {
        base.Awake();
        MakeBuffers();
    }

    private void MakeBuffers()
    {
        // GetOutputData needs a power of two
        int size = Mathf.ClosestPowerOfTwo(Mathf.Clamp(Samples, 32, 1024));
        if (_raw != null && _raw.Length == size) return;

        _raw = new float[size];
        _shown = new float[size];
    }

    // flat line (when a new file opens)
    public void Clear()
    {
        if (_shown != null) System.Array.Clear(_shown, 0, _shown.Length);
        SetVerticesDirty();
    }

    private void Update()
    {
        if (_raw == null) return;

        bool playing = Source != null && Source.isPlaying;

        if (playing)
        {
            Source.GetOutputData(_raw, 0);

            for (int i = 0; i < _raw.Length; i++)
                _shown[i] = Mathf.Lerp(_shown[i], _raw[i], Response);

            SetVerticesDirty();
        }
        else if (_wasPlaying)
        {
            Clear();   // the sound ended: back to a flat line
        }

        _wasPlaying = playing;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        if (_shown == null) MakeBuffers();

        Rect rect = rectTransform.rect;
        float half = rect.height * 0.5f;
        float midY = rect.center.y;

        // centre line
        if (CentreLineAlpha > 0f)
        {
            Color dim = color;
            dim.a *= CentreLineAlpha;
            Quad(mesh, new Vector2(rect.xMin, midY), new Vector2(rect.xMax, midY), 1f, dim);
        }

        if (GlowThickness > 0f && GlowAlpha > 0f)
        {
            Color glow = color;
            glow.a *= GlowAlpha;
            Strip(mesh, rect, midY, half, GlowThickness, glow);
        }

        Strip(mesh, rect, midY, half, Thickness, color);
    }

    // the wave as one continuous band (each point pushed out along its own normal, so corners do not break)
    private void Strip(VertexHelper mesh, Rect rect, float midY, float half, float thickness, Color c)
    {
        int count = _shown.Length;
        int first = mesh.currentVertCount;
        float step = rect.width / (count - 1);

        for (int i = 0; i < count; i++)
        {
            Vector2 point = Point(rect, midY, half, step, i);
            Vector2 before = Point(rect, midY, half, step, Mathf.Max(i - 1, 0));
            Vector2 after = Point(rect, midY, half, step, Mathf.Min(i + 1, count - 1));

            Vector2 along = (after - before).normalized;
            Vector2 normal = new Vector2(-along.y, along.x) * thickness * 0.5f;

            mesh.AddVert(point + normal, c, Vector4.zero);
            mesh.AddVert(point - normal, c, Vector4.zero);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int v = first + i * 2;
            mesh.AddTriangle(v, v + 2, v + 1);
            mesh.AddTriangle(v + 1, v + 2, v + 3);
        }
    }

    private Vector2 Point(Rect rect, float midY, float half, float step, int i)
    {
        float y = Mathf.Clamp(_shown[i] * Gain, -1f, 1f) * half * 0.9f;
        return new Vector2(rect.xMin + i * step, midY + y);
    }

    private static void Quad(VertexHelper mesh, Vector2 from, Vector2 to, float thickness, Color c)
    {
        int v = mesh.currentVertCount;
        Vector2 up = new Vector2(0f, thickness * 0.5f);

        mesh.AddVert(from + up, c, Vector4.zero);
        mesh.AddVert(from - up, c, Vector4.zero);
        mesh.AddVert(to + up, c, Vector4.zero);
        mesh.AddVert(to - up, c, Vector4.zero);

        mesh.AddTriangle(v, v + 2, v + 1);
        mesh.AddTriangle(v + 1, v + 2, v + 3);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        _raw = null;
        MakeBuffers();
    }
#endif
}
