using UnityEngine;

// One trajectory arrow of a power diagram: a curved line from "From" to "To" that draws itself,
// waits, then starts again. An optional arrow head rides the tip of the line.
// Runs on unscaled time (the game is frozen while the Power Card is up).
//
// Move the From / To objects in the Scene view to reshape it; Height bends it (0 = straight line, like a dash,
// negative = bends down). The full curve is shown in Edit mode so you can see it in the prefab.
[ExecuteAlways]
[RequireComponent(typeof(LineRenderer))]
public class DiagramArc : MonoBehaviour
{
    [Header("Shape")]
    [Tooltip("Where the arc starts (the ball)")]
    public Transform From;

    [Tooltip("Where the arc ends (a point on the wall)")]
    public Transform To;

    [Tooltip("How far the middle of the arc bends up, in units (0 = straight, negative = down)")]
    public float Height = 1.2f;

    [Tooltip("Moves the top of the curve: 0 = in the middle, 1 = above To (a jump that ends in a steep drop), -1 = above From")]
    [Range(-1f, 1f)] public float Skew = 0f;

    [Tooltip("Adds a soft S wave to the line, in units (the glide). 0 = none")]
    public float Wave = 0f;

    [Range(4, 64)] public int Points = 28;

    [Header("Animation")]
    [Tooltip("OFF = the arc is always fully drawn")]
    public bool DrawOn = true;

    [Tooltip("Seconds to wait before the first draw (to start the arcs one after the other)")]
    [Min(0f)] public float Delay = 0f;

    [Tooltip("Seconds for the line to go from From to To")]
    [Min(0.05f)] public float DrawTime = 0.7f;

    [Tooltip("Seconds the full arc stays before it starts again")]
    [Min(0f)] public float HoldTime = 0.9f;

    [Tooltip("0 = this arc loops by itself (Draw Time + Hold Time). More = the seconds of a loop shared by several arcs:\neach one starts at its own Delay and they all disappear together. Hold Time is not used then")]
    [Min(0f)] public float LoopTime = 0f;

    [Tooltip("0 = fast start, soft landing. 1 = slow start, hard hit (a ground pound)")]
    [Range(0f, 1f)] public float Accelerate = 0f;

    [Tooltip("Optional small object that rides the tip (its +X axis points along the line)")]
    public Transform ArrowHead;

    [Tooltip("Optional object that travels with the tip and never tilts (a ball, a glider). Hidden before the arc starts")]
    public Transform Rider;

    // how much of the arc is drawn right now, 0..1 (DiagramBurst waits for it to reach the wall)
    public float Reveal { get; private set; }

    private LineRenderer _line;
    private Vector3[] _points;
    private float _time;

    private void OnEnable()
    {
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _time = 0f;
        Build();
    }

    private void Update()
    {
        if (From == null || To == null) return;

        if (_points == null || _points.Length != Points) Build();

        if (!Application.isPlaying || !DrawOn)
        {
            Draw(1f);
            return;
        }

        _time += Time.unscaledDeltaTime;

        float local = (LoopTime > 0f ? _time % LoopTime : _time) - Delay;
        if (local < 0f)
        {
            Draw(0f);
            return;
        }

        float t = LoopTime > 0f ? local : local % (DrawTime + HoldTime);

        float linear = Mathf.Clamp01(t / DrawTime);
        float reveal = 1f - (1f - linear) * (1f - linear);   // fast start, soft landing
        if (Accelerate > 0f) reveal = Mathf.Lerp(reveal, linear * linear, Accelerate);

        Draw(reveal);
    }

    private void Build()
    {
        _points = new Vector3[Points];
        if (_line != null) _line.positionCount = Points;
    }

    // quadratic curve: the middle control point is lifted so the arc top is "Height" above the straight line
    private Vector3 PointAt(float t)
    {
        Vector3 a = From.position;
        Vector3 b = To.position;
        Vector3 control = (a + b) * 0.5f + (b - a) * (Skew * 0.5f) + transform.up * (Height * 2f);

        float u = 1f - t;
        Vector3 point = u * u * a + 2f * u * t * control + t * t * b;
        if (Wave != 0f) point += transform.up * (Mathf.Sin(t * 6.2832f) * Wave);   // 0 at both ends
        return point;
    }

    // draws the curve from 0 to "reveal" (0..1). Points after the tip all sit on the tip.
    private void Draw(float reveal)
    {
        Reveal = reveal;
        int last = Points - 1;

        for (int i = 0; i < Points; i++)
        {
            float t = (float)i / last;
            _points[i] = PointAt(Mathf.Min(t, reveal));
        }

        _line.positionCount = Points;
        _line.SetPositions(_points);

        bool show = reveal > 0.02f;

        if (Rider != null)
        {
            Rider.position = PointAt(reveal);   // moved first: its particles never start at the old place
            if (Rider.gameObject.activeSelf != show) Rider.gameObject.SetActive(show);
        }

        if (ArrowHead == null) return;

        if (ArrowHead.gameObject.activeSelf != show) ArrowHead.gameObject.SetActive(show);
        if (!show) return;

        Vector3 tip = PointAt(reveal);
        Vector3 back = PointAt(Mathf.Max(0f, reveal - 0.04f));
        Vector3 dir = tip - back;

        ArrowHead.position = tip;
        if (dir.sqrMagnitude > 0.000001f)
            ArrowHead.rotation = Quaternion.FromToRotation(Vector3.right, dir.normalized);
    }

    private void OnDrawGizmos()
    {
        if (From == null || To == null) return;

        Gizmos.color = new Color(0.56f, 0.89f, 1f, 0.6f);
        Vector3 previous = PointAt(0f);

        for (int i = 1; i <= 16; i++)
        {
            Vector3 next = PointAt(i / 16f);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}
