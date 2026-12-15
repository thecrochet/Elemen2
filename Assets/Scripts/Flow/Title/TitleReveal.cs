using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// TitleReveal: the end of the tutorial (CINE3). The title frame is born from the world, then the game is in the HUB.
//   0) Play() (from TitleCard.Show, at the start of the ceremony's title move): the HUB starts loading in the background.
//   1) the camera pulls far back (the ceremony moves it, PullBackTime seconds).
//   2) the last picture is frozen (a screenshot shown full screen) and the outline of the lit route is measured on it.
//   3) glowing lines trace that outline (TraceTime), then straighten into the title frame (MorphTime).
//   4) at the start of the straightening the HUB is switched on, UNDER the frozen picture (its hitch is hidden there);
//      once the HUB's TitleScreen is ready, the frozen picture fades away under the moving lines.
//   5) the lines land exactly on the HUB's frame (both read M_Title_Frame), the HUB takes over, this object is deleted.
// This object is a root object with a Screen Space Overlay canvas (above everything) holding Frozen and Trace.
// It keeps itself alive through the scene change (DontDestroyOnLoad) and deletes itself at the end.
public class TitleReveal : MonoBehaviour
{
    [Header("Scene")]
    [Tooltip("The scene of the title (must be in the Build Settings).")]
    public string HubSceneName = "HUB";

    [Header("Links")]
    [Tooltip("The level geometry whose outline is traced (every visible mesh under these objects). Not the props.")]
    public Transform[] RouteRoots;
    [Tooltip("The traced lines (full screen, material M_Title_Trace).")]
    public TitleTrace Trace;
    [Tooltip("Full-screen RawImage that shows the frozen last picture of the tutorial.")]
    public RawImage Frozen;
    [Tooltip("M_Title_Frame: where the frame is (the same material as the HUB's title).")]
    public Material FrameLayout;

    [Header("Timing (seconds)")]
    [Tooltip("Time from Play() to the first line: the camera pull-back of the ceremony (its Title Move Time).")]
    [Min(0f)] public float PullBackTime = 4f;
    [Tooltip("The lines run along the route.")]
    [Min(0.05f)] public float TraceTime = 0.5f;
    [Tooltip("The lines straighten into the frame. The HUB is switched on at the start of it.")]
    [Min(0.1f)] public float MorphTime = 1f;
    [Tooltip("The frozen picture fades to the HUB once the HUB is ready.")]
    [Min(0.05f)] public float FrozenFadeTime = 0.5f;
    [Tooltip("At the end the traced lines fade into the HUB's own frame.")]
    [Min(0.01f)] public float HandOverTime = 0.15f;
    [Tooltip("Safety: give up waiting for the HUB after this long.")]
    [Min(1f)] public float ReadyTimeout = 8f;

    [Header("Outline")]
    [Tooltip("Points along each edge of the outline.")]
    [Range(16, 256)] public int Points = 96;

    private bool _playing;
    private AsyncOperation _load;
    private RenderTexture _shot;
    private readonly WaitForEndOfFrame _endOfFrame = new WaitForEndOfFrame();

    // scratch lists for the outline (used once)
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<int> _triangles = new List<int>();
    private readonly List<Vector3> _projected = new List<Vector3>();

    private void Awake()
    {
        if (Trace == null || Frozen == null)
            Debug.LogWarning("TitleReveal: Trace or Frozen is not linked, the reveal will only load the HUB.", this);

        if (Frozen != null) Frozen.enabled = false;
        if (Trace != null) Trace.SetState(0f, 0f, 0f);
    }

    private void OnDestroy()
    {
        if (_shot != null)
        {
            _shot.Release();
            Destroy(_shot);
        }
    }

