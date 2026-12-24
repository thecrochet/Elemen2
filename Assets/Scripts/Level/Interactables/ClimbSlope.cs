using UnityEngine;

// ------------------------------------------------------------------
// CLIMB SLOPE (marker + its arrow sign)
// ------------------------------------------------------------------
// Put this on a slope (the object that has the collider, or one of its parents).
// When the player runs fast off THIS slope into a wall, he keeps going UP the wall (Sonic style).
// Slopes WITHOUT this component are normal slopes: the wall just stops you.
//
// It only works when, on the Player (CC_ELEMENTO):
//   Slope Climb                 = on
//   Climb Needs Slope           = on
//   Climb Only From Climb Slopes = on   (off = every slope climbs, like before)
//
// The color is NOT set here: give the prefab its own material (ex: M_Shape_Parkour_Yellow)
// so the player can read "this slope sends me up the wall".
//
// THE ARROW SIGN (optional)
//   Sign = a child Quad with M_ClimbArrow. This script keeps it on the front face of the slope, in the
//   corner next to the wall, and sizes it from the slope's Wedge Size. So a 1 x 1 slope gets a small arrow
//   and a 2.5 x 2.5 slope a big one, with nothing to place by hand. It also works on a slope turned 180 (Y).
[ExecuteAlways]
[DisallowMultipleComponent]
public class ClimbSlope : MonoBehaviour
{
    [Tooltip("Off = this slope acts like a normal slope for a moment (handy for testing, or to switch it from a script)")]
    public bool AllowClimb = true;

    [Header("Arrow sign (optional)")]
    [Tooltip("The child Quad with the arrow. Empty = no arrow.")]
    public Transform Sign;

    [Tooltip("Size of the arrow compared to the slope. 0.5 = half the slope (fits inside the triangle).")]
    [Range(0.2f, 1f)] public float SignScale = 0.5f;

    [Tooltip("Space between the arrow and the edges of the slope, compared to the slope.")]
    [Range(0f, 0.3f)] public float SignMargin = 0.06f;

    // how far in front of the slope the arrow floats (so the two never flicker on the same spot)
    private const float SignGap = 0.03f;

    private NeonShapeMesh _shape;

    private void Awake()
    {
        PlaceSign();
    }

#if UNITY_EDITOR
    // Edit mode only: the arrow follows when you change the Wedge Size. Nothing runs here while playing.
    private void Update()
    {
        if (!Application.isPlaying)
            PlaceSign();
    }
#endif

    // Puts the arrow in the corner under the wall, pointing up
    public void PlaceSign()
    {
        if (Sign == null) return;

        if (_shape == null && !TryGetComponent(out _shape)) return;

        Vector3 wedge = _shape.WedgeSize;
        float small = Mathf.Min(wedge.x, wedge.y);
        float size = small * SignScale;
        float inset = size * 0.5f + small * SignMargin;

        // the face the camera sees: -Z normally, +Z when the slope is turned 180 around Y
        float front = transform.forward.z >= 0f ? -1f : 1f;

        Vector3 position = new Vector3(wedge.x * 0.5f - inset, inset, front * (wedge.z * 0.5f + SignGap));
        Vector3 scale = new Vector3(size, size, 1f);

        // only write when something changed (keeps the scene clean in the Editor)
        if ((Sign.localPosition - position).sqrMagnitude > 0.000001f) Sign.localPosition = position;
        if ((Sign.localScale - scale).sqrMagnitude > 0.000001f) Sign.localScale = scale;
    }
}
