using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The level End Card: a full-screen terminal card in the EKA-87 title frame, shown when a level is finished
// (LevelManager.ShowEndCard on). It waits for the player: NEXT LEVEL / RESTART / BACK TO HUB / SAVE & RETURN TO MENU /
// SAVE & QUIT. Built by Elemento > UI > Build Level End Card (inside LevelUI, so every level has it).
//
// What it shows: run time, best time (NEW BEST stamp), the big chip triangle (Chips of this run), the Chip timeline
// (left = 0 chips, right = 3; the limit times hidden until you are close; a bar fills from the left up to the run),
// and as plain icons the Atom (top-left corner) and the Diamonds (top-right corner) of the level (all-time).
// Players call the reward "Chips"; the code still says Stars / Cores (save keys and LevelManager names never change).
//
// The reveal (about 2.5 s, every time is an Inspector field) runs on a list of "cues" computed when the card opens:
// boot -> time counts up while the ring drains and the timeline fills -> chips light (saved ones dim then bright,
// new ones STAMP) ->
// full circuit -> NEW BEST -> diamonds / atom -> buttons. Any confirm press skips to the end.
//
// While the card is open the time is frozen (Time.timeScale = 0): the world stops behind it and the music muffles,
// like the pause menu. Everything here runs on unscaled time. No garbage per frame: the changing texts are written
// into char arrays created once; the other texts are built once when the card opens.
public class LevelEndCard : MonoBehaviour
{
    [Header("Scenes")]
    [Tooltip("BACK TO HUB and SAVE & RETURN TO MENU load this scene (the title of the game lives in it since CINE3).")]
    public string HubSceneName = "HUB";

    [Header("Links (filled by the builder)")]
    public Canvas CardCanvas;
    [Tooltip("Everything inside the frame. The stamps shake it a little.")]
    public RectTransform Panel;
    public CanvasGroup PanelGroup;
    [Tooltip("Full-screen Image with M_UI_EndCard_Frame (the title frame shader). Drawn on during the boot.")]
    public Image FrameImage;
    [Tooltip("Full-screen white Image for the stamp flash (never used with Flashes OFF).")]
    public Image FlashImage;

    public TMP_Text CornerText;
    public TMP_Text RunTimeText;
    public TMP_Text BestText;
    [Tooltip("The \"CHIPS 2/3\" line under the big chip.")]
    public TMP_Text CoresText;

    [Tooltip("The chip, the CHIPS line and the timeline: hidden in a level without Chips.")]
    public GameObject CoresRoot;
    public CoreChipTriangle Chip;

    public RectTransform CoreStamp;
    public CanvasGroup CoreStampGroup;
    public TMP_Text CoreStampText;
    public RectTransform NewBestStamp;
    public CanvasGroup NewBestGroup;

    [Tooltip("The timeline bar. Its width is the whole scale (left = 0 chips, right = 3 chips).")]
    public RectTransform TimelineBar;
    [Tooltip("The bright bar that fills from the left end up to the run's result (pivot on its left end).")]
    public Image TimelineFill;
    [Tooltip("Rides the end of the fill and shows the run time.")]
    public RectTransform TimelinePointer;
    public TMP_Text PointerText;
    [Tooltip("The 3 limit marks: 0 = 1 CHIP, 1 = 2 CHIPS, 2 = 3 CHIPS.")]
    public RectTransform[] LimitMarks = new RectTransform[3];
    [Tooltip("The time under each mark: 0 = 1 CHIP, 1 = 2 CHIPS, 2 = 3 CHIPS.")]
    public TMP_Text[] LimitTimes = new TMP_Text[3];

    [Tooltip("Top-right corner: one icon per Diamond of the level (hidden if it has none).")]
    public GameObject DiamondRoot;
    public Image[] DiamondIcons = new Image[5];
    [Tooltip("Room between two Diamond icons. The used icons line up to the right end of DiamondRoot.")]
    [Min(0f)] public float DiamondSpacing = 46f;
    [Tooltip("Top-left corner, under the level name: the Atom icon (hidden if the level has none).")]
    public GameObject AtomRoot;
    public CanvasGroup AtomIcon;

    public CanvasGroup ButtonsGroup;
    [Tooltip("0 NEXT LEVEL, 1 RESTART, 2 BACK TO HUB, 3 SAVE & RETURN TO MENU, 4 SAVE & QUIT.")]
    public Button[] Buttons = new Button[5];

    [Header("Input")]
    [Tooltip("Instant restart while the card is open. Empty = the RespawnManager's Restart action.")]
    public InputActionReference RestartAction;
    [Tooltip("Seconds after the card opens before any press counts (Jump-mashing through the goal chooses nothing).")]
    [Min(0f)] public float InputLockTime = 0.4f;
    [Tooltip("After the reveal (or a skip), the buttons wait this long, so the press that skipped cannot also choose.")]
    [Min(0f)] public float PostSkipLock = 0.5f;