    [ContextMenu("Test in Play mode: Play")]
    public void Play()
    {
        if (!Application.isPlaying || _playing) return;

        if (!Application.CanStreamedLevelBeLoaded(HubSceneName))
        {
            Debug.LogWarning("TitleReveal: the scene '" + HubSceneName + "' is not in the Build Settings.", this);
            return;
        }

        _playing = true;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        _load = SceneManager.LoadSceneAsync(HubSceneName, LoadSceneMode.Single);
        if (_load != null) _load.allowSceneActivation = false;

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // ---- 1) the pull-back (the ceremony moves the camera) ----
        for (float t = 0f; t < PullBackTime; t += Time.deltaTime)
            yield return null;

        // ---- 2) freeze the last picture, measure the outline of the route on it ----
        yield return _endOfFrame;
        Camera camera = CameraView.GameCamera();
        Freeze();

        float aspect = Screen.width / (float)Mathf.Max(Screen.height, 1);
        if (Trace != null && camera != null)
        {
            Outline(camera, out Vector2[] top, out Vector2[] bottom);
            TitleLayout.FrameRects(FrameLayout, aspect, out Rect outer, out Rect inner);
            Trace.SetShape(top, bottom, outer, inner, aspect);
        }

        HubFadeIn.AnnounceLeave();   // the music moves on to the hub track (no white screen)

        // ---- 3) the lines run along the route ----
        for (float t = 0f; t < TraceTime; t += Time.deltaTime)
        {
            if (Trace != null) Trace.SetState(Smooth(t / TraceTime), 0f, 1f);
            yield return null;
        }

        // ---- 4) the lines straighten into the frame; the HUB is switched on under the frozen picture ----
        TitleScreen.RequestTitle(true);
        if (_load != null) _load.allowSceneActivation = true;

        float morph = 0f;
        float fade = 0f;
        float waited = 0f;

        while (morph < 1f || fade < 1f)
        {
            // the first frames of the new scene are long: slow down instead of jumping
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            morph = Mathf.Min(1f, morph + dt / MorphTime);

            TitleScreen screen = TitleScreen.Current;
            if (screen != null && screen.Ready)
            {
                fade = Mathf.Min(1f, fade + dt / FrozenFadeTime);
            }
            else
            {
                waited += dt;
                if (waited > ReadyTimeout) break;
            }

            if (Frozen != null) Frozen.color = new Color(1f, 1f, 1f, 1f - Smooth(fade));
            if (Trace != null) Trace.SetState(1f, morph, 1f);
            yield return null;
        }

        // ---- 5) the HUB draws the same frame now; our lines fade into it ----
        if (TitleScreen.Current != null) TitleScreen.Current.FrameFormed();
        if (Frozen != null) Frozen.enabled = false;

        for (float t = 0f; t < HandOverTime; t += Time.unscaledDeltaTime)
        {
            if (Trace != null) Trace.SetState(1f, 1f, 1f - t / HandOverTime);
            yield return null;
        }

        Destroy(gameObject);
    }

    // The picture on screen right now, shown full screen
    private void Freeze()
    {
        if (Frozen == null) return;

        _shot = new RenderTexture(Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1), 0, RenderTextureFormat.ARGB32);
        ScreenCapture.CaptureScreenshotIntoRenderTexture(_shot);

