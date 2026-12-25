using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The "NEW POWER" card. It opens the FIRST time (per save file) the ball crosses the portal of a power it
// does not own yet, explains the power, and freezes the game (the level clock stops too) until the player
// presses Jump. Then the run goes on exactly where it was.
//
//   - One card prefab per scene (GameObject > Elemento > UI > Power Card builds it once).
//   - Each power is a Power Card Data asset in "Cards": texts, status lines, hint and its diagram rig.
//   - Charge % = Fixed Charge (tutorial Base gate = 50) or levels before this one / levels in the world
//     (set on the LevelManager), never below Min Charge and never 100 (the power is not acquired yet).
//
// REVIEW: the POWERS page of the menu can open the same card again (Review). The menu already froze the game,
// so a review never touches the time or the controls, and it does not count as "seen".
//
// Test it: tick "Always Show" (ignores the save), or right-click the component > Reset Seen Cards.
[DisallowMultipleComponent]
public class PowerCard : MonoBehaviour
{
    [Header("Cards (one per power)")]
    public PowerCardData[] Cards;

    [Tooltip("ON = shows every time a new portal is crossed, ignoring the save (for testing)")]
    public bool AlwaysShow = false;

    [Header("Charge")]
    [Tooltip("The lowest % shown (level 1 of a world would be 0 %)")]
    [Range(0, 99)] public int MinCharge = 10;

    [Tooltip("Seconds for the bar to fill up to its %")]
    [Min(0.05f)] public float ChargeFillTime = 1.2f;

    [Header("Timing")]
    [Tooltip("The card can't be closed before this (avoids skipping it by mashing Jump)")]
    [Min(0f)] public float SkipAfter = 0.8f;

    [Min(0.01f)] public float FadeTime = 0.25f;

    [Tooltip("Seconds for the old screen to switch on (the order of the texts is in Power Card Boot, on the Card object)")]
    [Min(0.05f)] public float BootTime = 0.9f;

    [Header("Review (opened from the POWERS page of the menu)")]
    [Tooltip("Replaces the subtitle (// NEW POWER). Empty = keep the card's own subtitle")]
    public string ReviewSubtitle = "// POWER FILE";

    [Tooltip("Replaces JUMP TO CONTINUE. Empty = keep the normal text")]
    public string ReviewCloseText = "PRESS TO CLOSE";

    [Tooltip("The card can't be closed before this (shorter than Skip After: the player asked for the card)")]
    [Min(0f)] public float ReviewSkipAfter = 0.3f;

    [Header("Input (both optional)")]
    [Tooltip("The button that closes the card. Empty = the Jump action of the player")]
    public InputActionReference CloseAction;

    [Tooltip("The move stick switched off while the card is up. Empty = the Move action of the player")]
    public InputActionReference MoveAction;

    [Header("Diagram")]
    [Tooltip("The Render Texture the diagram camera draws into (RT_PowerDiagram)")]
    public RenderTexture DiagramTexture;

    [Tooltip("The Raw Image on the left of the card that shows the Render Texture")]
    public RawImage DiagramImage;

    [Tooltip("Where rigs are placed: far from the level so the game camera never sees them")]
    public Vector3 RigPosition = new Vector3(0f, -10000f, 0f);

    [Header("Old screen")]
    [Tooltip("Images with a PowerCardGrid material (background, diagram, glass). Each one gets its own copy and the card's clock")]
    public Graphic[] ScreenGraphics;

    [Header("Fonts (applied when the game starts)")]
    [Tooltip("Archivo Black")]
    public TMP_FontAsset TitleFont;

    [Tooltip("The title's material preset (bevel + glow). Empty = the font's own material")]
    public Material TitleMaterial;

    [Tooltip("The subtitle's material preset (soft glow). Empty = the font's own material")]
    public Material SubtitleMaterial;

    [Tooltip("Rajdhani SemiBold")]
    public TMP_FontAsset BodyFont;

    [Tooltip("Share Tech Mono")]
    public TMP_FontAsset MonoFont;

