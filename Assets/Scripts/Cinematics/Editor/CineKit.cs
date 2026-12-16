#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

// EDITOR ONLY. Shared helper library for all EKA-87 cinematic builders.
// Keeps scene setup, neon drawings, Timeline tracks, cameras, Catmull-Rom smoothing,
// overlay flashes and the full stroke font in one place.
public static class CineKit
{
    public static string Folder { get; private set; }
    public static string FilmName { get; private set; }
    public static double Length { get; private set; }
    public static Material LineMaterial { get; private set; }
    public static TimelineAsset Timeline { get; private set; }
    public static PlayableDirector Director { get; private set; }
    public static CinemachineBrain Brain { get; private set; }
    public static CinemachineTrack CameraTrack { get; private set; }

    // ------------------------------------------------------------------
    // FOLDER & SCENE LIFECYCLE
    // ------------------------------------------------------------------

    // Returns Assets/Cinematics/<baseName>, or _2, _3... if that folder already exists.
    public static string FreeFolder(string baseName)
    {
        string root = baseName.StartsWith("Assets/", StringComparison.Ordinal)
            ? baseName.TrimEnd('/')
            : "Assets/Cinematics/" + baseName.Trim('/');
        string folder = root;
        int i = 2;
        while (AssetDatabase.IsValidFolder(folder))
        {
            folder = root + "_" + i;
            i++;
        }
        return folder;
    }

    // Creates the new folder, empty scene, NeonLine material, Timeline, Director,
    // black HDR Main Camera with CinemachineBrain, Cameras track, and Bloom Volume.
    // Returns false if the shader is missing or the user cancels saving the current scene.
    public static bool Begin(string folder, double length, string filmName = null)
    {
        Shader shader = Shader.Find("EKA87/NeonLine");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("EKA-87 Cinematics",
                "Shader EKA87/NeonLine not found. Import TeaserNeonLine.shader first.", "OK");
            return false;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        Folder = folder.TrimEnd('/');
        Length = length;
        FilmName = string.IsNullOrEmpty(filmName)
            ? System.IO.Path.GetFileName(Folder)
            : filmName;

        EnsureFolder(Folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        LineMaterial = new Material(shader);
        AssetDatabase.CreateAsset(LineMaterial, Folder + "/M_" + FilmName + "_NeonLine.mat");

        Timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(Timeline, Folder + "/EKA87_" + FilmName + ".playable");

        Director = new GameObject(FilmName + "_Director").AddComponent<PlayableDirector>();
        Director.playableAsset = Timeline;
        Director.extrapolationMode = DirectorWrapMode.Hold;

        // Black HDR camera with post-processing and Cut-blend CinemachineBrain.
        GameObject main = new GameObject("Main Camera");
        main.tag = "MainCamera";
        Camera cam = main.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        main.AddComponent<AudioListener>();
        Brain = main.AddComponent<CinemachineBrain>();
        Brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        CameraTrack = Timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
        Director.SetGenericBinding(CameraTrack, Brain);

        // Global Bloom Volume matching the teaser.
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Folder + "/EKA87_" + FilmName + "_Volume.asset");
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = 1.2f;
        bloom.threshold.value = 0.9f;
        bloom.scatter.value = 0.65f;
        AssetDatabase.AddObjectToAsset(bloom, profile);

        Volume volume = new GameObject(FilmName + "_Bloom").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;

        return true;
    }

    // Saves assets and the scene, selects the Director, and logs instructions.
    public static void Finish(string sceneName = null)
    {
        string name = string.IsNullOrEmpty(sceneName) ? "EKA87_" + FilmName : sceneName;
        EditorUtility.SetDirty(Timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Folder + "/" + name + ".unity");
        Selection.activeGameObject = Director.gameObject;
        Debug.Log("EKA-87 " + FilmName + " built in " + Folder +
            ". Select " + Director.name + " and open Window > Sequencing > Timeline.");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    // ------------------------------------------------------------------
    // DRAWINGS & SHAPES
    // ------------------------------------------------------------------

    public static TeaserNeonDrawing Drawing(
        string name,
        Transform parent,
        Color color,
        float width,
        List<TeaserNeonDrawing.Stroke> strokes,
        params Color[] palette)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        TeaserNeonDrawing d = go.AddComponent<TeaserNeonDrawing>();
        d.color = color;
        d.width = width;
        d.material = LineMaterial;
        d.strokes = strokes;
        if (palette != null && palette.Length > 0) d.palette = palette;
        d.RebuildLines();
        return d;
    }

