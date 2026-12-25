#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Menu: Elemento > Hub > Build Races (with HUB.unity open)
// Builds HUB_RACES/Race_<World> from every HubRaceData of Assets/Data/Hub: blocks, walls, mini atoms, real atom, extras,
// and the lights: the trail on the ground (it follows the floor and jumps over the gaps), the comets and the column of the real atom.
// HUB_RACES stays at the scene root and active, each Race_... is inactive (HubRace switches it on).
//
// It lists what it creates or replaces and asks first. Only Race_... objects are replaced: never edit inside them by hand.
// The vortex (in the folder World_<World>), the HUD, the materials and the prefabs are made once, then never touched again.
// (One exception: those made by the first, plain version of this builder are given their final look, once.)
// The meshes in Assets/ART/Meshes/Hub are made again at each build.
public static class HubRaceBuilder
{
    private const string DataFolder = "Assets/Data/Hub";
    private const string PrefabFolder = "Assets/Prefabs/Hub/Race";
    private const string MaterialFolder = "Assets/ART/Materials/Hub";
    private const string AtomPrefab = "Assets/Prefabs/LEVEL/Flow/Atom.prefab";
    private const string LayoutData = "Assets/Data/Hub/HubLayout.asset";
    private const string MeshFolder = "Assets/ART/Meshes/Hub";
    private const string VortexMaterial = "Assets/ART/Materials/Legacy/M_Portal_Vortex.mat";
    private const string AtomShader = "Elemento/Hub/HubRaceAtom";
    private const string TrailShader = "Elemento/Hub/HubRaceTrail";
    private const string WallShader = "Elemento/Hub/HubRaceWall";
    private const string ShotCameraName = "RaceShotCamera";
    private const float RaceBlockLight = 0.45f;   // the race blocks in the darker hub (its own blocks are at Race Dim, 0.25)
    private const string RootName = "HUB_RACES";
    private const string UndoName = "Build Hub Races";

    // The walls stop the ball but the camera must not come closer because of them. "Ignore Raycast" is solid for the ball
    // and is not in the Collide Against list of the hub camera (checked at each build).
    private const int WallLayer = 2;
    private const float WallThickness = 1f;
    private const float CeilingY = 40f;

    [MenuItem("Elemento/Hub/Build Races")]
    private static void Menu()
    {
        string problem = Check(out List<HubRaceData> races);
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Hub Races", problem, "OK");
            return;
        }

