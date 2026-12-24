#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// EDITOR ONLY. GameObject > Elemento > Interactables > Teleport Portals
// First time: SAYS what it will create, asks, then makes the material, the prefab, and places a pair in the open scene.
// Next times: the prefab already exists, so it only places a pair (it asks too). Nothing is ever overwritten.
public static class ElementoTeleportBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/Level/Interactables";
    private const string PrefabPath = PrefabFolder + "/TeleportPortals.prefab";
    private const string MaterialFolder = "Assets/ART/Materials/Portal";
    private const string MaterialPath = MaterialFolder + "/M_Portal_Teleport.mat";
    private const string ShaderName = "Elemento/Portal/Singularity";
    private const string Title = "Teleport Portals";

    [MenuItem("GameObject/Elemento/Interactables/Teleport Portals", false, 35)]
    private static void Create(MenuCommand command)
    {
        // called once per selected object: only the first one counts
        if (command.context != null && Selection.objects.Length > 1 && command.context != Selection.objects[0]) return;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        if (prefab != null)
        {
            if (!EditorUtility.DisplayDialog(Title,
                "The prefab already exists. This will only place a linked pair in the open scene:\n\n" + PrefabPath, "Place", "Cancel")) return;

            Place(prefab, command);
            return;
        }

        Shader shader = Shader.Find(ShaderName);

        if (shader == null)
        {
            EditorUtility.DisplayDialog(Title, "The shader " + ShaderName + " was not found. Nothing was created.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PrefabFolder) || !AssetDatabase.IsValidFolder(MaterialFolder))
        {
            EditorUtility.DisplayDialog(Title, "One of these folders was not found. Nothing was created.\n\n" + PrefabFolder + "\n" + MaterialFolder, "OK");
            return;
        }

        bool hasMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null;

        if (!EditorUtility.DisplayDialog("Create " + Title + "?",
            "This will create:\n\n"
            + (hasMaterial ? "" : "- Material " + MaterialPath + "\n  (the Singularity shader in pale Air white; the old orange material is not touched)\n")
            + "- Prefab " + PrefabPath + "\n  (Portal_A and Portal_B, 10 units apart, already linked both ways)\n"
            + "- One pair placed in the open scene (Ctrl+Z removes it from the scene, the prefab stays)",
            "Create", "Cancel")) return;

        prefab = MakePrefab(GetMaterial(shader));

        if (prefab != null)
            Place(prefab, command);
    }

    private static void Place(GameObject prefab, MenuCommand command)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        GameObject parent = command.context as GameObject;

        if (parent != null)
        {
            GameObjectUtility.SetParentAndAlign(go, parent);
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            // in front of you in the Scene view, on the play plane
            Vector3 pivot = SceneView.lastActiveSceneView.pivot;
            go.transform.position = new Vector3(Mathf.Round(pivot.x), Mathf.Round(pivot.y), 0f);
        }

        Undo.RegisterCreatedObjectUndo(go, "Place " + Title);
        Selection.activeGameObject = go;
    }

    private static GameObject MakePrefab(Material material)
    {
        GameObject root = new GameObject("TeleportPortals");

        TeleportPortal a = MakePortal("Portal_A", root.transform, Vector3.zero, material);
        TeleportPortal b = MakePortal("Portal_B", root.transform, new Vector3(10f, 0f, 0f), material);
        a.Exit = b;
        b.Exit = a;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
        Object.DestroyImmediate(root);

        if (!saved)
        {
            Debug.LogError("Elemento: could not save " + PrefabPath);
            return null;
        }

        Debug.Log("Elemento: created " + PrefabPath, prefab);
        return prefab;
    }

    private static TeleportPortal MakePortal(string name, Transform parent, Vector3 position, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;

        TeleportPortal portal = go.AddComponent<TeleportPortal>();   // adds the Sphere Collider

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Visual";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 0.6f);    // just behind the ball

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = material;

        portal.Visual = quad.transform;
        portal.Apply();
        return portal;
    }

    private static Material GetMaterial(Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;

        material = new Material(shader);
        material.SetColor("_RingColor", new Color(1.9f, 2.4f, 3f, 1f));
        material.SetColor("_HotColor", new Color(4f, 4.4f, 5f, 1f));
        material.SetColor("_DiskColor", new Color(0.3f, 0.5f, 0.9f, 1f));

        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }
}
#endif