    [Header("Reveal (seconds, about 2.5 in total)")]
    [Tooltip("Wait after the finish (at least one frame, so the Diamonds and the Atom are saved before the card reads them).")]
    [Min(0f)] public float OpenDelay = 0.05f;
    [Tooltip("The frame draws on and the panel boots in (terminal flicker).")]
    [Min(0.01f)] public float BootTime = 0.25f;
    [Tooltip("The run time counts up from 0:00.00.")]
    [Min(0.01f)] public float CountUpTime = 0.6f;
    [Tooltip("The ring drains down to the run time (starts with the count up); the timeline fills with it.")]
    [Min(0.01f)] public float DrainTime = 1f;
    [Tooltip("Time between two chips lighting up.")]
    [Min(0.01f)] public float ChipStepTime = 0.2f;
    [Min(0f)] public float CircuitDelay = 0.15f;
    [Min(0f)] public float NewBestDelay = 0.25f;
    [Tooltip("A hidden Chip time decrypts this long after the stamp that unlocks it.")]
    [Min(0f)] public float DecryptDelay = 0.1f;
    [Min(0.01f)] public float DecryptTime = 0.35f;
    [Tooltip("Time between two Diamond / Atom pops.")]
    [Min(0.01f)] public float ItemStepTime = 0.08f;
    [Min(0f)] public float ButtonsDelay = 0.15f;
    [Min(0.01f)] public float ButtonsFadeTime = 0.2f;

    [Header("Stamps")]
    [Tooltip("A new Chip and the NEW BEST stamp land from this size down to 1.")]
    [Min(1f)] public float StampScale = 1.6f;
    [Tooltip("How long a stamp takes to land and settle (+1 CHIP and NEW BEST). Was 0.25 before END1b.")]
    [Min(0.01f)] public float StampTime = 0.33f;
    [Tooltip("How long a new chip's punch takes to settle back (the card's chip only; the HUD chip keeps its own).")]
    [Min(0.01f)] public float ChipPunchTime = 0.33f;
    [Tooltip("Flashes OFF: the stamps, the circuit pulse and the chips only fade in over this time.")]
    [Min(0.01f)] public float SoftFadeTime = 0.3f;
    [Tooltip("Where the +1 CHIP stamp sits, from the centre of the big chip, for each chip: " +
             "0 bottom-left, 1 bottom-right, 2 top (outside the ring, so it never covers a chip).")]
    public Vector2[] CoreStampOffsets = { new Vector2(-215f, -150f), new Vector2(215f, -150f), new Vector2(235f, 50f) };
    [Min(0f)] public float ShakeStrength = 8f;
    [Min(0.01f)] public float ShakeTime = 0.33f;
    [Range(0f, 1f)] public float FlashStrength = 0.35f;
    [Min(0.01f)] public float FlashTime = 0.4f;
    [Tooltip("A saved Chip (already earned before) first shows at this brightness, then lights up fully.")]
    [Range(0f, 1f)] public float SavedChipLevel = 0.4f;
    [Tooltip("Diamonds and the Atom found in this run pop from this size.")]
    [Min(1f)] public float PopScale = 1.5f;

    [Header("Timeline")]
    [Tooltip("Where each limit sits on the bar (0 = left end, 1 = right end): x = 1 CHIP, y = 2 CHIPS, z = 3 CHIPS.")]
    public Vector3 MarkPositions = new Vector3(0.25f, 0.5f, 0.75f);
    [Tooltip("The left end of the bar (0 chips) = the 1-Chip time times this.")]
    [Min(1.05f)] public float TimelineEnd = 1.4f;

    [Header("Look (the title menu of the HUB)")]
    public Color TextColor = new Color(0f, 0.898f, 1f, 1f);
    [Tooltip("Text colour on the selected (solid) button bar.")]
    public Color SelectedTextColor = new Color(0.094f, 0.106f, 0.11f, 1f);
    [Tooltip("Not found Diamonds / Atom, crossed-out old best.")]
    public Color DimColor = new Color(0.45f, 0.55f, 0.6f, 0.35f);
    public Color NewBestColor = new Color32(0xFF, 0xD8, 0x4A, 0xFF);
    public string HiddenTime = "?:??.??";

    // ------------------------------------------------------------------
    // STATE (all created once)
    // ------------------------------------------------------------------
    private enum Step { Chip, Circuit, NewBest, Decrypt, Item, Buttons }

    private struct Cue
    {
        public float At;
        public Step Step;
        public int Arg;
    }

    private const int ItemCount = 6;   // 5 diamond icons + the atom (index 5)
    private const int AtomItem = 5;

    private static readonly string[] StampLabels = { "+1 CHIP", "+2 CHIPS", "+3 CHIPS" };
    private static readonly int DrawId = Shader.PropertyToID("_Draw");
    private static readonly int DetailId = Shader.PropertyToID("_Detail");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");

    private readonly Cue[] _cues = new Cue[24];
    private int _cueCount;
    private int _nextCue;

    private readonly char[] _runBuffer = new char[16];
    private readonly char[] _pointerBuffer = new char[16];
    private readonly char[][] _limitBuffers = { new char[16], new char[16], new char[16] };
    private readonly int[] _limitLengths = new int[3];
    private readonly float[] _decryptT = { -1f, -1f, -1f };
    private readonly float[] _itemPop = new float[ItemCount];      // 1 -> 0 while popping
    private readonly bool[] _itemIsNew = new bool[ItemCount];

    private Diamond[] _diamonds;
    private Atom[] _atoms;
    private bool[] _diamondSavedAtStart;
    private bool[] _atomSavedAtStart;
    private string _scene;

