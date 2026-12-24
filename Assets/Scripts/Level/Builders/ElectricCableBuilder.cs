#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// EDITOR ONLY.
//   1) GameObject > Elemento > Interactables > Electric Cable : builds the cable, its materials and its prefab. ASKS FIRST.
//   2) The handles in the Scene view and the Add / Remove Point buttons of a selected cable.
public static class ElectricCableBuilder
{
    private const string PrefabName = "ElectricCable";
    private const string LineShader = "Elemento/Level/ElectricCable";
    private const string GateShader = "Elemento/Gate/ElementGate";

    [MenuItem("GameObject/Elemento/Interactables/Electric Cable", false, 33)]
    private static void Create(MenuCommand command)
    {
        // GameObject menus run once per selected object: only build one
        if (command.context != null && Selection.objects.Length > 1 && command.context != Selection.objects[0]) return;

        // next to the electricity gate and its material, wherever they are
        string prefabFolder = FolderOf("ElementGate_Base t:Prefab", "ElementGate_Base", "Assets/Prefabs/Level/Interactables");
        string materialFolder = FolderOf("M_Gate_Base t:Material", "M_Gate_Base", "Assets/ART/Materials/Gate");
        string prefabPath = prefabFolder + "/" + PrefabName + ".prefab";
        GameObject parent = command.context as GameObject;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        if (prefab != null)
        {
            if (!EditorUtility.DisplayDialog("Electric Cable",
                "The prefab already exists:\n" + prefabPath + "\n\nPlace one in the scene? The prefab itself is not changed.",
                "Place it", "Cancel")) return;

            Finish((GameObject)PrefabUtility.InstantiatePrefab(prefab), parent);
            return;
        }

        bool ok = EditorUtility.DisplayDialog("Electric Cable",
            "This will create:\n\n" +
            "IN THE SCENE\n" +
            "- ElectricCable: the script + a Line Renderer, 12 units long\n" +
            "- NodeStart and NodeEnd: the two doors (trigger + round electric picture)\n" +
            "- Spark: what the ball looks like in the cable\n\n" +
            "IN THE PROJECT (only what does not exist yet)\n" +
            "- " + materialFolder + ": M_Cable_Line, M_Cable_Node, M_Cable_Spark\n" +
            "- " + prefabPath + "\n\n" +
            "Nothing existing is changed. Continue?",
            "Create", "Cancel");

        if (!ok) return;

        if (Shader.Find(LineShader) == null || Shader.Find(GateShader) == null)
        {
            EditorUtility.DisplayDialog("Electric Cable",
                "A shader is missing, so nothing was created. Check that ElectricCable.shader and ElementGate.shader are in the project, with no error in the Console.", "OK");
            return;
        }

        Material line = GetOrMake(materialFolder, "M_Cable_Line", LineShader, out _);

        // the door: a thin frame, a dark inside, the arcs
        Material node = GetOrMake(materialFolder, "M_Cable_Node", GateShader, out bool newNode);
        if (newNode) SetElectric(node, 0.05f, 1.3f, 0.25f);

        // the ball in the cable: almost no frame, no dark inside, faster arcs
        Material spark = GetOrMake(materialFolder, "M_Cable_Spark", GateShader, out bool newSpark);
        if (newSpark) SetElectric(spark, 0.01f, 3f, 0f);

        GameObject root = new GameObject(PrefabName);
        LineRenderer lineRenderer = root.AddComponent<LineRenderer>();   // before the script, which needs it
        lineRenderer.sharedMaterial = line;
        lineRenderer.numCornerVertices = 2;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;

        ElectricCable cable = root.AddComponent<ElectricCable>();
        cable.StartNode = MakeNode("NodeStart", root.transform, node);
        cable.EndNode = MakeNode("NodeEnd", root.transform, node);
        cable.Spark = MakeQuad("Spark", root.transform, spark);
        cable.Build();

        PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.AutomatedAction);
        AssetDatabase.SaveAssets();
        Finish(root, parent);
        Debug.Log("Electric Cable: prefab saved in " + prefabPath, root);
    }

    // In front of the Scene view camera (or under the selected object), on the play plane
    private static void Finish(GameObject cable, GameObject parent)
    {
        GameObjectUtility.SetParentAndAlign(cable, parent);

        if (parent == null && SceneView.lastActiveSceneView != null)
        {
            Vector3 pivot = SceneView.lastActiveSceneView.pivot;
            cable.transform.position = new Vector3(Mathf.Round(pivot.x), Mathf.Round(pivot.y), 0f);
        }

        Undo.RegisterCreatedObjectUndo(cable, "Create Electric Cable");
        Selection.activeGameObject = cable;
    }

    private static ElectricCableNode MakeNode(string name, Transform parent, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<SphereCollider>().isTrigger = true;

        ElectricCableNode node = go.AddComponent<ElectricCableNode>();
        node.Picture = MakeQuad("Picture", go.transform, material);
        return node;
    }

    private static Renderer MakeQuad(string name, Transform parent, Material material)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static Material GetOrMake(string folder, string name, string shader, out bool isNew)
    {
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        isNew = material == null;

        if (isNew)
        {
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    // The electricity look of the gate shader, with the colors of M_Gate_Base
    private static void SetElectric(Material m, float frame, float speed, float fill)
    {
        m.SetFloat("_Element", 5f);
        m.DisableKeyword("_ELEMENT_FIRE");
        m.EnableKeyword("_ELEMENT_BASE");
        m.SetColor("_ColorA", new Color(3f, 2.6f, 0.6f));
        m.SetColor("_ColorB", new Color(4f, 3.6f, 1.2f));
        m.SetColor("_FillColor", new Color(0.15f, 0.12f, 0f));
        m.SetFloat("_FillAlpha", fill);
        m.SetFloat("_Width", 0.95f);    // round on a square Quad
        m.SetFloat("_FrameWidth", frame);
        m.SetFloat("_Halo", 0f);        // like M_Gate_Base: this shader's halo also fills the inside
        m.SetFloat("_Speed", speed);
        EditorUtility.SetDirty(m);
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
}

// The Inspector and the Scene view handles of a cable
[CustomEditor(typeof(ElectricCable))]
public class ElectricCableEditor : Editor
{
    public override void OnInspectorGUI()
    {
        ElectricCable cable = (ElectricCable)target;

        EditorGUILayout.HelpBox(
            "Drag the points in the Scene view (hold Ctrl to snap to the grid). First point = start node, last = end node.\n" +
            "Length " + cable.Length.ToString("0.0") + " units = " + (cable.Length / cable.Speed).ToString("0.00") + " s of travel.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Add Point"))
        {
            Undo.RecordObject(cable, "Add Cable Point");
            int count = cable.Points.Length;

            // continues straight ahead, 4 units further
            Vector3 last = count > 0 ? cable.Points[count - 1] : Vector3.zero;
            Vector3 step = count > 1 ? (last - cable.Points[count - 2]).normalized * 4f : Vector3.right * 4f;
            ArrayUtility.Add(ref cable.Points, last + step);
            Changed(cable);
        }

        using (new EditorGUI.DisabledScope(cable.Points.Length <= 2))
        {
            if (GUILayout.Button("Remove Last Point"))
            {
                Undo.RecordObject(cable, "Remove Cable Point");
                ArrayUtility.RemoveAt(ref cable.Points, cable.Points.Length - 1);
                Changed(cable);
            }
        }

        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    private void OnSceneGUI()
    {
        ElectricCable cable = (ElectricCable)target;
        Transform t = cable.transform;

        for (int i = 0; i < cable.Points.Length; i++)
        {
            Vector3 world = t.TransformPoint(cable.Points[i]);
            Handles.Label(world + Vector3.down * 0.4f, i.ToString());

            // point 0 sits on the object itself: the normal Move tool already moves it
            if (i == 0 && cable.Points[0] == Vector3.zero) continue;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(world, Quaternion.identity);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(cable, "Move Cable Point");
                moved.z = world.z;   // 2.5D: the cable stays on the play plane
                cable.Points[i] = t.InverseTransformPoint(moved);
                Changed(cable);
            }
        }
    }

    private static void Changed(ElectricCable cable)
    {
        cable.Build();
        PrefabUtility.RecordPrefabInstancePropertyModifications(cable);
        EditorUtility.SetDirty(cable);
    }
}
#endif
