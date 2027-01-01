using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Small differences of the browser version, in one place.
public static class WebBuild
{
    public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

    // Quitting means nothing in a browser: Application.Quit only freezes the page. The player closes the tab.
    // Call it AFTER the menu has prepared its buttons. PC builds and the Editor keep the button.
    public static void HideQuit(Button quit)
    {
        if (IsWeb && quit != null) quit.gameObject.SetActive(false);
    }

    // The browser only accepts fullscreen right after a click or a key, never from a gamepad press, so the row
    // could only fail. In a browser the web page handles it (the EKA_FullWindow template goes fullscreen on the
    // first click). PC builds and the Editor keep the row.
    public static void HideFullscreen(Button fullscreen)
    {
        if (IsWeb && fullscreen != null) fullscreen.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    // PAUSING THE WORLD'S SOUNDS
    // ------------------------------------------------------------------
    // AudioListener.pause freezes AudioSettings.dspTime, and the web music (computed in pieces, see WebMusicStreamer)
    // schedules its pieces with that clock: with the listener paused, the music ran dry behind the pause menu and
    // came back late. So while that music plays, the world's sounds are paused one by one instead, and the clock runs.
    // PC builds, the baked web music and the Editor (unless Test Web Streaming In Editor is on): AudioListener.pause, as before.
    // Every menu pauses and unpauses through here, never with AudioListener.pause directly.

    // true while ElementoMusicEngine computes its music in pieces (set by the engine)
    public static bool KeepAudioClock;

    private static readonly List<AudioSource> s_Held = new List<AudioSource>();
    private static bool s_Holding;

    // true while the menus have paused the world's sounds, whichever way (read this, not AudioListener.pause)
    public static bool WorldAudioPaused => AudioListener.pause || s_Holding;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        KeepAudioClock = false;
        s_Held.Clear();
        s_Holding = false;
    }

    public static void PauseWorldAudio(bool pause)
    {
        if (!KeepAudioClock && !s_Holding)
        {
            AudioListener.pause = pause;
            return;
        }

        AudioListener.pause = false;   // never frozen while the pieces play

        if (pause)
        {
            if (s_Holding) return;
            s_Holding = true;
            s_Held.Clear();

            // only when the game pauses, not every frame
            AudioSource[] all = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                AudioSource source = all[i];
                if (source.isPlaying && !source.ignoreListenerPause)   // the menu sounds and the music keep playing
                {
                    source.Pause();
                    s_Held.Add(source);
                }
            }
        }
        else
        {
            if (!s_Holding) return;
            s_Holding = false;

            for (int i = 0; i < s_Held.Count; i++)
            {
                if (s_Held[i] != null) s_Held[i].UnPause();
            }
            s_Held.Clear();
        }
    }
}