        Frozen.texture = _shot;
        // on DirectX / Vulkan / Metal the captured picture is upside down
        Frozen.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
        Frozen.color = Color.white;
        Frozen.enabled = true;
    }

    // ------------------------------------------------------------------
    // THE OUTLINE: the top and bottom edge of the route as seen by the camera (screen shares, left to right)
    // ------------------------------------------------------------------
    private void Outline(Camera camera, out Vector2[] top, out Vector2[] bottom)
    {
        int count = Points + 1;
        float[] high = new float[count];
        float[] low = new float[count];
        for (int i = 0; i < count; i++)
        {
            high[i] = float.MinValue;
            low[i] = float.MaxValue;
        }

        // pass 1: how wide the route is on screen
        float left = float.MaxValue;
        float right = float.MinValue;
        ForEachMesh(camera, (a, b) =>
        {
            if (a.z > 0f) { left = Mathf.Min(left, a.x); right = Mathf.Max(right, a.x); }
            if (b.z > 0f) { left = Mathf.Min(left, b.x); right = Mathf.Max(right, b.x); }
        });

        top = new Vector2[count];
        bottom = new Vector2[count];

        if (right <= left)
        {
            // nothing to trace: a short line in the middle of the screen
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(0.3f, 0.7f, i / (float)Points);
                top[i] = new Vector2(x, 0.505f);
                bottom[i] = new Vector2(x, 0.495f);
            }
            return;
        }

        left = Mathf.Max(left, 0.01f);
        right = Mathf.Min(right, 0.99f);
        float step = (right - left) / Points;

        // pass 2: every edge of every triangle marks the columns it crosses
        ForEachMesh(camera, (a, b) =>
        {
            if (a.z <= 0f || b.z <= 0f) return;

            Mark(a.x, a.y);
            Mark(b.x, b.y);

            float x0 = Mathf.Min(a.x, b.x);
            float x1 = Mathf.Max(a.x, b.x);
            if (x1 - x0 < 1e-6f) return;

            int first = Mathf.Max(0, Mathf.CeilToInt((x0 - left) / step));
            int last = Mathf.Min(Points, Mathf.FloorToInt((x1 - left) / step));
            for (int i = first; i <= last; i++)
            {
                float x = left + step * i;
                float y = Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                high[i] = Mathf.Max(high[i], y);
                low[i] = Mathf.Min(low[i], y);
            }
        });

        void Mark(float x, float y)
        {
            int i = Mathf.RoundToInt((x - left) / step);
            if (i < 0 || i > Points) return;
            high[i] = Mathf.Max(high[i], y);
            low[i] = Mathf.Min(low[i], y);
        }

        FillGaps(high);
        FillGaps(low);

        for (int i = 0; i < count; i++)
        {
            float x = left + step * i;
            top[i] = new Vector2(x, Mathf.Clamp(high[i], 0.01f, 0.99f));
            bottom[i] = new Vector2(x, Mathf.Clamp(low[i], 0.01f, 0.99f));
        }
    }

    // Calls edge(a, b) for every edge of every visible mesh under RouteRoots, in viewport space (z > 0 = in front)
    private void ForEachMesh(Camera camera, System.Action<Vector3, Vector3> edge)
    {
        if (RouteRoots == null) return;

        foreach (Transform root in RouteRoots)
        {
            if (root == null) continue;

            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(false))
            {
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                Mesh mesh = filter.sharedMesh;
                if (renderer == null || !renderer.enabled || mesh == null) continue;

                if (mesh.isReadable) MeshEdges(camera, filter.transform, mesh, edge);
                else BoundsEdges(camera, renderer.bounds, edge);
            }
        }
    }

    private void MeshEdges(Camera camera, Transform transform, Mesh mesh, System.Action<Vector3, Vector3> edge)
    {
        mesh.GetVertices(_vertices);
        _projected.Clear();
        for (int i = 0; i < _vertices.Count; i++)
            _projected.Add(camera.WorldToViewportPoint(transform.TransformPoint(_vertices[i])));

        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;

            mesh.GetTriangles(_triangles, sub);
            for (int i = 0; i + 2 < _triangles.Count; i += 3)
            {
                Vector3 a = _projected[_triangles[i]];
                Vector3 b = _projected[_triangles[i + 1]];
                Vector3 c = _projected[_triangles[i + 2]];
                edge(a, b);
                edge(b, c);
                edge(c, a);
            }
        }
    }

    private static readonly int[] BoxEdges = { 0, 1, 1, 3, 3, 2, 2, 0, 4, 5, 5, 7, 7, 6, 6, 4, 0, 4, 1, 5, 2, 6, 3, 7 };

    private void BoundsEdges(Camera camera, Bounds bounds, System.Action<Vector3, Vector3> edge)
    {
        _projected.Clear();
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                                         (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                                         (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            _projected.Add(camera.WorldToViewportPoint(corner));
        }

        for (int i = 0; i < BoxEdges.Length; i += 2)
            edge(_projected[BoxEdges[i]], _projected[BoxEdges[i + 1]]);
    }

    // columns that no edge crossed take the value between their neighbours
    private static void FillGaps(float[] values)
    {
        int count = values.Length;
        int previous = -1;

        for (int i = 0; i < count; i++)
        {
            if (values[i] == float.MinValue || values[i] == float.MaxValue) continue;

            if (previous == -1)
            {
                for (int j = 0; j < i; j++) values[j] = values[i];
            }
            else if (i - previous > 1)
            {
                for (int j = previous + 1; j < i; j++)
                    values[j] = Mathf.Lerp(values[previous], values[i], (j - previous) / (float)(i - previous));
            }
            previous = i;
        }

        if (previous == -1)
        {
            for (int j = 0; j < count; j++) values[j] = 0.5f;
            return;
        }

        for (int j = previous + 1; j < count; j++) values[j] = values[previous];
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
