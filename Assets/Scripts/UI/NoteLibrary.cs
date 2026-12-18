using UnityEngine;
using UnityEngine.Video;

// The 30 story notes, kept in ONE asset (Assets/Data/NoteLibrary) so you can write them without touching code.
// For another language later: duplicate the asset, translate it, and give that copy to the menu.
//
// The note NUMBER (1 to 30) is its place in the list. It is the same number you type on an Atom,
// and the same piece of the big atom that lights up.
//
// Each note has a TYPE:
//   Text  = the old reader page (Title + Body)
//   Voice = a voice recording, shown with a live oscilloscope in the Archive window
//   Video = a piece of the cinematic (a Video Clip made with Unity Recorder)
//   Image = a picture (a Sprite for now; code-drawn neon pictures come later)
// Voice, Video and Image open the Archive window, with the short Caption under the media.
//
// This file also remembers which notes the player has recovered.
[CreateAssetMenu(menuName = "Elemento/Note Library", fileName = "NoteLibrary")]
public class NoteLibrary : ScriptableObject
{
    public const int NoteCount = 30;

    // append only: these values are saved in the asset
    public enum Place { Hub, Fire, Earth, Air, Water }
    public enum MediaType { Text, Voice, Video, Image }

    [System.Serializable]
    public class Note
    {
        public string Title = "UNTITLED";

        // where it is hidden: the only hint shown while the note is missing
        public Place HiddenIn = Place.Fire;

        // Text notes: the text of the reader page. Other types: not shown (keep it as your script / notes).
        [TextArea(4, 14)] public string Body = "";

        [Header("Media")]
        // Text = reader page. Voice / Video / Image = the Archive window.
        public MediaType Type = MediaType.Text;

        // used when Type = Voice
        public AudioClip Voice;

        // used when Type = Video (export it with Unity Recorder: H.264 MP4, 1280 x 720)
        public VideoClip Video;

        // used when Type = Image
        public Sprite Picture;

        // the small box under the media: a date, a place, who is speaking
        [TextArea(1, 3)] public string Caption = "";
    }

    public Note[] Notes = new Note[0];

    public Note Get(int number)
    {
        return number >= 1 && Notes != null && number <= Notes.Length ? Notes[number - 1] : null;
    }

    // the "file extension" shown in the menu (FILE_07.WAV)
    public static string Extension(MediaType type)
    {
        switch (type)
        {
            case MediaType.Voice: return ".WAV";
            case MediaType.Video: return ".AVI";
            case MediaType.Image: return ".BMP";
            default: return ".LOG";
        }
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