    private string[] _plainLabels;
    private string[] _cursorLabels;
    private TMP_Text[] _labels;
    private GameObject _shownSelection;

    private Material _frameMat;
    private Vector2 _panelHome;

    private bool _open;
    private bool _choosing;
    private float _openAt = -1f;       // unscaled time when the card will open
    private float _openTime;           // unscaled time it opened
    private float _t;                  // reveal clock (seconds since open, jumps to the end on skip)
    private float _endTime;            // when the buttons appear
    private float _buttonsReadyAt;     // unscaled time the buttons accept input
    private bool _skipped;
    private bool _soft;                // Flashes OFF

    // what this card shows (read once at open)
    private LevelManager _level;
    private float _run;
    private int _runCentis;
    private int _stars;                // Chips of this run
    private int _prevSaved;            // best Chips before this run
    private bool _showCores;
    private bool _newBestStamp;
    private int _shownRunCentis = -1;
    private int _ringCores = -1;
    private int _fillCores = -1;       // the colour the timeline fill shows (chips reached)
    private float _runFraction;        // where the run's result sits on the timeline (0..1)
    private float _drainShown;

    private float _coreStampT = -1f;
    private float _newBestT = -1f;
    private float _shake;
    private float _flash;
    private string _bestStruck;

    // ------------------------------------------------------------------
    // UNITY
    // ------------------------------------------------------------------
    private void Awake()
    {
        if (CardCanvas == null || Panel == null || Chip == null)
            Debug.LogWarning("LevelEndCard: parts are missing. Run Elemento > UI > Build Level End Card again.", this);

        if (CardCanvas != null) CardCanvas.enabled = false;
        if (Panel != null) _panelHome = Panel.anchoredPosition;

        // our own copy of the frame material: the boot animates it, the asset never changes
        if (FrameImage != null && FrameImage.material != null)
        {
            _frameMat = new Material(FrameImage.material);
            FrameImage.material = _frameMat;
        }

        // the button labels with and without the terminal cursor, made once
        int count = Buttons != null ? Buttons.Length : 0;
        _plainLabels = new string[count];
        _cursorLabels = new string[count];
        _labels = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            if (Buttons[i] == null) continue;

#if UNITY_WEBGL && !UNITY_EDITOR
            // Choice 4 is SAVE & QUIT, which cannot close a browser tab; hide it and relink explicit nav below.
            if (i == 4)
            {
                Buttons[i].gameObject.SetActive(false);
                continue;
            }
#endif

            _labels[i] = Buttons[i].GetComponentInChildren<TMP_Text>(true);
            _plainLabels[i] = _labels[i] != null ? _labels[i].text : "";
            _cursorLabels[i] = "> " + _plainLabels[i];

            int choice = i;
            Buttons[i].onClick.AddListener(() => Choose(choice));
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        RelinkVisibleButtonNavigation();
#endif

        PlaceMarks();
    }

    private void Start()
    {
        // the saved state of every Diamond and Atom BEFORE this run (inactive ones too), to know which ones are new
        _scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        _diamonds = FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _atoms = FindObjectsByType<Atom>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        _diamondSavedAtStart = new bool[_diamonds.Length];
        for (int i = 0; i < _diamonds.Length; i++)
            _diamondSavedAtStart[i] = Diamond.IsCollected(_scene, _diamonds[i].Id);

        _atomSavedAtStart = new bool[_atoms.Length];
        for (int i = 0; i < _atoms.Length; i++)
            _atomSavedAtStart[i] = Atom.IsCollected(_scene, _atoms[i].Id);
    }

    private void OnDestroy()
    {
        if (_frameMat != null) Destroy(_frameMat);

        // never leave the game frozen
        if (_open) Time.timeScale = 1f;
    }

    private void Update()
    {
        if (!_open)
        {
            WaitForFinish();
            return;
        }

        if (!_choosing && RestartPressed())
        {
            Choose(1);
            return;
        }

        float now = Time.unscaledTime;

        // any confirm press after the input lock skips the reveal
        if (!_skipped && _t < _endTime && now - _openTime >= InputLockTime && ConfirmPressed())
            Skip();

        if (!_skipped) _t = now - _openTime;

        UpdateBoot();
        UpdateCountAndDrain();

        while (_nextCue < _cueCount && _cues[_nextCue].At <= _t)
        {
            Fire(_cues[_nextCue], false);
            _nextCue++;
        }

        float dt = Time.unscaledDeltaTime;
        UpdateStamps(dt);
        UpdateDecrypts(dt);
        UpdatePops(dt);
        UpdateButtons(now);
        UpdateSelection();
    }

    // ------------------------------------------------------------------
    // OPEN
    // ------------------------------------------------------------------
    private void WaitForFinish()
    {
        LevelManager level = LevelManager.Instance;
        if (level == null || !level.ShowEndCard || !level.IsFinished || level.HoldFinishPanel) return;

        // one short wait (and at least one frame), so the Diamonds and the Atom have saved themselves
        if (_openAt < 0f)
        {
            _openAt = Time.unscaledTime + OpenDelay;
            return;
        }

        if (Time.unscaledTime >= _openAt)
            Open(level);
    }

