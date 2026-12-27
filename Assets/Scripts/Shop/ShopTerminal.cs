using System;
using System.Collections.Generic;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The skin shop menu: a slate in the style of the power cards, with a periodic table to choose from.
// Left = the selected element, big and turning. Right = the table, the "?" square and the molecules, then a note.
// Put it on an object that stays ACTIVE (the ShopCanvas) and give it the panel to show and hide.
//
// Controls: arrows, WASD, d-pad or left stick = move in the table. Enter/Space/A = buy or equip. Esc/Backspace/B = back.
// Q/E or the right stick = turn the ball. Mouse: point at a square, click to buy or equip.
// While it is open the game is frozen (Time.timeScale = 0), like the level select.
//
// The skins find their square by themselves (Number, in the Skin Catalog). Secret skins that are not earned yet are
// NOT shown at all: their square looks like any other dark element.
// SETUP: GameObject > Elemento > Hub > Skin Shop builds and links everything.
public class ShopTerminal : MonoBehaviour
{
    [Serializable]
    public class Cell
    {
        public RectTransform Root;
        public Image Fill;
        public Image Outline;
        public RawImage Thumb;
        public TMP_Text Symbol;
    }

    [Header("Data")]
    public SkinCatalog Catalog;

    [Header("Links")]
    public GameObject Panel;
    public RawImage PreviewImage;
    public Camera PreviewCamera;
    public Renderer PreviewBall;
    [Tooltip("Takes one picture of the small balls when the menu opens.")]
    public Camera ThumbCamera;
    [Tooltip("The small balls, in a square block: one per square of the menu.")]
    public Renderer[] ThumbBalls;

    [Header("Words")]
    [Tooltip("The note when the menu opens.")]
    public string FirstNote = "Select an element.";
    public string EquippedWord = "EQUIPPED";
    public string OwnedWord = "OWNED";
    public string MysteryWord = "UNDISCOVERED";
    public string BuyWord = "BUY";
    public string EquipWord = "EQUIP";
    public string ConfirmWord = "CONFIRM";
    public string ForSaleWord = "FOR SALE";
    [Tooltip("{0} = skins owned, {1} = all the skins.")]
    public string SkinCountFormat = "DATA // SKINS {0} / {1}";
    [Header("The ultimate skin, before it is earned")]
    public string MysterySymbol = "?";
    public string MysteryName = "?????????";
    public string MysteryNote = "Something is missing under francium.";
    public string MysteryDenied = "Not for sale. 118 elements came before it.";

    [Header("Notes")]
    [Tooltip("{0} = the name of the skin.")]
    public string EquippedNote = "{0} equipped.";
    [Tooltip("{0} = the name of the skin.")]
    public string NewSkinNote = "Synthesis complete. {0} equipped.";
    [Tooltip("{0} = the price, {1} = the money's name.")]
    public string AskNote = "Synthesize for {0} {1}? Press again to confirm.";
    [Tooltip("{0} = how many are missing, {1} = the money's name.")]
    public string DeniedNote = "Access denied. {0} more {1} needed.";

    [Header("Button names")]
    public string BuyKey = "ENTER";
    public string BackKey = "ESC";
    public string TurnKey = "Q / E";
    public string PadBuyKey = "A";
    public string PadBackKey = "B";
    public string PadTurnKey = "R STICK";
    [Tooltip("{0} = the button, {1} = the word.")]
    public string HintFormat = "<color=#FF9BEE>[{0}]</color> {1}";

    [Header("Colours")]
    public Color AccentColor = new Color(1f, 0.54f, 0.92f);
    public Color EquippedColor = new Color(1f, 0.851f, 0.4f);
    public Color OwnedColor = new Color(0.561f, 0.89f, 1f);
    [Tooltip("The outline of a skin that is still for sale.")]
    public Color ForSaleColor = new Color(0.561f, 0.89f, 1f, 0.45f);
    public Color SelectedFill = new Color(0.29f, 0.09f, 0.26f, 1f);
    public Color OwnedFill = new Color(0.05f, 0.2f, 0.28f, 1f);
    public Color ForSaleFill = new Color(0.015f, 0.07f, 0.105f, 1f);

