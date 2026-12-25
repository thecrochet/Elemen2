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
// Builds HUB_RACES/Race_<World> from every HubRaceData of Assets/Data/Hub: blocks, walls, mini atoms, real atom, extras.
// HUB_RACES stays at the scene root and active, each Race_... is inactive (HubRace switches it on).
//
// It lists what it creates or replaces and asks first. Only Race_... objects are replaced: never edit inside them by hand.
// The vortex (in the folder World_<World>), the HUD, the materials and the prefabs are made once, then never touched again.
public static class HubRaceBuilder
{
    private const string DataFolder = "Assets/Data/Hub";
    private const string PrefabFolder = "Assets/Prefabs/Hub/Race";
    private const string MaterialFolder = "Assets/ART/Materials/Hub";
    private const string AtomPrefab = "Assets/Prefabs/LEVEL/Flow/Atom.prefab";
    private const string LayoutData = "Assets/Data/Hub/HubLayout.asset";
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

        foreach (HubRaceData race in races)
        {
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

        foreach (HubRaceData race in races)
        {
            bool exists = root != null && root.transform.Find(race.name) != null;
            text += (exists ? "REPLACE: " : "CREATE: ") + RootName + "/" + race.name + " (" + race.Blocks.Length + " blocks, "
                    + (race.Walls.Length + 4) + " walls, 1 ceiling, " + race.Atoms.Length + " mini atoms, 1 atom, " + race.Extras.Length + " extras)\n";
            if (FindPortal(race) == null) text += "CREATE: " + FolderName(race) + "/HubRacePortal\n";
        }

        var assets = new List<string>();
        foreach (string prefab in new[] { "HubRaceMiniAtom", "HubRacePortal", "HubRaceHud" })
            assets.Add(PrefabPath(prefab));
        assets.Add(MaterialPath("MiniAtom"));
        assets.Add(MaterialPath("AtomGhost"));
        foreach (HubRaceData race in races)
            foreach (string kind in new[] { "Block", "Wall", "Portal" })
                assets.Add(MaterialPath(kind + "_" + race.World.name));
        assets.RemoveAll(path => AssetDatabase.LoadMainAssetAtPath(path) != null);
        if (assets.Count > 0) text += "\nNEW ASSETS:\n" + string.Join("\n", assets);
        return text;
    }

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

        var tracks = new List<HubRace.Track>();
        foreach (HubRaceData race in races)
        {
            Transform old = root.transform.Find(race.name);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            tracks.Add(BuildTrack(race, root.transform));
            if (FindPortal(race) == null) BuildPortal(race);
        }

        runner.Tracks = tracks.ToArray();
        EditorUtility.SetDirty(runner);
        AssetDatabase.SaveAssets();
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

        Transform extras = NewObject("Extras", root.transform).transform;
        foreach (HubRaceData.Extra extra in race.Extras)
        {
            if (extra.Prefab == null) continue;
            GameObject go = Place(extra.Prefab, extras, extra.Prefab.name);
            go.transform.SetPositionAndRotation(extra.Position, Quaternion.Euler(extra.Rotation));
            if (extra.Size == Vector3.zero) continue;

            if (go.TryGetComponent(out NeonBlock neon))
            {
                neon.Size = Vector3Int.RoundToInt(extra.Size);
                neon.Apply();
            }
            else go.transform.localScale = extra.Size;
        }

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

        Color color = race.Color;
        color.a = 0.55f;
        portal.Visual.GetComponent<MeshRenderer>().sharedMaterial = FlatMaterial("Portal_" + race.World.name, color);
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
    // the recipe of the hub blocks in the world color, always lit (_ZoneLight 1): a race block belongs to no zone
    private static Material BlockMaterial(HubRaceData race)
    {
        string path = MaterialPath("Block_" + race.World.name);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = NeonMaterial(race.Color);
        HubLayoutBuilder.MakeSolid(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material WallMaterial(HubRaceData race)
    {
        string path = MaterialPath("Wall_" + race.World.name);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = NeonMaterial(race.Color * 0.5f);
        material.SetFloat("_FillAlpha", 0.06f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(material, path);
        return material;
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
        if (prefab != null) return prefab;

        GameObject go = NewShape(PrimitiveType.Sphere, "HubRaceMiniAtom", null, FlatMaterial("MiniAtom", new Color(1.6f, 1.6f, 1.6f, 1f)));
        go.transform.localScale = Vector3.one * 0.5f;
        return SavePrefab(go, path);
    }

    private static GameObject PortalPrefab()
    {
        string path = PrefabPath("HubRacePortal");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null) return prefab;

        var go = new GameObject("HubRacePortal");
        HubRacePortal portal = go.AddComponent<HubRacePortal>();
        portal.Visual = NewShape(PrimitiveType.Cylinder, "Visual", go.transform, null);
        portal.Visual.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        portal.Visual.transform.localScale = new Vector3(3f, 0.02f, 3f);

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
        if (prefab != null) return prefab;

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

        RectTransform card = NewRect("Card", go.transform);
        hud.CardPanel = card.gameObject;
        Image back = card.gameObject.AddComponent<Image>();
        back.color = new Color(0.008f, 0.01f, 0.018f, 0.94f);
        back.raycastTarget = false;

        var middle = new Vector2(0.5f, 0.5f);
        hud.TitleText = NewText("Title", card, middle, new Vector2(0f, 260f), new Vector2(1600f, 120f), 88f, true);
        RectTransform line = NewRect("Line", card);
        line.anchorMin = line.anchorMax = middle;
        line.anchoredPosition = new Vector2(0f, 190f);
        line.sizeDelta = new Vector2(900f, 3f);
        Image accent = line.gameObject.AddComponent<Image>();
        accent.raycastTarget = false;
        hud.Accent = accent;
        hud.HeaderText = NewText("Header", card, middle, new Vector2(0f, 140f), new Vector2(1600f, 60f), 44f, true);
        hud.BodyText = NewText("Body", card, middle, new Vector2(0f, 10f), new Vector2(1600f, 190f), 38f, false);

        hud.OptionTexts = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
            hud.OptionTexts[i] = NewText("Option_" + (i + 1), card, middle, new Vector2(0f, -170f - 70f * i), new Vector2(800f, 60f), 48f, true);

        card.gameObject.SetActive(false);
        run.gameObject.SetActive(false);
        return SavePrefab(go, path);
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
                                "Blocks, walls and extras: run Elemento > Hub > Build Races after a change.", MessageType.Info);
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
