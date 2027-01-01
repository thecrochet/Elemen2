using UnityEngine;

// Put this on a checkpoint object with a Collider (Is Trigger checked).
//
// When the player touches it:
//   - he comes back HERE the next time he dies
//   - everything he did so far is kept (collected pickups, broken objects, current power)
//   - everything he does AFTER it comes back after a death
public class Checkpoint : MonoBehaviour
{
    // Where the player comes back. If empty, the checkpoint's own position is used.
    // Tip: use a child object placed just above the floor.
    public Transform RespawnPoint;

    // Optional: a ParticleSystem (Play On Awake OFF) that plays when the checkpoint is reached
    public ParticleSystem ActivateEffect;

    [Tooltip("HUB. On = after a fall the ball (and the camera) looks along the blue arrow (Z) of the Respawn Point. " +
             "Off = it keeps the direction of the last spawn, as in every level.")]
    public bool TurnBall = false;

    public Vector3 Position => RespawnPoint != null ? RespawnPoint.position : transform.position;

    // only the turn around the vertical axis: the ball always stands upright
    public Quaternion Facing
    {
        get
        {
            Transform point = RespawnPoint != null ? RespawnPoint : transform;
            return Quaternion.Euler(0f, point.eulerAngles.y, 0f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (RespawnManager.Instance == null) return;

        // SetCheckpoint is true only for a new checkpoint, so touching the same one twice does nothing
        if (RespawnManager.Instance.SetCheckpoint(this))
        {
            Sfx.Play(SfxType.Checkpoint);

            if (ActivateEffect != null)
                ActivateEffect.Play();
        }
    }

    // which way the ball will look (only when Turn Ball is on)
    private void OnDrawGizmosSelected()
    {
        if (!TurnBall) return;
        Gizmos.color = Color.cyan;
        Vector3 from = Position + Vector3.up;
        Vector3 to = from + Facing * Vector3.forward * 4f;
        Gizmos.DrawLine(from, to);
        Gizmos.DrawSphere(to, 0.25f);
    }
}
