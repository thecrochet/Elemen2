using UnityEngine;
using UnityEngine.SceneManagement;

// Boot: the first scene of the game (build index 0). It only has a camera that clears to black, so the Unity splash
// screen ends on black, like the splash itself. Then it picks the first real scene:
//   no finished tutorial in any of the 3 files -> the tutorial (it starts on the cube of the splash), in the last file used
//                (file 1 the first time: nothing is asked),
//   one or more -> the title screen, where the player picks a file.
//   WEB BUILD -> always the tutorial (Web Always Starts In Tutorial), save or not, in the last file used. The save is kept: a player who already
//                finished the tutorial finds the portal to the hub on the left (TutorialShortcut).
public class Boot : MonoBehaviour
{
    [Header("Scenes (must be in the Build Settings)")]
    [Tooltip("Loaded when no save file has finished the tutorial: the first time the game is played.")]
    public string NewGameSceneName = "W0_Tutorial";

    [Tooltip("Loaded when a save file has finished the tutorial: the HUB, which opens on its title screen (TitleScreen).")]
    public string TitleSceneName = "HUB";

    [Header("Web build (browser)")]
    [Tooltip("On = in a browser the game always opens on the cube intro, even with a save. PC builds ignore this.")]
    public bool WebAlwaysStartsInTutorial = true;

    [Tooltip("EDITOR ONLY. On = pressing Play in this scene behaves like the web build. Never used in any build.")]
    public bool TestWebInEditor = false;

    private void Start()
    {
        bool title = SaveFile.AnyTutorialDone() && !(WebAlwaysStartsInTutorial && IsWeb());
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
}
