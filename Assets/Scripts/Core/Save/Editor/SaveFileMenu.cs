#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Elemento > Save: tools to test the 3 save files. They only touch the Editor saves (Saves_Editor),
// never the saves of a build. Everything that erases or breaks something asks first.
public static class SaveFileMenu
{
    [MenuItem("Elemento/Save/Open Save Folder")]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(SaveFile.Folder);
        EditorUtility.RevealInFinder(SaveFile.Folder + Path.DirectorySeparatorChar);
    }

    [MenuItem("Elemento/Save/Erase All 3 Files (test a first launch)")]
    private static void EraseAll()
    {
        if (!Ready()) return;
        if (!EditorUtility.DisplayDialog("Erase all 3 files?",
                "This erases, in the Editor only:\n\n- the 3 save files\n- their 3 backups\n\n" +
                "The options and the saves of your builds are kept. Press Play in the Boot scene to test a first launch.",
                "Erase", "Cancel")) return;

        for (int file = 1; file <= SaveFile.Count; file++) SaveFile.Erase(file);
        SaveFile.Use(1);
        Debug.Log("SaveFile: the 3 Editor files are erased.");
    }

    [MenuItem("Elemento/Save/Damage The Current File (test the backup)")]
    private static void Damage()
    {
        if (!Ready()) return;

        int file = SaveFile.Current;
        string path = SaveFile.EditorPath(file, false);

        if (!File.Exists(path) || !File.Exists(SaveFile.EditorPath(file, true)))
        {
            EditorUtility.DisplayDialog("Damage file " + file, "File " + file + " has no backup yet. It gets one at its second save: " +
                                        "finish a level with a better time, or take something new.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Damage file " + file + "?",
                "This writes garbage in the middle of file " + file + " (Editor only). At the next Play its backup must be loaded.\n\n" +
                "You can lose what the very last save added.", "Damage it", "Cancel")) return;

        string text = File.ReadAllText(path);
        File.WriteAllText(path, text.Substring(0, text.Length / 2) + "#GARBAGE#");
        SaveFile.EditorForgetMemory();
        Debug.Log("SaveFile: file " + file + " is damaged. Press Play in the Boot scene, then PRESS START.");
    }

    private static bool Ready()
    {
        if (!Application.isPlaying) return true;
        EditorUtility.DisplayDialog("Save files", "Stop Play mode first.", "OK");
        return false;
    }
}
#endif
