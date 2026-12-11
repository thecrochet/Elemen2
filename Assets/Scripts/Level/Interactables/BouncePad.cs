using UnityEngine;

// Launches the player upward on contact, with extra height if hit with a Ground Pound.
public class BouncePad : MonoBehaviour
{
    public float LaunchStrength = 26f;
    public float GroundPoundLaunchStrength = 40f;
    public ParticleSystem LaunchEffect;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (!player.LaunchFromPad(LaunchStrength, GroundPoundLaunchStrength)) return;

        Sfx.Play(SfxType.PadLaunch);
        if (LaunchEffect != null)
            LaunchEffect.Play();
    }
}