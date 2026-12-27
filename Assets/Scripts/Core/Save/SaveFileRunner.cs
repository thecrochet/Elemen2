using UnityEngine;

// Writes the save at the end of a frame where a script asked for it (SaveFile.Save), and when the game closes.
// Nothing to add to a scene: it creates itself, hidden, and stays for the whole game.
[DefaultExecutionOrder(32000)]
public class SaveFileRunner : MonoBehaviour
{
    public static bool IsAlive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("SaveFileRunner") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<SaveFileRunner>();
    }

    private void Awake()
    {
        IsAlive = true;
    }

    private void LateUpdate()
    {
        SaveFile.WriteIfAsked();
    }

    // the browser tab is hidden, or the PC goes to sleep
    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveFile.SaveNow();
    }

    private void OnApplicationQuit()
    {
        IsAlive = false;   // a script that saves after this is written at once
        SaveFile.SaveNow();
    }

    private void OnDestroy()
    {
        IsAlive = false;
    }
}
