using TMPro;
using UnityEngine;

// The small gold card in the bottom right corner: TRIAL COMPLETE + the name of the trial. It also decides WHEN the trials are checked.
// It is in the ElementoMenu prefab, so the hub and every level have one.
//
// CHECKS: when the scene starts, when the end card is ready, in the hub when a screen closes (shop, level list, race), at a death.
//         Never while the title is shown (the player may choose another file there), and never in the tutorial.
//
// It WAITS: title, tutorial, frozen time (menus, shop, power card...), a finished level until the buttons of the end card work
// (exit, ceremony, boss finale, stamps), the boss alert, the camera shots and the races of the hub. A film scene has no menu, so no card.
// A card that is cut too early shows again later. A card not shown yet is remembered by the save file.
public class TrialCard : MonoBehaviour
{
    public TrialCatalog Catalog;

    [Header("Words")]
    public string OneWord = "TRIAL COMPLETE";
    [Tooltip("What an old save file had already earned, in one card. {0} = how many.")]
    public string ManyFormat = "{0} TRIALS COMPLETE";
    [Tooltip("The second line of that card.")]
    public string ManyWord = "SEE TRIALS IN THE MENU";

    [Header("Timing (seconds)")]
    [Min(0.5f)] public float ShowTime = 2.5f;
    [Min(0.01f)] public float MoveTime = 0.22f;
    [Tooltip("The screen must be free this long before a card comes.")]
    [Min(0f)] public float QuietTime = 0.6f;
    [Tooltip("Cut before this: the card counts as not seen, it comes back later.")]
    [Min(0f)] public float SeenTime = 1.2f;

    [Header("Place")]
    [Tooltip("It slides in from this far on the right.")]
    public float SlideFrom = 60f;
    [Min(100f)] public float MinWidth = 235f;
    [Tooltip("The room before and after the texts.")]
    public float TextLeft = 81f, TextRight = 27f;

    [Header("Sound")]
    public SfxType Sound = SfxType.CircuitComplete;

    [Header("Parts (made by the builder)")]
    public Canvas Canvas;
    public CanvasGroup Group;
    public RectTransform Box;
    public TMP_Text LabelText;
    public TMP_Text NameText;

    private Vector2 _home;
    private bool _check = true;        // the scene starts with one
    private bool _frozenBefore;
    private bool _raceBefore;
    private bool _endReadyBefore;
    private int _deaths;
    private int _version = -1;
    private float _quiet;

    private TrialCatalog.Trial _next;
    private int _together;
    private bool _showing;
    private bool _seen;
    private float _time;

    private LevelEndCard _endCard;
    private SystemAlertCard _alert;

    // The title is shown, or this is the tutorial: nothing is read or written
    public static bool CanCheck
    {
        get
        {
            if (TitleScreen.Current != null) return false;
            return LevelManager.Instance == null || LevelManager.Instance.EnableStars;
        }
    }

    private void Awake()
    {
        Trials.Catalog = Catalog;
        _home = Box.anchoredPosition;
        Canvas.enabled = false;
    }

    private void Start()
    {
        _alert = FindFirstObjectByType<SystemAlertCard>();   // it switches itself off when it is over
        _endCard = FindFirstObjectByType<LevelEndCard>();
        _deaths = TrialRun.Deaths;
    }

    private void Update()
    {
        if (!CanCheck)
        {
            if (_showing) Cut();
            _check = true;
            _quiet = 0f;
            return;
        }

        WatchMoments();

        if (_check)
        {
            _check = false;
            _deaths = TrialRun.Deaths;
            Trials.Check();
        }
        if (_version != Trials.Version)
        {
            _version = Trials.Version;
            if (!_showing) _next = Trials.NextToShow(out _together);
        }

        bool free = IsFree();
        _quiet = free ? _quiet + Time.unscaledDeltaTime : 0f;

        if (_showing) Play(free);
        else if (_next != null && _quiet >= QuietTime) Open();
    }

    private void WatchMoments()
    {
        bool frozen = Time.timeScale == 0f;
        LevelManager level = LevelManager.Instance;

        if (level == null)
        {
            bool race = InRace;
            if ((_frozenBefore && !frozen) || (_raceBefore && !race)) _check = true;
            _raceBefore = race;
        }
        else
        {
            bool ready = level.IsFinished && EndCardReady;
            if (ready && !_endReadyBefore) _check = true;
            _endReadyBefore = ready;

            int deaths = TrialRun.Deaths;
            if (deaths != _deaths)
            {
                _deaths = deaths;
                Trials.CheckDeaths();
            }
        }
        _frozenBefore = frozen;
    }

    private static bool InRace => HubRace.Instance != null && HubRace.Instance.State != HubRace.RaceState.Off;

    private bool EndCardReady => _endCard != null && _endCard.ButtonsGroup != null && _endCard.ButtonsGroup.interactable
                                 && _endCard.CardCanvas != null && _endCard.CardCanvas.enabled;

    private bool IsFree()
    {
        LevelManager level = LevelManager.Instance;
        if (level != null && level.IsFinished) return EndCardReady;   // the time is frozen there too
        if (Time.timeScale == 0f) return false;
        if (_alert != null && _alert.gameObject.activeInHierarchy) return false;
        if (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) return false;
        if (HubLightDirector.Instance != null && HubLightDirector.Instance.IsRevealing) return false;   // the ball is revealing the hub
        return !InRace;
    }

    // ------------------------------------------------------------------
    // THE CARD (unscaled: it also plays over the end card)
    // ------------------------------------------------------------------
    private void Open()
    {
        bool many = _together > 1;
        LabelText.text = many ? string.Format(ManyFormat, _together) : OneWord;
        NameText.text = many ? ManyWord : _next.Name;

        float width = TextLeft + Mathf.Max(LabelText.preferredWidth, NameText.preferredWidth) + TextRight;
        Box.sizeDelta = new Vector2(Mathf.Max(MinWidth, width), Box.sizeDelta.y);

        _showing = true;
        _seen = false;
        _time = 0f;
        Place(0f);
        Canvas.enabled = true;
        Sfx.Play(Sound);
    }

    private void Play(bool free)
    {
        _time += Time.unscaledDeltaTime;

        if (!_seen && _time >= SeenTime)
        {
            _seen = true;
            Trials.MarkShown(_next, _together > 1);
        }

        if (!free || _time >= ShowTime)
        {
            Cut();
            return;
        }

        float amount = Mathf.Min(_time, ShowTime - _time) / MoveTime;
        if (amount < 1f || Group.alpha < 1f) Place(Mathf.Clamp01(amount));
    }

    private void Cut()
    {
        _showing = false;
        Canvas.enabled = false;
        _next = Trials.NextToShow(out _together);
    }

    private void Place(float amount)
    {
        float eased = 1f - (1f - amount) * (1f - amount);
        Group.alpha = eased;
        Box.anchoredPosition = _home + new Vector2(SlideFrom * (1f - eased), 0f);
    }
}
