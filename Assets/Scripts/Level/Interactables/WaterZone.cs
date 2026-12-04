using System.Collections.Generic;
using UnityEngine;

// A pool of coolant. Two modes:
//
//   SWIM  = Mario-style: you sink slowly and every Jump press is a stroke up (mash to climb).
//           Hold Jump while leaving the surface to hop out.
//   FLOAT = low gravity. No strokes: jumps work as usual (from the ground, double jump...), but gravity is weak,
//           you move slower, and HOLDING Jump longer makes a bigger jump (letting go cuts it).
//
// In both modes dash and ground pound still work, but slower, and the parachute does not open.
// The pivot is the CENTER. Change Size, never the scale, and do not rotate it.
// No trigger collider: the character controller checks by math if the ball's middle is inside.
public class WaterZone : MonoBehaviour
{
    public enum PoolMode
    {
        Swim,
        Float
    }

    public static readonly List<WaterZone> All = new List<WaterZone>(8);

    public PoolMode Mode = PoolMode.Swim;

    public Vector2 Size = new Vector2(12f, 8f);

    [Header("Both modes")]
    // part of the normal gravity inside
    [Range(0.05f, 1f)] public float GravityScale = 0.3f;
    public float MaxSinkSpeed = 4f;
    // faster upward speeds (a jump into the pool) are slowed down to this
    public float MaxRiseSpeed = 10f;
    // part of the normal left/right speed
    [Range(0.2f, 1f)] public float MoveSpeedScale = 0.7f;
    [Range(0.2f, 1f)] public float DashScale = 0.65f;
    [Range(0.2f, 1f)] public float GroundPoundScale = 0.5f;

    [Header("Swim mode only")]
    // upward speed of one stroke
    public float StrokeStrength = 9f;
    // upward speed when you hop out of the surface holding Jump
    public float ExitJumpStrength = 17f;

    [Header("Float mode only")]
    // part of the normal jump speed. With weak gravity, 0.85 still goes much higher than a jump outside.
    [Range(0.3f, 1.5f)] public float JumpScale = 0.85f;

    // the picture (filled by the menu)
    public Transform Visual;

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        Size = new Vector2(Mathf.Max(1f, Size.x), Mathf.Max(1f, Size.y));

        if (Visual == null) return;

        Visual.localPosition = new Vector3(0f, 0f, 0.6f);
        Visual.localScale = new Vector3(Size.x, Size.y, 1f);
    }

    public bool Contains(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        return Mathf.Abs(offset.x) <= Size.x * 0.5f && Mathf.Abs(offset.y) <= Size.y * 0.5f;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = Mode == PoolMode.Swim ? new Color(0.2f, 0.6f, 1f, 0.8f) : new Color(0.2f, 1f, 0.7f, 0.8f);
        Gizmos.DrawWireCube(transform.position, new Vector3(Size.x, Size.y, 1f));
    }
#endif
}
