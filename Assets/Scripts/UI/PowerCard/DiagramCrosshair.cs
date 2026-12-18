using UnityEngine;

// A small target that glides from point to point in a power diagram, stops a moment on each,
// like a scanner checking the drawing. Unscaled time (works while the game is frozen).
public class DiagramCrosshair : MonoBehaviour
{
    [Tooltip("Places to visit, in order (empty objects inside the rig). It loops back to the first")]
    public Transform[] Points;

    [Tooltip("Seconds to move from one point to the next")]
    [Min(0.05f)] public float MoveTime = 0.6f;

    [Tooltip("Seconds it rests on each point")]
    [Min(0f)] public float RestTime = 0.8f;

    [Tooltip("Small shake while resting, in units (0 = still)")]
    [Range(0f, 0.2f)] public float Jitter = 0.03f;

    private int _index;
    private float _time;

    private void OnEnable()
    {
        _index = 0;
        _time = 0f;

        if (Points != null && Points.Length > 0 && Points[0] != null)
            transform.position = Points[0].position;
    }

    private void Update()
    {
        if (Points == null || Points.Length < 2) return;

        _time += Time.unscaledDeltaTime;

        int next = (_index + 1) % Points.Length;
        if (Points[_index] == null || Points[next] == null) return;

        if (_time < RestTime)
        {
            float shake = Mathf.Sin(_time * 37f) * Jitter;
            transform.position = Points[_index].position + new Vector3(shake, -shake * 0.6f, 0f);
            return;
        }

        float t = Mathf.Clamp01((_time - RestTime) / MoveTime);
        t = t * t * (3f - 2f * t);   // smooth start and stop

        transform.position = Vector3.Lerp(Points[_index].position, Points[next].position, t);

        if (_time >= RestTime + MoveTime)
        {
            _index = next;
            _time = 0f;
        }
    }

    private void OnDrawGizmos()
    {
        if (Points == null) return;

        Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.7f);

        for (int i = 0; i < Points.Length; i++)
            if (Points[i] != null)
                Gizmos.DrawWireSphere(Points[i].position, 0.12f);
    }
}
