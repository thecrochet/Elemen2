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
// the lights: the trail on the ground (it follows the floor and jumps over the gaps), the comets and the column of the real atom,
// and what the arrival needs: the hole in the sky and the sheet of light on the floor.
// HUB_RACES stays at the scene root and active, each Race_... is inactive (HubRace switches it on).
//
// It lists what it creates or replaces and asks first. Only Race_... objects are replaced: never edit inside them by hand.
// The hole (in the folder World_<World>), the HUD, the materials and the prefabs are made once, then never touched again.
// (One exception: those made by an older version of this builder are given their final look, once.)
// The meshes in Assets/ART/Meshes/Hub are made again at each build.
public static class HubRaceBuilder
{
    private const string DataFolder = "Assets/Data/Hub";
    private const string PrefabFolder = "Assets/Prefabs/Hub/Race";
    private const string MaterialFolder = "Assets/ART/Materials/Hub";
    private const string AtomPrefab = "Assets/Prefabs/LEVEL/Flow/Atom.prefab";
    private const string LayoutData = "Assets/Data/Hub/HubLayout.asset";
    private const string MeshFolder = "Assets/ART/Meshes/Hub";
    private const string FireJetPrefab = "Assets/Prefabs/LEVEL/Hazards/FireJet.prefab";
    private const string AtomShader = "Elemento/Hub/HubRaceAtom";
    private const string TrailShader = "Elemento/Hub/HubRaceTrail";
    private const string WallShader = "Elemento/Hub/HubRaceWall";
    private const string HoleShader = "Elemento/Hub/HubRaceHole";
    private const string HatchShader = "Elemento/Hub/HubRaceHatch";
    private const string ShotCameraName = "RaceShotCamera";
    private const float RaceBlockLight = 1f;      // the light of the race blocks before Race Dim (HubLightDirector): the same as the blocks of the hub
    private const float OldBlockLight = 0.45f;    // before R3 the race blocks were not dimmed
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