    [Header("Places (pixels, from the top left of the slate)")]
    [Tooltip("Hydrogen's square.")]
    public Vector2 TableStart = new Vector2(402f, 210f);
    [Tooltip("From one square to the next.")]
    public float TableStep = 57.6f;
    public float SquareSize = 54f;
    [Tooltip("The square of the ultimate skin.")]
    public Rect MysteryPlace = new Rect(402f, 632f, 70f, 70f);
    [Tooltip("The first molecule. The next ones go to the right.")]
    public Rect MoleculePlace = new Rect(978f, 632f, 106f, 70f);
    public float MoleculeStep = 115.2f;

    [Header("Feel")]
    [Tooltip("On = a purchase needs a second press.")]
    public bool ConfirmPurchase = true;
    [Min(0f)] public float AutoSpin = 45f;
    [Min(0f)] public float ManualSpin = 180f;
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.12f;
    [Range(256, 1024)] public int PreviewResolution = 768;
    [Tooltip("Seconds of the old-screen start-up. 0 = opens at once.")]
    [Min(0f)] public float BootTime = 0.45f;

    [Header("Parts (made by the builder)")]
    [Tooltip("Everything written on the slate. It fades in after the frame.")]
    public CanvasGroup Content;
    [Tooltip("Images that use the PowerCardGrid shader. Each one gets its own copy and the menu's clock.")]
    public Graphic[] ScreenGraphics;
    public Cell[] Cells;
    [Tooltip("The big letters of the left tile.")]
    public TMP_Text SymbolText;
    public TMP_Text NumberText;
    public TMP_Text CountText;
    public TMP_Text BankText;
    public TMP_Text NameText;
    public TMP_Text StatusText;
    public TMP_Text PriceText;
    public TMP_Text NoteText;
    public TMP_Text BuyHint;
    public TMP_Text SpinHint;
    public TMP_Text BackHint;

    public bool IsOpen { get; private set; }

    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");
    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");

    private ShopPortal _portal;
    private CC_ELEMENTO _player;
    private CabinetMenu _menu;
    private RenderTexture _previewTexture;
    private RenderTexture _thumbTexture;
    private Material _previewMaterial;
    private bool _previewHasClock;
    private Material[] _screenMaterials;
    private readonly List<int> _shown = new List<int>();   // the skins on screen: _shown[i] is drawn by Cells[i]
    private int _selected;           // place in _shown
    private int _confirming = -1;
    private Vector2Int _heldDirection;
    private float _nextRepeat;
    private int _openedFrame;
    private int _thumbFrames;
    private float _time;
    private bool _closing;
    private bool _usingPad;
    private string _message = "";
    private Vector2 _lastMouse;
    private CursorLockMode _previousLockMode;
    private bool _previousCursorVisible;

    private void Awake()
    {
        if (Panel != null) Panel.SetActive(false);
        if (PreviewCamera != null) PreviewCamera.enabled = false;
        if (ThumbCamera != null) ThumbCamera.enabled = false;
        CopyScreenMaterials();
    }

    private void OnDestroy()
    {
        if (IsOpen || _closing) Time.timeScale = 1f;

        Release(PreviewCamera, _previewTexture);
        Release(ThumbCamera, _thumbTexture);
        if (_previewMaterial != null) Destroy(_previewMaterial);

        if (_screenMaterials == null) return;
        foreach (Material material in _screenMaterials)
            if (material != null) Destroy(material);
    }

