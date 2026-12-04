using UnityEngine;

// Gives a power for good when this level is finished (beating a boss).
// Put ONE in the boss level, for example on the same object as the LevelManager.
// Nothing is given in Free mode.
public class BossReward : MonoBehaviour
{
    public PowerUpType Reward = PowerUpType.Fire;

    private void Update()
    {
        if (LevelManager.Instance == null || !LevelManager.Instance.IsFinished) return;

        bool ranked = LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;

        if (ranked)
            PowerSave.Unlock(Reward);

        enabled = false;
    }
}
