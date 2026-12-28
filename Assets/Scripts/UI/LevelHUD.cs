using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows the level time, the attempt number, the Core Chip pace (top left) and the finish panel.
// Put it on the Canvas and fill the slots. All the texts are optional.
//
// The timer changes many times per second, so it is written into a character array that is
// created ONCE. This makes no garbage (no memory to clean up), which keeps the game smooth.
public class LevelHUD : MonoBehaviour
{
    public TMP_Text TimerText;        // for example "0:12.34", top of the screen
    public TMP_Text AttemptsText;     // for example "Attempt 3"

    public GameObject FinishPanel;    // shown when the level is completed (starts hidden)
    public TMP_Text FinishTimeText;   // your final time
    public TMP_Text BestTimeText;     // "NEW BEST!" or your best time

    [Header("Running timer (Timer Text only)")]
    [Tooltip("On = every digit takes the same width, so the time does not shake while it runs. " +
             "Timer Text must have Rich Text on.")]
    public bool FixedWidthDigits = false;

    [Tooltip("Width of one digit, compared to the font size.")]
    [Range(0.3f, 1f)] public float DigitWidth = 0.58f;

    [Tooltip("On = 00:37.42, Off = 0:37.42.")]
    public bool TwoDigitMinutes = false;

    [Header("Stars (all optional)")]
    // 3 icons next to the timer: all lit at the start, they dim as the clock passes each limit
    public Image[] PaceStarIcons;

    // 3 icons on the finish panel: the stars you earned are lit
    public Image[] FinishStarIcons;

    // for example "2 stars: 12.00 or less" (shows the next star to chase)
    public TMP_Text NextStarTargetText;

    public Color LitStarColor = Color.white;
    public Color DimStarColor = new Color(1f, 1f, 1f, 0.2f);

    [Header("Core Chip (pace, top left)")]
    [Tooltip("The Core Chip triangle of the HUD. The ring arc of the next Core drains with the clock; a lost Core " +
             "kills its chip and disconnects its traces. Built by Elemento > UI > Build Core Chip.")]
    public CoreChipTriangle ChipCore;

    [Tooltip("How fast the ring arcs rewind after a death or a Time Orb (full arcs per second).")]
    [Min(0.1f)] public float ChipRefillSpeed = 4f;

    // created once and reused (16 is more than the 8 characters we ever write)
    private readonly char[] _buffer = new char[16];

    // bigger, because it also holds the tags that give every digit the same width
    private readonly char[] _timerBuffer = new char[128];
    private string _digitOpen = "";
    private string _digitClose = "";

    private int _lastCentis = -1;
    private int _lastAttempts = -1;
    private bool _finishShown;
    private int _paceStars = -1;
    private bool _paceHidden;

    private readonly float[] _chipShown = { 1f, 1f, 1f };   // ring arc per Core: 0 = Core 1 ... 2 = Core 3
    private int _chipCores = -1;
    private int _chipVisible = -1;                          // -1 unknown, 0 hidden, 1 shown
    private bool _hideGameplayHud;

    /// <summary>Hides gameplay HUD readouts (timer, attempts, pace icons) without affecting LevelEndCard.</summary>
    public void SetGameplayHudHidden(bool hidden)
    {
        _hideGameplayHud = hidden;

        if (!hidden) return;

        if (TimerText != null) TimerText.enabled = false;
        if (AttemptsText != null) AttemptsText.enabled = false;

        if (!_paceHidden && PaceStarIcons != null && PaceStarIcons.Length > 0)
        {
            _paceHidden = true;
            SetIconsActive(PaceStarIcons, false);
        }

        if (ChipCore != null && _chipVisible != 0)
        {
            _chipVisible = 0;
            ChipCore.SetVisible(false);
        }
    }

