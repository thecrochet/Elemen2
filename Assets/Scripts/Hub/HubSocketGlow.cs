using System.Collections.Generic;
using UnityEngine;

// A chip that is dark until its HubLock opens, then fades up to full light.
// It changes _EdgeColor and _GridColor (NeonGrid shader) per object, so shared materials are never edited.
// Put this on an object of its own (not inside HUB_LAYOUT) and drag the chip's objects into "Roots".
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

    private static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
    private static readonly int GridId = Shader.PropertyToID("_GridColor");

    private struct Target
    {
        public Renderer Renderer;
        public Color Edge;
        public Color Grid;
    }

    private readonly List<Target> _targets = new List<Target>();
    private MaterialPropertyBlock _block;
    private float _blend;   // 0 = dim, 1 = lit

    private void Start()
    {
        _block = new MaterialPropertyBlock();
        CollectTargets();

        // already open (saved): lit at once, no fade. HubLock reads the save in its Awake.
        _blend = Lock != null && Lock.IsOpen ? 1f : 0f;
        Apply();
    }

    private void Update()
    {
        if (_blend >= 1f || Lock == null || !Lock.IsOpen) return;

        _blend = FadeDuration <= 0f ? 1f : Mathf.MoveTowards(_blend, 1f, Time.deltaTime / FadeDuration);
        Apply();
    }

    private void CollectTargets()
    {
        _targets.Clear();
        if (Roots == null) return;

        foreach (Transform root in Roots)
        {
            if (root == null) continue;

            // "true": also objects that are switched off now (a bridge that appears later)
            foreach (Renderer item in root.GetComponentsInChildren<Renderer>(true))
            {
                Material material = item.sharedMaterial;
                if (material == null || !material.HasProperty(EdgeId)) continue;

                _targets.Add(new Target
                {
                    Renderer = item,
                    Edge = OverrideColors ? LitEdgeColor : material.GetColor(EdgeId),
                    Grid = OverrideColors ? LitGridColor : material.HasProperty(GridId) ? material.GetColor(GridId) : Color.black
                });
            }
        }
    }

    private void Apply()
    {
        float brightness = Mathf.Lerp(DimBrightness, 1f, _blend);

        foreach (Target target in _targets)
        {
            if (target.Renderer == null) continue;

            target.Renderer.GetPropertyBlock(_block);
            _block.SetColor(EdgeId, target.Edge * brightness);
            _block.SetColor(GridId, target.Grid * brightness);
            target.Renderer.SetPropertyBlock(_block);
        }
    }
}
