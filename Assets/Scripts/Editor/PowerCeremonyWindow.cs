using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Elemento > Power Ceremonies: a small window with one button per power. It plays the whole celebration (PowerCeremonyTester.cs).
// It creates and changes nothing in the project. Your save files are copied before the test and put back when Play stops.
public class PowerCeremonyWindow : EditorWindow
{
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/Levels/World1_Fire/FIRE_BOSS.unity",
        "Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity"
    };

    private static string BackupFolder => Path.GetFullPath("Library/PowerCeremonySaves");

    [MenuItem("Elemento/Power Ceremonies")]
    private static void Open() { GetWindow<PowerCeremonyWindow>("Power Ceremonies"); }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Plays the real celebration of a power, from the charge to the light wave.\n" +
                                "Nothing is created or changed. Your save is put back when you stop Play.", MessageType.Info);

        string scene = FindScene();
        if (scene == null)
        {
            EditorGUILayout.HelpBox("FIRE_BOSS and LEVEL_TEMPLATE_BOSS were not found: one of them is needed.", MessageType.Error);
            return;
        }

        EditorGUILayout.LabelField("Scene used", Path.GetFileNameWithoutExtension(scene));

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Play all 6", GUILayout.Height(32f))) Run(scene, 0, true);
            GUILayout.Space(6f);
            for (int i = 0; i < PowerCeremonyTester.Names.Length; i++)
                if (GUILayout.Button((i + 1) + "   " + PowerCeremonyTester.Names[i])) Run(scene, i, false);
        }
    }

    private static string FindScene()
    {
        foreach (string path in Scenes)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return path;
        return null;
    }

    private static void Run(string scene, int power, bool all)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        BackupSaves();
        SessionState.SetBool(PowerCeremonyTester.OnKey, true);
        SessionState.SetInt(PowerCeremonyTester.PowerKey, power);
        SessionState.SetBool(PowerCeremonyTester.AllKey, all);
        SessionState.SetString(PowerCeremonyTester.SceneKey, scene);

        // Play starts in this scene; the scene you have open now comes back when Play stops
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
        EditorApplication.EnterPlaymode();
    }

    // ------------------------------------------------------------------
    // THE SAVE: copied before, put back after
    // ------------------------------------------------------------------
    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged -= Changed;
        EditorApplication.playModeStateChanged += Changed;
        // Unity was closed or crashed during a test: put the save back now
        if (!EditorApplication.isPlayingOrWillChangePlaymode && !SessionState.GetBool(PowerCeremonyTester.OnKey, false)) RestoreSaves();
    }

    private static void Changed(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(PowerCeremonyTester.OnKey, false)) return;

        SessionState.SetBool(PowerCeremonyTester.OnKey, false);
        EditorSceneManager.playModeStartScene = null;
        RestoreSaves();
    }

    private static string DoneFile => Path.Combine(BackupFolder, "complete.txt");

    private static void BackupSaves()
    {
        RestoreSaves();   // an old copy is still there: it is the good one
        if (!Directory.Exists(SaveFile.Folder)) return;

        SaveFile.SaveNow();
        if (Directory.Exists(BackupFolder)) Directory.Delete(BackupFolder, true);
        Directory.CreateDirectory(BackupFolder);
        foreach (string file in Directory.GetFiles(SaveFile.Folder))
            File.Copy(file, Path.Combine(BackupFolder, Path.GetFileName(file)), true);
        File.WriteAllText(DoneFile, "copied");   // written last: a half-made copy is never used
    }

    private static void RestoreSaves()
    {
        if (!File.Exists(DoneFile)) return;

        foreach (string file in Directory.GetFiles(BackupFolder))
            if (file != DoneFile) File.Copy(file, Path.Combine(SaveFile.Folder, Path.GetFileName(file)), true);

        Directory.Delete(BackupFolder, true);
        SaveFile.EditorForgetMemory();
    }
}
