using UnityEngine;

// Moves an object along a few local positions. Timeline animates Progress:
// 0 = first point, 1 = second point, 2 = third point, and so on.
[ExecuteAlways]
public class TeaserPath : MonoBehaviour
{
    [Tooltip("Animated by Timeline.")]
    public float progress = 0f;

    [Tooltip("Local positions the object travels through. Edit these to move the hand or the seed.")]
    public Vector3[] points;

    private void OnEnable() { Apply(); }
    private void LateUpdate() { Apply(); }
    private void OnDidApplyAnimationProperties() { Apply(); }

    private void Apply()
    {
        if (points == null || points.Length == 0) return;
        float p = Mathf.Clamp(progress, 0f, points.Length - 1);
        int i = Mathf.Min(Mathf.FloorToInt(p), points.Length - 1);
        int j = Mathf.Min(i + 1, points.Length - 1);
        transform.localPosition = Vector3.Lerp(points[i], points[j], p - i);
    }
}
