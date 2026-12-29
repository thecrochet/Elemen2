#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY.
//   GameObject > Elemento > Interactables > Switch and Blocks
//     Creates the materials and the 2 prefabs (only what is missing), then places one switch, one bridge block and one
//     door block in the scene, linked by a free Group letter. ASKS FIRST. It never changes something that exists.
//   OLD SWITCHES: the first version was a round picture with no cube. When Unity loads the scripts and finds one, a window
//     offers to turn it into a cube (prefab and open scene). It asks once per session, and changes nothing if you say no.
//     The same button is in the Inspector of an old switch.
//   A warning box in the Inspector of a switch or a block whose Group has no partner.
public static class SwitchBlocksBuilder
{
    private const string SwitchName = "PowerSwitch";
    private const string BlockName = "SwitchBlock";
    private const string PowerShader = "Elemento/Level/SwitchPower";
    private const string GridShader = "Elemento/NeonGrid";

    [MenuItem("GameObject/Elemento/Interactables/Switch and Blocks", false, 34)]
    private static void Create(MenuCommand command)
    {
        // GameObject menus run once per selected object: only build one
        if (command.context != null && Selection.objects.Length > 1 && command.context != Selection.objects[0]) return;

        // an old round switch must become a cube before a new one is placed
        if (OldPrefabs().Count > 0 && !OfferUpdate()) return;

        string prefabFolder = FolderOf("ElementGate_Base t:Prefab", "ElementGate_Base", "Assets/Prefabs/Level/Interactables");
        string materialFolder = FolderOf("M_Level_Master t:Material", "M_Level_Master", "Assets/ART/Materials/Level");
        string switchPath = prefabFolder + "/" + SwitchName + ".prefab";
        string blockPath = prefabFolder + "/" + BlockName + ".prefab";

        GameObject switchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(switchPath);
        GameObject blockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(blockPath);
        string group = FreeGroup();

        string assets = "";
        foreach (string material in new[] { "M_Switch_Icon", "M_Switch_Face", "M_Switch_Line", "M_Level_Switch" })
            if (AssetDatabase.LoadAssetAtPath<Material>(materialFolder + "/" + material + ".mat") == null)
                assets += "- " + materialFolder + "/" + material + ".mat\n";

        if (switchPrefab == null) assets += "- " + switchPath + "\n";
        if (blockPrefab == null) assets += "- " + blockPath + "\n";

        bool ok = EditorUtility.DisplayDialog("Switch and Blocks",
            "IN THE PROJECT, this will create:\n" + (assets.Length > 0 ? assets : "- nothing, everything exists already\n") +
            "\nIN THE SCENE, linked by Group " + group + ":\n" +
            "- PowerSwitch_" + group + ": a 1 x 1 cube, on the floor below the middle of the Scene view\n" +
            "- SwitchBlock_" + group + "_Bridge: 3 x 1, appears\n" +
            "- SwitchBlock_" + group + "_Door: 1 x 3, disappears\n\n" +
            "Nothing existing is changed. Continue?",
            "Create", "Cancel");

        if (!ok) return;

        if (Shader.Find(PowerShader) == null || Shader.Find(GridShader) == null)
        {
            EditorUtility.DisplayDialog("Switch and Blocks",
                "A shader is missing, so nothing was created. Check that SwitchPower.shader is in the project, with no error in the Console.", "OK");
            return;
        }

        if (switchPrefab == null) switchPrefab = MakeSwitch(switchPath, materialFolder);
        if (blockPrefab == null) blockPrefab = MakeBlock(blockPath, materialFolder);
        AssetDatabase.SaveAssets();

        // ONE undo removes the three objects
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Transform parent = command.context is GameObject go ? go.transform : null;
        Vector3 origin = Origin(parent);

        GameObject powerSwitch = Place(switchPrefab, "PowerSwitch_" + group, parent, origin);
        Set(powerSwitch.GetComponent<PowerSwitch>(), "Group", group);

        PutOnFloor(powerSwitch.transform);
        origin = powerSwitch.transform.position;   // the top left corner of the switch

        GameObject bridge = Place(blockPrefab, "SwitchBlock_" + group + "_Bridge", parent, origin + new Vector3(4f, 2f, 0f));
        SwitchBlock bridgeBlock = bridge.GetComponent<SwitchBlock>();
        Set(bridgeBlock, "Group", group);

        GameObject door = Place(blockPrefab, "SwitchBlock_" + group + "_Door", parent, origin + new Vector3(10f, 2f, 0f));
        SwitchBlock doorBlock = door.GetComponent<SwitchBlock>();
        Set(doorBlock, "Group", group);
        doorBlock.WhenHit = SwitchBlock.Reaction.Disappear;
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorBlock);