    private void Open(LevelManager level)
    {
        _open = true;
        _level = level;
        _openTime = Time.unscaledTime;
        _t = 0f;
        _soft = !GameSettings.Flashes;

        // the world freezes behind the card and the music muffles (like the pause menu)
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        ReadResults(level);
        FillTexts(level);
        FillItems();
        PrepareChip();
        Schedule();

        if (ButtonsGroup != null)
        {
            ButtonsGroup.alpha = 0f;
            ButtonsGroup.interactable = false;
            ButtonsGroup.blocksRaycasts = true;
        }

        _buttonsReadyAt = float.MaxValue;
        if (CoreStampGroup != null) CoreStampGroup.alpha = 0f;
        if (NewBestGroup != null) NewBestGroup.alpha = 0f;
        if (FlashImage != null) FlashImage.color = Color.clear;
        if (PanelGroup != null) PanelGroup.alpha = 0f;

        if (_frameMat != null && FrameImage != null)
        {
            Vector2 size = FrameImage.rectTransform.rect.size;
            _frameMat.SetVector(RectSizeId, new Vector4(size.x, size.y, 0f, 0f));
            _frameMat.SetFloat(DrawId, 0f);
            _frameMat.SetFloat(DetailId, 0f);
        }

        if (CardCanvas != null) CardCanvas.enabled = true;
        Sfx.Play(SfxType.EndCardOpen);
    }

    private void ReadResults(LevelManager level)
    {
        _run = level.LevelTime;
        _runCentis = (int)(_run * 100f);
        _showCores = level.EnableStars;

        bool ranked = LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;

        if (ranked)
        {
            _stars = level.Stars;
            _prevSaved = level.PreviousSavedStars;
        }
        else
        {
            // Free mode: nothing was saved, the chips show this run without stamps
            _stars = level.GetStarsForTime(_run);
            _prevSaved = _stars;
        }

        _newBestStamp = level.IsNewBest && level.PreviousBestTime >= 0f;
    }

    // the texts that do not change during the reveal (built once, here)
    private void FillTexts(LevelManager level)
    {
        if (CornerText != null) CornerText.text = _scene;
        if (CoresRoot != null) CoresRoot.SetActive(_showCores);

        WriteRun(0);

        if (BestText != null)
        {
            BestText.color = TextColor;

            if (_newBestStamp)
            {
                // the old best first; the NEW BEST stamp crosses it out
                string old = TimeString(level.PreviousBestTime);
                BestText.text = "BEST " + old;
                _bestStruck = "<s>BEST " + old + "</s>";
            }
            else
            {
                BestText.text = level.BestTime >= 0f ? "BEST " + TimeString(level.BestTime) : "BEST " + TimeString(_run);
            }
        }

        if (CoresText != null) CoresText.text = "CHIPS " + _stars + "/3";

        if (!_showCores) return;

        // the pointer on the timeline shows the run time (written once)
        if (PointerText != null) PointerText.SetCharArray(_pointerBuffer, 0, WriteTime(_pointerBuffer, _runCentis));

        // limit times: shown or "?:??.??" by the best Chips BEFORE this run (new ones decrypt during the reveal)
        for (int i = 0; i < 3; i++)
        {
            float limit = LimitOf(i + 1);
            _limitLengths[i] = WriteTime(_limitBuffers[i], Mathf.RoundToInt(limit * 100f));

            if (LimitTimes[i] == null) continue;
            if (IsVisible(i + 1, _prevSaved)) LimitTimes[i].SetCharArray(_limitBuffers[i], 0, _limitLengths[i]);
            else LimitTimes[i].text = HiddenTime;
        }
    }

    // Diamonds and Atom (icons only): all-time state of this level, bright = saved, grey = never, pop = saved in this run
    private void FillItems()
    {
        int total = _diamonds != null ? _diamonds.Length : 0;
        int found = 0;
        int foundBefore = 0;

        for (int i = 0; i < total; i++)
        {
            if (Diamond.IsCollected(_scene, _diamonds[i].Id)) found++;
            if (_diamondSavedAtStart[i]) foundBefore++;
        }

        if (DiamondRoot != null) DiamondRoot.SetActive(total > 0);
        int shown = Mathf.Min(total, DiamondIcons.Length, ItemCount - 1);

        // the found ones first (the new ones last among them), then the missing ones;
        // the used icons line up to the right end of their corner
        for (int i = 0; i < DiamondIcons.Length && i < ItemCount - 1; i++)
        {
            Image icon = DiamondIcons[i];
            if (icon == null) continue;

            bool used = i < total;
            icon.gameObject.SetActive(used);
            icon.rectTransform.anchoredPosition = new Vector2(-DiamondSpacing * (shown - 1 - i), 0f);
            bool lit = i < found;
            _itemIsNew[i] = lit && i >= foundBefore;
            icon.color = lit && !_itemIsNew[i] ? TextColor : DimColor;
        }

        int atoms = _atoms != null ? _atoms.Length : 0;
        int atomsFound = 0;
        int atomsBefore = 0;

        for (int i = 0; i < atoms; i++)
        {
            if (Atom.IsCollected(_scene, _atoms[i].Id)) atomsFound++;
            if (_atomSavedAtStart[i]) atomsBefore++;
        }

        if (AtomRoot != null) AtomRoot.SetActive(atoms > 0);
        if (atoms == 0) return;

        bool all = atomsFound >= atoms;
        _itemIsNew[AtomItem] = all && atomsBefore < atoms;

        if (AtomIcon != null) AtomIcon.alpha = all && !_itemIsNew[AtomItem] ? 1f : DimColor.a;
    }

