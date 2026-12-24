using UnityEngine;
using UnityEngine.SceneManagement;

// Boot: the first scene of the game (build index 0). It only has a camera that clears to black, so the Unity splash
// screen ends on black, like the splash itself. Then it picks the first real scene:
//   no save   -> the tutorial (it starts on the cube of the splash),
//   a save    -> the title screen.
//   WEB BUILD -> always the tutorial (Web Always Starts In Tutorial), save or not. The save is kept: a player who already
//                finished the tutorial finds the portal to the hub on the left (TutorialShortcut).
// "A save" = the same test as the CONTINUE button of the main menu (MainMenu.HasSave).
public class Boot : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    [Tooltip("Loaded when there is no save: the first time the game is played.")]
    public string NewGameSceneName = "W0_Tutorial";

    [Tooltip("Loaded when a save exists: the HUB, which opens on its title screen (TitleScreen).")]
    public string TitleSceneName = "HUB";

    [Header("Web build (browser)")]
    [Tooltip("On = in a browser the game always opens on the cube intro, even with a save. PC builds ignore this.")]
    public bool WebAlwaysStartsInTutorial = true;

    [Tooltip("EDITOR ONLY. On = pressing Play in this scene behaves like the web build. Never used in any build.")]
    public bool TestWebInEditor = false;

    // same key as MainMenu (written by NEW GAME)
    private const string StartedKey = "Save_Started";

    private void Start()
    {
        bool title = HasSave() && !(WebAlwaysStartsInTutorial && IsWeb());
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

    private bool IsWeb()
    {
#if UNITY_EDITOR
        return TestWebInEditor;
#else
        return Application.platform == RuntimePlatform.WebGLPlayer;
#endif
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