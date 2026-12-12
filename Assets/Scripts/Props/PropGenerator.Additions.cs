using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Extended procedural prop builders for Phase 4 user additions and Phase 5 world signature props.
public static partial class PropGenerator
{
    private static void BuildExtendedShape(Transform parent, BuildContext ctx)
    {
        switch (ctx.Recipe.ShapeType)
        {
            // Phase 4 — User Additions
            case PropShapeType.PyramidCluster: BuildPyramidCluster(parent, ctx); break;
            case PropShapeType.PyramidStack: BuildPyramidStack(parent, ctx); break;
            case PropShapeType.ServerTowerLED: BuildServerTowerLED(parent, ctx); break;
            case PropShapeType.ServerTowerCluster: BuildServerTowerCluster(parent, ctx); break;
            case PropShapeType.CircuitBoardPanel: BuildCircuitBoardPanel(parent, ctx); break;
            case PropShapeType.NodeFlare: BuildNodeFlare(parent, ctx); break;
            case PropShapeType.ChipPedestal: BuildChipPedestal(parent, ctx); break;
            case PropShapeType.PCBFloorTiles: BuildPCBFloorTiles(parent, ctx); break;
            case PropShapeType.ConduitBundle: BuildConduitBundle(parent, ctx); break;
            case PropShapeType.ElementVein: BuildElementVein(parent, ctx); break;
            case PropShapeType.HorizonGlow: BuildHorizonGlow(parent, ctx); break;
            case PropShapeType.GlowPool: BuildGlowPool(parent, ctx); break;

            // Phase 5 — World Signature Props
            case PropShapeType.DeadRackUnlit: BuildDeadRackUnlit(parent, ctx); break;
            case PropShapeType.BrokenBusLine: BuildBrokenBusLine(parent, ctx); break;
            case PropShapeType.LooseCableSpark: BuildLooseCableSpark(parent, ctx); break;
            case PropShapeType.DistantGuideFrame: BuildDistantGuideFrame(parent, ctx); break;
            case PropShapeType.ThermalPipeVertical: BuildThermalPipeVertical(parent, ctx); break;
            case PropShapeType.HeatRiseCurtain: BuildHeatRiseCurtain(parent, ctx); break;
            case PropShapeType.WarningBarFrame: BuildWarningBarFrame(parent, ctx); break;
            case PropShapeType.DrivePlatterRing: BuildDrivePlatterRing(parent, ctx); break;
            case PropShapeType.HeavyMonolithStack: BuildHeavyMonolithStack(parent, ctx); break;
            case PropShapeType.SecurityGateFrame: BuildSecurityGateFrame(parent, ctx); break;
            case PropShapeType.PillarCracked: BuildPillarCracked(parent, ctx); break;
            case PropShapeType.VentGrateSlats: BuildVentGrateSlats(parent, ctx); break;
            case PropShapeType.AirflowStream: BuildAirflowStream(parent, ctx); break;
            case PropShapeType.FloatingRackOpen: BuildFloatingRackOpen(parent, ctx); break;
            case PropShapeType.CoolantPipeBend: BuildCoolantPipeBend(parent, ctx); break;
            case PropShapeType.CoolantTankColumn: BuildCoolantTankColumn(parent, ctx); break;
            case PropShapeType.FrostCrystalSlab: BuildFrostCrystalSlab(parent, ctx); break;
            case PropShapeType.CascadeStrip: BuildCascadeStrip(parent, ctx); break;
            case PropShapeType.CoreBusRadiator: BuildCoreBusRadiator(parent, ctx); break;
            case PropShapeType.GlitchFrameWire: BuildGlitchFrameWire(parent, ctx); break;
            case PropShapeType.InvertedTower: BuildInvertedTower(parent, ctx); break;
        }
    }

    // =========================================================================
    // Phase 4 — User Additions
    // =========================================================================

