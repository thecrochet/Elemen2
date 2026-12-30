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
//
// Behind the title screen an open world stays closed (dark) until HubLightDirector gives its turn. Then it rises as at a reveal.
//
// Spread (optional): the world lights up from one place to the other instead of all together. Each object starts later the farther
// it is from "Spread From". One object = one light: a big floor slab lights in one go.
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

    [Header("Spread (optional)")]
    [Tooltip("Where the light starts (the entrance of the world). Empty = every object together.")]
    public Transform SpreadFrom;
    [Tooltip("The farthest object starts to rise this many seconds after the nearest one. 0 = every object together.")]
    [Min(0f)] public float SpreadSeconds = 0f;

    // 0 = closed, 1 = open and fully lit. HubMotes follows it. (With a spread: the light at Spread From, where it starts.)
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
        public float Far;   // spread: 0 = at Spread From, 1 = the farthest object
    }

    private readonly List<Target> _targets = new List<Target>();
    private readonly List<Renderer> _hidden = new List<Renderer>();
    private MaterialPropertyBlock _block;
    private bool _dark;
    private float _blend;   // 0 = dim, 1 = lit
    private float _zone;
    private float _elapsed;   // seconds since the reveal
    private bool _done;       // every object is fully lit
    private bool _inRace;
    private bool _held;       // open, but the title is up: dark until its turn
    private float _flash = 1f;   // part of Open Flash: less when the hub wakes up
    private float _sentDim = 1f;   // the race dim of the last Apply
    private readonly List<float> _hiddenFar = new List<float>();   // spread: same as Target.Far, for each hidden object

    private const float LongAgo = 1e6f;

    private bool Spreads => SpreadFrom != null && SpreadSeconds > 0f;
    private float Rise => _dark ? RiseTime : FadeDuration;

    private void Start()
    {
        _block = new MaterialPropertyBlock();
        _dark = HubLightDirector.Instance != null;
        CollectTargets();
        MeasureSpread();

        // already open (saved): lit at once, no fade. HubLock reads the save in its Awake.
        _held = HeldByTitle;
        _blend = Lock != null && Lock.IsRevealed && !_held ? 1f : 0f;
        _done = _blend >= 1f;
        _elapsed = _done ? LongAgo : 0f;
        if (_blend < 1f) ShowHidden(false);
        Apply();
    }

    // one value for the whole race: Race Dim on the HubLightDirector
    private float RaceDim => _inRace && HubLightDirector.Instance != null ? HubLightDirector.Instance.RaceDim : 1f;

    private bool HeldByTitle => Lock != null && HubLightDirector.Instance != null && HubLightDirector.Instance.IsHeld(Lock);

    private void Update()
    {
        if (_sentDim != RaceDim) Apply();   // moved in the Inspector during a race
        if (_held)
        {
            if (HeldByTitle) return;
            _held = false;
            if (Lock.IsRevealed && HubLightDirector.Instance != null) _flash = HubLightDirector.Instance.WakeFlash;
        }
        if (_done || Lock == null || !Lock.IsRevealed) return;

        bool spreads = Spreads;
        if (_blend <= 0f && !spreads) ShowHidden(true);

        float time = Rise;
        _elapsed += Time.deltaTime;
        _blend = time <= 0f ? 1f : Mathf.MoveTowards(_blend, 1f, Time.deltaTime / time);
        if (spreads) ShowHiddenReached();
        _done = _blend >= 1f && (!spreads || _elapsed >= SpreadSeconds + time);
        if (_done) _elapsed = LongAgo;
        Apply();
    }

    // HubRace: a darker version of this world while a race runs (every world, not only the one of the race)
    public bool InRace
    {
        get => _inRace;
        set
        {
            if (value == _inRace) return;
            _inRace = value;
            if (_block != null) Apply();   // null: Start has not run yet, it applies the light itself
        }
    }

    // Test Shot: back to closed (false) or fully lit (true) at once
    public void ResetLit(bool lit)
    {
        if (_block == null) return;   // Start has not run yet
        _held = false;
        _flash = 1f;
        _blend = lit ? 1f : 0f;
        _done = lit;
        _elapsed = lit ? LongAgo : 0f;
        MeasureSpread();
        ShowHidden(lit);
        Apply();
    }

    // how far each object is from Spread From (its nearest point), 0 to 1
    private void MeasureSpread()
    {
        _hiddenFar.Clear();
        if (SpreadFrom == null) return;

        Vector3 from = SpreadFrom.position;
        float farthest = 0.01f;
        for (int i = 0; i < _targets.Count; i++)
        {
            Target target = _targets[i];
            target.Far = DistanceTo(target.Renderer, from);
            farthest = Mathf.Max(farthest, target.Far);
            _targets[i] = target;
        }
        for (int i = 0; i < _hidden.Count; i++)
        {
            _hiddenFar.Add(DistanceTo(_hidden[i], from));
            farthest = Mathf.Max(farthest, _hiddenFar[i]);
        }

        for (int i = 0; i < _targets.Count; i++)
        {
            Target target = _targets[i];
            target.Far = SwitchedOnByReveal(target.Renderer) ? 0f : target.Far / farthest;
            _targets[i] = target;
        }
        for (int i = 0; i < _hiddenFar.Count; i++) _hiddenFar[i] = SwitchedOnByReveal(_hidden[i]) ? 0f : _hiddenFar[i] / farthest;
    }

    // the portal ignites by itself at the reveal: the spread never delays it (it is the bright point far away)
    private bool SwitchedOnByReveal(Renderer item)
    {
        if (item == null || Lock == null || Lock.ShowOnReveal == null) return false;
        foreach (GameObject shown in Lock.ShowOnReveal)
            if (shown != null && item.transform.IsChildOf(shown.transform)) return true;
        return false;
    }

    // from the mesh, not Renderer.bounds: right for an object that is switched off too (the portal)
    private static float DistanceTo(Renderer item, Vector3 from)
    {
        if (item == null) return 0f;
        Transform t = item.transform;
        if (!(item is MeshRenderer)) return Vector3.Distance(t.position, from);
        return Vector3.Distance(t.TransformPoint(item.localBounds.ClosestPoint(t.InverseTransformPoint(from))), from);
    }

    // spread: the hidden objects the light has reached
    private void ShowHiddenReached()
    {
        for (int i = 0; i < _hidden.Count && i < _hiddenFar.Count; i++)
        {
            Renderer item = _hidden[i];
            if (item != null && !item.enabled && _elapsed >= _hiddenFar[i] * SpreadSeconds) item.enabled = true;
        }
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
        _sentDim = RaceDim;
        LightOf(_blend, out float brightness, out float zone);
        _zone = zone;
        bool spreads = Spreads;
        float rise = Mathf.Max(Rise, 0.01f);

        foreach (Target target in _targets)
        {
            if (target.Renderer == null) continue;

            if (spreads) LightOf(Mathf.Clamp01((_elapsed - target.Far * SpreadSeconds) / rise), out brightness, out zone);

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

    // the light of an object at this point of its rise (0 = closed, 1 = fully lit)
    private void LightOf(float blend, out float brightness, out float zone)
    {
        // dark hub: the colors stay full, the zone light does the dimming
        brightness = _dark ? 1f : Mathf.Lerp(DimBrightness, 1f, blend);

        zone = Mathf.Lerp(ClosedLight, OpenLight, Mathf.SmoothStep(0f, 1f, blend));
        if (blend > 0f && blend < 1f)
        {
            float left = 1f - blend;
            zone += OpenFlash * _flash * left * left * left * (GameSettings.Flashes ? 1f : 0f);
        }
        zone *= RaceDim;
    }
}
