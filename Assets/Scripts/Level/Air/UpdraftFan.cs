using UnityEngine;

// A fan with a column of rising air. GLIDE inside it and you climb smoothly up to Rise Speed,
// then slow down and hover at the top of the column (the apex). Release glide and you fall normally.
//
// The pivot is the BOTTOM CENTER of the column. The column goes along the GREEN arrow (+Y).
// Change Width and Height, never the scale.
public class UpdraftFan : AirCurrent
{
    [Header("Column")]
    public float Width = 3f;
    public float Height = 8f;

    [Header("Lift")]
    // top upward speed, units per second
    public float RiseSpeed = 9f;
    // how fast you reach that speed
    public float LiftAcceleration = 45f;
    // how sharply you slow down near the apex (bigger = later and harder stop)
    public float ApexSoftness = 4f;

    // how far above the apex the column still "holds" the ball, so it hovers without jitter
    private const float TopMargin = 1f;

    public Vector3 Direction => transform.up;

    public override bool Contains(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        float along = Vector3.Dot(offset, transform.up);
        float side = Vector3.Dot(offset, transform.right);

        return along >= 0f && along <= Height + TopMargin && Mathf.Abs(side) <= Width * 0.5f;
    }

    // The upward speed the ball should have at this place
    public float TargetSpeed(Vector3 point)
    {
        float left = Height - Vector3.Dot(point - transform.position, transform.up);

        // near the top the target gets smaller, and above it the ball is gently pushed back
        return Mathf.Clamp(left * ApexSoftness, -2f, RiseSpeed);
    }

    public override void Apply()
    {
        Width = Mathf.Max(1f, Width);
        Height = Mathf.Max(2f, Height);

        if (Arrows == null) return;

        // the arrow shader points along +X, so the quad is turned 90 degrees to point up
        Arrows.localPosition = new Vector3(0f, Height * 0.5f, 0.6f);
        Arrows.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Arrows.localScale = new Vector3(Height, Width, 1f);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.color = new Color(0.6f, 1f, 0.9f, 0.6f);
        Gizmos.DrawWireCube(new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, 1f));
    }
#endif
}
