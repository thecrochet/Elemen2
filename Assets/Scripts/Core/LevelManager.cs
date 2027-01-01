using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// One per level scene. It owns the level clock, detects the finish and loads the next level.
//
// The clock follows the same "save" idea as checkpoints (IResettable):
//   - it only counts from the first input after each respawn
//   - when you die, the time goes back to what it was at the last checkpoint (0 at the start)
// So the final time is the time of your uninterrupted route: no time is lost to deaths,
// and every faster route shows up directly in the number.
//
// Time Orbs call AddTimeBonus(): a bonus takes seconds off the clock, a malus adds some. It is part of the clock,
// so it rewinds with it: an orb taken after the last checkpoint is undone on death.
public class LevelManager : MonoBehaviour, IResettable
{
    // other scripts (LevelGoal, LevelHUD) find the manager through this
    public static LevelManager Instance { get; private set; }

    // ------------------------------------------------------------------
    // SETTINGS
    // ------------------------------------------------------------------
    public CC_ELEMENTO Player;

    // The same Move and Jump actions as the character. They only start the clock.
    public InputActionReference MoveAction;
    public InputActionReference JumpAction;

    // true  = the clock starts on the first input after a respawn (recommended)
    // false = the clock runs as soon as the level (or the respawn) starts
    public bool StartOnFirstInput = true;

    // Seconds between the finish and the next level, so the player can read his time
    [Min(0f)] public float NextLevelDelay = 1.5f;

    // Name of the next scene. Empty = the next scene in the Build Settings list.
    public string NextSceneName = "";

    // ------------------------------------------------------------------
    // POWER CARD CHARGE. Only used by the Power Card (the first time a power portal is crossed).
    // Charge % = levels before this one in the world / levels in the world (level 11 of 20 = 50 %).
    // ------------------------------------------------------------------
    [Header("Power Card charge")]
    [Tooltip("Number of this level inside its world (1 = first level). 0 = not set: the card shows its Min Charge.")]
    [Min(0)] public int LevelNumberInWorld = 0;

    [Tooltip("How many levels this world has (20 by default).")]
    [Min(1)] public int LevelsInWorld = 20;

    // ------------------------------------------------------------------
    // STARS (time only, 0 to 3). Tune the three limits per level after playtests.
    // ------------------------------------------------------------------
    // false = no stars in this level (tutorial): nothing is saved, the HUD hides the star icons
    public bool EnableStars = true;

    // finish in this time or less = 3 stars (the fastest route, secret roads included)
    [Min(0f)] public float ThreeStarTime = 7f;

    // 2 stars
    [Min(0f)] public float TwoStarTime = 12f;

    // 1 star. Slower than this = 0 stars (the level is still finished).
    [Min(0f)] public float OneStarTime = 30f;

    // ------------------------------------------------------------------
    // END CARD
    // ------------------------------------------------------------------
    [Header("End Card")]
    [Tooltip("On: the finish opens the End Card (LevelEndCard) and waits for the player's choice. " +
             "Off: the old behaviour, the next scene loads by itself after Next Level Delay (the Tutorial).")]
    public bool ShowEndCard = true;

    // ------------------------------------------------------------------
    // INFO FOR THE HUD
    // ------------------------------------------------------------------
    public float LevelTime { get; private set; }
    public bool IsFinished { get; private set; }
    public bool IsNewBest { get; private set; }

    // true = the HUD must NOT show the finish panel yet (the exit animation is playing)
    public bool HoldFinishPanel { get; set; }

    // true while the clock counts (moving platforms only move while this is true)
    public bool IsClockRunning => _clockRunning;

    // best finished time of this level (-1 = never finished)
    public float BestTime { get; private set; } = -1f;

    // stars of this run (0 to 3, always 0 while EnableStars is off)
    public int Stars { get; private set; }

    // the best star count saved for this level (before this run is counted)
    public int SavedStars { get; private set; }

    // true if this run earned more stars than any run before
    public bool IsNewStarRecord { get; private set; }

    // the best time saved BEFORE this run (-1 = first finish). Set at the finish, for the End Card.
    public float PreviousBestTime { get; private set; } = -1f;

    // the best Core count saved BEFORE this run. Set at the finish, for the End Card ("already lit" chips).
    public int PreviousSavedStars { get; private set; }

    // ------------------------------------------------------------------
    // TIME BONUS (Time Orbs)
    // ------------------------------------------------------------------
    // Net seconds GIVEN to the player by Time Orbs during this run (bonus minus malus).
    // It rewinds with the clock after a death.
    public float TotalTimeBonus { get; private set; }

    // Called each time an orb changes the clock: (seconds given to the player, negative for a malus;
    // world position of the orb; color of the orb). The HUD listens to it for the fly-in, the glow and the "+0.5" popup.
    public static event System.Action<float, Vector3, Color> TimeBonusGained;

