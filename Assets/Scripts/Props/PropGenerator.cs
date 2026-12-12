using System.Collections.Generic;
using UnityEngine;

// Builds procedural 2.5D prop hierarchies from a PropRecipe + PropWorldPalette.
// Rules: zero colliders, layer Props (fallback Default), materials from PropWorldPalette.
public static class PropGenerator
{
    public const string PropsLayerName = "Props";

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

        Material surfaceMat = palette != null ? palette.GetSurfaceMaterial(recipe.World, recipe.Band) : null;
        Material lineMat = palette != null ? palette.GetLineMaterial(recipe.World, recipe.Band) : null;
        Material pulseMat = palette != null ? palette.GetTracePulseMaterial(recipe.World) : null;

        List<Renderer> surfaceRenderers = new List<Renderer>(32);
        List<Renderer> lineRenderers = new List<Renderer>(16);
        List<Renderer> pulseRenderers = new List<Renderer>(8);

        switch (recipe.ShapeType)
        {
            case PropShapeType.RAMStickTower:
                BuildRAMStickTower(root.transform, recipe, surfaceMat, surfaceRenderers, layer);
                break;

            case PropShapeType.CapacitorPillar:
                BuildCapacitorPillar(root.transform, recipe, surfaceMat, lineMat, surfaceRenderers, lineRenderers, layer);
                break;

            case PropShapeType.QFPChip:
                BuildQFPChip(root.transform, recipe, surfaceMat, surfaceRenderers, layer);
                break;

            case PropShapeType.RibbonCableBundle:
                BuildRibbonCableBundle(root.transform, recipe, lineMat, pulseMat, lineRenderers, pulseRenderers, layer);
                break;

            case PropShapeType.HeatsinkWall:
                BuildHeatsinkWall(root.transform, recipe, surfaceMat, surfaceRenderers, layer);
                break;

            case PropShapeType.ChassisPost:
                BuildChassisPost(root.transform, recipe, surfaceMat, surfaceRenderers, layer);
                break;
        }

        // Attach palette target for world switching
        PropPaletteTarget target = root.AddComponent<PropPaletteTarget>();
        target.Band = recipe.Band;
        target.SurfaceRenderers = surfaceRenderers.ToArray();
        target.LineRenderers = lineRenderers.ToArray();
        target.TracePulseRenderers = pulseRenderers.ToArray();

        // Attach configured effect components
        if (recipe.AddDepthTint && recipe.Band != PropBand.FG)
        {
            DepthTint tint = root.AddComponent<DepthTint>();
            tint.Configure(palette, recipe.World, recipe.DepthTintStrength);
            target.DepthTint = tint;
        }

