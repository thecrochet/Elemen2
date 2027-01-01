using UnityEngine;
using UnityEngine.SceneManagement;

// "Without dying": what happens in the levels, for the trials STABLE, CHAIN REACTION, COLD BLOODED and HALF-LIFE.
// Not a component: nothing to place in a scene. It lives in memory, so it survives a scene that loads again.
//
// A TRY starts when a level opens. A death or the restart button spoils it. The scene loads say the rest:
//   the same level, not finished          = RESTART in the pause menu : still the same try, spoiled
//   the same level, after its finish      = RESTART on the end card   : a new try
//   another level, right after a finish   = NEXT LEVEL                : a new try
//   anything else (hub, title, film...)   = the try is over, and the chain is broken
//
// THE CHAIN is only in memory: closing the game in the middle of a level loses it. (Its win is saved at the finish.)
// Only ranked levels count: not the tutorial, not Free mode. The hub and its races have no LevelManager.
public static class TrialRun
{
    private const string DeathsKey = "Trial_Deaths";
    private const string CleanKey = "Trial_Clean_";

    // A death only changes a number in memory (no write on the disk, the retry stays instant), except every 10th one:
    // a browser tab that closes does not always save.
    private const int DeathsPerSave = 10;

    private static string s_scene;        // the level of this try (null = not in a ranked level)
    private static bool s_finished;
    private static string s_chainScene;   // the last level counted in the chain
    private static bool s_deathsToSave;

    public static bool Spoiled { get; private set; }
    public static int Chain { get; private set; }

    public static int Deaths => SaveFile.GetInt(DeathsKey, 0);
    public static bool IsClean(string scene) => SaveFile.GetInt(CleanKey + scene, 0) == 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        s_scene = s_chainScene = null;
        s_finished = s_deathsToSave = false;
        Spoiled = false;
        Chain = 0;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        RespawnManager.PlayerKilled -= OnKilled;
        RespawnManager.PlayerKilled += OnKilled;
        RespawnManager.RestartPressed -= OnRestart;
        RespawnManager.RestartPressed += OnRestart;
        LevelManager.LevelFinished -= OnFinished;
        LevelManager.LevelFinished += OnFinished;
    }

    public static bool IsRanked(LevelManager level)
    {
        if (level == null || !level.EnableStars) return false;
        if (!LevelManager.MaySaveRecords) return false;   // a cheat of the Debug Menu was used
        return LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;
    }

    // a trailer replay plays the level by itself: nothing it does counts
    internal static bool IsReplay
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return Elemento.TrailerTools.TrailerSaveGuard.IsActive;
#else
            return false;
#endif
        }
    }

    // Runs after the Awake of the new scene: its LevelManager is there
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        // nothing is written while the title is shown (it writes the file itself when another one is chosen)
        if (s_deathsToSave && TitleScreen.Current == null)
        {
            s_deathsToSave = false;
            SaveFile.Save();
        }

        bool finished = s_finished;
        string before = s_scene;
        s_finished = false;
        s_scene = IsRanked(LevelManager.Instance) ? scene.name : null;

        if (s_scene == null)
        {
            Spoiled = false;
            Chain = 0;
            return;
        }

        if (before == s_scene && !finished)
        {
            Spoil();
            return;
        }

        Spoiled = false;
        if (!finished) Chain = 0;   // it does not come from an end card
    }

    private static void Spoil()
    {
        Spoiled = true;
        Chain = 0;
    }

    private static void OnRestart()
    {
        if (IsRanked(LevelManager.Instance)) Spoil();
    }

    private static void OnKilled()
    {
        if (!IsRanked(LevelManager.Instance)) return;
        Spoil();
        if (IsReplay) return;

        int deaths = Deaths + 1;
        SaveFile.SetInt(DeathsKey, deaths);
        s_deathsToSave = deaths % DeathsPerSave != 0;
        if (!s_deathsToSave) SaveFile.Save();
    }

    private static void OnFinished(LevelManager level)
    {
        if (!IsRanked(level)) return;
        s_finished = true;
        if (Spoiled || IsReplay) return;

        string scene = SceneManager.GetActiveScene().name;
        SaveFile.SetInt(CleanKey + scene, 1);

        // a replay of the level just counted does not add to the chain
        if (Chain == 0 || s_chainScene != scene)
        {
            Chain++;
            s_chainScene = scene;
            Trials.WinChains(Chain);
        }
        SaveFile.Save();
    }

    // Testing only
    internal static void Forget(WorldData[] worlds)
    {
        Chain = 0;
        s_deathsToSave = false;
        SaveFile.DeleteKey(DeathsKey);
        foreach (WorldData world in worlds)
        {
            if (world == null) continue;
            for (int i = 0; i < world.LevelCount; i++) SaveFile.DeleteKey(CleanKey + world.SceneName(i));
        }
    }
}
