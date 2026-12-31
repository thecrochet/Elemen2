#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;
using Unity.Cinemachine;
using Random = System.Random;

// EDITOR ONLY. Elemento > Hub > Build Travel Map: makes the map of the travel rings (HubMap) and places it in HUB.unity. ASKS FIRST.
// The mesh of the chips is drawn from HubLayout.asset, so run it again after a change of the layout: only that mesh is made again.
// The material, the prefab and the object of the scene are kept as they are: they may have been tuned by hand. Delete one to build it again.
public static class HubMapBuilder
{
    private const string ScenePath = "Assets/Scenes/Hub/HUB.unity";
    private const string LayoutPath = "Assets/Data/Hub/HubLayout.asset";
    private const string PrefabPath = "Assets/Prefabs/Hub/Places/HubMap.prefab";
    private const string MeshPath = "Assets/ART/Meshes/Hub/HubMap_Model.asset";
    private const string MaterialPath = "Assets/ART/Materials/Hub/M_HubMap.mat";
    private const string ShaderName = "Elemento/Hub/HubMap";
    private const string ArcMaterialPath = "Assets/ART/Materials/Hub/M_Hub_Arc.mat";
    private const string SparkMaterialPath = "Assets/ART/Materials/Particles/P_Circle.mat";
    private const string FontPath = "Assets/ART/Fonts/TMP/Montserrat_Medium_SDF.asset";   // the same as the keys of the level list
    private const string Folder = "HubSystems";
    private const string ObjectName = "HubMap";
    private const string GameCamera = "Player Camera";

    private static readonly Vector3 Place = new Vector3(0f, -1500f, 0f);   // the lowest object of the hub is at -900

    private const string ShellMaterialPath = "Assets/ART/Materials/Hub/M_HubRing_Arcs.mat";   // the arcs of a ring, on a sphere
    private const int ArcCount = 5;
    private const float Scale = HubMap.MapScale;
    private const float Buried = -1f;          // a block whose top is lower than this is under a floor: not drawn (the underground of Air)
    private const float SmallestArea = 9f;     // smaller blocks are only noise from this far
    private const float ChipSize = 90f;        // a floor this wide is a world, with legs
    private static readonly string[] Worlds = { "Fire", "Earth", "Air", "Water" };   // the order of the shader: 1 to 4
    private static readonly string[] Hidden = { "Secret", "Slide_", "Cable_", "Core_" };   // secrets, and what a lock removes

    [MenuItem("Elemento/Hub/Build Travel Map")]
    private static void Build()
    {
        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Build Travel Map", problem + "\n\nNothing was changed.", "OK");
            return;
        }

        bool placed = GameObject.Find(Folder).transform.Find(ObjectName) != null;
        var text = new StringBuilder();
        text.Append(Exists(MeshPath) ? "- MAKE AGAIN " : "- CREATE ").Append(MeshPath).Append(" (from HubLayout)\n");
        text.Append(Exists(MaterialPath) ? "- keep " : "- CREATE ").Append(MaterialPath).Append('\n');
        text.Append(Exists(PrefabPath) ? "- keep " : "- CREATE ").Append(PrefabPath).Append('\n');
        text.Append("\nIn HUB.unity:\n");
        text.Append(placed ? "- keep " : "- CREATE ").Append(Folder).Append(" / ").Append(ObjectName).Append(" at ").Append(Place.ToString("0")).Append('\n');
        text.Append("\nNo other object is changed. The scene is NOT saved: look at it, then save.");
        if (!EditorUtility.DisplayDialog("Build Travel Map", text.ToString(), "Build", "Cancel")) return;