    // The level is finished (its time and its chips are saved). For the trials (TrialRun).
    // Diamonds and atoms save themselves one frame later.
    public static event System.Action<LevelManager> LevelFinished;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // The Debug Menu (F1): a cheat was used since this scene was loaded
    public static bool DebugCheated { get; set; }

    // false = a cheat was used: no time, no chips, no trial and no race record is saved
    public static bool MaySaveRecords => !DebugCheated;
#else
    public static bool MaySaveRecords => true;
#endif

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private bool _clockRunning;
    private float _startTime;       // Time.time minus the time already on the clock
    private float _committedTime;   // the "save": the clock value at the last checkpoint
    private float _committedBonus;  // the "save": the Time Orb bonus at the last checkpoint
    private float _loadTime;        // when to load the next level
    private bool _loading;

    // each level keeps its own best time, named after its scene
    private string BestTimeKey => "BestTime_" + SceneManager.GetActiveScene().name;

    private static string StarsKey(string sceneName)
    {
        return "Stars_" + sceneName;
    }

    // keep the limits in order while you edit them in the Inspector
    private void OnValidate()
    {
        if (TwoStarTime < ThreeStarTime) TwoStarTime = ThreeStarTime;
        if (OneStarTime < TwoStarTime) OneStarTime = TwoStarTime;
    }

    // 0 to 3 stars for a finish time. It compares the hundredths the HUD shows, so a time that reads
    // 7.00 earns the same stars as a limit of 7.00.
    public int GetStarsForTime(float time)
    {
        int centis = (int)(time * 100f);

        if (centis <= Mathf.RoundToInt(ThreeStarTime * 100f)) return 3;
        if (centis <= Mathf.RoundToInt(TwoStarTime * 100f)) return 2;
        if (centis <= Mathf.RoundToInt(OneStarTime * 100f)) return 1;
        return 0;
    }

    // The time limit for the next star up (0 stars -> the 1 star limit, 1 -> 2, 2 -> 3). False at 3 stars.
    public bool TryGetNextStarTime(int stars, out float time)
    {
        switch (stars)
        {
            case 0: time = OneStarTime; return true;
            case 1: time = TwoStarTime; return true;
            case 2: time = ThreeStarTime; return true;
            default: time = 0f; return false;
        }
    }

    // best saved star count of any level (0 if never finished). For the hub's level portals.
    public static int GetSavedStars(string sceneName)
    {
        return SaveFile.GetInt(StarsKey(sceneName), 0);
    }

    // all saved stars added up over the scenes in the Build Settings (for the hub star counter and world gates)
    public static int GetTotalSavedStars()
    {
        int total = 0;
        int count = SceneManager.sceneCountInBuildSettings;

        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(path);
            total += GetSavedStars(sceneName);
        }