    private static void Release(Camera user, RenderTexture texture)
    {
        if (texture == null) return;
        if (user != null) user.targetTexture = null;
        texture.Release();
        Destroy(texture);
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    public void Open(ShopPortal portal, CC_ELEMENTO player)
    {
        if (IsOpen || _closing || Time.timeScale == 0f) return;

        if (Catalog == null || Catalog.Count == 0 || Panel == null || Cells == null || Cells.Length == 0)
        {
            Debug.LogWarning("ShopTerminal: Catalog, Panel or Cells is missing. Run GameObject > Elemento > Hub > Skin Shop.", this);
            return;
        }

        _portal = portal;
        _player = player;

        // stop the ball, so it does not keep rolling when the screen closes
        if (player != null && player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.BaseVelocity = Vector3.zero;

        // the pause menu must not also react to Escape
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null) _menu.enabled = false;

        _previousLockMode = Cursor.lockState;
        _previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        _usingPad = Gamepad.current != null
                    && (Keyboard.current == null || Gamepad.current.lastUpdateTime > Keyboard.current.lastUpdateTime);

        IsOpen = true;
        Time.timeScale = 0f;
        Panel.SetActive(true);
        StartPreview();

        _time = 0f;
        Arrange();
        _selected = Mathf.Max(0, _shown.IndexOf(Catalog.EquippedIndex));
        _confirming = -1;
        _heldDirection = Vector2Int.zero;
        _message = FirstNote;
        _openedFrame = Time.frameCount;

        AnimateScreen();
        ShowPreview();
        ShowThumbs();
        Redraw();
        Sfx.Play(SfxType.MenuOpen);
    }

    public void Close()
    {
        if (!IsOpen) return;

        Sfx.Play(SfxType.MenuClose);
        IsOpen = false;
        _closing = true;   // time restarts at the end of the frame, so the same press is not also a jump
        Panel.SetActive(false);
        if (PreviewCamera != null) PreviewCamera.enabled = false;
        HideThumbs();

        Cursor.lockState = _previousLockMode;
        Cursor.visible = _previousCursorVisible;
    }

    private void LateUpdate()
    {
        if (!_closing) return;

        _closing = false;
        Time.timeScale = 1f;
        if (_menu != null) _menu.enabled = true;
    }

    // ------------------------------------------------------------------
    // INPUT
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!IsOpen) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        _time += Time.unscaledDeltaTime;
        AnimateScreen();
        SpinPreview(keys, pad);

        // the small balls only need one picture
        if (_thumbFrames > 0 && --_thumbFrames == 0) HideThumbs();

        if (Time.frameCount == _openedFrame) return;

        bool keyBack = keys != null && (keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame);
        bool padBack = pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        if (keyBack || padBack)
        {
            Close();
            return;
        }

