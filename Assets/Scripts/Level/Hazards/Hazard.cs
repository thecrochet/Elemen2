using UnityEngine;

// Trigger hazard that plays a hit effect at the contact point and kills the player.
public class Hazard : MonoBehaviour
{
    public ParticleSystem HitEffect;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO _)) return;

        if (HitEffect != null)
        {
            HitEffect.transform.position = other.ClosestPoint(transform.position);
            HitEffect.Play(true);
        }

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.KillPlayer();
    }
}