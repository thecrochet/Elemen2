using UnityEngine;
using UnityEngine.SceneManagement;

// Remembers which scene you just left, so the hub knows which world you come back from.
// Nothing to add to a scene: it starts by itself.
// A cutscene between a level and the hub calls ReportNextLeaveAs("W1_L16_BOOS"),
// so the hub still sees the level instead of the cutscene scene.
public static class HubMemory
{
    public static string LastScene { get; private set; } = "";

    private static string _reportAs = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        LastScene = "";
        _reportAs = "";
        SceneManager.sceneUnloaded -= Remember;
        SceneManager.sceneUnloaded += Remember;
    }

    // The next scene that closes is remembered under this name instead (used once)
    public static void ReportNextLeaveAs(string sceneName)
    {
        _reportAs = sceneName ?? "";
    }

    private static void Remember(Scene scene)
    {
        if (!string.IsNullOrEmpty(_reportAs))
        {
            LastScene = _reportAs;
            _reportAs = "";
            return;
        }

        LastScene = scene.name;
    }
}