        if (EditorUtility.DisplayDialog("Hub Races", Plan(races), "Build", "Cancel"))
            Build(races);
    }

    // For the command line: builds without the dialog and returns the list the dialog shows.
    public static string BuildFromScript()
    {
        string problem = Check(out List<HubRaceData> races);
        if (problem != null) return "NOT BUILT: " + problem;

        string plan = Plan(races);
        Build(races);
        return plan;
    }

    // ------------------------------------------------------------------
    // CHECK AND PLAN
    // ------------------------------------------------------------------
    private static string Check(out List<HubRaceData> races)
    {
        races = new List<HubRaceData>();
        if (Application.isPlaying) return "Stop Play mode first.";
        if (Object.FindFirstObjectByType<HubLightDirector>() == null) return "Open HUB.unity first.";

        foreach (string guid in AssetDatabase.FindAssets("t:HubRaceData", new[] { DataFolder }))
            races.Add(AssetDatabase.LoadAssetAtPath<HubRaceData>(AssetDatabase.GUIDToAssetPath(guid)));
        if (races.Count == 0) return "No Hub Race asset in " + DataFolder + ".";

        foreach (CinemachineDeoccluder camera in Object.FindObjectsByType<CinemachineDeoccluder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if ((camera.CollideAgainst & (1 << WallLayer)) != 0)
                return "The camera '" + camera.name + "' collides with the layer '" + LayerMask.LayerToName(WallLayer) + "': the see-through walls would pull it in.";

        foreach (string shader in new[] { AtomShader, TrailShader, WallShader })
            if (Shader.Find(shader) == null) return "The shader " + shader + " is missing.";

        foreach (HubRaceData race in races)
        {
            if (race.Atoms.Length > 31) return race.name + ": 31 mini atoms at most (the size of the array in HubRaceTrail.shader).";
            if (race.World == null) return race.name + ": World is empty.";
            if (FindRoot(FolderName(race)) == null) return race.name + ": the scene folder " + FolderName(race) + " is missing.";
            foreach (HubRaceData.Block block in race.Blocks)
                if (string.IsNullOrEmpty(block.Name) || block.Size.x < 1 || block.Size.y < 1 || block.Size.z < 1)
                    return race.name + ": every block needs a Name and a Size of 1 or more. Check: '" + block.Name + "'.";
        }
        return null;
    }

    private static string Plan(List<HubRaceData> races)
    {
        GameObject root = FindRoot(RootName);
        string text = "Scene: " + EditorSceneManager.GetActiveScene().name + "\nNothing else is touched.\n\n";
        if (root == null) text += "CREATE: " + RootName + " (scene root)\n";
        if (root == null || root.GetComponentInChildren<HubRaceHud>(true) == null) text += "CREATE: " + RootName + "/HubRaceHud\n";
        if (root == null || root.transform.Find(ShotCameraName) == null) text += "CREATE: " + RootName + "/" + ShotCameraName + " (inactive)\n";

        foreach (HubRaceData race in races)
        {
            bool exists = root != null && root.transform.Find(race.name) != null;
            text += (exists ? "REPLACE: " : "CREATE: ") + RootName + "/" + race.name + " (" + race.Blocks.Length + " blocks, "
                    + (race.Walls.Length + 4) + " walls, 1 ceiling, " + race.Atoms.Length + " mini atoms, 1 atom, " + race.Extras.Length + " extras, trail, comets, column)\n";
            if (FindPortal(race) == null) text += "CREATE: " + FolderName(race) + "/HubRacePortal\n";
        }

        var assets = new List<string>();
        foreach (string prefab in new[] { "HubRaceMiniAtom", "HubRacePortal", "HubRaceHud" })
            assets.Add(PrefabPath(prefab));
        assets.Add(MaterialPath("MiniAtom"));
        assets.Add(MaterialPath("AtomGhost"));
        assets.Add(MaterialPath("Lights"));
        assets.Add(MeshPath("MiniAtom"));
        assets.Add(MeshPath("Column"));
        foreach (HubRaceData race in races)
        {
            foreach (string kind in new[] { "Block", "Wall", "Portal", "Trail" })
                assets.Add(MaterialPath(kind + "_" + race.World.name));
            assets.Add(MeshPath("Trail_" + race.Id));
            assets.Add(MeshPath("Comets_" + race.Id));
        }
        assets.RemoveAll(path => AssetDatabase.LoadMainAssetAtPath(path) != null);
        if (assets.Count > 0) text += "\nNEW ASSETS:\n" + string.Join("\n", assets);

        List<string> plain = PlainAssets(races);
        if (plain.Count > 0) text += "\n\nFINAL LOOK (made plain by the first version):\n" + string.Join("\n", plain);
        return text;
    }

    // what the first version of this builder made, and that still has its plain look
    private static List<string> PlainAssets(List<HubRaceData> races)
    {
        var plain = new List<string>();
        AddIfPlain(plain, "MiniAtom", AtomShader);
        foreach (HubRaceData race in races)
        {
            AddIfPlain(plain, "Wall_" + race.World.name, WallShader);
            AddIfPlain(plain, "Portal_" + race.World.name, VortexShader().name);
            Material block = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath("Block_" + race.World.name));
            if (block != null && block.GetFloat("_ZoneLight") >= 1f) plain.Add(MaterialPath("Block_" + race.World.name));
        }
        if (IsPlainAtom()) plain.Add(PrefabPath("HubRaceMiniAtom"));
        if (IsPlainPortal()) plain.Add(PrefabPath("HubRacePortal"));
        if (IsPlainHud()) plain.Add(PrefabPath("HubRaceHud"));
        return plain;
    }

    private static void AddIfPlain(List<string> plain, string name, string shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name));
        if (material != null && material.shader.name != shader) plain.Add(MaterialPath(name));
    }

    private static bool IsPlainAtom()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("HubRaceMiniAtom"));
        return prefab != null && IsBuiltIn(prefab.GetComponent<MeshFilter>(), "Sphere");
    }

    private static bool IsPlainPortal()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("HubRacePortal"));
        return prefab != null && IsBuiltIn(prefab.GetComponent<HubRacePortal>().Visual.GetComponent<MeshFilter>(), "Cylinder");
    }

    private static bool IsPlainHud()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("HubRaceHud"));
        return prefab != null && prefab.GetComponent<HubRaceHud>().Card == null;
    }

    private static bool IsBuiltIn(MeshFilter filter, string mesh)
    {
        return filter != null && filter.sharedMesh != null && filter.sharedMesh.name == mesh;
    }

    private static string MeshPath(string name) => MeshFolder + "/HubRace_" + name + ".asset";
    private static Shader VortexShader() => AssetDatabase.LoadAssetAtPath<Material>(VortexMaterial).shader;

    private static string FolderName(HubRaceData race) => "World_" + race.LockId;
    private static string PrefabPath(string name) => PrefabFolder + "/" + name + ".prefab";
    private static string MaterialPath(string name) => MaterialFolder + "/M_HubRace_" + name + ".mat";

    private static GameObject FindRoot(string name)
    {
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        return null;
    }

    private static HubRacePortal FindPortal(HubRaceData race)
    {
        foreach (HubRacePortal portal in Object.FindObjectsByType<HubRacePortal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (portal.Data == race) return portal;
        return null;
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------
    private static void Build(List<HubRaceData> races)
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs/Hub", "Race");
        if (!AssetDatabase.IsValidFolder("Assets/ART/Meshes")) AssetDatabase.CreateFolder("Assets/ART", "Meshes");
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/ART/Meshes", "Hub");
        MiniAtomPrefab();   // made, or given their final look, before the scene uses them
        PortalPrefab();
        HudPrefab();
        Undo.SetCurrentGroupName(UndoName);

        GameObject root = FindRoot(RootName);
        if (root == null) root = NewObject(RootName, null);
        root.SetActive(true);

        HubRace runner = root.GetComponent<HubRace>();
        if (runner == null) runner = Undo.AddComponent<HubRace>(root);
        Undo.RecordObject(runner, UndoName);

        runner.Hud = root.GetComponentInChildren<HubRaceHud>(true);
        if (runner.Hud == null)
            runner.Hud = Place(HudPrefab(), root.transform, "HubRaceHud").GetComponent<HubRaceHud>();

        Transform shotCamera = root.transform.Find(ShotCameraName);
        if (shotCamera == null)
        {
            shotCamera = NewObject(ShotCameraName, root.transform).transform;
            CinemachineCamera made = shotCamera.gameObject.AddComponent<CinemachineCamera>();
            made.Priority = 100;
            shotCamera.gameObject.SetActive(false);
        }
        runner.ShotCamera = shotCamera.GetComponent<CinemachineCamera>();

        var tracks = new List<HubRace.Track>();
        foreach (HubRaceData race in races)
        {
            PortalMaterial(race);
            Transform old = root.transform.Find(race.name);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            tracks.Add(BuildTrack(race, root.transform));
            if (FindPortal(race) == null) BuildPortal(race);
        }

        runner.Tracks = tracks.ToArray();
        EditorUtility.SetDirty(runner);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Hub Races: " + races.Count + " race(s) built. Save the scene to keep them.");
    }

    private static HubRace.Track BuildTrack(HubRaceData race, Transform parent)
    {
        GameObject root = NewObject(race.name, parent);
        var track = new HubRace.Track { Data = race, Root = root, Atoms = new Transform[race.Atoms.Length] };

        Transform blocks = NewObject("Blocks", root.transform).transform;
        Material blockMaterial = BlockMaterial(race);
        foreach (HubRaceData.Block block in race.Blocks)
        {
            GameObject go = NewObject(block.Name, blocks);
            go.transform.position = block.Centre;
            NeonBlock neon = go.AddComponent<NeonBlock>();   // it brings its Box Collider
            neon.Visual = NewCube("Visual", go.transform, blockMaterial).transform;
            neon.Anchor = NeonBlock.AnchorType.Center;
            neon.CellSize = 1f;
            neon.Size = block.Size;
            neon.Apply();
        }

        Transform walls = NewObject("Walls", root.transform).transform;
        Material wallMaterial = WallMaterial(race);
        Vector3 min = race.Bounds.min, max = race.Bounds.max, centre = race.Bounds.center;
        float middle = (min.y + CeilingY) * 0.5f, tall = CeilingY - min.y, half = WallThickness * 0.5f;
        float wide = max.x - min.x, deep = max.z - min.z;
        AddWall(walls, "Wall_W", new Vector3(min.x - half, middle, centre.z), new Vector3(WallThickness, tall, deep), wallMaterial);
        AddWall(walls, "Wall_E", new Vector3(max.x + half, middle, centre.z), new Vector3(WallThickness, tall, deep), wallMaterial);
        AddWall(walls, "Wall_S", new Vector3(centre.x, middle, min.z - half), new Vector3(wide, tall, WallThickness), wallMaterial);
        AddWall(walls, "Wall_N", new Vector3(centre.x, middle, max.z + half), new Vector3(wide, tall, WallThickness), wallMaterial);
        for (int i = 0; i < race.Walls.Length; i++)
            AddWall(walls, "Shortcut_" + (i + 1), race.Walls[i].Centre, race.Walls[i].Size, wallMaterial);
        AddWall(walls, "Ceiling (invisible)", new Vector3(centre.x, CeilingY + half, centre.z),
            new Vector3(wide + 2f * WallThickness, WallThickness, deep + 2f * WallThickness), null);

        Transform atoms = NewObject("MiniAtoms", root.transform).transform;
        for (int i = 0; i < race.Atoms.Length; i++)
        {
            track.Atoms[i] = Place(MiniAtomPrefab(), atoms, "Mini_" + (i + 1).ToString("00")).transform;
            track.Atoms[i].position = race.AtomPosition(i);
        }

        GameObject real = Place(AssetDatabase.LoadAssetAtPath<GameObject>(AtomPrefab), root.transform, "RealAtom");
        real.transform.position = race.StartPoint + Vector3.up;
        track.RealAtom = real.GetComponent<Atom>();
        track.RealAtom.NoteNumber = race.NoteNumber;
        track.RealAtom.Id = 0;
        track.RealAtom.Save = Atom.SaveRule.OnPickup;
        track.RealAtom.HideWhenRecovered = false;
        track.RealAtom.GhostMaterial = FlatMaterial("AtomGhost", new Color(1f, 1f, 1f, 0.25f));
        real.SetActive(false);

        // the lights. Before the extras: the trail feels the floor, not the flames.
        Physics.SyncTransforms();
        Material trailMaterial = TrailMaterial(race);
        Material lightMaterial = LightMaterial();
        AddLight(root.transform, "Trail", TrailMesh(race), trailMaterial);
        track.Comets = AddLight(root.transform, "Comets", CometMesh(race), lightMaterial);
        track.Comets.SetActive(false);
        track.Column = AddLight(root.transform, "Column", ColumnMesh(), lightMaterial);
        track.Column.transform.position = race.StartPoint;
        track.Column.SetActive(false);

        var dangers = new List<GameObject>();
        Transform extras = NewObject("Extras", root.transform).transform;
        foreach (HubRaceData.Extra extra in race.Extras)
        {
            if (extra.Prefab == null) continue;
            GameObject go = Place(extra.Prefab, extras, extra.Prefab.name);
            go.transform.SetPositionAndRotation(extra.Position, Quaternion.Euler(extra.Rotation));
            if (go.TryGetComponent(out FireJet jet))
            {
                jet.TimeOffset = extra.TimeOffset;
                PrefabUtility.RecordPrefabInstancePropertyModifications(jet);
            }
            if (extra.OffWhenWon) dangers.Add(go);
            if (extra.Size != Vector3.zero)
            {
                if (go.TryGetComponent(out NeonBlock neon))
                {
                    neon.Size = Vector3Int.RoundToInt(extra.Size);
                    neon.Apply();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(neon);
                }
                else go.transform.localScale = extra.Size;
            }
            // written down now: a prefab that is imported again would put an unrecorded change back
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }

        track.Dangers = dangers.ToArray();
        root.SetActive(false);
        return track;
    }

    private static void BuildPortal(HubRaceData race)
    {
        GameObject go = Place(PortalPrefab(), FindRoot(FolderName(race)).transform, "HubRacePortal");
        go.transform.position = race.StartPoint;

        HubRacePortal portal = go.GetComponent<HubRacePortal>();
        portal.Data = race;
        foreach (HubLock hubLock in Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (hubLock.Id == race.LockId) portal.Lock = hubLock;

        portal.Visual.GetComponent<MeshRenderer>().sharedMaterial = PortalMaterial(race);
    }

    private static GameObject AddLight(Transform parent, string name, Mesh mesh, Material material)
    {
        GameObject go = NewObject(name, parent);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go;
    }

    private static void AddWall(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
    {
        GameObject wall = NewObject(name, parent);
        wall.layer = WallLayer;
        wall.transform.position = centre;
        wall.AddComponent<BoxCollider>().size = size;
        if (material != null) NewCube("Visual", wall.transform, material).transform.localScale = size;
    }

    // ------------------------------------------------------------------
    // OBJECTS
    // ------------------------------------------------------------------
    private static GameObject NewObject(string name, Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject Place(GameObject prefab, Transform parent, string name)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        return go;
    }

    private static GameObject NewCube(string name, Transform parent, Material material)
    {
        return NewShape(PrimitiveType.Cube, name, parent, material);
    }

    private static GameObject NewShape(PrimitiveType type, string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);

        // neon does not need shadows
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = material;
        return go;
    }

    // ------------------------------------------------------------------
    // MATERIALS (made once, then yours to tune)
    // ------------------------------------------------------------------
    // the recipe of the hub blocks in the world color. A race block belongs to no zone: it has its own light.
    private static Material BlockMaterial(HubRaceData race)
    {
        string path = MaterialPath("Block_" + race.World.name);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            if (material.GetFloat("_ZoneLight") >= 1f)
            {
                material.SetFloat("_ZoneLight", RaceBlockLight);
                SaveOnly(material);
            }
            return material;
        }

        material = NeonMaterial(race.Color);
        material.SetFloat("_ZoneLight", RaceBlockLight);
        HubLayoutBuilder.MakeSolid(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material WallMaterial(HubRaceData race)
    {
        return LookMaterial("Wall_" + race.World.name, WallShader, material => material.SetColor("_Color", Hdr(race.Color, 1.6f)));
    }

    // the world color pushed toward white: it reads on a floor of the same color
    private static Material TrailMaterial(HubRaceData race)
    {
        return LookMaterial("Trail_" + race.World.name, TrailShader, material => material.SetColor("_Color", Hdr(Color.Lerp(race.Color, Color.white, 0.1f), 2.2f)));
    }

    // the comets and the column of the real atom: white, like the atom
    private static Material LightMaterial()
    {
        return LookMaterial("Lights", TrailShader, material => material.SetColor("_Color", new Color(1.6f, 1.65f, 1.8f, 1f)));
    }

    private static Material AtomMaterial()
    {
        return LookMaterial("MiniAtom", AtomShader, material => material.enableInstancing = true);
    }

    // the old vortex portal, in the color of the world
    private static Material PortalMaterial(HubRaceData race)
    {
        return LookMaterial("Portal_" + race.World.name, VortexShader().name, material =>
        {
            material.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(VortexMaterial));
            material.SetColor("_FlameColor", Hdr(race.Color, 0.9f));
            material.SetColor("_CoreColor", Hdr(Color.Lerp(race.Color, Color.white, 0.1f), 1.8f));
            material.SetColor("_HexColor", Hdr(race.Color, 1.6f));
            material.SetColor("_InteriorColor", Hdr(race.Color, 0.12f));
            material.SetFloat("_FlameSpeed", 0.6f);
        });
    }

    // Made once, then yours to tune. A material that still has the plain look of the first version changes shader.
    private static Material LookMaterial(string name, string shader, System.Action<Material> setUp)
    {
        string path = MaterialPath(name);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null && material.shader.name == shader) return material;

        bool isNew = material == null;
        var fresh = new Material(Shader.Find(shader));
        setUp(fresh);
        if (isNew)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }

        // a clean copy: none of the old properties, keywords and tags stay behind
        fresh.name = material.name;
        EditorUtility.CopySerialized(fresh, material);
        Object.DestroyImmediate(fresh);
        SaveOnly(material);
        return material;
    }

    // only this one: AssetDatabase.SaveAssets would also write every other asset that waits to be saved
    private static void SaveOnly(Object asset)
    {
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static Color Hdr(Color color, float power)
    {
        color *= power;
        color.a = 1f;
        return color;
    }

    private static Material NeonMaterial(Color color)
    {
        HubLayoutData layout = AssetDatabase.LoadAssetAtPath<HubLayoutData>(LayoutData);
        color.a = 1f;
        var material = new Material(layout.BaseMaterial);
        material.SetColor("_EdgeColor", color * 2.2f);
        material.SetColor("_GridColor", color * 0.8f);
        material.SetColor("_FillColor", color * 0.015f);
        material.SetFloat("_ZoneLight", 1f);
        if (layout.FadeEnd > 0f)
        {
            material.SetFloat("_FadeStart", layout.FadeStart);
            material.SetFloat("_FadeEnd", layout.FadeEnd);
        }
        return material;
    }

    // URP Unlit. Alpha below 1 = see-through.
    private static Material FlatMaterial(string name, Color color)
    {
        string path = MaterialPath(name);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", color);
        if (color.a < 1f)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ------------------------------------------------------------------
    // PREFABS (made once, then yours to tune)
    // ------------------------------------------------------------------
    private static GameObject MiniAtomPrefab()
    {
        string path = PrefabPath("HubRaceMiniAtom");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Mesh mesh = MiniAtomMesh();
        Material material = AtomMaterial();
        if (prefab != null)
        {
            if (IsPlainAtom()) Change(path, contents => LookLikeAtom(contents, mesh, material));
            return prefab;
        }

        GameObject go = NewShape(PrimitiveType.Sphere, "HubRaceMiniAtom", null, material);
        LookLikeAtom(go, mesh, material);
        return SavePrefab(go, path);
    }

    private static void LookLikeAtom(GameObject go, Mesh mesh, Material material)
    {
        go.transform.localScale = Vector3.one;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // flat on the ground. The ring is as wide as the trigger, the flames reach about 5 units.
    private static void LookLikeVortex(GameObject visual)
    {
        visual.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        visual.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        visual.transform.localScale = new Vector3(7f, 7f, 1f);
    }

    // edits a prefab in place: the objects of the scene keep their links to it
    private static void Change(string path, System.Action<GameObject> change)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            change(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static GameObject PortalPrefab()
    {
        string path = PrefabPath("HubRacePortal");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null)
        {
            if (IsPlainPortal()) Change(path, contents => LookLikeVortex(contents.GetComponent<HubRacePortal>().Visual));
            return prefab;
        }

        var go = new GameObject("HubRacePortal");
        HubRacePortal portal = go.AddComponent<HubRacePortal>();
        portal.Visual = NewShape(PrimitiveType.Quad, "Visual", go.transform, null);
        LookLikeVortex(portal.Visual);

        var leave = new GameObject("LeavePoint");
        leave.transform.SetParent(go.transform, false);
        leave.transform.localPosition = new Vector3(0f, 0f, -4f);
        portal.LeavePoint = leave.transform;
        return SavePrefab(go, path);
    }

    private static GameObject HudPrefab()
    {
        string path = PrefabPath("HubRaceHud");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null)
        {
            if (IsPlainHud())
                Change(path, contents =>
                {
                    Transform plain = contents.transform.Find("Card");
                    if (plain != null) Object.DestroyImmediate(plain.gameObject);
                    contents.GetComponent<HubRaceHud>().Card = BuildCard(contents.transform);
                });
            return prefab;
        }

        var go = new GameObject("HubRaceHud", typeof(Canvas), typeof(CanvasScaler), typeof(HubRaceHud));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;   // over the hub counters, under the menus and the white fade
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        HubRaceHud hud = go.GetComponent<HubRaceHud>();

        RectTransform run = NewRect("Run", go.transform);
        hud.RunPanel = run.gameObject;
        hud.TimeText = NewText("Time", run, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(600f, 110f), 96f, true);
        hud.CountText = NewText("Count", run, new Vector2(0.5f, 1f), new Vector2(0f, -155f), new Vector2(600f, 50f), 36f, false);

        hud.Card = BuildCard(go.transform);
        run.gameObject.SetActive(false);
        return SavePrefab(go, path);
    }

    // ------------------------------------------------------------------
    // THE CARD: the places, sizes and fonts of the level list (LevelListBuilder), so the two screens are one family
    // ------------------------------------------------------------------
    private const float Left = -876f;       // header and footer start
    private const float RowLeft = -858f;    // the rows start (inside the frame of the buttons)
    private static readonly Color Ink = new Color(0.92f, 0.93f, 0.95f, 1f);
    private static readonly Color LabelColor = new Color(0.88f, 0.9f, 0.93f, 0.85f);
    private static List<Graphic> s_tinted;

    private static HubRaceCard BuildCard(Transform parent)
    {
        s_tinted = new List<Graphic>();
        RectTransform root = NewRect("Card", parent);
        root.sizeDelta = new Vector2(-72f, -72f);
        Image back = root.gameObject.AddComponent<Image>();
        back.color = new Color(0.008f, 0.01f, 0.018f, 0.94f);
        back.raycastTarget = false;
        HubRaceCard card = root.gameObject.AddComponent<HubRaceCard>();
        Brackets(root, 70f, 2f, 0.7f);

        // header
        card.AlertText = CardText("Alert", root, new Vector2(Left, 455f), new Vector2(900f, 34f), "ShareTechMono_SDF", 24f, 28f, Color.white, true);
        Bar("AlertLine", root, new Vector2(Left, 432f), new Vector2(110f, 3f), 1f);
        card.TitleText = CardText("Title", root, new Vector2(Left - 4f, 375f), new Vector2(1740f, 100f), "Montserrat_Bold_SDF", 88f, 14f, Color.white, true);
        card.TitleText.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/ART/Fonts/TMP/Montserrat_Bold_SDF - Alert Glow.mat");
        card.TitleText.enableAutoSizing = true;   // a long race name still fits
        card.TitleText.fontSizeMin = 40f;
        card.TitleText.fontSizeMax = 88f;
        card.HeaderText = CardText("Header", root, new Vector2(Left, 302f), new Vector2(1300f, 46f), "Montserrat_Medium_SDF", 36f, 0f, Color.white, true);
        Dashes("TopDashes", root, new Vector2(Left, 262f));

        // the 3 rows
        card.Rows = new HubRaceCard.Row[3];
        for (int i = 0; i < 3; i++)
        {
            float y = 185f - 78f * i;
            card.Rows[i] = new HubRaceCard.Row
            {
                Label = CardText("Label" + (i + 1), root, new Vector2(RowLeft, y), new Vector2(330f, 40f), "ShareTechMono_SDF", 26f, 10f, LabelColor, false),
                Value = CardText("Value" + (i + 1), root, new Vector2(RowLeft + 350f, y), new Vector2(700f, 62f), "Montserrat_Medium_SDF", 48f, 0f, Ink, false)
            };
        }

        // the big atom on the right
        RectTransform icon = Place("Atom", root, new Vector2(470f, 20f), new Vector2(380f, 380f));
        icon.gameObject.AddComponent<CanvasRenderer>();
        card.AtomIcon = icon.gameObject.AddComponent<ProgressIconGraphic>();
        card.AtomIcon.raycastTarget = false;
        card.AtomIcon.LineWidth = 0.02f;
        card.AtomIcon.GlowAlpha = 0.12f;

        // the buttons
        card.Buttons = new HubRaceCard.Button[3];
        for (int i = 0; i < 3; i++)
        {
            RectTransform button = Place("Button" + (i + 1), root, new Vector2(Left + 200f, -110f - 82f * i), new Vector2(400f, 70f));
            RectTransform selected = NewRect("Selected", button);
            Halo(selected, Vector2.zero, new Vector2(640f, 130f), 0.06f);
            Image fill = selected.gameObject.AddComponent<Image>();
            fill.color = new Color(1f, 1f, 1f, 0.03f);
            fill.raycastTarget = false;
            s_tinted.Add(fill);
            Brackets(selected, 24f, 3f, 0.95f);
            card.Buttons[i] = new HubRaceCard.Button
            {
                Root = button.gameObject,
                Selected = selected.gameObject,
                Text = CardText("Text", button, new Vector2(-176f, 0f), new Vector2(350f, 60f), "Montserrat_Medium_SDF", 42f, 6f, Ink, false)
            };
        }

        // footer
        Dashes("BottomDashes", root, new Vector2(Left, -372f));
        Bar("KeysLine", root, new Vector2(Left, -394f), new Vector2(150f, 3f), 1f);
        card.KeysText = CardText("Keys", root, new Vector2(Left, -432f), new Vector2(1200f, 40f), "Montserrat_Medium_SDF", 28f, 0f, Color.white, true);

        card.Tinted = s_tinted.ToArray();
        root.gameObject.SetActive(false);
        return card;
    }

    private static RectTransform Place(string name, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    // position = its left middle
    private static TMP_Text CardText(string name, Transform parent, Vector2 leftMiddle, Vector2 size, string font, float fontSize, float spacing, Color color, bool tinted)
    {
        RectTransform rect = Place(name, parent, leftMiddle, size);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = leftMiddle;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ART/Fonts/TMP/" + font + ".asset");
        text.fontSize = fontSize;
        text.characterSpacing = spacing;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.color = color;
        text.text = "";
        if (tinted) s_tinted.Add(text);
        return text;
    }

    private static void Bar(string name, Transform parent, Vector2 leftMiddle, Vector2 size, float alpha)
    {
        RectTransform rect = Place(name, parent, leftMiddle, size);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = leftMiddle;
        Tint(rect, alpha);
    }

    private static void Tint(RectTransform rect, float alpha)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, alpha);
        image.raycastTarget = false;
        s_tinted.Add(image);
    }

    private static void Dashes(string name, Transform parent, Vector2 leftMiddle)
    {
        TMP_Text text = CardText(name, parent, leftMiddle, new Vector2(1060f, 20f), "ShareTechMono_SDF", 18f, 20f, new Color(1f, 1f, 1f, 0.45f), true);
        text.text = new string('-', 62);
    }

    private static void Halo(Transform parent, Vector2 position, Vector2 size, float alpha)
    {
        RectTransform rect = Place("Halo", parent, position, size);
        rect.gameObject.AddComponent<CanvasRenderer>();
        CoreChipGraphic halo = rect.gameObject.AddComponent<CoreChipGraphic>();
        halo.Shape = CoreChipGraphic.ChipShape.Glow;
        halo.GlowSize = size;
        halo.GlowCore = 0.2f;
        halo.color = new Color(1f, 1f, 1f, alpha);
        halo.raycastTarget = false;
        s_tinted.Add(halo);
    }

    private static void Brackets(RectTransform parent, float length, float thickness, float alpha)
    {
        for (int corner = 0; corner < 4; corner++)
        {
            var anchor = new Vector2(corner % 2, corner / 2);
            for (int arm = 0; arm < 2; arm++)
            {
                RectTransform rect = NewRect("Bracket" + corner + (arm == 0 ? "H" : "V"), parent);
                rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = arm == 0 ? new Vector2(length, thickness) : new Vector2(thickness, length);
                Tint(rect, alpha);
            }
        }
    }

    // ------------------------------------------------------------------
    // MESHES (made again at each build, in the same assets)
    // ------------------------------------------------------------------
    private class MeshData
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uv = new List<Vector2>();
        public readonly List<Vector3> Data = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public int Add(Vector3 point, Vector3 normal, Vector2 uv, Vector3 data)
        {
            Points.Add(point);
            Normals.Add(normal);
            Uv.Add(uv);
            Data.Add(data);
            return Points.Count - 1;
        }

        public void Quad(int a, int b, int c, int d)
        {
            Triangles.AddRange(new[] { a, b, c, c, b, d });
        }

        public Mesh Save(string name, Bounds bounds)
        {
            string path = MeshPath(name);
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "HubRace_" + name;
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uv);
            mesh.SetUVs(1, Data);
            mesh.SetTriangles(Triangles, 0);
            mesh.bounds = bounds;   // the shader moves the corners
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            SaveOnly(mesh);
            return mesh;
        }
    }

    // A nucleus (80 triangles), 3 orbits (144 each) and 3 electrons (8 each): 536 triangles
    private static Mesh MiniAtomMesh()
    {
        const float orbit = 0.45f, tube = 0.013f, nucleus = 0.13f, electron = 0.05f;
        const int steps = 24, sides = 3;
        var data = new MeshData();

        AddBall(data, nucleus);
        for (int i = 0; i < 3; i++)
        {
            // the same tilt as the real atom (Atom.cs)
            Quaternion turn = Quaternion.Euler(0f, 0f, 60f * i) * Quaternion.Euler(70f, 0f, 0f);
            Vector3 axis = turn * Vector3.forward;
            int first = data.Points.Count;
            for (int s = 0; s <= steps; s++)
            {
                float a = s % steps * Mathf.PI * 2f / steps;
                Vector3 outward = turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int k = 0; k < sides; k++)
                {
                    float b = k * Mathf.PI * 2f / sides;
                    Vector3 normal = outward * Mathf.Cos(b) + axis * Mathf.Sin(b);
                    data.Add(outward * orbit + normal * tube, normal, new Vector2(1f, tube), axis);
                }
            }
            for (int s = 0; s < steps; s++)
                for (int k = 0; k < sides; k++)
                {
                    int a = first + s * sides, next = (k + 1) % sides;
                    data.Quad(a + k, a + sides + k, a + next, a + sides + next);
                }

            AddElectron(data, turn * Quaternion.Euler(0f, 0f, 120f * i) * Vector3.right * orbit, electron, axis);
        }
        return data.Save("MiniAtom", new Bounds(Vector3.zero, Vector3.one * 1.6f));
    }

    private static void AddElectron(MeshData data, Vector3 middle, float radius, Vector3 axis)
    {
        Vector3[] tips = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
        int first = data.Points.Count;
        foreach (Vector3 tip in tips) data.Add(middle + tip * radius, tip, new Vector2(2f, radius), axis);
        int[] faces = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
        foreach (int face in faces) data.Triangles.Add(first + face);
    }

    // an icosahedron, each face cut in 4
    private static void AddBall(MeshData data, float radius)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var points = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        int[] faces = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        var middles = new Dictionary<long, int>();
        int Middle(int a, int b)
        {
            long key = ((long)Mathf.Min(a, b) << 32) + Mathf.Max(a, b);
            if (middles.TryGetValue(key, out int found)) return found;
            points.Add((points[a].normalized + points[b].normalized) * 0.5f);
            return middles[key] = points.Count - 1;
        }

        var triangles = new List<int>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            int a = faces[i], b = faces[i + 1], c = faces[i + 2];
            int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
            triangles.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }

        int first = data.Points.Count;
        foreach (Vector3 point in points) data.Add(point.normalized * radius, point.normalized, new Vector2(0f, radius), Vector3.up);
        foreach (int corner in triangles) data.Triangles.Add(first + corner);
    }

    private static Mesh ColumnMesh()
    {
        const float height = 34f;
        const int steps = 8;
        var data = new MeshData();
        for (int i = 0; i <= steps; i++)
            AddRibbonPoint(data, Vector3.up * (height * i / steps), Vector3.up, i / (float)steps, new Vector3(2f, 0f, 1f), i > 0);
        return data.Save("Column", new Bounds(Vector3.up * height * 0.5f, new Vector3(12f, height, 12f)));
    }

    // one ribbon per mini atom: every corner is AT the atom, the shader flies it to the middle
    private static Mesh CometMesh(HubRaceData race)
    {
        const int steps = 14;
        var data = new MeshData();
        for (int atom = 0; atom < race.Atoms.Length; atom++)
            for (int i = 0; i <= steps; i++)
                AddRibbonPoint(data, race.AtomPosition(atom), Vector3.up, i / (float)steps, new Vector3(3f, atom / (float)race.Atoms.Length, 1f), i > 0);
        return data.Save("Comets_" + race.Id, race.Bounds);
    }

    private static void AddRibbonPoint(MeshData data, Vector3 point, Vector3 along, float at, Vector3 info, bool linked)
    {
        int left = data.Add(point, along, new Vector2(at, -1f), info);
        int right = data.Add(point, along, new Vector2(at, 1f), info);
        if (linked) data.Quad(left - 2, right - 2, left, right);
    }

    // ------------------------------------------------------------------
    // THE TRAIL: a line of light on the floor. Where the floor stops (a gap, a step, lava) it jumps to the next solid place.
    // ------------------------------------------------------------------
    private const float TrailStep = 0.5f;
    private const float TrailLift = 0.08f;       // above the floor
    private const float TrailMaxStep = 0.3f;     // a bigger difference between two points is a jump
    private const float TrailJumpRoom = 3f;      // a jump is at least this long on the ground (when there is room)
    private const float ArrowTurn = 25f;         // an arrow after a turn of this many degrees
    private const float ArrowDistance = 1.7f;    // this far after the turn

    private struct TrailPoint
    {
        public Vector3 Position;
        public bool InAir;
    }

    private static Mesh TrailMesh(HubRaceData race)
    {
        var data = new MeshData();
        Vector3 from = race.StartPoint;
        Vector3 lastWay = Vector3.zero;
        float length = 0f;

        // part i leads to atom i, the last part goes back to the start
        for (int part = 0; part <= race.Atoms.Length; part++)
        {
            var stops = new List<Vector3>();
            if (part < race.Atoms.Length)
            {
                if (race.Atoms[part].Via != null) stops.AddRange(race.Atoms[part].Via);
                stops.Add(race.Atoms[part].Position);
            }
            else stops.Add(race.StartPoint);

            foreach (Vector3 to in stops)
            {
                List<TrailPoint> points = Leg(from, to);
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 before = points[Mathf.Max(i - 1, 0)].Position, after = points[Mathf.Min(i + 1, points.Count - 1)].Position;
                    if (i > 0) length += Vector3.Distance(points[i - 1].Position, points[i].Position);
                    AddRibbonPoint(data, points[i].Position, (after - before).normalized, length, new Vector3(0f, part, points[i].InAir ? 1f : 0f), i > 0);
                }

                Vector3 way = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
                if (lastWay == Vector3.zero || Vector3.Angle(lastWay, way) > ArrowTurn) AddArrow(data, points, way, part);
                lastWay = way;
                from = to;
            }
        }
        return data.Save("Trail_" + race.Id, race.Bounds);
    }

    private static void AddArrow(MeshData data, List<TrailPoint> points, Vector3 way, int part)
    {
        Vector3 start = points[0].Position;
        TrailPoint place = points[0];
        foreach (TrailPoint point in points)
        {
            if (point.InAir) break;   // on the floor only: before the jump
            place = point;
            if (Vector3.Distance(start, point.Position) >= ArrowDistance) break;
        }
        if (place.InAir) return;

        var info = new Vector3(1f, part, 0f);
        Vector3 at = place.Position + Vector3.up * 0.02f;
        int a = data.Add(at, way, new Vector2(-1f, -1f), info);
        int b = data.Add(at, way, new Vector2(-1f, 1f), info);
        int c = data.Add(at, way, new Vector2(1f, -1f), info);
        int d = data.Add(at, way, new Vector2(1f, 1f), info);
        data.Quad(a, b, c, d);
    }

    private static List<TrailPoint> Leg(Vector3 from, Vector3 to)
    {
        int count = Mathf.Max(2, Mathf.CeilToInt(Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude / TrailStep));
        var forward = new float[count + 1];
        var backward = new float[count + 1];
        int last = Walk(from, to, count, forward);                 // how far the floor goes from the first place
        int first = count - Walk(to, from, count, backward);       // and from the second one, backwards

        var points = new List<TrailPoint>();
        Vector3 At(int i, float y)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)count);
            p.y = y + TrailLift;
            return p;
        }

        if (last == count && Mathf.Abs(forward[count] - to.y) < 0.4f)
        {
            for (int i = 0; i <= count; i++) points.Add(new TrailPoint { Position = At(i, forward[i]) });
            return points;
        }

        // a jump needs some room, or the ribbon folds at the top
        int room = Mathf.Min(count, Mathf.CeilToInt(TrailJumpRoom / TrailStep));
        if (last >= first) last = Mathf.Max(0, first - Mathf.Max(2, count / 2));
        while (first - last < room && (last > 0 || first < count))
        {
            if (last > 0) last--;
            if (first - last < room && first < count) first++;
        }
        for (int i = 0; i <= last; i++) points.Add(new TrailPoint { Position = At(i, forward[i]) });

        Vector3 a = At(last, forward[last]), b = At(first, backward[count - first]);
        float height = Mathf.Abs(b.y - a.y) * 0.5f + Mathf.Clamp(Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude * 0.2f, 0.5f, 1.8f);
        const int steps = 16;
        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            points.Add(new TrailPoint { Position = Vector3.Lerp(a, b, t) + Vector3.up * (4f * height * t * (1f - t)), InAir = true });
        }

        for (int i = first; i <= count; i++) points.Add(new TrailPoint { Position = At(i, backward[count - i]) });
        return points;
    }

    // Follows the floor from "from" toward "to". Returns the last point before it stops, and fills the heights.
    private static int Walk(Vector3 from, Vector3 to, int count, float[] heights)
    {
        heights[0] = from.y;
        if (!Floor(from, out float y) || Mathf.Abs(y - from.y) > 0.4f) return 0;   // a place in the air

        for (int i = 1; i <= count; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)count);
            p.y = heights[i - 1];
            if (!Floor(p, out y) || Mathf.Abs(y - p.y) > TrailMaxStep) return i - 1;
            heights[i] = y;
        }
        return count;
    }

    private static readonly Collider[] s_touched = new Collider[16];

    private static bool Floor(Vector3 place, out float y)
    {
        y = place.y;
        int layers = ~((1 << WallLayer) | (1 << 3));   // not our own walls, not the player
        if (!Physics.Raycast(place + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.5f, layers, QueryTriggerInteraction.Ignore)) return false;
        y = hit.point.y;

        int count = Physics.OverlapSphereNonAlloc(hit.point + Vector3.up * 0.1f, 0.05f, s_touched, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
            if (s_touched[i].TryGetComponent(out Hazard _)) return false;   // lava
        return true;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text NewText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, bool bold)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/ART/Fonts/TMP/" + (bold ? "Montserrat_Bold_SDF" : "Montserrat_Medium_SDF") + ".asset");
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    private static GameObject SavePrefab(GameObject go, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }
}

