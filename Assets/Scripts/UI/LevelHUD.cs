using TMPro;
using UnityEngine;

// Updates the HUD timer, attempt counter, and end-of-level finish panel.
public class LevelHUD : MonoBehaviour
{
    public TMP_Text TimerText;
    public TMP_Text AttemptsText;
    public GameObject FinishPanel;
    public TMP_Text FinishTimeText;
    public TMP_Text BestTimeText;

    private int _lastCentis = -1;
    private int _lastAttempts = -1;
    private bool _finishShown;

    private void Start()
    {
        if (FinishPanel != null)
            FinishPanel.SetActive(false);
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        if (level == null) return;

        // Only update the timer text when the displayed centisecond changes
        int centis = (int)(level.LevelTime * 100f);
        if (centis != _lastCentis && TimerText != null)
        {
            _lastCentis = centis;
            TimerText.text = FormatTime(level.LevelTime);
        }

        RespawnManager respawn = RespawnManager.Instance;
        if (respawn != null && respawn.Attempts != _lastAttempts && AttemptsText != null)
        {
            _lastAttempts = respawn.Attempts;
            AttemptsText.text = "Attempt " + _lastAttempts;
        }

        if (level.IsFinished && !level.HoldFinishPanel && !_finishShown)
        {
            _finishShown = true;
            if (FinishPanel != null) FinishPanel.SetActive(true);
            if (FinishTimeText != null) FinishTimeText.text = FormatTime(level.LevelTime);
            if (BestTimeText != null)
                BestTimeText.text = level.IsNewBest ? "NEW BEST!" : "Best " + FormatTime(level.BestTime);
        }
    }

    private static string FormatTime(float seconds)
    {
        int totalCentis = Mathf.Max(0, (int)(seconds * 100f));
        int mins = totalCentis / 6000;
        int secs = (totalCentis / 100) % 60;
        int centis = totalCentis % 100;
        return $"{mins}:{secs:00}.{centis:00}";
    }
}