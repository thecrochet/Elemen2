using System;
using UnityEngine;

[CreateAssetMenu(fileName = "PropWorldPalette", menuName = "Elemento/Props/World Palette")]
public class PropWorldPalette : ScriptableObject
{
    [Serializable]
    public struct WorldEntry
    {
        [Tooltip("World this palette row applies to.")]
        public PropWorld World;

        [Tooltip("Material for Frame (+3..+6) and Mid (+6..+20) band surfaces (M_BG_Wireframe_<World>).")]
        public Material FrameMidMaterial;

        [Tooltip("Material for Far (+20..+48) and Floor band surfaces (M_BG_Deep_<World>).")]
        public Material FarMaterial;

        [Tooltip("Material for Mid/Far LineRenderers (M_BG_Line_<World>).")]
        public Material LineMaterial;

        [Tooltip("Material for scrolling data pulses on traces/cables (M_TracePulse_<World>).")]
        public Material TracePulseMaterial;

        [Tooltip("Material for billboard 4-point star node flares (M_NodeFlare_<World>).")]
        public Material NodeFlareMaterial;

        [Tooltip("Material for far horizon gradient band (M_HorizonGlow_<World>).")]
        public Material HorizonGlowMaterial;

        [Tooltip("Material for soft floor glow pools under landmarks/hazards (M_GlowPool_<World>).")]
        public Material GlowPoolMaterial;

        [Tooltip("Material for very far procedural city carpet (M_CityCarpet_<World>).")]
        public Material CityCarpetMaterial;

        [Tooltip("Material for soft atmospheric horizon haze band (M_HorizonHaze_<World>).")]
        public Material HorizonHazeMaterial;

        [Tooltip("Material for pure-shader floating dust motes (M_DustMotes_<World>).")]
        public Material DustMotesMaterial;

        [Tooltip("Material for depth-writing blurred foreground hardware silhouettes (M_FG_Blur_<World>).")]
        public Material FgBlurredMaterial;

        [Tooltip("Material for tall far skyline silhouettes at Z +40..+140 with extended fade range (M_FarSkyline_<World>).")]
        public Material FarSkylineMaterial;

        [Tooltip("World void/fog tint used by DepthTint on distant props.")]
        public Color FogColor;
    }

    [Header("Universal Foreground Materials")]
    [Tooltip("Shared dark silhouette material for FG props (M_FG_Silhouette).")]
    public Material FgSilhouetteMaterial;

    [Tooltip("Shared dark line material for FG cables/wires (M_FG_Line).")]
    public Material FgLineMaterial;

    [Header("Per-World Prop Materials")]
    [Tooltip("One entry per world (Tutorial, Fire, Earth, Air, Water, Aether).")]
    public WorldEntry[] Worlds = new WorldEntry[6];

    public bool TryGetEntry(PropWorld world, out WorldEntry entry)
    {
        if (Worlds != null)
        {
            for (int i = 0; i < Worlds.Length; i++)
            {
                if (Worlds[i].World == world)
                {
                    entry = Worlds[i];
                    return true;
                }
            }
        }

        entry = default;
        return false;
    }

    public Material GetSurfaceMaterial(PropWorld world, PropBand band)
    {
        if (band == PropBand.FG)
            return FgSilhouetteMaterial;

        if (!TryGetEntry(world, out WorldEntry entry))
            return null;

        return (band == PropBand.Far || band == PropBand.Floor)
            ? entry.FarMaterial
            : entry.FrameMidMaterial;
    }

    public Material GetLineMaterial(PropWorld world, PropBand band)
    {
        if (band == PropBand.FG)
            return FgLineMaterial;

        return TryGetEntry(world, out WorldEntry entry) ? entry.LineMaterial : null;
    }

    public Material GetTracePulseMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.TracePulseMaterial : null;
    }

    public Material GetNodeFlareMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.NodeFlareMaterial : null;
    }

    public Material GetHorizonGlowMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.HorizonGlowMaterial : null;
    }

    public Material GetGlowPoolMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.GlowPoolMaterial : null;
    }

    public Material GetCityCarpetMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.CityCarpetMaterial : null;
    }

    public Material GetHorizonHazeMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry)
            ? (entry.HorizonHazeMaterial != null ? entry.HorizonHazeMaterial : entry.HorizonGlowMaterial)
            : null;
    }

    public Material GetDustMotesMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.DustMotesMaterial : null;
    }

    public Material GetFgBlurredMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry)
            ? (entry.FgBlurredMaterial != null ? entry.FgBlurredMaterial : FgSilhouetteMaterial)
            : FgSilhouetteMaterial;
    }

    public Material GetFarSkylineMaterial(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry)
            ? (entry.FarSkylineMaterial != null ? entry.FarSkylineMaterial : entry.FarMaterial)
            : null;
    }

    public Color GetFogColor(PropWorld world)
    {
        return TryGetEntry(world, out WorldEntry entry) ? entry.FogColor : Color.black;
    }
}