// Inspector of a race asset: while it is selected, its trail is drawn in the Scene view and each atom has a handle.
[CustomEditor(typeof(HubRaceData))]
public class HubRaceDataEditor : Editor
{
    private void OnEnable()
    {
        SceneView.duringSceneGui += DrawScene;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawScene;
    }

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Scene view: move the handles to move the atoms (the return point follows by the same amount).\n" +
                                "The light on the ground, blocks, walls and extras: run Elemento > Hub > Build Races after a change.", MessageType.Info);
        DrawDefaultInspector();
    }

    private void DrawScene(SceneView view)
    {
        var data = (HubRaceData)target;
        if (data == null || data.Atoms == null) return;

        Handles.color = Color.white;
        Vector3 last = data.StartPoint + Vector3.up * data.AtomHeight;
        Vector3 start = last;

        for (int i = 0; i < data.Atoms.Length; i++)
        {
            Vector3 atom = data.AtomPosition(i);
            Handles.DrawLine(last, atom);
            Handles.Label(atom + Vector3.up, (i + 1).ToString());
            last = atom;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(atom, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) continue;

            Undo.RecordObject(data, "Move Race Atom");
            data.Atoms[i].Position += moved - atom;
            data.Atoms[i].ReturnPoint += moved - atom;
            EditorUtility.SetDirty(data);
        }

        Handles.DrawLine(last, start);
        Handles.color = data.Color;
        Handles.DrawWireCube(data.Bounds.center, data.Bounds.size);
    }
}
#endif
