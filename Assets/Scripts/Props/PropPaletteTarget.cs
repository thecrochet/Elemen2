using UnityEngine;

// Records which renderers on a generated prop use Surface, Line, or TracePulse materials,
// allowing instant world-palette switching without hardcoding child names.
public class PropPaletteTarget : MonoBehaviour
{
    [Header("Role")]
    [Tooltip("Depth band of this prop (selects Frame/Mid vs Far vs FG materials).")]
    public PropBand Band = PropBand.Far;

    [Tooltip("MeshRenderers receiving the band surface material (M_BG_Wireframe / M_BG_Deep / M_FG_Silhouette).")]
    public Renderer[] SurfaceRenderers;

    [Tooltip("LineRenderers receiving the band line material (M_BG_Line / M_FG_Line).")]
    public Renderer[] LineRenderers;

    [Tooltip("LineRenderers receiving the world TracePulse material (M_TracePulse_<World>).")]
    public Renderer[] TracePulseRenderers;

    [Tooltip("Optional DepthTint component refreshed after material swap.")]
    public DepthTint DepthTint;

    public void ApplyWorld(PropWorld world, PropWorldPalette palette)
    {
        if (palette == null) return;

        Material surfaceMat = palette.GetSurfaceMaterial(world, Band);
        Material lineMat = palette.GetLineMaterial(world, Band);
        Material pulseMat = palette.GetTracePulseMaterial(world);

        if (surfaceMat != null && SurfaceRenderers != null)
        {
            for (int i = 0; i < SurfaceRenderers.Length; i++)
            {
                if (SurfaceRenderers[i] != null)
                    SurfaceRenderers[i].sharedMaterial = surfaceMat;
            }
        }

        if (lineMat != null && LineRenderers != null)
        {
            for (int i = 0; i < LineRenderers.Length; i++)
            {
                if (LineRenderers[i] != null)
                    LineRenderers[i].sharedMaterial = lineMat;
            }
        }

        if (pulseMat != null && TracePulseRenderers != null)
        {
            for (int i = 0; i < TracePulseRenderers.Length; i++)
            {
                if (TracePulseRenderers[i] != null)
                    TracePulseRenderers[i].sharedMaterial = pulseMat;
            }
        }

        if (DepthTint != null)
            DepthTint.SetWorld(world, palette);
    }
}
