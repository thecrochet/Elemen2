#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

// EDITOR ONLY. Tools > EKA-87 > Build Teaser (35 s).
// Says what it will create and ASKS FIRST. It only makes NEW files in a NEW folder (Assets/Teaser, or Assets/Teaser_2... if that
// one exists) and never replaces anything.
//
// The film, second by second (all times are Timeline seconds):
//    0- 5  Insert   the grid draws the lab, a neon hand drops the seed into the cabinet, the screen wakes
//    5-10  Fire     blast outside the window, shock ring over the floor, grid turns orange
//   10-15  Earth    green vines climb the cabinet, grass grows, grid turns green
//   15-19  Air      wind streaks, tilted shaky camera, the cabinet topples to the left
//   19-23  Water    everything freezes: snow, icicles, frost (near silence)
//   23-28  Spark    a water drop hits the dead screen, yellow current, the screen restarts
//   28-32  Aether   the camera dives through the glass into a purple constellation sky
//   32-35  Title    EKA-87 in its element square, the seed orbits, PRESS START blinks
public static class EKA87TeaserBuilder
{
    private const double Length = 35.0;

    private static string s_Folder;
    private static Material s_Line;
    private static TimelineAsset s_Timeline;
    private static PlayableDirector s_Director;
    private static Transform s_Root;      // the cabinet pivot: it rotates when the cabinet topples

    // The point where the water drop hits the fallen cabinet screen (computed for the 86 degree topple).
    private static readonly Vector3 Hit = new Vector3(-3.34f, 1.17f, -0.1f);

    [MenuItem("Tools/EKA-87/Build Teaser (35 s)")]
    private static void Build()
    {
        string folder = FreeFolder();
        bool ok = EditorUtility.DisplayDialog("EKA-87 Teaser (35 s)",
            "This will create, in the NEW folder " + folder + ":\n\n" +
            "- a new scene EKA87_Teaser\n" +
            "- a Timeline (35 s) with one animation track per object and 8 camera shots\n" +
            "- 1 line material and 1 Bloom volume profile\n\n" +
            "In the scene: camera, 8 Cinemachine cameras, grid, lab, window, arcade cabinet, hand, seed, blast, vines, wind, snow, spark, cosmos and the title.\n\n" +
            "Your existing scenes and assets are not changed.", "Create", "Cancel");
        if (!ok) return;

        Shader shader = Shader.Find("EKA87/NeonLine");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("EKA-87 Teaser", "Shader EKA87/NeonLine not found. Import TeaserNeonLine.shader first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        s_Folder = folder;
        AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        s_Line = new Material(shader);
        AssetDatabase.CreateAsset(s_Line, s_Folder + "/M_Teaser_NeonLine.mat");

        s_Timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(s_Timeline, s_Folder + "/EKA87_Teaser.playable");
        s_Director = new GameObject("Teaser_Director").AddComponent<PlayableDirector>();
        s_Director.playableAsset = s_Timeline;
        s_Director.extrapolationMode = DirectorWrapMode.Hold;

        BuildCameras();
        BuildVolume();
        BuildGrid();
        BuildRoom();
        BuildCabinet();
        BuildSeedAndHand();
        BuildBlast();
        BuildEarth();
        BuildAir();
        BuildWater();
        BuildSpark();
        BuildAether();
        BuildTitle();

        EditorUtility.SetDirty(s_Timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), s_Folder + "/EKA87_Teaser.unity");
        Selection.activeGameObject = s_Director.gameObject;
        Debug.Log("EKA-87 teaser built in " + s_Folder + ". Select Teaser_Director and open Window > Sequencing > Timeline.");
    }

    private static string FreeFolder()
    {
        string f = "Assets/Teaser";
        int i = 2;
        while (AssetDatabase.IsValidFolder(f)) { f = "Assets/Teaser_" + i; i++; }
        return f;
    }

    // ------------------------------------------------------------------
    // CAMERAS
    // ------------------------------------------------------------------
    private static void BuildCameras()
    {
        GameObject main = new GameObject("Main Camera");
        main.tag = "MainCamera";
        Camera cam = main.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        main.AddComponent<AudioListener>();
        CinemachineBrain brain = main.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        CinemachineCamera c1 = ShotCamera("CM_01_Insert", V(0, 2.7f, -11), V(0, 2.9f, -8.8f), V(0, 2.6f, 0), V(0, 2.8f, 0), 0, 0);
        Animate(c1.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(5, 1), K(35, 1));

        CinemachineCamera c2 = ShotCamera("CM_02_Fire", V(1.8f, 2.4f, -9.5f), V(1f, 3.4f, -13.5f), V(-1.2f, 2.4f, 2f), V(-1.4f, 2.4f, 2f), 0, 0);
        Animate(c2.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(5, 0), K(10, 1), K(35, 1));
        AddCurve(c2.gameObject, typeof(TeaserCameraMove), "shake", K(0, 0), K(5.8f, 0), K(6.3f, 1), K(8.5f, 0), K(35, 0));

        CinemachineCamera c3 = ShotCamera("CM_03_Earth", V(2.6f, 2.0f, -8.2f), V(1.2f, 2.5f, -5.6f), V(-0.4f, 2.0f, 0), V(-0.2f, 2.4f, 0), 0, 0);
        Animate(c3.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(10, 0), K(15, 1), K(35, 1));

        CinemachineCamera c4 = ShotCamera("CM_04_Air", V(4.2f, 2.6f, -8f), V(2.6f, 1.8f, -7f), V(-0.5f, 1.8f, 0), V(-2f, 1.0f, 0), 0, -12);
        Animate(c4.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(15, 0), K(19, 1), K(35, 1));
        AddCurve(c4.gameObject, typeof(TeaserCameraMove), "shake", K(0, 0), K(15, 0), K(15.5f, 0.5f), K(18.3f, 0.9f), K(18.7f, 0.2f), K(19, 0), K(35, 0));

        CinemachineCamera c5 = ShotCamera("CM_05_Water", V(1f, 1.9f, -8.5f), V(0.4f, 1.8f, -8f), V(-2f, 1.2f, 0), V(-2.4f, 1.1f, 0), 0, 0);
        Animate(c5.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(19, 0), K(23, 1), K(35, 1));

        CinemachineCamera c6 = ShotCamera("CM_06_Spark", V(-3f, 2.4f, -5.5f), V(-3.34f, 1.17f, -2.4f), V(-3.3f, 1.2f, 0.2f), V(-3.34f, 1.17f, 0.2f), 0, 0);
        Animate(c6.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(23, 0), K(28, 1), K(35, 1));

        // the dive: slow start, then it accelerates through the glass at about 29.3 s
        CinemachineCamera c7 = ShotCamera("CM_07_Aether", V(-3.34f, 1.17f, -2.4f), V(-3.34f, 1.17f, 34f), V(-3.34f, 1.17f, 0.2f), V(-3.34f, 1.6f, 60f), 0, 0);
        Animate(c7.gameObject, typeof(TeaserCameraMove), "progress", KS(0, 0, 0), KS(28, 0, 0), KS(30, 0.12f, 0.09f), KS(32, 1f, 0.9f), KS(35, 1f, 0f));

        CinemachineCamera c8 = ShotCamera("CM_08_Title", V(0, 4.3f, -7.5f), V(0, 4.4f, -6f), V(0, 4.3f, 8), V(0, 4.4f, 8), 0, 0);   // level camera: the card stays square
        Animate(c8.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(32, 0), K(35, 1));

        CinemachineTrack track = s_Timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
        s_Director.SetGenericBinding(track, brain);
        Shot(track, c1, 0, 5, "01 Insert");
        Shot(track, c2, 5, 5, "02 Fire");
        Shot(track, c3, 10, 5, "03 Earth");
        Shot(track, c4, 15, 4, "04 Air");
        Shot(track, c5, 19, 4, "05 Water");
        Shot(track, c6, 23, 5, "06 Spark");
        Shot(track, c7, 28, 4, "07 Aether");
        Shot(track, c8, 32, 3, "08 Title");
    }

