using UnityEngine;

// Constant rotation for background fans, rings, and floating props. Zero allocations per frame.
public class PropSpin : MonoBehaviour
{
    [Header("Rotation")]
    [Tooltip("Rotation axis (normalized automatically in Awake).")]
    [SerializeField] private Vector3 Axis = Vector3.forward;

    [Tooltip("Rotation speed in degrees per second.")]
    [SerializeField] private float SpeedDegreesPerSecond = 15f;

    [Tooltip("Rotate in local space when true, world space when false.")]
    [SerializeField] private bool LocalSpace = true;

    private Vector3 _normalizedAxis;

    private void Awake()
    {
        _normalizedAxis = Axis.sqrMagnitude > 0.0001f ? Axis.normalized : Vector3.forward;
    }

    public void Configure(Vector3 axis, float speedDegreesPerSecond, bool localSpace = true)
    {
        Axis = axis;
        SpeedDegreesPerSecond = speedDegreesPerSecond;
        LocalSpace = localSpace;
        _normalizedAxis = Axis.sqrMagnitude > 0.0001f ? Axis.normalized : Vector3.forward;
    }

    private void Update()
    {
        float angle = SpeedDegreesPerSecond * Time.deltaTime;
        transform.Rotate(_normalizedAxis, angle, LocalSpace ? Space.Self : Space.World);
    }
}
