using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Controls the pause overlay, Time.timeScale, audio pausing, and cursor visibility.
public class PauseMenu : MonoBehaviour
{
    public GameObject PausePanel;
    public Button ResumeButton;
    public InputActionReference PauseAction;

    public bool IsPaused { get; private set; }

    private bool _resuming;
    private CursorLockMode _prevLock;
    private bool _prevVisible;

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (PausePanel != null) PausePanel.SetActive(false);
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    private void Update()
    {
        bool pressed = PauseAction != null
            ? PauseAction.action.WasPressedThisFrame()
            : (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
              (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (!pressed) return;
        if (IsPaused) Resume();
        else Pause();
    }

    // Wait until LateUpdate to restore timeScale so the unpause input doesn't leak into gameplay
    private void LateUpdate()
    {
        if (!_resuming) return;
        _resuming = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    public void Pause()
    {
        if (IsPaused || _resuming) return;
        if (LevelManager.Instance != null && LevelManager.Instance.IsFinished) return;

        IsPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        _prevLock = Cursor.lockState;
        _prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (PausePanel != null) PausePanel.SetActive(true);
        if (ResumeButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(ResumeButton.gameObject);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        _resuming = true;
        if (PausePanel != null) PausePanel.SetActive(false);
        Cursor.lockState = _prevLock;
        Cursor.visible = _prevVisible;
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}