    private void Start()
    {
        if (FixedWidthDigits)
        {
            _digitOpen = "<mspace=" + DigitWidth.ToString("0.###", CultureInfo.InvariantCulture) + "em>";
            _digitClose = "</mspace>";
        }

        if (FinishPanel != null)
            FinishPanel.SetActive(false);
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        if (level == null) return;

        // the player can hide the running timer in the menu options (or during boss reveal)
        if (TimerText != null)
            TimerText.enabled = !_hideGameplayHud && GameSettings.ShowTimer;

        if (AttemptsText != null && _hideGameplayHud)
            AttemptsText.enabled = false;

        // The timer: only rewrite the text when the visible hundredths change
        int centis = (int)(level.LevelTime * 100f);

        if (centis != _lastCentis && TimerText != null)
        {
            _lastCentis = centis;

            int length = WriteRunningTime(centis);
            TimerText.SetCharArray(_timerBuffer, 0, length);
        }

        // The attempt number changes rarely, so a normal string is fine here
        RespawnManager respawn = RespawnManager.Instance;

        if (respawn != null && respawn.Attempts != _lastAttempts && AttemptsText != null)
        {
            _lastAttempts = respawn.Attempts;
            AttemptsText.text = "Attempt " + _lastAttempts;
        }

        UpdatePaceStars(level);
        UpdateChipCore(level);

        // the exit animation asks the HUD to wait (HoldFinishPanel) until the ball has dived into the portal
        // (with ShowEndCard on, the End Card replaces this old small panel)
        if (level.IsFinished && !_finishShown && !level.HoldFinishPanel && !level.ShowEndCard)
            ShowFinish(level);
    }

    private void ShowFinish(LevelManager level)
    {
        _finishShown = true;

        if (FinishPanel != null)
            FinishPanel.SetActive(true);

        if (FinishTimeText != null)
        {
            int length = WriteTime((int)(level.LevelTime * 100f));
            FinishTimeText.SetCharArray(_buffer, 0, length);
        }

        ShowFinishStars(level);

        if (BestTimeText != null)
        {
            if (level.IsNewBest)
            {
                BestTimeText.text = "NEW BEST!";
            }
            else
            {
                // happens once, so one small string is fine
                int length = WriteTime((int)(level.BestTime * 100f));
                BestTimeText.text = "Best " + new string(_buffer, 0, length);
            }
        }
    }

    // Pace stars: the icon colours are only rewritten when the star bracket changes (no per-frame work).
    private void UpdatePaceStars(LevelManager level)
    {
        if (PaceStarIcons == null || PaceStarIcons.Length == 0) return;

        if (!level.EnableStars)
        {
            if (!_paceHidden)
            {
                _paceHidden = true;
                SetIconsActive(PaceStarIcons, false);
            }
            return;
        }

        int stars = level.GetStarsForTime(level.LevelTime);
        if (stars == _paceStars) return;

        // a star was lost (3 to 2, 2 to 1, 1 to 0): a short falling blip. Gaining one back after a respawn is silent.
        if (_paceStars >= 0 && stars < _paceStars)
            Sfx.Play(SfxType.StarLost);

        _paceStars = stars;
        ColorIcons(PaceStarIcons, stars);
    }

    // Core Chip pace: each ring arc drains over its own time window, the chip count follows the clock.
    private void UpdateChipCore(LevelManager level)
    {
        if (ChipCore == null) return;

        // hidden in levels without Cores (tutorial) and once the level is finished
        bool visible = level.EnableStars && !level.IsFinished;
        int visibleState = visible ? 1 : 0;

        if (visibleState != _chipVisible)
        {
            _chipVisible = visibleState;
            ChipCore.SetVisible(visible);
        }

        if (!visible) return;

        float time = level.LevelTime;

        // Core 3 drains from 0 to the 3-Core limit, then Core 2 up to the 2-Core limit, then Core 1
        DrainArc(2, 1f - Passed(0f, level.ThreeStarTime, time));
        DrainArc(1, 1f - Passed(level.ThreeStarTime, level.TwoStarTime, time));
        DrainArc(0, 1f - Passed(level.TwoStarTime, level.OneStarTime, time));

        int cores = level.GetStarsForTime(time);
        if (cores == _chipCores) return;

        // a Core lost: short falling blip (getting one back after a death or a Time Orb is silent).
        // When old pace icons are still in use, UpdatePaceStars already played it.
        bool lost = _chipCores >= 0 && cores < _chipCores;
        bool iconsPlayed = PaceStarIcons != null && PaceStarIcons.Length > 0;
        if (lost && !iconsPlayed)
            Sfx.Play(SfxType.StarLost);

        // first frame: snap. After that: animate (chip dies, traces disconnect, ring changes color)
        ChipCore.SetCores(cores, _chipCores >= 0);
        _chipCores = cores;
    }

