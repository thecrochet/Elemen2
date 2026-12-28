using System.IO;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Adds the Marketing Cam to the open scene.
//   GameObject > Elemento > Debug > Marketing Cam
// It says what it creates and waits for your OK. Ctrl + Z removes the object from the scene.
public static class MarketingCamBuilder
{
    private const string Folder = "Assets/Prefabs/Camera";
    private const string PrefabPath = Folder + "/MarketingCam.prefab";

    [MenuItem("GameObject/Elemento/Debug/Marketing Cam", false, 60)]
    private static void Create()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Marketing Cam", "Stop Play mode first.", "OK");
            return;
        }

        MarketingCam existing = Object.FindFirstObjectByType<MarketingCam>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorUtility.DisplayDialog("Marketing Cam", "This scene already has one. It is now selected.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        string message = "This will:\n\n";
        if (prefab == null) message += "- create the prefab " + PrefabPath + "\n";
        message += "- add one 'MarketingCam' object to the open scene\n\n" +
                   "Nothing else is changed. The object does nothing until you start filming, " +
                   "and it is empty in a final build.";

        if (!EditorUtility.DisplayDialog("Marketing Cam", message, "Create", "Cancel")) return;

        if (prefab == null)
        {
            if (!Directory.Exists(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }

            GameObject model = new GameObject("MarketingCam", typeof(MarketingCam));
            prefab = PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);
            Object.DestroyImmediate(model);
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(instance, "Add Marketing Cam");
        Selection.activeGameObject = instance;
    }
}
