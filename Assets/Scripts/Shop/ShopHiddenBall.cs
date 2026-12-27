using System.Collections.Generic;
using UnityEngine;

// Hides the player's ball while the shop is open, with everything that comes from it: its trails, its sparks,
// its light on the blocks and its halo in the dark hub. GiveBack() puts everything back as it was.
//   - Renderer.forceRenderingOff is used, not "enabled": BallVisuals switches "enabled" back on by itself.
//   - the sparks and the run trail are NOT children of the player: they are under the Vfx object.
public class ShopHiddenBall
{
    private readonly List<Renderer> _found = new List<Renderer>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private BallGlow _glow;
    private bool _glowWasOn;
    private HubLightDirector _lights;
    private bool _on;

    public void Hide(CC_ELEMENTO player)
    {
        if (_on || player == null) return;
        _on = true;

        HideAll(player.gameObject);
        if (Vfx.Instance != null) HideAll(Vfx.Instance.gameObject);

        _glow = player.GetComponentInChildren<BallGlow>();
        _glowWasOn = _glow != null && _glow.enabled;
        if (_glowWasOn) _glow.enabled = false;   // its OnDisable switches the light off

        _lights = HubLightDirector.Instance;
        if (_lights == null) return;
        _lights.HaloScale = 0f;
    }

    private void HideAll(GameObject root)
    {
        root.GetComponentsInChildren(true, _found);
        foreach (Renderer renderer in _found)
        {
            if (renderer.forceRenderingOff) continue;   // hidden by somebody else: not ours to give back
            renderer.forceRenderingOff = true;
            _hidden.Add(renderer);
        }
        _found.Clear();
    }

    public void GiveBack()
    {
        if (!_on) return;
        _on = false;

        foreach (Renderer renderer in _hidden)
            if (renderer != null) renderer.forceRenderingOff = false;
        _hidden.Clear();

        if (_glow != null && _glowWasOn) _glow.enabled = true;
        if (_lights != null) _lights.HaloScale = 1f;   // like HubRace and HubVoidFade
    }
}