    [Header("Colours")]
    [Tooltip("Labels and lines (#8FE3FF)")]
    public Color Cyan = new Color(0.561f, 0.89f, 1f, 1f);

    [Tooltip("Main body text")]
    public Color Body = new Color(0.9f, 0.96f, 1f, 1f);

    [Header("Parts (made by the builder)")]
    [Tooltip("The whole card (with a Canvas Group). Hidden until a card opens")]
    public CanvasGroup CardGroup;
    public TMP_Text TitleText;
    public TMP_Text SubtitleText;
    public TMP_Text LabCodeText;
    public TMP_Text FileCodeText;
    public TMP_Text FigureText;
    public TMP_Text StatusTitleText;
    public TMP_Text FooterLeftText;
    public TMP_Text FooterRightText;
    public TMP_Text ChargeLabelText;
    public TMP_Text ChargePercentText;
    public Image ChargeFill;

    [Tooltip("Optional: lets the bar go from one colour to another (Bar End Colour in the data)")]
    public PowerCardBarGradient ChargeGradient;

    [Tooltip("Optional: the empty part of the bar. It takes the Accent and keeps its own transparency")]
    public Image ChargeBack;
    public TMP_Text NoteText;
    public TMP_Text ContinueText;

    [Tooltip("Other Rajdhani texts")]
    public TMP_Text[] BodyTexts;

    [Tooltip("Other Share Tech Mono texts (NOTE, CONTROL HINT...)")]
    public TMP_Text[] MonoTexts;

    [Tooltip("Where the status rows go (under the charge block)")]
    public Transform StatusRoot;
    public PowerCardRow RowTemplate;

    [Tooltip("Where the hint parts go (bottom box)")]
    public Transform HintRoot;

    [Tooltip("A hidden square key box (Image + child text)")]
    public GameObject KeyTemplate;

    [Tooltip("A hidden word text")]
    public TMP_Text WordTemplate;

    [Header("Sound (optional)")]
    [Tooltip("Your own sound when the card opens: an Audio Source WITH a clip (Play On Awake OFF).\nEmpty, or no clip = the PowerCardOpen sound of the Sfx prefab.")]
    public AudioSource OpenSound;

    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");

    private enum State { Hidden, Open, Closing }

    private State _state = State.Hidden;
    private PowerCardData _current;
    private PowerDiagramRig[] _rigs;
    private PowerDiagramRig _activeRig;
    private PowerCardRow[] _rows = new PowerCardRow[0];
    private Material[] _screenMaterials = new Material[0];
    private GameObject[] _hintObjects = new GameObject[0];
    private TMP_Text[] _keyTexts = new TMP_Text[0];
    private PowerCardData.HintPart[] _keyParts = new PowerCardData.HintPart[0];

    private CC_ELEMENTO _player;
    private InputAction _close;
    private InputAction _move;
    private bool _moveSwitchedOff;
    private bool _unfreezeNow;
    private float _time;
    private float _closeTime;
    private int _targetCharge;
    private int _shownCharge = -1;
    private bool _usingGamepad;
    private int _keyState = -1;

    private RectTransform _controlHint;   // the small CONTROL HINT label, on the left of the hint box
    private RectTransform _statusLine;    // the line under the status title
    private Vector2 _controlHome;
    private float _statusLineWidth;
    private float _hintWidth;

    private bool _ready;              // the set up is done (Start, or the first review)
    private bool _review;             // opened from the menu, not by a gate
    private string _continueText = "";

    // true from the opening to the end of the closing fade
    public bool IsReviewing => _review && _state != State.Hidden;

    // ------------------------------------------------------------------
    // SET UP
    // ------------------------------------------------------------------
    private void OnEnable()
    {
        ElementGate.NewPowerCrossed += OnNewPower;
    }

    private void OnDisable()
    {
        ElementGate.NewPowerCrossed -= OnNewPower;
    }

    private void Start()
    {
        SetUp();
    }

