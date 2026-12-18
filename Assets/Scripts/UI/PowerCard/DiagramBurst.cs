using UnityEngine;

// The wall breaking in a power diagram: when the tip of a trajectory (DiagramArc) reaches the wall, sparks fly,
// the cracks flash and a hole opens. The wall is whole again when the trajectory starts over.
// It follows the arc itself, so changing the arc's timing keeps both in sync. Unscaled time.
public class DiagramBurst : MonoBehaviour
{
    [System.Serializable]
    public struct Spray
    {
        public ParticleSystem Particles;

        [Tooltip("How many particles at each hit")]
        [Min(0)] public int Count;
    }

    [Header("When")]
    [Tooltip("The trajectory that breaks the wall")]
    public DiagramArc Arc;

    [Tooltip("Where the wall is along the trajectory (0 = its start, 1 = its end)")]
    [Range(0.01f, 1f)] public float HitAt = 0.45f;

    [Header("What")]
    public Spray[] Sprays;

    [Tooltip("The glowing cracks (hidden until the hit)")]
    public Renderer Cracks;

    [Tooltip("Hidden until the hit (the dark opening in the wall)")]
    public Renderer Hole;

    [Header("Crack flash")]
    [ColorUsage(false, true)] public Color FlashColour = new Color(4f, 2.4f, 0.8f);
    [ColorUsage(false, true)] public Color GlowColour = new Color(1.1f, 0.5f, 0.02f);

    [Tooltip("Seconds from the white-hot flash to the calm glow")]
    [Min(0.05f)] public float FlashTime = 0.45f;

    [Tooltip("How much the glow breathes after the flash (0 = still)")]
    [Range(0f, 0.5f)] public float Breathing = 0.2f;

    private static readonly int ColourId = Shader.PropertyToID("_Color");
    private MaterialPropertyBlock _block;
    private bool _open;
    private float _time;

    private void OnEnable()
    {
        if (_block == null) _block = new MaterialPropertyBlock();
        SetOpen(false);
    }

    private void Update()
    {
        if (Arc == null) return;

        bool hit = Arc.Reveal >= HitAt;
        if (hit != _open) SetOpen(hit);
        if (!_open || Cracks == null) return;

        _time += Time.unscaledDeltaTime;

        float t = Mathf.Clamp01(_time / FlashTime);
        Color colour = Color.Lerp(FlashColour, GlowColour, 1f - (1f - t) * (1f - t));
        colour *= 1f - Breathing * (0.5f + 0.5f * Mathf.Sin(_time * 9f)) * t;
        colour.a = 1f;

        _block.SetColor(ColourId, colour);
        Cracks.SetPropertyBlock(_block);
    }

    private void SetOpen(bool open)
    {
        _open = open;
        _time = 0f;

        if (Cracks != null) Cracks.enabled = open;
        if (Hole != null) Hole.enabled = open;
        if (!open || Sprays == null) return;

        for (int i = 0; i < Sprays.Length; i++)
            if (Sprays[i].Particles != null)
                Sprays[i].Particles.Emit(Sprays[i].Count);
    }
}