        if (recipe.AddForegroundFade || recipe.Band == PropBand.FG)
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
            drift.Configure(recipe.DriftAxis, recipe.DriftRange, recipe.DriftSpeed);
        }

        if (recipe.AddLEDBlink)
        {
            root.AddComponent<LEDBlink>();
        }

        if (recipe.AddGlitchFlicker)
        {
            root.AddComponent<GlitchFlicker>();
        }

        return root;
    }

    private static void BuildRAMStickTower(
        Transform parent,
        PropRecipe r,
        Material surfaceMat,
        List<Renderer> surfaceRenderers,
        int layer)
    {
        Vector3 bodySize = new Vector3(
            Mathf.Max(0.5f, r.Size.x),
            Mathf.Max(1f, r.Size.y),
            Mathf.Max(0.1f, r.Size.z));

        // Main PCB slab (bottom sits at y = toothHeight so whole tower rests cleanly at y = 0)
        float toothHeight = Mathf.Max(0.2f, r.SecondarySize.y);
        CreateBox("PCB_Body", parent,
            new Vector3(0f, toothHeight + bodySize.y * 0.5f, 0f),
            bodySize, Quaternion.identity, surfaceMat, surfaceRenderers, layer);

        // Contact teeth along bottom edge
        int teeth = Mathf.Max(2, r.PrimaryCount);
        float usableWidth = bodySize.x * 0.88f;
        float pitch = usableWidth / teeth;
        float toothWidth = Mathf.Min(Mathf.Max(0.08f, r.SecondarySize.x), pitch * 0.65f);
        float toothDepth = Mathf.Min(Mathf.Max(0.08f, r.SecondarySize.z), bodySize.z * 0.85f);
        float startX = -usableWidth * 0.5f + pitch * 0.5f;

        for (int i = 0; i < teeth; i++)
        {
            // Leave a tiny notch gap near the center (classic RAM key notch)
            if (teeth >= 8 && i == teeth / 2)
                continue;

            float x = startX + i * pitch;
            CreateBox($"ContactTooth_{i:00}", parent,
                new Vector3(x, toothHeight * 0.5f, 0f),
                new Vector3(toothWidth, toothHeight, toothDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);
        }

        // Small DRAM chips mounted along front face (-Z)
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
                CreateBox($"DRAM_Chip_{i:00}", parent,
                    new Vector3(0f, y, frontZ),
                    new Vector3(chipW, chipH, chipD),
                    Quaternion.identity, surfaceMat, surfaceRenderers, layer);
            }
        }
    }

    private static void BuildCapacitorPillar(
        Transform parent,
        PropRecipe r,
        Material surfaceMat,
        Material lineMat,
        List<Renderer> surfaceRenderers,
        List<Renderer> lineRenderers,
        int layer)
    {
        float radius = Mathf.Max(0.4f, r.Radius);
        float height = Mathf.Max(1f, r.Size.y);
        int sides = Mathf.Clamp(r.Sides, 6, 16);

        // Build cylindrical shell out of unit-cube wall panels so Elemento/NeonGrid draws razor-sharp edges
        float chordWidth = 2f * radius * Mathf.Sin(Mathf.PI / sides);
        float apothem = radius * Mathf.Cos(Mathf.PI / sides);
        float panelThickness = Mathf.Clamp(r.SecondarySize.z, 0.08f, radius * 0.25f);

        for (int i = 0; i < sides; i++)
        {
            float angle = (i + 0.5f) * (360f / sides);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * apothem, height * 0.5f, Mathf.Cos(rad) * apothem);
            Quaternion rot = Quaternion.Euler(0f, angle, 0f);

            CreateBox($"WallPanel_{i:00}", parent,
                pos,
                new Vector3(chordWidth, height, panelThickness),
                rot, surfaceMat, surfaceRenderers, layer);
        }

        // Top rim collar (thin cube cross-cap)
        float capThickness = Mathf.Max(0.12f, r.SecondarySize.y * 0.4f);
        CreateBox("TopCap_A", parent,
            new Vector3(0f, height + capThickness * 0.5f, 0f),
            new Vector3(radius * 1.45f, capThickness, radius * 1.45f),
            Quaternion.identity, surfaceMat, surfaceRenderers, layer);

        // Scored '+' safety vent cross on top (LineRenderer)
        float crossHalf = radius * 0.78f;
        float topY = height + capThickness + 0.05f;
        float lineW = Mathf.Max(0.04f, r.LineWidth);

        CreateLine("VentCross_X", parent,
            new[] { new Vector3(-crossHalf, topY, 0f), new Vector3(crossHalf, topY, 0f) },
            lineW, lineMat, lineRenderers, layer);

        CreateLine("VentCross_Z", parent,
            new[] { new Vector3(0f, topY, -crossHalf), new Vector3(0f, topY, crossHalf) },
            lineW, lineMat, lineRenderers, layer);

        // Polarity stripe down the front side (-Z)
        float stripeZ = -(apothem + panelThickness * 0.55f);
        CreateLine("PolarityStripe", parent,
            new[] { new Vector3(0f, height * 0.08f, stripeZ), new Vector3(0f, height * 0.92f, stripeZ) },
            lineW * 1.6f, lineMat, lineRenderers, layer);
    }

    private static void BuildQFPChip(
        Transform parent,
        PropRecipe r,
        Material surfaceMat,
        List<Renderer> surfaceRenderers,
        int layer)
    {
        float width = Mathf.Max(1f, r.Size.x);
        float height = Mathf.Max(1f, r.Size.y);
        float depth = Mathf.Max(0.2f, r.Size.z);

        // Square IC package body
        CreateBox("ChipBody", parent,
            Vector3.zero,
            new Vector3(width, height, depth),
            Quaternion.identity, surfaceMat, surfaceRenderers, layer);

        // Inner core square on front face (-Z)
        float coreW = width * 0.42f;
        float coreH = height * 0.42f;
        float coreD = Mathf.Max(0.12f, depth * 0.35f);
        CreateBox("ChipCore", parent,
            new Vector3(0f, 0f, -(depth * 0.5f + coreD * 0.5f)),
            new Vector3(coreW, coreH, coreD),
            Quaternion.identity, surfaceMat, surfaceRenderers, layer);

        // Pin legs on all four sides (left, right, top, bottom)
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

            // Top & Bottom pins
            CreateBox($"Pin_Top_{i:00}", parent,
                new Vector3(px, height * 0.5f + pinLen * 0.5f, 0f),
                new Vector3(pinThick, pinLen, pinDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);

            CreateBox($"Pin_Bot_{i:00}", parent,
                new Vector3(px, -(height * 0.5f + pinLen * 0.5f), 0f),
                new Vector3(pinThick, pinLen, pinDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);

            // Left & Right pins
            CreateBox($"Pin_Left_{i:00}", parent,
                new Vector3(-(width * 0.5f + pinLen * 0.5f), py, 0f),
                new Vector3(pinLen, pinThick, pinDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);

            CreateBox($"Pin_Right_{i:00}", parent,
                new Vector3(width * 0.5f + pinLen * 0.5f, py, 0f),
                new Vector3(pinLen, pinThick, pinDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);
        }
    }

    private static void BuildRibbonCableBundle(
        Transform parent,
        PropRecipe r,
        Material lineMat,
        Material pulseMat,
        List<Renderer> lineRenderers,
        List<Renderer> pulseRenderers,
        int layer)
    {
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
                // Smooth parabolic catenary sag
                float drop = 4f * t * (1f - t) * stripSag;
                points[i] = new Vector3(x, yOffset - drop, 0f);
            }

            CreateLine($"RibbonStrip_{s:00}", parent, points, width, lineMat, lineRenderers, layer);

            // Overlay TracePulse on selected strips
            if (pulseMat != null && pulseCount > 0 && s < pulseCount)
            {
                Vector3[] pulsePts = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++)
                    pulsePts[i] = new Vector3(points[i].x, points[i].y, -0.04f);

                CreateLine($"RibbonPulse_{s:00}", parent, pulsePts, width * 0.9f, pulseMat, pulseRenderers, layer);
            }
        }
    }

    private static void BuildHeatsinkWall(
        Transform parent,
        PropRecipe r,
        Material surfaceMat,
        List<Renderer> surfaceRenderers,
        int layer)
    {
        int finCount = Mathf.Max(3, r.PrimaryCount);
        float finWidth = Mathf.Max(0.15f, r.SecondarySize.x);
        float finHeight = Mathf.Max(2f, r.Size.y);
        float finDepth = Mathf.Max(0.4f, r.Size.z);
        float spacing = Mathf.Max(0.15f, r.Spacing);

        float pitch = finWidth + spacing;
        float totalWidth = (finCount - 1) * pitch + finWidth;
        float baseHeight = Mathf.Max(0.6f, r.SecondarySize.y);

        // Horizontal base spine
        CreateBox("Heatsink_Base", parent,
            new Vector3(0f, baseHeight * 0.5f, 0f),
            new Vector3(totalWidth + finWidth, baseHeight, finDepth * 1.15f),
            Quaternion.identity, surfaceMat, surfaceRenderers, layer);

        // Row of thin parallel vertical fins
        float startX = -totalWidth * 0.5f + finWidth * 0.5f;
        for (int i = 0; i < finCount; i++)
        {
            float x = startX + i * pitch;
            CreateBox($"Fin_{i:00}", parent,
                new Vector3(x, baseHeight + finHeight * 0.5f, 0f),
                new Vector3(finWidth, finHeight, finDepth),
                Quaternion.identity, surfaceMat, surfaceRenderers, layer);
        }
    }

    private static void BuildChassisPost(
        Transform parent,
        PropRecipe r,
        Material surfaceMat,
        List<Renderer> surfaceRenderers,
        int layer)
    {
        float width = Mathf.Clamp(r.Size.x, 0.4f, 2f);
        float height = Mathf.Max(4f, r.Size.y);
        float depth = Mathf.Clamp(r.Size.z, 0.4f, 2f);

        CreateBox("ChassisPost_Beam", parent,
            new Vector3(0f, height * 0.5f, 0f),
            new Vector3(width, height, depth),
            Quaternion.identity, surfaceMat, surfaceRenderers, layer);
    }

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

        // Props must NEVER have colliders
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying)
                Object.Destroy(col);
            else
                Object.DestroyImmediate(col);
        }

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
            bucket.Add(mr);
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
        int layer)
    {
        GameObject go = new GameObject(childName);
        go.layer = layer;
        go.transform.SetParent(parent, false);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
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

        bucket.Add(lr);
        return lr;
    }
}
