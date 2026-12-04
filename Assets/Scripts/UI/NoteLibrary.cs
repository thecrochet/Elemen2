using UnityEngine;

// The 30 story notes, kept in ONE asset (Assets/Data/NoteLibrary) so you can write them without touching code.
// For another language later: duplicate the asset, translate it, and give that copy to the menu.
//
// The note NUMBER (1 to 30) is its place in the list. It is the same number you type on an Atom,
// and the same piece of the big atom that lights up.
//
// This file also remembers which notes the player has recovered.
[CreateAssetMenu(menuName = "Elemento/Note Library", fileName = "NoteLibrary")]
public class NoteLibrary : ScriptableObject
{
    public const int NoteCount = 30;

    public enum Place { Hub, Fire, Earth, Air, Water }

    [System.Serializable]
    public class Note
    {
        public string Title = "UNTITLED";

        // where it is hidden: the only hint shown while the note is missing
        public Place HiddenIn = Place.Fire;

        [TextArea(4, 14)] public string Body = "";
    }

    public Note[] Notes = new Note[0];

    public Note Get(int number)
    {
        return number >= 1 && Notes != null && number <= Notes.Length ? Notes[number - 1] : null;
    }

    // ------------------------------------------------------------------
    // SAVED DATA
    // ------------------------------------------------------------------
    private static string Key(int number) => "Note_" + number;

    public static bool IsRecovered(int number) => PlayerPrefs.GetInt(Key(number), 0) == 1;

    public static void Recover(int number)
    {
        if (number < 1 || number > NoteCount) return;

        PlayerPrefs.SetInt(Key(number), 1);
        PlayerPrefs.Save();
    }

    // for testing
    public static void Forget(int number)
    {
        PlayerPrefs.DeleteKey(Key(number));
    }

    public static int RecoveredCount()
    {
        int count = 0;

        for (int i = 1; i <= NoteCount; i++)
            if (IsRecovered(i)) count++;

        return count;
    }
}