    // the big triangle starts with every chip dead, the ring full and blue; saved Chips glow dimly at once.
    // The timeline starts empty.
    private void PrepareChip()
    {
        if (Chip == null || !_showCores) return;

        Chip.PulseTime = ChipPunchTime;   // the stamp punch settles a little slower than in the HUD
        Chip.SetCores(0, false);
        Chip.SetRingColor(3, false);
        _ringCores = 3;
        _drainShown = 0f;
        for (int i = 0; i < 3; i++) Chip.SetChipFill(i, 1f);

        for (int i = 0; i < _stars && i < _prevSaved; i++)
            Chip.SetChipLevel(i, SavedChipLevel, false);

        Chip.SetVisible(true);

        _runFraction = TimelineFraction(_run);
        _fillCores = -1;
        PlaceFill(0f);
    }

    // the order of the reveal, as times from the open
    private void Schedule()
    {
        _cueCount = 0;
        _nextCue = 0;

        float t = BootTime + Mathf.Max(CountUpTime, _showCores ? DrainTime : 0f);

        if (_showCores)
        {
            for (int k = 0; k < _stars; k++)
            {
                AddCue(t, Step.Chip, k);

                // a new Chip unlocks the time of the Chip above it (hidden before)
                int unlock = k + 2;
                if (k >= _prevSaved && unlock <= 3 && !IsVisible(unlock, _prevSaved))
                    AddCue(t + DecryptDelay, Step.Decrypt, unlock - 1);

                t += ChipStepTime;
            }

            if (_stars >= 3)
            {
                t += CircuitDelay;
                AddCue(t, Step.Circuit, 0);
                t += ChipStepTime;
            }
        }

        if (_newBestStamp)
        {
            t += NewBestDelay;
            AddCue(t, Step.NewBest, 0);
            t += StampTime;
        }

        for (int i = 0; i < ItemCount; i++)
        {
            if (!_itemIsNew[i]) continue;
            AddCue(t, Step.Item, i);
            t += ItemStepTime;
        }

        t += ButtonsDelay;
        AddCue(t, Step.Buttons, 0);
        _endTime = t;
    }

    private void AddCue(float at, Step step, int arg)
    {
        if (_cueCount >= _cues.Length) return;
        _cues[_cueCount].At = at;
        _cues[_cueCount].Step = step;
        _cues[_cueCount].Arg = arg;
        _cueCount++;
    }

    // ------------------------------------------------------------------
    // REVEAL
    // ------------------------------------------------------------------
    private void UpdateBoot()
    {
        float b = Mathf.Clamp01(_t / BootTime);

        if (_frameMat != null)
        {
            _frameMat.SetFloat(DrawId, b);
            _frameMat.SetFloat(DetailId, b);
        }

        if (PanelGroup == null) return;

        float alpha = b;

        // terminal flicker while it boots (a fixed pattern); Flashes OFF: a plain fade
        if (!_soft && b < 1f)
            alpha *= Mathf.Sin(_t * 90f) > -0.3f ? 1f : 0.25f;

        PanelGroup.alpha = alpha;
    }

    private void UpdateCountAndDrain()
    {
        float countT = Mathf.Clamp01((_t - BootTime) / CountUpTime);
        WriteRun((int)(_runCentis * EaseOut(countT)));

        if (!_showCores || Chip == null || _level == null) return;

        float drainT = Mathf.Clamp01((_t - BootTime) / DrainTime);
        float d = _run * EaseOut(drainT);
        if (d == _drainShown && drainT > 0f) return;
        _drainShown = d;

        Chip.SetChipFill(2, 1f - Passed(0f, _level.ThreeStarTime, d));
        Chip.SetChipFill(1, 1f - Passed(_level.ThreeStarTime, _level.TwoStarTime, d));
        Chip.SetChipFill(0, 1f - Passed(_level.TwoStarTime, _level.OneStarTime, d));

        // the ring color follows the Cores the clock passes (blue, yellow, orange, red)
        int cores = _level.GetStarsForTime(d);
        if (cores != _ringCores)
        {
            _ringCores = cores;
            Chip.SetRingColor(cores, !_skipped);
        }

        // the timeline fills from the left (0 chips) up to the run's result, with the drain
        PlaceFill(_runFraction * EaseOut(drainT));
    }

    private void Fire(Cue cue, bool instant)
    {
        switch (cue.Step)
        {
            case Step.Chip: LightChip(cue.Arg, instant); break;
            case Step.Circuit:
                if (!instant && Chip != null)
                {
                    Chip.CircuitComplete();
                    Sfx.Play(SfxType.CircuitComplete);
                }
                break;
            case Step.NewBest: StampNewBest(instant); break;
            case Step.Decrypt:
                _decryptT[cue.Arg] = instant ? 1f : 0f;
                if (!instant) Sfx.Play(SfxType.TimeDecrypt);
                break;
            case Step.Item:
                if (!instant)
                {
                    _itemPop[cue.Arg] = 1f;
                    Sfx.Play(SfxType.CoreChipLight);
                }
                LightItem(cue.Arg);
                break;
            case Step.Buttons: ShowButtons(); break;
        }
    }