    private static CinemachineCamera ShotCamera(string name, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float rollFrom, float rollTo)
    {
        GameObject go = new GameObject(name);
        CinemachineCamera vcam = go.AddComponent<CinemachineCamera>();
        vcam.Lens.FieldOfView = 40f;
        TeaserCameraMove move = go.AddComponent<TeaserCameraMove>();
        move.startPosition = from;
        move.endPosition = to;
        move.startLookAt = lookFrom;
        move.endLookAt = lookTo;
        move.startRoll = rollFrom;
        move.endRoll = rollTo;
        go.transform.position = from;
        go.transform.rotation = Quaternion.LookRotation(lookFrom - from);
        return vcam;
    }

    private static void Shot(CinemachineTrack track, CinemachineCamera cam, double start, double duration, string name)
    {
        TimelineClip clip = track.CreateClip<CinemachineShot>();
        clip.start = start;
        clip.duration = duration;
        clip.displayName = name;
        CinemachineShot shot = (CinemachineShot)clip.asset;
        shot.VirtualCamera.exposedName = GUID.Generate().ToString();
        s_Director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
    }

    private static void BuildVolume()
    {
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, s_Folder + "/EKA87_Teaser_Volume.asset");
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = 1.2f;
        bloom.threshold.value = 0.9f;
        bloom.scatter.value = 0.65f;
        AssetDatabase.AddObjectToAsset(bloom, profile);

        Volume volume = new GameObject("Teaser_Bloom").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    // ------------------------------------------------------------------
    // SHOTS 1 + 2 : THE LAB, THE HAND, THE BLAST
    // ------------------------------------------------------------------

