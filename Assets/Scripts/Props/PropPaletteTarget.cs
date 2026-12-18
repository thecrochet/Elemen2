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

    [Tooltip("Quad renderers receiving the world NodeFlare material (M_NodeFlare_<World>).")]
    public Renderer[] NodeFlareRenderers;

    [Tooltip("Quad renderers receiving the world HorizonGlow material (M_HorizonGlow_<World>).")]
    public Renderer[] HorizonGlowRenderers;

    [Tooltip("Quad renderers receiving the world GlowPool material (M_GlowPool_<World>).")]
    public Renderer[] GlowPoolRenderers;

    [Tooltip("MeshRenderers receiving the world CityCarpet material (M_CityCarpet_<World>).")]
    public Renderer[] CityCarpetRenderers;

    [Tooltip("Quad renderers receiving the world HorizonHaze material (M_HorizonHaze_<World>).")]
    public Renderer[] HorizonHazeRenderers;

    [Tooltip("Quad renderers receiving the world DustMotes material (M_DustMotes_<World>).")]
    public Renderer[] DustMotesRenderers;

    [Tooltip("MeshRenderers receiving the world depth-writing FGBlurred material (M_FG_Blur_<World>).")]
    public Renderer[] FgBlurredRenderers;

    [Tooltip("Optional DepthTint component refreshed after material swap.")]
    public DepthTint DepthTint;

    public void ApplyWorld(PropWorld world, PropWorldPalette palette)
    {
        if (palette == null) return;

        Material surfaceMat = palette.GetSurfaceMaterial(world, Band);
        Material lineMat = palette.GetLineMaterial(world, Band);
        Material pulseMat = palette.GetTracePulseMaterial(world);
        Material flareMat = palette.GetNodeFlareMaterial(world);
        Material horizonMat = palette.GetHorizonGlowMaterial(world);
        Material glowPoolMat = palette.GetGlowPoolMaterial(world);
        Material cityCarpetMat = palette.GetCityCarpetMaterial(world);
        Material horizonHazeMat = palette.GetHorizonHazeMaterial(world);
        Material dustMotesMat = palette.GetDustMotesMaterial(world);
        Material fgBlurredMat = palette.GetFgBlurredMaterial(world);

        SwapArray(SurfaceRenderers, surfaceMat);
        SwapArray(LineRenderers, lineMat);
        SwapArray(TracePulseRenderers, pulseMat);
        SwapArray(NodeFlareRenderers, flareMat);
        SwapArray(HorizonGlowRenderers, horizonMat);
        SwapArray(GlowPoolRenderers, glowPoolMat);
        SwapArray(CityCarpetRenderers, cityCarpetMat);
        SwapArray(HorizonHazeRenderers, horizonHazeMat);
        SwapArray(DustMotesRenderers, dustMotesMat);
        SwapArray(FgBlurredRenderers, fgBlurredMat);

        if (DepthTint != null && DepthTint.isActiveAndEnabled)
            DepthTint.SetWorld(world, palette);

        if (TryGetComponent<LEDBlink>(out var ledBlink))
            ledBlink.RefreshLitMaterials();

        if (TryGetComponent<GlitchFlicker>(out var glitchFlicker))
            glitchFlicker.RefreshBaseMaterials();
    }

    private static void SwapArray(Renderer[] renderers, Material mat)
    {
        if (mat == null || renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].sharedMaterial = mat;
        }
    }
}
