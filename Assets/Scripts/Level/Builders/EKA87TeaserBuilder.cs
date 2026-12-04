#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

// EDITOR ONLY. Tools > EKA-87 > Build Teaser Part 1 (0-10 s).
// Says what it will create and ASKS FIRST. It only makes NEW files in Assets/Teaser and never replaces anything.
public static class EKA87TeaserBuilder
{
    private const string Folder = "Assets/Teaser";
    private const string ScenePath = Folder + "/EKA87_Teaser.unity";
    private const string TimelinePath = Folder + "/EKA87_Teaser.playable";
    private const string MaterialPath = Folder + "/M_Teaser_NeonLine.mat";
    private const string ProfilePath = Folder + "/EKA87_Teaser_Volume.asset";
    private const double Length = 10.0;

    private static Material s_Line;
    private static TimelineAsset s_Timeline;
    private static PlayableDirector s_Director;

    [MenuItem("Tools/EKA-87/Build Teaser Part 1 (0-10 s)")]
    private static void Build()
    {
        bool ok = EditorUtility.DisplayDialog("EKA-87 Teaser, Part 1",
            "This will create, in " + Folder + ":\n\n" +
            "- a new scene EKA87_Teaser\n" +
            "- a Timeline (10 s) with animation tracks and 2 camera shots\n" +
            "- 1 line material and 1 Bloom volume profile\n\n" +
            "In the scene: camera, 2 Cinemachine cameras, grid, lab outline, window, arcade cabinet, hand, seed, blast.\n\n" +
            "Your existing scenes and assets are not changed.", "Create", "Cancel");
        if (!ok) return;

        if (File.Exists(ScenePath) || File.Exists(TimelinePath))
        {
            EditorUtility.DisplayDialog("EKA-87 Teaser", "The teaser already exists in " + Folder + ". Nothing was changed. Rename or delete that folder to build again.", "OK");
            return;
        }
        Shader shader = Shader.Find("EKA87/NeonLine");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("EKA-87 Teaser", "Shader EKA87/NeonLine not found. Import TeaserNeonLine.shader first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Teaser");

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        s_Line = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (s_Line == null)
        {
            s_Line = new Material(shader);
            AssetDatabase.CreateAsset(s_Line, MaterialPath);
        }

        s_Timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(s_Timeline, TimelinePath);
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

        EditorUtility.SetDirty(s_Timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
        Selection.activeGameObject = s_Director.gameObject;
        Debug.Log("EKA-87 teaser part 1 built. Open Window > Sequencing > Timeline with Teaser_Director selected.");
    }

    // ---------------- cameras ----------------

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

        CinemachineCamera intro = ShotCamera("CM_01_Insert",
            new Vector3(0f, 2.7f, -11f), new Vector3(0f, 2.9f, -8.8f),
            new Vector3(0f, 2.6f, 0f), new Vector3(0f, 2.8f, 0f));
        Animate(intro.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(5, 1), K(10, 1));

        CinemachineCamera fire = ShotCamera("CM_02_Fire",
            new Vector3(1.8f, 2.4f, -9.5f), new Vector3(1f, 3.4f, -13.5f),
            new Vector3(-1.2f, 2.4f, 2f), new Vector3(-1.4f, 2.4f, 2f));
        Animate(fire.gameObject, typeof(TeaserCameraMove), "progress", K(0, 0), K(5, 0), K(10, 1));
        // second curve on the same clip: the shake when the shock wave arrives
        AddCurve(fire.gameObject, typeof(TeaserCameraMove), "shake", K(0, 0), K(5.8f, 0), K(6.3f, 1), K(8.5f, 0), K(10, 0));

        CinemachineTrack track = s_Timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
        s_Director.SetGenericBinding(track, brain);
        Shot(track, intro, 0, 5, "01 Insert");
        Shot(track, fire, 5, 5, "02 Fire");
    }

