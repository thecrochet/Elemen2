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

    private void Awake()
    {
        if (DiagramCamera == null)
            DiagramCamera = GetComponentInChildren<Camera>(true);

        if (DiagramCamera == null)
            Debug.LogWarning("PowerDiagramRig " + name + ": no camera in the rig, the diagram will stay empty.");
        else
            DiagramCamera.enabled = false;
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
        gameObject.SetActive(true);
        if (DiagramCamera == null) return;

        DiagramCamera.targetTexture = target;
        DiagramCamera.enabled = true;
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
