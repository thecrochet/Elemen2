#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Elemento > Cinematics > Empty Old Note Videos
// The old .mp4 videos of the archive notes are very heavy and never play in a browser. This empties the Video slot of
// the notes (NoteLibrary). It lists them and asks first. The .mp4 files, the films (Film) and the voices are not touched.
public static class OldNoteVideos
{
    [MenuItem("Elemento/Cinematics/Empty Old Note Videos")]
    private static void Empty()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:NoteLibrary"))
        {
            NoteLibrary library = AssetDatabase.LoadAssetAtPath<NoteLibrary>(AssetDatabase.GUIDToAssetPath(guid));
            if (library == null || library.Notes == null) continue;

            List<NoteLibrary.Note> found = new List<NoteLibrary.Note>();
            string list = "";

            for (int i = 0; i < library.Notes.Length; i++)
            {
                NoteLibrary.Note note = library.Notes[i];
                if (note == null || note.Video == null) continue;

                found.Add(note);
                bool silent = note.Type == NoteLibrary.MediaType.Video && note.Film == null;
                list += "\nNote " + (i + 1) + ": " + note.Video.name + (silent ? "  (shows the missing file message until it has a film)" : "");
            }

            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Old note videos", library.name + ": no note uses an old video.", "OK");
                continue;
            }

            if (!EditorUtility.DisplayDialog("Empty the old videos of " + library.name + "?",
                    "The Video slot of these notes becomes empty:\n" + list + "\n\nThe .mp4 files stay in the project. Ctrl+Z brings the slots back.",
                    "Empty them", "Cancel")) continue;

            Undo.RecordObject(library, "Empty Old Note Videos");
            foreach (NoteLibrary.Note note in found) note.Video = null;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }
    }
}
#endif
