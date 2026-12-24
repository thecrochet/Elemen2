using System.Collections.Generic;
using UnityEngine;

// A chip that is dark until its HubLock is REVEALED (the lock opens, or its unlock shot reaches the reveal), then fades up to full light.
// Put this on an object of its own (not inside HUB_LAYOUT) and drag the chip's objects into "Roots".
//
// Two ways, chosen by itself:
//   - no HubLightDirector in the scene: it changes _EdgeColor and _GridColor (NeonGrid shader) per object
//   - dark hub (a HubLightDirector is there): it sends each object the light of its zone (_ZoneLight). 0 = only faint outlines,
//     the halo of the ball still lights it. What cannot be dimmed (signs, wind, particles...) is hidden until the lock opens.
// Shared materials are never edited.
public class HubSocketGlow : MonoBehaviour
{
    public HubLock Lock;

    // every Renderer under these objects is dimmed / lit
    public Transform[] Roots;

    // brightness while the lock is closed (1 = fully lit)
    [Range(0f, 1f)] public float DimBrightness = 0.12f;
    [Min(0f)] public float FadeDuration = 1.5f;

    [Header("Optional: another lit color than the material's own")]
    public bool OverrideColors;
    [ColorUsage(true, true)] public Color LitEdgeColor = new Color(1.4f, 0.35f, 2.2f, 1f);
    [ColorUsage(true, true)] public Color LitGridColor = new Color(0.5f, 0.12f, 0.8f, 1f);

    [Header("Dark hub (only with a HubLightDirector)")]
    [Tooltip("Light of this world while it is closed. 0 = only faint outlines.")]
    [Range(0f, 1f)] public float ClosedLight = 0f;
    [Tooltip("Light of this world once it is open. 1 = the full neon.")]
    [Range(0f, 1.5f)] public float OpenLight = 1f;
    [Tooltip("Seconds to rise from one to the other.")]
    [Min(0.1f)] public float RiseTime = 3f;
    [Tooltip("Flash at the moment it opens, added to the light.")]
    [Range(0f, 1f)] public float OpenFlash = 0.8f;

    // 0 = closed, 1 = open and fully lit. HubMotes follows it.
    public float Lit => _blend;

    // the zone light it sends right now (dark hub). HubBridgeBuild matches its segments to it.
    public float ZoneLight => _zone;

    private static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
    private static readonly int GridId = Shader.PropertyToID("_GridColor");
    private static readonly int ZoneId = Shader.PropertyToID("_ZoneLight");

    private struct Target
    {
        public Renderer Renderer;
        public bool HasColors;
        public Color Edge;
        public Color Grid;
    }

    private readonly List<Target> _targets = new List<Target>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private MaterialPropertyBlock _block;
    private bool _dark;
    private float _blend;   // 0 = dim, 1 = lit
    private float _zone;

    private void Start()
    {
        _block = new MaterialPropertyBlock();
        _dark = HubLightDirector.Instance != null;
        CollectTargets();

        // already open (saved): lit at once, no fade. HubLock reads the save in its Awake.
        _blend = Lock != null && Lock.IsRevealed ? 1f : 0f;
        if (_blend < 1f) ShowHidden(false);
        Apply();
    }

    private void Update()
    {
        if (_blend >= 1f || Lock == null || !Lock.IsRevealed) return;

        if (_blend <= 0f) ShowHidden(true);

        float time = _dark ? RiseTime : FadeDuration;
        _blend = time <= 0f ? 1f : Mathf.MoveTowards(_blend, 1f, Time.deltaTime / time);
        Apply();
    }

    // Test Shot: back to closed (false) or fully lit (true) at once
    public void ResetLit(bool lit)
    {
        if (_block == null) return;   // Start has not run yet
        _blend = lit ? 1f : 0f;
        ShowHidden(lit);
        Apply();
    }

    private void CollectTargets()
    {
        _targets.Clear();
        _hidden.Clear();
        if (Roots == null) return;

        foreach (Transform root in Roots)
        {
            if (root == null) continue;

            // "true": also objects that are switched off now (a bridge that appears later)
            foreach (Renderer item in root.GetComponentsInChildren<Renderer>(true))
            {
                Material material = item.sharedMaterial;
                if (material == null) continue;

                bool colors = material.HasProperty(EdgeId) && (!_dark || OverrideColors);

                if (_dark && !material.HasProperty(ZoneId))
                {
                    if (item.enabled) _hidden.Add(item);
                    continue;
                }

                if (!_dark && !colors) continue;

                _targets.Add(new Target
                {
                    Renderer = item,
                    HasColors = colors,
                    Edge = OverrideColors || !colors ? LitEdgeColor : material.GetColor(EdgeId),
                    Grid = OverrideColors || !colors ? LitGridColor : material.HasProperty(GridId) ? material.GetColor(GridId) : Color.black
                });
            }
        }
    }

    private void ShowHidden(bool show)
    {
        foreach (Renderer item in _hidden)
        {
            if (item != null) item.enabled = show;
        }
    }

    private void Apply()
    {
        // dark hub: the colors stay full, the zone light does the dimming
        float brightness = _dark ? 1f : Mathf.Lerp(DimBrightness, 1f, _blend);

        float zone = Mathf.Lerp(ClosedLight, OpenLight, Mathf.SmoothStep(0f, 1f, _blend));
        if (_blend > 0f && _blend < 1f)
        {
            float left = 1f - _blend;
            zone += OpenFlash * left * left * left * (GameSettings.Flashes ? 1f : 0f);
        }
        _zone = zone;

        foreach (Target target in _targets)
        {
            if (target.Renderer == null) continue;

            target.Renderer.GetPropertyBlock(_block);
            if (target.HasColors)
            {
                _block.SetColor(EdgeId, target.Edge * brightness);
                _block.SetColor(GridId, target.Grid * brightness);
            }
            if (_dark) _block.SetFloat(ZoneId, zone);
            target.Renderer.SetPropertyBlock(_block);
        }
    }
}