    private static void FadeAt(TeaserNeonDrawing d, float t0, float t1)
    {
        AddCurve(d.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 1), K(t0, 1), K(t1, 0), K(35, 0));
    }

    private static void BuildGrid()
    {
        var strokes = new List<TeaserNeonDrawing.Stroke>();
        for (int x = -14; x <= 14; x++) strokes.Add(Open(V(x, 0, -10), V(x, 0, 14)));
        for (int z = -10; z <= 14; z++) strokes.Add(Open(V(-14, 0, z), V(14, 0, z)));
        for (int x = -14; x <= 14; x += 2) strokes.Add(Open(V(x, 0, 8), V(x, 9, 8)));
        for (int y = 1; y <= 9; y += 2) strokes.Add(Open(V(-14, y, 8), V(14, y, 8)));

        // 0 blue, 1 fire orange, 2 earth green, 3 air pale, 4 water ice, 5 spark dark, 6 aether purple, 7 title cyan
        TeaserNeonDrawing grid = Drawing("Grid", null, C(0.03f, 0.25f, 0.9f), 0.02f, strokes,
            C(0.03f, 0.25f, 0.9f), C(0.9f, 0.18f, 0.01f), C(0.05f, 0.7f, 0.12f), C(0.45f, 0.85f, 0.8f),
            C(0.1f, 0.45f, 1.2f), C(0.01f, 0.05f, 0.2f), C(0.5f, 0.1f, 1f), C(0.03f, 0.7f, 1f));
        Animate(grid.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(2.5f, 1), K(35, 1));
        AddCurve(grid.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            K(0, 0), K(5.6f, 0), K(7, 1), K(10, 1), K(11.5f, 2), K(14.5f, 2), K(15.5f, 3), K(18.5f, 3), K(19.6f, 4),
            K(22.6f, 4), K(23.6f, 5), K(27, 5), K(28.2f, 6), K(31.8f, 6), K(32.8f, 7), K(35, 7));
        AddCurve(grid.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 1), K(28.8f, 1), K(29.6f, 0), K(31.9f, 0), K(32.9f, 1), K(35, 1));
    }

    private static void BuildRoom()
    {
        var bench = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(2.8f, 1.5f, 2), V(6.4f, 1.5f, 2), V(6.4f, 1.5f, 3.4f), V(2.8f, 1.5f, 3.4f)),
            Open(V(3, 1.5f, 2), V(3, 0, 2)), Open(V(6.2f, 1.5f, 2), V(6.2f, 0, 2)),
            Closed(V(3.4f, 1.5f, 2.5f), V(4.1f, 1.5f, 2.5f), V(3.85f, 2.0f, 2.5f), V(3.85f, 2.35f, 2.5f), V(3.65f, 2.35f, 2.5f), V(3.65f, 2.0f, 2.5f)),
            Closed(V(4.7f, 1.5f, 2.5f), V(5.1f, 1.5f, 2.5f), V(5.1f, 2.5f, 2.5f), V(4.7f, 2.5f, 2.5f)),
            Open(V(3, 3.6f, 3.4f), V(6.4f, 3.6f, 3.4f))
        };
        TeaserNeonDrawing lab = Drawing("Lab", null, C(0.05f, 0.9f, 1.2f), 0.03f, bench,
            C(0.05f, 0.9f, 1.2f), C(0.15f, 1.5f, 0.3f), C(1.1f, 1.9f, 1.7f), C(0.4f, 1.4f, 3f));
        Animate(lab.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(0.8f, 0), K(3, 1), K(35, 1));
        AddCurve(lab.gameObject, typeof(TeaserNeonDrawing), "paletteIndex", K(0, 0), K(10, 0), K(11.5f, 1), K(14.5f, 1), K(15.5f, 2), K(18.5f, 2), K(19.6f, 3), K(35, 3));
        FadeAt(lab, 29f, 29.7f);

        var frame = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(-6.4f, 1.6f, 4), V(-2.8f, 1.6f, 4), V(-2.8f, 4.8f, 4), V(-6.4f, 4.8f, 4)),
            Open(V(-4.6f, 1.6f, 4), V(-4.6f, 4.8f, 4)),
            Open(V(-6.4f, 3.9f, 4), V(-2.8f, 3.9f, 4))
        };
        // 0 cyan, 1 blast flash, 2 green, 3 pale, 4 ice
        TeaserNeonDrawing window = Drawing("Window", null, C(0.05f, 0.9f, 1.2f), 0.045f, frame,
            C(0.05f, 0.9f, 1.2f), C(6f, 3f, 0.8f), C(0.15f, 1.5f, 0.3f), C(1.1f, 1.9f, 1.7f), C(0.4f, 1.4f, 3f));
        Animate(window.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(0.8f, 0), K(2.6f, 1), K(35, 1));
        AddCurve(window.gameObject, typeof(TeaserNeonDrawing), "paletteIndex",
            K(0, 0), K(4.9f, 0), K(5.15f, 1), K(7, 1), K(10, 1), K(11.5f, 2), K(14.5f, 2), K(15.5f, 3), K(18.5f, 3), K(19.6f, 4), K(35, 4));
        FadeAt(window, 29f, 29.7f);
    }

    private static void BuildCabinet()
    {
        GameObject rootGo = new GameObject("Cabinet_Root");
        rootGo.transform.position = V(-1, 0, 0);
        s_Root = rootGo.transform;
        // creak, sway in the wind, then topple to the left and bounce once. 86 degrees: it rests on debris.
        Animate(rootGo, typeof(Transform), "localEulerAnglesRaw.z",
            K(0, 0), K(15, 0), K(15.4f, 1.2f), K(15.8f, -0.8f), K(16.2f, 1.6f), K(16.9f, 5f), K(17.2f, 4f), K(18f, 86f), K(18.2f, 83.5f), K(18.45f, 86f), K(35, 86));

        var s = new List<TeaserNeonDrawing.Stroke>();
        Vector2[] side = { new Vector2(0, 0), new Vector2(0, 1.45f), new Vector2(-0.3f, 1.6f), new Vector2(0.15f, 1.85f),
                           new Vector2(0.3f, 3.0f), new Vector2(0, 3.1f), new Vector2(0, 3.6f), new Vector2(1.2f, 3.6f), new Vector2(1.2f, 0) };
        foreach (float x in new[] { -1f, 1f })
        {
            var pts = new Vector3[side.Length];
            for (int i = 0; i < side.Length; i++) pts[i] = V(x, side[i].y, side[i].x);
            s.Add(Closed(pts));
        }
        for (int i = 0; i < side.Length; i++) s.Add(Open(V(-1, side[i].y, side[i].x), V(1, side[i].y, side[i].x)));
        s.Add(Closed(V(-0.4f, 0.3f, 0), V(0.4f, 0.3f, 0), V(0.4f, 1.1f, 0), V(-0.4f, 1.1f, 0)));
        s.Add(Open(V(-0.5f, 1.72f, -0.08f), V(-0.5f, 2.0f, -0.12f)));
        s.Add(Open(V(0.5f, 1.72f, -0.08f), V(0.5f, 2.0f, -0.12f)));
        s.Add(Closed(Circle(V(0, 3.6f, 0.6f), 0.3f, Vector3.right, Vector3.forward)));

        // 0 cyan, 1 ice
        TeaserNeonDrawing body = Drawing("Cabinet", s_Root, C(0.1f, 1.8f, 2.4f), 0.035f, s, C(0.1f, 1.8f, 2.4f), C(0.6f, 1.6f, 3f));
        InRoot(body);
        Animate(body.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(1.2f, 0), K(3.2f, 1), K(35, 1));
        AddCurve(body.gameObject, typeof(TeaserNeonDrawing), "paletteIndex", K(0, 0), K(19.4f, 0), K(20.4f, 1), K(35, 1));
        FadeAt(body, 29f, 29.7f);

        var screen = new List<TeaserNeonDrawing.Stroke> { Closed(V(-0.75f, 1.95f, 0.14f), V(0.75f, 1.95f, 0.14f), V(0.75f, 2.9f, 0.27f), V(-0.75f, 2.9f, 0.27f)) };
        for (int i = 1; i < 7; i++)
        {
            float t = i / 7f;
            float y = Mathf.Lerp(1.95f, 2.9f, t), z = Mathf.Lerp(0.14f, 0.27f, t);
            screen.Add(Open(V(-0.68f, y, z), V(0.68f, y, z)));
        }
        // 0 white, 1 spark yellow, 2 restart cyan
        TeaserNeonDrawing glow = Drawing("Cabinet_Screen", s_Root, C(2.5f, 2.8f, 3f), 0.03f, screen,
            C(2.5f, 2.8f, 3f), C(4f, 3f, 0.25f), C(0.4f, 2.2f, 3f));
        InRoot(glow);
        Animate(glow.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 0), K(4.2f, 0), K(4.35f, 1), K(4.45f, 0.1f), K(4.7f, 1), K(6.2f, 1), K(6.35f, 0.15f), K(6.5f, 0.8f),
            K(13, 0.5f), K(16.6f, 0.4f), K(17.4f, 0.9f), K(17.7f, 0.1f), K(18.2f, 0),
            K(24.45f, 0), K(24.55f, 1), K(24.75f, 0.2f), K(25f, 1), K(25.6f, 0.35f), K(26f, 1), K(26.6f, 0.7f), K(27.4f, 0.9f), K(29.2f, 0.9f), K(29.8f, 0), K(35, 0));
        AddCurve(glow.gameObject, typeof(TeaserNeonDrawing), "paletteIndex", K(0, 0), K(24.4f, 0), K(24.6f, 1), K(26.6f, 1), K(27.4f, 2), K(35, 2));
    }

    private static void BuildSeedAndHand()
    {
        var rings = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(Circle(Vector3.zero, 0.15f, Vector3.right, Vector3.up)),
            Closed(Circle(Vector3.zero, 0.15f, Vector3.right, new Vector3(0, 0.4f, 0.9f).normalized)),
            Closed(Circle(Vector3.zero, 0.15f, Vector3.up, new Vector3(0.9f, 0, 0.4f).normalized))
        };
        TeaserNeonDrawing seed = Drawing("Seed", null, C(4f, 4f, 4f), 0.03f, rings);
        TeaserPath seedPath = seed.gameObject.AddComponent<TeaserPath>();
        seedPath.points = new[] { V(0, 7.4f, 0.6f), V(0, 4.45f, 0.6f), V(0, 3.45f, 0.6f) };
        Animate(seed.gameObject, typeof(TeaserPath), "progress", K(0, 0), K(1.8f, 0), K(3.4f, 1), K(3.7f, 1), K(4.2f, 2), K(35, 2));
        AddCurve(seed.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(1.75f, 0), K(1.9f, 1), K(4.1f, 1), K(4.3f, 0), K(35, 0));

        float[] xy =
        {
            1.55f,2.60f, 1.15f,1.75f, 0.80f,1.45f, 0.45f,1.20f, 0.12f,0.85f, -0.12f,0.52f, -0.24f,0.24f, -0.20f,0.10f, -0.08f,0.12f,
            0.02f,0.30f, 0.22f,0.56f, 0.48f,0.76f, 0.56f,0.70f, 0.42f,0.46f, 0.30f,0.22f, 0.22f,0.00f, 0.24f,-0.14f, 0.36f,-0.14f,
            0.50f,0.04f, 0.68f,0.32f, 0.86f,0.60f, 0.92f,0.74f, 1.00f,0.52f, 1.00f,0.28f, 1.08f,0.18f, 1.18f,0.26f, 1.22f,0.54f,
            1.24f,0.82f, 1.36f,0.66f, 1.40f,0.46f, 1.50f,0.42f, 1.57f,0.52f, 1.56f,0.80f, 1.52f,1.14f, 1.70f,1.60f, 2.20f,2.40f
        };
        var contour = new Vector3[xy.Length / 2];
        for (int i = 0; i < contour.Length; i++) contour[i] = V(xy[i * 2], xy[i * 2 + 1], 0);
        TeaserNeonDrawing hand = Drawing("Hand", null, C(0.2f, 2f, 3f), 0.04f, new List<TeaserNeonDrawing.Stroke> { Open(contour) });
        TeaserPath handPath = hand.gameObject.AddComponent<TeaserPath>();
        handPath.points = new[] { V(0, 7.44f, 0.6f), V(0, 4.49f, 0.6f) };
        Animate(hand.gameObject, typeof(TeaserPath), "progress", K(0, 0), K(1.8f, 0), K(3.4f, 1), K(4.0f, 1), K(5, 0), K(35, 0));
        AddCurve(hand.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(1.75f, 0), K(2.2f, 1), K(4.5f, 1), K(5, 0), K(35, 0));
    }

    private static void BuildBlast()
    {
        float[] xy = { -0.16f,0, -0.12f,0.7f, -0.22f,1.1f, -0.55f,1.05f, -0.85f,1.3f, -0.72f,1.65f, -0.45f,1.72f, -0.3f,2.0f, 0.05f,2.1f,
                       0.35f,1.95f, 0.5f,1.75f, 0.8f,1.62f, 0.88f,1.3f, 0.6f,1.05f, 0.22f,1.1f, 0.12f,0.7f, 0.16f,0 };
        var pts = new Vector3[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = V(xy[i * 2], xy[i * 2 + 1], 0);
        TeaserNeonDrawing cloud = Drawing("Blast_Cloud", null, C(5f, 1.6f, 0.15f), 0.05f,
            new List<TeaserNeonDrawing.Stroke> { Open(pts), Open(V(-1.7f, 0, 0), V(1.7f, 0, 0)) });
        cloud.transform.position = V(-4.6f, 2.1f, 4f);
        TeaserGrow rise = cloud.gameObject.AddComponent<TeaserGrow>();
        rise.startScale = V(0.15f, 0.05f, 1f);
        rise.endScale = V(1f, 1.15f, 1f);
        Animate(cloud.gameObject, typeof(TeaserGrow), "progress", K(0, 0), K(5, 0), K(8.5f, 1), K(35, 1));
        AddCurve(cloud.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(4.95f, 0), K(5.05f, 1), K(10.5f, 1), K(12, 0), K(35, 0));

        TeaserNeonDrawing ring = Drawing("Blast_Ring", null, C(6f, 2f, 0.2f), 0.09f,
            new List<TeaserNeonDrawing.Stroke> { Closed(Circle(Vector3.zero, 1f, Vector3.right, Vector3.forward)) });
        ring.transform.position = V(-4.6f, 0.03f, 4f);
        TeaserGrow grow = ring.gameObject.AddComponent<TeaserGrow>();
        grow.startScale = V(0.1f, 1f, 0.1f);
        grow.endScale = V(18f, 1f, 18f);
        Animate(ring.gameObject, typeof(TeaserGrow), "progress", K(0, 0), K(5.5f, 0), K(8, 1), K(35, 1));
        AddCurve(ring.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(5.45f, 0), K(5.55f, 1), K(7.2f, 1), K(8, 0), K(35, 0));
    }

    // ------------------------------------------------------------------
    // SHOT 3 : EARTH
    // ------------------------------------------------------------------
    private static void BuildEarth()
    {
        var rnd = new System.Random(7);
        var vines = new List<TeaserNeonDrawing.Stroke>();
        float[] xs = { -1.15f, -0.55f, 0.1f, 0.7f, 1.15f };
        for (int v = 0; v < xs.Length; v++)
        {
            float phase = R(rnd, 0f, 6.28f);
            float top = R(rnd, 2.2f, 3.7f);
            int n = 22;
            var pts = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                pts[k] = V(xs[v] + Mathf.Sin(phase + t * 9f) * 0.14f * (0.4f + t), t * top, -0.05f);
            }
            vines.Add(Open(pts));
            for (int k = 2; k < n - 1; k += 2)
            {
                Vector3 b = pts[k];
                float side = (k % 4 == 0) ? 1f : -1f;
                float sz = R(rnd, 0.12f, 0.24f);
                vines.Add(Closed(b, b + V(side * sz * 0.9f, sz * 0.5f, 0), b + V(side * sz * 1.6f, sz * 0.15f, 0), b + V(side * sz * 0.9f, -sz * 0.1f, 0)));
            }
        }
        // 0 green, 1 frozen
        TeaserNeonDrawing vineDraw = Drawing("Vines", s_Root, C(0.1f, 2.2f, 0.3f), 0.03f, vines, C(0.1f, 2.2f, 0.3f), C(1.2f, 2.4f, 3.2f));
        InRoot(vineDraw);
        Animate(vineDraw.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(10.3f, 0), K(14.6f, 1), K(35, 1));
        AddCurve(vineDraw.gameObject, typeof(TeaserNeonDrawing), "paletteIndex", K(0, 0), K(19.4f, 0), K(20.4f, 1), K(35, 1));
        FadeAt(vineDraw, 29f, 29.7f);

        var blades = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 70; i++)
        {
            float x = R(rnd, -9f, 9f), z = R(rnd, -3f, 3.5f), h = R(rnd, 0.18f, 0.55f);
            if (Mathf.Abs(x) < 1.4f && z < 1.4f) continue;
            blades.Add(Open(V(x, 0, z), V(x + R(rnd, -0.08f, 0.08f), h * 0.55f, z), V(x + R(rnd, -0.18f, 0.18f), h, z)));
        }
        TeaserNeonDrawing grass = Drawing("Grass", null, C(0.1f, 2f, 0.25f), 0.03f, blades, C(0.1f, 2f, 0.25f), C(1.2f, 2.4f, 3.2f));
        Animate(grass.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(10.5f, 0), K(13.5f, 1), K(35, 1));
        AddCurve(grass.gameObject, typeof(TeaserNeonDrawing), "paletteIndex", K(0, 0), K(19.4f, 0), K(20.4f, 1), K(35, 1));
        FadeAt(grass, 29f, 29.7f);
    }

    // ------------------------------------------------------------------
    // SHOT 4 : AIR
    // ------------------------------------------------------------------
    private static void BuildAir()
    {
        MakeWind("Wind_A", 3, 28, 14.5f, 19.2f);
        MakeWind("Wind_B", 11, 20, 15.4f, 19.0f);
    }

    private static void MakeWind(string name, int seed, int count, float t0, float t1)
    {
        var rnd = new System.Random(seed);
        var s = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < count; i++)
        {
            float x = R(rnd, -16f, 16f), y = R(rnd, 0.4f, 7f), z = R(rnd, -5f, 3f), len = R(rnd, 3f, 8f);
            int n = 8;
            var pts = new Vector3[n];
            for (int k = 0; k < n; k++) pts[k] = V(x + len * k / (n - 1), y + Mathf.Sin(k * 0.9f + i) * 0.12f, z);
            s.Add(Open(pts));
        }
        for (int i = 0; i < 14; i++)
        {
            float x = R(rnd, -16f, 16f), y = R(rnd, 0.4f, 6f), z = R(rnd, -4f, 2f), sz = R(rnd, 0.1f, 0.22f);
            s.Add(Closed(V(x, y, z), V(x + sz, y + sz * 0.4f, z), V(x + sz * 0.3f, y + sz * 1.1f, z)));
        }
        TeaserNeonDrawing wind = Drawing(name, null, C(1.4f, 2.6f, 2.3f), 0.025f, s);
        // the wind blows from right to left, the same direction as the Air boss
        Animate(wind.gameObject, typeof(Transform), "localPosition.x", K(0, 20), K(t0, 20), K(t1, -20), K(35, -20));
        AddCurve(wind.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(t0, 0), K(t0 + 0.6f, 1), K(t1 - 0.6f, 1), K(t1, 0), K(35, 0));
    }

    // ------------------------------------------------------------------
    // SHOT 5 : WATER (frozen)
    // ------------------------------------------------------------------
    private static void BuildWater()
    {
        var rnd = new System.Random(21);
        Color ice = C(1.4f, 2.4f, 3.2f);

        var snow = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 100; i++)
        {
            float x = R(rnd, -9f, 9f), y = R(rnd, 2f, 12f), z = R(rnd, -3f, 3f), r = R(rnd, 0.04f, 0.09f);
            snow.Add(Closed(V(x, y + r, z), V(x + r * 0.6f, y, z), V(x, y - r, z), V(x - r * 0.6f, y, z)));
        }
        TeaserNeonDrawing flakes = Drawing("Snow", null, ice, 0.02f, snow);
        Animate(flakes.gameObject, typeof(Transform), "localPosition.y", K(0, 4), K(18.8f, 4), K(23.2f, -3), K(35, -3));
        AddCurve(flakes.gameObject, typeof(Transform), "localPosition.x", K(0, 1), K(18.8f, 1), K(23.2f, -1), K(35, -1));
        AddCurve(flakes.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(18.8f, 0), K(19.8f, 1), K(23f, 1), K(23.4f, 0), K(35, 0));

        var icicles = new List<TeaserNeonDrawing.Stroke>();
        Icicles(icicles, rnd, 2.8f, 6.4f, 1.5f, 2f);
        Icicles(icicles, rnd, -6.4f, -2.8f, 4.8f, 4f);
        Icicles(icicles, rnd, 3.0f, 6.4f, 3.6f, 3.4f);
        TeaserNeonDrawing ic = Drawing("Icicles", null, ice, 0.03f, icicles);
        Animate(ic.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(19.2f, 0), K(22.5f, 1), K(35, 1));
        FadeAt(ic, 29f, 29.7f);

        var drifts = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 6; i++)
        {
            float cx = R(rnd, -7f, 7f), cz = R(rnd, -2f, 3f), w = R(rnd, 1f, 2.2f), h = R(rnd, 0.2f, 0.5f);
            if (Mathf.Abs(cx + 2.2f) < 2.2f && cz < 1.5f) cx += 5f;   // keep the middle clear for the fallen cabinet
            var pts = new Vector3[13];
            for (int k = 0; k < 13; k++)
            {
                float t = k / 12f;
                pts[k] = V(cx + (t - 0.5f) * w, Mathf.Sin(t * Mathf.PI) * h, cz);
            }
            drifts.Add(Open(pts));
        }
        TeaserNeonDrawing dr = Drawing("Snow_Drifts", null, ice, 0.035f, drifts);
        Animate(dr.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(19f, 0), K(22.8f, 1), K(35, 1));
        FadeAt(dr, 29f, 29.7f);

        // frost crystals grow on the fallen cabinet (drawn in cabinet space, so they ride with it)
        var frost = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 14; i++)
        {
            float py = R(rnd, 0.3f, 3.4f), z = R(rnd, 0.1f, 1.1f), L = R(rnd, 0.25f, 0.6f);
            Vector3 b = V(1f, py, z);
            frost.Add(Open(b, b + V(L, 0, 0)));
            frost.Add(Open(b + V(L * 0.5f, 0, 0), b + V(L * 0.5f + 0.14f, 0.16f, 0)));
            frost.Add(Open(b + V(L * 0.5f, 0, 0), b + V(L * 0.5f + 0.14f, -0.16f, 0)));
        }
        for (int i = 0; i < 6; i++)
        {
            float x = R(rnd, -0.9f, 0.9f), z = R(rnd, 0.1f, 1.1f), L = R(rnd, 0.25f, 0.55f);
            Vector3 b = V(x, 3.6f, z);
            frost.Add(Open(b, b + V(0, L, 0)));
            frost.Add(Open(b + V(0, L * 0.5f, 0), b + V(0.14f, L * 0.5f + 0.14f, 0)));
            frost.Add(Open(b + V(0, L * 0.5f, 0), b + V(-0.14f, L * 0.5f + 0.14f, 0)));
        }
        TeaserNeonDrawing fr = Drawing("Frost", s_Root, ice, 0.03f, frost);
        InRoot(fr);
        Animate(fr.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(19.4f, 0), K(22.6f, 1), K(35, 1));
        FadeAt(fr, 29f, 29.7f);
    }

    private static void Icicles(List<TeaserNeonDrawing.Stroke> list, System.Random r, float xa, float xb, float y, float z)
    {
        for (float x = xa; x < xb; x += 0.2f)
        {
            float len = R(r, 0.15f, 0.55f);
            list.Add(Closed(V(x - 0.05f, y, z), V(x + 0.05f, y, z), V(x + R(r, -0.02f, 0.02f), y - len, z)));
        }
    }

    // ------------------------------------------------------------------
    // SHOT 6 : SPARK
    // ------------------------------------------------------------------
    private static void BuildSpark()
    {
        var rnd = new System.Random(5);

        // the water drop
        TeaserNeonDrawing drop = Drawing("Drop", null, C(0.5f, 2.2f, 3.2f), 0.035f, new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(0, 0.3f, 0), V(0.1f, 0.08f, 0), V(0.13f, -0.05f, 0), V(0.09f, -0.15f, 0), V(0, -0.2f, 0), V(-0.09f, -0.15f, 0), V(-0.13f, -0.05f, 0), V(-0.1f, 0.08f, 0))
        });
        TeaserPath dropPath = drop.gameObject.AddComponent<TeaserPath>();
        dropPath.points = new[] { V(Hit.x, 6f, Hit.z), V(Hit.x, Hit.y + 0.2f, Hit.z) };
        Animate(drop.gameObject, typeof(TeaserPath), "progress", KS(0, 0, 0), KS(23.2f, 0, 0), KS(24.5f, 1f, 1.2f), KS(35, 1f, 0));
        AddCurve(drop.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(23.1f, 0), K(23.3f, 1), K(24.5f, 1), K(24.55f, 0), K(35, 0));

        // two ripples
        MakeRipple("Ripple_A", 24.5f, 26.5f);
        MakeRipple("Ripple_B", 24.8f, 26.9f);

        // yellow current: bolts from the hit point
        var bolts = new List<TeaserNeonDrawing.Stroke>();
        int count = 10;
        for (int i = 0; i < count; i++)
        {
            float ang = i / (float)count * Mathf.PI * 2f + R(rnd, -0.3f, 0.3f);
            float len = R(rnd, 1.0f, 2.3f);
            Vector3 dir = V(Mathf.Cos(ang), Mathf.Sin(ang), 0);
            Vector3 perp = V(-Mathf.Sin(ang), Mathf.Cos(ang), 0);
            int n = 8;
            var pts = new Vector3[n];
            pts[0] = Vector3.zero;
            for (int k = 1; k < n; k++)
            {
                float t = k / (float)(n - 1);
                pts[k] = dir * (len * t) + perp * (R(rnd, -0.14f, 0.14f) * (k < n - 1 ? 1f : 0.5f));
            }
            bolts.Add(Open(pts));
            if (i % 2 == 0) bolts.Add(Open(pts[3], pts[3] + dir * 0.5f + perp * R(rnd, -0.4f, 0.4f)));
        }
        TeaserNeonDrawing bolt = Drawing("Spark_Bolts", null, C(4f, 3f, 0.3f), 0.04f, bolts);
        bolt.transform.position = Hit;
        Animate(bolt.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(24.5f, 0), K(24.75f, 1), K(35, 1));
        AddCurve(bolt.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 0), K(24.45f, 0), K(24.5f, 1), K(24.7f, 0.3f), K(24.85f, 1), K(25.3f, 0.4f), K(25.5f, 1), K(26.8f, 0.8f), K(27.6f, 0), K(35, 0));
    }

    private static void MakeRipple(string name, float t0, float t1)
    {
        TeaserNeonDrawing ring = Drawing(name, null, C(0.6f, 2.2f, 3.2f), 0.03f,
            new List<TeaserNeonDrawing.Stroke> { Closed(Circle(Vector3.zero, 1f, Vector3.right, Vector3.up)) });
        ring.transform.position = Hit;
        TeaserGrow g = ring.gameObject.AddComponent<TeaserGrow>();
        g.startScale = V(0.05f, 0.05f, 1f);
        g.endScale = V(1.8f, 1.8f, 1f);
        Animate(ring.gameObject, typeof(TeaserGrow), "progress", K(0, 0), K(t0, 0), K(t1, 1), K(35, 1));
        AddCurve(ring.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(t0 - 0.05f, 0), K(t0, 1), K(t1, 0), K(35, 0));
    }

    // ------------------------------------------------------------------
    // SHOT 7 : AETHER (through the glass, into the cosmos)
    // ------------------------------------------------------------------
    private static void BuildAether()
    {
        var rnd = new System.Random(87);
        float cx = -3.34f;

        // glass cracking at the moment the camera passes the screen
        Vector3 c = V(cx, 1.17f, 0.15f);
        var shards = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 14; i++)
        {
            float ang = i / 14f * Mathf.PI * 2f + R(rnd, -0.15f, 0.15f);
            float len = R(rnd, 0.5f, 1.7f);
            Vector3 dir = V(Mathf.Cos(ang), Mathf.Sin(ang), 0);
            Vector3 mid = dir * (len * 0.5f) + V(-dir.y, dir.x, 0) * R(rnd, -0.08f, 0.08f);
            shards.Add(Open(c, c + mid, c + dir * len));
        }
        for (int i = 0; i < 7; i++)
        {
            float ang = R(rnd, 0f, 6.28f), d = R(rnd, 0.5f, 1.3f), sz = R(rnd, 0.25f, 0.55f);
            Vector3 p = c + V(Mathf.Cos(ang) * d, Mathf.Sin(ang) * d, 0);
            shards.Add(Closed(p, p + V(sz, R(rnd, -0.1f, 0.2f), 0), p + V(sz * 0.4f, sz, 0)));
        }
        TeaserNeonDrawing glass = Drawing("Glass_Shards", null, C(3f, 3f, 3.4f), 0.03f, shards);
        Animate(glass.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(28.7f, 0), K(29.1f, 1), K(35, 1));
        AddCurve(glass.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(28.7f, 0), K(28.75f, 1), K(29.6f, 1), K(30.3f, 0), K(35, 0));

        // stars (small diamonds) and constellations (lines joining bigger stars)
        var stars = new List<TeaserNeonDrawing.Stroke>();
        for (int i = 0; i < 170; i++)
        {
            float x = cx + R(rnd, -13f, 13f), y = R(rnd, -5f, 9f), z = R(rnd, 2f, 58f), r = R(rnd, 0.05f, 0.2f);
            stars.Add(Closed(V(x, y + r, z), V(x + r * 0.6f, y, z), V(x, y - r, z), V(x - r * 0.6f, y, z)));
        }
        var lines = new List<TeaserNeonDrawing.Stroke>();
        for (int k = 0; k < 7; k++)
        {
            Vector3 p = V(cx + R(rnd, -8f, 8f), R(rnd, -3f, 7f), 4f + k * 7f);
            var nodes = new Vector3[7];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = p;
                float r = 0.22f;
                stars.Add(Closed(V(p.x, p.y + r, p.z), V(p.x + r * 0.6f, p.y, p.z), V(p.x, p.y - r, p.z), V(p.x - r * 0.6f, p.y, p.z)));
                p += V(R(rnd, -3f, 3f), R(rnd, -2.5f, 2.5f), R(rnd, 1.2f, 3f));
            }
            lines.Add(Open(nodes));
        }
        TeaserNeonDrawing starDraw = Drawing("Cosmos_Stars", null, C(3f, 2.4f, 4f), 0.03f, stars);
        AddCurve(starDraw.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(29.2f, 0), K(29.9f, 1), K(31.5f, 1), K(32f, 0), K(35, 0));
        TeaserNeonDrawing lineDraw = Drawing("Cosmos_Lines", null, C(1.4f, 0.3f, 2.8f), 0.03f, lines);
        Animate(lineDraw.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(29.2f, 0), K(31.5f, 1), K(35, 1));
        AddCurve(lineDraw.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(29.2f, 0), K(29.9f, 1), K(31.5f, 1), K(32f, 0), K(35, 0));
    }

    // ------------------------------------------------------------------
    // SHOT 8 : THE TITLE
    // ------------------------------------------------------------------
    private static void BuildTitle()
    {
        const float z = 8f;
        TeaserNeonDrawing outer = Drawing("Title_Frame", null, C(4f, 1.5f, 0.15f), 0.11f, new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(-4.2f, 2.4f, z), V(4.2f, 2.4f, z), V(4.2f, 8.6f, z), V(-4.2f, 8.6f, z))
        });
        Animate(outer.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(32f, 0), K(33f, 1), K(35, 1));

        TeaserNeonDrawing inner = Drawing("Title_FrameInner", null, C(0.1f, 1.8f, 2.6f), 0.05f, new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(-3.98f, 2.62f, z), V(3.98f, 2.62f, z), V(3.98f, 8.38f, z), V(-3.98f, 8.38f, z))
        });
        Animate(inner.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(32.2f, 0), K(33.2f, 1), K(35, 1));

        TeaserNeonDrawing num = Drawing("Title_87", null, C(2.8f, 2.9f, 3f), 0.05f, Text("87", 0.8f, -3.85f, 7.3f, z));
        Animate(num.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(33f, 0), K(33.5f, 1), K(35, 1));

        TeaserNeonDrawing name = Drawing("Title_Name", null, C(2.8f, 2.9f, 3f), 0.09f, Text("EKA-87", 1.5f, -3.75f, 4.7f, z));
        Animate(name.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(32.7f, 0), K(34f, 1), K(35, 1));

        TeaserNeonDrawing press = Drawing("Title_Press", null, C(3f, 2.6f, 0.4f), 0.04f, Text("PRESS START", 0.6f, -2.82f, 1.0f, z));
        Animate(press.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 0), K(34f, 0), K(34.05f, 1), K(34.4f, 1), K(34.45f, 0.1f), K(34.8f, 0.1f), K(34.85f, 1), K(35, 1));

        // the seed and its orbit trail on the floor
        var arc = new Vector3[30];
        for (int i = 0; i < arc.Length; i++)
        {
            float a = Mathf.Lerp(200f, 360f, i / (float)(arc.Length - 1)) * Mathf.Deg2Rad;
            float rise = Mathf.Pow(i / (float)(arc.Length - 1), 2f);   // the trail climbs from the floor into the seed
            arc[i] = V(-2.5f + 4.3f * Mathf.Cos(a), Mathf.Lerp(0.06f, 1.0f, rise), 5f + 2.6f * Mathf.Sin(a));
        }
        TeaserNeonDrawing trail = Drawing("Title_Trail", null, C(0.1f, 1.8f, 2.6f), 0.05f, new List<TeaserNeonDrawing.Stroke> { Open(arc) });
        Animate(trail.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(33.2f, 0), K(34.2f, 1), K(35, 1));

        var rings = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(Circle(Vector3.zero, 0.3f, Vector3.right, Vector3.up)),
            Closed(Circle(Vector3.zero, 0.3f, Vector3.right, new Vector3(0, 0.4f, 0.9f).normalized)),
            Closed(Circle(Vector3.zero, 0.3f, Vector3.up, new Vector3(0.9f, 0, 0.4f).normalized))
        };
        TeaserNeonDrawing ball = Drawing("Title_Seed", null, C(4f, 4f, 4f), 0.05f, rings);
        ball.transform.position = V(1.8f, 1.0f, 5f);
        Animate(ball.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(33.2f, 0), K(33.5f, 1), K(35, 1));
    }

    // a tiny stroke font: every letter is 0.6 wide and 1 tall (then scaled by the height)
    private struct G
    {
        public bool closed;
        public float[] p;
        public G(bool closed, params float[] p) { this.closed = closed; this.p = p; }
    }

    private static G[] Glyph(char c)
    {
        switch (c)
        {
            case 'E': return new[] { new G(false, 0.6f, 1f, 0f, 1f, 0f, 0f, 0.6f, 0f), new G(false, 0f, 0.5f, 0.45f, 0.5f) };
            case 'K': return new[] { new G(false, 0f, 1f, 0f, 0f), new G(false, 0.6f, 1f, 0f, 0.4f), new G(false, 0.15f, 0.55f, 0.6f, 0f) };
            case 'A': return new[] { new G(false, 0f, 0f, 0.3f, 1f, 0.6f, 0f), new G(false, 0.12f, 0.38f, 0.48f, 0.38f) };
            case 'P': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.45f, 1f, 0.6f, 0.88f, 0.6f, 0.62f, 0.45f, 0.5f, 0f, 0.5f) };
            case 'R': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.45f, 1f, 0.6f, 0.88f, 0.6f, 0.62f, 0.45f, 0.5f, 0f, 0.5f), new G(false, 0.3f, 0.5f, 0.6f, 0f) };
            case 'S': return new[] { new G(false, 0.6f, 0.9f, 0.45f, 1f, 0.1f, 1f, 0f, 0.88f, 0f, 0.64f, 0.1f, 0.52f, 0.5f, 0.48f, 0.6f, 0.36f, 0.6f, 0.12f, 0.5f, 0f, 0.15f, 0f, 0f, 0.1f) };
            case 'T': return new[] { new G(false, 0f, 1f, 0.6f, 1f), new G(false, 0.3f, 1f, 0.3f, 0f) };
            case '8':
                return new[]
            {
                new G(true, 0.1f, 0.52f, 0f, 0.64f, 0f, 0.88f, 0.1f, 1f, 0.5f, 1f, 0.6f, 0.88f, 0.6f, 0.64f, 0.5f, 0.52f),
                new G(true, 0.1f, 0.52f, 0f, 0.4f, 0f, 0.12f, 0.1f, 0f, 0.5f, 0f, 0.6f, 0.12f, 0.6f, 0.4f, 0.5f, 0.52f)
            };
            case '7': return new[] { new G(false, 0f, 1f, 0.6f, 1f, 0.2f, 0f) };
            case '-': return new[] { new G(false, 0.1f, 0.5f, 0.5f, 0.5f) };
        }
        return new G[0];   // space and anything unknown
    }

    private static List<TeaserNeonDrawing.Stroke> Text(string text, float h, float x0, float y0, float z)
    {
        var list = new List<TeaserNeonDrawing.Stroke>();
        float x = x0;
        foreach (char ch in text)
        {
            foreach (G g in Glyph(ch))
            {
                var pts = new Vector3[g.p.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = V(x + g.p[i * 2] * h, y0 + g.p[i * 2 + 1] * h, z);
                list.Add(new TeaserNeonDrawing.Stroke { points = pts, closed = g.closed });
            }
            x += 0.88f * h;
        }
        return list;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static TeaserNeonDrawing Drawing(string name, Transform parent, Color color, float width, List<TeaserNeonDrawing.Stroke> strokes, params Color[] palette)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        TeaserNeonDrawing d = go.AddComponent<TeaserNeonDrawing>();
        d.color = color;
        d.width = width;
        d.material = s_Line;
        d.strokes = strokes;
        if (palette != null && palette.Length > 0) d.palette = palette;
        d.RebuildLines();
        return d;
    }

    // Children of the cabinet pivot are drawn in cabinet space (x from -1 to 1), and the pivot sits at x = -1.
    private static void InRoot(TeaserNeonDrawing d) { d.transform.localPosition = V(1, 0, 0); }

    private static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
    private static Keyframe K(float time, float value) { return new Keyframe(time, value, 0f, 0f); }                 // eased in and out
    private static Keyframe KS(float time, float value, float slope) { return new Keyframe(time, value, slope, slope); }   // with a chosen speed

    // One animation track per object, one clip covering the whole timeline. Track names are the object names, so keep them unique.
    private static void Animate(GameObject target, System.Type type, string field, params Keyframe[] keys)
    {
        Animator animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();

        AnimationClip anim = new AnimationClip { name = target.name + "_Anim", frameRate = 60f };
        SetCurve(anim, type, field, keys);
        AssetDatabase.AddObjectToAsset(anim, s_Timeline);

        AnimationTrack track = s_Timeline.CreateTrack<AnimationTrack>(null, target.name);
        TimelineClip clip = track.CreateClip(anim);
        clip.start = 0;
        clip.duration = Length;
        clip.displayName = target.name;
        s_Director.SetGenericBinding(track, animator);
    }

    // Adds another curve to the clip made by Animate for this object.
    private static void AddCurve(GameObject target, System.Type type, string field, params Keyframe[] keys)
    {
        foreach (TrackAsset track in s_Timeline.GetOutputTracks())
        {
            if (!(track is AnimationTrack) || track.name != target.name) continue;
            foreach (TimelineClip clip in track.GetClips())
            {
                SetCurve(clip.animationClip, type, field, keys);
                return;
            }
        }
        // no clip yet for this object: make one with this curve
        Animate(target, type, field, keys);
    }

    private static void SetCurve(AnimationClip clip, System.Type type, string field, Keyframe[] keys)
    {
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", type, field), new AnimationCurve(keys));
    }

    private static float R(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }
    private static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    private static TeaserNeonDrawing.Stroke Open(params Vector3[] p) { return new TeaserNeonDrawing.Stroke { points = p }; }
    private static TeaserNeonDrawing.Stroke Closed(params Vector3[] p) { return new TeaserNeonDrawing.Stroke { points = p, closed = true }; }

    private static Vector3[] Circle(Vector3 centre, float radius, Vector3 a, Vector3 b)
    {
        var p = new Vector3[48];
        for (int i = 0; i < p.Length; i++)
        {
            float t = i / (float)p.Length * Mathf.PI * 2f;
            p[i] = centre + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * radius;
        }
        return p;
    }
}
#endif
