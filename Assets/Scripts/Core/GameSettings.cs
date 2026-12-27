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

    // the strength of the gamepad vibration, 0 = off (see GamepadRumble)
    public static int Vibration
    {
        get => PlayerPrefs.GetInt("Opt_Vibration", MaxVolume);
        set => PlayerPrefs.SetInt("Opt_Vibration", Mathf.Clamp(value, 0, MaxVolume));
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

    // The gameplay camera shake: 0 = off, 10 = full (see CameraShake)
    public const int MaxCameraShake = 10;

    public static int CameraShake
    {
        get => PlayerPrefs.GetInt("Opt_CameraShake", MaxCameraShake);
        set => PlayerPrefs.SetInt("Opt_CameraShake", Mathf.Clamp(value, 0, MaxCameraShake));
    }

    // ------------------------------------------------------------------
    // FULLSCREEN (used by the title menu and the pause menu)
    // ------------------------------------------------------------------
    // The window takes this part of the monitor's height when fullscreen is OFF
    private const float WindowedPart = 0.75f;

    // Desktop build: ON = borderless at the monitor's own size, OFF = a centered 16:9 window.
    // Web build: the browser decides (it only accepts it right after a click or a key).
    // Editor: Unity ignores fullscreen, so nothing happens there.
    // Unity remembers the choice by itself for the next launch.
    public static void SetFullscreen(bool on)
    {
#if UNITY_EDITOR
        // nothing to do: the Game view has no fullscreen
#elif UNITY_STANDALONE
        int screenWidth = Display.main.systemWidth;
        int screenHeight = Display.main.systemHeight;

        if (on)
        {
            Screen.SetResolution(screenWidth, screenHeight, FullScreenMode.FullScreenWindow);
            return;
        }

        int height = Mathf.RoundToInt(screenHeight * WindowedPart);
        int width = Mathf.Min(Mathf.RoundToInt(height * 16f / 9f), Mathf.RoundToInt(screenWidth * 0.9f));
        Screen.SetResolution(width, height, FullScreenMode.Windowed);
#else
        Screen.fullScreen = on;
#endif
    }

    // The text of the FULLSCREEN row. In the Editor it says why nothing moves.
    public static string FullscreenLabel(bool on)
    {
#if UNITY_EDITOR
        return "FULLSCREEN   [BUILD ONLY]";
#else
        return "FULLSCREEN   " + (on ? "ON" : "OFF");
#endif
    }

    // the master volume is applied as soon as the game starts, even without the menu
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyMaster()
    {
        AudioListener.volume = Master / (float)MaxVolume;
    }
}