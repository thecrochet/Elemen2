using UnityEngine;
using UnityEngine.SceneManagement;

// Remembers which scene you just left, so the hub knows which world you come back from.
// Nothing to add to a scene: it starts by itself.
public static class HubMemory
{
    public static string LastScene { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        LastScene = "";
        SceneManager.sceneUnloaded -= Remember;
        SceneManager.sceneUnloaded += Remember;
    }

    private static void Remember(Scene scene)
    {
        LastScene = scene.name;
    }
}
