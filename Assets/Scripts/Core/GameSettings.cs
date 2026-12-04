using UnityEngine;

// The player's options, saved on this computer. The menu changes them, other scripts only read them.
public static class GameSettings
{
    public const int MaxVolume = 10;   // volumes go from 0 to 10

    public static int Master
    {
        get => PlayerPrefs.GetInt("Opt_Master", MaxVolume);
        set
        {
            PlayerPrefs.SetInt("Opt_Master", Mathf.Clamp(value, 0, MaxVolume));
            ApplyMaster();
        }
    }

    public static int SfxVolume
    {
        get => PlayerPrefs.GetInt("Opt_Sfx", MaxVolume);
        set => PlayerPrefs.SetInt("Opt_Sfx", Mathf.Clamp(value, 0, MaxVolume));
    }

    public static int Music
    {
        get => PlayerPrefs.GetInt("Opt_Music", MaxVolume);
        set => PlayerPrefs.SetInt("Opt_Music", Mathf.Clamp(value, 0, MaxVolume));
    }

    public static bool ShowTimer
    {
        get => PlayerPrefs.GetInt("Opt_Timer", 1) == 1;
        set => PlayerPrefs.SetInt("Opt_Timer", value ? 1 : 0);
    }

    public static bool Flashes
    {
        get => PlayerPrefs.GetInt("Opt_Flashes", 1) == 1;
        set => PlayerPrefs.SetInt("Opt_Flashes", value ? 1 : 0);
    }

    // the master volume is applied as soon as the game starts, even without the menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyMaster()
    {
        AudioListener.volume = Master / (float)MaxVolume;
    }
}
