using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// ElementoBlockOverlapChecker: finds SOLID blocks that overlap each other at the SAME depth (Z).
// Those pairs z-fight: the GPU cannot tell which one is in front, so edges flicker or look dashed.
//
// WHAT IT LOOKS AT
//   Only "solid" blocks: a MeshRenderer whose material uses Elemento/NeonGrid with Depth Write = On.
//   See-through blocks (Depth Write Off: one-ways, background wireframes) are ignored, they never z-fight.
//
// WHAT IT DOES
//   1) Scan   : lists every bad pair and draws them in RED in the Scene view. Nothing moves.
//   2) Fix    : pushes ONE block of the pair back (away from the camera) by "Push Distance".
//               It moves the NeonBlock root (so the collider follows), with Undo.
//               It always asks first, and tells you which block will move.
//   3) On save: when you save a scene, it writes ONE warning in the Console if bad pairs exist.
//               (Turn it off in the window.) It never moves anything on its own.
//
// WHICH BLOCK GOES BACK (you can swap it per pair)
//   A tilted block (slope, not 0/90/180/270 degrees) goes back first, otherwise the smaller one.
//
// Menu: Elemento > Check Block Overlaps
public class ElementoBlockOverlapChecker : EditorWindow
{
    private const string PrefPush = "Elemento.OverlapChecker.PushDistance";
    private const string PrefOnSave = "Elemento.OverlapChecker.WarnOnSave";
    private const string NeonGridShader = "Elemento/NeonGrid";

    // Two front faces closer than this (world units) count as "the same depth"
    private const float SameDepth = 0.005f;
    // Overlaps thinner than this are just blocks touching edge to edge: fine
    private const float MinOverlap = 0.02f;

    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

    private class Solid
    {
        public Renderer Renderer;
        public Transform Mover;     // what gets pushed back (NeonBlock root, or the object itself)
        public Vector2[] Quad;      // outline in X/Y (world)
        public float FrontZ;        // Z of the face closest to the camera
        public bool Tilted;
        public float Area;
    }

    private class Pair
    {
        public Solid A;
        public Solid B;             // by default B is the one that goes back
        public float Overlap;
        public bool Swap;
        public Solid Back { get { return Swap ? A : B; } }
        public Solid Front { get { return Swap ? B : A; } }
    }

    private readonly List<Pair> _pairs = new List<Pair>();
    private Vector2 _scroll;
    private bool _scanned;
    private float _push;
    private bool _warnOnSave;

    [MenuItem("Elemento/Check Block Overlaps")]
    public static void Open()
    {
        var w = GetWindow<ElementoBlockOverlapChecker>("Block Overlaps");
        w.minSize = new Vector2(420, 300);
        w.Show();
    }

    private void OnEnable()
    {
        _push = EditorPrefs.GetFloat(PrefPush, 0.05f);
        _warnOnSave = EditorPrefs.GetBool(PrefOnSave, true);
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        SceneView.RepaintAll();
    }

    // ---------------------------------------------------------------- WINDOW

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Finds solid blocks (NeonGrid, Depth Write On) that overlap at the same Z. They flicker / show dashed edges.\n" +
            "Scan only lists them and draws them red in the Scene view. Nothing moves until you click Fix and confirm.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        _push = EditorGUILayout.Slider(new GUIContent("Push Distance", "How far the back block moves away from the camera."), _push, 0.01f, 0.5f);
        _warnOnSave = EditorGUILayout.Toggle(new GUIContent("Warn When Saving a Scene", "Writes one Console warning if bad pairs exist. Never moves anything."), _warnOnSave);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetFloat(PrefPush, _push);
            EditorPrefs.SetBool(PrefOnSave, _warnOnSave);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Scan Open Scene(s)", GUILayout.Height(28)))
            Rescan();

        if (!_scanned)
            return;

        EditorGUILayout.Space();
        if (_pairs.Count == 0)
        {
            EditorGUILayout.HelpBox("No overlapping solid blocks at the same depth. All clean.", MessageType.None);
            return;
        }