    // called by Start, or earlier by Review when the menu has just created the card
    private void SetUp()
    {
        if (_ready) return;
        _ready = true;

        _player = FindFirstObjectByType<CC_ELEMENTO>();

        _close = CloseAction != null ? CloseAction.action
            : (_player != null && _player.JumpAction != null ? _player.JumpAction.action : null);
        _move = MoveAction != null ? MoveAction.action
            : (_player != null && _player.MoveAction != null ? _player.MoveAction.action : null);

        if (CardGroup == null)
        {
            Debug.LogWarning("PowerCard: no Card Group linked, the card can't show.");
            enabled = false;
            return;
        }

        CardGroup.alpha = 0f;
        CardGroup.gameObject.SetActive(false);

        if (ContinueText != null) _continueText = ContinueText.text;

        // the menu pauses every sound: this one must still be heard during a review
        if (OpenSound != null) OpenSound.ignoreListenerPause = true;

        if (RowTemplate != null) RowTemplate.gameObject.SetActive(false);
        if (KeyTemplate != null) KeyTemplate.SetActive(false);
        if (WordTemplate != null) WordTemplate.gameObject.SetActive(false);

        FindLabels();
        ApplyFonts();
        CopyScreenMaterials();
        MakeRigs();
    }

    private void FindLabels()
    {
        if (HintRoot != null) _controlHint = HintRoot.parent.Find("ControlHint") as RectTransform;
        if (_controlHint != null) _controlHome = _controlHint.anchoredPosition;

        if (StatusTitleText != null) _statusLine = StatusTitleText.transform.parent.Find("StatusLine") as RectTransform;
        if (_statusLine != null) _statusLineWidth = _statusLine.sizeDelta.x;
    }

    // a long status title gets a longer line, never a shorter one
    private void FitStatusLine()
    {
        if (_statusLine == null) return;

        float width = Mathf.Max(_statusLineWidth, StatusTitleText.GetPreferredValues(StatusTitleText.text).x);
        _statusLine.sizeDelta = new Vector2(width, _statusLine.sizeDelta.y);
    }

    // a wide hint box (two keys) pushes the CONTROL HINT label to the left instead of covering it.
    // Unity sizes the box at the end of a frame, so its width is compared each frame and used once it has changed
    private void MakeRoomForHint()
    {
        if (_controlHint == null) return;

        const float gap = 5f;
        RectTransform box = (RectTransform)HintRoot;
        if (Mathf.Approximately(box.rect.width, _hintWidth)) return;

        _hintWidth = box.rect.width;
        _controlHint.anchoredPosition = _controlHome;

        Transform frame = box.parent;
        float boxLeft = frame.InverseTransformPoint(box.TransformPoint(box.rect.min)).x;
        float labelRight = frame.InverseTransformPoint(_controlHint.TransformPoint(_controlHint.rect.max)).x;
        float over = labelRight + gap - boxLeft;
        if (over > 0f) _controlHint.anchoredPosition = _controlHome + Vector2.left * over;
    }

    // own copies, so the project's materials are never changed by the game
    private void CopyScreenMaterials()
    {
        int count = ScreenGraphics != null ? ScreenGraphics.Length : 0;
        _screenMaterials = new Material[count];

        for (int i = 0; i < count; i++)
        {
            Graphic graphic = ScreenGraphics[i];
            if (graphic == null || !graphic.material.HasProperty(BootId)) continue;

            _screenMaterials[i] = new Material(graphic.material) { name = graphic.material.name + " (card)" };
            graphic.material = _screenMaterials[i];
        }
    }

    // the screen's own clock: Unity's shader clock stops while the game is frozen
    private void DriveScreen()
    {
        float boot = Mathf.Clamp01(_time / BootTime);

        for (int i = 0; i < _screenMaterials.Length; i++)
        {
            Material material = _screenMaterials[i];
            if (material == null) continue;

            Rect rect = ScreenGraphics[i].rectTransform.rect;
            material.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
            material.SetFloat(CardTimeId, _time);
            material.SetFloat(BootId, boot);
        }
    }

