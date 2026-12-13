#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Elemento > Hub > Build Layout
// Builds the hub greybox from Assets/Data/Hub/HubLayout.asset, under the root object HUB_LAYOUT.
// Safe to run again: objects that already exist (same group and name) are UPDATED, not replaced,
// so references to them (for example in a HubLock list) are kept.
// Objects under HUB_LAYOUT that are no longer in the asset are deleted. Nothing outside it is touched.
public static class HubLayoutBuilder
{
    private const string DataPath = "Assets/Data/Hub/HubLayout.asset";
    private const string RootName = "HUB_LAYOUT";
    private const string UndoName = "Build Hub Layout";
    private const float LineThickness = 0.15f;   // shaft outline

    [MenuItem("Elemento/Hub/Build Layout")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hub Layout", "Stop Play mode first.", "OK");
            return;
        }

        HubLayoutData data = AssetDatabase.LoadAssetAtPath<HubLayoutData>(DataPath);
        if (data == null || data.BaseMaterial == null)
        {
            EditorUtility.DisplayDialog("Hub Layout",
                "Missing " + DataPath + " or its Base Material.", "OK");
            return;
        }

        string problem = Validate(data);
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Hub Layout", problem, "OK");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();

        Transform root = null;
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName)
                root = go.transform;

        // what will happen (shown in the dialog)
        var wanted = new HashSet<string>();
        var create = new List<string>();
        var update = new List<string>();
        var delete = new List<GameObject>();

        foreach (HubLayoutData.Entry e in data.Entries)
        {
            wanted.Add(e.Group + "/" + e.Name);
            bool exists = root != null && root.Find(e.Group + "/" + e.Name) != null;
            (exists ? update : create).Add(e.Name);
        }

        if (root != null)
        {
            foreach (Transform group in root)
                foreach (Transform child in group)
                    if (!wanted.Contains(group.name + "/" + child.name))
                        delete.Add(child.gameObject);
        }

        var deleteNames = delete.ConvertAll(go => go.name);
        string message = "Scene: " + scene.name + "\nOnly objects under " + RootName + " are touched.\n\n"
                         + "CREATE (" + create.Count + "): " + string.Join(", ", create) + "\n\n"
                         + "UPDATE (" + update.Count + "): " + string.Join(", ", update) + "\n\n"
                         + "DELETE (" + delete.Count + "): " + string.Join(", ", deleteNames);

        if (!EditorUtility.DisplayDialog("Hub Layout", message, "Build", "Cancel"))
            return;

        foreach (GameObject go in delete)
            Undo.DestroyObjectImmediate(go);

        if (root == null)
            root = NewObject(RootName, null).transform;

        var materials = new Dictionary<Color, Material>();

        foreach (HubLayoutData.Entry e in data.Entries)
        {
            Transform group = root.Find(e.Group);
            if (group == null)
                group = NewObject(e.Group, root).transform;

            Transform t = group.Find(e.Name);
            if (t == null)
                t = NewObject(e.Name, group).transform;

            Undo.RecordObject(t, UndoName);
            t.SetPositionAndRotation(e.Position, Quaternion.Euler(e.Rotation));

            switch (e.Kind)
            {
                case HubLayoutData.Kind.Checkpoint:
                    SetupCheckpoint(t.gameObject, e);
                    break;

                case HubLayoutData.Kind.ShaftMarker:
                    SetupShaft(t, e, GetMaterial(materials, data.BaseMaterial, e.Colour));
                    break;

                default:
                    SetupBlock(t.gameObject, e, GetMaterial(materials, data.BaseMaterial, e.Colour));
                    break;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Hub Layout: " + create.Count + " created, " + update.Count + " updated, "
                  + delete.Count + " deleted. Save the scene to keep it.");
    }

    // returns a message if the data can't be built, or null if it is fine
    private static string Validate(HubLayoutData data)
    {
        var names = new HashSet<string>();

        foreach (HubLayoutData.Entry e in data.Entries)
        {
            if (string.IsNullOrEmpty(e.Name) || string.IsNullOrEmpty(e.Group)
                || e.Name.Contains("/") || e.Group.Contains("/"))
                return "Every entry needs a Name and a Group, without '/'. Check: '" + e.Name + "'.";

            if (!names.Add(e.Name))
                return "Two entries are called '" + e.Name + "'. Names must be unique.";

            bool solid = e.Kind != HubLayoutData.Kind.Checkpoint && e.Kind != HubLayoutData.Kind.ShaftMarker;
            if (solid && (Vector3)Vector3Int.RoundToInt(e.Size) != e.Size)
                return "'" + e.Name + "' is a solid block: its Size must be whole numbers.";
        }

        return null;
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        if (parent != null)
            go.transform.SetParent(parent, false);
        return go;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : Undo.AddComponent<T>(go);
    }

    // a NeonBlock: one collider on the root, the neon cube as a child called Visual
    private static void SetupBlock(GameObject go, HubLayoutData.Entry e, Material material)
    {
        NeonBlock block = GetOrAdd<NeonBlock>(go);

        if (block.Visual == null)
            block.Visual = NewCube("Visual", go.transform).transform;

        Undo.RecordObject(block, UndoName);
        block.Anchor = NeonBlock.AnchorType.Center;
        block.CellSize = 1f;
        block.Size = Vector3Int.RoundToInt(e.Size);
        block.Apply();

        block.Visual.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static GameObject NewCube(string name, Transform parent)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(cube.GetComponent<BoxCollider>());
        cube.name = name;
        cube.transform.SetParent(parent, false);

        // neon lines don't need shadows
        MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Undo.RegisterCreatedObjectUndo(cube, UndoName);
        return cube;
    }

    private static void SetupCheckpoint(GameObject go, HubLayoutData.Entry e)
    {
        BoxCollider box = GetOrAdd<BoxCollider>(go);
        Undo.RecordObject(box, UndoName);
        box.isTrigger = true;
        box.size = e.Size;

        Checkpoint checkpoint = GetOrAdd<Checkpoint>(go);

        Transform point = go.transform.Find("RespawnPoint");
        if (point == null)
            point = NewObject("RespawnPoint", go.transform).transform;

        Undo.RecordObject(point, UndoName);
        point.localPosition = new Vector3(0f, -e.Size.y * 0.5f + 0.05f, 0f);

        Undo.RecordObject(checkpoint, UndoName);
        checkpoint.RespawnPoint = point;
    }

    // outline of the volume: a ring at the bottom, a ring at the top, 4 vertical lines
    private static void SetupShaft(Transform shaft, HubLayoutData.Entry e, Material material)
    {
        Vector3 half = e.Size * 0.5f;

        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? 1f : -1f;
            bool alongX = i % 2 == 0;

            Vector3 ringPos = alongX ? new Vector3(0f, 0f, side * half.z) : new Vector3(side * half.x, 0f, 0f);
            Vector3 ringSize = alongX
                ? new Vector3(e.Size.x, LineThickness, LineThickness)
                : new Vector3(LineThickness, LineThickness, e.Size.z);

            SetLine(shaft, "Ring_Bottom_" + i, ringPos + Vector3.down * half.y, ringSize, material);
            SetLine(shaft, "Ring_Top_" + i, ringPos + Vector3.up * half.y, ringSize, material);

            var corner = new Vector3(i % 2 == 0 ? half.x : -half.x, 0f, side * half.z);
            SetLine(shaft, "Line_" + i, corner, new Vector3(LineThickness, e.Size.y, LineThickness), material);
        }
    }

    private static void SetLine(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        Transform line = parent.Find(name);
        if (line == null)
            line = NewCube(name, parent).transform;

        Undo.RecordObject(line, UndoName);
        line.localPosition = position;
        line.localScale = size;
        line.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // One material per colour, saved inside the scene (the shared .mat assets are never edited).
    // Same colour recipe as HubColorBuilder.
    private static Material GetMaterial(Dictionary<Color, Material> cache, Material baseMaterial, Color colour)
    {
        if (cache.TryGetValue(colour, out Material material))
            return material;

        var solid = new Color(colour.r, colour.g, colour.b, 1f);

        material = new Material(baseMaterial) { name = "HubLayout_" + ColorUtility.ToHtmlStringRGBA(colour) };
        material.SetColor("_EdgeColor", solid * 2.2f);
        material.SetColor("_GridColor", solid * 0.8f);
        material.SetColor("_FillColor", solid * 0.015f);
        material.SetFloat("_FillAlpha", colour.a);

        cache.Add(colour, material);
        return material;
    }
}
#endif
