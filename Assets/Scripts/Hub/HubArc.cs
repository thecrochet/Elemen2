using UnityEngine;

// HubArc: one electric arc between two points, for a moment. Needs a LineRenderer with the M_Hub_Arc material.
// Another script calls Strike() (and Move() to make it travel). No arc running = the line is off and costs nothing.
// The shape is made of a few smooth waves plus a small tremble: no sharp corner, so the glow of the ribbon never shows a cut edge.
[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public class HubArc : MonoBehaviour
{
    private const int PointCount = 40;

    [Tooltip("Thickness of the ribbon (world units). The bright line inside is thinner.")]
    [Min(0.01f)] public float Width = 0.5f;
    [Tooltip("How far it bends away from a straight line, compared to its length.")]
    [Range(0f, 0.5f)] public float Jag = 0.05f;
    [Tooltip("How high the middle of the arc rises, compared to its length.")]
    [Range(0f, 1f)] public float Rise = 0.15f;
    [Tooltip("New shapes per second.")]
    [Range(1f, 30f)] public float ShapesPerSecond = 18f;
    [Tooltip("Small fast tremble on top of the smooth bends (0 = none, 1 = as big as the bends).")]
    [Range(0f, 1f)] public float Tremble = 0.15f;

    public bool IsOn => _left > 0f;

    private readonly Vector3[] _points = new Vector3[PointCount];
    private readonly Vector3[] _offsets = new Vector3[PointCount];   // per point, in units of the length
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
        _line.numCornerVertices = 4;   // rounded bends and ends
        _line.numCapVertices = 4;
        _line.enabled = false;
    }

    public void Strike(Vector3 from, Vector3 to, float seconds)
    {
        _from = from;
        _to = to;
        _time = _left = Mathf.Max(seconds, 0.02f);
        _nextShape = 0f;
        _line.widthMultiplier = Width;
        _line.enabled = true;
        Shape();
    }

    // Moves the ends of a running arc and keeps its shape (a pulse travelling along a cable)
    public void Move(Vector3 from, Vector3 to)
    {
        _from = from;
        _to = to;
        if (_left > 0f) Place();
    }

    // Switches it off now
    public void Stop()
    {
        _left = 0f;
        if (_line != null) _line.enabled = false;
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

        // a few smooth waves across the arc, each with its own direction, phase and number of bumps
        Vector3 along = (_to - _from).normalized;
        if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
        Vector3 sideA = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 sideB = Vector3.Cross(along, sideA);

        float waveA0 = Random.Range(-1f, 1f), waveB0 = Random.Range(-1f, 1f);
        float phase0 = Random.value * 6.2832f, phase1 = Random.value * 6.2832f, phase2 = Random.value * 6.2832f;
        float turn0 = Random.value * 6.2832f, turn1 = Random.value * 6.2832f, turn2 = Random.value * 6.2832f;

        for (int i = 0; i < PointCount; i++)
        {
            float t = i / (PointCount - 1f);
            float middle = Mathf.Sin(t * Mathf.PI);            // both ends stay in place
            float keep = Mathf.Min(1f, middle * 2f);

            // 1, 2 and 3 bumps along the arc
            float w0 = Mathf.Sin(t * Mathf.PI * 1f + phase0);
            float w1 = Mathf.Sin(t * Mathf.PI * 2f + phase1) * 0.6f;
            float w2 = Mathf.Sin(t * Mathf.PI * 3f + phase2) * 0.35f;
            Vector3 bend = (sideA * Mathf.Cos(turn0) + sideB * Mathf.Sin(turn0)) * w0
                         + (sideA * Mathf.Cos(turn1) + sideB * Mathf.Sin(turn1)) * w1
                         + (sideA * Mathf.Cos(turn2) + sideB * Mathf.Sin(turn2)) * w2
                         + (sideA * waveA0 + sideB * waveB0) * (middle * 0.3f);

            // the waves add up to about 2: halved, the arc bends about as far as Jag says
            _offsets[i] = (bend * 0.5f + Random.insideUnitSphere * Tremble) * (Jag * keep);
        }

        Place();
    }

    // the points = straight line + rise + the stored shape, scaled by the length
    private void Place()
    {
        Vector3 along = _to - _from;
        float length = along.magnitude;

        for (int i = 0; i < PointCount; i++)
        {
            float t = i / (PointCount - 1f);
            float middle = Mathf.Sin(t * Mathf.PI);
            _points[i] = _from + along * t + Vector3.up * (middle * Rise * length) + _offsets[i] * length;
        }
        _line.SetPositions(_points);
    }
}
