using UnityEngine;

// Put ONE in a boss level: finishing the level gives this power for good.
public class PowerReward : MonoBehaviour
{
    public PowerUpType Power = PowerUpType.Fire;

    private bool _given;

    private void Update()
    {
        if (_given || LevelManager.Instance == null || !LevelManager.Instance.IsFinished) return;

        _given = true;
        PowerSave.Unlock(Power);
    }
}
