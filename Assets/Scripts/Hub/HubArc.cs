using UnityEngine;

// HubArc: one electric arc between two points, for a moment. Needs a LineRenderer with the M_Hub_Arc material.
// Another script calls Strike(). No arc running = the line is off and costs nothing.
[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public class HubArc : MonoBehaviour
{
    private const int PointCount = 24;

    [Tooltip("Thickness of the ribbon (world units). The bright line inside is thinner.")]
    [Min(0.01f)] public float Width = 0.5f;
    [Tooltip("How far it bends away from a straight line, compared to its length.")]
    [Range(0f, 0.5f)] public float Jag = 0.05f;
    [Tooltip("How high the middle of the arc rises, compared to its length.")]
    [Range(0f, 1f)] public float Rise = 0.15f;
    [Tooltip("New jagged shapes per second.")]
    [Range(1f, 30f)] public float ShapesPerSecond = 18f;

    public bool IsOn => _left > 0f;

    private readonly Vector3[] _points = new Vector3[PointCount];
    private LineRenderer _line;
    private Vector3 _from;
    private Vector3 _to;
    private float _time;
    private float _left;
    private float _nextShape;

    private void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.textureMode = LineTextureMode.Stretch;
        _line.positionCount = PointCount;
        _line.enabled = false;
    }

    public void Strike(Vector3 from, Vector3 to, float seconds)
    {
        _from = from;
        _to = to;
        _time = _left = Mathf.Max(seconds, 0.02f);
        _nextShape = 0f;
        _line.enabled = true;
        Shape();
    }

    private void Update()
    {
        if (_left <= 0f) return;

        _left -= Time.deltaTime;
        if (_left <= 0f)
        {
            _line.enabled = false;
            return;
        }

        // the brightness only falls: the shape trembles, the light does not blink
        float k = Mathf.Clamp01(_left / _time * 3f);
        _line.widthMultiplier = Width * k;

        _nextShape -= Time.deltaTime;
        if (_nextShape <= 0f) Shape();
    }

    private void Shape()
    {
        // Flashes OFF: a calm arc
        float rate = GameSettings.Flashes ? ShapesPerSecond : 3f;
        _nextShape = 1f / Mathf.Max(rate, 1f);

        Vector3 along = _to - _from;
        float length = along.magnitude;

        for (int i = 0; i < PointCount; i++)
        {
            float t = i / (PointCount - 1f);
            float middle = Mathf.Sin(t * Mathf.PI);   // both ends stay in place
            Vector3 point = _from + along * t + Vector3.up * (middle * Rise * length);
            _points[i] = point + Random.insideUnitSphere * (Jag * length * Mathf.Min(1f, middle * 2f));
        }
        _line.SetPositions(_points);
    }
}
