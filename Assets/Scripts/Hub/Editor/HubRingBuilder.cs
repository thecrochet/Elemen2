#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// EDITOR ONLY. Elemento > Hub > Build Travel Rings: makes the ring prefab (once) and places the rings of HUB.unity. ASKS FIRST.
// It never touches a ring, a prefab or a material that exists: change them by hand, or delete one to build it again.
// A new world: add one line to Places, or simply drop HubRing.prefab in the folder of that world and fill Id, Race and Landing.
public static class HubRingBuilder
{
    private const string ScenePath = "Assets/Scenes/Hub/HUB.unity";
    private const string PrefabPath = "Assets/Prefabs/Hub/Places/HubRing.prefab";
    private const string RingMeshPath = "Assets/ART/Meshes/Hub/HubRing_Ring.asset";
    private const string ArcsMeshPath = "Assets/ART/Meshes/Hub/HubRing_Arcs.asset";
    private const string RingMaterialPath = "Assets/ART/Materials/Hub/M_HubRing.mat";
    private const string ArcsMaterialPath = "Assets/ART/Materials/Hub/M_HubRing_Arcs.mat";
    private const string BurstMaterialPath = "Assets/ART/Materials/Particles/P_Circle.mat";
    private const string RingShader = "Elemento/Hub/HubRing";
    private const string ArcsShader = "Elemento/Hub/HubRingArcs";
    private const string FireRacePath = "Assets/Data/Hub/Race_Fire.asset";

    private const float Radius = 1.45f;       // the middle line of the tube
    private const float Tube = 0.3f;          // so the ring is 3.5 wide
    private const float ArcTube = 0.4f;       // the arcs are drawn a little out of the tube
    private const float HalfBall = 0.5f;

    private struct Place
    {
        public string Name, Id, Folder, Race;
        public bool Lobby, AfterAnyRace;
        public Vector3 Middle, Landing;       // Landing = on the floor. The ball comes out toward it.
        public bool FaceBack;                 // the ball and the camera look back at the ring instead
        public Vector3 Look;                  // or they look this way (zero = toward Landing)
        public float ThrowUp, SmallSize;      // SmallSize 0 = the one of the prefab
    }

    private static readonly Place[] Places =
    {
        new Place { Name = "Ring_Fire", Id = "FIRE", Folder = "World_Fire", Race = FireRacePath,
                    Middle = new Vector3(-120f, 8.5f, 130f), Landing = new Vector3(-123.04f, 4.5f, 133.32f),
                    Look = Vector3.left, ThrowUp = 14f },   // toward the higher ledge: a dash after the landing never ends in the lava
        new Place { Name = "Ring_Lobby", Id = "LOBBY", Folder = "Lobby", Lobby = true, AfterAnyRace = true,
                    Middle = new Vector3(0f, 12f, 0f), Landing = new Vector3(0f, 1f, -7.2f),   // the ball slides on to -8.2
                    FaceBack = true, ThrowUp = 14f, SmallSize = 2.5f },   // looking away, the camera is squeezed against the cube
        new Place { Name = "Ring_Shop", Id = "SHOP", Folder = "Lobby", AfterAnyRace = true,
                    Middle = new Vector3(0f, 5.3f, -72f), Landing = new Vector3(0f, 1f, -74f), ThrowUp = 14f, SmallSize = 2.5f },
    };

    [MenuItem("Elemento/Hub/Build Travel Rings")]
    private static void Build()
    {
        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Build Travel Rings", problem + "\n\nNothing was changed.", "OK");
            return;
        }

        string[] assets = { RingMeshPath, ArcsMeshPath, RingMaterialPath, ArcsMaterialPath, PrefabPath };
        var text = new StringBuilder();
        foreach (string path in assets)
            text.Append(Exists(path) ? "- keep " : "- CREATE ").Append(path).Append('\n');

        text.Append("\nIn HUB.unity:\n");
        int missing = 0;
        foreach (Place place in Places)
        {
            bool there = Folder(place.Folder).Find(place.Name) != null;
            if (!there) missing++;
            text.Append(there ? "- keep " : "- CREATE ").Append(place.Folder).Append(" / ").Append(place.Name)
                .Append(", middle at ").Append(place.Middle.ToString("0.##")).Append('\n');
        }

        text.Append("\nNo other object is changed. The scene is NOT saved: look at it, then save.");
        if (!EditorUtility.DisplayDialog("Build Travel Rings", text.ToString(), "Build", "Cancel")) return;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = MakePrefab();

        Undo.SetCurrentGroupName("Build Travel Rings");
        foreach (Place place in Places) PlaceRing(prefab, place);
        if (missing > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Build Travel Rings: done, " + missing + " ring(s) placed.");
    }

