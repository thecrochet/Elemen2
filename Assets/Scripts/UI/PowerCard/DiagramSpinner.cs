using UnityEngine;

// Turns an object around one of its own axes on unscaled time (the rings around the ball in a power diagram).
// Labels listed in "Keep Upright" turn with the ring but stay readable.
[ExecuteAlways]
public class DiagramSpinner : MonoBehaviour
{
    [Tooltip("Degrees per second. Negative = the other way")]
    public float DegreesPerSecond = 40f;

    [Tooltip("Axis of the turn, in this object's local space (Z = facing the camera)")]
    public Vector3 Axis = Vector3.forward;

    [Tooltip("Children that follow the ring but never tilt (the JUMP / CHARGE labels)")]
    public Transform[] KeepUpright;

    [Header("Pulse (optional)")]
    [Tooltip("How much the scale breathes (0 = none, 0.05 = 5 %)")]
    [Range(0f, 0.3f)] public float PulseAmount = 0f;

    [Min(0.01f)] public float PulsesPerSecond = 1.2f;

    private Quaternion _start;
    private Vector3 _baseScale;
    private float _time;

    private void OnEnable()
    {
        _start = transform.localRotation;
        _baseScale = transform.localScale;
        _time = 0f;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        _time += Time.unscaledDeltaTime;

        transform.localRotation = _start * Quaternion.AngleAxis(_time * DegreesPerSecond, Axis);

        if (PulseAmount > 0f)
            transform.localScale = _baseScale * (1f + Mathf.Sin(_time * PulsesPerSecond * 6.2832f) * PulseAmount);

        if (KeepUpright == null) return;

        for (int i = 0; i < KeepUpright.Length; i++)
            if (KeepUpright[i] != null)
                KeepUpright[i].rotation = Quaternion.identity;
    }

    private void OnDisable()
    {
        transform.localRotation = _start;
        transform.localScale = _baseScale;
    }
}
