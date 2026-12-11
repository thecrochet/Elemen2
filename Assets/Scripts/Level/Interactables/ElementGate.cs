using UnityEngine;

// Gate trigger that switches the player's elemental power and tints its own materials to match.
public class ElementGate : MonoBehaviour
{
    public PowerUpType Element = PowerUpType.Fire;
    public Renderer[] GateRenderers;
    public Material FireMaterial;
    public Material AirMaterial;
    public Material EarthMaterial;
    public Material WaterMaterial;
    public Material AetherMaterial;
    public Material BaseMaterial;
    public ParticleSystem CrossEffect;
    public bool PlayCollectBurst = true;

    private void Start()
    {
        Material mat = GetMaterialFor(Element);
        if (mat == null || GateRenderers == null) return;

        for (int i = 0; i < GateRenderers.Length; i++)
        {
            if (GateRenderers[i] != null)
                GateRenderers[i].sharedMaterial = mat;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (player.CurrentPower == Element) return;

        player.SetPower(Element);
        Sfx.Play(SfxType.GateSwitch);

        if (PlayCollectBurst)
            Vfx.PlayTinted(VfxType.GateSwitch, transform.position, Quaternion.identity, Element);

        if (CrossEffect != null)
            CrossEffect.Play(true);
    }

    private Material GetMaterialFor(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return FireMaterial;
            case PowerUpType.Air: return AirMaterial;
            case PowerUpType.Earth: return EarthMaterial;
            case PowerUpType.Water: return WaterMaterial;
            case PowerUpType.Aether: return AetherMaterial;
            default: return BaseMaterial;
        }
    }
}