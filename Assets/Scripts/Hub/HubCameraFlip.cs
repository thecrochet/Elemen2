using Unity.Cinemachine;
using UnityEngine;

// When the ball walks on the ceiling, the hub camera moves below it and looks up.
// Put this on CM_Hub. The values already on the camera are the "normal" ones.
[RequireComponent(typeof(CinemachineFollow))]
public class HubCameraFlip : MonoBehaviour
{
    public CC_ELEMENTO Player;

    public Vector3 FlippedOffset = new Vector3(0f, -6f, -16f);
    public float FlippedPitch = -20f;   // negative = looking up
    [Min(0.1f)] public float BlendSpeed = 4f;

    private CinemachineFollow _follow;
    private Vector3 _normalOffset;
    private float _normalPitch;
    private float _blend;

    private void Awake()
    {
        _follow = GetComponent<CinemachineFollow>();
        _normalOffset = _follow.FollowOffset;
        _normalPitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
    }

    private void Update()
    {
        if (Player == null) return;

        float target = Player.IsGravityFlipped ? 1f : 0f;
        _blend = Mathf.MoveTowards(_blend, target, BlendSpeed * 0.5f * Time.deltaTime);
        float eased = Mathf.SmoothStep(0f, 1f, _blend);

        _follow.FollowOffset = Vector3.Lerp(_normalOffset, FlippedOffset, eased);

        Vector3 angles = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(Mathf.Lerp(_normalPitch, FlippedPitch, eased), angles.y, 0f);
    }
}
