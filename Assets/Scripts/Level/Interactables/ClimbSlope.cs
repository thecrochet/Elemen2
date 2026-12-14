using UnityEngine;

// ------------------------------------------------------------------
// CLIMB SLOPE (marker)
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
// The color is NOT set here: give the prefab its own material (ex: M_Shape_Climb)
// so the player can read "this slope sends me up the wall".
[DisallowMultipleComponent]
public class ClimbSlope : MonoBehaviour
{
    [Tooltip("Off = this slope acts like a normal slope for a moment (handy for testing, or to switch it from a script)")]
    public bool AllowClimb = true;
}
