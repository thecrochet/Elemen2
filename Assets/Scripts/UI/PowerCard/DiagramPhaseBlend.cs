using UnityEngine;

// The Water diagram: a ball that is ICE at the start of its trajectory and VAPOR at the end.
// It follows a DiagramArc (its tip, 0..1) and sends the change to the ball's shader (_Phase: 0 = ice, 1 = vapour).
// Unscaled time, like the arc.
public class DiagramPhaseBlend : MonoBehaviour
{
    [Tooltip("The trajectory the ball rides")]
    public DiagramArc Arc;

    [Tooltip("The ball (shader Elemento/Ball/Water Diagram)")]
    public Renderer Ball;

    [Header("Where the ice turns into vapour (0 = start of the arc, 1 = its end)")]
    [Range(0f, 1f)] public float StartAt = 0.3f;
    [Range(0f, 1f)] public float EndAt = 0.95f;

    [Header("Cloud (optional)")]
    [Tooltip("Soft puffs (same shader, always vapour) that grow while the ball turns into vapour")]
    public Renderer[] Puffs;

    [Tooltip("How much the puffs breathe (0 = still)")]
    [Range(0f, 0.3f)] public float Breathing = 0.06f;

    private static readonly int PhaseId = Shader.PropertyToID("_Phase");
    private MaterialPropertyBlock _block;
    private Vector3[] _sizes;
    private float _time;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _sizes = new Vector3[Puffs != null ? Puffs.Length : 0];

        for (int i = 0; i < _sizes.Length; i++)
            if (Puffs[i] != null)
                _sizes[i] = Puffs[i].transform.localScale;

        if (Arc == null || Ball == null)
            Debug.LogWarning("DiagramPhaseBlend " + name + ": no Arc or no Ball linked, the ball stays ice.");
    }

    // after PowerDiagramRig: it writes the clock in the same block, so this one reads it first and adds the phase
    private void LateUpdate()
    {
        if (Arc == null || Ball == null) return;

        _time += Time.unscaledDeltaTime;
        float phase = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StartAt, EndAt, Arc.Reveal));

        Send(Ball, phase);

        for (int i = 0; i < _sizes.Length; i++)
        {
            if (Puffs[i] == null) continue;

            // each puff starts a little after the one before
            float grow = Mathf.Clamp01(phase * (1f + i * 0.25f) - i * 0.25f);
            bool show = grow > 0.01f;
            if (Puffs[i].enabled != show) Puffs[i].enabled = show;
            if (!show) continue;

            float breathe = 1f + Mathf.Sin(_time * 1.7f + i * 2.1f) * Breathing;
            Puffs[i].transform.localScale = _sizes[i] * (grow * breathe);
            Send(Puffs[i], 1f);
        }
    }

    private void Send(Renderer target, float phase)
    {
        target.GetPropertyBlock(_block);
        _block.SetFloat(PhaseId, phase);
        target.SetPropertyBlock(_block);
    }
}
