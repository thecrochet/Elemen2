#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Tools > EKA-87 > Build Ending (30 s).
// Says what it will create and ASKS FIRST. It only makes NEW files in a NEW folder
// (Assets/Cinematics/Ending, or Ending_2... if that one exists) and never replaces anything.
//
// The film, second by second (all times are Timeline seconds):
//    0- 2  Dawn      white flash fades out over the fallen cabinet and ash-coloured grid
//    2- 8  Dawn      wide low push-in; the sun rises, the grid warms from ash to dawn green (silence)
//    8-15  Regrowth  grass reveals, vines climb the fallen cabinet, a sapling grows behind it, flowers pop
//   15-22  Squirrel  ground-level shot; a squirrel hops in from the right and sniffs the low screen three times
//   22-25  Wake      screen flickers white then cyan; camera shakes; the squirrel jumps back then settles
//   25-30  End       wide shot; THANK YOU / FOR PLAYING draws on the back wall, AGAIN? blinks, tail sways
public static class EKA87EndingBuilder
{
    private const double Length = 30.0;
    private const float EndTime = 30f;

    // World X of Squirrel_Root at the sniff spot (nose is 0.51 left of root at scale 0.85).
    // Screen low-right corner lands at (-2.93, 0.39, 0.14); root at -2.35 puts the nose at (-2.86, 0.34, -0.4),
    // about 0.1 in front of the screen's low end.
    private const float SniffX = -2.35f;

    [MenuItem("Tools/EKA-87/Build Ending (30 s)")]
    private static void Build()
    {
        string folder = CineKit.FreeFolder("Ending");
        bool ok = EditorUtility.DisplayDialog(
            "EKA-87 Ending (30 s)",
            "This will create, in the NEW folder " + folder + ":\n\n" +
            "- a new scene EKA87_Ending\n" +
            "- a Timeline (30 s) with one animation track per object and 5 camera shots\n" +
            "- 1 line material and 1 Bloom volume profile\n\n" +
            "In the scene: camera, 5 Cinemachine cameras, white flash, grid, horizon and sun, fallen cabinet, grass, vines, sapling, flowers, squirrel and the end text.\n\n" +
            "Your existing scenes and assets are not changed.",
            "Create",
            "Cancel");
        if (!ok) return;

        if (!CineKit.Begin(folder, Length, "Ending")) return;

        BuildCameras();
        BuildFlash();
        BuildGrid();
        BuildHorizonAndSun();
        BuildCabinet();
        BuildNature();
        BuildSquirrel();
        BuildEndText();

        CineKit.Finish("EKA87_Ending");
    }

    // ------------------------------------------------------------------
    // CAMERAS (all FOV 40, Cut blends)
    // ------------------------------------------------------------------
    private static void BuildCameras()
    {
        CinemachineCamera c1 = CineKit.ShotCamera(
            "CM_01_Dawn",
            CineKit.V(2f, 1.2f, -12f), CineKit.V(1.2f, 1.4f, -9.5f),
            CineKit.V(-1.5f, 1.2f, 2f), CineKit.V(-1.5f, 1.3f, 2f));
        CineKit.Animate(c1.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(8f, 1f), CineKit.K(EndTime, 1f));

        CinemachineCamera c2 = CineKit.ShotCamera(
            "CM_02_Regrowth",
            CineKit.V(3f, 2.2f, -7.5f), CineKit.V(1.5f, 2.0f, -5.8f),
            CineKit.V(-1.5f, 1.2f, 0f), CineKit.V(-2f, 1.1f, 0f));
        CineKit.Animate(c2.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(8f, 0f), CineKit.K(15f, 1f), CineKit.K(EndTime, 1f));

        CinemachineCamera c3 = CineKit.ShotCamera(
            "CM_03_Squirrel",
            CineKit.V(0.5f, 0.45f, -4.2f), CineKit.V(-0.8f, 0.5f, -3.4f),
            CineKit.V(-1f, 0.4f, -0.3f), CineKit.V(-2.8f, 0.5f, -0.3f));
        CineKit.Animate(c3.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(15f, 0f), CineKit.K(22f, 1f), CineKit.K(EndTime, 1f));

        CinemachineCamera c4 = CineKit.ShotCamera(
            "CM_04_Wake",
            CineKit.V(-1.6f, 0.7f, -3.2f), CineKit.V(-1.9f, 0.8f, -3.0f),
            CineKit.V(-3.0f, 0.7f, -0.2f), CineKit.V(-3.1f, 0.8f, -0.2f));
        CineKit.Animate(c4.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(22f, 0f), CineKit.K(25f, 1f), CineKit.K(EndTime, 1f));
        CineKit.AddCurve(c4.gameObject, typeof(TeaserCameraMove), "shake",
            CineKit.K(0f, 0f), CineKit.K(22.25f, 0f), CineKit.K(22.3f, 0.35f),
            CineKit.K(22.6f, 0.35f), CineKit.K(22.7f, 0f), CineKit.K(EndTime, 0f));

        // Slightly lower and further back than (0, 3.6, -9.5) so the squirrel on the floor (Y = 0),
        // the fallen cabinet, and the back-wall text (Y = 3.6..7.15) all stay cleanly inside the frame.
        CinemachineCamera c5 = CineKit.ShotCamera(
            "CM_05_End",
            CineKit.V(0f, 2.7f, -10.5f), CineKit.V(0f, 2.8f, -9.8f),
            CineKit.V(-0.5f, 3.2f, 8f), CineKit.V(-0.5f, 3.3f, 8f));
        CineKit.Animate(c5.gameObject, typeof(TeaserCameraMove), "progress",
            CineKit.K(0f, 0f), CineKit.K(25f, 0f), CineKit.K(EndTime, 1f));

        CineKit.Shot(c1, 0.0, 8.0, "01 Dawn");
        CineKit.Shot(c2, 8.0, 7.0, "02 Regrowth");
        CineKit.Shot(c3, 15.0, 7.0, "03 Squirrel");
        CineKit.Shot(c4, 22.0, 3.0, "04 Wake");
        CineKit.Shot(c5, 25.0, 5.0, "05 End");
    }

