using UnityEngine;

// HubCable: a dead copper trace on the floor that fills with light. Needs a LineRenderer with the M_Hub_Cable material.
// Type the corners of its path in "Points" (relative to this object, the first one = the pad).
// Who lights it:
//   - HubConductor, through "Fill" (the lit part gets shorter while the charge runs out), or
//   - "Lit By Block": the cable lights up when that block is broken (the pins of the Air hatch).
[ExecuteAlways]
[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public class HubCable : MonoBehaviour
{
    public Vector3[] Points;

    [Tooltip("Optional: lights the cable when this block is broken.")]
    public DestructibleObject LitByBlock;
    [Tooltip("Optional: an open lock keeps the cable lit.")]
    public HubLock Lock;
    [Tooltip("Seconds for the light to run from one end to the other.")]
    [Min(0.05f)] public float FillTime = 0.7f;

    // the part that should be lit, 0 to 1
    public float Fill { get; set; }

    // -1 = not used (the normal behaviour above). 0 to 1 = this part is shown AT ONCE, in place of everything else:
    // an unlock shot draws the light itself (the pulse runs along the cable, the bridge wiring follows the segments).
    public float OverrideFill { get; set; } = -1f;

    private static readonly int FillId = Shader.PropertyToID("_Fill");
    private static readonly int LengthId = Shader.PropertyToID("_Length");

    private LineRenderer _line;
    private MaterialPropertyBlock _block;
    private float _length;
    private float _shown = -1f;

    private void OnEnable()
    {
        Build();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (isActiveAndEnabled) Build();
    }
#endif

    private void Build()
    {
        _line = GetComponent<LineRenderer>();
        _block ??= new MaterialPropertyBlock();
        if (Points == null || Points.Length < 2) return;

        _line.useWorldSpace = false;
        _line.textureMode = LineTextureMode.Stretch;
        _line.positionCount = Points.Length;
        _line.SetPositions(Points);

        _length = 0f;
        for (int i = 1; i < Points.Length; i++)
            _length += Vector3.Distance(Points[i - 1], Points[i]);

        _shown = -1f;
        Show(0f);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;

        if (OverrideFill >= 0f)
        {
            Show(Mathf.Clamp01(OverrideFill));
            return;
        }

        float wanted = Fill;
        if (LitByBlock != null && LitByBlock.IsBroken) wanted = 1f;
        if (Lock != null && Lock.IsOpen) wanted = 1f;

        Show(Mathf.MoveTowards(Mathf.Max(_shown, 0f), wanted, Time.deltaTime / FillTime));
    }

    private void Show(float fill)
    {
        if (Mathf.Approximately(fill, _shown)) return;

        _shown = fill;
        _line.GetPropertyBlock(_block);
        _block.SetFloat(FillId, fill);
        _block.SetFloat(LengthId, Mathf.Max(_length, 0.1f));
        _line.SetPropertyBlock(_block);
    }

}
