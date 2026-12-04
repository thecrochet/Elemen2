using UnityEngine;

// Scales an object from Start Scale to End Scale. Timeline animates Progress. Used by the blast cloud and ring.
[ExecuteAlways]
public class TeaserGrow : MonoBehaviour
{
    [Tooltip("Animated by Timeline.")]
    [Range(0f, 1f)] public float progress = 1f;

    public Vector3 startScale = Vector3.zero;
    public Vector3 endScale = Vector3.one;

    private void OnEnable() { Apply(); }
    private void LateUpdate() { Apply(); }
    private void OnDidApplyAnimationProperties() { Apply(); }

    private void Apply()
    {
        transform.localScale = Vector3.Lerp(startScale, endScale, progress);
    }
}