        NeonBlock doorSize = door.GetComponent<NeonBlock>();
        doorSize.Size = new Vector3Int(1, 3, 2);
        doorSize.Apply();
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorSize);

        Undo.SetCurrentGroupName("Create Switch and Blocks");
        Undo.CollapseUndoOperations(undo);
        Selection.activeGameObject = powerSwitch;
        Debug.Log("Switch and Blocks: placed with Group " + group + ".\nPrefabs: " + switchPath + " and " + blockPath, powerSwitch);
    }

    // ------------------------------------------------------------------
    // THE PREFABS
    // ------------------------------------------------------------------
    private static GameObject MakeSwitch(string path, string materialFolder)
    {
        GameObject root = new GameObject(SwitchName);
        AddCube(root, new Vector3Int(1, 1, 1), materialFolder);

        PowerSwitch script = root.AddComponent<PowerSwitch>();
        script.Face = MakeQuad("Face", root.transform, PowerMaterial(materialFolder, "M_Switch_Icon", 0));

        GameObject line = new GameObject("LineTemplate");
        line.transform.SetParent(root.transform, false);
        LineRenderer template = line.AddComponent<LineRenderer>();
        template.sharedMaterial = PowerMaterial(materialFolder, "M_Switch_Line", 2);
        template.textureMode = LineTextureMode.Stretch;
        template.widthMultiplier = 1f;
        template.numCornerVertices = 3;
        template.useWorldSpace = true;
        template.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        template.receiveShadows = false;
        template.positionCount = 0;
        template.enabled = false;
        script.LineTemplate = template;

        return Save(root, path);
    }

    // ------------------------------------------------------------------
    // OLD SWITCHES (a round picture, no cube)
    // ------------------------------------------------------------------
    [InitializeOnLoadMethod]
    private static void LookForOldSwitches()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool("Elemento.SwitchAsked", false)) return;
            if (OldPrefabs().Count == 0 && OldInScene().Count == 0) return;

            SessionState.SetBool("Elemento.SwitchAsked", true);
            OfferUpdate();
        };
    }

    // Every PowerSwitch prefab with no cube, wherever it is in the project
    private static List<string> OldPrefabs()
    {
        List<string> found = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("PowerSwitch t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null && prefab.GetComponent<PowerSwitch>() != null && prefab.GetComponent<NeonBlock>() == null)
                found.Add(path);
        }

        return found;
    }

    private static List<PowerSwitch> OldInScene()
    {
        List<PowerSwitch> found = new List<PowerSwitch>();
        foreach (PowerSwitch s in Object.FindObjectsByType<PowerSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s.GetComponent<NeonBlock>() == null)
                found.Add(s);
        return found;
    }

    // Asks, then turns every old switch into a cube. true = there is no old switch left.
    public static bool OfferUpdate()
    {
        List<string> prefabs = OldPrefabs();
        List<PowerSwitch> placed = OldInScene();

        bool ok = EditorUtility.DisplayDialog("Old switch found",
            "Your PowerSwitch is still the first version: a round picture with no cube.\n\n" +
            "This will turn it into a solid 1 x 1 cube:\n" +
            (prefabs.Count > 0 ? "- prefab: " + string.Join("\n- prefab: ", prefabs) + "\n" : "") +
            "- " + placed.Count + " switch(es) in the open scene, also put on the floor below them\n" +
            "- material M_Level_Switch: a stronger gold glow on the edges\n\n" +
            "The Group letters stay. The scene is not saved, so you can look first. Continue?",
            "Make It A Cube", "Not Now");

        if (!ok) return false;

        if (Shader.Find(PowerShader) == null || Shader.Find(GridShader) == null)
        {
            EditorUtility.DisplayDialog("Old switch found", "A shader is missing, so nothing was changed. Check the Console.", "OK");
            return false;
        }

        string materialFolder = FolderOf("M_Level_Master t:Material", "M_Level_Master", "Assets/ART/Materials/Level");
        Material solid = SolidMaterial(materialFolder);
        SetGlow(solid);
        EditorUtility.SetDirty(solid);

        foreach (string path in prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            TurnIntoCube(root, materialFolder);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();

        // the switches placed from the prefab are cubes now. One that is not linked to a prefab is changed here.
        foreach (PowerSwitch s in placed)
        {
            if (s == null) continue;
            if (s.GetComponent<NeonBlock>() == null) TurnIntoCube(s.gameObject, materialFolder);

            // the old pivot was the middle, the new one is the top left corner
            s.transform.position += new Vector3(-0.5f, 0.5f, 0f);
            PutOnFloor(s.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(s.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(s.gameObject.scene);
        }

        Debug.Log("Switch: " + prefabs.Count + " prefab(s) and " + placed.Count + " placed switch(es) are now cubes. Save the scene to keep it.");
        return true;
    }

    private static void TurnIntoCube(GameObject root, string materialFolder)
    {
        SphereCollider zone = root.GetComponent<SphereCollider>();
        if (zone != null) Object.DestroyImmediate(zone);

        Transform icon = root.transform.Find("Icon");
        if (icon != null)
        {
            // a child that belongs to a prefab cannot be deleted from the scene, only hidden
            if (PrefabUtility.IsPartOfPrefabInstance(icon)) icon.gameObject.SetActive(false);
            else Object.DestroyImmediate(icon.gameObject);
        }

        AddCube(root, new Vector3Int(1, 1, 1), materialFolder);
        root.GetComponent<PowerSwitch>().Face = MakeQuad("Face", root.transform, PowerMaterial(materialFolder, "M_Switch_Icon", 0));
    }

    // The solid cube of a switch or a block: collider, picture and Neon Block. The pivot is the top left corner, like every block.
    private static void AddCube(GameObject root, Vector3Int size, string materialFolder)
    {
        root.AddComponent<BoxCollider>();

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(root.transform, false);
        SetUp(visual.GetComponent<MeshRenderer>(), SolidMaterial(materialFolder));

        NeonBlock neon = root.AddComponent<NeonBlock>();
        neon.Visual = visual.transform;
        neon.Anchor = NeonBlock.AnchorType.TopLeft;
        neon.CellSize = 1f;
        neon.Size = size;
        neon.Apply();
    }

    private static GameObject MakeBlock(string path, string materialFolder)
    {
        GameObject root = new GameObject(BlockName);
        AddCube(root, new Vector3Int(3, 1, 2), materialFolder);

        SwitchBlock script = root.AddComponent<SwitchBlock>();
        script.Face = MakeQuad("Face", root.transform, PowerMaterial(materialFolder, "M_Switch_Face", 1));

        return Save(root, path);
    }

    private static GameObject Save(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static Renderer MakeQuad(string name, Transform parent, Material material)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        SetUp(renderer, material);
        return renderer;
    }

    private static void SetUp(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    // ------------------------------------------------------------------
    // THE MATERIALS (an existing one is never changed)
    // ------------------------------------------------------------------
    private static Material PowerMaterial(string folder, string name, int picture)
    {
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find(PowerShader));
        material.SetFloat("_Picture", picture);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // The solid block: the material of every level block (solid, hides what is behind it), in white and gold
    private static Material SolidMaterial(string folder)
    {
        string path = folder + "/M_Level_Switch.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Material master = AssetDatabase.LoadAssetAtPath<Material>(folder + "/M_Level_Master.mat");

        if (master != null)
        {
            material = new Material(master);
        }
        else
        {
            material = new Material(Shader.Find(GridShader)) { renderQueue = 2000 };
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_DstBlend", 0f);
            material.SetFloat("_Cull", 2f);
            material.SetFloat("_GridAmount", 0f);
        }

        material.SetColor("_EdgeColor", new Color(1.7f, 1.32f, 0.42f));
        material.SetColor("_FillColor", new Color(0.02f, 0.016f, 0.006f));
        material.SetFloat("_CoreWhite", 0.95f);
        SetGlow(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // Bright edges with a soft gold glow on every face, so the cube reads as a block from any side
    private static void SetGlow(Material material)
    {
        material.SetFloat("_EdgeWidth", 0.03f);
        material.SetFloat("_GlowWidth", 0.22f);
        material.SetFloat("_GlowStrength", 0.5f);
    }

    // ------------------------------------------------------------------
    // THE SCENE
    // ------------------------------------------------------------------
    private static GameObject Place(GameObject prefab, string name, Transform parent, Vector3 position)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return go;
    }

    private static void Set(Object component, string field, string value)
    {
        SerializedObject so = new SerializedObject(component);
        so.FindProperty(field).stringValue = value;
        so.ApplyModifiedProperties();
    }

    // In front of the Scene view camera, on whole numbers, on the play plane
    private static Vector3 Origin(Transform parent)
    {
        Vector3 at = parent != null ? parent.position : Vector3.zero;
        if (SceneView.lastActiveSceneView != null) at = SceneView.lastActiveSceneView.pivot;
        return new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), 0f);
    }

    // Drops a cube onto the first solid thing under it. false = nothing below, it stays where it is.
    public static bool PutOnFloor(Transform cube)
    {
        BoxCollider box = cube.GetComponent<BoxCollider>();
        if (box == null) return false;

        Physics.SyncTransforms();
        Vector3 center = cube.TransformPoint(box.center);
        float half = box.size.y * 0.5f;
        float floor = float.NegativeInfinity;

        foreach (RaycastHit hit in Physics.RaycastAll(center, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            // not itself, and not the ball
            if (hit.collider.transform.IsChildOf(cube) || hit.collider.GetComponentInParent<CC_ELEMENTO>() != null) continue;
            floor = Mathf.Max(floor, hit.point.y);
        }

        if (float.IsNegativeInfinity(floor)) return false;

        cube.position += Vector3.up * (floor + half - center.y);
        return true;
    }

    // The first letter no switch and no block of the scene uses
    private static string FreeGroup()
    {
        HashSet<string> used = new HashSet<string>();
        foreach (PowerSwitch s in Object.FindObjectsByType<PowerSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            used.Add((s.Group ?? "").Trim().ToUpperInvariant());
        foreach (SwitchBlock b in Object.FindObjectsByType<SwitchBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            used.Add((b.Group ?? "").Trim().ToUpperInvariant());

        for (char c = 'A'; c <= 'Z'; c++)
            if (!used.Contains(c.ToString())) return c.ToString();

        return "A" + used.Count;
    }

    // The folder of an existing asset, or the default one
    private static string FolderOf(string search, string exactName, string fallback)
    {
        foreach (string guid in AssetDatabase.FindAssets(search))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == exactName)
                return System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        }

        return fallback;
    }

    // ------------------------------------------------------------------
    // THE INSPECTOR
    // ------------------------------------------------------------------
    // How many blocks (or switches) of the open scene have this Group
    public static int CountBlocks(string group)
    {
        int count = 0;
        foreach (SwitchBlock b in Object.FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
            if (PowerSwitch.SameGroup(group, b.Group)) count++;
        return count;
    }

    public static int CountSwitches(string group)
    {
        int count = 0;
        foreach (PowerSwitch s in Object.FindObjectsByType<PowerSwitch>(FindObjectsSortMode.None))
            if (PowerSwitch.SameGroup(group, s.Group)) count++;
        return count;
    }
}

[CustomEditor(typeof(PowerSwitch)), CanEditMultipleObjects]
public class PowerSwitchEditor : Editor
{
    public override void OnInspectorGUI()
    {
        PowerSwitch powerSwitch = (PowerSwitch)target;

        if (powerSwitch.GetComponent<NeonBlock>() == null)
        {
            EditorGUILayout.HelpBox("This is the old round switch: it has no cube.", MessageType.Error);
            if (GUILayout.Button("Make It A Cube"))
            {
                SwitchBlocksBuilder.OfferUpdate();
                GUIUtility.ExitGUI();
            }
        }

        if (!EditorUtility.IsPersistent(powerSwitch))
        {
            int count = SwitchBlocksBuilder.CountBlocks(powerSwitch.Group);
            EditorGUILayout.HelpBox(count > 0
                    ? "Group " + powerSwitch.Group + ": this switch controls " + count + " block(s). Yellow lines show them in the Scene view." +
                      (SwitchBlocksBuilder.CountSwitches(powerSwitch.Group) > 1 ? " Several switches share this Group: they flip together." : "")
                    : "No Switch Block has the Group \"" + powerSwitch.Group + "\": this switch does nothing yet.",
                count > 0 ? MessageType.Info : MessageType.Warning);

            if (GUILayout.Button("Put On The Floor"))
            {
                foreach (Object t in targets)
                {
                    Transform cube = ((PowerSwitch)t).transform;
                    Undo.RecordObject(cube, "Put On The Floor");

                    if (SwitchBlocksBuilder.PutOnFloor(cube)) PrefabUtility.RecordPrefabInstancePropertyModifications(cube);
                    else Debug.LogWarning("Put On The Floor: nothing solid under '" + cube.name + "'.", cube);
                }
            }
        }

        DrawDefaultInspector();
    }
}

[CustomEditor(typeof(SwitchBlock)), CanEditMultipleObjects]
public class SwitchBlockEditor : Editor
{
    public override void OnInspectorGUI()
    {
        SwitchBlock block = (SwitchBlock)target;

        if (!EditorUtility.IsPersistent(block))
        {
            int count = SwitchBlocksBuilder.CountSwitches(block.Group);
            EditorGUILayout.HelpBox(count > 0
                    ? "Group " + block.Group + ": linked to " + count + " switch(es). Resize it with Size on the Neon Block."
                    : "No Power Switch has the Group \"" + block.Group + "\": this block never changes.",
                count > 0 ? MessageType.Info : MessageType.Warning);
        }

        DrawDefaultInspector();
    }
}
#endif