        Mesh mesh = MakeModel();
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find(ShaderName));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = MakePrefab(mesh, material);

        if (!placed)
        {
            var map = (GameObject)PrefabUtility.InstantiatePrefab(prefab, GameObject.Find(Folder).transform);
            Undo.RegisterCreatedObjectUndo(map, "Build Travel Map");
            map.name = ObjectName;
            map.transform.SetPositionAndRotation(Place, Quaternion.identity);
            PrefabUtility.RecordPrefabInstancePropertyModifications(map.transform);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
        Debug.Log("Build Travel Map: done, " + mesh.triangles.Length / 3 + " triangles in the model.");
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play first.";
        if (EditorSceneManager.GetActiveScene().path != ScenePath) return "Open " + ScenePath + " first.";
        if (Shader.Find(ShaderName) == null) return "The shader " + ShaderName + " is missing.";
        if (AssetDatabase.LoadAssetAtPath<HubLayoutData>(LayoutPath) == null) return LayoutPath + " is missing.";
        foreach (string path in new[] { ArcMaterialPath, SparkMaterialPath, ShellMaterialPath, FontPath })
            if (!Exists(path)) return path + " is missing.";
        if (GameObject.Find(Folder) == null) return "The folder " + Folder + " is missing in the scene.";
        if (GameObject.Find(GameCamera) == null) return "The object " + GameCamera + " is missing in the scene.";
        return null;
    }

    private static bool Exists(string path) => AssetDatabase.LoadMainAssetAtPath(path) != null;

    // ------------------------------------------------------------------
    // THE PREFAB
    // ------------------------------------------------------------------
    private static GameObject MakePrefab(Mesh mesh, Material material)
    {
        var root = new GameObject(ObjectName);
        try
        {
            HubMap map = root.AddComponent<HubMap>();
            map.Model = Drawn("Model", root.transform, mesh, material, 0);
            map.Network = Drawn("Network", root.transform, null, material, 1).GetComponent<MeshFilter>();
            map.View = MakeView(root.transform);
            map.Arcs = new HubArc[ArcCount];
            for (int i = 0; i < ArcCount; i++) map.Arcs[i] = MakeArc(root.transform, i + 1);
            map.Shell = MakeShell(root.transform);
            map.Trip = MakeTripCamera(root);
            map.Sparks = MakeSparks(root.transform);
            MakeScreen(root.transform, map);
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Renderer Drawn(string name, Transform parent, Mesh mesh, Material material, int order)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer look = child.AddComponent<MeshRenderer>();
        look.sharedMaterial = material;
        look.sortingOrder = order;
        look.shadowCastingMode = ShadowCastingMode.Off;
        look.receiveShadows = false;
        look.lightProbeUsage = LightProbeUsage.Off;
        look.reflectionProbeUsage = ReflectionProbeUsage.Off;
        look.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        look.enabled = false;
        return look;
    }

    // the same picture as the camera of the game (glow, smoothing, volumes), but flat, from above, and only a few units deep
    private static Camera MakeView(Transform parent)
    {
        var child = new GameObject("View");
        child.transform.SetParent(parent, false);
        child.transform.SetLocalPositionAndRotation(Vector3.up * 10f, Quaternion.Euler(90f, 0f, 0f));

        Camera game = GameObject.Find(GameCamera).GetComponent<Camera>();
        Camera view = child.AddComponent<Camera>();
        EditorUtility.CopySerialized(game, view);
        view.enabled = false;
        view.orthographic = true;
        view.orthographicSize = 19.2f;
        view.nearClipPlane = 1f;
        view.farClipPlane = 20f;
        view.useOcclusionCulling = false;

        UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
        EditorUtility.CopySerialized(game.GetUniversalAdditionalCameraData(), data);
        data.renderShadows = false;
        return view;
    }

    // in the world, not on the map: from the ring to the ball
    private static HubArc MakeArc(Transform parent, int number)
    {
        var child = new GameObject("PullArc_" + number);
        child.transform.SetParent(parent, false);
        LineRenderer line = child.AddComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArcMaterialPath);
        line.startColor = line.endColor = new Color(1f, 0.86f, 0.5f, 1f);
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;

        HubArc arc = child.AddComponent<HubArc>();
        arc.Width = 0.35f;
        arc.Jag = 0.16f;
        arc.Rise = 0f;
        return arc;
    }

    // in the world too: the white light around the ball, with arcs that crawl on it
    private static Renderer MakeShell(Transform parent)
    {
        Mesh sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
        return Drawn("BallShell", parent, sphere, AssetDatabase.LoadAssetAtPath<Material>(ShellMaterialPath), 0);
    }

    // off outside a trip, no Follow and no Look At: HubTripCamera moves it
    private static HubTripCamera MakeTripCamera(GameObject root)
    {
        var child = new GameObject("TripCamera");
        child.transform.SetParent(root.transform, false);
        CinemachineCamera shot = child.AddComponent<CinemachineCamera>();
        shot.Priority = 100;
        child.SetActive(false);

        HubTripCamera trip = root.AddComponent<HubTripCamera>();
        trip.Shot = shot;
        return trip;
    }

    // the script asks for each spark: nothing plays by itself
    private static ParticleSystem MakeSparks(Transform parent)
    {
        var child = new GameObject("FX_CurrentSparks");
        child.transform.SetParent(parent, false);
        child.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // the circle lies on the map
        ParticleSystem effect = child.AddComponent<ParticleSystem>();
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = effect.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.72f, 0.2f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;

        ParticleSystem.EmissionModule emission = effect.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = effect.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;

        ParticleSystem.SizeOverLifetimeModule size = effect.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer look = child.GetComponent<ParticleSystemRenderer>();
        look.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkMaterialPath);
        look.sortingOrder = 2;
        look.shadowCastingMode = ShadowCastingMode.Off;
        look.receiveShadows = false;
        return effect;
    }

    // over the picture, under the pause menu (50)
    private static void MakeScreen(Transform parent, HubMap map)
    {
        var screen = new GameObject("Screen", typeof(Canvas), typeof(CanvasScaler));
        screen.transform.SetParent(parent, false);
        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var keys = new GameObject("Keys", typeof(RectTransform));
        keys.transform.SetParent(screen.transform, false);
        TextMeshProUGUI text = keys.AddComponent<TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        text.fontSize = 28f;
        text.color = new Color(0.92f, 0.93f, 0.95f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.text = "ENTER <color=#FFC933>/</color> A = TRAVEL      ESC <color=#FFC933>/</color> B = BACK";
        text.enabled = false;
        RectTransform place = text.rectTransform;
        place.anchorMin = place.anchorMax = new Vector2(0.5f, 0f);
        place.sizeDelta = new Vector2(1000f, 40f);
        place.anchoredPosition = new Vector2(0f, 34f);
        map.Keys = text;

        var light = new GameObject("Light", typeof(RectTransform));
        light.transform.SetParent(screen.transform, false);
        Image image = light.AddComponent<Image>();
        image.raycastTarget = false;
        image.enabled = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        map.Light = image;
    }

    // ------------------------------------------------------------------
    // THE MODEL: the hub from above, from the lowest block to the highest, so a high block hides what is under it
    // ------------------------------------------------------------------
    private class Block
    {
        public List<Vector2> Outline;
        public float Top;
        public Color Color;
        public int World;
    }

    private static Mesh MakeModel()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = "HubMap_Model" };
        DrawModel(mesh);
        if (isNew) AssetDatabase.CreateAsset(mesh, MeshPath);
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }

    private static void DrawModel(Mesh mesh)
    {
        HubLayoutData layout = AssetDatabase.LoadAssetAtPath<HubLayoutData>(LayoutPath);
        var blocks = new List<Block>();
        var chips = new Dictionary<int, Rect>();
        var colors = new Dictionary<int, Color>();

        foreach (HubLayoutData.Entry entry in layout.Entries)
        {
            int world = WorldOf(entry.Group);
            if (world < 0 || !IsDrawn(entry)) continue;

            var block = new Block { Outline = Outline(entry, out float top), World = world, Color = entry.Colour };
            block.Top = top;
            if (top < Buried) continue;

            Rect area = Bounds(block.Outline);
            bool wide = world > 0 && entry.Kind == HubLayoutData.Kind.Floor && Mathf.Max(entry.Size.x, entry.Size.z) >= ChipSize;
            if (wide)
            {
                chips[world] = chips.TryGetValue(world, out Rect all) ? Union(all, area) : area;
                colors[world] = entry.Colour;
                continue;   // drawn once, as the chip
            }
            if (Area(block.Outline) >= SmallestArea * Scale * Scale) blocks.Add(block);
        }
        blocks.Sort((a, b) => a.Top.CompareTo(b.Top));

        var ink = new HubMap.Ink();
        Circuit(ink, chips);
        foreach (KeyValuePair<int, Rect> chip in chips) Chip(ink, chip.Value, Bright(colors[chip.Key]), chip.Key);

        foreach (Block block in blocks)
        {
            Color color = Bright(block.Color);
            Color inside = color * 0.008f;
            inside.a = 0.9f;
            ink.Fill(block.Outline, inside, block.World);

            Color line = color * (block.World == 0 ? 0.4f : 0.24f);
            line.a = 1f;
            ink.Strip(HubMap.Ink.Kind.Line, block.Outline, 0f, 0.032f, 0f, line, block.World, true);
        }

        ink.Write(mesh);
    }

    private static int WorldOf(string group)
    {
        if (group == "Lobby" || group == "Shop") return 0;
        for (int i = 0; i < Worlds.Length; i++)
            if (group.StartsWith(Worlds[i])) return i + 1;
        return -1;   // the core, high above the lobby
    }

    private static bool IsDrawn(HubLayoutData.Entry entry)
    {
        bool solid = entry.Kind == HubLayoutData.Kind.Floor || entry.Kind == HubLayoutData.Kind.Bridge
                  || entry.Kind == HubLayoutData.Kind.Step || entry.Kind == HubLayoutData.Kind.Wall;
        if (!solid) return false;
        foreach (string start in Hidden)
            if (entry.Name.StartsWith(start)) return false;
        return true;
    }

    // a dark blue is hard to see on black: every color gets the same strongest channel, and a little white
    private static Color Bright(Color color)
    {
        color /= Mathf.Max(color.maxColorComponent, 0.01f);
        color = Color.Lerp(color, Color.white, 0.08f);
        color.a = 1f;
        return color;
    }

    // a world: a soft light around it, the board, a double frame and its legs
    private static void Chip(HubMap.Ink ink, Rect area, Color color, int world)
    {
        ink.Halo(area.center, area.size * 0.5f, 11f, Solid(color * 0.05f, 0f), world);

        var corners = Corners(area);
        ink.Fill(corners, Solid(color * 0.012f, 0.92f), world);
        ink.Strip(HubMap.Ink.Kind.Line, corners, 0f, 0.085f, 0.9f, Solid(color * 2.1f, 1f), world, true);

        const float Inner = 0.32f;
        ink.Strip(HubMap.Ink.Kind.Line, Corners(new Rect(area.x + Inner, area.y + Inner, area.width - Inner * 2f, area.height - Inner * 2f)),
                  0f, 0.03f, 0f, Solid(color * 0.3f, 1f), world, true);

        const int Legs = 15;
        for (int i = 0; i < Legs; i++)
        {
            float t = (i + 0.5f) / Legs, x = Mathf.Lerp(area.xMin, area.xMax, t), y = Mathf.Lerp(area.yMin, area.yMax, t);
            Color leg = Solid(color * 1.25f, 1f);
            Leg(ink, new Vector2(x, area.yMax), Vector2.up, leg, world);
            Leg(ink, new Vector2(x, area.yMin), Vector2.down, leg, world);
            Leg(ink, new Vector2(area.xMin, y), Vector2.left, leg, world);
            Leg(ink, new Vector2(area.xMax, y), Vector2.right, leg, world);
        }
    }

    private static void Leg(HubMap.Ink ink, Vector2 from, Vector2 way, Color color, int world)
    {
        ink.Line(from + way * 0.08f, from + way * 0.42f, 0.045f, 0f, color, world);
    }

    // the faint circuit around: always the same one (fixed seed). 45 degree bends, a small pad at the end
    private static void Circuit(HubMap.Ink ink, Dictionary<int, Rect> chips)
    {
        var random = new Random(87);
        var way = new List<Vector2>();
        Color color = new Color(0.035f, 0.047f, 0.085f, 1f);

        for (int i = 0; i < 150; i++)
        {
            var here = new Vector2(Range(random, -44f, 44f), Range(random, -21f, 21f));
            int turn = random.Next(8);
            way.Clear();
            if (Inside(here, chips)) continue;
            way.Add(here);

            int parts = 2 + random.Next(4);
            for (int p = 0; p < parts; p++)
            {
                float angle = turn * Mathf.PI * 0.25f;
                Vector2 next = here + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(random, 1.2f, turn % 2 == 0 ? 6f : 3f);
                if (Inside(next, chips) || Inside((here + next) * 0.5f, chips)) break;
                way.Add(here = next);
                turn = (turn + (random.Next(2) == 0 ? 1 : 7)) % 8;
            }
            if (way.Count < 2) continue;

            ink.Strip(HubMap.Ink.Kind.Line, way, 0f, 0.02f, 0f, color * Range(random, 0.5f, 1.1f), 0);
            Vector2 end = way[way.Count - 1];
            ink.Line(end + Vector2.left * 0.07f, end + Vector2.right * 0.07f, 0.07f, 0f, color * 1.3f, 0);
        }
    }

    private static bool Inside(Vector2 point, Dictionary<int, Rect> chips)
    {
        const float Room = 0.9f;
        foreach (Rect chip in chips.Values)
            if (point.x > chip.xMin - Room && point.x < chip.xMax + Room && point.y > chip.yMin - Room && point.y < chip.yMax + Room) return true;
        return Mathf.Abs(point.x) < 3.4f && Mathf.Abs(point.y) < 3.4f;
    }

    // ------------------------------------------------------------------
    // SHAPES
    // ------------------------------------------------------------------
    // the block from above (also a tilted one): the outline of its eight corners
    private static List<Vector2> Outline(HubLayoutData.Entry entry, out float top)
    {
        Quaternion turn = Quaternion.Euler(entry.Rotation);
        var points = new List<Vector2>();
        top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
            Vector3 at = entry.Position + turn * Vector3.Scale(corner, entry.Size);
            top = Mathf.Max(top, at.y);
            points.Add(new Vector2(at.x, at.z) * Scale);
        }
        return Hull(points);
    }

    private static List<Vector2> Hull(List<Vector2> points)
    {
        points.Sort((a, b) => Mathf.Abs(a.x - b.x) > 0.0005f ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        var hull = new List<Vector2>();
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            foreach (Vector2 point in points)
            {
                while (hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0.0002f) hull.RemoveAt(hull.Count - 1);
                if (hull.Count == start || (hull[hull.Count - 1] - point).sqrMagnitude > 0.00001f) hull.Add(point);
            }
            hull.RemoveAt(hull.Count - 1);
            points.Reverse();
        }
        return hull;
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

    private static float Area(List<Vector2> shape)
    {
        float sum = 0f;
        for (int i = 0; i < shape.Count; i++)
        {
            Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
            sum += a.x * b.y - b.x * a.y;
        }
        return Mathf.Abs(sum) * 0.5f;
    }

    private static Rect Bounds(List<Vector2> shape)
    {
        Vector2 min = shape[0], max = shape[0];
        foreach (Vector2 point in shape)
        {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Rect Union(Rect a, Rect b)
    {
        return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }

    private static List<Vector2> Corners(Rect area)
    {
        return new List<Vector2> { new Vector2(area.xMin, area.yMin), new Vector2(area.xMax, area.yMin),
                                   new Vector2(area.xMax, area.yMax), new Vector2(area.xMin, area.yMax) };
    }

    private static Color Solid(Color color, float hide)
    {
        color.a = hide;
        return color;
    }

    private static float Range(Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);
}
#endif
