using UnityEngine;

// A simple camera move for one shot: from one position and look point to another, plus optional roll and shake.
// Put it on the CinemachineCamera object. Timeline animates Progress and Shake.
[ExecuteAlways]
public class TeaserCameraMove : MonoBehaviour
{
    [Header("Animated by Timeline")]
    [Range(0f, 1f)] public float progress = 0f;
    [Range(0f, 1f)] public float shake = 0f;

    [Header("Move")]
    public Vector3 startPosition;
    public Vector3 endPosition;
    public Vector3 startLookAt;
    public Vector3 endLookAt;

    [Header("Tilt")]
    [Tooltip("Camera roll in degrees at the start and at the end of the move (a tilted horizon).")]
    public float startRoll = 0f;
    public float endRoll = 0f;

    [Header("Shake")]
    public float shakeDistance = 0.18f;
    public float shakeSpeed = 22f;

    private void OnEnable() { Apply(); }
    private void LateUpdate() { Apply(); }
    private void OnDidApplyAnimationProperties() { Apply(); }

    private void Apply()
    {
        Vector3 position = Vector3.Lerp(startPosition, endPosition, progress);
        Vector3 look = Vector3.Lerp(startLookAt, endLookAt, progress);
        Vector3 forward = look - position;
        Quaternion rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.001f ? forward : Vector3.forward);
        rotation *= Quaternion.Euler(0f, 0f, Mathf.Lerp(startRoll, endRoll, progress));

        if (shake > 0f)
        {
            // driven by progress, so scrubbing the Timeline gives the same picture every time
            float t = progress * shakeSpeed;
            float x = Mathf.PerlinNoise(t, 0.3f) - 0.5f;
            float y = Mathf.PerlinNoise(0.7f, t) - 0.5f;
            position += rotation * new Vector3(x, y, 0f) * (2f * shake * shakeDistance);
        }
        transform.SetPositionAndRotation(position, rotation);
    }
}
