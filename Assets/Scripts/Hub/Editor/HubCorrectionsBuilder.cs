#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Elemento > Hub > Hub Corrections (cage, portal, checkpoints)
// Three small jobs in HUB.unity. Each one says what it will do and asks first: you can skip any of them.
//   1) CAGE         the little Fire house of diamond 3 becomes a cage: a green plate on each side, red bars in front of it
//   2) CHECKPOINTS  after a fall, the ball looks INTO the world (not back at the portal)
//   3) FIRE PORTAL  raised a little, and its flames know where the floor is
// Nothing is deleted: the old walls are only switched off. Safe to run again. It does not save the scene: look first, then Ctrl+S. Ctrl+Z works.
// You can delete this file once the hub is as you like it.
public static class HubCorrectionsBuilder
{
    private const string Title = "Hub corrections";
    private const string CageName = "FireStash_Cage";
    private const float BarWidth = 0.3f;

    [MenuItem("Elemento/Hub/Hub Corrections (cage, portal, checkpoints)")]
    private static void Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.name != "HUB")
        {
            EditorUtility.DisplayDialog(Title, "Stop Play mode and open HUB.unity first.", "OK");
            return;
        }

        string report = "";
        if (EditorUtility.DisplayDialog(Title + " 1/3: the cage",
            "In World_Fire, makes " + CageName + " in place of the walls of the little house:\n\n" +
            "- 4 red corner posts\n- 4 green see-through plates (they do NOT break)\n- 3 thin red bars on each plate (only a drawing)\n\n" +
            "The old walls FireStash_N, _S, _Back and _Glass are switched off, not deleted. The roof does not change: its green block is still the only one that breaks.",
            "Build the cage", "Skip"))
            report += BuildCage(scene) + "\n\n";

        if (EditorUtility.DisplayDialog(Title + " 2/3: the checkpoints",
            "Ticks 'Turn Ball' on every Checkpoint of the hub, and turns the Respawn Point of the world entrances so that the ball looks away from the lobby, into its world.\n\n" +
            "The bridges and the shop already have a good direction.",
            "Do it", "Skip"))
            report += TurnCheckpoints() + "\n\n";

        if (EditorUtility.DisplayDialog(Title + " 3/3: the Fire portal",
            "- The drawing of FirePortal and Fire_Portal_Asleep goes up: Position Y 1 -> 1.6 (the trigger does not move)\n" +
            "- 'Distance To The Floor' is set on M_HubPortal_Fire and M_HubPortal_Fire_Asleep",
            "Do it", "Skip"))
            report += RaisePortal(scene) + "\n\n";

        if (report.Length == 0) return;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog(Title, report + "The scene is NOT saved yet. Look at it, then Ctrl+S (or Ctrl+Z).", "OK");
    }

    // ------------------------------------------------------------------
    // 1) THE CAGE
    // ------------------------------------------------------------------
    private static string BuildCage(Scene scene)
    {
        Transform wallN = Find(scene, "FireStash_N"), wallS = Find(scene, "FireStash_S"), wallBack = Find(scene, "FireStash_Back");
        Transform glass = Find(scene, "FireStash_Glass"), roof = Find(scene, "FireStash_Roof_N"), top = Find(scene, "FireStash_RoofBlock");
        HubSocketGlow glow = null;
        foreach (HubSocketGlow each in Object.FindObjectsByType<HubSocketGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (roof != null && each.Roots != null && System.Array.IndexOf(each.Roots, roof) >= 0) glow = each;

        Renderer green = null;
        if (top != null && top.TryGetComponent(out NeonBlock topBlock) && topBlock.Visual != null) green = topBlock.Visual.GetComponent<Renderer>();
        if (green == null && top != null) green = top.GetComponentInChildren<MeshRenderer>(true);
        NeonBlock model = roof != null ? roof.GetComponent<NeonBlock>() : null;

        if (wallN == null || wallS == null || wallBack == null || glass == null || model == null || green == null || glow == null)
            return "CAGE: stopped, nothing changed. One of the FireStash objects (N, S, Back, Glass, Roof_N, RoofBlock) or the Fire HubSocketGlow was not found.";

        Transform old = Find(scene, CageName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);   // only what this tool made before

        GameObject cage = new GameObject(CageName);
        Undo.RegisterCreatedObjectUndo(cage, "Build cage");
        cage.transform.SetParent(roof.parent, false);
        cage.transform.position = new Vector3(top.position.x, 1.5f, top.position.z);

        // the same footprint as the old walls: 6 x 3 x 6, 1 thick. Whole numbers for every block.
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Block(model, cage.transform, "Post_" + (x < 0 ? "W" : "E") + (z < 0 ? "S" : "N"), new Vector3(x * 2.5f, 0f, z * 2.5f), new Vector3Int(1, 3, 1), null);

        Side(model, cage.transform, "N", new Vector3(0f, 0f, 2.5f), true, green.sharedMaterial);
        Side(model, cage.transform, "S", new Vector3(0f, 0f, -2.5f), true, green.sharedMaterial);
        Side(model, cage.transform, "W", new Vector3(-2.5f, 0f, 0f), false, green.sharedMaterial);
        Side(model, cage.transform, "E", new Vector3(2.5f, 0f, 0f), false, green.sharedMaterial);

        foreach (Transform wall in new[] { wallN, wallS, wallBack, glass })
        {
            Undo.RecordObject(wall.gameObject, "Build cage");
            wall.gameObject.SetActive(false);
        }

        // dark until Fire opens, like the rest of the house
        Undo.RecordObject(glow, "Build cage");
        List<Transform> roots = new List<Transform>();
        foreach (Transform root in glow.Roots)
            if (root != null) roots.Add(root);
        roots.Add(cage.transform);
        glow.Roots = roots.ToArray();
        EditorUtility.SetDirty(glow);
        PrefabUtility.RecordPrefabInstancePropertyModifications(glow);

        return "CAGE: built in " + CageName + ". Too many bars? Switch off the objects called Bars.";
    }

    private static void Side(NeonBlock model, Transform cage, string name, Vector3 place, bool alongX, Material green)
    {
        Vector3Int size = alongX ? new Vector3Int(4, 3, 1) : new Vector3Int(1, 3, 4);
        NeonBlock plate = Block(model, cage, "Plate_" + name, place, size, green);

        Transform bars = new GameObject("Bars").transform;
        bars.SetParent(plate.transform, false);
        for (int i = -1; i <= 1; i++)
        {
            // a drawing only (the plate has the collider). It goes through the plate and shows on both sides.
            GameObject bar = Object.Instantiate(model.Visual.gameObject, bars);
            bar.name = "Bar_" + (i + 2);
            bar.transform.localPosition = alongX ? new Vector3(i, 0f, 0f) : new Vector3(0f, 0f, i);
            bar.transform.localRotation = Quaternion.identity;
            bar.transform.localScale = alongX ? new Vector3(BarWidth, 3f, 1.1f) : new Vector3(1.1f, 3f, BarWidth);
        }
    }

    // a copy of a red block of the roof, with another size (and another material)
    private static NeonBlock Block(NeonBlock model, Transform parent, string name, Vector3 place, Vector3Int size, Material material)
    {
        GameObject copy = Object.Instantiate(model.gameObject, parent);
        copy.name = name;
        copy.SetActive(true);
        copy.transform.localPosition = place;
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = Vector3.one;

        NeonBlock block = copy.GetComponent<NeonBlock>();
        block.Anchor = NeonBlock.AnchorType.Center;
        block.Size = size;
        block.Apply();
        if (material != null) block.Visual.GetComponent<Renderer>().sharedMaterial = material;
        return block;
    }

    // ------------------------------------------------------------------
    // 2) THE CHECKPOINTS
    // ------------------------------------------------------------------
    private static string TurnCheckpoints()
    {
        int count = 0, turned = 0;
        foreach (Checkpoint checkpoint in Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(checkpoint, "Turn checkpoints");
            checkpoint.TurnBall = true;
            EditorUtility.SetDirty(checkpoint);
            count++;

            // the lobby is the middle of the hub (0, 0): away from it = into the world
            bool entrance = checkpoint.name.StartsWith("CP_Entrance") || checkpoint.name == "CP_Air_Deep";
            if (!entrance || checkpoint.RespawnPoint == null) continue;

            Vector3 away = checkpoint.transform.position;
            away.y = 0f;
            Undo.RecordObject(checkpoint.RespawnPoint, "Turn checkpoints");
            checkpoint.RespawnPoint.rotation = Quaternion.LookRotation(away);
            EditorUtility.SetDirty(checkpoint.RespawnPoint);
            turned++;
        }
        return "CHECKPOINTS: " + count + " ticked, " + turned + " turned. Select one: the cyan line shows where the ball will look.";
    }

    // ------------------------------------------------------------------
    // 3) THE FIRE PORTAL
    // ------------------------------------------------------------------
    private static string RaisePortal(Scene scene)
    {
        const float raise = 1.6f;
        const float floor = 0f;   // the top of the Fire bridge
        string done = "";

        foreach (string name in new[] { "FirePortal", "Fire_Portal_Asleep" })
        {
            Transform portal = Find(scene, name);
            HubPortalVisual visual = portal != null ? portal.GetComponentInChildren<HubPortalVisual>(true) : null;
            Renderer surface = visual != null ? visual.GetComponentInChildren<Renderer>(true) : null;
            if (surface == null || surface.sharedMaterial == null)
            {
                done += "PORTAL: " + name + " not found, skipped.\n";
                continue;
            }
            if (!surface.sharedMaterial.HasProperty("_Floor"))
            {
                done += "PORTAL: " + name + " skipped, its shader is still the old one (replace Portal_FireCore.shader).\n";
                continue;
            }

            Undo.RecordObject(visual.transform, "Raise portal");
            Vector3 place = visual.transform.localPosition;
            place.y = raise;
            visual.transform.localPosition = place;
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);

            // the Quad is 2.5 wide in the units of the shader
            float unit = surface.transform.lossyScale.y / 2.5f;
            Material material = surface.sharedMaterial;
            Undo.RecordObject(material, "Raise portal");
            material.SetFloat("_Floor", (surface.transform.position.y - floor) / unit);
            EditorUtility.SetDirty(material);
            done += "PORTAL: " + name + " raised, floor set on " + material.name + ".\n";
        }
        return done.TrimEnd();
    }

    // also finds objects that are switched off
    private static Transform Find(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform each in root.GetComponentsInChildren<Transform>(true))
                if (each.name == name) return each;
        return null;
    }
}
#endif
