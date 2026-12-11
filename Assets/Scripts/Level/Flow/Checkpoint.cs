using UnityEngine;

// Saves the player's respawn point and swaps its indicator material when activated.
public class Checkpoint : MonoBehaviour
{
    public Renderer IndicatorRenderer;
    public Material InactiveMaterial;
    public Material ActiveMaterial;
    public ParticleSystem ActivateEffect;

    private static Checkpoint _current;

    private void Start()
    {
        if (IndicatorRenderer != null && InactiveMaterial != null)
            IndicatorRenderer.sharedMaterial = InactiveMaterial;
    }

    private void OnDestroy()
    {
        if (_current == this)
            _current = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO _)) return;
        if (_current == this) return;

        // Reset the previously active checkpoint back to its inactive material
        if (_current != null && _current.IndicatorRenderer != null && _current.InactiveMaterial != null)
            _current.IndicatorRenderer.sharedMaterial = _current.InactiveMaterial;

        _current = this;
        if (IndicatorRenderer != null && ActiveMaterial != null)
            IndicatorRenderer.sharedMaterial = ActiveMaterial;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.SetCheckpoint(transform.position);

        Sfx.Play(SfxType.Checkpoint);
        if (ActivateEffect != null)
            ActivateEffect.Play(true);
    }
}