    // ------------------------------------------------------------------
    // WHITE FLASH (0 to 2 s)
    // ------------------------------------------------------------------
    private static void BuildFlash()
    {
        CanvasGroup flash = CineKit.Flash("Flash_White", Color.white);
        flash.alpha = 1f;
        CineKit.Animate(flash.gameObject, typeof(CanvasGroup), "m_Alpha",
            CineKit.K(0f, 1f), CineKit.K(0.6f, 1f), CineKit.K(2.0f, 0f), CineKit.K(EndTime, 0f));
    }

    // ------------------------------------------------------------------
    // GRID, HORIZON & SUN
    // ------------------------------------------------------------------
    private static void BuildGrid()
    {
        var strokes = new List<TeaserNeonDrawing.Stroke>();
        for (int x = -14; x <= 14; x++) strokes.Add(CineKit.Open(CineKit.V(x, 0f, -10f), CineKit.V(x, 0f, 14f)));
        for (int z = -10; z <= 14; z++) strokes.Add(CineKit.Open(CineKit.V(-14f, 0f, z), CineKit.V(14f, 0f, z)));
        // Back wall grid at Z = 8 (same as the teaser, backdrop for the end text)
        for (int x = -14; x <= 14; x += 2) strokes.Add(CineKit.Open(CineKit.V(x, 0f, 8f), CineKit.V(x, 9f, 8f)));
        for (int y = 1; y <= 9; y += 2) strokes.Add(CineKit.Open(CineKit.V(-14f, y, 8f), CineKit.V(14f, y, 8f)));

        // 0 = dark ash, 1 = dawn green, 2 = title cyan
        TeaserNeonDrawing grid = CineKit.Drawing("Grid", null, CineKit.C(0.02f, 0.04f, 0.08f), 0.02f, strokes,
            CineKit.C(0.02f, 0.04f, 0.08f),
            CineKit.C(0.05f, 0.6f, 0.12f),
            CineKit.C(0.03f, 0.7f, 1f));
        CineKit.Animate(grid.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(3f, 0f), CineKit.K(7f, 1f),
            CineKit.K(24.8f, 1f), CineKit.K(26f, 2f), CineKit.K(EndTime, 2f));
    }

    private static void BuildHorizonAndSun()
    {
        var horizonStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Open(CineKit.V(-22f, 0f, 13f), CineKit.V(22f, 0f, 13f))
        };
        TeaserNeonDrawing horizon = CineKit.Drawing("Horizon", null, CineKit.C(0.05f, 0.06f, 0.1f), 0.03f, horizonStrokes,
            CineKit.C(0.05f, 0.06f, 0.1f),
            CineKit.C(1.1f, 0.6f, 0.2f));
        CineKit.Animate(horizon.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(2.5f, 0f), CineKit.K(7.5f, 1f), CineKit.K(EndTime, 1f));

        // Half-circle sun (radius 2.2) centred at (4, 0, 13.5) with short dawn rays
        var sunStrokes = new List<TeaserNeonDrawing.Stroke>();
        const int arcSegs = 32;
        var arc = new Vector3[arcSegs + 1];
        for (int i = 0; i <= arcSegs; i++)
        {
            float a = i / (float)arcSegs * Mathf.PI;
            arc[i] = CineKit.V(Mathf.Cos(a) * 2.2f, Mathf.Sin(a) * 2.2f, 0f);
        }
        sunStrokes.Add(CineKit.Open(arc));