    private void LightChip(int k, bool instant)
    {
        if (Chip == null) return;

        bool isNew = k >= _prevSaved;
        Chip.SetChipLevel(k, 1f, !instant);

        // a trace lights when both of its chips are lit (trace b joins chip b and chip b+1)
        if (!instant)
        {
            if (k >= 1) Chip.Connect(k - 1);
            if (k == 2) Chip.Connect(2);
        }

        if (instant) return;

        if (!isNew)
        {
            Sfx.Play(SfxType.CoreChipLight);
            return;
        }

        // a NEW Chip: the stamp
        Sfx.Play(SfxType.CoreStamp);
        if (!_soft) Chip.PunchChip(k, StampScale);

        PlaceCoreStamp(k);
        _coreStampT = 0f;
        Hit();
    }

    // the "+1 CHIP" stamp goes outside the ring, next to chip k, and counts the Chips gained so far
    private void PlaceCoreStamp(int k)
    {
        if (CoreStamp != null && Chip != null && k < CoreStampOffsets.Length)
            CoreStamp.anchoredPosition = ((RectTransform)Chip.transform).anchoredPosition + CoreStampOffsets[k];

        if (CoreStampText != null)
        {
            CoreStampText.text = StampLabels[Mathf.Clamp(k - _prevSaved, 0, 2)];
            CoreStampText.color = RingColor(k + 1);
        }
    }

    private void StampNewBest(bool instant)
    {
        if (BestText != null && _bestStruck != null)
        {
            BestText.text = _bestStruck;
            BestText.color = DimColor;
        }

        _newBestT = instant ? 1f : 0f;
        if (instant) return;

        Sfx.Play(SfxType.NewBestStamp);
        Hit();
    }

    // flash + shake for a stamp (none with Flashes OFF)
    private void Hit()
    {
        if (_soft) return;
        _shake = 1f;
        _flash = 1f;
    }

    private void LightItem(int index)
    {
        if (index == AtomItem)
        {
            if (AtomIcon != null) AtomIcon.alpha = 1f;
            return;
        }

        if (index < DiamondIcons.Length && DiamondIcons[index] != null)
            DiamondIcons[index].color = TextColor;
    }

    private void ShowButtons()
    {
        _buttonsReadyAt = Mathf.Max(Time.unscaledTime + PostSkipLock, _openTime + InputLockTime);

        if (Buttons.Length > 0 && Buttons[0] != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(Buttons[0].gameObject);
            _shownSelection = null;
        }
    }

    // Skip: everything jumps to its end state, without sounds, flashes or punches
    private void Skip()
    {
        _skipped = true;
        _t = _endTime;

        while (_nextCue < _cueCount)
        {
            Fire(_cues[_nextCue], true);
            _nextCue++;
        }

        if (Chip != null && _showCores)
        {
            UpdateCountAndDrain();
            Chip.SetCores(_stars, false);
        }

        if (_stars > _prevSaved)
        {
            _coreStampT = 1f;
            PlaceCoreStamp(_stars - 1);
        }

        for (int i = 0; i < ItemCount; i++) _itemPop[i] = 0f;
        _shake = 0f;
        _flash = 0f;
    }