    private static CinemachineCamera ShotCamera(string name, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo)
    {
        GameObject go = new GameObject(name);
        CinemachineCamera vcam = go.AddComponent<CinemachineCamera>();
        vcam.Lens.FieldOfView = 40f;
        TeaserCameraMove move = go.AddComponent<TeaserCameraMove>();
        move.startPosition = from;
        move.endPosition = to;
        move.startLookAt = lookFrom;
        move.endLookAt = lookTo;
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
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 1.2f;
            bloom.threshold.value = 0.9f;
            bloom.scatter.value = 0.65f;
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        Volume volume = new GameObject("Teaser_Bloom").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    // ---------------- set ----------------

    private static void BuildGrid()
    {
        var strokes = new List<TeaserNeonDrawing.Stroke>();
        for (int x = -14; x <= 14; x++) strokes.Add(Open(new Vector3(x, 0, -10), new Vector3(x, 0, 14)));
        for (int z = -10; z <= 14; z++) strokes.Add(Open(new Vector3(-14, 0, z), new Vector3(14, 0, z)));
        for (int x = -14; x <= 14; x += 2) strokes.Add(Open(new Vector3(x, 0, 8), new Vector3(x, 9, 8)));
        for (int y = 1; y <= 9; y += 2) strokes.Add(Open(new Vector3(-14, y, 8), new Vector3(14, y, 8)));

        TeaserNeonDrawing grid = Drawing("Grid", null, new Color(0.03f, 0.25f, 0.9f), 0.02f, strokes);
        grid.altColor = new Color(0.9f, 0.18f, 0.01f);
        Animate(grid.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(2.5f, 1), K(10, 1));
        AddCurve(grid.gameObject, typeof(TeaserNeonDrawing), "tintBlend", K(0, 0), K(5.6f, 0), K(7, 1), K(10, 1));
    }

    private static void BuildRoom()
    {
        var bench = new List<TeaserNeonDrawing.Stroke>
        {
            // right-hand work bench
            Closed(V(2.8f, 1.5f, 2), V(6.4f, 1.5f, 2), V(6.4f, 1.5f, 3.4f), V(2.8f, 1.5f, 3.4f)),
            Open(V(3, 1.5f, 2), V(3, 0, 2)), Open(V(6.2f, 1.5f, 2), V(6.2f, 0, 2)),
            // two flasks and a shelf
            Closed(V(3.4f, 1.5f, 2.5f), V(4.1f, 1.5f, 2.5f), V(3.85f, 2.0f, 2.5f), V(3.85f, 2.35f, 2.5f), V(3.65f, 2.35f, 2.5f), V(3.65f, 2.0f, 2.5f)),
            Closed(V(4.7f, 1.5f, 2.5f), V(5.1f, 1.5f, 2.5f), V(5.1f, 2.5f, 2.5f), V(4.7f, 2.5f, 2.5f)),
            Open(V(3, 3.6f, 3.4f), V(6.4f, 3.6f, 3.4f))
        };
        TeaserNeonDrawing lab = Drawing("Lab", null, new Color(0.05f, 0.9f, 1.2f), 0.03f, bench);
        Animate(lab.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(0.8f, 0), K(3, 1), K(10, 1));

        var frame = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(V(-6.4f, 1.6f, 4), V(-2.8f, 1.6f, 4), V(-2.8f, 4.8f, 4), V(-6.4f, 4.8f, 4)),
            Open(V(-4.6f, 1.6f, 4), V(-4.6f, 4.8f, 4)),
            Open(V(-6.4f, 3.9f, 4), V(-2.8f, 3.9f, 4))
        };
        TeaserNeonDrawing window = Drawing("Window", null, new Color(0.05f, 0.9f, 1.2f), 0.045f, frame);
        window.altColor = new Color(6f, 3f, 0.8f);
        Animate(window.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(0.8f, 0), K(2.6f, 1), K(10, 1));
        AddCurve(window.gameObject, typeof(TeaserNeonDrawing), "tintBlend", K(0, 0), K(4.9f, 0), K(5.15f, 1), K(7, 0.6f), K(10, 0.4f));
    }

