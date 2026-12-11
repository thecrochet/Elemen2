using UnityEngine;

// Plays the starting portal particle effect when the scene loads.
public class LevelStart : MonoBehaviour
{
    public ParticleSystem StartEffect;

    private void Start()
    {
        if (StartEffect != null)
            StartEffect.Play(true);
    }
}