        bool keyBuy = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame);
        bool padBuy = pad != null && pad.buttonSouth.wasPressedThisFrame;
        if (keyBuy || padBuy)
        {
            _usingPad = padBuy;
            BuyOrEquip();
            return;
        }

        if (UpdateMouse()) return;

        Move(keys, pad);
    }

    // true = the mouse clicked something this frame
    private bool UpdateMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        Vector2 position = mouse.position.ReadValue();
        bool moved = (position - _lastMouse).sqrMagnitude > 1f;
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        _lastMouse = position;

        if (!moved && !clicked) return false;

        if (clicked && Contains(BackHint, position))
        {
            Close();
            return true;
        }

        if (clicked && Contains(BuyHint, position))
        {
            BuyOrEquip();
            return true;
        }

        for (int i = 0; i < _shown.Count; i++)
        {
            // null camera: the canvas is Screen Space Overlay
            if (!RectTransformUtility.RectangleContainsScreenPoint(Cells[i].Root, position, null)) continue;

            if (i != _selected) Select(i);
            if (clicked) BuyOrEquip();
            return clicked;
        }

        return false;
    }

    private static bool Contains(TMP_Text text, Vector2 position)
    {
        return text != null && RectTransformUtility.RectangleContainsScreenPoint(text.rectTransform, position, null);
    }

    private void Move(Keyboard keys, Gamepad pad)
    {
        Vector2Int direction = Vector2Int.zero;

        if (keys != null)
        {
            if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) direction = Vector2Int.left;
            else if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) direction = Vector2Int.right;
            else if (keys.upArrowKey.isPressed || keys.wKey.isPressed) direction = Vector2Int.up;
            else if (keys.downArrowKey.isPressed || keys.sKey.isPressed) direction = Vector2Int.down;
        }

        bool byPad = false;
        if (pad != null && direction == Vector2Int.zero)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (pad.dpad.left.isPressed) stick = Vector2.left;
            else if (pad.dpad.right.isPressed) stick = Vector2.right;
            else if (pad.dpad.up.isPressed) stick = Vector2.up;
            else if (pad.dpad.down.isPressed) stick = Vector2.down;

            if (stick.magnitude > 0.5f)
            {
                byPad = true;
                if (Mathf.Abs(stick.x) > Mathf.Abs(stick.y)) direction = stick.x > 0f ? Vector2Int.right : Vector2Int.left;
                else direction = stick.y > 0f ? Vector2Int.up : Vector2Int.down;
            }
        }

        if (direction == Vector2Int.zero)
        {
            _heldDirection = Vector2Int.zero;
            return;
        }

        bool newPress = direction != _heldDirection;
        if (!newPress && Time.unscaledTime < _nextRepeat) return;

        _usingPad = byPad;
        _heldDirection = direction;
        _nextRepeat = Time.unscaledTime + (newPress ? HoldDelay : HoldRepeat);

        int next = FindNext(direction);
        if (next != _selected) Select(next);
    }

    // The closest skin in that direction: the empty squares are jumped over
    private int FindNext(Vector2Int direction)
    {
        Vector2 from = Cells[_selected].Root.anchoredPosition;
        int best = _selected;
        float bestScore = float.MaxValue;

        for (int i = 0; i < _shown.Count; i++)
        {
            if (i == _selected) continue;

            Vector2 way = Cells[i].Root.anchoredPosition - from;
            float ahead = way.x * direction.x + way.y * direction.y;
            if (ahead < SquareSize * 0.5f) continue;

            float aside = Mathf.Abs(way.x * direction.y) + Mathf.Abs(way.y * direction.x);
            float score = ahead + aside * 2f;
            if (score >= bestScore) continue;

            bestScore = score;
            best = i;
        }

        return best;
    }

    // ------------------------------------------------------------------
    // THE TABLE: each skin goes to its square
    // ------------------------------------------------------------------
    private void Arrange()
    {
        _shown.Clear();
        int molecules = 0;

        for (int i = 0; i < Catalog.Count; i++)
        {
            if (Catalog.IsHidden(i)) continue;

            if (_shown.Count >= Cells.Length)
            {
                Debug.LogWarning("ShopTerminal: more skins than Cells (" + Cells.Length + "). The last ones are not shown.", this);
                break;
            }

            PlaceCell(Cells[_shown.Count], Catalog.Skins[i], Catalog.IsMystery(i), ref molecules);
            _shown.Add(i);
        }

        for (int i = 0; i < Cells.Length; i++)
            Cells[i].Root.gameObject.SetActive(i < _shown.Count);
    }

    private void PlaceCell(Cell cell, SkinCatalog.Skin skin, bool mystery, ref int molecules)
    {
        Rect place;
        bool molecule = skin.Kind == SkinCatalog.SkinKind.Molecule;

        if (skin.Source == SkinCatalog.SkinSource.AllSecretLevels) place = MysteryPlace;
        else if (molecule)
        {
            place = MoleculePlace;
            place.x += MoleculeStep * molecules++;
        }
        else
        {
            Vector2Int square = PeriodicTable.Place(skin.Number);
            place = new Rect(TableStart.x + square.x * TableStep, TableStart.y + square.y * TableStep, SquareSize, SquareSize);
        }

        cell.Root.anchoredPosition = new Vector2(place.x, -place.y);
        cell.Root.sizeDelta = new Vector2(place.width, place.height);

        // the letters: top left of an element, under a molecule, in the middle for the mystery
        cell.Symbol.alignment = mystery ? TextAlignmentOptions.Center : molecule ? TextAlignmentOptions.Bottom : TextAlignmentOptions.TopLeft;
        cell.Symbol.fontSize = mystery ? place.height * 0.7f : molecule ? 17f : 18f;
        cell.Symbol.text = mystery ? MysterySymbol : skin.ShownSymbol;

        RectTransform thumb = cell.Thumb.rectTransform;
        float size = molecule ? place.height * 0.64f : place.height * 0.7f;
        Vector2 corner = molecule ? new Vector2(0.5f, 1f) : new Vector2(1f, 0f);
        thumb.anchorMin = thumb.anchorMax = thumb.pivot = corner;
        thumb.anchoredPosition = molecule ? new Vector2(0f, -2f) : new Vector2(-2f, 2f);
        thumb.sizeDelta = new Vector2(size, size);
        cell.Thumb.enabled = !mystery && skin.Material != null;
    }

    // ------------------------------------------------------------------
    // CHOOSE, BUY, EQUIP
    // ------------------------------------------------------------------
    private int SkinIndex => _shown[_selected];

    private void Select(int place)
    {
        _selected = place;
        _confirming = -1;
        _message = Catalog.IsMystery(SkinIndex) ? MysteryNote : Catalog.Skins[SkinIndex].Description;
        ShowPreview();
        Redraw();
        Sfx.Play(SfxType.MenuMove);
    }

    private void BuyOrEquip()
    {
        SkinCatalog.Skin skin = Catalog.Skins[SkinIndex];
        string money = Catalog.Currency.ToString().ToLowerInvariant();

        if (Catalog.IsMystery(SkinIndex))
        {
            _message = MysteryDenied;
            Sfx.Play(SfxType.MenuDeny);
        }
        else if (Catalog.IsOwned(SkinIndex))
        {
            Equip(skin);
            _message = string.Format(EquippedNote, skin.Name);
            Sfx.Play(SfxType.SkinEquip);
        }
        else if (ShopSave.Balance(Catalog.Currency) < skin.Price)
        {
            _message = string.Format(DeniedNote, skin.Price - ShopSave.Balance(Catalog.Currency), money);
            Sfx.Play(SfxType.MenuDeny);
        }
        else if (ConfirmPurchase && _confirming != _selected)
        {
            _confirming = _selected;
            _message = string.Format(AskNote, skin.Price, money);
            Sfx.Play(SfxType.MenuConfirm);
        }
        else if (ShopSave.TryBuy(skin, Catalog.Currency))
        {
            Equip(skin);
            _message = string.Format(NewSkinNote, skin.Name);
            Sfx.Play(SfxType.ShopPurchase);
        }

        Redraw();
    }

    private void Equip(SkinCatalog.Skin skin)
    {
        _confirming = -1;
        ShopSave.Equip(skin.Id);

        // the ball in the hub changes right away
        if (_player != null)
        {
            BallVisuals visuals = _player.GetComponentInChildren<BallVisuals>();
            if (visuals != null) visuals.RefreshSkin();
        }

        if (_portal != null) _portal.RefreshDisplay();
    }

    // ------------------------------------------------------------------
    // PREVIEW AND SMALL PICTURES
    // ------------------------------------------------------------------
    private void StartPreview()
    {
        if (PreviewCamera == null || PreviewImage == null) return;

        if (_previewTexture == null)
        {
            // the smaller copies (mip maps) are read by the PowerCardGrid shader as a soft glow
            _previewTexture = new RenderTexture(PreviewResolution, PreviewResolution, 24, RenderTextureFormat.DefaultHDR);
            _previewTexture.useMipMap = true;
            _previewTexture.autoGenerateMips = true;
            _previewTexture.filterMode = FilterMode.Trilinear;
            PreviewCamera.targetTexture = _previewTexture;
            PreviewImage.texture = _previewTexture;
        }

        PreviewCamera.enabled = true;
    }

    private void ShowPreview()
    {
        if (PreviewBall == null) return;

        // the mystery keeps its look secret
        Material source = Catalog.IsMystery(SkinIndex) ? null : Catalog.Skins[SkinIndex].Material;
        PreviewBall.enabled = source != null;
        if (source == null) return;

        if (_previewMaterial != null) Destroy(_previewMaterial);

        // a private copy, so we can animate it while the game time is frozen
        _previewMaterial = new Material(source);
        _previewHasClock = _previewMaterial.HasProperty(ExtraTimeId);
        PreviewBall.sharedMaterial = _previewMaterial;
    }

    // every skin shows its REAL look, bought or not
    private void ShowThumbs()
    {
        if (ThumbCamera == null || ThumbBalls == null || ThumbBalls.Length == 0) return;

        // the balls stand in a square block: 36 balls = 6 x 6
        int side = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(ThumbBalls.Length)));

        if (_thumbTexture == null)
        {
            const int size = 96;
            _thumbTexture = new RenderTexture(size * side, size * side, 16, RenderTextureFormat.ARGB32);
            _thumbTexture.antiAliasing = 4;
            ThumbCamera.targetTexture = _thumbTexture;

            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i].Thumb.texture = _thumbTexture;
                Cells[i].Thumb.uvRect = new Rect((float)(i % side) / side, 1f - (float)(i / side + 1) / side, 1f / side, 1f / side);
            }
        }

        for (int i = 0; i < ThumbBalls.Length; i++)
        {
            if (ThumbBalls[i] == null) continue;

            Material material = i < _shown.Count && !Catalog.IsMystery(_shown[i]) ? Catalog.Skins[_shown[i]].Material : null;
            ThumbBalls[i].enabled = material != null;
            if (material != null) ThumbBalls[i].sharedMaterial = material;
        }

        ThumbCamera.enabled = true;
        _thumbFrames = 3;
    }

    private void HideThumbs()
    {
        _thumbFrames = 0;
        if (ThumbCamera != null) ThumbCamera.enabled = false;
        if (ThumbBalls == null) return;

        foreach (Renderer ball in ThumbBalls)
            if (ball != null) ball.enabled = false;
    }

    private void SpinPreview(Keyboard keys, Gamepad pad)
    {
        if (PreviewBall == null) return;

        float manual = 0f;
        if (keys != null)
        {
            if (keys.qKey.isPressed) manual += 1f;
            if (keys.eKey.isPressed) manual -= 1f;
        }
        if (pad != null)
        {
            float stick = pad.rightStick.ReadValue().x;
            if (Mathf.Abs(stick) > 0.3f) manual -= stick;
        }

        float speed = manual != 0f ? manual * ManualSpin : AutoSpin;
        PreviewBall.transform.Rotate(0f, speed * Time.unscaledDeltaTime, 0f, Space.World);

        if (_previewHasClock && _previewMaterial != null)
            _previewMaterial.SetFloat(ExtraTimeId, Time.unscaledTime);
    }

    // ------------------------------------------------------------------
    // THE OLD-SCREEN LOOK (shader clock, start-up)
    // ------------------------------------------------------------------
    private void CopyScreenMaterials()
    {
        int count = ScreenGraphics != null ? ScreenGraphics.Length : 0;
        _screenMaterials = new Material[count];

        for (int i = 0; i < count; i++)
        {
            Graphic graphic = ScreenGraphics[i];
            if (graphic == null || !graphic.material.HasProperty(BootId)) continue;

            // a private copy: the project's material is never changed
            _screenMaterials[i] = new Material(graphic.material);
            graphic.material = _screenMaterials[i];
        }
    }

    private void AnimateScreen()
    {
        float boot = BootTime > 0f ? Mathf.Clamp01(_time / BootTime) : 1f;

        for (int i = 0; i < _screenMaterials.Length; i++)
        {
            Material material = _screenMaterials[i];
            if (material == null) continue;

            Rect rect = ScreenGraphics[i].rectTransform.rect;
            material.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
            material.SetFloat(CardTimeId, _time);
            material.SetFloat(BootId, boot);
        }

        if (Content != null)
            Content.alpha = Mathf.Clamp01((boot - 0.4f) / 0.6f);
    }

    // ------------------------------------------------------------------
    // WRITING (only when something changes, never every frame)
    // ------------------------------------------------------------------
    private void Redraw()
    {
        int worn = Catalog.EquippedIndex;
        int balance = ShopSave.Balance(Catalog.Currency);
        int owned = 0;
        int total = 0;

        for (int i = 0; i < _shown.Count; i++)
        {
            int index = _shown[i];
            bool mine = Catalog.IsOwned(index);
            if (mine) owned++;
            if (!Catalog.IsMystery(index)) total++;   // the count never tells that something is missing
            DrawCell(Cells[i], i == _selected, index == worn, mine);
        }

        // the outline of the selected square must not be hidden by its neighbours
        Cells[_selected].Root.SetAsLastSibling();

        SkinCatalog.Skin skin = Catalog.Skins[SkinIndex];
        bool mystery = Catalog.IsMystery(SkinIndex);
        bool have = Catalog.IsOwned(SkinIndex);
        bool equipped = SkinIndex == worn;

        Write(SymbolText, mystery ? MysterySymbol : skin.ShownSymbol);
        Write(NumberText, mystery ? "" : skin.ShownNumber);
        Write(NameText, mystery ? MysteryName : skin.Name);
        Write(StatusText, mystery ? MysteryWord : equipped ? EquippedWord : have ? OwnedWord : ForSaleWord);
        Write(PriceText, mystery || have ? "-" : skin.Price.ToString());
        Write(CountText, string.Format(SkinCountFormat, owned, total));
        Write(BankText, balance.ToString());
        Write(NoteText, _message);

        string action = mystery ? MysteryWord
            : equipped ? EquippedWord
            : have ? EquipWord
            : _confirming == _selected ? ConfirmWord : BuyWord;
        Write(BuyHint, string.Format(HintFormat, _usingPad ? PadBuyKey : BuyKey, action));
        Write(SpinHint, string.Format(HintFormat, _usingPad ? PadTurnKey : TurnKey, "SPIN"));
        Write(BackHint, string.Format(HintFormat, _usingPad ? PadBackKey : BackKey, "BACK"));
    }

    private void DrawCell(Cell cell, bool selected, bool worn, bool mine)
    {
        cell.Fill.color = selected ? SelectedFill : mine ? OwnedFill : ForSaleFill;
        cell.Outline.color = selected ? AccentColor : worn ? EquippedColor : mine ? OwnedColor : ForSaleColor;
    }

    private static void Write(TMP_Text text, string words)
    {
        if (text != null) text.text = words;
    }

    // ------------------------------------------------------------------
    // TESTING (right click the component title, or its three dots)
    // ------------------------------------------------------------------
    [ContextMenu("Testing/Give 10 test money")]
    private void GiveTestMoney()
    {
        if (Catalog == null) return;
        ShopSave.AddTestMoney(Catalog.Currency, 10);
        if (IsOpen) Redraw();
    }

    [ContextMenu("Testing/Reset shop (purchases and test money)")]
    private void ResetShop()
    {
        if (Catalog == null) return;
        ShopSave.Reset(Catalog);
        if (IsOpen) Redraw();
    }
}
