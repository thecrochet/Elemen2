using UnityEngine;

// A lane of wind. GLIDE inside it and it pushes you along its arrows up to Push Speed.
// When you leave, you keep that speed for Keep Time. Without gliding nothing happens: gravity wins.
//
// The pivot is the CENTER. The wind blows along the RED arrow (+X): rotate around Z to aim it.
// Change Length and Width, never the scale.
public class GustLane : AirCurrent
{
    [Header("Lane")]
    public float Length = 10f;
    public float Width = 3f;

    [Header("Push")]
    // speed along the arrows, units per second (running is 16, a dash is 28)
    public float PushSpeed = 18f;
    // how fast you reach that speed
    public float PushAcceleration = 60f;
    // seconds you keep the speed after leaving the lane
    public float KeepTime = 0.5f;

    public Vector3 Direction => transform.right;

    public override bool Contains(Vector3 point)
    {
        Vector3 offset = point - transform.position;

        return Mathf.Abs(Vector3.Dot(offset, transform.right)) <= Length * 0.5f
            && Mathf.Abs(Vector3.Dot(offset, transform.up)) <= Width * 0.5f;
    }

    public override void Apply()
    {
        Length = Mathf.Max(2f, Length);
        Width = Mathf.Max(1f, Width);

        if (Arrows == null) return;

        Arrows.localPosition = new Vector3(0f, 0f, 0.6f);
        Arrows.localRotation = Quaternion.identity;
        Arrows.localScale = new Vector3(Length, Width, 1f);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.color = new Color(0.6f, 1f, 0.9f, 0.6f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(Length, Width, 1f));
        Gizmos.DrawLine(Vector3.zero, Vector3.right * 1.5f);
    }
#endif
}
