#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Creates the 15-second "Site 87" establishing cinematic in a NEW folder
// Assets/Cinematics/SnowLab/ (or SnowLab_2, SnowLab_3...). Does not touch existing scenes or assets.
//
// Menu: Tools > EKA-87 > Build Snow Lab (15 s)
//
// Film breakdown (15 s total, Cut blends, leads directly into EKA87_Teaser):
//   0.0 -  1.5  CM_01_Nowhere   Fade_Black lifts (1 -> 0). Snow already falling.
//   0.0 -  6.0  CM_01_Nowhere   Extreme wide on the frozen plain; tiny lab on the horizon,
//                               mountains behind, aurora swaying above, wind streaks right to left.
//   6.0 - 11.0  CM_02_Compound  Closer three-quarter arc; tyre tracks lead to the door, red antenna
//                               light blinks every 1.2 s, lamp post flickers at 8.4 / 8.55 s,
//                               warm window glows in the cold.
//  11.0 - 15.0  CM_03_Window    Accelerating push straight at the lit window; cyan arcade cabinet
//                               fades in through the glass (11.0 - 12.5 s). From 13.8 to 14.6 s the
//                               window climbs to over-bright HDR so bloom fills the frame, then
//                               Fade_Black closes (14.6 - 15.0 s) into the teaser's opening black.
public static class EKA87SnowLabBuilder
{
    private const double FilmLength = 15.0;

    // Shared palette (matches CINEMATIC_BRIEF.md & film spec)
    private static readonly Color ColIce = CineKit.C(1.4f, 2.4f, 3.2f);
    private static readonly Color ColCyan = CineKit.C(0.1f, 1.8f, 2.4f);
    private static readonly Color ColWarm = CineKit.C(3.0f, 1.8f, 0.6f);
    private static readonly Color ColWarmOverbright = CineKit.C(14.0f, 6.5f, 1.5f);
    private static readonly Color ColRed = CineKit.C(4.0f, 0.2f, 0.2f);
    private static readonly Color ColAuroraGreen = CineKit.C(0.1f, 1.6f, 0.6f);
    private static readonly Color ColAetherPurple = CineKit.C(1.4f, 0.3f, 2.8f);

    [MenuItem("Tools/EKA-87/Build Snow Lab (15 s)")]
    public static void Build()
    {
        string folder = CineKit.FreeFolder("SnowLab");
        string dialogText =
            "This will create, in the NEW folder " + folder + ":\n" +
            "- a new scene EKA87_SnowLab\n" +
            "- a Timeline (15 s) with one animation track per object and 3 camera shots\n" +
            "- 1 line material and 1 Bloom volume profile\n" +
            "In the scene: camera, 3 Cinemachine cameras, black fade, snow plain, mountains, aurora, stars, " +
            "the lab compound (main block, annex, dome, antenna, door, window, sign, fence, lamp), " +
            "the cabinet inside, tyre tracks, snow and wind.\n" +
            "Your existing scenes and assets are not changed.";

        if (!EditorUtility.DisplayDialog("Build EKA-87 Snow Lab (15 s)", dialogText, "Create", "Cancel"))
            return;

        if (!CineKit.Begin(folder, FilmLength, "SnowLab"))
            return;

        if (Camera.main != null)
        {
            Camera.main.nearClipPlane = 0.05f;
            Camera.main.farClipPlane = 500f;
        }

        Transform envRoot = new GameObject("Environment").transform;
        Transform compoundRoot = new GameObject("Compound").transform;
        Transform weatherRoot = new GameObject("Weather").transform;

        BuildCameras();
        BuildLandAndSky(envRoot);
        BuildCompound(compoundRoot);
        BuildWeather(weatherRoot);
        BuildFade();

        CineKit.Finish("EKA87_SnowLab");
    }

