using UnityEngine;
using UnityEngine.SceneManagement;

// Tracks the level timer, saves best time to PlayerPrefs, and handles loading the next scene.
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    public string NextSceneName;
    public float FinishDelay = 1.5f;

    public float LevelTime { get; private set; }
    public float BestTime { get; private set; }
    public bool IsClockRunning { get; private set; }
    public bool IsFinished { get; private set; }
    public bool IsNewBest { get; private set; }
    // Used by LevelExitSequence to hold the finish UI until the exit animation ends
    public bool HoldFinishPanel { get; set; }

    private string _bestTimeKey;
    private float _loadNextTime = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _bestTimeKey = "BestTime_" + SceneManager.GetActiveScene().name;
        BestTime = PlayerPrefs.GetFloat(_bestTimeKey, 0f);
    }

    private void Start()
    {
        IsClockRunning = true;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (IsClockRunning)
            LevelTime += Time.deltaTime;

        if (_loadNextTime > 0f && Time.time >= _loadNextTime)
        {
            _loadNextTime = -1f;
            if (!string.IsNullOrEmpty(NextSceneName))
                SceneManager.LoadScene(NextSceneName);
        }
    }

    public void OnPlayerDeath()
    {
        IsClockRunning = false;
    }

    public void OnPlayerRespawn()
    {
        if (!IsFinished)
            IsClockRunning = true;
    }

    public void CompleteLevel()
    {
        if (IsFinished) return;

        IsFinished = true;
        IsClockRunning = false;

        // Save best time on first clear or if this run beat the record
        if (BestTime <= 0f || LevelTime < BestTime)
        {
            BestTime = LevelTime;
            IsNewBest = true;
            PlayerPrefs.SetFloat(_bestTimeKey, BestTime);
            PlayerPrefs.Save();
        }

        Sfx.Play(SfxType.LevelFinish);
        _loadNextTime = Time.time + FinishDelay;
    }

    // Extends the scene load delay without ever shortening it
    public void DelayNextLevel(float seconds)
    {
        if (_loadNextTime > 0f)
            _loadNextTime = Mathf.Max(_loadNextTime, Time.time + seconds);
    }
}