    private void DrainArc(int index, float target)
    {
        // draining follows the clock exactly, refilling is a quick rewind
        _chipShown[index] = target < _chipShown[index]
            ? target
            : Mathf.MoveTowards(_chipShown[index], target, ChipRefillSpeed * Time.unscaledDeltaTime);

        ChipCore.SetChipFill(index, _chipShown[index]);
    }

    // 0 = this time window has not started, 1 = it is over
    private static float Passed(float from, float to, float time)
    {
        if (to <= from) return time > to ? 1f : 0f;
        return Mathf.Clamp01((time - from) / (to - from));
    }

    private void ShowFinishStars(LevelManager level)
    {
        if (!level.EnableStars)
        {
            SetIconsActive(FinishStarIcons, false);
            if (NextStarTargetText != null) NextStarTargetText.gameObject.SetActive(false);
            return;
        }

        ColorIcons(FinishStarIcons, level.Stars);

        if (NextStarTargetText == null) return;

        if (level.TryGetNextStarTime(level.Stars, out float target))
        {
            int length = WriteTime(Mathf.RoundToInt(target * 100f));
            // players call them Chips (the code still says Stars)
            NextStarTargetText.text = (level.Stars + 1) + (level.Stars == 0 ? " chip: " : " chips: ")
                + new string(_buffer, 0, length) + " or less";
        }
        else
        {
            NextStarTargetText.text = "3 CHIPS";
        }
    }

    private void ColorIcons(Image[] icons, int lit)
    {
        if (icons == null) return;

        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] != null)
                icons[i].color = i < lit ? LitStarColor : DimStarColor;
        }
    }

    private static void SetIconsActive(Image[] icons, bool active)
    {
        if (icons == null) return;

        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] != null)
                icons[i].gameObject.SetActive(active);
        }
    }

    // The running timer: the same time, with the options of the "Running timer" header. No garbage either.
    private int WriteRunningTime(int totalCentis)
    {
        if (totalCentis < 0) totalCentis = 0;

        int minutes = Mathf.Min(totalCentis / 6000, 99);
        int seconds = (totalCentis / 100) % 60;
        int centis = totalCentis % 100;

        int i = AddText(0, _digitOpen);

        if (TwoDigitMinutes || minutes >= 10)
            _timerBuffer[i++] = (char)('0' + minutes / 10);

        _timerBuffer[i++] = (char)('0' + minutes % 10);
        i = AddText(i, _digitClose);
        _timerBuffer[i++] = ':';
        i = AddPair(i, seconds);
        _timerBuffer[i++] = '.';
        return AddPair(i, centis);
    }

    private int AddPair(int at, int value)
    {
        at = AddText(at, _digitOpen);
        _timerBuffer[at++] = (char)('0' + value / 10);
        _timerBuffer[at++] = (char)('0' + value % 10);
        return AddText(at, _digitClose);
    }

    private int AddText(int at, string text)
    {
        for (int c = 0; c < text.Length; c++)
            _timerBuffer[at++] = text[c];

        return at;
    }

    // Writes a time like "0:12.34" (or "12:05.07") into the buffer and returns its length.
    // It builds the digits by hand: no string formatting, so no garbage.
    private int WriteTime(int totalCentis)
    {
        if (totalCentis < 0) totalCentis = 0;

        int minutes = totalCentis / 6000;
        int seconds = (totalCentis / 100) % 60;
        int centis = totalCentis % 100;

        if (minutes > 99) minutes = 99;

        int i = 0;

        if (minutes >= 10)
            _buffer[i++] = (char)('0' + minutes / 10);

        _buffer[i++] = (char)('0' + minutes % 10);
        _buffer[i++] = ':';
        _buffer[i++] = (char)('0' + seconds / 10);
        _buffer[i++] = (char)('0' + seconds % 10);
        _buffer[i++] = '.';
        _buffer[i++] = (char)('0' + centis / 10);
        _buffer[i++] = (char)('0' + centis % 10);

        return i;
    }
}