    // ------------------------------------------------------------------
    // CAMERAS (3 shots, Cut blends)
    // ------------------------------------------------------------------
    private static void BuildCameras()
    {
        CinemachineCamera cm01 = CineKit.ShotCamera(
            "CM_01_Nowhere",
            CineKit.V(0f, 3f, -70f),
            CineKit.V(0f, 3.2f, -56f),
            CineKit.V(0f, 2.5f, 0f),
            CineKit.V(0f, 2.5f, 0f),
            0f, 0f, 35f);
        cm01.Lens.NearClipPlane = 0.05f;
        cm01.Lens.FarClipPlane = 500f;

        // Adjusted from spec (16,4.5,-26)->(10,3.2,-19) look (0,1.8,0)->(-1,1.6,0) FOV 40
        // so the 9-tall antenna and blinking red Antenna_Light at Y=12.18 stay framed throughout Shot 2.
        CinemachineCamera cm02 = CineKit.ShotCamera(
            "CM_02_Compound",
            CineKit.V(16f, 4.8f, -28f),
            CineKit.V(11f, 4.0f, -23.5f),
            CineKit.V(0f, 3.6f, 0f),
            CineKit.V(-0.5f, 3.8f, 0f),
            0f, 0f, 44f);
        cm02.Lens.NearClipPlane = 0.05f;
        cm02.Lens.FarClipPlane = 500f;

        CinemachineCamera cm03 = CineKit.ShotCamera(
            "CM_03_Window",
            CineKit.V(-2f, 1.7f, -10f),
            CineKit.V(-2f, 1.6f, -2.75f),
            CineKit.V(-2f, 1.6f, -2.5f),
            CineKit.V(-2f, 1.6f, 0f),
            0f, 0f, 40f);
        cm03.Lens.NearClipPlane = 0.05f;
        cm03.Lens.FarClipPlane = 500f;

        CineKit.Shot(cm01, 0.0, 6.0, "01 Nowhere");
        CineKit.Shot(cm02, 6.0, 5.0, "02 Compound");
        CineKit.Shot(cm03, 11.0, 4.0, "03 Window");

        CineKit.Animate(cm01.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(6f, 1f), CineKit.K(15f, 1f));

        CineKit.Animate(cm02.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(6f, 0f), CineKit.K(11f, 1f), CineKit.K(15f, 1f));

        // Slow start then accelerating push into the window
        CineKit.Animate(cm03.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f),
            CineKit.K(10.95f, 0f),
            CineKit.KS(11f, 0f, 0.04f),
            CineKit.KS(13.5f, 0.42f, 0.28f),
            CineKit.KS(15f, 1f, 0.50f));
    }

    // ------------------------------------------------------------------
    // LAND & SKY
    // ------------------------------------------------------------------
    private static void BuildLandAndSky(Transform parent)
    {
        // Snow_Ground: grid on Y = 0, X -80..80, Z -90..90, lines every 4 units
        var grid = new List<TeaserNeonDrawing.Stroke>();
        for (float x = -80f; x <= 80.01f; x += 4f)
            grid.Add(CineKit.Open(CineKit.V(x, 0f, -90f), CineKit.V(x, 0f, 90f)));
        for (float z = -90f; z <= 90.01f; z += 4f)
            grid.Add(CineKit.Open(CineKit.V(-80f, 0f, z), CineKit.V(80f, 0f, z)));
        CineKit.Drawing("Snow_Ground", parent, CineKit.C(0.04f, 0.12f, 0.25f), 0.02f, grid);

        // Snow_Drifts: 25 long wavy horizontal lines on the ground (seed 31)
        var driftRnd = new System.Random(31);
        var drifts = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 25; i++)
        {
            float cx = CineKit.R(driftRnd, -62f, 62f);
            float cz = CineKit.R(driftRnd, -62f, 45f);
            // Keep immediate lab floor clear
            if (Mathf.Abs(cx) < 11f && Mathf.Abs(cz) < 7f)
                cx += cx >= 0f ? 14f : -14f;

            float len = CineKit.R(driftRnd, 12f, 28f);
            float ampZ = CineKit.R(driftRnd, 0.6f, 2.2f);
            float ampY = CineKit.R(driftRnd, 0.06f, 0.22f);
            float phase = CineKit.R(driftRnd, 0f, Mathf.PI * 2f);
            float freq = CineKit.R(driftRnd, 1.2f, 2.4f);

            const int samples = 16;
            var pts = new Vector3[samples];
            for (int k = 0; k < samples; k++)
            {
                float t = k / (float)(samples - 1);
                float x = cx + (t - 0.5f) * len;
                float z = cz + Mathf.Sin(t * Mathf.PI * freq + phase) * ampZ;
                float y = 0.02f + Mathf.Sin(t * Mathf.PI) * ampY;
                pts[k] = CineKit.V(x, y, z);
            }
            drifts.Add(CineKit.Open(pts));
        }
        CineKit.Drawing("Snow_Drifts", parent, CineKit.C(0.4f, 0.8f, 1.2f), 0.03f, drifts);

        // Mountains_Far (Z = 85, X -110..110, peaks 8..16, seed 5) & Mountains_Near (Z = 60, peaks 4..9)
        var mtnRnd = new System.Random(5);
        CineKit.Drawing(
            "Mountains_Far",
            parent,
            CineKit.C(0.05f, 0.15f, 0.4f),
            0.07f,
            new List<TeaserNeonDrawing.Stroke> { MakeMountainRidge(mtnRnd, -110f, 110f, 85f, 8f, 16f, 28) });

        CineKit.Drawing(
            "Mountains_Near",
            parent,
            CineKit.C(0.1f, 0.3f, 0.7f),
            0.05f,
            new List<TeaserNeonDrawing.Stroke> { MakeMountainRidge(mtnRnd, -100f, 100f, 60f, 4f, 9f, 24) });

        // Aurora: 3 long wavy ribbons (each 2 parallel open strokes ~1.5 apart) at Y 22..34, Z 70, X -60..60
        var auroraStrokes = new List<TeaserNeonDrawing.Stroke>();
        float[] baseYs = { 23.5f, 27.5f, 31.8f };
        float[] phases = { 0.0f, 1.7f, 3.4f };
        float[] amps = { 2.2f, 2.8f, 2.0f };
        float[] zOffsets = { 0f, 3f, -2.5f };

        for (int r = 0; r < 3; r++)
        {
            const int ctrlCount = 10;
            var lowerCtrl = new Vector3[ctrlCount];
            var upperCtrl = new Vector3[ctrlCount];
            for (int k = 0; k < ctrlCount; k++)
            {
                float t = k / (float)(ctrlCount - 1);
                float x = Mathf.Lerp(-60f, 60f, t);
                float wave = Mathf.Sin(t * Mathf.PI * 2.2f + phases[r]) * amps[r]
                           + Mathf.Cos(t * Mathf.PI * 4.0f + phases[r] * 0.7f) * (amps[r] * 0.35f);
                float zCurve = 70f + zOffsets[r] + Mathf.Sin(t * Mathf.PI * 1.5f + phases[r]) * 5f;
                float yLow = baseYs[r] + wave;
                lowerCtrl[k] = CineKit.V(x, yLow, zCurve);
                upperCtrl[k] = CineKit.V(x, yLow + 1.5f, zCurve);
            }
            auroraStrokes.Add(CineKit.Open(CineKit.Smooth(lowerCtrl, false, 6)));
            auroraStrokes.Add(CineKit.Open(CineKit.Smooth(upperCtrl, false, 6)));
        }

        TeaserNeonDrawing aurora = CineKit.Drawing(
            "Aurora",
            parent,
            ColAuroraGreen,
            0.09f,
            auroraStrokes,
            ColAuroraGreen,
            ColAetherPurple);
        aurora.opacity = 0.6f;

        CineKit.Animate(aurora.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(5.5f, 0.75f), CineKit.K(10.5f, 0.35f), CineKit.K(15f, 1f));
        CineKit.AddCurve(aurora.gameObject, typeof(Transform), "localPosition.x",
            CineKit.K(0f, -4.5f), CineKit.K(7.5f, 3.0f), CineKit.K(15f, -2.0f));
        CineKit.AddCurve(aurora.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0.6f), CineKit.K(15f, 0.6f));

        // Stars: 120 tiny diamonds in the sky above the mountains
        var starRnd = new System.Random(42);
        var stars = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 120; i++)
        {
            float x = CineKit.R(starRnd, -95f, 95f);
            float y = CineKit.R(starRnd, 15f, 46f);
            float z = CineKit.R(starRnd, 76f, 96f);
            float r = CineKit.R(starRnd, 0.14f, 0.28f);
            stars.Add(CineKit.Closed(
                CineKit.V(x, y + r, z),
                CineKit.V(x + r * 0.6f, y, z),
                CineKit.V(x, y - r, z),
                CineKit.V(x - r * 0.6f, y, z)));
        }
        CineKit.Drawing("Stars", parent, CineKit.C(1.2f, 1.3f, 1.6f), 0.04f, stars);
    }

    private static TeaserNeonDrawing.Stroke MakeMountainRidge(
        System.Random rnd, float xMin, float xMax, float z, float minPeak, float maxPeak, int segments)
    {
        var pts = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float x = Mathf.Lerp(xMin, xMax, t);
            float edgeFade = Mathf.Sin(t * Mathf.PI);
            float y;
            if (i == 0 || i == segments)
            {
                y = 0f;
            }
            else if (i % 2 == 1)
            {
                // Peak
                y = CineKit.R(rnd, minPeak, maxPeak) * (0.45f + 0.55f * edgeFade);
            }
            else
            {
                // Saddle between peaks
                y = CineKit.R(rnd, minPeak * 0.35f, minPeak * 0.85f) * (0.45f + 0.55f * edgeFade);
            }
            pts[i] = CineKit.V(x, y, z);
        }
        return CineKit.Open(pts);
    }

    // ------------------------------------------------------------------
    // THE COMPOUND (lab centred on origin, front face at Z = -2.5)
    // ------------------------------------------------------------------
    private static void BuildCompound(Transform parent)
    {
        // Lab_Main: box 8 x 3 x 5 centred at (0, 1.5, 0) + roof railing (posts every 1 unit, rail at +0.5)
        var mainStrokes = new List<TeaserNeonDrawing.Stroke>();
        AddBoxEdges(mainStrokes, CineKit.V(0f, 1.5f, 0f), CineKit.V(8f, 3f, 5f));

        // Roof railing perimeter rail at Y = 3.5
        const float rx = 4f;
        const float rz = 2.5f;
        const float roofY = 3.0f;
        const float railY = 3.5f;
        mainStrokes.Add(CineKit.Closed(
            CineKit.V(-rx, railY, -rz),
            CineKit.V(rx, railY, -rz),
            CineKit.V(rx, railY, rz),
            CineKit.V(-rx, railY, rz)));

        // Posts every 1 unit along front/back (X: -4..4) and left/right (Z: -1.5..1.5)
        for (float x = -rx; x <= rx + 0.01f; x += 1f)
        {
            mainStrokes.Add(CineKit.Open(CineKit.V(x, roofY, -rz), CineKit.V(x, railY, -rz)));
            mainStrokes.Add(CineKit.Open(CineKit.V(x, roofY, rz), CineKit.V(x, railY, rz)));
        }
        for (float z = -1.5f; z <= 1.51f; z += 1f)
        {
            mainStrokes.Add(CineKit.Open(CineKit.V(-rx, roofY, z), CineKit.V(-rx, railY, z)));
            mainStrokes.Add(CineKit.Open(CineKit.V(rx, roofY, z), CineKit.V(rx, railY, z)));
        }
        CineKit.Drawing("Lab_Main", parent, ColIce, 0.04f, mainStrokes);

        // Lab_Annex: box 4 x 2 x 3 at (6.5, 1, 0.5), plus a pipe joining it to Lab_Main (X = 4.0 to 4.5)
        var annexStrokes = new List<TeaserNeonDrawing.Stroke>();
        AddBoxEdges(annexStrokes, CineKit.V(6.5f, 1f, 0.5f), CineKit.V(4f, 2f, 3f));
        // Joining pipe (top/bottom edges + two end flanges)
        annexStrokes.Add(CineKit.Open(CineKit.V(4.0f, 1.55f, 0.5f), CineKit.V(4.5f, 1.55f, 0.5f)));
        annexStrokes.Add(CineKit.Open(CineKit.V(4.0f, 1.25f, 0.5f), CineKit.V(4.5f, 1.25f, 0.5f)));
        annexStrokes.Add(CineKit.Closed(CineKit.Circle(CineKit.V(4.0f, 1.4f, 0.5f), 0.15f, Vector3.up, Vector3.forward, 16)));
        annexStrokes.Add(CineKit.Closed(CineKit.Circle(CineKit.V(4.5f, 1.4f, 0.5f), 0.15f, Vector3.up, Vector3.forward, 16)));
        CineKit.Drawing("Lab_Annex", parent, ColIce, 0.04f, annexStrokes);

        // Lab_Dome: radar dome on main roof at (-2, 3, 0.5), radius 1.1, 3 half-circle meridians + 1 base ring
        var domeStrokes = new List<TeaserNeonDrawing.Stroke>();
        Vector3 domeCenter = CineKit.V(-2f, 3f, 0.5f);
        const float domeR = 1.1f;
        domeStrokes.Add(CineKit.Closed(CineKit.Circle(domeCenter, domeR, Vector3.right, Vector3.forward, 36)));
        for (int m = 0; m < 3; m++)
        {
            float angle = m * 60f * Mathf.Deg2Rad;
            Vector3 horizAxis = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            const int arcSegs = 20;
            var arc = new Vector3[arcSegs + 1];
            for (int k = 0; k <= arcSegs; k++)
            {
                float a = k / (float)arcSegs * Mathf.PI;
                arc[k] = domeCenter + (horizAxis * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * domeR;
            }
            domeStrokes.Add(CineKit.Open(arc));
        }
        CineKit.Drawing("Lab_Dome", parent, ColIce, 0.04f, domeStrokes);

        // Lab_Antenna: lattice mast at (3, 3, 1), 9 tall (Y: 3..12), two vertical rails + zig-zag bracing
        var antStrokes = new List<TeaserNeonDrawing.Stroke>();
        const float ax = 3f;
        const float az = 1f;
        const float ay0 = 3f;
        const float ay1 = 12f;
        const float baseHalfW = 0.30f;
        const float topHalfW = 0.08f;

        antStrokes.Add(CineKit.Open(CineKit.V(ax - baseHalfW, ay0, az), CineKit.V(ax - topHalfW, ay1, az)));
        antStrokes.Add(CineKit.Open(CineKit.V(ax + baseHalfW, ay0, az), CineKit.V(ax + topHalfW, ay1, az)));

        const int zigSteps = 12;
        var zig = new Vector3[zigSteps + 1];
        for (int i = 0; i <= zigSteps; i++)
        {
            float t = i / (float)zigSteps;
            float y = Mathf.Lerp(ay0, ay1, t);
            float hw = Mathf.Lerp(baseHalfW, topHalfW, t);
            float sign = (i % 2 == 0) ? -1f : 1f;
            zig[i] = CineKit.V(ax + sign * hw, y, az);
        }
        antStrokes.Add(CineKit.Open(zig));
        // Small antenna crossbar near the top
        antStrokes.Add(CineKit.Open(CineKit.V(ax - 0.55f, 10.6f, az), CineKit.V(ax + 0.55f, 10.6f, az)));
        CineKit.Drawing("Lab_Antenna", parent, ColIce, 0.04f, antStrokes);

        // Antenna_Light: small red diamond at top of mast (3, 12.18, 1), blinks 0.15 s every 1.2 s
        Vector3 lightPos = CineKit.V(ax, 12.18f, az);
        const float lr = 0.16f;
        var lightStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Closed(
                lightPos + CineKit.V(0f, lr, 0f),
                lightPos + CineKit.V(lr * 0.75f, 0f, 0f),
                lightPos + CineKit.V(0f, -lr, 0f),
                lightPos + CineKit.V(-lr * 0.75f, 0f, 0f)),
            CineKit.Closed(
                lightPos + CineKit.V(0f, lr, 0f),
                lightPos + CineKit.V(0f, 0f, lr * 0.75f),
                lightPos + CineKit.V(0f, -lr, 0f),
                lightPos + CineKit.V(0f, 0f, -lr * 0.75f))
        };
        TeaserNeonDrawing antLight = CineKit.Drawing("Antenna_Light", parent, ColRed, 0.055f, lightStrokes);
        var blinkKeys = new List<Keyframe> { CineKit.K(0f, 0f) };
        for (float t = 0.55f; t < 14.8f; t += 1.2f)
        {
            blinkKeys.Add(CineKit.K(t - 0.03f, 0f));
            blinkKeys.Add(CineKit.K(t, 1f));
            blinkKeys.Add(CineKit.K(t + 0.15f, 1f));
            blinkKeys.Add(CineKit.K(t + 0.18f, 0f));
        }
        blinkKeys.Add(CineKit.K(15f, 0f));
        CineKit.Animate(antLight.gameObject, typeof(TeaserNeonDrawing), "opacity", blinkKeys.ToArray());

        // Lab_Door: on front face at (1.5, 1, -2.5), 1 x 2, warm at low opacity 0.5, small light above it
        const float doorZ = -2.52f;
        var doorStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Closed(
                CineKit.V(1.0f, 0.02f, doorZ),
                CineKit.V(2.0f, 0.02f, doorZ),
                CineKit.V(2.0f, 2.0f, doorZ),
                CineKit.V(1.0f, 2.0f, doorZ)),
            // Door handle
            CineKit.Open(CineKit.V(1.82f, 0.92f, doorZ), CineKit.V(1.82f, 1.08f, doorZ)),
            // Small light fixture above the door
            CineKit.Closed(
                CineKit.V(1.5f, 2.27f, doorZ - 0.02f),
                CineKit.V(1.62f, 2.20f, doorZ - 0.02f),
                CineKit.V(1.5f, 2.13f, doorZ - 0.02f),
                CineKit.V(1.38f, 2.20f, doorZ - 0.02f))
        };
        TeaserNeonDrawing door = CineKit.Drawing("Lab_Door", parent, ColWarm, 0.035f, doorStrokes);
        door.opacity = 0.5f;

        // Lab_Window: on front face at (-2, 1.6, -2.5), 1.4 wide x 0.9 tall, 1 vertical + 1 horizontal bar
        const float winZ = -2.51f;
        var winStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Closed(
                CineKit.V(-2.7f, 1.15f, winZ),
                CineKit.V(-1.3f, 1.15f, winZ),
                CineKit.V(-1.3f, 2.05f, winZ),
                CineKit.V(-2.7f, 2.05f, winZ)),
            CineKit.Open(CineKit.V(-2.0f, 1.15f, winZ), CineKit.V(-2.0f, 2.05f, winZ)),
            CineKit.Open(CineKit.V(-2.7f, 1.60f, winZ), CineKit.V(-1.3f, 1.60f, winZ))
        };
        TeaserNeonDrawing window = CineKit.Drawing(
            "Lab_Window", parent, ColWarm, 0.04f, winStrokes, ColWarm, ColWarmOverbright);
        window.opacity = 0.8f;
        CineKit.Animate(window.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0.8f), CineKit.K(13.8f, 0.8f), CineKit.K(14.6f, 1f), CineKit.K(15f, 1f));
        CineKit.AddCurve(window.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(13.8f, 0f), CineKit.K(14.6f, 1f), CineKit.K(15f, 1f));

        // Window_Fill: 11 horizontal warm lines across window opening, opacity 0.35 (climbs with window swell)
        var fillStrokes = new List<TeaserNeonDrawing.Stroke>();
        const int fillCount = 11;
        for (int i = 1; i <= fillCount; i++)
        {
            float t = i / (float)(fillCount + 1);
            float y = Mathf.Lerp(1.18f, 2.02f, t);
            fillStrokes.Add(CineKit.Open(CineKit.V(-2.66f, y, -2.49f), CineKit.V(-1.34f, y, -2.49f)));
        }
        TeaserNeonDrawing winFill = CineKit.Drawing(
            "Window_Fill", parent, ColWarm, 0.025f, fillStrokes, ColWarm, ColWarmOverbright);
        winFill.opacity = 0.35f;
        CineKit.Animate(winFill.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0.35f), CineKit.K(10.8f, 0.35f), CineKit.K(11.3f, 0.22f),
            CineKit.K(13.8f, 0.22f), CineKit.K(14.6f, 1f), CineKit.K(15f, 1f));
        CineKit.AddCurve(winFill.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(13.8f, 0f), CineKit.K(14.6f, 1f), CineKit.K(15f, 1f));

        // Lab_Sign: "SITE-87" on front face above the door, height 0.28, cyan, width 0.025
        List<TeaserNeonDrawing.Stroke> signStrokes = CineKit.CenteredText("SITE-87", 0.28f, 1.5f, 2.48f, -2.53f);
        CineKit.Drawing("Lab_Sign", parent, ColCyan, 0.025f, signStrokes);

        // Inside_Cabinet: teaser cabinet strokes scaled 0.55 at (-2, 0, -1.4), seen through the window in Shot 3
        BuildInsideCabinet(parent);

        // Lamp_Post: at (-6, 0, -5), 4 tall, downward cone of light (3 lines) + flickering bulb (8.4 & 8.55 s)
        var poleStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Open(CineKit.V(-6f, 0f, -5f), CineKit.V(-6f, 4f, -5f), CineKit.V(-5.3f, 4f, -5f)),
            CineKit.Open(CineKit.V(-6f, 3.4f, -5f), CineKit.V(-5.55f, 4f, -5f))
        };
        CineKit.Drawing("Lamp_Post", parent, ColIce, 0.04f, poleStrokes);

        Vector3 bulb = CineKit.V(-5.3f, 3.92f, -5f);
        const float br = 0.10f;
        var lampLightStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            // Bulb diamond
            CineKit.Closed(
                bulb + CineKit.V(0f, br, 0f),
                bulb + CineKit.V(br * 0.7f, 0f, 0f),
                bulb + CineKit.V(0f, -br, 0f),
                bulb + CineKit.V(-br * 0.7f, 0f, 0f)),
            // Downward cone of light (3 lines)
            CineKit.Open(bulb + CineKit.V(0f, -br, 0f), CineKit.V(-6.5f, 0.05f, -5.0f)),
            CineKit.Open(bulb + CineKit.V(0f, -br, 0f), CineKit.V(-4.1f, 0.05f, -5.0f)),
            CineKit.Open(bulb + CineKit.V(0f, -br, 0f), CineKit.V(-5.3f, 0.05f, -6.1f))
        };
        TeaserNeonDrawing lampLight = CineKit.Drawing("Lamp_Light", parent, CineKit.C(1.2f, 1.8f, 2.4f), 0.018f, lampLightStrokes);
        CineKit.Animate(lampLight.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0.55f),
            CineKit.K(8.34f, 0.55f),
            CineKit.K(8.40f, 0.06f),
            CineKit.K(8.46f, 0.55f),
            CineKit.K(8.51f, 0.55f),
            CineKit.K(8.55f, 0.05f),
            CineKit.K(8.62f, 0.60f),
            CineKit.K(15f, 0.55f));

        // Fence: posts every 2.5 units on circle radius 15 around lab, 1.4 tall, two wires, 6-unit front gap for road
        BuildFence(parent);

        // Tyre_Tracks: two parallel wavy lines 1.6 apart from (8, 0, -90) curving to the door at (1.5, 0, -3)
        BuildTyreTracks(parent);
    }

    private static void BuildInsideCabinet(Transform parent)
    {
        const float sc = 0.55f;
        Vector3 offset = CineKit.V(-2f, 0f, -1.4f);

        Vector3 Map(float x, float y, float z)
        {
            return CineKit.V(x * sc, y * sc, z * sc) + offset;
        }

        // Exact cabinet profile & detail strokes copied from EKA87TeaserBuilder.BuildCabinet
        var s = new List<TeaserNeonDrawing.Stroke>();
        Vector2[] side =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1.45f), new Vector2(-0.3f, 1.6f), new Vector2(0.15f, 1.85f),
            new Vector2(0.3f, 3.0f), new Vector2(0f, 3.1f), new Vector2(0f, 3.6f), new Vector2(1.2f, 3.6f),
            new Vector2(1.2f, 0f)
        };

        foreach (float x in new[] { -1f, 1f })
        {
            var pts = new Vector3[side.Length];
            for (int i = 0; i < side.Length; i++)
                pts[i] = Map(x, side[i].y, side[i].x);
            s.Add(CineKit.Closed(pts));
        }

        for (int i = 0; i < side.Length; i++)
            s.Add(CineKit.Open(Map(-1f, side[i].y, side[i].x), Map(1f, side[i].y, side[i].x)));

        // Coin door, joysticks, top circle
        s.Add(CineKit.Closed(Map(-0.4f, 0.3f, 0f), Map(0.4f, 0.3f, 0f), Map(0.4f, 1.1f, 0f), Map(-0.4f, 1.1f, 0f)));
        s.Add(CineKit.Open(Map(-0.5f, 1.72f, -0.08f), Map(-0.5f, 2.0f, -0.12f)));
        s.Add(CineKit.Open(Map(0.5f, 1.72f, -0.08f), Map(0.5f, 2.0f, -0.12f)));
        s.Add(CineKit.Closed(CineKit.Circle(Map(0f, 3.6f, 0.6f), 0.3f * sc, Vector3.right, Vector3.forward, 24)));

        // Screen bezel and scanlines from BuildCabinet so the silhouette reads immediately through the window
        s.Add(CineKit.Closed(
            Map(-0.75f, 1.95f, 0.14f),
            Map(0.75f, 1.95f, 0.14f),
            Map(0.75f, 2.9f, 0.27f),
            Map(-0.75f, 2.9f, 0.27f)));
        for (int i = 1; i < 6; i++)
        {
            float t = i / 6f;
            float y = Mathf.Lerp(1.95f, 2.9f, t);
            float z = Mathf.Lerp(0.14f, 0.27f, t);
            s.Add(CineKit.Open(Map(-0.68f, y, z), Map(0.68f, y, z)));
        }

        TeaserNeonDrawing cabinet = CineKit.Drawing("Inside_Cabinet", parent, ColCyan, 0.025f, s);
        cabinet.opacity = 0f;
        CineKit.Animate(cabinet.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f), CineKit.K(11.0f, 0f), CineKit.K(12.5f, 1f), CineKit.K(15f, 1f));
    }

    private static void BuildFence(Transform parent)
    {
        const float radius = 15f;
        const float postH = 1.4f;
        const float gapWidth = 6f;

        // Centre the 6-unit road gap around the road entry angle (x ≈ 1.8, z ≈ -14.9)
        float gapCenterAngle = Mathf.Atan2(-14.89f, 1.8f); // angle in XZ where (cos, sin) = (x, z)
        float halfGapAngle = Mathf.Asin(Mathf.Clamp((gapWidth * 0.5f) / radius, 0f, 1f));
        float arcStart = gapCenterAngle + halfGapAngle;
        float arcSpan = Mathf.PI * 2f - 2f * halfGapAngle;
        int intervals = Mathf.RoundToInt((radius * arcSpan) / 2.5f);

        var fenceStrokes = new List<TeaserNeonDrawing.Stroke>();
        var wireLow = new Vector3[intervals + 1];
        var wireHigh = new Vector3[intervals + 1];

        for (int i = 0; i <= intervals; i++)
        {
            float a = arcStart + arcSpan * (i / (float)intervals);
            float x = Mathf.Cos(a) * radius;
            float z = Mathf.Sin(a) * radius;
            fenceStrokes.Add(CineKit.Open(CineKit.V(x, 0f, z), CineKit.V(x, postH, z)));
            wireLow[i] = CineKit.V(x, 0.65f, z);
            wireHigh[i] = CineKit.V(x, 1.25f, z);
        }

        fenceStrokes.Add(CineKit.Open(wireLow));
        fenceStrokes.Add(CineKit.Open(wireHigh));
        CineKit.Drawing("Fence", parent, ColIce, 0.025f, fenceStrokes);
    }

    private static void BuildTyreTracks(Transform parent)
    {
        Vector3[] ctrl =
        {
            CineKit.V(8.0f, 0.03f, -90f),
            CineKit.V(6.8f, 0.03f, -72f),
            CineKit.V(4.6f, 0.03f, -54f),
            CineKit.V(5.2f, 0.03f, -38f),
            CineKit.V(2.8f, 0.03f, -24f),
            CineKit.V(1.8f, 0.03f, -15f),
            CineKit.V(1.5f, 0.03f, -8f),
            CineKit.V(1.5f, 0.03f, -3f)
        };

        Vector3[] centerLine = CineKit.Smooth(ctrl, false, 8);
        var leftTrack = new Vector3[centerLine.Length];
        var rightTrack = new Vector3[centerLine.Length];
        const float halfGauge = 0.8f; // 1.6 units apart

        for (int i = 0; i < centerLine.Length; i++)
        {
            Vector3 fwd = i == 0
                ? (centerLine[1] - centerLine[0])
                : (i == centerLine.Length - 1
                    ? (centerLine[i] - centerLine[i - 1])
                    : (centerLine[i + 1] - centerLine[i - 1]));
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            leftTrack[i] = centerLine[i] - right * halfGauge;
            rightTrack[i] = centerLine[i] + right * halfGauge;
        }

        var strokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Open(leftTrack),
            CineKit.Open(rightTrack)
        };
        CineKit.Drawing("Tyre_Tracks", parent, CineKit.C(0.25f, 0.55f, 0.9f), 0.03f, strokes);
    }

    private static void AddBoxEdges(List<TeaserNeonDrawing.Stroke> list, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        float x0 = center.x - h.x, x1 = center.x + h.x;
        float y0 = center.y - h.y, y1 = center.y + h.y;
        float z0 = center.z - h.z, z1 = center.z + h.z;

        list.Add(CineKit.Closed(CineKit.V(x0, y0, z0), CineKit.V(x1, y0, z0), CineKit.V(x1, y0, z1), CineKit.V(x0, y0, z1)));
        list.Add(CineKit.Closed(CineKit.V(x0, y1, z0), CineKit.V(x1, y1, z0), CineKit.V(x1, y1, z1), CineKit.V(x0, y1, z1)));
        list.Add(CineKit.Open(CineKit.V(x0, y0, z0), CineKit.V(x0, y1, z0)));
        list.Add(CineKit.Open(CineKit.V(x1, y0, z0), CineKit.V(x1, y1, z0)));
        list.Add(CineKit.Open(CineKit.V(x1, y0, z1), CineKit.V(x1, y1, z1)));
        list.Add(CineKit.Open(CineKit.V(x0, y0, z1), CineKit.V(x0, y1, z1)));
    }

    // ------------------------------------------------------------------
    // WEATHER (Snow_01, Snow_02, Snow_03, Snow_Far, Wind_A, Wind_B)
    // ------------------------------------------------------------------
    private static void BuildWeather(Transform parent)
    {
        var snowRnd = new System.Random(21);

        // Snow_01: 160 flakes 3..15 units ahead of CM_01's end position (-56) so no flake clips the lens during push
        MakeShotSnow(
            "Snow_01", parent, snowRnd, 160,
            CineKit.V(0f, 3.1f, -56f),
            (CineKit.V(0f, 2.5f, 0f) - CineKit.V(0f, 3.1f, -56f)).normalized,
            3f, 15f, 11f, -1f, 9f, 0.03f, 0.065f, 0.018f,
            0f, 6f, false);

        // Snow_02: 160 flakes 3..12 units ahead of CM_02's end position (6..11 s)
        Vector3 cm02Ref = CineKit.V(11f, 4.0f, -23.5f);
        Vector3 cm02Fwd = (CineKit.V(-0.5f, 3.8f, 0f) - cm02Ref).normalized;
        MakeShotSnow(
            "Snow_02", parent, snowRnd, 160,
            cm02Ref, cm02Fwd,
            3f, 12f, 10f, -1.5f, 9f, 0.03f, 0.065f, 0.018f,
            6f, 11f, false);

        // Snow_03: 160 flakes ahead of CM_03 (11..15 s), clamped strictly outside the front wall (Z <= -2.65)
        var snow03Strokes = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 160; i++)
        {
            float x = CineKit.R(snowRnd, -6.5f, 3.0f);
            float y = CineKit.R(snowRnd, -0.5f, 7.5f);
            float z = CineKit.R(snowRnd, -8.5f, -2.65f);
            float r = CineKit.R(snowRnd, 0.02f, 0.05f);
            snow03Strokes.Add(CineKit.Closed(
                CineKit.V(x, y + r, z),
                CineKit.V(x + r * 0.6f, y, z),
                CineKit.V(x, y - r, z),
                CineKit.V(x - r * 0.6f, y, z)));
        }
        TeaserNeonDrawing snow03 = CineKit.Drawing("Snow_03", parent, ColIce, 0.018f, snow03Strokes);
        snow03.opacity = 0f;
        CineKit.Animate(snow03.gameObject, typeof(Transform), "localPosition.y",
            CineKit.K(0f, 3f), CineKit.K(11f, 3f), CineKit.K(15f, -3f));
        CineKit.AddCurve(snow03.gameObject, typeof(Transform), "localPosition.x",
            CineKit.K(0f, 1f), CineKit.K(11f, 1f), CineKit.K(15f, -1f));
        CineKit.AddCurve(snow03.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f), CineKit.K(10.95f, 0f), CineKit.K(11.05f, 0.85f),
            CineKit.K(13.8f, 0.85f), CineKit.K(14.5f, 0.15f), CineKit.K(15f, 0f));

        // Snow_Far: 300 smaller flakes spread over the whole plain, falling slowly for the whole film
        var farStrokes = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 300; i++)
        {
            float x = CineKit.R(snowRnd, -65f, 65f);
            float y = CineKit.R(snowRnd, 0.5f, 24f);
            float z = CineKit.R(snowRnd, -58f, 45f);
            if (Mathf.Abs(x) < 5f && z > -3f && z < 3f && y < 4f) z -= 8f; // keep outside lab interior
            float r = CineKit.R(snowRnd, 0.05f, 0.11f);
            farStrokes.Add(CineKit.Closed(
                CineKit.V(x, y + r, z),
                CineKit.V(x + r * 0.6f, y, z),
                CineKit.V(x, y - r, z),
                CineKit.V(x - r * 0.6f, y, z)));
        }
        TeaserNeonDrawing snowFar = CineKit.Drawing("Snow_Far", parent, CineKit.C(0.75f, 1.4f, 2.1f), 0.022f, farStrokes);
        CineKit.Animate(snowFar.gameObject, typeof(Transform), "localPosition.y",
            CineKit.K(0f, 5f), CineKit.K(15f, -4f));
        CineKit.AddCurve(snowFar.gameObject, typeof(Transform), "localPosition.x",
            CineKit.K(0f, 3f), CineKit.K(15f, -3f));

        // Wind: 2 wind streak drawings (like teaser's MakeWind), right to left, during shots 1 and 2 only
        MakeWind("Wind_A", parent, 3, 26, -54f, -18f, 0.6f, 8.5f, 26f, 0.0f, 6.1f, 32f);
        MakeWind("Wind_B", parent, 11, 22, -20f, 3f, 0.5f, 6.5f, 16f, 5.9f, 11.0f, 20f);
    }

    private static void MakeShotSnow(
        string name, Transform parent, System.Random rnd, int count,
        Vector3 camMid, Vector3 camFwd,
        float minDepth, float maxDepth, float halfSpreadX, float minLocalY, float maxLocalY,
        float minR, float maxR, float width,
        float tStart, float tEnd, bool fadeInStart)
    {
        Vector3 right = Vector3.Cross(Vector3.up, camFwd).normalized;
        Vector3 up = Vector3.Cross(camFwd, right).normalized;

        var strokes = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < count; i++)
        {
            float d = CineKit.R(rnd, minDepth, maxDepth);
            float sx = CineKit.R(rnd, -halfSpreadX, halfSpreadX);
            float sy = CineKit.R(rnd, minLocalY, maxLocalY);
            Vector3 p = camMid + camFwd * d + right * sx + Vector3.up * sy;
            float r = CineKit.R(rnd, minR, maxR);
            strokes.Add(CineKit.Closed(
                p + up * r,
                p + right * (r * 0.6f),
                p - up * r,
                p - right * (r * 0.6f)));
        }

        TeaserNeonDrawing flakes = CineKit.Drawing(name, parent, ColIce, width, strokes);
        CineKit.Animate(flakes.gameObject, typeof(Transform), "localPosition.y",
            CineKit.K(0f, 3f), CineKit.K(tStart, 3f), CineKit.K(tEnd, -3f), CineKit.K(15f, -3f));
        CineKit.AddCurve(flakes.gameObject, typeof(Transform), "localPosition.x",
            CineKit.K(0f, 1f), CineKit.K(tStart, 1f), CineKit.K(tEnd, -1f), CineKit.K(15f, -1f));

        if (tStart <= 0.01f && !fadeInStart)
        {
            CineKit.AddCurve(flakes.gameObject, typeof(TeaserNeonDrawing), "opacity",
                CineKit.K(0f, 1f), CineKit.K(tEnd - 0.04f, 1f), CineKit.K(tEnd + 0.04f, 0f), CineKit.K(15f, 0f));
        }
        else
        {
            flakes.opacity = 0f;
            CineKit.AddCurve(flakes.gameObject, typeof(TeaserNeonDrawing), "opacity",
                CineKit.K(0f, 0f),
                CineKit.K(tStart - 0.04f, 0f), CineKit.K(tStart + 0.04f, 1f),
                CineKit.K(tEnd - 0.04f, 1f), CineKit.K(tEnd + 0.04f, 0f),
                CineKit.K(15f, 0f));
        }
    }

    private static void MakeWind(
        string name, Transform parent, int seed, int count,
        float zMin, float zMax, float yMin, float yMax, float xHalf,
        float t0, float t1, float travelHalf)
    {
        var rnd = new System.Random(seed);
        var s = new List<TeaserNeonDrawing.Stroke>();

        for (int i = 0; i < count; i++)
        {
            float x = CineKit.R(rnd, -xHalf, xHalf);
            float y = CineKit.R(rnd, yMin, yMax);
            float z = CineKit.R(rnd, zMin, zMax);
            float len = CineKit.R(rnd, 3.5f, 9.0f);
            const int n = 8;
            var pts = new Vector3[n];
            for (int k = 0; k < n; k++)
                pts[k] = CineKit.V(x + len * k / (n - 1), y + Mathf.Sin(k * 0.9f + i) * 0.14f, z);
            s.Add(CineKit.Open(pts));
        }

        for (int i = 0; i < 12; i++)
        {
            float x = CineKit.R(rnd, -xHalf, xHalf);
            float y = CineKit.R(rnd, yMin, yMax);
            float z = CineKit.R(rnd, zMin, zMax);
            float sz = CineKit.R(rnd, 0.10f, 0.22f);
            s.Add(CineKit.Closed(
                CineKit.V(x, y, z),
                CineKit.V(x + sz, y + sz * 0.4f, z),
                CineKit.V(x + sz * 0.3f, y + sz * 1.1f, z)));
        }

        TeaserNeonDrawing wind = CineKit.Drawing(name, parent, CineKit.C(1.1f, 2.0f, 2.8f), 0.025f, s);
        CineKit.Animate(wind.gameObject, typeof(Transform), "localPosition.x",
            CineKit.K(0f, travelHalf), CineKit.K(t0, travelHalf), CineKit.K(t1, -travelHalf), CineKit.K(15f, -travelHalf));

        if (t0 <= 0.05f)
        {
            CineKit.AddCurve(wind.gameObject, typeof(TeaserNeonDrawing), "opacity",
                CineKit.K(0f, 0.85f), CineKit.K(t1 - 0.5f, 0.85f), CineKit.K(t1, 0f), CineKit.K(15f, 0f));
        }
        else
        {
            wind.opacity = 0f;
            CineKit.AddCurve(wind.gameObject, typeof(TeaserNeonDrawing), "opacity",
                CineKit.K(0f, 0f), CineKit.K(t0, 0f), CineKit.K(t0 + 0.5f, 0.85f),
                CineKit.K(t1 - 0.5f, 0.85f), CineKit.K(t1, 0f), CineKit.K(15f, 0f));
        }
    }

    // ------------------------------------------------------------------
    // FADE (Fade_Black overlay: 1 -> 0 by 1.5 s, 0 -> 1 from 14.6 to 15.0 s)
    // ------------------------------------------------------------------
    private static void BuildFade()
    {
        CanvasGroup fade = CineKit.Flash("Fade_Black", Color.black);
        fade.alpha = 1f;
        CineKit.Animate(fade.gameObject, typeof(CanvasGroup), "m_Alpha",
            CineKit.K(0f, 1f),
            CineKit.K(1.5f, 0f),
            CineKit.K(14.6f, 0f),
            CineKit.K(15.0f, 1f));
    }
}
#endif