    private static void BuildCabinet()
    {
        var s = new List<TeaserNeonDrawing.Stroke>();
        // side profile (z, y), drawn on both sides and joined across
        Vector2[] side = { new Vector2(0, 0), new Vector2(0, 1.45f), new Vector2(-0.3f, 1.6f), new Vector2(0.15f, 1.85f),
                           new Vector2(0.3f, 3.0f), new Vector2(0, 3.1f), new Vector2(0, 3.6f), new Vector2(1.2f, 3.6f), new Vector2(1.2f, 0) };
        foreach (float x in new[] { -1f, 1f })
        {
            var pts = new Vector3[side.Length];
            for (int i = 0; i < side.Length; i++) pts[i] = V(x, side[i].y, side[i].x);
            s.Add(Closed(pts));
        }
        for (int i = 0; i < side.Length; i++) s.Add(Open(V(-1, side[i].y, side[i].x), V(1, side[i].y, side[i].x)));
        // coin door, two joysticks, seed slot on top
        s.Add(Closed(V(-0.4f, 0.3f, 0), V(0.4f, 0.3f, 0), V(0.4f, 1.1f, 0), V(-0.4f, 1.1f, 0)));
        s.Add(Open(V(-0.5f, 1.72f, -0.08f), V(-0.5f, 2.0f, -0.12f)));
        s.Add(Open(V(0.5f, 1.72f, -0.08f), V(0.5f, 2.0f, -0.12f)));
        s.Add(Closed(Circle(V(0, 3.6f, 0.6f), 0.3f, Vector3.right, Vector3.forward)));
        TeaserNeonDrawing body = Drawing("Cabinet", null, new Color(0.1f, 1.8f, 2.4f), 0.035f, s);
        Animate(body.gameObject, typeof(TeaserNeonDrawing), "reveal", K(0, 0), K(1.2f, 0), K(3.2f, 1), K(10, 1));

        var screen = new List<TeaserNeonDrawing.Stroke> { Closed(V(-0.75f, 1.95f, 0.14f), V(0.75f, 1.95f, 0.14f), V(0.75f, 2.9f, 0.27f), V(-0.75f, 2.9f, 0.27f)) };
        for (int i = 1; i < 7; i++)
        {
            float t = i / 7f;
            float y = Mathf.Lerp(1.95f, 2.9f, t), z = Mathf.Lerp(0.14f, 0.27f, t);
            screen.Add(Open(V(-0.68f, y, z), V(0.68f, y, z)));
        }
        TeaserNeonDrawing glow = Drawing("Cabinet_Screen", null, new Color(2.5f, 2.8f, 3f), 0.03f, screen);
        Animate(glow.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 0), K(4.2f, 0), K(4.35f, 1), K(4.45f, 0.1f), K(4.7f, 1), K(6.2f, 1), K(6.35f, 0.15f), K(6.5f, 0.8f), K(10, 0.5f));
    }

    private static void BuildSeedAndHand()
    {
        // seed: three tilted rings
        var rings = new List<TeaserNeonDrawing.Stroke>
        {
            Closed(Circle(Vector3.zero, 0.15f, Vector3.right, Vector3.up)),
            Closed(Circle(Vector3.zero, 0.15f, Vector3.right, new Vector3(0, 0.4f, 0.9f).normalized)),
            Closed(Circle(Vector3.zero, 0.15f, Vector3.up, new Vector3(0.9f, 0, 0.4f).normalized))
        };
        TeaserNeonDrawing seed = Drawing("Seed", null, new Color(4f, 4f, 4f), 0.03f, rings);
        TeaserPath seedPath = seed.gameObject.AddComponent<TeaserPath>();
        seedPath.points = new[] { V(0, 7.4f, 0.6f), V(0, 4.45f, 0.6f), V(0, 3.45f, 0.6f) };
        Animate(seed.gameObject, typeof(TeaserPath), "progress", K(0, 0), K(1.8f, 0), K(3.4f, 1), K(3.7f, 1), K(4.2f, 2), K(10, 2));
        AddCurve(seed.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(1.75f, 0), K(1.9f, 1), K(4.1f, 1), K(4.3f, 0), K(10, 0));

        // hand: one contour. The seed sits at (0, -0.04) of this drawing.
        float[] xy =
        {
            1.55f,2.60f, 1.15f,1.75f, 0.80f,1.45f, 0.45f,1.20f, 0.12f,0.85f, -0.12f,0.52f, -0.24f,0.24f, -0.20f,0.10f, -0.08f,0.12f,
            0.02f,0.30f, 0.22f,0.56f, 0.48f,0.76f, 0.56f,0.70f, 0.42f,0.46f, 0.30f,0.22f, 0.22f,0.00f, 0.24f,-0.14f, 0.36f,-0.14f,
            0.50f,0.04f, 0.68f,0.32f, 0.86f,0.60f, 0.92f,0.74f, 1.00f,0.52f, 1.00f,0.28f, 1.08f,0.18f, 1.18f,0.26f, 1.22f,0.54f,
            1.24f,0.82f, 1.36f,0.66f, 1.40f,0.46f, 1.50f,0.42f, 1.57f,0.52f, 1.56f,0.80f, 1.52f,1.14f, 1.70f,1.60f, 2.20f,2.40f
        };
        var contour = new Vector3[xy.Length / 2];
        for (int i = 0; i < contour.Length; i++) contour[i] = V(xy[i * 2], xy[i * 2 + 1], 0);
        TeaserNeonDrawing hand = Drawing("Hand", null, new Color(0.2f, 2f, 3f), 0.04f, new List<TeaserNeonDrawing.Stroke> { Open(contour) });
        TeaserPath handPath = hand.gameObject.AddComponent<TeaserPath>();
        handPath.points = new[] { V(0, 7.44f, 0.6f), V(0, 4.49f, 0.6f) };
        Animate(hand.gameObject, typeof(TeaserPath), "progress", K(0, 0), K(1.8f, 0), K(3.4f, 1), K(4.0f, 1), K(5, 0), K(10, 0));
        AddCurve(hand.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(1.75f, 0), K(2.2f, 1), K(4.5f, 1), K(5, 0), K(10, 0));
    }

    private static void BuildBlast()
    {
        // mushroom cloud, pivot on the horizon inside the window
        float[] xy = { -0.16f,0, -0.12f,0.7f, -0.22f,1.1f, -0.55f,1.05f, -0.85f,1.3f, -0.72f,1.65f, -0.45f,1.72f, -0.3f,2.0f, 0.05f,2.1f,
                       0.35f,1.95f, 0.5f,1.75f, 0.8f,1.62f, 0.88f,1.3f, 0.6f,1.05f, 0.22f,1.1f, 0.12f,0.7f, 0.16f,0 };
        var pts = new Vector3[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = V(xy[i * 2], xy[i * 2 + 1], 0);
        TeaserNeonDrawing cloud = Drawing("Blast_Cloud", null, new Color(5f, 1.6f, 0.15f), 0.05f,
            new List<TeaserNeonDrawing.Stroke> { Open(pts), Open(V(-1.7f, 0, 0), V(1.7f, 0, 0)) });
        cloud.transform.position = V(-4.6f, 2.1f, 4f);
        TeaserGrow rise = cloud.gameObject.AddComponent<TeaserGrow>();
        rise.startScale = V(0.15f, 0.05f, 1f);
        rise.endScale = V(1f, 1.15f, 1f);
        Animate(cloud.gameObject, typeof(TeaserGrow), "progress", K(0, 0), K(5, 0), K(8.5f, 1), K(10, 1));
        AddCurve(cloud.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(4.95f, 0), K(5.05f, 1), K(10, 1));

        // shock ring rolling across the floor
        TeaserNeonDrawing ring = Drawing("Blast_Ring", null, new Color(6f, 2f, 0.2f), 0.09f,
            new List<TeaserNeonDrawing.Stroke> { Closed(Circle(Vector3.zero, 1f, Vector3.right, Vector3.forward)) });
        ring.transform.position = V(-4.6f, 0.03f, 4f);
        TeaserGrow grow = ring.gameObject.AddComponent<TeaserGrow>();
        grow.startScale = V(0.1f, 1f, 0.1f);
        grow.endScale = V(18f, 1f, 18f);
        Animate(ring.gameObject, typeof(TeaserGrow), "progress", K(0, 0), K(5.5f, 0), K(8, 1), K(10, 1));
        AddCurve(ring.gameObject, typeof(TeaserNeonDrawing), "opacity", K(0, 0), K(5.45f, 0), K(5.55f, 1), K(7.2f, 1), K(8, 0), K(10, 0));
    }

    // ---------------- helpers ----------------

    private static TeaserNeonDrawing Drawing(string name, Transform parent, Color color, float width, List<TeaserNeonDrawing.Stroke> strokes)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        TeaserNeonDrawing d = go.AddComponent<TeaserNeonDrawing>();
        d.color = color;
        d.width = width;
        d.material = s_Line;
        d.strokes = strokes;
        d.RebuildLines();
        return d;
    }

    private static Keyframe K(float time, float value) { return new Keyframe(time, value, 0f, 0f); }   // eased in and out

    // One animation track per object, one clip covering the whole timeline.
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
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(TimelinePath))
        {
            AnimationClip anim = asset as AnimationClip;
            if (anim != null && anim.name == target.name + "_Anim") { SetCurve(anim, type, field, keys); return; }
        }
        foreach (TrackAsset track in s_Timeline.GetOutputTracks())
        {
            if (!(track is AnimationTrack) || track.name != target.name) continue;
            foreach (TimelineClip clip in track.GetClips()) { SetCurve(clip.animationClip, type, field, keys); return; }
        }
        Debug.LogError("EKA-87 builder: no clip found for " + target.name);
    }

    private static void SetCurve(AnimationClip clip, System.Type type, string field, Keyframe[] keys)
    {
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", type, field), new AnimationCurve(keys));
    }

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