    public static TeaserNeonDrawing.Stroke Open(params Vector3[] p)
    {
        return new TeaserNeonDrawing.Stroke { points = p, closed = false };
    }

    public static TeaserNeonDrawing.Stroke Closed(params Vector3[] p)
    {
        return new TeaserNeonDrawing.Stroke { points = p, closed = true };
    }

    public static Vector3[] Circle(Vector3 centre, float radius, Vector3 a, Vector3 b, int segments = 48)
    {
        var p = new Vector3[segments];
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)segments * Mathf.PI * 2f;
            p[i] = centre + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * radius;
        }
        return p;
    }

    // Centripetal Catmull-Rom smoothing (alpha = 0.5) so organic shapes stay smooth without loops.
    public static Vector3[] Smooth(Vector3[] points, bool closed, int steps = 6)
    {
        if (points == null || points.Length < 3 || steps <= 1)
            return points == null ? Array.Empty<Vector3>() : (Vector3[])points.Clone();

        int n = points.Length;
        int segmentCount = closed ? n : n - 1;
        var result = new List<Vector3>(segmentCount * steps + 1);

        for (int i = 0; i < segmentCount; i++)
        {
            Vector3 p1 = points[i];
            Vector3 p2 = points[(i + 1) % n];
            Vector3 p0 = closed
                ? points[(i - 1 + n) % n]
                : (i == 0 ? p1 + (p1 - p2) : points[i - 1]);
            Vector3 p3 = closed
                ? points[(i + 2) % n]
                : (i + 2 >= n ? p2 + (p2 - p1) : points[i + 2]);

            float t0 = 0f;
            float t1 = t0 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p0, p1)), 1e-4f);
            float t2 = t1 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p1, p2)), 1e-4f);
            float t3 = t2 + Mathf.Max(Mathf.Sqrt(Vector3.Distance(p2, p3)), 1e-4f);

            for (int s = 0; s < steps; s++)
            {
                float t = Mathf.Lerp(t1, t2, s / (float)steps);
                result.Add(EvalCatmullRom(p0, p1, p2, p3, t0, t1, t2, t3, t));
            }
        }

        if (!closed) result.Add(points[n - 1]);
        return result.ToArray();
    }

    // 2D convenience overload (places points on local Z = z).
    public static Vector3[] Smooth(Vector2[] points, bool closed, int steps = 6, float z = 0f)
    {
        if (points == null) return Array.Empty<Vector3>();
        var pts = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++) pts[i] = new Vector3(points[i].x, points[i].y, z);
        return Smooth(pts, closed, steps);
    }

    private static Vector3 EvalCatmullRom(
        Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
        float t0, float t1, float t2, float t3, float t)
    {
        Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
        Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
        Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;

        Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
        Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;

        return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
    }

    // ------------------------------------------------------------------
    // OVERLAY FLASH / FADE
    // ------------------------------------------------------------------

    // Full-screen Screen Space Overlay Canvas with a solid Image and CanvasGroup.
    // Animate CanvasGroup.m_Alpha on the returned CanvasGroup's GameObject.
    public static CanvasGroup Flash(string name, Color color)
    {
        GameObject go = new GameObject(name);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasGroup group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(go.transform, false);
        RectTransform rt = fill.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = fill.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        return group;
    }

    // ------------------------------------------------------------------
    // CAMERAS & TIMELINE ANIMATION
    // ------------------------------------------------------------------

    public static CinemachineCamera ShotCamera(
        string name,
        Vector3 from,
        Vector3 to,
        Vector3 lookFrom,
        Vector3 lookTo,
        float rollFrom = 0f,
        float rollTo = 0f,
        float fov = 40f)
    {
        GameObject go = new GameObject(name);
        CinemachineCamera vcam = go.AddComponent<CinemachineCamera>();
        vcam.Lens.FieldOfView = fov;
        TeaserCameraMove move = go.AddComponent<TeaserCameraMove>();
        move.startPosition = from;
        move.endPosition = to;
        move.startLookAt = lookFrom;
        move.endLookAt = lookTo;
        move.startRoll = rollFrom;
        move.endRoll = rollTo;
        go.transform.position = from;
        Vector3 dir = lookFrom - from;
        go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.001f ? dir : Vector3.forward);
        return vcam;
    }

    public static void Shot(CinemachineTrack track, CinemachineCamera cam, double start, double duration, string name)
    {
        TimelineClip clip = track.CreateClip<CinemachineShot>();
        clip.start = start;
        clip.duration = duration;
        clip.displayName = name;
        CinemachineShot shot = (CinemachineShot)clip.asset;
        shot.VirtualCamera.exposedName = GUID.Generate().ToString();
        Director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
    }

    public static void Shot(CinemachineCamera cam, double start, double duration, string name)
    {
        Shot(CameraTrack, cam, start, duration, name);
    }

    // One animation track per object, one clip covering the whole Timeline.
    // Track names match GameObject names, so keep animated object names unique.
    public static void Animate(GameObject target, Type type, string field, params Keyframe[] keys)
    {
        Animator animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();

        AnimationClip anim = new AnimationClip { name = target.name + "_Anim", frameRate = 60f };
        SetCurve(anim, type, field, keys);
        AssetDatabase.AddObjectToAsset(anim, Timeline);

        AnimationTrack track = Timeline.CreateTrack<AnimationTrack>(null, target.name);
        TimelineClip clip = track.CreateClip(anim);
        clip.start = 0;
        clip.duration = Length;
        clip.displayName = target.name;
        Director.SetGenericBinding(track, animator);
    }

    // Adds another curve to the clip made by Animate for this object (or creates one if none exists).
    public static void AddCurve(GameObject target, Type type, string field, params Keyframe[] keys)
    {
        foreach (TrackAsset track in Timeline.GetOutputTracks())
        {
            if (!(track is AnimationTrack) || track.name != target.name) continue;
            foreach (TimelineClip clip in track.GetClips())
            {
                SetCurve(clip.animationClip, type, field, keys);
                return;
            }
        }
        Animate(target, type, field, keys);
    }

    public static void FadeAt(TeaserNeonDrawing d, float t0, float t1)
    {
        AddCurve(d.gameObject, typeof(TeaserNeonDrawing), "opacity",
            K(0, 1), K(t0, 1), K(t1, 0), K((float)Length, 0));
    }

    private static void SetCurve(AnimationClip clip, Type type, string field, Keyframe[] keys)
    {
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", type, field), new AnimationCurve(keys));
    }

    // ------------------------------------------------------------------
    // SHORTHAND HELPERS
    // ------------------------------------------------------------------

    public static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
    public static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    public static Keyframe K(float time, float value) { return new Keyframe(time, value, 0f, 0f); }
    public static Keyframe KS(float time, float value, float slope) { return new Keyframe(time, value, slope, slope); }
    public static float R(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

    // ------------------------------------------------------------------
    // FULL STROKE FONT (A-Z, 0-9, ?, !, -, . and space)
    // Every letter sits in a 0.6 wide by 1.0 tall box, spaced 0.88 * height.
    // E, K, A, P, R, S, T, 8, 7 and - are copied exactly from the teaser.
    // ------------------------------------------------------------------

    private struct G
    {
        public bool closed;
        public float[] p;
        public G(bool closed, params float[] p) { this.closed = closed; this.p = p; }
    }

    public static float TextWidth(string text, float height)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return text.Length * 0.88f * height - 0.28f * height;
    }

    public static List<TeaserNeonDrawing.Stroke> Text(string text, float height, float x0, float y0, float z)
    {
        var list = new List<TeaserNeonDrawing.Stroke>();
        if (string.IsNullOrEmpty(text)) return list;

        float x = x0;
        foreach (char raw in text)
        {
            char ch = char.ToUpperInvariant(raw);
            foreach (G g in Glyph(ch))
            {
                var pts = new Vector3[g.p.Length / 2];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = V(x + g.p[i * 2] * height, y0 + g.p[i * 2 + 1] * height, z);
                list.Add(new TeaserNeonDrawing.Stroke { points = pts, closed = g.closed });
            }
            x += 0.88f * height;
        }
        return list;
    }

    public static List<TeaserNeonDrawing.Stroke> CenteredText(string text, float height, float centerX, float y0, float z)
    {
        float x0 = centerX - 0.5f * TextWidth(text, height);
        return Text(text, height, x0, y0, z);
    }

    private static G[] Glyph(char c)
    {
        switch (c)
        {
            // Letters (E, K, A, P, R, S, T copied verbatim from EKA87TeaserBuilder)
            case 'A': return new[] { new G(false, 0f, 0f, 0.3f, 1f, 0.6f, 0f), new G(false, 0.12f, 0.38f, 0.48f, 0.38f) };
            case 'B': return new[]
            {
                new G(false, 0f, 0f, 0f, 1f, 0.45f, 1f, 0.58f, 0.88f, 0.58f, 0.64f, 0.45f, 0.52f, 0f, 0.52f),
                new G(false, 0.45f, 0.52f, 0.6f, 0.4f, 0.6f, 0.12f, 0.45f, 0f, 0f, 0f)
            };
            case 'C': return new[] { new G(false, 0.6f, 0.88f, 0.48f, 1f, 0.12f, 1f, 0f, 0.88f, 0f, 0.12f, 0.12f, 0f, 0.48f, 0f, 0.6f, 0.12f) };
            case 'D': return new[] { new G(true, 0f, 0f, 0f, 1f, 0.42f, 1f, 0.6f, 0.82f, 0.6f, 0.18f, 0.42f, 0f) };
            case 'E': return new[] { new G(false, 0.6f, 1f, 0f, 1f, 0f, 0f, 0.6f, 0f), new G(false, 0f, 0.5f, 0.45f, 0.5f) };
            case 'F': return new[] { new G(false, 0.6f, 1f, 0f, 1f, 0f, 0f), new G(false, 0f, 0.52f, 0.45f, 0.52f) };
            case 'G': return new[] { new G(false, 0.6f, 0.88f, 0.48f, 1f, 0.12f, 1f, 0f, 0.88f, 0f, 0.12f, 0.12f, 0f, 0.48f, 0f, 0.6f, 0.12f, 0.6f, 0.48f, 0.32f, 0.48f) };
            case 'H': return new[] { new G(false, 0f, 1f, 0f, 0f), new G(false, 0.6f, 1f, 0.6f, 0f), new G(false, 0f, 0.5f, 0.6f, 0.5f) };
            case 'I': return new[] { new G(false, 0.12f, 1f, 0.48f, 1f), new G(false, 0.3f, 1f, 0.3f, 0f), new G(false, 0.12f, 0f, 0.48f, 0f) };
            case 'J': return new[] { new G(false, 0.15f, 1f, 0.55f, 1f), new G(false, 0.45f, 1f, 0.45f, 0.12f, 0.33f, 0f, 0.12f, 0f, 0f, 0.14f) };
            case 'K': return new[] { new G(false, 0f, 1f, 0f, 0f), new G(false, 0.6f, 1f, 0f, 0.4f), new G(false, 0.15f, 0.55f, 0.6f, 0f) };
            case 'L': return new[] { new G(false, 0f, 1f, 0f, 0f, 0.6f, 0f) };
            case 'M': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.3f, 0.45f, 0.6f, 1f, 0.6f, 0f) };
            case 'N': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.6f, 0f, 0.6f, 1f) };
            case 'O': return new[] { new G(true, 0.12f, 1f, 0.48f, 1f, 0.6f, 0.88f, 0.6f, 0.12f, 0.48f, 0f, 0.12f, 0f, 0f, 0.12f, 0f, 0.88f) };
            case 'P': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.45f, 1f, 0.6f, 0.88f, 0.6f, 0.62f, 0.45f, 0.5f, 0f, 0.5f) };
            case 'Q': return new[]
            {
                new G(true, 0.12f, 1f, 0.48f, 1f, 0.6f, 0.88f, 0.6f, 0.12f, 0.48f, 0f, 0.12f, 0f, 0f, 0.12f, 0f, 0.88f),
                new G(false, 0.36f, 0.24f, 0.62f, -0.04f)
            };
            case 'R': return new[] { new G(false, 0f, 0f, 0f, 1f, 0.45f, 1f, 0.6f, 0.88f, 0.6f, 0.62f, 0.45f, 0.5f, 0f, 0.5f), new G(false, 0.3f, 0.5f, 0.6f, 0f) };
            case 'S': return new[] { new G(false, 0.6f, 0.9f, 0.45f, 1f, 0.1f, 1f, 0f, 0.88f, 0f, 0.64f, 0.1f, 0.52f, 0.5f, 0.48f, 0.6f, 0.36f, 0.6f, 0.12f, 0.5f, 0f, 0.15f, 0f, 0f, 0.1f) };
            case 'T': return new[] { new G(false, 0f, 1f, 0.6f, 1f), new G(false, 0.3f, 1f, 0.3f, 0f) };
            case 'U': return new[] { new G(false, 0f, 1f, 0f, 0.12f, 0.12f, 0f, 0.48f, 0f, 0.6f, 0.12f, 0.6f, 1f) };
            case 'V': return new[] { new G(false, 0f, 1f, 0.3f, 0f, 0.6f, 1f) };
            case 'W': return new[] { new G(false, 0f, 1f, 0.14f, 0f, 0.3f, 0.52f, 0.46f, 0f, 0.6f, 1f) };
            case 'X': return new[] { new G(false, 0f, 1f, 0.6f, 0f), new G(false, 0.6f, 1f, 0f, 0f) };
            case 'Y': return new[] { new G(false, 0f, 1f, 0.3f, 0.5f, 0.6f, 1f), new G(false, 0.3f, 0.5f, 0.3f, 0f) };
            case 'Z': return new[] { new G(false, 0f, 1f, 0.6f, 1f, 0f, 0f, 0.6f, 0f) };

            // Digits (8 and 7 copied verbatim from EKA87TeaserBuilder)
            case '0': return new[]
            {
                new G(true, 0.12f, 1f, 0.48f, 1f, 0.6f, 0.88f, 0.6f, 0.12f, 0.48f, 0f, 0.12f, 0f, 0f, 0.12f, 0f, 0.88f),
                new G(false, 0.1f, 0.15f, 0.5f, 0.85f)
            };
            case '1': return new[] { new G(false, 0.14f, 0.82f, 0.32f, 1f, 0.32f, 0f), new G(false, 0.12f, 0f, 0.52f, 0f) };
            case '2': return new[] { new G(false, 0f, 0.86f, 0.12f, 1f, 0.48f, 1f, 0.6f, 0.86f, 0.6f, 0.62f, 0f, 0f, 0.6f, 0f) };
            case '3': return new[]
            {
                new G(false, 0f, 0.88f, 0.12f, 1f, 0.48f, 1f, 0.6f, 0.88f, 0.6f, 0.62f, 0.48f, 0.52f, 0.22f, 0.52f),
                new G(false, 0.48f, 0.52f, 0.6f, 0.4f, 0.6f, 0.12f, 0.48f, 0f, 0.12f, 0f, 0f, 0.12f)
            };
            case '4': return new[] { new G(false, 0.45f, 0f, 0.45f, 1f, 0f, 0.34f, 0.6f, 0.34f) };
            case '5': return new[] { new G(false, 0.58f, 1f, 0.04f, 1f, 0f, 0.56f, 0.48f, 0.56f, 0.6f, 0.44f, 0.6f, 0.12f, 0.48f, 0f, 0.12f, 0f, 0f, 0.12f) };
            case '6': return new[] { new G(false, 0.56f, 0.9f, 0.44f, 1f, 0.12f, 1f, 0f, 0.88f, 0f, 0.12f, 0.12f, 0f, 0.48f, 0f, 0.6f, 0.12f, 0.6f, 0.42f, 0.48f, 0.54f, 0f, 0.54f) };
            case '7': return new[] { new G(false, 0f, 1f, 0.6f, 1f, 0.2f, 0f) };
            case '8': return new[]
            {
                new G(true, 0.1f, 0.52f, 0f, 0.64f, 0f, 0.88f, 0.1f, 1f, 0.5f, 1f, 0.6f, 0.88f, 0.6f, 0.64f, 0.5f, 0.52f),
                new G(true, 0.1f, 0.52f, 0f, 0.4f, 0f, 0.12f, 0.1f, 0f, 0.5f, 0f, 0.6f, 0.12f, 0.6f, 0.4f, 0.5f, 0.52f)
            };
            case '9': return new[] { new G(false, 0.04f, 0.1f, 0.16f, 0f, 0.48f, 0f, 0.6f, 0.12f, 0.6f, 0.88f, 0.48f, 1f, 0.12f, 1f, 0f, 0.88f, 0f, 0.58f, 0.12f, 0.46f, 0.6f, 0.46f) };

            // Punctuation (- copied verbatim from EKA87TeaserBuilder)
            case '-': return new[] { new G(false, 0.1f, 0.5f, 0.5f, 0.5f) };
            case '?': return new[]
            {
                new G(false, 0.05f, 0.84f, 0.16f, 1f, 0.46f, 1f, 0.58f, 0.86f, 0.58f, 0.66f, 0.3f, 0.46f, 0.3f, 0.26f),
                new G(false, 0.3f, 0.08f, 0.3f, 0.01f)
            };
            case '!': return new[] { new G(false, 0.3f, 1f, 0.3f, 0.28f), new G(false, 0.3f, 0.08f, 0.3f, 0.01f) };
            case '.': return new[] { new G(false, 0.3f, 0.08f, 0.3f, 0.01f) };
        }
        return Array.Empty<G>();   // space and anything unknown
    }
}
#endif
