using UnityEngine;
using UnityEngine.SceneManagement;

// "Exit to hub" for a pause menu button: Button > On Click > this object > HubExit.GoToHub
public class HubExit : MonoBehaviour
{
    public string HubScene = "HUB";

    public void GoToHub()
    {
        // the music fades out (0.15 s, the game stays paused), then the game unpauses and the hub loads
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(HubScene, true);
    }
}
