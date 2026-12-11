using UnityEngine;

// Trigger zone that temporarily overrides camera distance/offset via CameraZoneBlender.
[RequireComponent(typeof(BoxCollider))]
public class CameraZone : MonoBehaviour, IResettable
{
    public bool ChangeDistance = true;
    public float CameraDistance = 40f;
    public bool ChangeOffset = false;
    public Vector3 TargetOffset = new Vector3(0f, 1f, 0f);
    [Min(0.05f)] public float BlendTime = 0.8f;

    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player) || player.PlayerCamera == null) return;
        CameraZoneBlender.Get(player.PlayerCamera)?.Enter(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player) || player.PlayerCamera == null) return;
        CameraZoneBlender.Get(player.PlayerCamera)?.Exit(this);
    }

    public void CommitState() { }

    // Clear camera overrides when the player respawns
    public void ResetObject()
    {
        if (CameraZoneBlender.Current != null)
            CameraZoneBlender.Current.ClearAll();
    }
}