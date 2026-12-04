using UnityEngine;

// A flip pad. VAPOR sends the ball to the ceiling, ICE brings it back to the ground.
// It works with or without the Water power. Without it, only an Ice pad brings you down again.
// Touching the same kind of pad twice does nothing.
//
// The pivot is the BOTTOM CENTER (put it on a floor). For a ceiling pad rotate Z to 180.
// Change Width, never the scale.
// Do not put a checkpoint on the ceiling: a respawn always has normal gravity.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class GravityPad : MonoBehaviour
{
    public enum PadType
    {
        Vapor,
        Ice
    }

    public PadType Type = PadType.Vapor;
    public float Width = 3f;

    // the picture (filled by the menu)
    public Transform Visual;

    // optional burst when it flips you (Play On Awake OFF)
    public ParticleSystem UseEffect;

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        Width = Mathf.Max(1f, Width);

        if (TryGetComponent(out BoxCollider box))
        {
            box.isTrigger = true;
            box.size = new Vector3(Width, 0.6f, 2f);
            box.center = new Vector3(0f, 0.3f, 0f);
        }

        if (Visual != null)
        {
            Visual.localPosition = new Vector3(0f, 0.08f, 0f);
            Visual.localScale = new Vector3(Width, 0.16f, 2f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        if (!player.RequestGravity(Type == PadType.Vapor)) return;

        if (UseEffect != null)
            UseEffect.Play(true);
    }
}
