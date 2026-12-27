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
}
