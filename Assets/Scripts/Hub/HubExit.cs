using UnityEngine;
using UnityEngine.SceneManagement;

// "Exit to hub" for a pause menu button: Button > On Click > this object > HubExit.GoToHub
public class HubExit : MonoBehaviour
{
    public string HubScene = "HUB";

    public void GoToHub()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(HubScene);
    }
}