    private void UpdateStamps(float dt)
    {
        AnimateStamp(CoreStamp, CoreStampGroup, ref _coreStampT, dt);
        AnimateStamp(NewBestStamp, NewBestGroup, ref _newBestT, dt);

        if (Panel != null)
        {
            if (_shake > 0f)
            {
                _shake = Mathf.MoveTowards(_shake, 0f, dt / ShakeTime);
                Vector2 jitter = Random.insideUnitCircle * (ShakeStrength * _shake * _shake);
                Panel.anchoredPosition = _panelHome + jitter;
            }
            else if (Panel.anchoredPosition != _panelHome)
            {
                Panel.anchoredPosition = _panelHome;
            }
        }

        if (FlashImage != null && (_flash > 0f || FlashImage.color.a > 0f))
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt / FlashTime);
            FlashImage.color = new Color(1f, 1f, 1f, FlashStrength * _flash * _flash);
        }
    }

    // a stamp: lands from StampScale to 1 and appears; Flashes OFF: only a soft fade
    private void AnimateStamp(RectTransform stamp, CanvasGroup group, ref float t, float dt)
    {
        if (t < 0f || stamp == null) return;
        if (t >= 1f && group != null && group.alpha >= 1f) return;

        float length = _soft ? SoftFadeTime : StampTime;
        t = Mathf.Min(1f, t + dt / length);

        float scale = _soft ? 1f : Mathf.Lerp(StampScale, 1f, EaseOut(t));
        stamp.localScale = new Vector3(scale, scale, 1f);
        if (group != null) group.alpha = _soft ? t : Mathf.Clamp01(t * 3f);
    }

    // hidden times settle into the real digits, from left to right
    private void UpdateDecrypts(float dt)
    {
        for (int i = 0; i < 3; i++)
        {
            if (_decryptT[i] < 0f || LimitTimes[i] == null) continue;

            _decryptT[i] = Mathf.Min(1f, _decryptT[i] + dt / DecryptTime);
            char[] buffer = _limitBuffers[i];
            int length = _limitLengths[i];
            int settled = (int)(_decryptT[i] * length);

            if (_decryptT[i] >= 1f)
            {
                // the real time again (the scramble below wrote over the buffer)
                length = WriteTime(buffer, Mathf.RoundToInt(LimitOf(i + 1) * 100f));
                LimitTimes[i].SetCharArray(buffer, 0, length);
                _decryptT[i] = -1f;
                continue;
            }

            WriteTime(buffer, Mathf.RoundToInt(LimitOf(i + 1) * 100f));
            for (int c = settled; c < length; c++)
            {
                if (buffer[c] >= '0' && buffer[c] <= '9')
                    buffer[c] = (char)('0' + Random.Range(0, 10));
            }

            LimitTimes[i].SetCharArray(buffer, 0, length);
        }
    }

    private void UpdatePops(float dt)
    {
        for (int i = 0; i < ItemCount; i++)
        {
            if (_itemPop[i] <= 0f) continue;

            _itemPop[i] = Mathf.MoveTowards(_itemPop[i], 0f, dt / StampTime);
            float p = _itemPop[i];
            float scale = 1f + (PopScale - 1f) * p * p;

            Transform target = i == AtomItem
                ? (AtomIcon != null ? AtomIcon.transform : null)
                : (i < DiamondIcons.Length && DiamondIcons[i] != null ? DiamondIcons[i].transform : null);

            if (target != null) target.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void UpdateButtons(float now)
    {
        if (ButtonsGroup == null || _buttonsReadyAt == float.MaxValue) return;

        if (ButtonsGroup.alpha < 1f)
            ButtonsGroup.alpha = Mathf.MoveTowards(ButtonsGroup.alpha, 1f, Time.unscaledDeltaTime / ButtonsFadeTime);

        if (!ButtonsGroup.interactable && now >= _buttonsReadyAt)
        {
            ButtonsGroup.interactable = true;
            _shownSelection = null;   // redraw the cursor now that the bar shows
        }
    }

    // ------------------------------------------------------------------
    // BUTTONS
    // ------------------------------------------------------------------
    // terminal cursor "> " in front of the selected line, written dark on the solid bar
    private void UpdateSelection()
    {
        EventSystem events = EventSystem.current;
        if (events == null || ButtonsGroup == null || !ButtonsGroup.interactable) return;

        GameObject selected = events.currentSelectedGameObject;

        // clicking empty space deselects: an up / down press brings the cursor back on NEXT LEVEL
        if ((selected == null || !selected.activeInHierarchy) && DirectionPressed() && Buttons[0] != null)
        {
            events.SetSelectedGameObject(Buttons[0].gameObject);
            selected = Buttons[0].gameObject;
        }

        if (selected == _shownSelection) return;

        if (_shownSelection != null && selected != null) Sfx.Play(SfxType.MenuMove);
        _shownSelection = selected;

        for (int i = 0; i < _labels.Length; i++)
        {
            if (_labels[i] == null) continue;
            bool isSelected = Buttons[i].gameObject == selected;
            _labels[i].text = isSelected ? _cursorLabels[i] : _plainLabels[i];
            _labels[i].color = isSelected ? SelectedTextColor : TextColor;
        }
    }

    private void Choose(int choice)
    {
        if (_choosing || _level == null) return;
        _choosing = true;

        Sfx.Play(SfxType.MenuConfirm);

        switch (choice)
        {
            case 0: _level.LoadNext(); break;
            case 1: _level.RestartLevel(); break;
            case 2: _level.LoadScene(HubSceneName); break;
            case 3:
                // progress is already saved at the finish; the HUB opens on its title frame (as from Boot)
                PlayerPrefs.Save();
                TitleScreen.RequestTitle(false);
                _level.LoadScene(HubSceneName);
                break;
            case 4: Quit(); break;
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private void RelinkVisibleButtonNavigation()
    {
        if (Buttons == null) return;

        var visible = new System.Collections.Generic.List<Button>(Buttons.Length);
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (Buttons[i] != null && Buttons[i].gameObject.activeSelf)
                visible.Add(Buttons[i]);
        }

        for (int i = 0; i < visible.Count; i++)
        {
            Navigation nav = visible[i].navigation;
            if (nav.mode != Navigation.Mode.Explicit) continue;
            nav.selectOnUp = visible[(i + visible.Count - 1) % visible.Count];
            nav.selectOnDown = visible[(i + 1) % visible.Count];
            visible[i].navigation = nav;
        }
    }
#endif

    private static void Quit()
    {
        PlayerPrefs.Save();
        Time.timeScale = 1f;

#if UNITY_EDITOR
        // in the Editor, Application.Quit does nothing: stop the Play mode instead
        UnityEditor.EditorApplication.isPlaying = false;
#elif !UNITY_WEBGL
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------
    // INPUT (read straight from the devices, like the title menu: no garbage)
    // ------------------------------------------------------------------
    private bool RestartPressed()
    {
        InputAction action = null;
        if (RestartAction != null) action = RestartAction.action;
        else if (RespawnManager.Instance != null && RespawnManager.Instance.RestartAction != null)
            action = RespawnManager.Instance.RestartAction.action;

        return action != null && action.WasPressedThisFrame();
    }

    private static bool ConfirmPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                                 || keyboard.spaceKey.wasPressedThisFrame)) return true;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

        Gamepad pad = Gamepad.current;
        return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
    }

    private static bool DirectionPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                                 || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)) return true;

        Gamepad pad = Gamepad.current;
        return pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                               || pad.leftStick.up.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame);
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    // the limit time of "cores" Chips (1, 2 or 3)
    private float LimitOf(int cores)
    {
        if (_level == null) return 0f;
        switch (cores)
        {
            case 3: return _level.ThreeStarTime;
            case 2: return _level.TwoStarTime;
            default: return _level.OneStarTime;
        }
    }

    // hide rule: the 1-Chip time is always shown, the 2-Chip time once you have 1 Chip, the 3-Chip time once you have 2
    private static bool IsVisible(int cores, int best)
    {
        return best >= cores - 1;
    }

    private Color RingColor(int cores)
    {
        if (Chip == null) return TextColor;
        switch (cores)
        {
            case 3: return Chip.ThreeCoresColor;
            case 2: return Chip.TwoCoresColor;
            case 1: return Chip.OneCoreColor;
            default: return Chip.ZeroCoresColor;
        }
    }

    // timeline: left = 0 chips (slow), right = 3 chips (fast). Equal room between the limits, so the labels never
    // overlap: left end | 1 CHIP | 2 CHIPS | 3 CHIPS | 0:00.00 at the right end.
    private float TimelineFraction(float time)
    {
        if (_level == null) return 0f;
        float t3 = _level.ThreeStarTime, t2 = _level.TwoStarTime, t1 = _level.OneStarTime;

        if (time <= t3) return Mathf.Lerp(1f, MarkPositions.z, Passed(0f, t3, time));
        if (time <= t2) return Mathf.Lerp(MarkPositions.z, MarkPositions.y, Passed(t3, t2, time));
        if (time <= t1) return Mathf.Lerp(MarkPositions.y, MarkPositions.x, Passed(t2, t1, time));
        return Mathf.Lerp(MarkPositions.x, 0f, Passed(t1, t1 * TimelineEnd, time));
    }

    private void PlaceMarks()
    {
        if (TimelineBar == null) return;
        float width = TimelineBar.rect.width;

        for (int i = 0; i < 3 && i < LimitMarks.Length; i++)
        {
            if (LimitMarks[i] == null) continue;
            Vector2 p = LimitMarks[i].anchoredPosition;
            p.x = -width * 0.5f + width * MarkPositions[i];   // 1 CHIP, 2 CHIPS, 3 CHIPS, left to right
            LimitMarks[i].anchoredPosition = p;
        }
    }

    // the fill grows to "fraction" of the bar and the pointer rides its end.
    // The fill takes the colour of the chips it has reached (it changes as it passes each mark).
    private void PlaceFill(float fraction)
    {
        if (TimelineBar == null) return;
        float width = TimelineBar.rect.width;

        if (TimelineFill != null)
        {
            RectTransform fill = TimelineFill.rectTransform;
            Vector2 size = fill.sizeDelta;
            size.x = width * fraction;
            fill.sizeDelta = size;

            int reached = fraction >= MarkPositions.z ? 3 : fraction >= MarkPositions.y ? 2 : fraction >= MarkPositions.x ? 1 : 0;
            if (reached != _fillCores)
            {
                _fillCores = reached;
                TimelineFill.color = RingColor(reached);
            }
        }

        if (TimelinePointer != null)
        {
            Vector2 p = TimelinePointer.anchoredPosition;
            p.x = -width * 0.5f + width * fraction;
            TimelinePointer.anchoredPosition = p;
        }
    }

    private void WriteRun(int centis)
    {
        if (RunTimeText == null || centis == _shownRunCentis) return;
        _shownRunCentis = centis;
        RunTimeText.SetCharArray(_runBuffer, 0, WriteTime(_runBuffer, centis));
    }

    // 0 = this time window has not started, 1 = it is over
    private static float Passed(float from, float to, float time)
    {
        if (to <= from) return time > to ? 1f : 0f;
        return Mathf.Clamp01((time - from) / (to - from));
    }

    private static float EaseOut(float t)
    {
        float u = 1f - t;
        return 1f - u * u * u;
    }

    // only used when the card opens (one small string)
    private string TimeString(float seconds)
    {
        int length = WriteTime(_pointerBuffer, Mathf.RoundToInt(seconds * 100f));
        return new string(_pointerBuffer, 0, length);
    }

    // writes "0:12.34" (or "12:05.07") into the buffer by hand: no string formatting, no garbage
    private static int WriteTime(char[] buffer, int totalCentis)
    {
        if (totalCentis < 0) totalCentis = 0;

        int minutes = totalCentis / 6000;
        int seconds = (totalCentis / 100) % 60;
        int centis = totalCentis % 100;
        if (minutes > 99) minutes = 99;

        int i = 0;
        if (minutes >= 10) buffer[i++] = (char)('0' + minutes / 10);
        buffer[i++] = (char)('0' + minutes % 10);
        buffer[i++] = ':';
        buffer[i++] = (char)('0' + seconds / 10);
        buffer[i++] = (char)('0' + seconds % 10);
        buffer[i++] = '.';
        buffer[i++] = (char)('0' + centis / 10);
        buffer[i++] = (char)('0' + centis % 10);
        return i;
    }
}