        foreach (string shader in new[] { AtomShader, TrailShader, WallShader, HoleShader, HatchShader })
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
                    + (race.Walls.Length + 4) + " walls, 1 ceiling, " + race.Atoms.Length + " mini atoms, 1 atom, " + race.Extras.Length + " extras, trail, comets, column, sky hole, wave)\n";
            if (FindPortal(race) == null) text += "CREATE: " + FolderName(race) + "/HubRacePortal\n";
        }

        var assets = new List<string>();
        foreach (string prefab in new[] { "HubRaceMiniAtom", "HubRacePortal", "HubRaceHud", "HubRaceFireJet" })
            assets.Add(PrefabPath(prefab));
        foreach (string heat in new[] { "Off", "Warn", "On" }) assets.Add(MaterialPath("JetCollar_" + heat));
        assets.Add(MeshPath("JetCollar"));
        assets.Add(MeshPath("Hole"));
        assets.Add(MeshPath("Hatch"));
        assets.Add(MeshPath("HatchSign"));
        assets.Add(MaterialPath("HatchSign"));
        assets.Add(MaterialPath("MiniAtom"));
        assets.Add(MaterialPath("AtomGhost"));
        assets.Add(MaterialPath("Lights"));
        assets.Add(MeshPath("MiniAtom"));
        assets.Add(MeshPath("Column"));
        foreach (HubRaceData race in races)
        {
            foreach (string kind in new[] { "Block", "Wall", "Portal", "Hatch", "Trail" })
                assets.Add(MaterialPath(kind + "_" + race.World.name));
            assets.Add(MeshPath("Trail_" + race.Id));
            assets.Add(MeshPath("Comets_" + race.Id));
            assets.Add(MeshPath("Wave_" + race.Id));
        }
        assets.RemoveAll(path => AssetDatabase.LoadMainAssetAtPath(path) != null);
        if (assets.Count > 0) text += "\nNEW ASSETS:\n" + string.Join("\n", assets);

        List<string> plain = PlainAssets(races);
        if (plain.Count > 0) text += "\n\nFINAL LOOK (made by an older version):\n" + string.Join("\n", plain);
        return text;
    }

    // what an older version of this builder made, and that still has its old look
    private static List<string> PlainAssets(List<HubRaceData> races)
    {
        var plain = new List<string>();
        AddIfPlain(plain, "MiniAtom", AtomShader);
        foreach (HubRaceData race in races)
        {
            AddIfPlain(plain, "Wall_" + race.World.name, WallShader);
            AddIfPlain(plain, "Portal_" + race.World.name, HoleShader);
            Material block = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath("Block_" + race.World.name));
            if (IsOldBlock(block)) plain.Add(MaterialPath("Block_" + race.World.name));
        }
        if (IsPlainAtom()) plain.Add(PrefabPath("HubRaceMiniAtom"));
        if (IsPlainPortal() || HasNoHatch()) plain.Add(PrefabPath("HubRacePortal"));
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
        return prefab != null && !IsBuiltIn(prefab.GetComponent<HubRacePortal>().Visual.GetComponent<MeshFilter>(), "HubRace_Hole");
    }

    private static bool HasNoHatch()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("HubRacePortal"));
        return prefab != null && prefab.GetComponent<HubRacePortal>().Iris == null;
    }

    private static bool IsOldBlock(Material block) => block != null && Mathf.Approximately(block.GetFloat("_ZoneLight"), OldBlockLight);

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
        FireJetVariant();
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
            DressPortal(FindPortal(race), race);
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
        track.Wave = AddLight(root.transform, "Wave", WaveMesh(race), trailMaterial);
        track.Wave.SetActive(false);
        track.SkyHole = AddLight(root.transform, "SkyHole", HoleMesh(), PortalMaterial(race));
        track.SkyHole.transform.SetPositionAndRotation(race.StartPoint + Vector3.up * race.DropHeight, Quaternion.Euler(180f, 0f, 0f));   // it looks down
        track.SkyHole.SetActive(false);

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
    }

    // the colors of the world. A material chosen by hand stays.
    private static void DressPortal(HubRacePortal portal, HubRaceData race)
    {
        Material hatch = HatchMaterial(race);
        Dress(portal.Visual.GetComponent<MeshRenderer>(), PortalMaterial(race));
        Dress(portal.Iris, hatch);
    }

    private static void Dress(Renderer renderer, Material material)
    {
        if (renderer == null || renderer.sharedMaterial != null) return;
        Undo.RecordObject(renderer, UndoName);
        renderer.sharedMaterial = material;
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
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
            if (IsOldBlock(material))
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

    // the hole in the floor, in the color of the world
    private static Material PortalMaterial(HubRaceData race)
    {
        return LookMaterial("Portal_" + race.World.name, HoleShader, material =>
        {
            // a deeper color than the lines of the world, or the bloom makes it white
            Color.RGBToHSV(race.Color, out float hue, out _, out _);
            material.SetColor("_Color", Hdr(Color.HSVToRGB(hue, 0.8f, 1f).linear, 1.6f));
            material.SetColor("_Hot", Hdr(Color.HSVToRGB(hue, 0.55f, 1f).linear, 3f));
            material.SetColor("_RimFill", Hdr(race.Color, 0.03f));
        });
    }

    // the hatch: dark metal, its seams in the color of the hole
    private static Material HatchMaterial(HubRaceData race)
    {
        return LookMaterial("Hatch_" + race.World.name, HatchShader, material =>
            material.SetColor("_Seam", PortalMaterial(race).GetColor("_Color")));
    }

    // the atom of the lock: white in every world. It is only light: it hides nothing, and it is drawn after the ball.
    private static Material SignMaterial()
    {
        return LookMaterial("HatchSign", HatchShader, material =>
        {
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)RenderQueue.Transparent + 30;
        });
    }

    // the raised fire jet of the races: dark metal, then its rim heats up. Always at full light: a danger is never dimmed.
    private static Material CollarMaterial(string heat, Color edge, Color body, float pulse)
    {
        string path = MaterialPath("JetCollar_" + heat);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = NeonMaterial(Color.white);
        material.SetColor("_EdgeColor", edge);
        material.SetColor("_GridColor", Color.black);
        material.SetColor("_FillColor", body);
        material.SetFloat("_EdgeWidth", 0.035f);
        material.SetFloat("_GlowWidth", 0.22f);
        material.SetFloat("_PulseAmount", pulse);
        material.SetFloat("_PulseSpeed", 22f);
        HubLayoutBuilder.MakeSolid(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // Made once, then yours to tune. A material that still has the look of an older version changes shader.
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

    // flat on the ground: the shader draws the depth. The sizes are in HubRacePortal.
    private static void LookLikeHole(HubRacePortal portal)
    {
        portal.Radius = 2.5f;
        portal.NearDistance = 8f;
        portal.Visual.GetComponent<MeshFilter>().sharedMesh = HoleMesh();
        portal.Visual.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        portal.Visual.transform.localRotation = Quaternion.identity;
        portal.Visual.transform.localScale = Vector3.one;
    }

    // the iris and the atom of its lock. The iris has no material here: it takes the one of its world in the scene.
    private static void AddHatch(HubRacePortal portal, Mesh iris, Mesh sign, Material signMaterial)
    {
        GameObject metal = NewShape(PrimitiveType.Quad, "Hatch", portal.Visual.transform, null);
        metal.transform.localPosition = new Vector3(0f, 0.02f, 0f);   // just above the hole, under the top of the rim
        metal.GetComponent<MeshFilter>().sharedMesh = iris;
        portal.Iris = metal.GetComponent<MeshRenderer>();

        GameObject atom = NewShape(PrimitiveType.Quad, "HatchSign", portal.Visual.transform, signMaterial);
        atom.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        atom.GetComponent<MeshFilter>().sharedMesh = sign;
        portal.Sign = atom.GetComponent<MeshRenderer>();
        portal.Iris.enabled = portal.Sign.enabled = false;   // HubRacePortal shows them when the atom is owned
    }

    private const float CollarHeight = 0.4f;   // under the step of the ball (0.5): it rolls over it, it is never stopped

    // A variant of the fire jet of the levels, for the races only: the same jet, with a collar that stands on the floor.
    // The ball sees it from far, and the flame starts at the top of it. (Race asset: Lift 0.4 on the mini atom above.)
    private static void FireJetVariant()
    {
        string path = PrefabPath("HubRaceFireJet");
        Mesh mesh = CollarMesh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FireJetPrefab));
        go.name = "HubRaceFireJet";
        FireJet jet = go.GetComponent<FireJet>();
        go.transform.Find("Nozzle").gameObject.SetActive(false);
        go.transform.Find("Vent").gameObject.SetActive(false);
        jet.Flame.transform.localPosition += Vector3.up * CollarHeight;
        jet.WarnEffect.transform.localPosition += Vector3.up * CollarHeight;
        jet.FlameStart = CollarHeight;

        jet.HeatOff = CollarMaterial("Off", new Color(0.55f, 0.2f, 0.1f), new Color(0.05f, 0.042f, 0.04f), 0f);
        jet.HeatWarn = CollarMaterial("Warn", new Color(3.2f, 1.1f, 0.25f), new Color(0.2f, 0.06f, 0.025f), 0.45f);
        jet.HeatOn = CollarMaterial("On", new Color(4.2f, 2.1f, 0.8f), new Color(0.55f, 0.16f, 0.04f), 0f);

        var collar = new GameObject("Collar");
        collar.transform.SetParent(go.transform, false);
        collar.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = collar.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = jet.HeatOff;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        MeshCollider solid = collar.AddComponent<MeshCollider>();   // convex: the ball rolls over the opening
        solid.sharedMesh = mesh;
        solid.convex = true;
        jet.HeatParts = new Renderer[] { renderer };

        // the kill zone starts at the top of the collar (FireJet does the same when the game starts)
        var box = (BoxCollider)jet.KillZone;
        float length = jet.Height * jet.KillCoverage;
        box.center = new Vector3(0f, CollarHeight + length * 0.5f - box.transform.localPosition.y, 0f);
        SavePrefab(go, path);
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
        Mesh iris = HatchMesh(), sign = AtomMesh("HatchSign", 48, 4);
        Material signMaterial = SignMaterial();
        if (prefab != null)
        {
            if (HasNoHatch()) Change(path, contents => AddHatch(contents.GetComponent<HubRacePortal>(), iris, sign, signMaterial));
            if (IsPlainPortal()) Change(path, contents => LookLikeHole(contents.GetComponent<HubRacePortal>()));
            return prefab;
        }

        var go = new GameObject("HubRacePortal");
        HubRacePortal portal = go.AddComponent<HubRacePortal>();
        portal.Visual = NewShape(PrimitiveType.Quad, "Visual", go.transform, null);
        LookLikeHole(portal);
        AddHatch(portal, iris, sign, signMaterial);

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
        public readonly List<Vector4> Shape = new List<Vector4>();   // only for NeonGrid.shader: how it draws the edges (see ShapeEdgeDistance there)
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
            if (Shape.Count > 0) mesh.SetUVs(3, Shape);
            mesh.SetTriangles(Triangles, 0);
            mesh.bounds = bounds;   // the shader moves the corners
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            SaveOnly(mesh);
            return mesh;
        }
    }

    // A nucleus (80 triangles), 3 orbits (144 each) and 3 electrons (8 each): 536 triangles
    private static Mesh MiniAtomMesh() => AtomMesh("MiniAtom", 24, 3);

    private static Mesh AtomMesh(string name, int steps, int sides)
    {
        const float orbit = 0.45f, tube = 0.013f, nucleus = 0.13f, electron = 0.05f;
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
        return data.Save(name, new Bounds(Vector3.zero, Vector3.one * (name == "MiniAtom" ? 1.6f : 5f)));   // the sign goes up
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

    // The iris and the ring of light: 2 flat squares, the shader gives them their size and draws everything
    private static Mesh HatchMesh()
    {
        var data = new MeshData();
        for (int part = 3; part <= 4; part++)
        {
            int first = data.Points.Count;
            for (int k = 0; k < 4; k++)
                data.Add(new Vector3(k / 2 * 2f - 1f, part == 3 ? 0f : 0.01f, k % 2 * 2f - 1f), Vector3.up, new Vector2(part, 0f), Vector3.zero);
            data.Quad(first, first + 1, first + 2, first + 3);
        }
        return data.Save("Hatch", new Bounds(Vector3.zero, new Vector3(24f, 1f, 24f)));
    }

    // The hole: a flat square (the shader draws the opening, the walls and the glow), the broken blocks of the rim, the embers.
    private static Mesh HoleMesh()
    {
        const float half = 5.6f;   // the glow ends here (see HubRaceHole.shader)
        const int blocks = 26, embers = 44;
        var data = new MeshData();
        var random = new System.Random(7);
        float Next() => (float)random.NextDouble();

        int a = data.Add(new Vector3(-half, 0f, -half), Vector3.up, Vector2.zero, Vector3.zero);
        int b = data.Add(new Vector3(-half, 0f, half), Vector3.up, Vector2.up, Vector3.zero);
        int c = data.Add(new Vector3(half, 0f, -half), Vector3.up, Vector2.right, Vector3.zero);
        int d = data.Add(new Vector3(half, 0f, half), Vector3.up, Vector2.one, Vector3.zero);
        data.Quad(a, b, c, d);

        Vector3[] sides = { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        for (int i = 0; i < blocks; i++)
        {
            var info = new Vector3(1f, (i + 0.7f * Next()) * Mathf.PI * 2f / blocks, Next());
            var size = new Vector3(0.1f + 0.12f * Next(), 0.05f + 0.09f * Next(), 0.12f + 0.14f * Next());   // half sizes
            var even = new Vector3(0.2f, 0.09f, 0.265f);   // the same block when the ring is repaired: all alike, side by side
            Quaternion tilt = Quaternion.Euler(Next() * 24f - 12f, Next() * 40f - 20f, Next() * 30f - 5f);
            foreach (Vector3 side in sides)
            {
                Vector3 u = Mathf.Abs(side.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(side, u);
                int first = data.Points.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k % 2, y = k / 2;
                    Vector3 corner = side + u * (x * 2f - 1f) + v * (y * 2f - 1f);
                    int at = data.Add(tilt * Vector3.Scale(corner, size), tilt * side, new Vector2(x, y), info);
                    while (data.Shape.Count < at) data.Shape.Add(Vector4.zero);
                    Vector3 straight = Vector3.Scale(corner, even);
                    data.Shape.Add(new Vector4(straight.x, straight.y, straight.z, (i + 0.5f) / blocks));
                }
                data.Quad(first, first + 1, first + 2, first + 3);
            }
        }

        for (int i = 0; i < embers; i++)
        {
            var info = new Vector3(2f, (i + Next()) * Mathf.PI * 2f / embers, Next());
            int first = data.Points.Count;
            for (int k = 0; k < 4; k++) data.Add(Vector3.zero, Vector3.up, new Vector2(k % 2 * 2f - 1f, k / 2 * 2f - 1f), info);
            data.Quad(first, first + 1, first + 2, first + 3);
        }
        while (data.Shape.Count < data.Points.Count) data.Shape.Add(Vector4.zero);
        return data.Save("Hole", new Bounds(Vector3.up, new Vector3(half * 2f, 3f, half * 2f)));
    }

    // The collar of a race fire jet: a ring with 12 sides, 1.4 wide. Light on its rims and on 4 of its plates.
    private static Mesh CollarMesh()
    {
        const int sides = 12;
        const float foot = 0.7f, top = 0.64f, mouth = 0.43f, throat = 0.36f, deep = 0.06f;
        var data = new MeshData();

        void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, bool plate, Vector4 mark)
        {
            int first = data.Points.Count;
            Vector3[] corners = { p0, p1, p2, p3 };
            for (int k = 0; k < 4; k++)
            {
                data.Add(corners[k], normal, new Vector2(k % 2, k / 2), Vector3.zero);
                data.Shape.Add(mark.w < 7.5f ? mark : new Vector4(plate ? k % 2 : 0.5f, k / 2, 0f, 8f));
            }
            // the side that is seen is the one of the normal
            bool turned = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f;
            data.Triangles.AddRange(turned ? new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 }
                                           : new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
        }

        var lines = new Vector4(0f, 0f, 0f, 8f);
        var plain = new Vector4(1f, 1f, 1f, 7f);   // no line
        for (int i = 0; i < sides; i++)
        {
            Vector3 On(int k, float radius, float y)
            {
                float angle = k * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            }
            Vector3 outward = On(i, 1f, 0f) + On(i + 1, 1f, 0f);
            outward.Normalize();
            Face(On(i, foot, 0f), On(i + 1, foot, 0f), On(i, top, CollarHeight), On(i + 1, top, CollarHeight), outward, i % 3 == 0, lines);
            Face(On(i, top, CollarHeight), On(i + 1, top, CollarHeight), On(i, mouth, CollarHeight), On(i + 1, mouth, CollarHeight), Vector3.up, false, lines);
            Face(On(i, mouth, CollarHeight), On(i + 1, mouth, CollarHeight), On(i, throat, deep), On(i + 1, throat, deep), -outward, false, lines);
            Face(On(i, throat, deep), On(i + 1, throat, deep), Vector3.up * deep, Vector3.up * deep, Vector3.up, false, plain);
        }
        return data.Save("JetCollar", new Bounds(Vector3.up * CollarHeight * 0.5f, new Vector3(foot * 2f, CollarHeight, foot * 2f)));
    }

    // The sheet of light of the arrival: all the floor of the race seen from above, just over it. Not the lava.
    // Cells of 1 unit, and flat cells side by side become one rectangle.
    private static Mesh WaveMesh(HubRaceData race)
    {
        const float lift = 0.05f, inset = 0.03f;
        Vector3 min = race.Bounds.min;
        int wide = Mathf.RoundToInt(race.Bounds.size.x), deep = Mathf.RoundToInt(race.Bounds.size.z);
        var flat = new float[wide, deep];   // NaN = nothing to draw (or already drawn)
        var data = new MeshData();

        void Sheet(float x0, float z0, float x1, float z1, float y00, float y10, float y01, float y11)
        {
            int Corner(float x, float z, float y) => data.Add(new Vector3(x, y + lift, z), Vector3.forward,
                new Vector2(x - race.StartPoint.x, z - race.StartPoint.z), new Vector3(4f, 0f, 0f));
            int a = Corner(x0, z0, y00), b = Corner(x0, z1, y01), c = Corner(x1, z0, y10), d = Corner(x1, z1, y11);
            data.Quad(a, b, c, d);
        }

        for (int x = 0; x < wide; x++)
            for (int z = 0; z < deep; z++)
            {
                flat[x, z] = float.NaN;
                float x0 = min.x + x, z0 = min.z + z, near = inset, far = 1f - inset;
                if (!Top(x0 + near, z0 + near, out float a) || !Top(x0 + far, z0 + near, out float b)
                    || !Top(x0 + near, z0 + far, out float c) || !Top(x0 + far, z0 + far, out float d)) continue;

                float low = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)), high = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
                if (high - low < 0.02f) flat[x, z] = high;
                else if (high - low < 0.7f) Sheet(x0, z0, x0 + 1f, z0 + 1f, a, b, c, d);   // a slope
            }

        for (int x = 0; x < wide; x++)
            for (int z = 0; z < deep; z++)
            {
                float y = flat[x, z];
                if (float.IsNaN(y)) continue;
                bool Same(int i, int k) => i < wide && k < deep && Mathf.Abs(flat[i, k] - y) < 0.02f;   // false for NaN

                int endZ = z + 1, endX = x + 1;
                while (Same(x, endZ)) endZ++;
                while (true)
                {
                    bool all = true;
                    for (int k = z; k < endZ && all; k++) all = Same(endX, k);
                    if (!all) break;
                    endX++;
                }
                for (int i = x; i < endX; i++)
                    for (int k = z; k < endZ; k++) flat[i, k] = float.NaN;
                Sheet(min.x + x, min.z + z, min.x + endX, min.z + endZ, y, y, y, y);
            }
        return data.Save("Wave_" + race.Id, race.Bounds);

        bool Top(float x, float z, out float y)
        {
            int layers = ~((1 << WallLayer) | (1 << 3));
            y = 0f;
            if (!Physics.Raycast(new Vector3(x, CeilingY - 1f, z), Vector3.down, out RaycastHit hit, CeilingY + 20f, layers, QueryTriggerInteraction.Ignore)) return false;
            return Floor(hit.point, out y);
        }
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
