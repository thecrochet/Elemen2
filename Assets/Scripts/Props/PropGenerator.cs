using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Builds procedural 2.5D prop hierarchies from a PropRecipe + PropWorldPalette.
// Rules: zero colliders, layer Props (fallback Default), materials from PropWorldPalette,
// Batching Static on non-animated props, ForegroundFade only on FG props, DepthTint off by default.
public static partial class PropGenerator
{
    public const string PropsLayerName = "Props";

    private struct BuildContext
    {
        public PropRecipe Recipe;
        public PropWorldPalette Palette;
        public Material SurfaceMat;
        public Material LineMat;
        public Material PulseMat;
        public Material FlareMat;
        public Material HorizonMat;
        public Material GlowPoolMat;
        public List<Renderer> SurfaceRenderers;
        public List<Renderer> LineRenderers;
        public List<Renderer> PulseRenderers;
        public List<Renderer> FlareRenderers;
        public List<Renderer> HorizonRenderers;
        public List<Renderer> GlowPoolRenderers;
        public List<Renderer> LedRenderers;
        public int Layer;
    }

    public static int GetPropLayer()
    {
        int layer = LayerMask.NameToLayer(PropsLayerName);
        return layer >= 0 ? layer : 0;
    }

    public static GameObject Build(PropRecipe recipe, PropWorldPalette palette)
    {
        if (recipe == null)
        {
            Debug.LogWarning("[PropGenerator] Cannot build prop: recipe is null.");
            return null;
        }

        string rootName = string.IsNullOrWhiteSpace(recipe.PrefabName) ? recipe.name : recipe.PrefabName;
        GameObject root = new GameObject(rootName);

        int layer = GetPropLayer();
        root.layer = layer;

        Material paletteSurface = palette != null ? palette.GetSurfaceMaterial(recipe.World, recipe.Band) : null;
        BuildContext ctx = new BuildContext
        {
            Recipe = recipe,
            Palette = palette,
            SurfaceMat = recipe.OverrideSurfaceMaterial != null ? recipe.OverrideSurfaceMaterial : paletteSurface,
            LineMat = palette != null ? palette.GetLineMaterial(recipe.World, recipe.Band) : null,
            PulseMat = palette != null ? palette.GetTracePulseMaterial(recipe.World) : null,
            FlareMat = palette != null ? palette.GetNodeFlareMaterial(recipe.World) : null,
            HorizonMat = palette != null ? palette.GetHorizonGlowMaterial(recipe.World) : null,
            GlowPoolMat = palette != null ? palette.GetGlowPoolMaterial(recipe.World) : null,
            SurfaceRenderers = new List<Renderer>(32),
            LineRenderers = new List<Renderer>(16),
            PulseRenderers = new List<Renderer>(8),
            FlareRenderers = new List<Renderer>(4),
            HorizonRenderers = new List<Renderer>(2),
            GlowPoolRenderers = new List<Renderer>(2),
            LedRenderers = new List<Renderer>(16),
            Layer = layer
        };

        switch (recipe.ShapeType)
        {
            // Phase 3
            case PropShapeType.RAMStickTower: BuildRAMStickTower(root.transform, ctx); break;
            case PropShapeType.CapacitorPillar: BuildCapacitorPillar(root.transform, ctx); break;
            case PropShapeType.QFPChip: BuildQFPChip(root.transform, ctx); break;
            case PropShapeType.RibbonCableBundle: BuildRibbonCableBundle(root.transform, ctx); break;
            case PropShapeType.HeatsinkWall: BuildHeatsinkWall(root.transform, ctx); break;
            case PropShapeType.ChassisPost: BuildChassisPost(root.transform, ctx); break;

            // Phase 4 — Shared Props
            case PropShapeType.ChipMonolith: BuildChipMonolith(root.transform, ctx); break;
            case PropShapeType.CPUFanGiant: BuildCPUFanGiant(root.transform, ctx); break;
            case PropShapeType.FloatingWireCube: BuildFloatingWireCube(root.transform, ctx); break;
            case PropShapeType.DataPyramid: BuildDataPyramid(root.transform, ctx); break;
            case PropShapeType.DataGridFloorPlane: BuildDataGridFloorPlane(root.transform, ctx); break;
            case PropShapeType.ServerRack: BuildServerRack(root.transform, ctx); break;
            case PropShapeType.Resistor: BuildResistor(root.transform, ctx); break;
            case PropShapeType.InductorRing: BuildInductorRing(root.transform, ctx); break;
            case PropShapeType.LEDRow: BuildLEDRow(root.transform, ctx); break;
            case PropShapeType.CircuitTrace: BuildCircuitTrace(root.transform, ctx); break;
            case PropShapeType.TrussPillar: BuildTrussPillar(root.transform, ctx); break;
            case PropShapeType.SupportBeam: BuildSupportBeam(root.transform, ctx); break;
            case PropShapeType.CornerBracket: BuildCornerBracket(root.transform, ctx); break;
            case PropShapeType.CabinetFrame: BuildCabinetFrame(root.transform, ctx); break;
            case PropShapeType.CableSwoop: BuildCableSwoop(root.transform, ctx); break;
            case PropShapeType.CapacitorEdge: BuildCapacitorEdge(root.transform, ctx); break;
            case PropShapeType.HeatsinkCorner: BuildHeatsinkCorner(root.transform, ctx); break;
            case PropShapeType.PinHeader: BuildPinHeader(root.transform, ctx); break;

            // Phase 4 Additions & Phase 5 Signature Props
            default:
                BuildExtendedShape(root.transform, ctx);
                break;
        }

        // Attach palette target for world switching (only non-override surfaces)
        PropPaletteTarget target = root.AddComponent<PropPaletteTarget>();
        target.Band = recipe.Band;
        target.SurfaceRenderers = recipe.OverrideSurfaceMaterial == null ? ctx.SurfaceRenderers.ToArray() : System.Array.Empty<Renderer>();
        target.LineRenderers = ctx.LineRenderers.ToArray();
        target.TracePulseRenderers = ctx.PulseRenderers.ToArray();
        target.NodeFlareRenderers = ctx.FlareRenderers.ToArray();
        target.HorizonGlowRenderers = ctx.HorizonRenderers.ToArray();
        target.GlowPoolRenderers = ctx.GlowPoolRenderers.ToArray();

        // Optional DepthTint (off by default — MPBs break SRP Batcher)
        if (recipe.AddDepthTint && recipe.Band != PropBand.FG)
        {
            DepthTint tint = root.AddComponent<DepthTint>();
            tint.Configure(palette, recipe.World, recipe.DepthTintStrength);
            target.DepthTint = tint;
        }

        // ForegroundFade ONLY on FG band props
        if (recipe.Band == PropBand.FG)
        {
            root.AddComponent<ForegroundFade>();
        }

        if (recipe.AddPropSpin)
        {
            PropSpin spin = root.AddComponent<PropSpin>();
            spin.Configure(recipe.SpinAxis, recipe.SpinSpeed, true);
        }

        if (recipe.AddPropDrift)
        {
            PropDrift drift = root.AddComponent<PropDrift>();
            drift.Configure(recipe.DriftAxis, recipe.DriftRange, recipe.DriftSpeed, recipe.DriftMode);
        }

        if (recipe.AddLEDBlink)
        {
            LEDBlink blink = root.AddComponent<LEDBlink>();
            if (ctx.LedRenderers.Count > 0)
                blink.Configure(ctx.LedRenderers.ToArray(), recipe.LEDPattern);
        }

        if (recipe.AddGlitchFlicker)
        {
            root.AddComponent<GlitchFlicker>();
        }

        // Performance rule: NEVER set Batching Static on props.
        // NeonGrid and NeonShape draw edges from object-space position and scale;
        // static batching bakes meshes into world space and breaks them in Play mode/builds.
        // The SRP Batcher already keeps them cheap.

        return root;
    }

