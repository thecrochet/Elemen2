using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#endif

// DebugViewTools: the cheats of the Debug Menu (F1) that change what you SEE, never the game itself.
//
//   HITBOXES      the real shape of every collider around the camera. Red = kills, green = solid, yellow = trigger, blue = the ball.
//   HIDE UI       every screen interface off, for clean pictures (the menus too: show it again before you pause).
//   SLOW MOTION   50 %, 25 %, 10 %, then normal.
//   FREEZE        stops the time. NEXT FRAME moves it by one physics step (0.02 s), with the buttons you hold.
//
// The keys are in DebugKeys.cs. Nothing to place: DebugMenu adds it to itself. Empty in a final build.
public class DebugViewTools : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const int MaxColliders = 512;
    private const int MaxMeshTriangles = 400;   // a more detailed mesh is drawn as its box
    private static readonly Vector3 Around = new Vector3(45f, 30f, 12f);   // half of the zone that is drawn

    private static readonly Color Kills = new Color(1f, 0.15f, 0.15f, 1f);
    private static readonly Color Solid = new Color(0.25f, 1f, 0.4f, 0.8f);
    private static readonly Color Trigger = new Color(1f, 0.85f, 0.2f, 0.8f);
    private static readonly Color Ball = new Color(0.3f, 0.75f, 1f, 1f);

    private static readonly float[] Speeds = { 1f, 0.5f, 0.25f, 0.1f };

    public bool Hitboxes { get; private set; }
    public bool UIHidden { get; private set; }
    public bool Frozen { get; private set; }
    public float Speed => Speeds[_speed];

    private int _speed;
    private bool _stepping;      // one frame is running, the freeze comes back at its end
    private int _stepAsked;

    private Material _lines;
    private readonly Collider[] _found = new Collider[MaxColliders];
    private readonly Dictionary<Collider, Color> _colors = new Dictionary<Collider, Color>();
    private readonly Dictionary<Mesh, Vector3[]> _edges = new Dictionary<Mesh, Vector3[]>();

    private readonly List<Canvas> _hidden = new List<Canvas>();
    private float _nextLook;

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        RenderPipelineManager.endCameraRendering += DrawHitboxes;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RenderPipelineManager.endCameraRendering -= DrawHitboxes;
        Time.captureDeltaTime = 0f;
        Destroy(_lines);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        _colors.Clear();
        _edges.Clear();
        _hidden.Clear();   // the canvases of the old scene are gone
        _nextLook = 0f;
        if (Frozen) SetFrozen(false);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !DebugMenu.IsOpen)
        {
            if (keyboard[DebugKeys.Hitboxes].wasPressedThisFrame) Hitboxes = !Hitboxes;
            if (keyboard[DebugKeys.HideUI].wasPressedThisFrame) ToggleUI();
            if (keyboard[DebugKeys.SlowMotion].wasPressedThisFrame) NextSpeed();
            // not while a menu of the game has stopped the time
            if (keyboard[DebugKeys.Freeze].wasPressedThisFrame && (Frozen || Time.timeScale > 0f)) SetFrozen(!Frozen);
            if (keyboard[DebugKeys.NextFrame].wasPressedThisFrame && Frozen && !_stepping) Step();
        }

        // the game puts the normal speed back when it closes a menu: slow it down again
        if (_speed != 0 && !Frozen && Time.timeScale == 1f) Time.timeScale = Speed;

        if (UIHidden && Time.unscaledTime >= _nextLook)
        {
            _nextLook = Time.unscaledTime + 0.25f;
            HideCanvases();
        }
    }

    // the step is over, every script had its turn: the time stops again
    private void LateUpdate()
    {
        if (!_stepping || Time.frameCount <= _stepAsked) return;

        _stepping = false;
        Time.captureDeltaTime = 0f;
        if (Frozen) Time.timeScale = 0f;
    }

    // ------------------------------------------------------------------
    // TIME
    // ------------------------------------------------------------------
    public void NextSpeed()
    {
        bool running = Time.timeScale > 0f;
        _speed = (_speed + 1) % Speeds.Length;
        if (running) Time.timeScale = Speed;
    }

    public void SetFrozen(bool on)
    {
        Frozen = on;
        _stepping = false;
        Time.captureDeltaTime = 0f;
        Time.timeScale = on ? 0f : Speed;
    }

    // One frame that lasts exactly one physics step
    private void Step()
    {
        _stepping = true;
        _stepAsked = Time.frameCount;
        Time.captureDeltaTime = Time.fixedDeltaTime;
        Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------
    // UI
    // ------------------------------------------------------------------
    public void ToggleUI()
    {
        UIHidden = !UIHidden;
        if (UIHidden)
        {
            HideCanvases();
            return;
        }

        foreach (Canvas canvas in _hidden) if (canvas != null) canvas.enabled = true;
        _hidden.Clear();
    }

    // only the ones on the screen: a screen that is an object of the level stays
    private void HideCanvases()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            canvas.enabled = false;
            if (!_hidden.Contains(canvas)) _hidden.Add(canvas);
        }
    }

    // ------------------------------------------------------------------
    // HITBOXES
    // ------------------------------------------------------------------
    public void ToggleHitboxes() { Hitboxes = !Hitboxes; }

    private void DrawHitboxes(ScriptableRenderContext context, Camera eye)
    {
        if (!Hitboxes || eye != Camera.main || !PrepareLines()) return;

        // the zone around what the camera looks at: the ball's plane in a level, the front of the camera in the hub
        Vector3 middle = eye.transform.position;
        if (LevelManager.Instance != null) middle.z = 0f;
        int count = Physics.OverlapBoxNonAlloc(middle, LevelManager.Instance != null ? Around : Vector3.one * 35f, _found,
                                               Quaternion.identity, ~0, QueryTriggerInteraction.Collide);

        _lines.SetPass(0);
        GL.PushMatrix();
        GL.LoadProjectionMatrix(eye.projectionMatrix);
        GL.modelview = eye.worldToCameraMatrix;
        GL.Begin(GL.LINES);

        for (int i = 0; i < count; i++)
        {
            Collider c = _found[i];
            GL.Color(ColorOf(c));
            Matrix4x4 m = c.transform.localToWorldMatrix;

            if (c is BoxCollider box) DrawBox(m, box.center, box.size * 0.5f);
            else if (c is SphereCollider sphere) DrawBall(c.bounds.center, BiggestScale(c.transform) * sphere.radius);
            else if (c is CapsuleCollider capsule) DrawCapsule(capsule);
            else if (c is MeshCollider mesh && mesh.sharedMesh != null) DrawMesh(m, mesh.sharedMesh);
            else DrawBox(Matrix4x4.identity, c.bounds.center, c.bounds.extents);
        }

        GL.End();
        GL.PopMatrix();
    }

    private bool PrepareLines()
    {
        if (_lines != null) return true;

        Shader shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null) return false;

        _lines = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _lines.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        _lines.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        _lines.SetInt("_Cull", (int)CullMode.Off);
        _lines.SetInt("_ZWrite", 0);
        _lines.SetInt("_ZTest", (int)CompareFunction.Always);   // drawn over everything
        return true;
    }

    private Color ColorOf(Collider c)
    {
        if (_colors.TryGetValue(c, out Color color)) return color;

        if (c.GetComponentInParent<CC_ELEMENTO>() != null) color = Ball;
        else if (IsDeadly(c)) color = Kills;
        else color = c.isTrigger ? Trigger : Solid;

        _colors[c] = color;
        return color;
    }

    // the scripts that call RespawnManager.KillPlayer
    private static bool IsDeadly(Collider c)
    {
        return c.GetComponentInParent<Hazard>() != null || c.GetComponentInParent<HeatWave>() != null
            || c.GetComponentInParent<MemoryLeak>() != null || c.GetComponentInParent<PolarityPanel>() != null;
    }

    private static float BiggestScale(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
    }

    private static void Edge(Vector3 a, Vector3 b) { GL.Vertex(a); GL.Vertex(b); }

    private static void DrawBox(Matrix4x4 m, Vector3 center, Vector3 half)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = (i & 1) == 0 ? -1f : 1f, b = (i & 2) == 0 ? -1f : 1f;
            Edge(m.MultiplyPoint3x4(center + new Vector3(-half.x, half.y * a, half.z * b)), m.MultiplyPoint3x4(center + new Vector3(half.x, half.y * a, half.z * b)));
            Edge(m.MultiplyPoint3x4(center + new Vector3(half.x * a, -half.y, half.z * b)), m.MultiplyPoint3x4(center + new Vector3(half.x * a, half.y, half.z * b)));
            Edge(m.MultiplyPoint3x4(center + new Vector3(half.x * a, half.y * b, -half.z)), m.MultiplyPoint3x4(center + new Vector3(half.x * a, half.y * b, half.z)));
        }
    }

    private static void Circle(Vector3 center, Vector3 right, Vector3 up)
    {
        const int steps = 32;
        Vector3 before = center + right;
        for (int i = 1; i <= steps; i++)
        {
            float a = i * Mathf.PI * 2f / steps;
            Vector3 now = center + right * Mathf.Cos(a) + up * Mathf.Sin(a);
            Edge(before, now);
            before = now;
        }
    }

    private static void DrawBall(Vector3 center, float radius)
    {
        Circle(center, Vector3.right * radius, Vector3.up * radius);
        Circle(center, Vector3.right * radius, Vector3.forward * radius);
        Circle(center, Vector3.forward * radius, Vector3.up * radius);
    }

    private static void DrawCapsule(CapsuleCollider capsule)
    {
        Transform t = capsule.transform;
        Vector3 s = t.lossyScale;
        Vector3 axis = capsule.direction == 0 ? t.right : capsule.direction == 1 ? t.up : t.forward;
        float along = Mathf.Abs(capsule.direction == 0 ? s.x : capsule.direction == 1 ? s.y : s.z);
        float across = capsule.direction == 0 ? Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))
                     : capsule.direction == 1 ? Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z))
                     : Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));

        float radius = capsule.radius * across;
        float half = Mathf.Max(0f, capsule.height * along * 0.5f - radius);
        Vector3 center = t.TransformPoint(capsule.center);

        DrawBall(center + axis * half, radius);
        if (half < 0.001f) return;
        DrawBall(center - axis * half, radius);

        Vector3 side = (capsule.direction == 0 ? t.up : t.right) * radius;
        Vector3 other = Vector3.Cross(axis, side);
        Edge(center + axis * half + side, center - axis * half + side);
        Edge(center + axis * half - side, center - axis * half - side);
        Edge(center + axis * half + other, center - axis * half + other);
        Edge(center + axis * half - other, center - axis * half - other);
    }

    private void DrawMesh(Matrix4x4 m, Mesh mesh)
    {
        if (!_edges.TryGetValue(mesh, out Vector3[] edges))
        {
            edges = ReadEdges(mesh);
            _edges[mesh] = edges;
        }

        if (edges == null)
        {
            DrawBox(m, mesh.bounds.center, mesh.bounds.extents);
            return;
        }

        for (int i = 0; i < edges.Length; i += 2) Edge(m.MultiplyPoint3x4(edges[i]), m.MultiplyPoint3x4(edges[i + 1]));
    }

    // null = too detailed, or locked by its import settings
    private static Vector3[] ReadEdges(Mesh mesh)
    {
        if (!mesh.isReadable) return null;

        int[] triangles = mesh.triangles;
        if (triangles.Length == 0 || triangles.Length / 3 > MaxMeshTriangles) return null;

        Vector3[] points = mesh.vertices;
        var edges = new Vector3[triangles.Length * 2];
        int n = 0;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                edges[n++] = points[triangles[i + k]];
                edges[n++] = points[triangles[i + (k + 1) % 3]];
            }
        }
        return edges;
    }
#endif
}