        return total;
    }

    // Awake runs before every Start, so the Instance is ready for the HUD and the goal
    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);

        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        BestTime = SaveFile.GetFloat(BestTimeKey, -1f);
        SavedStars = GetSavedStars(SceneManager.GetActiveScene().name);

        // Register also saves the starting state (time 0) right away
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void Update()
    {
        // menu open (time frozen): moving the stick in the menu must not start the level clock
        if (Time.timeScale == 0f) return;

        if (IsFinished)
        {
            // the time is frozen, we just wait a moment and move on
            // (with the End Card, nothing loads by itself: the card calls LoadNext, RestartLevel or LoadScene)
            if (!ShowEndCard && Time.time >= _loadTime)
                LoadNextLevel();
            return;
        }

        if (!_clockRunning)
        {
            // waiting for the player to start moving
            if (StartOnFirstInput && !HasStartInput())
                return;

            _clockRunning = true;

            // continue from the time on the clock (0 at the start, or the checkpoint time)
            _startTime = Time.time - LevelTime;
        }

        LevelTime = Time.time - _startTime;
    }

    // true on the frame the player first moves or jumps
    private bool HasStartInput()
    {
        if (JumpAction != null && JumpAction.action.WasPressedThisFrame())
            return true;

        if (MoveAction != null && MoveAction.action.ReadValue<Vector2>().sqrMagnitude > 0.01f)
            return true;

        return false;
    }

    // Called by LevelGoal when the player touches the finish.
    // Returns true only the first time (so the goal can play its effect once).
    public bool CompleteLevel()
    {
        if (IsFinished) return false;

        // a player who just died can't finish
        if (Player.CurrentState == CharacterState.Dead) return false;

        IsFinished = true;
        _clockRunning = false;   // LevelTime stays frozen at its last value

        // best time: keep the faster one
        // (Free mode, set by the LevelLoadout: nothing is ranked, so no best time and no stars are saved)
        bool ranked = LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;

        float previousBest = SaveFile.GetFloat(BestTimeKey, -1f);
        PreviousBestTime = previousBest;
        PreviousSavedStars = SaveFile.GetInt(StarsKey(SceneManager.GetActiveScene().name), 0);
        IsNewBest = ranked && (previousBest < 0f || LevelTime < previousBest);

        if (IsNewBest)
        {
            if (MaySaveRecords)
            {
                SaveFile.SetFloat(BestTimeKey, LevelTime);
                SaveFile.Save();
            }
            BestTime = LevelTime;
        }
        else
        {
            BestTime = previousBest;
        }

        // stars: only the best count is kept
        if (EnableStars && ranked)
        {
            Stars = GetStarsForTime(LevelTime);
            string starsKey = StarsKey(SceneManager.GetActiveScene().name);
            int savedStars = SaveFile.GetInt(starsKey, 0);
            IsNewStarRecord = Stars > savedStars;

            if (IsNewStarRecord)
            {
                if (MaySaveRecords)
                {
                    SaveFile.SetInt(starsKey, Stars);
                    SaveFile.Save();
                }
                SavedStars = Stars;
            }
            else
            {
                SavedStars = savedStars;
            }
        }

        // no more deaths or respawns, and the character stops
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Lock();

        Player.Finish();

        _loadTime = Time.time + NextLevelDelay;
        LevelFinished?.Invoke(this);
        return true;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // The Debug Menu (F1) > Finish now: the level ends at once, with the time that gives this many chips (0 to 3).
    // The end card opens as after a real finish, but this time and these chips are not saved.
    public bool DebugFinish(int chips)
    {
        if (IsFinished || Player == null || Player.CurrentState == CharacterState.Dead) return false;

        DebugCheated = true;
        LevelTime = chips >= 3 ? ThreeStarTime : chips == 2 ? TwoStarTime : chips == 1 ? OneStarTime : OneStarTime + 1f;
        return CompleteLevel();
    }
#endif

    // Called by TimeOrb. Positive seconds = a bonus for the player: taken OFF the clock (never below 0).
    // Negative seconds = a malus: ADDED to the clock. The clock keeps running smoothly from the new value.
    // "hudColor" is the color of the orb, for the HUD feedback.
    public void AddTimeBonus(float seconds, Vector3 worldPosition, Color hudColor)
    {
        if (IsFinished || seconds == 0f) return;

        float before = LevelTime;
        LevelTime = Mathf.Max(0f, LevelTime - seconds);
        float given = before - LevelTime;   // what the player really got (negative for a malus)

        // the running clock is "Time.time - _startTime", so moving the start forward moves the clock back
        _startTime += given;
        TotalTimeBonus += given;

        if (given != 0f)
            TimeBonusGained?.Invoke(given, worldPosition, hudColor);
    }

    // The exit animation asks for more time before the next level loads (it never shortens the delay)
    public void DelayNextLevel(float secondsFromNow)
    {
        _loadTime = Mathf.Max(_loadTime, Time.time + secondsFromNow);
    }

    // ------------------------------------------------------------------
    // END CARD CHOICES (the card freezes the time, so each one starts the time again first)
    // ------------------------------------------------------------------
    // NEXT LEVEL: NextSceneName, or the next scene in the Build Settings (a boss level sets NextSceneName = "HUB")
    // (the time starts again right before the load: the card stays frozen during the short music fade)
    public void LoadNext()
    {
        LoadNextLevel();
    }

    // RESTART: the same level again from the very beginning
    public void RestartLevel()
    {
        LoadScene(SceneManager.GetActiveScene().name);
    }

    // BACK TO HUB, SAVE & RETURN TO MENU...
    public void LoadScene(string sceneName)
    {
        if (_loading || string.IsNullOrEmpty(sceneName)) return;
        _loading = true;
        // the music fades out (0.15 s, the card stays frozen), then the time starts again and the scene loads
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(sceneName, true);
    }

    private void LoadNextLevel()
    {
        // Update runs every frame, so make sure we only start loading once
        if (_loading) return;
        _loading = true;

        // LoadSceneWithFade: the music fades out (0.15 s), then Time.timeScale = 1 and the scene loads (no click)
        if (!string.IsNullOrEmpty(NextSceneName))
        {
            Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(NextSceneName, true);
            return;
        }

        int next = SceneManager.GetActiveScene().buildIndex + 1;

        // after the last level, go back to the first scene (a hub or menu later)
        if (next >= SceneManager.sceneCountInBuildSettings)
            next = 0;

        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(next, true);
    }

    // ------------------------------------------------------------------
    // IResettable: SAVE / LOAD, like pickups and breakable blocks
    // ------------------------------------------------------------------
    // SAVE: at the level start and at each checkpoint
    public void CommitState()
    {
        _committedTime = LevelTime;
        _committedBonus = TotalTimeBonus;
    }

    // LOAD: after a death, the clock goes back to the saved time and waits for the first input
    public void ResetObject()
    {
        if (IsFinished) return;

        LevelTime = _committedTime;
        TotalTimeBonus = _committedBonus;
        _clockRunning = false;
    }
}
