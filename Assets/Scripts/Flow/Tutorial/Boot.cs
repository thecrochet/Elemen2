using UnityEngine;
using UnityEngine.SceneManagement;

// Boot: the first scene of the game (build index 0). It only has a camera that clears to black, so the Unity splash
// screen ends on black, like the splash itself. Then it picks the first real scene:
//   no save   -> the tutorial (it starts on the cube of the splash),
//   a save    -> the title screen.
// "A save" = the same test as the CONTINUE button of the main menu (MainMenu.HasSave).
public class Boot : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    [Tooltip("Loaded when there is no save: the first time the game is played.")]
    public string NewGameSceneName = "W0_Tutorial";

    [Tooltip("Loaded when a save exists: the HUB, which opens on its title screen (TitleScreen).")]
    public string TitleSceneName = "HUB";

    // same key as MainMenu (written by NEW GAME)
    private const string StartedKey = "Save_Started";

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        bool title = false;
#else
        bool title = HasSave();
#endif
        string scene = title ? TitleSceneName : NewGameSceneName;

        if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogWarning("Boot: the scene '" + scene + "' is not in the Build Settings.", this);
            return;
        }

        // the title screen of the hub only shows when it is asked for (coming back from a level opens the hub directly)
        if (title) TitleScreen.RequestTitle(false);

        SceneManager.LoadScene(scene);
    }

    // Something to continue: a started game, a power, a recovered note, or a best time in any scene of the build
    public static bool HasSave()
    {
        if (PlayerPrefs.GetInt(StartedKey, 0) == 1) return true;
        if (PowerSave.Mask != 0) return true;
        if (NoteLibrary.RecoveredCount() > 0) return true;

        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (PlayerPrefs.HasKey("BestTime_" + name)) return true;
        }

        return false;
    }
}