#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildLevel_W2_L03
{
    private const string TemplatePath = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
    private const string OutputFolder = "Assets/Scenes/Levels/World2_Earth";
    private const string OutputScenePath = OutputFolder + "/W2_L03.unity";
    private const string EarthMatPath = "Assets/ART/Materials/Level/M_Level_Earth.mat";

    [MenuItem("Elemento/Levels/Build W2_L03")]
    public static void Build()
    {
        if (!File.Exists(TemplatePath))
        {
            Debug.LogError($"[BuildLevel_W2_L03] Template not found at {TemplatePath}");
            return;
        }

        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            Directory.CreateDirectory(OutputFolder);
            AssetDatabase.Refresh();
        }

        AssetDatabase.CopyAsset(TemplatePath, OutputScenePath);
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.OpenScene(OutputScenePath, OpenSceneMode.Single);

        // 1. Standard 7 Root Containers
        GameObject levelCore = GameObject.Find("LevelCore");
        Transform env = EnsureRoot("Environment");
        Transform interactables = EnsureRoot("Interactables");
        Transform hazards = EnsureRoot("Hazards");
        Transform collectibles = EnsureRoot("Collectibles");
        Transform checkpoints = EnsureRoot("Checkpoints");
        Transform flow = EnsureRoot("Flow");

        GameObject frame = GameObject.Find("LevelFrame_40x14");
        if (frame != null)
        {
            frame.transform.SetParent(env, true);
            frame.SetActive(false);
        }

        Material earthMat = AssetDatabase.LoadAssetAtPath<Material>(EarthMatPath);

        // Prefab lookups
        GameObject groundPrefab = FindPrefab("Ground_20x1");
        GameObject ceilingPrefab = FindPrefab("Ceiling_20x1");
        GameObject ledgePrefab = FindPrefab("Ledge_8x1");
        GameObject wallPrefab = FindPrefab("Wall_1x12");
        GameObject killPitPrefab = FindPrefab("KillPit");
        GameObject spikeRowPrefab = FindPrefab("SpikeRow_6");
        GameObject sawSlowPrefab = FindPrefab("Saw_Slow");
        GameObject sawFastPrefab = FindPrefab("Saw_Fast");
        GameObject fireJetPrefab = FindPrefab("FireJet");
        GameObject stompPrefab = FindPrefab("StompBlock");
        GameObject dashOnlyPrefab = FindPrefab("DashWall_DashOnly");
        GameObject poundOnlyPrefab = FindPrefab("DashWall_PoundOnly");
        GameObject gateEarthPrefab = FindPrefab("ElementGate_Earth");
        GameObject checkpointPrefab = FindPrefab("CheckPoint");
        GameObject atomPrefab = FindPrefab("Atom");
        GameObject camClimbPrefab = FindPrefab("CameraZone_Climb");

        // --- PART 1: FIRE DASH GAUNTLET (X = 0..136) ---
        PlaceNeonBlock(groundPrefab, "A1_StartFloor", env, new Vector3(0, 0, 0), new Vector3Int(16, 2, 2), earthMat);
        PlaceNeonBlock(wallPrefab, "LeftBoundaryWall", env, new Vector3(-2, 12, 0), new Vector3Int(2, 14, 2), earthMat);
        PlaceSimple(sawSlowPrefab, "A1_SawSlow", hazards, new Vector3(10, 0.5f, 0));

        // StartPortal & Player Spawn
        GameObject startPortal = GameObject.Find("StartPortal");
        if (startPortal != null)
        {
            startPortal.transform.SetParent(flow, true);
            startPortal.transform.position = new Vector3(2, 0, 0);
            Transform spawnPt = startPortal.transform.Find("SpawnPoint");
            if (spawnPt != null && levelCore != null)
            {
                Transform player = levelCore.transform.Find("Player");
                if (player != null) player.position = spawnPt.position;
                SetObjectField(levelCore, "RespawnManager", "spawnPoint", spawnPt);
                SetObjectField(levelCore, "RespawnManager", "SpawnPoint", spawnPt);
            }
        }

        // A2 Dash Island 1
        PlaceKillPit(killPitPrefab, "A2_KillPit", hazards, new Vector3(21, -4, 0), new Vector3(12, 2, 4));
        PlaceNeonBlock(groundPrefab, "A2_DashIsland1", env, new Vector3(26, 0, 0), new Vector3Int(16, 2, 2), earthMat);
        PlaceSimple(spikeRowPrefab, "A2_SpikeRow", hazards, new Vector3(31, 0, 0));

        // A3 Twin-Wall Tunnel
        PlaceKillPit(killPitPrefab, "A3_KillPit", hazards, new Vector3(47, -4, 0), new Vector3(12, 2, 4));
        PlaceNeonBlock(groundPrefab, "A3_TunnelFloor", env, new Vector3(52, 0, 0), new Vector3Int(24, 2, 2), earthMat);
        PlaceNeonBlock(ceilingPrefab, "A3_TunnelCeiling", env, new Vector3(54, 3.4f, 0), new Vector3Int(20, 1, 2), earthMat);
        PlaceDashWall(dashOnlyPrefab, "A3_DashWall_1", interactables, new Vector3(59, 1.2f, 0), new Vector3(1, 2.4f, 2), true, false, false);
        PlaceDashWall(dashOnlyPrefab, "A3_DashWall_2", interactables, new Vector3(64, 1.2f, 0), new Vector3(1, 2.4f, 2), true, false, false);
        PlaceSimple(spikeRowPrefab, "A3_ExitSpikeRow", hazards, new Vector3(68, 0, 0));

        // A4 FireJet Gauntlet + Shortcut Ledge
        PlaceKillPit(killPitPrefab, "A4_KillPit", hazards, new Vector3(79, -5, 0), new Vector3(8, 2, 4));
        PlaceNeonBlock(groundPrefab, "A4_FireJetBridge", env, new Vector3(82, -1, 0), new Vector3Int(28, 2, 2), earthMat);
        PlaceFireJet(fireJetPrefab, "A4_FireJet_1", hazards, new Vector3(87, -1, 0), 1.1f, 1.3f, 0.35f, 0f);
        PlaceFireJet(fireJetPrefab, "A4_FireJet_2", hazards, new Vector3(95, -1, 0), 1.1f, 1.3f, 0.35f, 0.75f);
        PlaceFireJet(fireJetPrefab, "A4_FireJet_3", hazards, new Vector3(103, -1, 0), 1.1f, 1.3f, 0.35f, 1.5f);
        PlaceNeonBlock(ledgePrefab, "A4_SecretShortcutLedge", env, new Vector3(84, 2.0f, 0), new Vector3Int(42, 1, 2), earthMat);

        // A5 Safe Room, Checkpoint & Earth Gate
        PlaceKillPit(killPitPrefab, "A5_KillPit", hazards, new Vector3(114, -5, 0), new Vector3(10, 2, 4));
        PlaceNeonBlock(groundPrefab, "A5_SafeRoomFloor", env, new Vector3(118, 0, 0), new Vector3Int(24, 2, 2), earthMat);
        PlaceSimple(checkpointPrefab, "A5_CheckPoint", checkpoints, new Vector3(128, 0, 0));
        PlaceSimple(gateEarthPrefab, "A5_ElementGate_Earth", interactables, new Vector3(136, 1.6f, 0));
        PlaceNeonBlock(ceilingPrefab, "A5_GateCeiling", env, new Vector3(132, 3.4f, 0), new Vector3Int(10, 1, 2), earthMat);

        // --- PART 2: GROUND POUND & CRUSH GAUNTLET (X = 142..286) ---
        GameObject prompt = GameObject.Find("ControlPrompt");
        if (prompt != null)
        {
            prompt.transform.SetParent(flow, true);
            prompt.transform.position = new Vector3(139, 1.5f, 0);
        }

        // B1 Plug 1
        PlaceNeonBlock(groundPrefab, "B1_Plug1Deck", env, new Vector3(142, 0, 0), new Vector3Int(10, 2, 2), earthMat);
        PlaceDashWall(poundOnlyPrefab, "B1_FloorPlug1", interactables, new Vector3(154, -0.5f, 0), new Vector3(4, 1, 2), false, true, false);
        PlaceNeonBlock(wallPrefab, "B1_UpperBlocker", env, new Vector3(156, 6, 0), new Vector3Int(2, 7, 2), earthMat);

        // B2 Stomp Corridor
        PlaceNeonBlock(groundPrefab, "B2_StompCorridorFloor", env, new Vector3(150, -5, 0), new Vector3Int(36, 2, 2), earthMat);
        PlaceNeonBlock(ceilingPrefab, "B2_StompCorridorCeiling", env, new Vector3(158, 0, 0), new Vector3Int(28, 1, 2), earthMat);
        PlaceSimple(spikeRowPrefab, "B2_LandingSpikeRow", hazards, new Vector3(159, -5, 0));
        PlaceStompBlock(stompPrefab, "B2_StompBlock_1", hazards, new Vector3(169, -1, 0), 3.0f, 34f, 0f);
        PlaceStompBlock(stompPrefab, "B2_StompBlock_2", hazards, new Vector3(178, -1, 0), 3.0f, 34f, 0.7f);

        // B3 Ascent & Atom Crush Hall
        PlaceKillPit(killPitPrefab, "B3_KillPit", hazards, new Vector3(198, -9, 0), new Vector3(24, 2, 4));
        PlaceNeonBlock(groundPrefab, "B3_AscentStep", env, new Vector3(191, -3, 0), new Vector3Int(10, 2, 2), earthMat);
        PlaceNeonBlock(groundPrefab, "B3_AtomCrushHall", env, new Vector3(206, -1, 0), new Vector3Int(26, 2, 2), earthMat);
        PlaceNeonBlock(ceilingPrefab, "B3_CrushCeiling", env, new Vector3(208, 5, 0), new Vector3Int(24, 1, 2), earthMat);
        PlaceStompBlock(stompPrefab, "B3_StompBlock_3", hazards, new Vector3(216, 4, 0), 4.0f, 35f, 0f);
        PlaceSimple(spikeRowPrefab, "B3_SpikeRow", hazards, new Vector3(221, -1, 0));

        // Off-Route Atom Shelf
        PlaceNeonBlock(ledgePrefab, "B3_AtomShelf", env, new Vector3(211, 2.0f, 0), new Vector3Int(12, 1, 2), earthMat);
        GameObject atom = PlaceSimple(atomPrefab, "B3_Atom", collectibles, new Vector3(214, 3.0f, 0));
        if (atom != null) SetIntField(atom, "Atom", "noteNumber", 3);

        // B4 Plug 2 & Saw Gauntlet
        PlaceDashWall(poundOnlyPrefab, "B4_FloorPlug2", interactables, new Vector3(234, -1.5f, 0), new Vector3(4, 1, 2), false, true, false);
        PlaceNeonBlock(wallPrefab, "B4_UpperBlocker2", env, new Vector3(236, 5, 0), new Vector3Int(2, 7, 2), earthMat);
        PlaceNeonBlock(groundPrefab, "B4_SawCorridor", env, new Vector3(230, -6, 0), new Vector3Int(22, 2, 2), earthMat);
        GameObject sawFast = PlaceSimple(sawFastPrefab, "B4_SawFast", hazards, new Vector3(238, -5.5f, 0));
        if (sawFast != null) SetVector3Field(sawFast, "RotatingSaw", "travel", new Vector3(10, 0, 0));

        // B5 Ground Pound Shaft (5x) & Exit Runway
        PlaceNeonBlock(wallPrefab, "B5_ShaftLeftWall", env, new Vector3(250, -2, 0), new Vector3Int(2, 9, 2), earthMat);
        PlaceNeonBlock(wallPrefab, "B5_ShaftRightWall", env, new Vector3(256, -2, 0), new Vector3Int(2, 13, 2), earthMat);
        for (int i = 0; i < 5; i++)
        {
            float y = -6.5f - i;
            PlaceDashWall(poundOnlyPrefab, $"B5_ShaftBlock_{i + 1}", interactables, new Vector3(254, y, 0), new Vector3(4, 1, 2), false, true, true);
        }

        GameObject camClimb = PlaceSimple(camClimbPrefab, "B5_CameraZoneClimb", flow, new Vector3(253, -7, 0));
        if (camClimb != null && camClimb.TryGetComponent<BoxCollider>(out var bc))
            bc.size = new Vector3(14, 14, 4);

        PlaceNeonBlock(groundPrefab, "B5_ExitRunway", env, new Vector3(252, -14, 0), new Vector3Int(34, 2, 2), earthMat);
        PlaceNeonBlock(wallPrefab, "RightBoundaryWall", env, new Vector3(286, 0, 0), new Vector3Int(2, 16, 2), earthMat);

        GameObject endPortal = GameObject.Find("End_Portal");
        if (endPortal != null)
        {
            endPortal.transform.SetParent(flow, true);
            endPortal.transform.position = new Vector3(278, -14, 0);
        }

        // LevelCore Managers
        if (levelCore != null)
        {
            SetBoolField(levelCore, "LevelManager", "enableStars", true);
            SetBoolField(levelCore, "LevelManager", "startOnFirstInput", true);
            SetFloatField(levelCore, "LevelManager", "threeStarTime", 32f);
            SetFloatField(levelCore, "LevelManager", "twoStarTime", 48f);
            SetFloatField(levelCore, "LevelManager", "oneStarTime", 96f);
            SetStringField(levelCore, "LevelManager", "nextSceneName", "");

            SetFloatField(levelCore, "RespawnManager", "killY", -18f);
            SetFloatField(levelCore, "RespawnManager", "killTopY", 10f);

            Transform dbg = levelCore.transform.Find("DebugOverlay");
            if (dbg != null) SetBoolField(dbg.gameObject, "DebugOverlay", "startVisible", false);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, OutputScenePath);
        EditorApplication.ExecuteMenuItem("Elemento/Validate Current Level");
        Debug.Log("[BuildLevel_W2_L03] W2_L03 built, saved, and validated!");
    }

    private static Transform EnsureRoot(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) go = new GameObject(name);
        go.transform.position = Vector3.zero;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject FindPrefab(string exactOrPartialName)
    {
        string[] guids = AssetDatabase.FindAssets($"{exactOrPartialName} t:Prefab", new[] { "Assets/Prefabs" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("/Platforms/DashWall")) continue;
            if (Path.GetFileNameWithoutExtension(path) == exactOrPartialName)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }

    private static GameObject PlaceSimple(GameObject prefab, string name, Transform parent, Vector3 pos)
    {
        if (prefab == null) { Debug.LogWarning($"[BuildLevel_W2_L03] Missing prefab for {name}"); return null; }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = name;
        inst.transform.SetParent(parent, false);
        inst.transform.position = pos;
        inst.transform.localScale = Vector3.one;
        return inst;
    }

    private static void PlaceNeonBlock(GameObject prefab, string name, Transform parent, Vector3 pos, Vector3Int size, Material mat)
    {
        GameObject inst = PlaceSimple(prefab, name, parent, pos);
        if (inst == null) return;
        Component nb = inst.GetComponent("NeonBlock");
        if (nb != null)
        {
            SerializedObject so = new SerializedObject(nb);
            SerializedProperty sizeProp = so.FindProperty("Size") ?? so.FindProperty("size");
            if (sizeProp != null)
            {
                if (sizeProp.propertyType == SerializedPropertyType.Vector3Int) sizeProp.vector3IntValue = size;
                else if (sizeProp.propertyType == SerializedPropertyType.Vector3) sizeProp.vector3Value = size;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        if (mat != null)
        {
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                mr.sharedMaterial = mat;
        }
    }

    private static void PlaceKillPit(GameObject prefab, string name, Transform parent, Vector3 pos, Vector3 boxSize)
    {
        GameObject inst = PlaceSimple(prefab, name, parent, pos);
        if (inst != null && inst.TryGetComponent<BoxCollider>(out var bc))
            bc.size = boxSize;
    }

    private static void PlaceDashWall(GameObject prefab, string name, Transform parent, Vector3 pos, Vector3 size, bool dash, bool pound, bool chain)
    {
        GameObject inst = PlaceSimple(prefab, name, parent, pos);
        if (inst == null) return;
        Component dw = inst.GetComponent("DashWall") ?? inst.GetComponent("DestructibleObject");
        if (dw != null)
        {
            SerializedObject so = new SerializedObject(dw);
            SetProp(so, "breakableByDash", dash);
            SetProp(so, "breakableByGroundPound", pound);
            SetProp(so, "chainReaction", chain);
            SetProp(so, "chainDelay", 0.05f);
            SetProp(so, "hitsToBreak", 1);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (inst.TryGetComponent<BoxCollider>(out var bc)) bc.size = size;
    }

    private static void PlaceFireJet(GameObject prefab, string name, Transform parent, Vector3 pos, float on, float off, float warn, float offset)
    {
        GameObject inst = PlaceSimple(prefab, name, parent, pos);
        if (inst == null) return;
        Component fj = inst.GetComponent("FireJet");
        if (fj != null)
        {
            SerializedObject so = new SerializedObject(fj);
            SetProp(so, "onTime", on);
            SetProp(so, "offTime", off);
            SetProp(so, "warnTime", warn);
            SetProp(so, "timeOffset", offset);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void PlaceStompBlock(GameObject prefab, string name, Transform parent, Vector3 pos, float drop, float speed, float delay)
    {
        GameObject inst = PlaceSimple(prefab, name, parent, pos);
        if (inst == null) return;
        Component sb = inst.GetComponent("StompBlock");
        if (sb != null)
        {
            SerializedObject so = new SerializedObject(sb);
            SetProp(so, "dropDistance", drop);
            SetProp(so, "drop", drop);
            SetProp(so, "slamSpeed", speed);
            SetProp(so, "startDelay", delay);
            SetProp(so, "delay", delay);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void SetProp(SerializedObject so, string name, bool val)
    {
        var p = so.FindProperty(name) ?? so.FindProperty(char.ToUpper(name[0]) + name.Substring(1));
        if (p != null) p.boolValue = val;
    }

    private static void SetProp(SerializedObject so, string name, float val)
    {
        var p = so.FindProperty(name) ?? so.FindProperty(char.ToUpper(name[0]) + name.Substring(1));
        if (p != null) p.floatValue = val;
    }

    private static void SetProp(SerializedObject so, string name, int val)
    {
        var p = so.FindProperty(name) ?? so.FindProperty(char.ToUpper(name[0]) + name.Substring(1));
        if (p != null) p.intValue = val;
    }

    private static void SetBoolField(GameObject go, string comp, string field, bool val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c); SetProp(so, field, val); so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloatField(GameObject go, string comp, string field, float val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c); SetProp(so, field, val); so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetIntField(GameObject go, string comp, string field, int val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c); SetProp(so, field, val); so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetStringField(GameObject go, string comp, string field, string val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c);
        var p = so.FindProperty(field) ?? so.FindProperty(char.ToUpper(field[0]) + field.Substring(1));
        if (p != null) { p.stringValue = val; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    private static void SetVector3Field(GameObject go, string comp, string field, Vector3 val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c);
        var p = so.FindProperty(field) ?? so.FindProperty(char.ToUpper(field[0]) + field.Substring(1));
        if (p != null) { p.vector3Value = val; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    private static void SetObjectField(GameObject go, string comp, string field, Object val)
    {
        var c = go.GetComponent(comp); if (c == null) return;
        var so = new SerializedObject(c);
        var p = so.FindProperty(field) ?? so.FindProperty(char.ToUpper(field[0]) + field.Substring(1));
        if (p != null) { p.objectReferenceValue = val; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
#endif