    private static void BuildPyramidCluster(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int count = Mathf.Clamp(r.PrimaryCount, 3, 5);
        float baseW = Mathf.Max(1.2f, r.Size.x);
        float baseH = Mathf.Max(1.6f, r.Size.y);
        float spread = Mathf.Max(1.8f, r.Spacing);
        float lineW = Mathf.Max(0.05f, r.LineWidth);

        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (i / (float)(count - 1)) - 0.5f : 0f;
            bool inverted = (i % 2 == 1);
            float scale = 1f - Mathf.Abs(t) * 0.45f;
            float w = baseW * scale;
            float h = baseH * scale;
            Vector3 pos = new Vector3(t * spread * count * 0.65f, inverted ? h * 1.15f : 0f, (i % 3 - 1) * 1.1f);
            Quaternion rot = inverted ? Quaternion.Euler(180f, i * 25f, 0f) : Quaternion.Euler(0f, i * 22f, 0f);
            CreateWirePyramid($"ClusterPyr_{i:00}", parent, pos, w, h, rot, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        }
    }

    private static void BuildPyramidStack(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int tiers = Mathf.Clamp(r.PrimaryCount, 2, 5);
        float baseW = Mathf.Max(2f, r.Size.x);
        float tierH = Mathf.Max(1.2f, r.Size.y);
        float lineW = Mathf.Max(0.05f, r.LineWidth);

        float y = 0f;
        for (int i = 0; i < tiers; i++)
        {
            float scale = 1f - i * 0.22f;
            float w = baseW * scale;
            float h = tierH * (0.9f - i * 0.1f);
            CreateWirePyramid($"StackTier_{i:00}", parent, new Vector3(0f, y, 0f), w, h, Quaternion.Euler(0f, i * 15f, 0f), lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
            y += h * 0.82f;
        }
    }

    private static void BuildServerTowerLED(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2f, r.Size.x);
        float h = Mathf.Max(8f, r.Size.y);
        float d = Mathf.Max(1.2f, r.Size.z);

        CreateBox("TowerBody", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int rows = Mathf.Clamp(r.PrimaryCount, 4, 14);
        int cols = Mathf.Clamp(r.SecondaryCount, 2, 4);
        float ledSize = Mathf.Max(0.18f, r.SecondarySize.x);
        float marginY = h * 0.1f;
        float stepY = (h - marginY * 2f) / Mathf.Max(1, rows - 1);
        float colSpan = w * 0.55f;
        float stepX = cols > 1 ? colSpan / (cols - 1) : 0f;
        float frontZ = -(d * 0.5f + ledSize * 0.35f);

        for (int row = 0; row < rows; row++)
        {
            float y = marginY + row * stepY;
            for (int col = 0; col < cols; col++)
            {
                float x = cols > 1 ? -colSpan * 0.5f + col * stepX : 0f;
                MeshRenderer mr = CreateBox($"TowerLED_{row:00}_{col:00}", parent, new Vector3(x, y, frontZ), new Vector3(ledSize, ledSize * 0.6f, ledSize * 0.4f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
                if (mr != null) ctx.LedRenderers.Add(mr);
            }
        }
    }

    private static void BuildServerTowerCluster(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float baseW = Mathf.Max(1.8f, r.Size.x);
        float baseH = Mathf.Max(8f, r.Size.y);
        float baseD = Mathf.Max(1.2f, r.Size.z);
        float spacing = Mathf.Max(0.6f, r.Spacing);

        float[] heightMults = { 0.72f, 1.0f, 0.58f };
        float[] widthMults = { 0.85f, 1.0f, 0.78f };
        float[] zOffsets = { 0.8f, 0f, 1.2f };

        for (int i = 0; i < 3; i++)
        {
            float tw = baseW * widthMults[i];
            float th = baseH * heightMults[i];
            float x = (i - 1) * (baseW + spacing);
            CreateBox($"ClusterTower_{i:00}", parent, new Vector3(x, th * 0.5f, zOffsets[i]), new Vector3(tw, th, baseD), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

            // Top antenna/cap detail
            CreateBox($"TowerCap_{i:00}", parent, new Vector3(x, th + 0.35f, zOffsets[i]), new Vector3(tw * 0.6f, 0.5f, baseD * 0.6f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildCircuitBoardPanel(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(5f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        float d = Mathf.Max(0.25f, r.Size.z);

        // Main vertical PCB panel
        CreateBox("PCB_Wall", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float frontZ = -(d * 0.5f + 0.08f);
        int traces = Mathf.Clamp(r.PrimaryCount, 3, 8);
        float lineW = Mathf.Max(0.05f, r.LineWidth);

        for (int i = 0; i < traces; i++)
        {
            float y = h * (0.14f + (i / (float)Mathf.Max(1, traces - 1)) * 0.72f);
            float midX = (i % 2 == 0 ? -0.15f : 0.15f) * w;
            float jog = (i % 2 == 0 ? 0.5f : -0.5f);
            Vector3[] pts =
            {
                new Vector3(-w * 0.44f, y, frontZ),
                new Vector3(midX, y, frontZ),
                new Vector3(midX + Mathf.Abs(jog), y + jog, frontZ),
                new Vector3(w * 0.44f, y + jog, frontZ)
            };
            CreateLine($"BoardTrace_{i:00}", parent, pts, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);

            if (ctx.PulseMat != null && i % 2 == 0)
            {
                Vector3[] pPts = { pts[0] + Vector3.back * 0.03f, pts[1] + Vector3.back * 0.03f, pts[2] + Vector3.back * 0.03f, pts[3] + Vector3.back * 0.03f };
                CreateLine($"BoardPulse_{i:00}", parent, pPts, lineW * 1.15f, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
            }
        }

        // Chip pads + node lights
        int chips = Mathf.Clamp(r.SecondaryCount, 2, 6);
        float padW = Mathf.Max(0.6f, r.SecondarySize.x);
        float padH = Mathf.Max(0.6f, r.SecondarySize.y);
        for (int c = 0; c < chips; c++)
        {
            float cx = Mathf.Lerp(-w * 0.32f, w * 0.32f, chips > 1 ? c / (float)(chips - 1) : 0.5f);
            float cy = h * (c % 2 == 0 ? 0.32f : 0.68f);
            CreateBox($"ChipPad_{c:00}", parent, new Vector3(cx, cy, frontZ - 0.12f), new Vector3(padW, padH, 0.22f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

            if (ctx.FlareMat != null)
            {
                CreateQuad($"NodeLight_{c:00}", parent, new Vector3(cx + padW * 0.6f, cy + padH * 0.45f, frontZ - 0.26f), Vector3.one * 0.7f, Quaternion.identity, ctx.FlareMat, ctx.FlareRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildNodeFlare(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float size = Mathf.Max(0.4f, r.Size.x);
        CreateQuad("NodeFlare_Quad", parent, Vector3.zero, new Vector3(size, size, 1f), Quaternion.identity, ctx.FlareMat, ctx.FlareRenderers, ctx.Layer);
    }

    private static void BuildChipPedestal(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float cubeSize = Mathf.Max(1.0f, r.Size.x);
        float ringR = Mathf.Max(cubeSize * 0.9f, r.Radius);
        int sides = Mathf.Clamp(r.Sides, 8, 16);

        // Glowing ring disc base (lies flat in XZ plane)
        CreateRingSegments("PedestalRing", parent, new Vector3(0f, 0f, 0f), ringR, 0.18f, Mathf.Max(0.22f, r.SecondarySize.x), sides, Quaternion.Euler(90f, 0f, 0f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Floating chip cube above the ring
        float floatY = cubeSize * 0.95f + 0.5f;
        CreateBox("FloatingChipCube", parent, new Vector3(0f, floatY, 0f), new Vector3(cubeSize, cubeSize, cubeSize), Quaternion.Euler(15f, 35f, 10f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Circuit traces on front face of pedestal
        float lineW = Mathf.Max(0.04f, r.LineWidth);
        if (ctx.PulseMat != null)
        {
            CreateLine("PedestalPulse", parent, new[]
            {
                new Vector3(-ringR, 0.15f, 0f),
                new Vector3(0f, floatY - cubeSize * 0.55f, 0f),
                new Vector3(ringR, 0.15f, 0f)
            }, lineW, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
        }
    }

    private static void BuildPCBFloorTiles(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float areaX = Mathf.Max(6f, r.Size.x);
        float areaZ = Mathf.Max(6f, r.Size.z);
        int cols = Mathf.Clamp(r.PrimaryCount, 3, 8);
        int rows = Mathf.Clamp(r.SecondaryCount, 2, 6);

        // Base PCB tile plate
        CreateBox("PCB_BasePlate", parent, Vector3.zero, new Vector3(areaX, 0.12f, areaZ), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float cellX = areaX / cols;
        float cellZ = areaZ / rows;
        for (int ix = 0; ix < cols; ix++)
        {
            for (int iz = 0; iz < rows; iz++)
            {
                // Deterministic pseudo-random height & footprint
                int hash = (ix * 7 + iz * 13) % 5;
                if (hash == 0) continue; // leave open routing aisles
                float bw = cellX * (0.45f + (hash % 3) * 0.14f);
                float bd = cellZ * (0.45f + ((hash + 1) % 3) * 0.14f);
                float bh = Mathf.Max(0.25f, r.Size.y * (0.35f + hash * 0.18f));
                float x = -areaX * 0.5f + (ix + 0.5f) * cellX;
                float z = -areaZ * 0.5f + (iz + 0.5f) * cellZ;
                CreateBox($"PCB_Comp_{ix}_{iz}", parent, new Vector3(x, bh * 0.5f + 0.06f, z), new Vector3(bw, bh, bd), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            }
        }
    }

    private static void BuildConduitBundle(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int pipes = Mathf.Clamp(r.PrimaryCount, 2, 5);
        float len = Mathf.Max(4f, r.Size.x);
        float pipeDiam = Mathf.Max(0.32f, r.SecondarySize.x);
        float spacing = Mathf.Max(pipeDiam * 1.45f, r.Spacing);
        float lineW = Mathf.Max(0.08f, r.LineWidth);

        float totalH = (pipes - 1) * spacing;
        for (int i = 0; i < pipes; i++)
        {
            float y = -totalH * 0.5f + i * spacing;
            CreateBox($"ConduitPipe_{i:00}", parent, new Vector3(0f, y, 0f), new Vector3(len, pipeDiam, pipeDiam), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

            if (ctx.PulseMat != null)
            {
                CreateLine($"ConduitPulse_{i:00}", parent, new[]
                {
                    new Vector3(-len * 0.48f, y, -(pipeDiam * 0.52f)),
                    new Vector3(len * 0.48f, y, -(pipeDiam * 0.52f))
                }, lineW, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
            }
        }

        // Mounting clamps
        int clamps = Mathf.Clamp(r.SecondaryCount, 2, 5);
        for (int c = 0; c < clamps; c++)
        {
            float cx = Mathf.Lerp(-len * 0.4f, len * 0.4f, clamps > 1 ? c / (float)(clamps - 1) : 0.5f);
            CreateBox($"ConduitClamp_{c:00}", parent, new Vector3(cx, 0f, 0f), new Vector3(pipeDiam * 0.55f, totalH + pipeDiam * 1.4f, pipeDiam * 1.3f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildElementVein(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int segs = Mathf.Clamp(r.PrimaryCount, 4, 12);
        float spanX = Mathf.Max(3f, r.Size.x);
        float spanY = Mathf.Max(2f, r.Size.y);
        float lineW = Mathf.Max(0.07f, r.LineWidth);

        Vector3[] pts = new Vector3[segs + 1];
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            float x = Mathf.Lerp(-spanX * 0.5f, spanX * 0.5f, t);
            float zig = ((i % 2 == 0 ? 1f : -1f) * (0.25f + (i % 3) * 0.18f)) * (i == 0 || i == segs ? 0f : 1f);
            float y = Mathf.Lerp(-spanY * 0.4f, spanY * 0.4f, t) + zig * spanY * 0.45f;
            pts[i] = new Vector3(x, y, 0f);
        }

        CreateLine("ElementVein_Base", parent, pts, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        if (ctx.PulseMat != null)
        {
            Vector3[] pPts = new Vector3[pts.Length];
            for (int i = 0; i < pts.Length; i++) pPts[i] = pts[i] + Vector3.back * 0.04f;
            CreateLine("ElementVein_Pulse", parent, pPts, lineW * 1.1f, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
        }
    }

    private static void BuildHorizonGlow(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(16f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        CreateQuad("HorizonGlow_Band", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 1f), Quaternion.identity, ctx.HorizonMat, ctx.HorizonRenderers, ctx.Layer);
    }

    private static void BuildGlowPool(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2f, r.Size.x);
        float d = Mathf.Max(2f, r.Size.z);
        // Lies flat on the floor (facing +Y)
        CreateQuad("FX_GlowPool_Quad", parent, new Vector3(0f, 0.03f, 0f), new Vector3(w, d, 1f), Quaternion.Euler(90f, 0f, 0f), ctx.GlowPoolMat, ctx.GlowPoolRenderers, ctx.Layer);
    }

    // =========================================================================
    // Phase 5 — World Signature Props
    // =========================================================================

    private static void BuildDeadRackUnlit(Transform parent, BuildContext ctx)
    {
        BuildServerRack(parent, ctx);
        // Slightly tilted dead blade sticking out
        CreateBox("DeadBlade_Loose", parent, new Vector3(0.25f, ctx.Recipe.Size.y * 0.45f, -0.35f), new Vector3(ctx.Recipe.Size.x * 0.7f, 0.25f, ctx.Recipe.Size.z * 0.9f), Quaternion.Euler(0f, 0f, -6f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildBrokenBusLine(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float span = Mathf.Max(4f, r.Size.x);
        int lines = Mathf.Clamp(r.PrimaryCount, 2, 5);
        float spacing = Mathf.Max(0.35f, r.Spacing);
        float lineW = Mathf.Max(0.05f, r.LineWidth);

        for (int i = 0; i < lines; i++)
        {
            float y = (i - (lines - 1) * 0.5f) * spacing;
            float breakX = -span * 0.1f + (i % 3) * 0.55f;
            CreateLine($"BrokenBus_L_{i:00}", parent, new[] { new Vector3(-span * 0.5f, y, 0f), new Vector3(breakX, y, 0f) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
            CreateLine($"BrokenBus_R_{i:00}", parent, new[] { new Vector3(breakX + 1.4f, y, 0f), new Vector3(span * 0.5f, y, 0f) }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
        }
    }

    private static void BuildLooseCableSpark(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float drop = Mathf.Max(2.5f, r.Size.y);
        float lineW = Mathf.Max(0.08f, r.LineWidth);
        Vector3 tip = new Vector3(0.6f, -drop, 0f);

        CreateLine("LooseCable", parent, new[]
        {
            Vector3.zero,
            new Vector3(0.15f, -drop * 0.35f, 0f),
            new Vector3(-0.1f, -drop * 0.7f, 0f),
            tip
        }, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);

        if (r.SparkPrefab != null)
        {
            GameObject spark = Object.Instantiate(r.SparkPrefab, parent);
            spark.name = "FX_SparkArc";
            spark.transform.localPosition = tip;
            spark.layer = ctx.Layer;
        }
    }

    private static void BuildDistantGuideFrame(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(5f, r.Size.y);
        float thick = Mathf.Max(0.28f, r.SecondarySize.x);
        float d = Mathf.Max(0.35f, r.Size.z);

        CreateBox("Guide_Top", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, thick, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Guide_Bot", parent, new Vector3(0f, -h * 0.5f, 0f), new Vector3(w, thick, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Guide_L", parent, new Vector3(-w * 0.5f, 0f, 0f), new Vector3(thick, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Guide_R", parent, new Vector3(w * 0.5f, 0f, 0f), new Vector3(thick, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildThermalPipeVertical(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float h = Mathf.Max(8f, r.Size.y);
        float diam = Mathf.Max(0.7f, r.Size.x);
        CreateBox("ThermalPipe_Core", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(diam, h, diam), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int collars = Mathf.Clamp(r.PrimaryCount, 3, 8);
        for (int i = 0; i < collars; i++)
        {
            float y = (i + 0.5f) * (h / collars);
            CreateBox($"PipeCollar_{i:00}", parent, new Vector3(0f, y, 0f), new Vector3(diam * 1.32f, 0.32f, diam * 1.32f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }

        if (ctx.PulseMat != null)
        {
            CreateLine("ThermalPulse", parent, new[] { new Vector3(0f, 0.2f, -diam * 0.54f), new Vector3(0f, h - 0.2f, -diam * 0.54f) }, Mathf.Max(0.12f, r.LineWidth), ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
        }
    }

    private static void BuildHeatRiseCurtain(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(8f, r.Size.y);
        CreateQuad("HeatRise_Quad", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 1f), Quaternion.identity, ctx.SurfaceMat, null, ctx.Layer);
    }

    private static void BuildWarningBarFrame(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(5f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        float bar = Mathf.Max(0.32f, r.SecondarySize.x);

        // Outer frame
        CreateBox("Warn_Top", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, bar, bar), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Warn_Bot", parent, new Vector3(0f, -h * 0.5f, 0f), new Vector3(w, bar, bar), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Warn_L", parent, new Vector3(-w * 0.5f, 0f, 0f), new Vector3(bar, h, bar), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Warn_R", parent, new Vector3(w * 0.5f, 0f, 0f), new Vector3(bar, h, bar), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Alternating orange/white chevron stripes along top bar
        int stripes = Mathf.Clamp(r.PrimaryCount, 4, 10);
        Material accent = r.AccentSurfaceMaterial != null ? r.AccentSurfaceMaterial : ctx.SurfaceMat;
        float step = (w * 0.84f) / stripes;
        for (int i = 0; i < stripes; i++)
        {
            float x = -w * 0.42f + (i + 0.5f) * step;
            Material m = (i % 2 == 0) ? ctx.SurfaceMat : accent;
            CreateBox($"Stripe_{i:00}", parent, new Vector3(x, h * 0.5f, -bar * 0.52f), new Vector3(step * 0.55f, bar * 0.85f, 0.08f), Quaternion.Euler(0f, 0f, 25f), m, i % 2 == 0 ? ctx.SurfaceRenderers : null, ctx.Layer);
        }
    }

    private static void BuildDrivePlatterRing(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int stacks = Mathf.Clamp(r.PrimaryCount, 2, 5);
        float radius = Mathf.Max(2.5f, r.Radius);
        float spacing = Mathf.Max(0.8f, r.Spacing);
        int sides = 8; // Octagon per readability rule (never small hexagons)

        for (int i = 0; i < stacks; i++)
        {
            float y = i * spacing;
            CreateRingSegments($"Platter_{i:00}", parent, new Vector3(0f, y, 0f), radius, 0.25f, 0.45f, sides, Quaternion.Euler(90f, i * 11f, 0f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
        // Center spindle
        CreateBox("Spindle", parent, new Vector3(0f, (stacks - 1) * spacing * 0.5f, 0f), new Vector3(0.6f, stacks * spacing + 0.6f, 0.6f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildHeavyMonolithStack(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int blocks = Mathf.Clamp(r.PrimaryCount, 3, 6);
        float baseW = Mathf.Max(3f, r.Size.x);
        float blockH = Mathf.Max(2.2f, r.Size.y / blocks);
        float baseD = Mathf.Max(1.8f, r.Size.z);

        float y = 0f;
        for (int i = 0; i < blocks; i++)
        {
            float scale = 1f - i * 0.1f;
            float xOff = (i % 2 == 0 ? -0.25f : 0.25f);
            CreateBox($"MonolithBlock_{i:00}", parent, new Vector3(xOff, y + blockH * 0.5f, 0f), new Vector3(baseW * scale, blockH * 0.92f, baseD * scale), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
            y += blockH;
        }
    }

    private static void BuildSecurityGateFrame(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(6f, r.Size.x);
        float h = Mathf.Max(8f, r.Size.y);
        float postW = Mathf.Max(0.9f, r.SecondarySize.x);
        float d = Mathf.Max(1.2f, r.Size.z);

        CreateBox("GatePost_L", parent, new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(postW, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("GatePost_R", parent, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(postW, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("GateLintel", parent, new Vector3(0f, h - postW * 0.5f, 0f), new Vector3(w + postW, postW * 1.25f, d * 1.15f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildPillarCracked(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2.2f, r.Size.x);
        float h = Mathf.Max(10f, r.Size.y);
        float d = Mathf.Max(1.4f, r.Size.z);

        CreateBox("PillarBody", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        if (r.AccentSurfaceMaterial != null)
        {
            CreateQuad("CrackOverlay_Quad", parent, new Vector3(0f, h * 0.55f, -(d * 0.5f + 0.04f)), new Vector3(w * 0.9f, h * 0.45f, 1f), Quaternion.identity, r.AccentSurfaceMaterial, null, ctx.Layer);
        }
    }

    private static void BuildVentGrateSlats(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        int slats = Mathf.Clamp(r.PrimaryCount, 5, 14);
        float frame = 0.25f;

        CreateBox("Vent_L", parent, new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(frame, h, 0.5f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Vent_R", parent, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(frame, h, 0.5f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        float step = (h - frame * 2f) / slats;
        for (int i = 0; i < slats; i++)
        {
            float y = frame + (i + 0.5f) * step;
            CreateBox($"Louver_{i:00}", parent, new Vector3(0f, y, 0f), new Vector3(w - frame, 0.14f, 0.55f), Quaternion.Euler(28f, 0f, 0f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildAirflowStream(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(8f, r.Size.x);
        float h = Mathf.Max(1.6f, r.Size.y);
        CreateQuad("AirflowRibbon_Quad", parent, Vector3.zero, new Vector3(w, h, 1f), Quaternion.identity, ctx.SurfaceMat, null, ctx.Layer);
    }

    private static void BuildFloatingRackOpen(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(3f, r.Size.x);
        float h = Mathf.Max(5f, r.Size.y);
        float d = Mathf.Max(1.2f, r.Size.z);
        float bar = 0.16f;

        CreateBox("OpenRack_Top", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, bar, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("OpenRack_Bot", parent, new Vector3(0f, -h * 0.5f, 0f), new Vector3(w, bar, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("OpenRack_L", parent, new Vector3(-w * 0.5f, 0f, 0f), new Vector3(bar, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("OpenRack_R", parent, new Vector3(w * 0.5f, 0f, 0f), new Vector3(bar, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        int rails = Mathf.Clamp(r.PrimaryCount, 2, 5);
        for (int i = 1; i <= rails; i++)
        {
            float y = Mathf.Lerp(-h * 0.4f, h * 0.4f, i / (float)(rails + 1));
            CreateBox($"OpenRail_{i:00}", parent, new Vector3(0f, y, 0f), new Vector3(w * 0.92f, bar * 0.7f, bar), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildCoolantPipeBend(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float armX = Mathf.Max(3f, r.Size.x);
        float armY = Mathf.Max(3f, r.Size.y);
        float diam = Mathf.Max(0.55f, r.SecondarySize.x);

        CreateBox("Pipe_Horiz", parent, new Vector3(armX * 0.5f, 0f, 0f), new Vector3(armX, diam, diam), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Pipe_Vert", parent, new Vector3(0f, armY * 0.5f, 0f), new Vector3(diam, armY, diam), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("Pipe_Elbow", parent, Vector3.zero, new Vector3(diam * 1.25f, diam * 1.25f, diam * 1.25f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildCoolantTankColumn(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2.2f, r.Size.x);
        float h = Mathf.Max(10f, r.Size.y);
        float d = Mathf.Max(1.6f, r.Size.z);

        // Outer glass/wireframe shell
        CreateBox("TankShell", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("TankCap_Top", parent, new Vector3(0f, h + 0.3f, 0f), new Vector3(w * 1.15f, 0.6f, d * 1.15f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("TankCap_Bot", parent, new Vector3(0f, 0.3f, 0f), new Vector3(w * 1.15f, 0.6f, d * 1.15f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);

        // Inner liquid column quad (uses dim prop coolant material if assigned)
        Material liquidMat = r.AccentSurfaceMaterial != null ? r.AccentSurfaceMaterial : ctx.SurfaceMat;
        CreateQuad("CoolantLiquid_Quad", parent, new Vector3(0f, h * 0.45f, 0f), new Vector3(w * 0.78f, h * 0.76f, 1f), Quaternion.identity, liquidMat, r.AccentSurfaceMaterial == null ? ctx.SurfaceRenderers : null, ctx.Layer);
    }

    private static void BuildFrostCrystalSlab(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(1.8f, r.Size.x);
        float h = Mathf.Max(5f, r.Size.y);
        float d = Mathf.Max(0.4f, r.Size.z);

        CreateBox("CrystalSlab_Main", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.Euler(0f, 12f, -14f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("CrystalSlab_Sub", parent, new Vector3(w * 0.65f, h * 0.35f, 0.3f), new Vector3(w * 0.65f, h * 0.65f, d * 0.85f), Quaternion.Euler(0f, -18f, 18f), ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }

    private static void BuildCascadeStrip(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int strips = Mathf.Clamp(r.PrimaryCount, 3, 7);
        float w = Mathf.Max(2.5f, r.Size.x);
        float h = Mathf.Max(8f, r.Size.y);
        float lineW = Mathf.Max(0.08f, r.LineWidth);

        for (int i = 0; i < strips; i++)
        {
            float x = Mathf.Lerp(-w * 0.5f, w * 0.5f, strips > 1 ? i / (float)(strips - 1) : 0.5f);
            Vector3[] pts = { new Vector3(x, h * 0.5f, 0f), new Vector3(x, -h * 0.5f, 0f) };
            CreateLine($"CascadeLine_{i:00}", parent, pts, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer);
            if (ctx.PulseMat != null)
                CreateLine($"CascadePulse_{i:00}", parent, new[] { pts[0] + Vector3.back * 0.03f, pts[1] + Vector3.back * 0.03f }, lineW * 1.2f, ctx.PulseMat, ctx.PulseRenderers, ctx.Layer);
        }
    }

    private static void BuildCoreBusRadiator(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        int fins = Mathf.Clamp(r.PrimaryCount, 6, 14);
        float span = Mathf.Max(6f, r.Size.x);
        float h = Mathf.Max(5f, r.Size.y);
        float step = span / Mathf.Max(1, fins - 1);

        CreateBox("BusSpine", parent, Vector3.zero, new Vector3(span, 0.55f, 0.8f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        for (int i = 0; i < fins; i++)
        {
            float x = -span * 0.5f + i * step;
            float fh = h * (0.6f + (i % 3) * 0.2f);
            CreateBox($"BusFin_{i:00}", parent, new Vector3(x, 0f, 0f), new Vector3(0.2f, fh, 0.9f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        }
    }

    private static void BuildGlitchFrameWire(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(4f, r.Size.x);
        float h = Mathf.Max(4f, r.Size.y);
        float lineW = Mathf.Max(0.06f, r.LineWidth);

        Vector3[] outer = { new(-w * 0.5f, -h * 0.5f, 0f), new(w * 0.5f, -h * 0.5f, 0f), new(w * 0.5f, h * 0.5f, 0f), new(-w * 0.5f, h * 0.5f, 0f) };
        CreateLine("GlitchFrame_Outer", parent, outer, lineW, ctx.LineMat, ctx.LineRenderers, ctx.Layer, true);

        Vector3[] inner = { new(-w * 0.42f, -h * 0.42f, 0.2f), new(w * 0.46f, -h * 0.38f, 0.2f), new(w * 0.38f, h * 0.46f, 0.2f), new(-w * 0.46f, h * 0.42f, 0.2f) };
        CreateLine("GlitchFrame_Offset", parent, inner, lineW * 0.85f, ctx.LineMat, ctx.LineRenderers, ctx.Layer, true);
    }

    private static void BuildInvertedTower(Transform parent, BuildContext ctx)
    {
        PropRecipe r = ctx.Recipe;
        float w = Mathf.Max(2.5f, r.Size.x);
        float h = Mathf.Max(10f, r.Size.y);
        float d = Mathf.Max(1.6f, r.Size.z);

        // Hangs downward from ceiling (y = 0 down to y = -h)
        CreateBox("InvertedTower_Shaft", parent, new Vector3(0f, -h * 0.5f, 0f), new Vector3(w, h, d), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
        CreateBox("InvertedTower_Tip", parent, new Vector3(0f, -h - 0.8f, 0f), new Vector3(w * 0.55f, 1.6f, d * 0.55f), Quaternion.identity, ctx.SurfaceMat, ctx.SurfaceRenderers, ctx.Layer);
    }
}
