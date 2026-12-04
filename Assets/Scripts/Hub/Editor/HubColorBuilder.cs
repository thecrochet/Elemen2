#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Elemento > Hub > Apply Hub Colors
// Creates the hub materials (Elemento/NeonGrid shader) and puts them on the greybox cubes, found by NAME.
// It asks first and lists everything. A material that already exists is NOT changed, so your tweaks are safe.
// After that, change colours and line widths in the materials, not in this script.
public static class HubColorBuilder
{
    private const string ParentFolder = "Assets/ART/Materials";
    private const string FolderName = "Hub";
    private const string Folder = ParentFolder + "/" + FolderName;

    private struct Look
    {
        public string Material;
        public Color Color;
        public string[] Objects;

        public Look(string material, Color color, params string[] objects)
        {
            Material = material;
            Color = color;
            Objects = objects;
        }
    }

    private static readonly Look[] Looks =
    {
        new Look("M_Hub_Core",  new Color(1.00f, 0.70f, 0.20f), "Core_Board", "CPU_Base", "Core_Ceiling", "Bridge_Spawn", "Spawn_Pad"),
        new Look("M_Hub_Fire",  new Color(1.00f, 0.22f, 0.05f), "Chip_Fire", "Bridge_Fire"),
        new Look("M_Hub_Earth", new Color(0.15f, 1.00f, 0.30f), "Chip_Earth", "Bridge_Earth"),
        new Look("M_Hub_Air",   new Color(0.75f, 0.85f, 1.00f), "Chip_Air", "Bridge_Air"),
        new Look("M_Hub_Water", new Color(0.05f, 0.40f, 1.00f), "Chip_Water"),
    };

    [MenuItem("Elemento/Hub/Apply Hub Colors")]
    private static void Apply()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hub Colors", "Stop Play mode first.", "OK");
            return;
        }

        Shader shader = Shader.Find("Elemento/NeonGrid");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Hub Colors", "Shader 'Elemento/NeonGrid' was not found.", "OK");
            return;
        }

        string message = "This will create (only if missing) in " + Folder + ":\n";
        foreach (Look look in Looks)
            message += "\n" + look.Material + "  ->  " + string.Join(", ", look.Objects);
        message += "\n\nThen it replaces the material on those objects in the open scene. Nothing else changes.";

        if (!EditorUtility.DisplayDialog("Hub Colors", message, "Create and apply", "Cancel"))
            return;

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder(ParentFolder, FolderName);

        // every object of the open scene, by name
        var sceneObjects = new Dictionary<string, Renderer>();
        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            sceneObjects[renderer.gameObject.name] = renderer;

        int applied = 0;
        var missing = new List<string>();

        foreach (Look look in Looks)
        {
            Material material = GetOrCreate(look, shader);

            foreach (string objectName in look.Objects)
            {
                if (!sceneObjects.TryGetValue(objectName, out Renderer renderer))
                {
                    missing.Add(objectName);
                    continue;
                }

                Undo.RecordObject(renderer, "Apply Hub Colors");
                renderer.sharedMaterial = material;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                applied++;
            }
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string report = "Hub Colors: material applied to " + applied + " objects.";
        if (missing.Count > 0)
            report += " Not found (check the names): " + string.Join(", ", missing);

        Debug.Log(report);
    }

    private static Material GetOrCreate(Look look, Shader shader)
    {
        string path = Folder + "/" + look.Material + ".mat";

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        material = new Material(shader);

        // bright edges, faint grid, almost black faces (HDR values above 1 make the Bloom glow)
        material.SetColor("_EdgeColor", look.Color * 2.2f);
        material.SetColor("_GridColor", look.Color * 0.8f);
        material.SetColor("_FillColor", look.Color * 0.015f);

        material.SetFloat("_EdgeWidth", 0.05f);
        material.SetFloat("_CoreWhite", 0.35f);
        material.SetFloat("_GlowWidth", 0.2f);
        material.SetFloat("_GlowStrength", 0.5f);
        material.SetFloat("_GridSize", 2f);
        material.SetFloat("_GridAmount", 0.35f);

        // "Glass" blend with a high opacity: the chips look solid instead of see-through
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_FillAlpha", 0.9f);
        material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);

        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
