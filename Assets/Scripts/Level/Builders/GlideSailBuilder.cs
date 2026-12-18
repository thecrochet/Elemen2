#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// GameObject > Elemento > Player > Glide Sail
// Select the Player (best: open Player.prefab in Prefab Mode and select its root), then run it.
// It lists what it will create, asks, then:
//   1. creates M_GlideSail and M_GlideTrail (only if they don't exist yet: your tuning is never overwritten)
//   2. adds an empty child "GlideSail" at the ball's centre with the GlideSail script and both materials
//   3. links it to BallVisuals > Sail
//   4. turns OFF the old parachute dome and empties Parachute Visual (the dome is NOT deleted)
// Everything can be undone with Ctrl+Z.
public static class GlideSailBuilder
{
    private const string MaterialFolder = "Assets/ART/Materials/Player";
    private const string SailMaterialPath = MaterialFolder + "/M_GlideSail.mat";
    private const string TrailMaterialPath = MaterialFolder + "/M_GlideTrail.mat";
    private const string SailShader = "Elemento/Player/GlideSail";
    private const string TrailShader = "Elemento/Player/GlideTrail";
    private const string ChildName = "GlideSail";

    [MenuItem("GameObject/Elemento/Player/Glide Sail", false, 80)]
    private static void Build(MenuCommand command)
    {
        // Unity calls this once per selected object: build only once
        if (command.context != null && command.context != Selection.activeObject) return;

        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Glide Sail", "Stop Play mode first.", "OK");
            return;
        }

        GameObject selected = Selection.activeGameObject;
        BallVisuals visuals = selected != null ? selected.GetComponentInParent<BallVisuals>() : null;
        if (visuals == null && selected != null)
            visuals = selected.GetComponentInChildren<BallVisuals>();

        if (visuals == null)
        {
            EditorUtility.DisplayDialog("Glide Sail",
                "Select the Player (the object with BallVisuals) first.\n\n" +
                "Best: open Player.prefab (Prefab Mode) and select its root, so every level gets the sail.", "OK");
            return;
        }

        Shader sailShader = Shader.Find(SailShader);
        Shader trailShader = Shader.Find(TrailShader);
        if (sailShader == null || trailShader == null)
        {
            EditorUtility.DisplayDialog("Glide Sail",
                "The shaders are missing. Put GlideSail.shader and GlideTrail.shader in Assets/ART/Shaders/Player, " +
                "wait for Unity to compile, then run this again.", "OK");
            return;
        }

        bool sailExists = AssetDatabase.LoadAssetAtPath<Material>(SailMaterialPath) != null;
        bool trailExists = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath) != null;
        Transform existingChild = visuals.transform.Find(ChildName);
        GameObject dome = visuals.ParachuteVisual;

        string message =
            "On '" + visuals.name + "' this will:\n\n" +
            "1. " + (sailExists ? "Keep" : "Create") + " " + SailMaterialPath + "\n" +
            "2. " + (trailExists ? "Keep" : "Create") + " " + TrailMaterialPath + "\n" +
            "3. " + (existingChild != null
                ? "Reuse the existing child '" + ChildName + "' (only fills empty slots)"
                : "Add an empty child '" + ChildName + "' at the ball's centre, with the GlideSail script") + "\n" +
            "4. Link it to BallVisuals > Sail\n" +
            (dome != null
                ? "5. Turn OFF the old dome '" + dome.name + "' and empty Parachute Visual (not deleted)\n"
                : "") +
            "\nExisting materials are never overwritten. Ctrl+Z undoes all of it.";

        if (PrefabUtility.IsPartOfPrefabInstance(visuals.gameObject) && PrefabStageUtility.GetCurrentPrefabStage() == null)
            message += "\n\nNOTE: this Player is a prefab instance in a scene. The sail will be a scene override. " +
                       "To give it to every level, cancel and do it in Prefab Mode (open Player.prefab).";

        if (!EditorUtility.DisplayDialog("Glide Sail", message, "Build", "Cancel"))
            return;

        Undo.SetCurrentGroupName("Build Glide Sail");
        int undoGroup = Undo.GetCurrentGroup();

        // 1 + 2: materials
        Material sailMaterial = GetOrCreateMaterial(SailMaterialPath, sailShader);
        Material trailMaterial = GetOrCreateMaterial(TrailMaterialPath, trailShader);

        // 3: the child at the ball's centre (NOT under the Ball Mesh: that one rolls)
        GameObject child;
        if (existingChild != null)
        {
            child = existingChild.gameObject;
        }
        else
        {
            child = new GameObject(ChildName);
            Undo.RegisterCreatedObjectUndo(child, "Create Glide Sail");
            child.transform.SetParent(visuals.transform, false);

            Vector3 centre = visuals.BallMesh != null
                ? visuals.transform.InverseTransformPoint(visuals.BallMesh.position)
                : Vector3.zero;
            child.transform.localPosition = centre;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
        }

        GlideSail sail = child.GetComponent<GlideSail>();
        if (sail == null)
            sail = Undo.AddComponent<GlideSail>(child);   // also adds the MeshFilter + MeshRenderer it needs

        Undo.RecordObject(sail, "Glide Sail materials");
        if (sail.SailMaterial == null) sail.SailMaterial = sailMaterial;
        if (sail.TrailMaterial == null) sail.TrailMaterial = trailMaterial;

        MeshRenderer meshRenderer = child.GetComponent<MeshRenderer>();
        Undo.RecordObject(meshRenderer, "Glide Sail renderer");
        meshRenderer.sharedMaterial = sail.SailMaterial;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        // 4 + 5: link, and retire the dome
        Undo.RecordObject(visuals, "Link Glide Sail");
        visuals.Sail = sail;

        if (dome != null)
        {
            Undo.RecordObject(dome, "Hide old parachute");
            dome.SetActive(false);
            visuals.ParachuteVisual = null;
        }

        EditorUtility.SetDirty(sail);
        EditorUtility.SetDirty(visuals);
        if (PrefabUtility.IsPartOfPrefabInstance(visuals.gameObject))
            PrefabUtility.RecordPrefabInstancePropertyModifications(visuals);
        EditorSceneManager.MarkSceneDirty(visuals.gameObject.scene);

        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = child;

        Debug.Log("Glide Sail built on '" + visuals.name + "'. Tune the shape on the GlideSail component, " +
                  "the look on " + SailMaterialPath + ". Tick 'Preview Open' in Play mode to see it without gliding.", child);
    }

    private static Material GetOrCreateMaterial(string path, Shader shader)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder("Assets/ART/Materials"))
            AssetDatabase.CreateFolder("Assets/ART", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/ART/Materials", "Player");

        Material material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
#endif