    private static string Problem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play first.";
        if (EditorSceneManager.GetActiveScene().path != ScenePath) return "Open " + ScenePath + " first.";
        if (Shader.Find(RingShader) == null || Shader.Find(ArcsShader) == null) return "A shader of the ring is missing.";
        if (AssetDatabase.LoadAssetAtPath<Material>(BurstMaterialPath) == null) return BurstMaterialPath + " is missing.";
        foreach (Place place in Places)
        {
            if (Folder(place.Folder) == null) return "The folder " + place.Folder + " is missing in the scene.";
            if (place.Race != null && AssetDatabase.LoadAssetAtPath<HubRaceData>(place.Race) == null) return place.Race + " is missing.";
        }
        return null;
    }

    private static bool Exists(string path) => AssetDatabase.LoadMainAssetAtPath(path) != null;

    // A scene folder is a ROOT object. GameObject.Find would also find HUB_LAYOUT/Lobby, and Build Layout deletes what it does not know there.
    private static Transform Folder(string name)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == name) return root.transform;
        return null;
    }

    // ------------------------------------------------------------------
    // THE SCENE
    // ------------------------------------------------------------------
    private static void PlaceRing(GameObject prefab, Place place)
    {
        Transform folder = Folder(place.Folder);
        if (folder.Find(place.Name) != null) return;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, folder);
        Undo.RegisterCreatedObjectUndo(go, "Build Travel Rings");
        go.name = place.Name;
        go.transform.SetPositionAndRotation(place.Middle, Quaternion.identity);

        HubRing ring = go.GetComponent<HubRing>();
        ring.Id = place.Id;
        ring.IsLobby = place.Lobby;
        ring.AfterAnyRace = place.AfterAnyRace;
        ring.Race = place.Race != null ? AssetDatabase.LoadAssetAtPath<HubRaceData>(place.Race) : null;

        ring.ThrowUp = place.ThrowUp;
        if (place.SmallSize > 0f) ring.SmallSize = place.SmallSize;

        Vector3 way = Vector3.ProjectOnPlane(place.Landing - place.Middle, Vector3.up);
        Quaternion facing = Quaternion.LookRotation(place.Look != Vector3.zero ? place.Look : place.FaceBack ? -way : way);
        ring.Exit.rotation = facing;
        ring.Landing.SetPositionAndRotation(place.Landing + Vector3.up * 0.05f, facing);

        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ring);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ring.Exit);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ring.Landing);
    }

    // ------------------------------------------------------------------
    // THE PREFAB
    // ------------------------------------------------------------------
    private static GameObject MakePrefab()
    {
        Mesh ringMesh = LoadOrMake(RingMeshPath, () => Torus("HubRing_Ring", Radius, Tube, 64, 14));
        Mesh arcsMesh = LoadOrMake(ArcsMeshPath, () => Torus("HubRing_Arcs", Radius, ArcTube, 48, 8));
        Material ringMaterial = LoadOrMake(RingMaterialPath, () => new Material(Shader.Find(RingShader)));
        Material arcsMaterial = LoadOrMake(ArcsMaterialPath, () => new Material(Shader.Find(ArcsShader)));

        var root = new GameObject("HubRing");
        try
        {
            HubRing ring = root.AddComponent<HubRing>();
            ring.MeshSize = ring.FullSize = (Radius + Tube) * 2f;

            ring.Look = Child("Look", root.transform);
            ring.Ring = Drawn("Ring", ring.Look, ringMesh, ringMaterial);
            ring.Arcs = Drawn("Arcs", ring.Look, arcsMesh, arcsMaterial);
            ring.Burst = MakeBurst(ring.Look);

            ring.Exit = Child("Exit", root.transform);
            ring.Exit.localPosition = Vector3.down * HalfBall;
            ring.Landing = Child("Landing", root.transform);
            ring.Landing.localPosition = new Vector3(0f, -4f, 4.5f);

            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Transform Child(string name, Transform parent)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static Renderer Drawn(string name, Transform parent, Mesh mesh, Material material)
    {
        Transform child = Child(name, parent);
        child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer look = child.gameObject.AddComponent<MeshRenderer>();
        look.sharedMaterial = material;
        look.shadowCastingMode = ShadowCastingMode.Off;
        look.receiveShadows = false;
        look.lightProbeUsage = LightProbeUsage.Off;
        look.reflectionProbeUsage = ReflectionProbeUsage.Off;
        look.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        return look;
    }

    // One short burst around the ring. It never plays by itself.
    private static ParticleSystem MakeBurst(Transform parent)
    {
        Transform child = Child("FX_RingBurst", parent);
        ParticleSystem effect = child.gameObject.AddComponent<ParticleSystem>();
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = effect.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
        main.startColor = new Color(1f, 0.82f, 0.3f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 40;

        ParticleSystem.EmissionModule emission = effect.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

        ParticleSystem.ShapeModule shape = effect.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Radius;
        shape.radiusThickness = 0f;

        ParticleSystem.LimitVelocityOverLifetimeModule slow = effect.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 0.5f;
        slow.dampen = 0.12f;

        ParticleSystem.SizeOverLifetimeModule size = effect.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer look = child.GetComponent<ParticleSystemRenderer>();
        look.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(BurstMaterialPath);
        look.shadowCastingMode = ShadowCastingMode.Off;
        look.receiveShadows = false;
        return effect;
    }

    // An asset that exists is kept as it is: it may have been tuned by hand
    private static T LoadOrMake<T>(string path, System.Func<T> make) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        asset = make();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssetIfDirty(asset);
        return asset;
    }

    // The ring stands up, its hole looks along Z. uv.x = around the ring from the bottom, uv.y = around the tube, tangent = along the ring.
    private static Mesh Torus(string name, float radius, float tube, int around, int sides)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();

        for (int i = 0; i <= around; i++)
        {
            float u = i / (float)around, a = (u - 0.25f) * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            var along = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);

            for (int j = 0; j <= sides; j++)
            {
                float v = j / (float)sides, b = v * Mathf.PI * 2f;
                Vector3 normal = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                points.Add(outward * radius + normal * tube);
                normals.Add(normal);
                tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                uv.Add(new Vector2(u, v));

                if (i == around || j == sides) continue;
                int k = i * (sides + 1) + j, next = k + sides + 1;
                triangles.AddRange(new[] { k, next, k + 1, k + 1, next, next + 1 });
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
#endif