    // -------------------------------------------------------------------------
    // Phase 3 Shapes
    // -------------------------------------------------------------------------

    private static void BuildRAMStickTower(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        Vector3 bodySize = new Vector3(Mathf.Max(0.5f, r.Size.x), Mathf.Max(1f, r.Size.y), Mathf.Max(0.1f, r.Size.z));
        float toothHeight = Mathf.Max(0.2f, r.SecondarySize.y);

        CreateBox("PCB_Body", parent, new Vector3(0f, toothHeight + bodySize.y * 0.5f, 0f), bodySize, Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int teeth = Mathf.Max(2, r.PrimaryCount);
        float usableWidth = bodySize.x * 0.88f;
        float pitch = usableWidth / teeth;
        float toothWidth = Mathf.Min(Mathf.Max(0.08f, r.SecondarySize.x), pitch * 0.65f);
        float toothDepth = Mathf.Min(Mathf.Max(0.08f, r.SecondarySize.z), bodySize.z * 0.85f);
        float startX = -usableWidth * 0.5f + pitch * 0.5f;

        for (int i = 0; i < teeth; i++)
        {
            if (teeth >= 8 && i == teeth / 2) continue;
            float x = startX + i * pitch;
            CreateBox($"ContactTooth_{i:00}", parent, new Vector3(x, toothHeight * 0.5f, 0f), new Vector3(toothWidth, toothHeight, toothDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }

        int chipCount = Mathf.Max(0, r.SecondaryCount);
        if (chipCount > 0)
        {
            float marginY = bodySize.y * 0.12f;
            float spanY = bodySize.y - marginY * 2f;
            float stepY = chipCount > 1 ? spanY / (chipCount - 1) : 0f;
            float chipW = bodySize.x * 0.58f;
            float chipH = Mathf.Clamp(spanY / Mathf.Max(1, chipCount) * 0.62f, 0.4f, 1.8f);
            float chipD = Mathf.Max(0.15f, bodySize.z * 0.55f);
            float frontZ = -(bodySize.z * 0.5f + chipD * 0.5f);

            for (int i = 0; i < chipCount; i++)
            {
                float y = toothHeight + marginY + (chipCount > 1 ? i * stepY : spanY * 0.5f);
                CreateBox($"DRAM_Chip_{i:00}", parent, new Vector3(0f, y, frontZ), new Vector3(chipW, chipH, chipD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildCapacitorPillar(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float radius = Mathf.Max(0.4f, r.Radius);
        float height = Mathf.Max(1f, r.Size.y);
        int sides = Mathf.Clamp(r.Sides, 6, 16);

        float chordWidth = 2f * radius * Mathf.Sin(Mathf.PI / sides);
        float apothem = radius * Mathf.Cos(Mathf.PI / sides);
        float panelThickness = Mathf.Clamp(r.SecondarySize.z, 0.08f, radius * 0.25f);

        for (int i = 0; i < sides; i++)
        {
            float angle = (i + 0.5f) * (360f / sides);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * apothem, height * 0.5f, Mathf.Cos(rad) * apothem);
            CreateBox($"WallPanel_{i:00}", parent, pos, new Vector3(chordWidth, height, panelThickness), Quaternion.Euler(0f, angle, 0f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }

        float capThickness = Mathf.Max(0.12f, r.SecondarySize.y * 0.4f);
        CreateBox("TopCap_A", parent, new Vector3(0f, height + capThickness * 0.5f, 0f), new Vector3(radius * 1.45f, capThickness, radius * 1.45f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float crossHalf = radius * 0.78f;
        float topY = height + capThickness + 0.05f;
        float lineW = Mathf.Max(0.04f, r.LineWidth);

        CreateLine("VentCross_X", parent, new[] { new Vector3(-crossHalf, topY, 0f), new Vector3(crossHalf, topY, 0f) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        CreateLine("VentCross_Z", parent, new[] { new Vector3(0f, topY, -crossHalf), new Vector3(0f, topY, crossHalf) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);

        float stripeZ = -(apothem + panelThickness * 0.55f);
        CreateLine("PolarityStripe", parent, new[] { new Vector3(0f, height * 0.08f, stripeZ), new Vector3(0f, height * 0.92f, stripeZ) }, lineW * 1.6f, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
    }

    private static void BuildQFPChip(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float width = Mathf.Max(1f, r.Size.x);
        float height = Mathf.Max(1f, r.Size.y);
        float depth = Mathf.Max(0.2f, r.Size.z);

        CreateBox("ChipBody", parent, Vector3.zero, new Vector3(width, height, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float coreW = width * 0.42f;
        float coreH = height * 0.42f;
        float coreD = Mathf.Max(0.12f, depth * 0.35f);
        CreateBox("ChipCore", parent, new Vector3(0f, 0f, -(depth * 0.5f + coreD * 0.5f)), new Vector3(coreW, coreH, coreD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int pinsPerSide = Mathf.Max(2, r.PrimaryCount);
        float pinThick = Mathf.Max(0.06f, r.SecondarySize.x);
        float pinLen = Mathf.Max(0.25f, r.SecondarySize.y);
        float pinDepth = Mathf.Min(Mathf.Max(0.08f, r.SecondarySize.z), depth * 0.7f);

        float usableX = width * 0.78f;
        float usableY = height * 0.78f;
        float stepX = pinsPerSide > 1 ? usableX / (pinsPerSide - 1) : 0f;
        float stepY = pinsPerSide > 1 ? usableY / (pinsPerSide - 1) : 0f;

        for (int i = 0; i < pinsPerSide; i++)
        {
            float px = -usableX * 0.5f + i * stepX;
            float py = -usableY * 0.5f + i * stepY;

            CreateBox($"Pin_Top_{i:00}", parent, new Vector3(px, height * 0.5f + pinLen * 0.5f, 0f), new Vector3(pinThick, pinLen, pinDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            CreateBox($"Pin_Bot_{i:00}", parent, new Vector3(px, -(height * 0.5f + pinLen * 0.5f), 0f), new Vector3(pinThick, pinLen, pinDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            CreateBox($"Pin_Left_{i:00}", parent, new Vector3(-(width * 0.5f + pinLen * 0.5f), py, 0f), new Vector3(pinLen, pinThick, pinDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            CreateBox($"Pin_Right_{i:00}", parent, new Vector3(width * 0.5f + pinLen * 0.5f, py, 0f), new Vector3(pinLen, pinThick, pinDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildRibbonCableBundle(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int stripCount = Mathf.Clamp(r.PrimaryCount, 2, 12);
        int segments = Mathf.Clamp(r.LineSegments, 4, 32);
        float span = Mathf.Max(2f, r.Size.x);
        float spacing = Mathf.Max(0.08f, r.Spacing);
        float sag = r.Sag;
        float width = Mathf.Max(0.03f, r.LineWidth);

        float totalBandH = (stripCount - 1) * spacing;
        int pulseCount = r.AddTracePulseOverlay ? Mathf.Clamp(r.SecondaryCount, 1, stripCount) : 0;

        for (int s = 0; s < stripCount; s++)
        {
            float yOffset = -totalBandH * 0.5f + s * spacing;
            float stripSag = sag + (s - (stripCount - 1) * 0.5f) * 0.08f;

            Vector3[] points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float x = Mathf.Lerp(-span * 0.5f, span * 0.5f, t);
                float drop = 4f * t * (1f - t) * stripSag;
                points[i] = new Vector3(x, yOffset - drop, 0f);
            }

            CreateLine($"RibbonStrip_{s:00}", parent, points, width, ctx.LineMat, ctx.LineRenderers, ctx.Layer);

            if (ctx.PulseMat != null && pulseCount > 0 && s < pulseCount)
            {
                Vector3[] pulsePts = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++)
                    pulsePts[i] = new Vector3(points[i].x, points[i].y, -0.04f);
                CreateLine($"RibbonPulse_{s:00}", parent, pulsePts, width * 0.9f, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildHeatsinkWall(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int finCount = Mathf.Max(3, r.PrimaryCount);
        float finWidth = Mathf.Max(0.15f, r.SecondarySize.x);
        float finHeight = Mathf.Max(2f, r.Size.y);
        float finDepth = Mathf.Max(0.4f, r.Size.z);
        float spacing = Mathf.Max(0.15f, r.Spacing);

        float pitch = finWidth + spacing;
        float totalWidth = (finCount - 1) * pitch + finWidth;
        float baseHeight = Mathf.Max(0.6f, r.SecondarySize.y);

        CreateBox("Heatsink_Base", parent, new Vector3(0f, baseHeight * 0.5f, 0f), new Vector3(totalWidth + finWidth, baseHeight, finDepth * 1.15f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float startX = -totalWidth * 0.5f + finWidth * 0.5f;
        for (int i = 0; i < finCount; i++)
        {
            float x = startX + i * pitch;
            CreateBox($"Fin_{i:00}", parent, new Vector3(x, baseHeight + finHeight * 0.5f, 0f), new Vector3(finWidth, finHeight, finDepth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildChassisPost(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float width = Mathf.Clamp(r.Size.x, 0.4f, 2f);
        float height = Mathf.Max(4f, r.Size.y);
        float depth = Mathf.Clamp(r.Size.z, 0.4f, 2f);

        CreateBox("ChassisPost_Beam", parent, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    // -------------------------------------------------------------------------
    // Phase 4 — Original Shared Props
    // -------------------------------------------------------------------------

    private static void BuildChipMonolith(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2f, r.Size.x);
        float h = Mathf.Max(8f, r.Size.y);
        float d = Mathf.Max(0.6f, r.Size.z);

        CreateBox("Monolith_Slab", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int ticks = Mathf.Max(4, r.PrimaryCount);
        float tickW = Mathf.Max(0.2f, r.SecondarySize.x);
        float tickH = Mathf.Max(0.12f, r.SecondarySize.y);
        float tickD = Mathf.Max(0.15f, r.SecondarySize.z);
        float margin = h * 0.08f;
        float step = (h - margin * 2f) / Mathf.Max(1, ticks - 1);

        for (int i = 0; i < ticks; i++)
        {
            float y = margin + i * step;
            CreateBox($"PinTick_L_{i:00}", parent, new Vector3(-(w * 0.5f + tickW * 0.5f), y, 0f), new Vector3(tickW, tickH, tickD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            CreateBox($"PinTick_R_{i:00}", parent, new Vector3(w * 0.5f + tickW * 0.5f, y, 0f), new Vector3(tickW, tickH, tickD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildCPUFanGiant(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float radius = Mathf.Max(2f, r.Radius);
        int sides = Mathf.Clamp(r.Sides, 8, 24);
        int blades = Mathf.Clamp(r.PrimaryCount, 5, 11);
        float depth = Mathf.Max(0.4f, r.Size.z);

        // Outer shroud ring (polygonal box segments)
        CreateRingSegments("Shroud", parent, Vector3.zero, radius, depth, Mathf.Max(0.3f, r.SecondarySize.x), sides, Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Center hub
        float hubR = radius * 0.24f;
        CreateBox("FanHub", parent, Vector3.zero, new Vector3(hubR * 1.6f, hubR * 1.6f, depth * 1.15f), Quaternion.Euler(0f, 0f, 45f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Blades radiating from hub to shroud
        float bladeLen = radius - hubR - 0.25f;
        float bladeW = Mathf.Max(0.35f, r.SecondarySize.y);
        for (int i = 0; i < blades; i++)
        {
            float angle = i * (360f / blades);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Cos(rad) * (hubR + bladeLen * 0.5f), Mathf.Sin(rad) * (hubR + bladeLen * 0.5f), 0f);
            Quaternion rot = Quaternion.Euler(0f, 0f, angle) * Quaternion.Euler(22f, 0f, 0f);
            CreateBox($"Blade_{i:00}", parent, pos, new Vector3(bladeLen, bladeW, depth * 0.22f), rot, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildFloatingWireCube(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float size = Mathf.Max(0.8f, r.Size.x);
        int layers = Mathf.Clamp(r.SecondaryCount, 1, 3);
        float lineW = Mathf.Max(0.04f, r.LineWidth);

        for (int n = 0; n < layers; n++)
        {
            float scale = 1f - n * 0.34f;
            float s = size * scale;
            Quaternion tilt = Quaternion.Euler(18f + n * 15f, 28f + n * 20f, 10f - n * 12f);

            if (n == 0)
            {
                CreateBox("OuterWireCube", parent, Vector3.zero, new Vector3(s, s, s), tilt, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            }
            else
            {
                GameObject holder = new GameObject($"NestedCube_{n:00}");
                holder.layer = ctx.Layer;
                holder.transform.SetParent(parent, false);
                holder.transform.localRotation = tilt;
                CreateWireCubeLines($"NestedEdges_{n:00}", holder.transform, s, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildDataPyramid(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float baseSize = Mathf.Max(0.8f, r.Size.x);
        float height = Mathf.Max(1f, r.Size.y);
        float lineW = Mathf.Max(0.04f, r.LineWidth);
        CreateWirePyramid("DataPyramid", parent, Vector3.zero, baseSize, height, Quaternion.identity, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
    }

    private static void BuildDataGridFloorPlane(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(10f, r.Size.x);
        float d = Mathf.Max(10f, r.Size.z);
        CreateBox("FloorGridPlane", parent, Vector3.zero, new Vector3(w, 0.08f, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildServerRack(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(1.5f, r.Size.x);
        float h = Mathf.Max(3f, r.Size.y);
        float d = Mathf.Max(0.6f, r.Size.z);
        float post = Mathf.Max(0.12f, r.SecondarySize.x);

        // Outer frame posts + top/bottom caps
        CreateBox("Post_L", parent, new Vector3(-w * 0.5f + post * 0.5f, h * 0.5f, 0f), new Vector3(post, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Post_R", parent, new Vector3(w * 0.5f - post * 0.5f, h * 0.5f, 0f), new Vector3(post, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Cap_Top", parent, new Vector3(0f, h - post * 0.5f, 0f), new Vector3(w, post, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Cap_Bot", parent, new Vector3(0f, post * 0.5f, 0f), new Vector3(w, post, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Horizontal blade slots
        int slots = Mathf.Max(3, r.PrimaryCount);
        float innerH = h - post * 2.4f;
        float step = innerH / slots;
        float barH = Mathf.Clamp(r.SecondarySize.y, 0.12f, step * 0.6f);
        float innerW = w - post * 2.2f;

        for (int i = 0; i < slots; i++)
        {
            float y = post * 1.2f + (i + 0.5f) * step;
            CreateBox($"BladeSlot_{i:00}", parent, new Vector3(0f, y, 0f), new Vector3(innerW, barH, d * 0.78f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildResistor(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float len = Mathf.Max(2f, r.Size.x);
        float diam = Mathf.Max(0.5f, r.Size.y);
        float legLen = Mathf.Max(0.8f, r.SecondarySize.x);

        // Body cylinder (faceted box core + end caps)
        CreateBox("ResistorBody", parent, Vector3.zero, new Vector3(len, diam, diam), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("EndCap_L", parent, new Vector3(-len * 0.5f, 0f, 0f), new Vector3(diam * 0.35f, diam * 1.16f, diam * 1.16f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("EndCap_R", parent, new Vector3(len * 0.5f, 0f, 0f), new Vector3(diam * 0.35f, diam * 1.16f, diam * 1.16f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Band rings
        int bands = Mathf.Clamp(r.PrimaryCount, 3, 5);
        float bandSpan = len * 0.65f;
        float step = bandSpan / Mathf.Max(1, bands - 1);
        for (int i = 0; i < bands; i++)
        {
            float x = -bandSpan * 0.5f + i * step;
            CreateBox($"Band_{i:00}", parent, new Vector3(x, 0f, 0f), new Vector3(Mathf.Max(0.12f, r.SecondarySize.y), diam * 1.08f, diam * 1.08f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }

        // Wire legs
        float lineW = Mathf.Max(0.06f, r.LineWidth);
        CreateLine("WireLeg_L", parent, new[] { new Vector3(-len * 0.5f, 0f, 0f), new Vector3(-(len * 0.5f + legLen), 0f, 0f) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        CreateLine("WireLeg_R", parent, new[] { new Vector3(len * 0.5f, 0f, 0f), new Vector3(len * 0.5f + legLen, 0f, 0f) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
    }

    private static void BuildInductorRing(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float radius = Mathf.Max(1f, r.Radius);
        int sides = Mathf.Clamp(r.Sides, 8, 20);
        float thick = Mathf.Max(0.25f, r.SecondarySize.x);
        float depth = Mathf.Max(0.4f, r.Size.z);

        CreateRingSegments("ToroidCore", parent, Vector3.zero, radius, depth, thick, sides, Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Coil wrap lines around toroid
        int wraps = Mathf.Clamp(r.PrimaryCount, 6, 24);
        float lineW = Mathf.Max(0.04f, r.LineWidth);
        for (int i = 0; i < wraps; i++)
        {
            float angle = i * (360f / wraps) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 inner = dir * (radius - thick * 0.65f);
            Vector3 outer = dir * (radius + thick * 0.65f);
            CreateLine($"CoilWrap_{i:00}", parent, new[] {
                inner + new Vector3(0f, 0f, -depth * 0.55f),
                outer + new Vector3(0f, 0f, -depth * 0.55f),
                outer + new Vector3(0f, 0f, depth * 0.55f)
            }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        }
    }

    private static void BuildLEDRow(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int count = Mathf.Clamp(r.PrimaryCount, 4, 12);
        float spacing = Mathf.Max(0.25f, r.Spacing);
        float ledSize = Mathf.Max(0.18f, r.SecondarySize.x);
        float totalW = (count - 1) * spacing + ledSize * 2f;

        // Backing bar
        CreateBox("LEDBar_Mount", parent, new Vector3(0f, 0f, ledSize * 0.6f), new Vector3(totalW, ledSize * 1.4f, ledSize * 0.5f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float startX = -((count - 1) * spacing) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            MeshRenderer mr = CreateBox($"LED_{i:00}", parent, new Vector3(startX + i * spacing, 0f, 0f), new Vector3(ledSize, ledSize, ledSize * 0.6f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            if (mr != null) ctx.LedRenderers.Add(mr);
        }
    }

    private static void BuildCircuitTrace(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float spanX = Mathf.Max(3f, r.Size.x);
        float spanY = Mathf.Max(1.5f, r.Size.y);
        int branches = Mathf.Clamp(r.PrimaryCount, 2, 6);
        float lineW = Mathf.Max(0.05f, r.LineWidth);
        float padSize = Mathf.Max(0.22f, r.SecondarySize.x);

        GameObject holder = new GameObject(r.HorizontalLayout ? "TracePlane_Floor" : "TracePlane_Wall");
        holder.layer = ctx.Layer;
        holder.transform.SetParent(parent, false);
        if (r.HorizontalLayout)
            holder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        for (int b = 0; b < branches; b++)
        {
            float yOff = (b - (branches - 1) * 0.5f) * Mathf.Max(0.4f, r.Spacing);
            float jogX = spanX * (0.15f + (b % 3) * 0.15f);
            float jogY = (b % 2 == 0 ? 1f : -1f) * spanY * 0.35f;

            Vector3 p0 = new Vector3(-spanX * 0.5f, yOff, 0f);
            Vector3 p1 = new Vector3(-spanX * 0.5f + jogX, yOff, 0f);
            Vector3 p2 = new Vector3(-spanX * 0.5f + jogX + Mathf.Abs(jogY), yOff + jogY, 0f);
            Vector3 p3 = new Vector3(spanX * 0.5f, yOff + jogY, 0f);
            Vector3[] pts = { p0, p1, p2, p3 };

            CreateLine($"TraceLine_{b:00}", holder.transform, pts, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);

            if (r.AddTracePulseOverlay && ctx.PulseMat != null)
            {
                Vector3[] pPts = { p0 + Vector3.back * 0.03f, p1 + Vector3.back * 0.03f, p2 + Vector3.back * 0.03f, p3 + Vector3.back * 0.03f };
                CreateLine($"TracePulse_{b:00}", holder.transform, pPts, lineW * 1.1f, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
            }

            CreateBox($"SolderPad_Start_{b:00}", holder.transform, p0, new Vector3(padSize, padSize, padSize * 0.35f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            CreateBox($"SolderPad_End_{b:00}", holder.transform, p3, new Vector3(padSize, padSize, padSize * 0.35f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildTrussPillar(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(0.8f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        float d = Mathf.Max(0.8f, r.Size.z);
        float post = Mathf.Max(0.1f, r.SecondarySize.x);

        // 4 corner verticals
        float hx = w * 0.5f - post * 0.5f;
        float hz = d * 0.5f - post * 0.5f;
        CreateBox("Corner_FL", parent, new Vector3(-hx, h * 0.5f, -hz), new Vector3(post, h, post), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Corner_FR", parent, new Vector3(hx, h * 0.5f, -hz), new Vector3(post, h, post), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Corner_BL", parent, new Vector3(-hx, h * 0.5f, hz), new Vector3(post, h, post), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Corner_BR", parent, new Vector3(hx, h * 0.5f, hz), new Vector3(post, h, post), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Cross rungs + diagonal braces
        int bays = Mathf.Max(3, r.PrimaryCount);
        float bayH = h / bays;
        float lineW = Mathf.Max(0.05f, r.LineWidth);
        for (int i = 0; i < bays; i++)
        {
            float y0 = i * bayH;
            float y1 = (i + 1) * bayH;
            CreateBox($"Rung_{i:00}", parent, new Vector3(0f, y1, -hz), new Vector3(w, post * 0.8f, post * 0.8f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            Vector3 a = new Vector3(i % 2 == 0 ? -hx : hx, y0, -hz);
            Vector3 b = new Vector3(i % 2 == 0 ? hx : -hx, y1, -hz);
            CreateLine($"Brace_{i:00}", parent, new[] { a, b }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        }
    }

    private static void BuildSupportBeam(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float len = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(0.8f, r.Size.y);
        float d = Mathf.Max(0.6f, r.Size.z);
        float bar = Mathf.Max(0.1f, r.SecondarySize.x);

        CreateBox("Chord_Top", parent, new Vector3(0f, h * 0.5f - bar * 0.5f, 0f), new Vector3(len, bar, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Chord_Bot", parent, new Vector3(0f, -h * 0.5f + bar * 0.5f, 0f), new Vector3(len, bar, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int bays = Mathf.Max(4, r.PrimaryCount);
        float bayW = len / bays;
        float lineW = Mathf.Max(0.05f, r.LineWidth);
        for (int i = 0; i <= bays; i++)
        {
            float x = -len * 0.5f + i * bayW;
            CreateBox($"Strut_{i:00}", parent, new Vector3(x, 0f, 0f), new Vector3(bar * 0.8f, h, bar * 0.8f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            if (i < bays)
            {
                float xNext = x + bayW;
                Vector3 a = new Vector3(x, i % 2 == 0 ? -h * 0.45f : h * 0.45f, -d * 0.45f);
                Vector3 b = new Vector3(xNext, i % 2 == 0 ? h * 0.45f : -h * 0.45f, -d * 0.45f);
                CreateLine($"GirderBrace_{i:00}", parent, new[] { a, b }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildCornerBracket(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float armX = Mathf.Max(2f, r.Size.x);
        float armY = Mathf.Max(2f, r.Size.y);
        float thick = Mathf.Max(0.4f, r.SecondarySize.x);
        float depth = Mathf.Max(0.4f, r.Size.z);

        CreateBox("Bracket_Horiz", parent, new Vector3(armX * 0.5f, thick * 0.5f, 0f), new Vector3(armX, thick, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Bracket_Vert", parent, new Vector3(thick * 0.5f, armY * 0.5f, 0f), new Vector3(thick, armY, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        // Inner gusset
        CreateBox("Bracket_Gusset", parent, new Vector3(thick * 1.4f, thick * 1.4f, 0f), new Vector3(thick * 1.6f, thick * 0.5f, depth * 0.8f), Quaternion.Euler(0f, 0f, -45f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildCabinetFrame(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        float thick = Mathf.Max(0.5f, r.SecondarySize.x);
        float depth = Mathf.Max(0.5f, r.Size.z);

        CreateBox("Frame_Top", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, thick, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Frame_Left", parent, new Vector3(-w * 0.5f + thick * 0.5f, 0f, 0f), new Vector3(thick, h, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Frame_Right", parent, new Vector3(w * 0.5f - thick * 0.5f, 0f, 0f), new Vector3(thick, h, depth), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildCableSwoop(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int segments = Mathf.Clamp(r.LineSegments, 8, 32);
        float span = Mathf.Max(4f, r.Size.x);
        float sag = Mathf.Max(0.5f, r.Sag);
        float width = Mathf.Max(0.12f, r.LineWidth);

        Vector3[] pts = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float x = Mathf.Lerp(-span * 0.5f, span * 0.5f, t);
            float y = -4f * t * (1f - t) * sag;
            pts[i] = new Vector3(x, y, 0f);
        }
        CreateLine("FG_Cable", parent, pts, width, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
    }

    private static void BuildCapacitorEdge(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float radius = Mathf.Max(1.5f, r.Radius);
        float height = Mathf.Max(6f, r.Size.y);
        int sides = Mathf.Clamp(r.Sides, 8, 16);
        float chordW = 2f * radius * Mathf.Sin(Mathf.PI / sides);
        float apothem = radius * Mathf.Cos(Mathf.PI / sides);

        for (int i = 0; i < sides; i++)
        {
            float angle = (i + 0.5f) * (360f / sides);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * apothem, height * 0.5f, Mathf.Cos(rad) * apothem);
            CreateBox($"EdgeWall_{i:00}", parent, pos, new Vector3(chordW, height, 0.35f), Quaternion.Euler(0f, angle, 0f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildHeatsinkCorner(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int fins = Mathf.Clamp(r.PrimaryCount, 3, 10);
        float finW = Mathf.Max(0.3f, r.SecondarySize.x);
        float finH = Mathf.Max(3f, r.Size.y);
        float finD = Mathf.Max(0.8f, r.Size.z);
        float spacing = Mathf.Max(0.25f, r.Spacing);

        for (int i = 0; i < fins; i++)
        {
            float h = finH * (1f - i * 0.1f);
            CreateBox($"CornerFin_{i:00}", parent, new Vector3(i * (finW + spacing), h * 0.5f, 0f), new Vector3(finW, h, finD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildPinHeader(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int pins = Mathf.Clamp(r.PrimaryCount, 4, 16);
        float pinW = Mathf.Max(0.18f, r.SecondarySize.x);
        float pinH = Mathf.Max(0.8f, r.SecondarySize.y);
        float spacing = Mathf.Max(0.4f, r.Spacing);
        float stripW = (pins - 1) * spacing + pinW * 3f;

        CreateBox("HeaderStrip", parent, new Vector3(0f, pinW * 0.7f, 0f), new Vector3(stripW, pinW * 1.4f, Mathf.Max(0.4f, r.Size.z)), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float startX = -((pins - 1) * spacing) * 0.5f;
        for (int i = 0; i < pins; i++)
        {
            CreateBox($"HeaderPin_{i:00}", parent, new Vector3(startX + i * spacing, pinW * 1.4f + pinH * 0.5f, 0f), new Vector3(pinW, pinH, pinW), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    // -------------------------------------------------------------------------
    // Shared Primitive Helpers (Zero Colliders, Shadow Off)
    // -------------------------------------------------------------------------

    private static MeshRenderer CreateBox(
        string childName,
        Transform parent,
        Vector3 localPos,
        Vector3 localScale,
        Quaternion localRot,
        Material mat,
        List<Renderer> bucket,
        int layer)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = childName;
        go.layer = layer;
        StripCollider(go);

        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = localRot;
        t.localScale = localScale;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (bucket != null) bucket.Add(mr);
        }
        return mr;
    }

    private static MeshRenderer CreateQuad(
        string childName,
        Transform parent,
        Vector3 localPos,
        Vector3 localScale,
        Quaternion localRot,
        Material mat,
        List<Renderer> bucket,
        int layer)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = childName;
        go.layer = layer;
        StripCollider(go);

        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = localRot;
        t.localScale = localScale;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (bucket != null) bucket.Add(mr);
        }
        return mr;
    }

    private static LineRenderer CreateLine(
        string childName,
        Transform parent,
        Vector3[] localPoints,
        float width,
        Material mat,
        List<Renderer> bucket,
        int layer,
        bool loop = false)
    {
        GameObject go = new GameObject(childName);
        go.layer = layer;
        go.transform.SetParent(parent, false);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = loop;
        lr.positionCount = localPoints.Length;
        lr.SetPositions(localPoints);
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCornerVertices = 2;
        lr.numCapVertices = 2;
        lr.textureMode = LineTextureMode.Tile;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = mat;

        if (bucket != null) bucket.Add(lr);
        return lr;
    }

    private static void CreateWirePyramid(
        string prefix,
        Transform parent,
        Vector3 localPos,
        float baseSize,
        float height,
        Quaternion localRot,
        float lineWidth,
        Material lineMat,
        List<Renderer> lineBucket,
        int layer)
    {
        GameObject holder = new GameObject(prefix);
        holder.layer = layer;
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPos;
        holder.transform.localRotation = localRot;

        float h = baseSize * 0.5f;
        Vector3 b0 = new Vector3(-h, 0f, -h);
        Vector3 b1 = new Vector3(h, 0f, -h);
        Vector3 b2 = new Vector3(h, 0f, h);
        Vector3 b3 = new Vector3(-h, 0f, h);
        Vector3 apex = new Vector3(0f, height, 0f);

        CreateLine($"{prefix}_Base", holder.transform, new[] { b0, b1, b2, b3 }, lineWidth, lineMat, lineBucket, layer, true);
        CreateLine($"{prefix}_Side0", holder.transform, new[] { b0, apex, b2 }, lineWidth, lineMat, lineBucket, layer);
        CreateLine($"{prefix}_Side1", holder.transform, new[] { b1, apex, b3 }, lineWidth, lineMat, lineBucket, layer);
    }

    private static void CreateWireCubeLines(
        string prefix,
        Transform parent,
        float size,
        float lineWidth,
        Material lineMat,
        List<Renderer> lineBucket,
        int layer)
    {
        float h = size * 0.5f;
        Vector3[] bot = { new(-h, -h, -h), new(h, -h, -h), new(h, -h, h), new(-h, -h, h) };
        Vector3[] top = { new(-h, h, -h), new(h, h, -h), new(h, h, h), new(-h, h, h) };

        CreateLine($"{prefix}_Bot", parent, bot, lineWidth, lineMat, lineBucket, layer, true);
        CreateLine($"{prefix}_Top", parent, top, lineWidth, lineMat, lineBucket, layer, true);
        for (int i = 0; i < 4; i++)
            CreateLine($"{prefix}_Edge{i}", parent, new[] { bot[i], top[i] }, lineWidth, lineMat, lineBucket, layer);
    }

    private static void CreateRingSegments(
        string prefix,
        Transform parent,
        Vector3 center,
        float radius,
        float depth,
        float radialThickness,
        int sides,
        Quaternion ringRot,
        Material mat,
        List<Renderer> bucket,
        int layer)
    {
        GameObject holder = new GameObject(prefix);
        holder.layer = layer;
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = center;
        holder.transform.localRotation = ringRot;

        float chord = 2f * radius * Mathf.Sin(Mathf.PI / sides);
        float apothem = radius * Mathf.Cos(Mathf.PI / sides);

        for (int i = 0; i < sides; i++)
        {
            float angle = (i + 0.5f) * (360f / sides);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Cos(rad) * apothem, Mathf.Sin(rad) * apothem, 0f);
            CreateBox($"{prefix}_Seg_{i:00}", holder.transform, pos, new Vector3(radialThickness, chord * 1.05f, depth), Quaternion.Euler(0f, 0f, angle), mat, bucket, layer);
        }
    }

    private static void StripCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying)
                Object.Destroy(col);
            else
                Object.DestroyImmediate(col);
        }
    }
}