        EditorGUILayout.LabelField(_pairs.Count + " bad pair(s):", EditorStyles.boldLabel);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        for (int i = 0; i < _pairs.Count; i++)
        {
            Pair p = _pairs[i];
            if (p.A.Mover == null || p.B.Mover == null) continue;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(p.A.Mover.name + "   <->   " + p.B.Mover.name + "     (overlap " + p.Overlap.ToString("0.00") + ")");
            EditorGUILayout.LabelField("Goes back: " + p.Back.Mover.name, EditorStyles.miniLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select Both"))
            {
                Selection.objects = new Object[] { p.A.Mover.gameObject, p.B.Mover.gameObject };
                SceneView.lastActiveSceneView?.FrameSelected();
            }
            if (GUILayout.Button("Swap Which Goes Back"))
                p.Swap = !p.Swap;
            if (GUILayout.Button("Fix This One"))
            {
                if (EditorUtility.DisplayDialog("Push a block back?",
                        "Move \"" + p.Back.Mover.name + "\" " + _push.ToString("0.###") + " units away from the camera?\n(Undo works.)",
                        "Move it", "Cancel"))
                {
                    PushBack(p.Back.Mover, "Push block back");
                    Rescan();
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        if (GUILayout.Button("Fix All (asks first)", GUILayout.Height(26)))
        {
            FixAll();
            GUIUtility.ExitGUI();
        }
    }

    private void Rescan()
    {
        _pairs.Clear();
        _pairs.AddRange(Scan(default(Scene)));
        _scanned = true;
        Repaint();
        SceneView.RepaintAll();
    }

    private void FixAll()
    {
        var names = new HashSet<string>();
        foreach (var p in _pairs) if (p.Back.Mover != null) names.Add(p.Back.Mover.name);

        string list = string.Join("\n", names);
        if (!EditorUtility.DisplayDialog("Push blocks back?",
                "These blocks will move " + _push.ToString("0.###") + " units away from the camera:\n\n" + list +
                "\n\nIt re-checks after each pass (a block pushed into another one gets fixed too). Undo works.",
                "Move them", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        // A few passes: pushing B back can put it at the same depth as C behind it
        for (int pass = 0; pass < 6 && _pairs.Count > 0; pass++)
        {
            var moved = new HashSet<Transform>();
            foreach (var p in _pairs)
            {
                Transform t = p.Back.Mover;
                if (t == null || moved.Contains(t) || moved.Contains(p.Front.Mover)) continue;
                PushBack(t, "Push blocks back");
                moved.Add(t);
            }
            _pairs.Clear();
            _pairs.AddRange(Scan(default(Scene)));
        }

        Undo.CollapseUndoOperations(group);
        _scanned = true;
        Repaint();
        SceneView.RepaintAll();

        if (_pairs.Count > 0)
            Debug.LogWarning("[Elemento] Block overlaps: " + _pairs.Count + " pair(s) still left after Fix All. Fix them one by one in the window.");
    }

    private void PushBack(Transform t, string undoName)
    {
        Undo.RecordObject(t, undoName);
        Vector3 pos = t.position;
        pos.z += CameraDepthSign() * _push;
        t.position = pos;
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
    }

    // ---------------------------------------------------------------- SCENE VIEW

    private void OnSceneGUI(SceneView view)
    {
        if (_pairs.Count == 0) return;

        Handles.color = new Color(1f, 0.15f, 0.2f, 1f);
        foreach (var p in _pairs)
        {
            DrawQuad(p.A);
            DrawQuad(p.B);
        }
    }

    private static void DrawQuad(Solid s)
    {
        if (s == null || s.Renderer == null) return;
        var pts = new Vector3[5];
        for (int i = 0; i < 4; i++) pts[i] = new Vector3(s.Quad[i].x, s.Quad[i].y, s.FrontZ);
        pts[4] = pts[0];
        Handles.DrawAAPolyLine(5f, pts);
    }

    // ---------------------------------------------------------------- SCAN

    // scene = default: every loaded scene. Otherwise only that scene.
    private static List<Pair> Scan(Scene scene)
    {
        float dir = CameraDepthSign();
        var solids = new List<Solid>();

        var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var r in renderers)
        {
            if (scene.IsValid() && r.gameObject.scene != scene) continue;
            if (!IsSolid(r)) continue;

            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            solids.Add(MakeSolid(r, mf.sharedMesh.bounds, dir));
        }

        var pairs = new List<Pair>();
        for (int i = 0; i < solids.Count; i++)
        {
            for (int j = i + 1; j < solids.Count; j++)
            {
                Solid a = solids[i], b = solids[j];
                if (a.Mover == b.Mover) continue;                              // same block
                if (Mathf.Abs(a.FrontZ - b.FrontZ) > SameDepth) continue;      // already at different depths

                float overlap = Penetration(a.Quad, b.Quad);
                if (overlap < MinOverlap) continue;                           // only touching

                // B = the one that goes back: tilted first, otherwise the smaller one
                bool bGoesBack = (b.Tilted && !a.Tilted) || (a.Tilted == b.Tilted && b.Area <= a.Area);
                pairs.Add(bGoesBack
                    ? new Pair { A = a, B = b, Overlap = overlap }
                    : new Pair { A = b, B = a, Overlap = overlap });
            }
        }
        return pairs;
    }

    private static bool IsSolid(Renderer r)
    {
        Material m = r.sharedMaterial;
        if (m == null || m.shader == null || m.shader.name != NeonGridShader) return false;
        return m.HasProperty(ZWriteId) && m.GetFloat(ZWriteId) > 0.5f;
    }

    private static Solid MakeSolid(Renderer r, Bounds local, float dir)
    {
        Transform t = r.transform;
        Vector3 c = local.center, e = local.extents;

        // outline in X/Y: the 4 corners of the mesh box, seen from the front
        var quad = new Vector2[4];
        Vector3[] corners2D =
        {
            new Vector3(c.x - e.x, c.y - e.y, c.z),
            new Vector3(c.x + e.x, c.y - e.y, c.z),
            new Vector3(c.x + e.x, c.y + e.y, c.z),
            new Vector3(c.x - e.x, c.y + e.y, c.z)
        };
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = t.TransformPoint(corners2D[i]);
            quad[i] = new Vector2(w.x, w.y);
        }

        // front face = the corner closest to the camera
        float front = dir > 0f ? float.MaxValue : float.MinValue;
        for (int k = 0; k < 8; k++)
        {
            Vector3 lp = c + Vector3.Scale(e, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
            float z = t.TransformPoint(lp).z;
            front = dir > 0f ? Mathf.Min(front, z) : Mathf.Max(front, z);
        }

        // tilted = not lined up with 0 / 90 / 180 / 270 degrees
        Vector3 right = t.right;
        float angle = Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
        bool tilted = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f)) > 1f;

        float area = Vector2.Distance(quad[0], quad[1]) * Vector2.Distance(quad[1], quad[2]);

        var nb = r.GetComponentInParent<NeonBlock>();
        return new Solid
        {
            Renderer = r,
            Mover = nb != null ? nb.transform : t,
            Quad = quad,
            FrontZ = front,
            Tilted = tilted,
            Area = area
        };
    }

    // +1 if the camera looks toward +Z (the usual 2.5D setup), -1 if it looks toward -Z
    private static float CameraDepthSign()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null) return 1f;
        float z = cam.transform.forward.z;
        return z < 0f ? -1f : 1f;
    }