        float[] rayAngles = { 18f, 42f, 66f, 90f, 114f, 138f, 162f };
        for (int i = 0; i < rayAngles.Length; i++)
        {
            float rad = rayAngles[i] * Mathf.Deg2Rad;
            Vector3 dir = CineKit.V(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            float outer = (i % 2 == 0) ? 3.1f : 3.45f;
            sunStrokes.Add(CineKit.Open(dir * 2.55f, dir * outer));
        }

        TeaserNeonDrawing sun = CineKit.Drawing("Sun", null, CineKit.C(3f, 1.6f, 0.4f), 0.05f, sunStrokes);
        sun.transform.position = CineKit.V(4f, 0f, 13.5f);

        TeaserGrow grow = sun.gameObject.AddComponent<TeaserGrow>();
        grow.startScale = CineKit.V(1f, 0.05f, 1f);
        grow.endScale = CineKit.V(1f, 1f, 1f);
        grow.progress = 0f;

        CineKit.Animate(sun.gameObject, typeof(TeaserGrow), "progress",
            CineKit.K(0f, 0f), CineKit.K(2.5f, 0f), CineKit.K(7.5f, 1f), CineKit.K(EndTime, 1f));
        CineKit.AddCurve(sun.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f), CineKit.K(2.3f, 0f), CineKit.K(3.0f, 1f), CineKit.K(EndTime, 1f));
    }

    // ------------------------------------------------------------------
    // FALLEN ARCADE CABINET (exact teaser geometry, already at Z = 86)
    // ------------------------------------------------------------------
    private static void BuildCabinet()
    {
        GameObject rootGo = new GameObject("Cabinet_Root");
        rootGo.transform.position = CineKit.V(-1f, 0f, 0f);
        rootGo.transform.localEulerAngles = CineKit.V(0f, 0f, 86f);
        Transform root = rootGo.transform;

        var s = new List<TeaserNeonDrawing.Stroke>();
        Vector2[] side =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1.45f), new Vector2(-0.3f, 1.6f), new Vector2(0.15f, 1.85f),
            new Vector2(0.3f, 3.0f), new Vector2(0f, 3.1f), new Vector2(0f, 3.6f), new Vector2(1.2f, 3.6f), new Vector2(1.2f, 0f)
        };
        foreach (float x in new[] { -1f, 1f })
        {
            var pts = new Vector3[side.Length];
            for (int i = 0; i < side.Length; i++) pts[i] = CineKit.V(x, side[i].y, side[i].x);
            s.Add(CineKit.Closed(pts));
        }
        for (int i = 0; i < side.Length; i++)
            s.Add(CineKit.Open(CineKit.V(-1f, side[i].y, side[i].x), CineKit.V(1f, side[i].y, side[i].x)));
        s.Add(CineKit.Closed(CineKit.V(-0.4f, 0.3f, 0f), CineKit.V(0.4f, 0.3f, 0f), CineKit.V(0.4f, 1.1f, 0f), CineKit.V(-0.4f, 1.1f, 0f)));
        s.Add(CineKit.Open(CineKit.V(-0.5f, 1.72f, -0.08f), CineKit.V(-0.5f, 2.0f, -0.12f)));
        s.Add(CineKit.Open(CineKit.V(0.5f, 1.72f, -0.08f), CineKit.V(0.5f, 2.0f, -0.12f)));
        s.Add(CineKit.Closed(CineKit.Circle(CineKit.V(0f, 3.6f, 0.6f), 0.3f, Vector3.right, Vector3.forward)));

        // Old and dead: dim pale cyan, no topple animation
        TeaserNeonDrawing body = CineKit.Drawing("Cabinet", root, CineKit.C(0.08f, 0.6f, 0.8f), 0.035f, s);
        body.transform.localPosition = CineKit.V(1f, 0f, 0f);

        var screen = new List<TeaserNeonDrawing.Stroke>
        {
            CineKit.Closed(
                CineKit.V(-0.75f, 1.95f, 0.14f), CineKit.V(0.75f, 1.95f, 0.14f),
                CineKit.V(0.75f, 2.9f, 0.27f), CineKit.V(-0.75f, 2.9f, 0.27f))
        };
        for (int i = 1; i < 7; i++)
        {
            float t = i / 7f;
            float y = Mathf.Lerp(1.95f, 2.9f, t);
            float z = Mathf.Lerp(0.14f, 0.27f, t);
            screen.Add(CineKit.Open(CineKit.V(-0.68f, y, z), CineKit.V(0.68f, y, z)));
        }

        // 0 = off, 1 = wake white, 2 = cyan
        TeaserNeonDrawing glow = CineKit.Drawing("Cabinet_Screen", root, CineKit.C(0.02f, 0.05f, 0.08f), 0.03f, screen,
            CineKit.C(0.02f, 0.05f, 0.08f),
            CineKit.C(2.5f, 2.8f, 3f),
            CineKit.C(0.4f, 2.2f, 3f));
        glow.transform.localPosition = CineKit.V(1f, 0f, 0f);
        CineKit.Animate(glow.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f), CineKit.K(22.0f, 0f),
            CineKit.K(22.12f, 1f), CineKit.K(22.28f, 0.1f), CineKit.K(22.50f, 0.9f), CineKit.K(22.68f, 0.2f), CineKit.K(22.9f, 1f),
            CineKit.K(EndTime, 1f));
        CineKit.AddCurve(glow.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            CineKit.K(0f, 0f), CineKit.K(22.0f, 0f), CineKit.K(22.1f, 1f), CineKit.K(23.5f, 2f), CineKit.K(EndTime, 2f));
    }

    // ------------------------------------------------------------------
    // NATURE (8 to 15 s): Grass, Vines, Sapling, Flowers
    // ------------------------------------------------------------------
    private static void BuildNature()
    {
        Color natureGreen = CineKit.C(0.1f, 2.2f, 0.3f);
        var rnd = new System.Random(7);

        // 1. Grass: 90 blades, seed 7, clear strip Z -0.8 to -0.1 for the squirrel's path
        var blades = new List<TeaserNeonDrawing.Stroke>(90);
        int guard = 0;
        while (blades.Count < 90 && guard < 1000)
        {
            guard++;
            float x = CineKit.R(rnd, -9f, 9f);
            float z = CineKit.R(rnd, -3f, 3.5f);
            float h = CineKit.R(rnd, 0.18f, 0.55f);
            // Leave squirrel path clear (and keep the sniff spot uncluttered)
            if (x >= -3.1f && x <= 6.2f && z >= -0.85f && z <= -0.05f) continue;
            // Avoid blades sticking straight up through the fallen cabinet's main body
            if (x >= -4.5f && x <= -1.0f && z >= -0.1f && z <= 1.2f) continue;

            blades.Add(CineKit.Open(
                CineKit.V(x, 0f, z),
                CineKit.V(x + CineKit.R(rnd, -0.08f, 0.08f), h * 0.55f, z),
                CineKit.V(x + CineKit.R(rnd, -0.18f, 0.18f), h, z)));
        }
        TeaserNeonDrawing grass = CineKit.Drawing("Grass", null, natureGreen, 0.03f, blades);
        CineKit.Animate(grass.gameObject, typeof(TeaserNeonDrawing), "reveal",
            CineKit.K(0f, 0f), CineKit.K(8.3f, 0f), CineKit.K(11.5f, 1f), CineKit.K(EndTime, 1f));

        // 2. Vines: 4 vines climbing from the floor onto the fallen cabinet's top edge (X -4.6 to -1, Y ~2.0..2.25)
        var vineStrokes = new List<TeaserNeonDrawing.Stroke>();
        Vector3[][] vinePaths =
        {
            // Right end of fallen cabinet -> climbs front face -> creeps left along top edge
            new[]
            {
                CineKit.V(-1.15f, 0f, -0.08f), CineKit.V(-1.02f, 0.65f, -0.10f), CineKit.V(-1.12f, 1.35f, -0.06f),
                CineKit.V(-0.96f, 2.02f, 0.02f), CineKit.V(-1.55f, 2.08f, 0.12f), CineKit.V(-2.20f, 2.13f, 0.25f)
            },
            // Back of cabinet -> climbs over top -> drapes along upper middle
            new[]
            {
                CineKit.V(-1.95f, 0f, 1.28f), CineKit.V(-2.08f, 0.72f, 1.24f), CineKit.V(-1.92f, 1.48f, 1.22f),
                CineKit.V(-2.05f, 2.12f, 1.05f), CineKit.V(-2.55f, 2.16f, 0.55f), CineKit.V(-3.10f, 2.19f, 0.22f)
            },
            // Left of screen -> climbs front face -> drapes right along top edge
            new[]
            {
                CineKit.V(-3.95f, 0f, -0.05f), CineKit.V(-4.10f, 0.68f, -0.04f), CineKit.V(-3.92f, 1.45f, 0.04f),
                CineKit.V(-4.00f, 2.24f, 0.14f), CineKit.V(-3.35f, 2.20f, 0.30f), CineKit.V(-2.75f, 2.16f, 0.45f)
            },
            // Far left end cap -> climbs end -> curls along back top edge
            new[]
            {
                CineKit.V(-4.65f, 0f, 0.65f), CineKit.V(-4.68f, 0.75f, 0.58f), CineKit.V(-4.56f, 1.55f, 0.66f),
                CineKit.V(-4.48f, 2.26f, 0.60f), CineKit.V(-3.90f, 2.24f, 0.85f), CineKit.V(-3.30f, 2.18f, 0.98f)
            }
        };

        for (int v = 0; v < vinePaths.Length; v++)
        {
            Vector3[] smooth = CineKit.Smooth(vinePaths[v], false, 5);
            vineStrokes.Add(CineKit.Open(smooth));

            for (int k = 3; k < smooth.Length - 2; k += 4)
            {
                Vector3 b = smooth[k];
                Vector3 tangent = (smooth[k + 1] - smooth[k - 1]).normalized;
                Vector3 sideDir = Vector3.Cross(tangent, Vector3.forward);
                if (sideDir.sqrMagnitude < 0.01f) sideDir = Vector3.right;
                sideDir.Normalize();
                float side = (k % 8 == 3) ? 1f : -1f;
                float sz = CineKit.R(rnd, 0.13f, 0.23f);

                vineStrokes.Add(CineKit.Closed(
                    b,
                    b + sideDir * (side * sz * 0.85f) + tangent * (sz * 0.45f),
                    b + sideDir * (side * sz * 1.55f) + tangent * (sz * 0.15f),
                    b + sideDir * (side * sz * 0.85f) - tangent * (sz * 0.12f)));
            }
        }
        TeaserNeonDrawing vines = CineKit.Drawing("Vines", null, natureGreen, 0.03f, vineStrokes);
        CineKit.Animate(vines.gameObject, typeof(TeaserNeonDrawing), "reveal",
            CineKit.K(0f, 0f), CineKit.K(9.0f, 0f), CineKit.K(13.5f, 1f), CineKit.K(EndTime, 1f));

        // 3. Sapling: small tree behind the cabinet at (-5.5, 0, 2.5), ~2.2 tall
        var saplingStrokes = new List<TeaserNeonDrawing.Stroke>
        {
            // Main trunk
            CineKit.Open(CineKit.Smooth(new[]
            {
                CineKit.V(0f, 0f, 0f), CineKit.V(-0.05f, 0.55f, 0f),
                CineKit.V(0.06f, 1.25f, 0f), CineKit.V(0.02f, 1.85f, 0f)
            }, false, 5)),
            // Branch 1 (left low)
            CineKit.Open(CineKit.Smooth(new[]
            {
                CineKit.V(-0.02f, 0.85f, 0f), CineKit.V(-0.35f, 1.12f, 0.04f), CineKit.V(-0.68f, 1.32f, 0.06f)
            }, false, 4)),
            // Branch 2 (right mid)
            CineKit.Open(CineKit.Smooth(new[]
            {
                CineKit.V(0.05f, 1.08f, 0f), CineKit.V(0.38f, 1.32f, -0.05f), CineKit.V(0.70f, 1.55f, -0.06f)
            }, false, 4)),
            // Branch 3 (left upper)
            CineKit.Open(CineKit.Smooth(new[]
            {
                CineKit.V(0.04f, 1.45f, 0f), CineKit.V(-0.26f, 1.72f, -0.04f), CineKit.V(-0.48f, 1.92f, -0.05f)
            }, false, 4)),
            // Branch 4 (right upper)
            CineKit.Open(CineKit.Smooth(new[]
            {
                CineKit.V(0.03f, 1.58f, 0f), CineKit.V(0.28f, 1.82f, 0.05f), CineKit.V(0.45f, 1.98f, 0.06f)
            }, false, 4))
        };

        // Leaf clusters as closed organic shapes around each branch tip and crown
        AddLeafCluster(saplingStrokes, CineKit.V(0.02f, 2.04f, 0f), 0.34f, 0.22f);
        AddLeafCluster(saplingStrokes, CineKit.V(-0.74f, 1.38f, 0.06f), 0.28f, 0.18f);
        AddLeafCluster(saplingStrokes, CineKit.V(0.76f, 1.62f, -0.06f), 0.30f, 0.19f);
        AddLeafCluster(saplingStrokes, CineKit.V(-0.54f, 1.98f, -0.05f), 0.25f, 0.17f);
        AddLeafCluster(saplingStrokes, CineKit.V(0.50f, 2.02f, 0.06f), 0.24f, 0.16f);

        TeaserNeonDrawing sapling = CineKit.Drawing("Sapling", null, natureGreen, 0.035f, saplingStrokes);
        sapling.transform.position = CineKit.V(-5.5f, 0f, 2.5f);

        TeaserGrow saplingGrow = sapling.gameObject.AddComponent<TeaserGrow>();
        saplingGrow.startScale = CineKit.V(0.05f, 0.05f, 1f);
        saplingGrow.endScale = CineKit.V(1f, 1f, 1f);
        saplingGrow.progress = 0f;

        CineKit.Animate(sapling.gameObject, typeof(TeaserGrow), "progress",
            CineKit.K(0f, 0f), CineKit.K(10f, 0f), CineKit.K(14f, 1f), CineKit.K(EndTime, 1f));
        CineKit.AddCurve(sapling.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f), CineKit.K(9.9f, 0f), CineKit.K(10.2f, 1f), CineKit.K(EndTime, 1f));

        // 4. Flowers: 8 small flowers (5 closed petals around a centre) popping 12.0 to 14.5
        GameObject flowersParent = new GameObject("Flowers");
        Color[] flowerColors =
        {
            CineKit.C(2.6f, 0.6f, 1.4f),  // soft pink
            CineKit.C(3.0f, 2.4f, 0.3f),  // yellow
            CineKit.C(2.8f, 2.9f, 3.0f)   // white
        };
        Vector3[] flowerSpots =
        {
            CineKit.V(1.4f, 0f, -1.6f),
            CineKit.V(-0.4f, 0f, -1.4f),
            CineKit.V(-3.5f, 0f, -1.6f),
            CineKit.V(-4.3f, 0f, -1.1f),
            CineKit.V(2.3f, 0f, 0.8f),
            CineKit.V(-0.3f, 0f, 1.4f),
            CineKit.V(-4.8f, 0f, 1.3f),
            CineKit.V(0.6f, 0f, -2.2f)
        };

        for (int i = 0; i < flowerSpots.Length; i++)
        {
            float stemH = CineKit.R(rnd, 0.22f, 0.38f);
            float bend = CineKit.R(rnd, -0.05f, 0.05f);
            float radius = CineKit.R(rnd, 0.08f, 0.12f);
            Color col = flowerColors[i % flowerColors.Length];

            Vector3 head = CineKit.V(bend, stemH, 0f);
            var fStrokes = new List<TeaserNeonDrawing.Stroke>
            {
                CineKit.Open(CineKit.V(0f, 0f, 0f), CineKit.V(bend * 0.5f, stemH * 0.55f, 0f), head),
                CineKit.Closed(CineKit.Circle(head, radius * 0.24f, Vector3.right, Vector3.up, 12))
            };

            // 5 closed petals around the centre
            for (int p = 0; p < 5; p++)
            {
                float a = (p / 5f) * Mathf.PI * 2f + i * 0.3f;
                Vector3 dir = CineKit.V(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 perp = CineKit.V(-dir.y, dir.x, 0f);
                Vector3 basePt = head + dir * (radius * 0.24f);
                Vector3 tip = head + dir * radius;
                Vector3 mid = head + dir * (radius * 0.62f);
                float w = radius * 0.32f;
                fStrokes.Add(CineKit.Closed(basePt, mid + perp * w, tip, mid - perp * w));
            }

            TeaserNeonDrawing flower = CineKit.Drawing("Flower_" + (i + 1), flowersParent.transform, col, 0.022f, fStrokes);
            flower.transform.position = flowerSpots[i];

            float t0 = Mathf.Lerp(12.0f, 14.25f, i / (float)(flowerSpots.Length - 1));
            float t1 = t0 + 0.25f;
            CineKit.Animate(flower.gameObject, typeof(TeaserNeonDrawing), "reveal",
                CineKit.K(0f, 0f), CineKit.K(t0, 0f), CineKit.K(t1, 1f), CineKit.K(EndTime, 1f));
        }
    }

    private static void AddLeafCluster(List<TeaserNeonDrawing.Stroke> list, Vector3 centre, float rx, float ry)
    {
        var pts = new Vector3[10];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = i / (float)pts.Length * Mathf.PI * 2f;
            float bump = (i % 2 == 0) ? 1.0f : 0.82f;
            pts[i] = centre + CineKit.V(Mathf.Cos(a) * rx * bump, Mathf.Sin(a) * ry * bump, 0f);
        }
        list.Add(CineKit.Closed(CineKit.Smooth(pts, true, 3)));
    }

    // ------------------------------------------------------------------
    // SQUIRREL (15 to 30 s)
    // ------------------------------------------------------------------
    private static void BuildSquirrel()
    {
        Color fur = CineKit.C(2.4f, 1.1f, 0.3f);
        Color eyeCol = CineKit.C(3f, 2f, 0.8f);

        // Root carries TeaserPath (horizontal world path along Z = -0.4).
        // A child rig carries scale 0.85, hop Y arcs, and sniff Z lean-ins so TeaserPath never clobbers hop Y.
        GameObject rootGo = new GameObject("Squirrel_Root");
        TeaserPath path = rootGo.AddComponent<TeaserPath>();
        path.points = new[]
        {
            CineKit.V(7.5f, 0f, -0.4f),              // 0: offscreen right
            CineKit.V(4.5f, 0f, -0.4f),              // 1: hop 1
            CineKit.V(1.5f, 0f, -0.4f),              // 2: hop 2
            CineKit.V(SniffX, 0f, -0.4f),            // 3: sniff spot
            CineKit.V(SniffX - 0.04f, 0f, -0.4f)     // 4: sniff forward nudge (0.04 toward cabinet)
        };
        path.progress = 0f;

        GameObject rigGo = new GameObject("Squirrel_Rig");
        rigGo.transform.SetParent(rootGo.transform, false);
        rigGo.transform.localScale = CineKit.V(0.85f, 0.85f, 0.85f);

        // Body (closed, side view facing left, feet on local Y = 0, nose = first point (-0.60, 0.40))
        Vector2[] bodyPts =
        {
            new Vector2(-0.60f, 0.40f), new Vector2(-0.56f, 0.47f), new Vector2(-0.47f, 0.53f), new Vector2(-0.40f, 0.56f),
            new Vector2(-0.37f, 0.64f), new Vector2(-0.33f, 0.57f), new Vector2(-0.26f, 0.54f), new Vector2(-0.15f, 0.50f),
            new Vector2(-0.02f, 0.44f), new Vector2(0.10f, 0.36f),  new Vector2(0.17f, 0.24f),  new Vector2(0.17f, 0.10f),
            new Vector2(0.13f, 0.03f),  new Vector2(0.16f, 0.00f),  new Vector2(-0.04f, 0.00f), new Vector2(-0.03f, 0.06f),
            new Vector2(-0.10f, 0.12f), new Vector2(-0.20f, 0.12f), new Vector2(-0.24f, 0.04f), new Vector2(-0.28f, 0.00f),
            new Vector2(-0.34f, 0.00f), new Vector2(-0.33f, 0.06f), new Vector2(-0.30f, 0.14f), new Vector2(-0.34f, 0.22f),
            new Vector2(-0.42f, 0.26f), new Vector2(-0.40f, 0.31f), new Vector2(-0.46f, 0.34f), new Vector2(-0.55f, 0.36f)
        };
        TeaserNeonDrawing body = CineKit.Drawing("Squirrel_Body", rigGo.transform, fur, 0.03f,
            new List<TeaserNeonDrawing.Stroke> { CineKit.Closed(CineKit.Smooth(bodyPts, true, 6)) });

        // Tail pivot at its base (0.14, 0.10) so rotating Squirrel_Tail.Z swings from its base
        GameObject tailPivot = new GameObject("Squirrel_Tail");
        tailPivot.transform.SetParent(rigGo.transform, false);
        tailPivot.transform.localPosition = CineKit.V(0.14f, 0.10f, 0f);

        Vector2[] tailPts =
        {
            new Vector2(0.12f, 0.10f), new Vector2(0.28f, 0.06f), new Vector2(0.42f, 0.14f), new Vector2(0.50f, 0.32f),
            new Vector2(0.50f, 0.54f), new Vector2(0.43f, 0.72f), new Vector2(0.30f, 0.84f), new Vector2(0.14f, 0.86f),
            new Vector2(0.02f, 0.78f), new Vector2(0.02f, 0.68f), new Vector2(0.12f, 0.70f), new Vector2(0.22f, 0.64f),
            new Vector2(0.27f, 0.50f), new Vector2(0.24f, 0.36f), new Vector2(0.16f, 0.28f)
        };
        TeaserNeonDrawing tailDraw = CineKit.Drawing("Squirrel_Tail_Lines", tailPivot.transform, fur, 0.03f,
            new List<TeaserNeonDrawing.Stroke> { CineKit.Open(CineKit.Smooth(tailPts, false, 6)) });
        tailDraw.transform.localPosition = CineKit.V(-0.14f, -0.10f, 0f);

        // Eye: small bright closed circle at (-0.46, 0.47), radius 0.025
        TeaserNeonDrawing eye = CineKit.Drawing("Squirrel_Eye", rigGo.transform, eyeCol, 0.025f,
            new List<TeaserNeonDrawing.Stroke>
            {
                CineKit.Closed(CineKit.Circle(CineKit.V(-0.46f, 0.47f, 0f), 0.025f, Vector3.right, Vector3.up, 16))
            });

        // Hide the squirrel until Shot 3 begins at 15.0 s (keeps it out of Shot 1's wide right edge)
        Keyframe[] showKeys = { CineKit.K(0f, 0f), CineKit.K(14.95f, 0f), CineKit.K(15.05f, 1f), CineKit.K(EndTime, 1f) };
        CineKit.Animate(body.gameObject, typeof(TeaserNeonDrawing), "opacity", showKeys);
        CineKit.Animate(tailDraw.gameObject, typeof(TeaserNeonDrawing), "opacity", showKeys);
        CineKit.Animate(eye.gameObject, typeof(TeaserNeonDrawing), "opacity", showKeys);

        // Startle lands 0.35 to the right of SniffX along segment 2 -> 3 (1.5 -> SniffX)
        float startleProgress = 3f - 0.35f / (1.5f - SniffX);

        // Path progress: 6 hops from 15.05 to 17.38, 3 tiny sniff nudges (18.2..19.8), startle jump back at 22.2..22.5
        CineKit.Animate(rootGo, typeof(TeaserPath), "progress",
            CineKit.K(0f, 0f),
            CineKit.K(15.05f, 0f),
            // Hop 1 (7.5 -> 4.5) & Hop 2 (4.5 -> 1.5)
            CineKit.K(15.35f, 1f), CineKit.K(15.43f, 1f),
            CineKit.K(15.73f, 2f), CineKit.K(15.81f, 2f),
            // Hops 3 to 6 (1.5 -> SniffX, slowing as it approaches the cabinet; mid-hop in frame at 16.5 s)
            CineKit.K(16.11f, 2.30f), CineKit.K(16.19f, 2.30f),
            CineKit.K(16.49f, 2.60f), CineKit.K(16.57f, 2.60f),
            CineKit.K(16.87f, 2.83f), CineKit.K(16.95f, 2.83f),
            CineKit.K(17.25f, 3.00f),
            // Three tiny sniff nudges forward (+0.04 -> progress 4)
            CineKit.K(18.20f, 3f), CineKit.K(18.325f, 4f), CineKit.K(18.45f, 3f),
            CineKit.K(18.87f, 3f), CineKit.K(19.00f, 4f), CineKit.K(19.12f, 3f),
            CineKit.K(19.54f, 3f), CineKit.K(19.665f, 4f), CineKit.K(19.79f, 3f),
            // Startle jump back 0.35 to the right at 22.2 -> 22.5
            CineKit.K(22.20f, 3f), CineKit.K(22.50f, startleProgress), CineKit.K(EndTime, startleProgress));

        // Hop arcs (0 -> 0.25 -> 0 in 0.3 s, 6 hops) + startle jump arc (22.2 -> 22.5)
        CineKit.Animate(rigGo, typeof(Transform), "localPosition.y",
            CineKit.K(0f, 0f),
            CineKit.K(15.05f, 0f), CineKit.K(15.20f, 0.25f), CineKit.K(15.35f, 0f),
            CineKit.K(15.43f, 0f), CineKit.K(15.58f, 0.25f), CineKit.K(15.73f, 0f),
            CineKit.K(15.81f, 0f), CineKit.K(15.96f, 0.25f), CineKit.K(16.11f, 0f),
            CineKit.K(16.19f, 0f), CineKit.K(16.34f, 0.25f), CineKit.K(16.49f, 0f),
            CineKit.K(16.57f, 0f), CineKit.K(16.72f, 0.25f), CineKit.K(16.87f, 0f),
            CineKit.K(16.95f, 0f), CineKit.K(17.10f, 0.20f), CineKit.K(17.25f, 0f),
            // Startle jump arc
            CineKit.K(22.20f, 0f), CineKit.K(22.35f, 0.25f), CineKit.K(22.50f, 0f),
            CineKit.K(EndTime, 0f));

        // Sniff lean-ins: 0 -> -6 -> 0 (0.25 s each, ~0.4 s apart, centred on 19.0 s)
        CineKit.AddCurve(rigGo, typeof(Transform), "localEulerAnglesRaw.z",
            CineKit.K(0f, 0f),
            CineKit.K(18.20f, 0f), CineKit.K(18.325f, -6f), CineKit.K(18.45f, 0f),
            CineKit.K(18.87f, 0f), CineKit.K(19.00f, -6f), CineKit.K(19.12f, 0f),
            CineKit.K(19.54f, 0f), CineKit.K(19.665f, -6f), CineKit.K(19.79f, 0f),
            CineKit.K(EndTime, 0f));

        // Tail: twitches (+8, 0.2 s) between sniffs, startle shoot-up (+25 -> +5 by 23.5), slow sway (+3 to -3, 1.6 s) in End
        CineKit.Animate(tailPivot, typeof(Transform), "localEulerAnglesRaw.z",
            CineKit.K(0f, 0f),
            // Twitches between sniffs
            CineKit.K(18.56f, 0f), CineKit.K(18.66f, 8f), CineKit.K(18.76f, 0f),
            CineKit.K(19.23f, 0f), CineKit.K(19.33f, 8f), CineKit.K(19.43f, 0f),
            // Startle shoot-up & settle (negative Z opens the curled tail upward/back without crossing the ear)
            CineKit.K(22.18f, 0f), CineKit.K(22.35f, -18f), CineKit.K(23.5f, 5f),
            // Slow end sway (+3 to -3, 1.6 s period)
            CineKit.K(24.8f, 5f),
            CineKit.K(25.6f, 3f), CineKit.K(26.4f, -3f),
            CineKit.K(27.2f, 3f), CineKit.K(28.0f, -3f),
            CineKit.K(28.8f, 3f), CineKit.K(29.6f, -3f),
            CineKit.K(EndTime, 0f));
    }

    // ------------------------------------------------------------------
    // END TEXT (25 to 30 s, on the back wall at Z = 8)
    // ------------------------------------------------------------------
    private static void BuildEndText()
    {
        const float z = 8f;
        Color white = CineKit.C(2.8f, 2.9f, 3f);
        Color yellow = CineKit.C(3f, 2.6f, 0.4f);

        TeaserNeonDrawing thankYou = CineKit.Drawing("End_ThankYou", null, white, 0.09f,
            CineKit.CenteredText("THANK YOU", 0.75f, 0f, 6.4f, z));
        CineKit.Animate(thankYou.gameObject, typeof(TeaserNeonDrawing), "reveal",
            CineKit.K(0f, 0f), CineKit.K(25.3f, 0f), CineKit.K(26.6f, 1f), CineKit.K(EndTime, 1f));

        TeaserNeonDrawing forPlaying = CineKit.Drawing("End_ForPlaying", null, white, 0.09f,
            CineKit.CenteredText("FOR PLAYING", 0.75f, 0f, 5.3f, z));
        CineKit.Animate(forPlaying.gameObject, typeof(TeaserNeonDrawing), "reveal",
            CineKit.K(0f, 0f), CineKit.K(26.0f, 0f), CineKit.K(27.4f, 1f), CineKit.K(EndTime, 1f));

        TeaserNeonDrawing again = CineKit.Drawing("End_Again", null, yellow, 0.04f,
            CineKit.CenteredText("AGAIN?", 0.6f, 0f, 3.6f, z));
        // Blinks like PRESS START (0.35 s on, 0.35 s off) from 27.8 to 30, holding lit on the last frame
        CineKit.Animate(again.gameObject, typeof(TeaserNeonDrawing), "opacity",
            CineKit.K(0f, 0f),
            CineKit.K(27.80f, 0f), CineKit.K(27.85f, 1f), CineKit.K(28.20f, 1f),
            CineKit.K(28.25f, 0.1f), CineKit.K(28.60f, 0.1f),
            CineKit.K(28.65f, 1f), CineKit.K(29.00f, 1f),
            CineKit.K(29.05f, 0.1f), CineKit.K(29.40f, 0.1f),
            CineKit.K(29.45f, 1f), CineKit.K(EndTime, 1f));
    }
}
#endif
