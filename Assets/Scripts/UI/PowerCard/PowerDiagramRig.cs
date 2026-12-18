using TMPro;
using UnityEngine;

// The root of a power diagram prefab (Rig_IonSurge...). A small 3D scene filmed by its own camera
// into a Render Texture, shown on the left of the Power Card.
//
// The Power Card places the rig far below the level (nothing of the level is in view) and turns its
// camera on ONLY while the card is up. Everything inside (DiagramArc, DiagramSpinner, DiagramCrosshair)
// moves on unscaled time, so it stays alive while the game is frozen.
//
// Build a new rig: duplicate Rig_IonSurge, open it, move the ball / prop / arcs, change the labels.
[DisallowMultipleComponent]
public class PowerDiagramRig : MonoBehaviour
{
    [Tooltip("The camera that films the rig (child of the rig). Its Render Texture is given by the Power Card")]
    public Camera DiagramCamera;

    [Tooltip("ON = the 3D labels of the rig take the Power Card's Mono font")]
    public bool UseCardMonoFont = true;

    [Tooltip("Renderers whose material needs a clock that runs while the game is frozen (the ball: Ball_BaseSpark_Diagram)")]
    public Renderer[] ClockRenderers;

    private static readonly int DiagramTimeId = Shader.PropertyToID("_DiagramTime");
    private MaterialPropertyBlock _block;
    private float _time;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();

        if (DiagramCamera == null)
            DiagramCamera = GetComponentInChildren<Camera>(true);

        if (DiagramCamera == null)
            Debug.LogWarning("PowerDiagramRig " + name + ": no camera in the rig, the diagram will stay empty.");
        else
            DiagramCamera.enabled = false;
    }

    // the rig is switched off with the card, so this only runs while the diagram is on screen
    private void Update()
    {
        if (ClockRenderers == null) return;

        _time += Time.unscaledDeltaTime;
        _block.SetFloat(DiagramTimeId, _time);

        for (int i = 0; i < ClockRenderers.Length; i++)
            if (ClockRenderers[i] != null)
                ClockRenderers[i].SetPropertyBlock(_block);
    }

    // called once when the Power Card makes the rig
    public void ApplyFont(TMP_FontAsset font)
    {
        if (!UseCardMonoFont || font == null) return;

        foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
            label.font = font;
    }

    public void Begin(RenderTexture target)
    {
        Clear(target);

        gameObject.SetActive(true);
        if (DiagramCamera == null) return;

        DiagramCamera.targetTexture = target;
        DiagramCamera.enabled = true;
    }

    // black = nothing on the card: the picture of the last card can never flash when a new one opens
    private static void Clear(RenderTexture target)
    {
        if (target == null) return;

        RenderTexture before = RenderTexture.active;
        RenderTexture.active = target;
        GL.Clear(true, true, Color.clear);
        RenderTexture.active = before;
    }

    public void End()
    {
        if (DiagramCamera != null)
        {
            DiagramCamera.enabled = false;
            DiagramCamera.targetTexture = null;
        }

        gameObject.SetActive(false);
    }
}