    // How deep two outlines overlap (0 = they don't). Separating-axis test on two rectangles.
    private static float Penetration(Vector2[] a, Vector2[] b)
    {
        float min = float.MaxValue;
        if (!TestAxes(a, b, ref min)) return 0f;
        if (!TestAxes(b, a, ref min)) return 0f;
        return min;
    }

    private static bool TestAxes(Vector2[] p, Vector2[] q, ref float min)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector2 edge = p[i + 1] - p[i];
            Vector2 axis = new Vector2(-edge.y, edge.x);
            float len = axis.magnitude;
            if (len < 1e-6f) continue;
            axis /= len;

            Project(p, axis, out float pMin, out float pMax);
            Project(q, axis, out float qMin, out float qMax);

            float o = Mathf.Min(pMax, qMax) - Mathf.Max(pMin, qMin);
            if (o <= 0f) return false;
            if (o < min) min = o;
        }
        return true;
    }

    private static void Project(Vector2[] pts, Vector2 axis, out float min, out float max)
    {
        min = max = Vector2.Dot(pts[0], axis);
        for (int i = 1; i < pts.Length; i++)
        {
            float d = Vector2.Dot(pts[i], axis);
            if (d < min) min = d;
            if (d > max) max = d;
        }
    }

    // ---------------------------------------------------------------- WARN ON SAVE

    [InitializeOnLoadMethod]
    private static void HookSave()
    {
        EditorSceneManager.sceneSaving -= OnSceneSaving;
        EditorSceneManager.sceneSaving += OnSceneSaving;
    }

    private static void OnSceneSaving(Scene scene, string path)
    {
        if (!EditorPrefs.GetBool(PrefOnSave, true)) return;

        List<Pair> pairs = Scan(scene);
        if (pairs.Count == 0) return;

        Pair first = pairs[0];
        Debug.LogWarning("[Elemento] " + scene.name + ": " + pairs.Count + " solid block pair(s) overlap at the same depth and will flicker " +
                         "(first: " + first.A.Mover.name + " <-> " + first.B.Mover.name + "). Open Elemento > Check Block Overlaps.",
                         first.B.Mover);
    }
}