    // Rigs are made now (hidden) only for the gates of this level whose card was not seen yet, so nothing is
    // created when such a gate is crossed. A level with no gate makes nothing.
    private void MakeRigs()
    {
        _rigs = new PowerDiagramRig[Cards != null ? Cards.Length : 0];

        ElementGate[] gates = FindObjectsByType<ElementGate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < gates.Length; i++)
        {
            int index = IndexOf(gates[i].Element);
            if (index >= 0 && !PowerCardSave.Seen(gates[i].Element)) MakeRig(index);
        }
    }

    // any other rig (Always Show on a seen card, the POWERS menu) is made the first time its card opens
    private void MakeRig(int i)
    {
        PowerCardData data = Cards[i];
        if (data.DiagramRig == null || i >= _rigs.Length || _rigs[i] != null) return;

        PowerDiagramRig rig = Instantiate(data.DiagramRig, RigPosition + new Vector3(i * 100f, 0f, 0f), Quaternion.identity);
        rig.name = data.DiagramRig.name;
        rig.ApplyFont(MonoFont);
        rig.End();
        _rigs[i] = rig;
    }

    [ContextMenu("Apply Fonts Now")]
    public void ApplyFonts()
    {
        SetFont(TitleText, TitleFont);
        if (TitleText != null && TitleMaterial != null) TitleText.fontSharedMaterial = TitleMaterial;

        SetFont(SubtitleText, BodyFont);
        if (SubtitleText != null && SubtitleMaterial != null) SubtitleText.fontSharedMaterial = SubtitleMaterial;
        SetFont(ChargeLabelText, BodyFont);
        SetFont(ChargePercentText, BodyFont);
        SetFont(ContinueText, BodyFont);
        SetFont(WordTemplate, BodyFont);
        SetAll(BodyTexts, BodyFont);

        SetFont(LabCodeText, MonoFont);
        SetFont(FileCodeText, MonoFont);
        SetFont(FigureText, MonoFont);
        SetFont(StatusTitleText, MonoFont);
        SetFont(FooterLeftText, MonoFont);
        SetFont(FooterRightText, MonoFont);
        SetFont(NoteText, MonoFont);
        SetAll(MonoTexts, MonoFont);

        if (KeyTemplate != null) SetFont(KeyTemplate.GetComponentInChildren<TMP_Text>(true), BodyFont);
        if (RowTemplate != null)
        {
            SetFont(RowTemplate.Label, BodyFont);
            SetFont(RowTemplate.Badge, MonoFont);
        }
    }

    private static void SetFont(TMP_Text text, TMP_FontAsset font)
    {
        if (text != null && font != null) text.font = font;
    }

    private static void SetAll(TMP_Text[] texts, TMP_FontAsset font)
    {
        if (texts == null) return;
        for (int i = 0; i < texts.Length; i++) SetFont(texts[i], font);
    }

    // ------------------------------------------------------------------
    // OPEN
    // ------------------------------------------------------------------
    private void OnNewPower(PowerUpType element)
    {
        if (!enabled || _state != State.Hidden) return;
        if (!AlwaysShow && PowerCardSave.Seen(element)) return;

        int index = IndexOf(element);
        if (index < 0) return;     // no card for this power: nothing to show

        _review = false;
        PowerCardSave.MarkSeen(element);
        Show(index, -1);
    }

    // is there a card for this power? (also works on the prefab, before it is in the scene)
    public bool HasCard(PowerUpType element)
    {
        return IndexOf(element) >= 0;
    }

    // Opens the card from the menu. charge = the % to show, -1 = the same % as at the gate.
    public bool Review(PowerUpType element, int charge)
    {
        SetUp();
        if (!enabled || _state != State.Hidden) return false;

        int index = IndexOf(element);
        if (index < 0) return false;

        _review = true;
        Show(index, charge);
        return true;
    }

    // the menu was closed or left while the card was up
    public void CloseReview()
    {
        if (IsReviewing) Hide();
    }

    private int IndexOf(PowerUpType element)
    {
        if (Cards == null) return -1;

        for (int i = 0; i < Cards.Length; i++)
            if (Cards[i] != null && Cards[i].Element == element)
                return i;

        return -1;
    }

    private void Show(int index, int charge)
    {
        _current = Cards[index];
        MakeRig(index);

        Color accent = _current.Accent;

        TitleText.text = _current.Title;
        Material titleLook = _current.TitleMaterial != null ? _current.TitleMaterial : TitleMaterial;
        if (titleLook != null) TitleText.fontSharedMaterial = titleLook;
        SubtitleText.text = _review && !string.IsNullOrEmpty(ReviewSubtitle) ? ReviewSubtitle : _current.Subtitle;
        LabCodeText.text = _current.LabCode;
        FileCodeText.text = _current.FileCode;
        FigureText.text = _current.FigureLabel;
        if (StatusTitleText != null) StatusTitleText.text = _current.StatusTitle;
        FitStatusLine();
        if (FooterLeftText != null) FooterLeftText.text = _current.FooterLeft;
        if (FooterRightText != null) FooterRightText.text = _current.FooterRight;
        ChargeLabelText.text = _current.ChargeLabel;
        NoteText.text = _current.Note;
        NoteText.gameObject.SetActive(!string.IsNullOrEmpty(_current.Note));

        ChargePercentText.color = accent;
        ChargeFill.color = accent;
        if (ChargeGradient != null)
            ChargeGradient.Set(accent, _current.BarEndColour.a > 0f ? _current.BarEndColour : accent);
        if (ChargeBack != null) ChargeBack.color = new Color(accent.r, accent.g, accent.b, ChargeBack.color.a);
        ChargeFill.fillAmount = 0f;
        _targetCharge = charge >= 0 ? Mathf.Min(charge, 100) : ChargeFor(_current);
        _shownCharge = -1;
        SetChargeText(0);

        BuildRows(accent);
        BuildHint();

        // the left diagram
        _activeRig = _rigs != null && index < _rigs.Length ? _rigs[index] : null;
        if (DiagramImage != null)
        {
            DiagramImage.texture = DiagramTexture;
            DiagramImage.enabled = _activeRig != null && DiagramTexture != null;
        }
        if (_activeRig != null) _activeRig.Begin(DiagramTexture);

        _time = 0f;
        DriveScreen();

        CardGroup.alpha = 0f;
        CardGroup.gameObject.SetActive(true);
        if (ContinueText != null)
        {
            ContinueText.text = _review && !string.IsNullOrEmpty(ReviewCloseText) ? ReviewCloseText : _continueText;
            ContinueText.alpha = 0f;
        }

        _state = State.Open;
        _keyState = -1;
        if (!_review) Freeze();

        if (OpenSound != null && OpenSound.clip != null) OpenSound.Play();
        else Sfx.Play(SfxType.PowerCardOpen);
    }

    // MinCharge .. 99 (never 100: the power is only lent, it is acquired after the boss)
    private int ChargeFor(PowerCardData data)
    {
        if (data.UseFixedCharge) return data.FixedCharge;

        LevelManager manager = LevelManager.Instance;
        if (manager == null || manager.LevelNumberInWorld <= 0) return MinCharge;

        float percent = (manager.LevelNumberInWorld - 1) * 100f / Mathf.Max(1, manager.LevelsInWorld);
        return Mathf.Clamp(Mathf.RoundToInt(percent), MinCharge, 99);
    }

    private void BuildRows(Color accent)
    {
        if (RowTemplate == null || StatusRoot == null) return;

        Color warning = _current.WarningColour.a > 0f ? _current.WarningColour : accent;
        PowerCardData.StatusLine[] lines = _current.StatusLines ?? new PowerCardData.StatusLine[0];

        if (_rows.Length < lines.Length)
        {
            PowerCardRow[] grown = new PowerCardRow[lines.Length];
            for (int i = 0; i < grown.Length; i++)
                grown[i] = i < _rows.Length ? _rows[i] : Instantiate(RowTemplate, StatusRoot);
            _rows = grown;
        }

        for (int i = 0; i < _rows.Length; i++)
        {
            bool used = i < lines.Length;
            _rows[i].gameObject.SetActive(used);
            if (!used) continue;

            _rows[i].Set(lines[i].Label, lines[i].Badge, lines[i].Warning ? warning : Cyan, null, lines[i].Warning);
        }
    }

    private void BuildHint()
    {
        for (int i = 0; i < _hintObjects.Length; i++)
            if (_hintObjects[i] != null) Destroy(_hintObjects[i]);

        PowerCardData.HintPart[] parts = _current.Hint ?? new PowerCardData.HintPart[0];
        if (HintRoot == null || KeyTemplate == null || WordTemplate == null || parts.Length == 0)
        {
            _hintObjects = new GameObject[0];
            _keyTexts = new TMP_Text[0];
            return;
        }

        _hintObjects = new GameObject[parts.Length * 2];
        _keyTexts = new TMP_Text[parts.Length];
        _keyParts = parts;

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Key != PowerCardData.HintKey.None)
            {
                GameObject key = Instantiate(KeyTemplate, HintRoot);
                key.SetActive(true);
                _keyTexts[i] = key.GetComponentInChildren<TMP_Text>(true);
                _hintObjects[i * 2] = key;
            }

            if (!string.IsNullOrEmpty(parts[i].Word))
            {
                TMP_Text word = Instantiate(WordTemplate, HintRoot);
                word.gameObject.SetActive(true);
                word.text = parts[i].Word;
                _hintObjects[i * 2 + 1] = word.gameObject;
            }
        }
    }

    // ------------------------------------------------------------------
    // WHILE OPEN
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_state == State.Hidden) return;

        _time += Time.unscaledDeltaTime;
        DriveScreen();

        if (_state == State.Open)
        {
            // other scripts (PauseMenu) can set the time back to 1, so we keep it frozen
            // (during a review the menu does that itself)
            if (!_review) Freeze();

            float skipAfter = _review ? ReviewSkipAfter : SkipAfter;

            CardGroup.alpha = Mathf.Clamp01(_time / FadeTime);
            UpdateCharge();
            UpdateKeys();
            MakeRoomForHint();

            if (ContinueText != null && _time >= skipAfter)
                ContinueText.alpha = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin((_time - skipAfter) * 2.5f));

            if (_time >= skipAfter && ClosePressed())
            {
                _state = State.Closing;
                _closeTime = _time;

                // the game starts again in LateUpdate: the other scripts already read this frame's buttons
                // while the game was frozen, so the closing press can't turn into a jump
                _unfreezeNow = !_review;
            }

            return;
        }

        // closing
        float fade = (_time - _closeTime) / FadeTime;
        CardGroup.alpha = 1f - Mathf.Clamp01(fade);

        if (fade >= 1f) Hide();
    }

    // At a gate: the Jump action. In the menu the ball's actions are switched off, so the buttons are read directly.
    private bool ClosePressed()
    {
        if (!_review) return _close != null && _close.WasPressedThisFrame();

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
            || keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) return true;

        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
            || pad.startButton.wasPressedThisFrame)) return true;

        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }

    private void LateUpdate()
    {
        if (!_unfreezeNow) return;

        _unfreezeNow = false;
        Release();
    }

    private void UpdateCharge()
    {
        float t = Mathf.Clamp01((_time - FadeTime) / ChargeFillTime);
        t = 1f - (1f - t) * (1f - t) * (1f - t);   // fast then slow, like a charge settling

        float value = _targetCharge * t;
        ChargeFill.fillAmount = value / 100f;

        int whole = Mathf.RoundToInt(value);
        if (whole != _shownCharge) SetChargeText(whole);
    }

    private void SetChargeText(int value)
    {
        _shownCharge = value;
        ChargePercentText.SetText("{0}%", value);   // SetText with a number does not allocate
    }

    // shows keyboard or gamepad keys, following the last device the player touched
    private void UpdateKeys()
    {
        Gamepad pad = Gamepad.current;

        if (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed
            || pad.buttonNorth.isPressed || pad.leftStick.ReadValue().sqrMagnitude > 0.25f
            || pad.dpad.ReadValue().sqrMagnitude > 0.25f))
            _usingGamepad = true;
        else if (Keyboard.current != null && Keyboard.current.anyKey.isPressed)
            _usingGamepad = false;

        // first frame: a gamepad plugged in counts as the device in use
        if (_keyState < 0 && pad != null && Keyboard.current == null) _usingGamepad = true;

        int wanted = _usingGamepad ? 2 : 1;
        if (wanted == _keyState) return;
        _keyState = wanted;

        for (int i = 0; i < _keyTexts.Length; i++)
            if (_keyTexts[i] != null)
                _keyTexts[i].text = KeyText(_keyParts[i], _usingGamepad);
    }

    private string KeyText(PowerCardData.HintPart part, bool gamepad)
    {
        string custom = gamepad ? part.GamepadText : part.KeyboardText;
        if (!string.IsNullOrEmpty(custom)) return custom;

        InputActionReference action = ActionFor(part.Key);
        if (action == null || action.action == null) return "?";

        string device = gamepad ? "<Gamepad>" : "<Keyboard>";

        foreach (InputBinding binding in action.action.bindings)
        {
            if (binding.effectivePath == null || !binding.effectivePath.StartsWith(device)) continue;

            string name = InputControlPath.ToHumanReadableString(binding.effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice);

            return Pretty(name);
        }

        return "?";
    }

    // "Button South" = A (Xbox layout), the rest in capitals
    private static string Pretty(string name)
    {
        switch (name)
        {
            case "Button South": return "A";
            case "Button East": return "B";
            case "Button West": return "X";
            case "Button North": return "Y";
            case "Left Shoulder": return "LB";
            case "Right Shoulder": return "RB";
            case "Left Trigger": return "LT";
            case "Right Trigger": return "RT";
            default: return name.ToUpperInvariant();
        }
    }

    private InputActionReference ActionFor(PowerCardData.HintKey key)
    {
        if (_player == null) return null;

        switch (key)
        {
            case PowerCardData.HintKey.Move: return _player.MoveAction;
            case PowerCardData.HintKey.Jump: return _player.JumpAction;
            case PowerCardData.HintKey.Dash: return _player.DashAction;
            case PowerCardData.HintKey.GroundPound: return _player.GroundPoundAction;
            case PowerCardData.HintKey.GravityFlip: return _player.GravityFlipAction;
            case PowerCardData.HintKey.Glide: return _player.GlideAction;
            default: return null;
        }
    }

    // ------------------------------------------------------------------
    // CLOSE
    // ------------------------------------------------------------------
    private void Hide()
    {
        _state = State.Hidden;
        _review = false;
        CardGroup.alpha = 0f;
        CardGroup.gameObject.SetActive(false);

        if (_activeRig != null) _activeRig.End();
        _activeRig = null;
    }

    // time stops (the level clock too) and the ball ignores the move stick
    private void Freeze()
    {
        if (Time.timeScale != 0f) Time.timeScale = 0f;

        if (_move != null && _move.enabled)
        {
            _move.Disable();
            _moveSwitchedOff = true;
        }
    }

    private void Release()
    {
        Time.timeScale = 1f;

        if (_moveSwitchedOff && _move != null) _move.Enable();
        _moveSwitchedOff = false;
    }

    // never leave the game frozen if the scene changes while the card is up
    private void OnDestroy()
    {
        if (_state == State.Open && !_review) Release();

        for (int i = 0; i < _screenMaterials.Length; i++)
            if (_screenMaterials[i] != null) Destroy(_screenMaterials[i]);
    }

    // ------------------------------------------------------------------
    // TESTS
    // ------------------------------------------------------------------
    [ContextMenu("Reset Seen Cards (save)")]
    private void ResetSeen()
    {
        PowerCardSave.ResetAll();
        Debug.Log("PowerCard: every power card will show again.");
    }

    [ContextMenu("Show First Card (Play Mode)")]
    private void ShowFirst()
    {
        if (!Application.isPlaying || _state != State.Hidden || Cards == null || Cards.Length == 0) return;
        _review = false;
        Show(0, -1);
    }
}
