using UnityEngine;

// Goal trigger that finishes the level and starts the exit sequence if one is assigned.
public class LevelGoal : MonoBehaviour
{
    public ParticleSystem FinishEffect;
    public LevelExitSequence ExitSequence;

    private bool _triggered;

    private void OnTriggerEnter(Collider other)
    {
        if (_triggered) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        _triggered = true;

        if (FinishEffect != null)
            FinishEffect.Play(true);

        if (LevelManager.Instance != null)
            LevelManager.Instance.CompleteLevel();

        if (ExitSequence != null)
            ExitSequence.Play(player);
        else
            player.FinishLevel();
    }
}