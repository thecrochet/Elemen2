using UnityEngine;

public class LevelStart : MonoBehaviour
{
    public ParticleSystem StartEffect;

    private void Start()
    {
        if (StartEffect != null)
            StartEffect.Play(true);
    }
}