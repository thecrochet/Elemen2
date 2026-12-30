using System;
using System.Collections.Generic;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TRANSMUTE.EXE, the skin shop: a showroom at the real CPU socket. The list is on the left, the very big ball on the right.
// This script is the head: it opens and closes, reads the buttons, writes the list and the plate, buys and equips.
//   ShopCamera = the flight, ShopStage = the big ball, the roll and the missing pieces, ShopSynthesis = the show when a skin is bought.
//   They only move when this script tells them.
// Put it on an object that stays ACTIVE (the ShopCanvas), with ShopCamera on the same object.
//
// Controls: up / down (arrows, W S, d-pad, left stick) = the list. Enter / Space / A = buy or wear. Esc / Backspace / B = leave.
// Q / E or the right stick = turn the ball. Mouse: click a line to choose it, click it again (or the button) to buy or wear, wheel = scroll.
// The game is frozen (Time.timeScale = 0) from the first frame until the camera is back: no button ever reaches the ball.
//
// Only the skins of the shop are listed. The secret ones and the ultimate one belong to the menu page TRANSMUTATIONS.
// SETUP: GameObject > Elemento > Hub > Skin Shop builds and links everything.
[DisallowMultipleComponent]
public class ShopTerminal : MonoBehaviour
{
    [Header("Data")]
    public SkinCatalog Catalog;

    [Header("Words: the list")]
    public string ArchiveWord = "SPECIMEN ARCHIVE";
    public string TitleWord = "TRANSMUTE.EXE";
    [Tooltip("{0} = skins owned, {1} = all the skins of the shop.")]
    public string SampleCountFormat = "SAMPLES {0} / {1}";
    public string UnstableGroup = "UNSTABLE SAMPLES";
    public string StableGroup = "STABLE SAMPLES";
    public string ActiveWord = "ACTIVE";
    public string SynthesizedWord = "SYNTHESIZED";
    [Tooltip("{0} = the note.")]
    public string NoteFormat = "<color=#FF9BEE>NOTE:</color> {0}";

    [Header("Words: the plate under the ball")]
    [Tooltip("{0} = the atomic number.")]
    public string NumberFormat = "No. {0}";
    public string MoleculeWord = "Molecule";
    [Tooltip("The state of the skin you wear.")]
    public string OwnedAndActive = "SYNTHESIZED // ACTIVE";
    public string SynthesizeWord = "SYNTHESIZE";
    public string ConfirmWord = "CONFIRM";
    public string WearWord = "TRANSMUTE";

    [Header("Words: while buying")]
    public string StabilizingWord = "STABILIZING...";
    [Tooltip("The big stamp.")]
    public string StableWord = "STABLE";
    [Tooltip("{0} = skins owned, {1} = all the skins of the shop.")]
    public string SecuredFormat = "SAMPLE {0} / {1} SECURED";

    [Header("Words: the notes")]
    [Tooltip("{0} = the name of the skin.")]
    public string ActiveNote = "{0} is active.";
    [Tooltip("{0} = the name of the skin.")]
    public string BoughtNote = "Synthesis complete. {0} is active.";
    [Tooltip("{0} = the price, {1} = the money's name.")]
    public string AskNote = "Synthesize for {0} {1}? Press again to confirm.";
    [Tooltip("{0} = how many are missing, {1} = the money's name.")]
    public string DeniedNote = "Access denied. {0} more {1} needed.";

    [Header("Button names")]
    public string BuyKey = "ENTER";
    public string BackKey = "ESC";
    public string TurnKey = "Q / E";
    public string UpKey = "UP";
    public string DownKey = "DOWN";
    public string PadBuyKey = "A";
    public string PadBackKey = "B";
    public string PadSpinKey = "RIGHT STICK";
    public string PadUpKey = "UP";
    public string PadDownKey = "DOWN";
    [Tooltip("{0} = the button, {1} = the word.")]
    public string KeyFormat = "[{0}] {1}";
    public string UpHintWord = "ROLL BACK";
    public string DownHintWord = "ROLL NEXT";
    public string SpinHintWord = "SPIN";
    public string BackHintWord = "LEAVE";

    [Header("Colours")]
    public Color GroupColor = new Color(1f, 0.608f, 0.933f);
    public Color UnstableColor = new Color(0.78f, 0.86f, 0.9f);
    public Color StableColor = new Color(0.561f, 0.89f, 1f);
    public Color ActiveColor = new Color(1f, 0.608f, 0.933f);
    public Color SelectedColor = Color.white;

    [Header("Feel")]
    [Tooltip("On = a purchase needs a second press.")]
    public bool ConfirmPurchase = true;
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.12f;
    [Tooltip("Lines kept visible above and below the selected one while the list scrolls.")]
    [Range(0, 5)] public int ScrollMargin = 2;
    [Tooltip("The slate starts this many seconds after the camera leaves.")]
    [Min(0f)] public float SlateDelay = 0.2f;
    [Tooltip("Seconds of the old-screen start-up. 0 = opens at once.")]
    [Min(0f)] public float BootTime = 0.45f;

    [Header("Parts (made by the builder)")]
    public ShopCamera View;
    public ShopStage Stage;
    [Tooltip("The show when a skin is bought or worn. Empty = no show, the skin is just bought.")]
    public ShopSynthesis Synthesis;
    public GameObject Panel;
    [Tooltip("Everything written on the slate. It fades in after the frame.")]
    public CanvasGroup Content;
    [Tooltip("The plate and the hints under the ball.")]
    public CanvasGroup Plate;
    [Tooltip("Images that use the PowerCardGrid shader. Each one gets its own copy and the menu's clock.")]
    public Graphic[] ScreenGraphics;
    public ShopRow[] Rows;
    public RectTransform ScrollTrack;
    public RectTransform ScrollHandle;
    public TMP_Text ArchiveText;
    public TMP_Text TitleText;
    public TMP_Text CountText;
    public TMP_Text BankText;
    public RectTransform BankIcon;
    public TMP_Text NoteText;
    public TMP_Text NameText;
    public TMP_Text NumberText;
    public TMP_Text StateText;
    public TMP_Text PriceText;
    public Image PriceIcon;
    public RectTransform Button;
    public TMP_Text ButtonText;
    public TMP_Text UpHint;
    public TMP_Text DownHint;
    public TMP_Text SpinHint;
    public TMP_Text BackHint;

    public bool IsOpen { get; private set; }

    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");

    private const float LongestFrame = 0.05f;   // a slow frame must not make the camera jump
    private const int UnstableTitle = -1;       // lines that are not a skin
    private const int StableTitle = -2;

    private Canvas _canvas;
    private ShopPortal _portal;
    private CC_ELEMENTO _player;
    private Material[] _screenMaterials;

    private readonly List<int> _order = new List<int>();   // the skins, from the top of the list to the bottom
    private readonly List<int> _lines = new List<int>();   // the same with the titles of the groups
    private Comparison<int> _byPrice;
    private int _selected;           // place in _order
    private int _firstLine;          // the line shown by Rows[0]
    private int _confirming = -1;    // a skin
    private string _message = "";

    private int _heldDirection;
    private float _nextRepeat;
    private int _openedFrame;
    private float _time;
    private bool _usingPad;

    // what was switched off, to give it back
    private bool _on;                // from the opening until everything is given back
    private bool _restartTime;
    private CabinetMenu _menu;
    private Canvas[] _hud;
    private bool[] _hudWasOn;
    private CursorLockMode _previousLockMode;
    private bool _previousCursorVisible;
    private readonly ShopHiddenBall _hiddenBall = new ShopHiddenBall();

    private int SkinIndex => _order[_selected];

    private void Awake()
    {
        // the Canvas is switched, not the Panel: an object cannot be switched while its parent is being switched off
        _canvas = GetComponent<Canvas>();
        if (_canvas != null) _canvas.enabled = false;
        if (Panel != null) Panel.SetActive(true);
        _byPrice = ComparePrice;
        CopyScreenMaterials();
    }

    private void OnDisable()
    {
        GiveBack(true);
    }

    private void OnDestroy()
    {
        if (_screenMaterials == null) return;
        foreach (Material material in _screenMaterials)
            if (material != null) Destroy(material);
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    public void Open(ShopPortal portal, CC_ELEMENTO player)
    {
        RestartTime();   // opened again in the very frame it closed: finish the closing first
        if (_on || !isActiveAndEnabled || Time.timeScale == 0f) return;
        if (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) return;

        if (Catalog == null || Catalog.Count == 0 || Rows == null || Rows.Length == 0 || View == null || Stage == null)
        {
            Debug.LogWarning("ShopTerminal: Catalog, Rows, View or Stage is missing. Run GameObject > Elemento > Hub > Skin Shop.", this);
            return;
        }

        _on = true;
        IsOpen = true;
        _portal = portal;
        _player = player;

        // stop the ball, so it does not keep rolling when the screen closes
        if (player != null && player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.BaseVelocity = Vector3.zero;

        Time.timeScale = 0f;
        TakeEverything();

        _time = 0f;
        _confirming = -1;
        _heldDirection = 0;
        _openedFrame = Time.frameCount;

        SortSkins();
        _selected = Mathf.Max(0, _order.IndexOf(Catalog.EquippedIndex));   // a secret skin is not in the list: the base skin
        _message = Catalog.Skins[SkinIndex].Description;
        _firstLine = 0;

        Stage.Open(SkinIndex, Catalog.Skins[SkinIndex].Id, _selected, Catalog.Skins[SkinIndex].Material, true);
        View.Take(player);
        if (Synthesis != null) Synthesis.Open(this);

        if (_canvas != null) _canvas.enabled = true;
        AnimateScreen();
        Redraw();
        Sfx.Play(SfxType.MenuOpen);
    }

    // the camera flies back. The game restarts when it has arrived. Also works in the middle of the first flight
    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        if (Synthesis != null) Synthesis.Cancel();
        if (_canvas != null) _canvas.enabled = false;
        Stage.Close(Worn);
        Sfx.Play(SfxType.MenuClose);
    }

    private Material Worn => Catalog != null && Catalog.Count > 0 ? Catalog.Skins[Catalog.EquippedIndex].Material : null;

    // switches off all that must not react or be seen
    private void TakeEverything()
    {
        // the pause menu must not also react to Escape
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null && _menu.enabled) _menu.enabled = false;
        else _menu = null;

        _previousLockMode = Cursor.lockState;
        _previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _usingPad = Gamepad.current != null
                    && (Keyboard.current == null || Gamepad.current.lastUpdateTime > Keyboard.current.lastUpdateTime);

        // the same HUD as an unlock shot (the chip counter...)
        _hud = HubUnlockDirector.Instance != null ? HubUnlockDirector.Instance.HideDuringShot : null;
        int count = _hud != null ? _hud.Length : 0;
        if (_hudWasOn == null || _hudWasOn.Length != count) _hudWasOn = new bool[count];
        for (int i = 0; i < count; i++)
        {
            _hudWasOn[i] = _hud[i] != null && _hud[i].enabled;
            if (_hudWasOn[i]) _hud[i].enabled = false;
        }

        _hiddenBall.Hide(_player);
    }

    // THE ONLY WAY OUT: the end of the flight back, an error, the shop switched off, another scene. Safe to call twice.
    // now = there is no next frame to count on (OnDisable, an error)
    public void GiveBack(bool now)
    {
        if (!_on) return;
        _on = false;
        IsOpen = false;

        if (_canvas != null) _canvas.enabled = false;
        if (Synthesis != null) Synthesis.GiveBack();
        if (Stage != null) Stage.GiveBack(Worn);
        if (View != null) View.GiveBack(now);
        _hiddenBall.GiveBack();

        for (int i = 0; _hud != null && i < _hudWasOn.Length && i < _hud.Length; i++)
            if (_hudWasOn[i] && _hud[i] != null) _hud[i].enabled = true;
        _hud = null;

        Cursor.lockState = _previousLockMode;
        Cursor.visible = _previousCursorVisible;

        _restartTime = true;   // at the end of the frame, so the same press is not also a jump
        if (now) RestartTime();
    }

    private void RestartTime()
    {
        if (!_restartTime) return;
        _restartTime = false;
        Time.timeScale = 1f;
        if (_menu != null) _menu.enabled = true;
        _menu = null;
    }

    private void LateUpdate()
    {
        RestartTime();
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_on) return;

        // whatever happens, the player never stays without camera or controls
        try
        {
            Step();
        }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            GiveBack(true);
        }
    }

    private void Step()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        if (IsOpen && Time.frameCount != _openedFrame) ReadButtons(keys, pad);

        bool buying = Synthesis != null && Synthesis.IsBuying;
        if (Synthesis != null) Synthesis.Tick(dt);   // before the camera: the show pushes it
        View.Move(IsOpen, dt, Stage.BallPlace);
        Stage.Move(dt, View.Amount, IsOpen && !buying ? ReadSpin(keys, pad) : 0f, View.DistanceOutOfPicture(Stage.BallSize * 0.5f));
        if (Synthesis != null) Synthesis.Draw();

        if (IsOpen)
        {
            _time += dt;
            AnimateScreen();
        }
        else if (View.IsHome) GiveBack(false);
    }

    private void ReadButtons(Keyboard keys, Gamepad pad)
    {
        bool keyBack = keys != null && (keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame);
        bool padBack = pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        if (keyBack || padBack)
        {
            Close();
            return;
        }

        bool keyBuy = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame);
        bool padBuy = pad != null && pad.buttonSouth.wasPressedThisFrame;
        if (Synthesis != null && Synthesis.IsBuying)
        {
            // the list waits for the end of the show. A = faster, then stop
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (click && Contains(BackHint != null ? BackHint.rectTransform : null, Mouse.current.position.ReadValue())) Close();
            else if (keyBuy || padBuy || click) Synthesis.Skip();
            return;
        }
        if (keyBuy || padBuy)
        {
            _usingPad = padBuy;
            BuyOrEquip();
            return;
        }

        if (!ReadMouse()) ReadMove(keys, pad);
    }

    // true = the mouse did something this frame
    private bool ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f) Scroll(wheel > 0f ? -1 : 1);

        if (!mouse.leftButton.wasPressedThisFrame) return false;
        Vector2 position = mouse.position.ReadValue();
        _usingPad = false;

        if (Contains(BackHint != null ? BackHint.rectTransform : null, position))
        {
            Close();
            return true;
        }
        if (Contains(Button, position))
        {
            BuyOrEquip();
            return true;
        }

        for (int i = 0; i < Rows.Length; i++)
        {
            int line = _firstLine + i;
            if (line >= _lines.Count) break;
            if (_lines[line] < 0 || !Contains(Rows[i].Rect, position)) continue;

            int place = _order.IndexOf(_lines[line]);
            if (place == _selected) BuyOrEquip();
            else Select(place);
            return true;
        }

        return true;
    }

    private static bool Contains(RectTransform rect, Vector2 position)
    {
        // null camera: the canvas is Screen Space Overlay
        return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, position, null);
    }

    private void ReadMove(Keyboard keys, Gamepad pad)
    {
        int direction = 0;   // 1 = down the list
        bool byPad = false;

        if (keys != null)
        {
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed) direction = 1;
            else if (keys.upArrowKey.isPressed || keys.wKey.isPressed) direction = -1;
        }
        if (pad != null && direction == 0)
        {
            float stick = pad.leftStick.ReadValue().y;
            if (pad.dpad.down.isPressed || stick < -0.5f) direction = 1;
            else if (pad.dpad.up.isPressed || stick > 0.5f) direction = -1;
            byPad = direction != 0;
        }

        if (direction == 0)
        {
            _heldDirection = 0;
            return;
        }

        bool newPress = direction != _heldDirection;
        if (!newPress && Time.unscaledTime < _nextRepeat) return;

        _heldDirection = direction;
        _nextRepeat = Time.unscaledTime + (newPress ? HoldDelay : HoldRepeat);
        if (_usingPad != byPad)
        {
            _usingPad = byPad;
            DrawPlate();
        }

        int next = Mathf.Clamp(_selected + direction, 0, _order.Count - 1);
        if (next != _selected) Select(next);
    }

    private float ReadSpin(Keyboard keys, Gamepad pad)
    {
        float spin = 0f;
        if (keys != null)
        {
            if (keys.qKey.isPressed) spin += 1f;
            if (keys.eKey.isPressed) spin -= 1f;
        }
        if (pad != null)
        {
            float stick = pad.rightStick.ReadValue().x;
            if (Mathf.Abs(stick) > 0.3f) spin -= stick;
        }
        return Mathf.Clamp(spin, -1f, 1f);
    }

    // ------------------------------------------------------------------
    // THE LIST
    // ------------------------------------------------------------------
    // The skins for sale by price, then the owned ones: the base skin first, the others by price.
    private void SortSkins()
    {
        _order.Clear();
        for (int i = 0; i < Catalog.Count; i++)
            if (i == 0 || Catalog.Skins[i].Source == SkinCatalog.SkinSource.Shop) _order.Add(i);
        _order.Sort(_byPrice);

        _lines.Clear();
        int group = 0;
        foreach (int index in _order)
        {
            int title = Catalog.IsOwned(index) ? StableTitle : UnstableTitle;
            if (title != group) _lines.Add(title);
            group = title;
            _lines.Add(index);
        }
    }

    private int ComparePrice(int a, int b)
    {
        if (a == b) return 0;
        bool ownA = Catalog.IsOwned(a), ownB = Catalog.IsOwned(b);
        if (ownA != ownB) return ownA ? 1 : -1;
        if (a == 0 || b == 0) return a == 0 ? -1 : 1;

        SkinCatalog.Skin skinA = Catalog.Skins[a], skinB = Catalog.Skins[b];
        if (skinA.Price != skinB.Price) return skinA.Price.CompareTo(skinB.Price);
        if (skinA.Kind != skinB.Kind) return skinA.Kind.CompareTo(skinB.Kind);   // elements, then molecules
        return a.CompareTo(b);
    }

    private void Select(int place)
    {
        if (Synthesis != null) Synthesis.Cancel();   // the little jump of a skin just worn
        _selected = place;
        _confirming = -1;
        _message = Catalog.Skins[SkinIndex].Description;
        ShowBall();
        Redraw();
        Sfx.Play(SfxType.MenuMove);
    }

    public void ShowBall()
    {
        Stage.Choose(SkinIndex, Catalog.Skins[SkinIndex].Id, _selected, Catalog.Skins[SkinIndex].Material, Catalog.IsOwned(SkinIndex));
    }

    // the mouse wheel: the selection does not move
    private void Scroll(int lines)
    {
        int first = Mathf.Clamp(_firstLine + lines, 0, Mathf.Max(0, _lines.Count - Rows.Length));
        if (first == _firstLine) return;
        _firstLine = first;
        DrawList();
    }

    private void KeepSelectedVisible()
    {
        int line = _lines.IndexOf(SkinIndex);
        int most = Mathf.Max(0, _lines.Count - Rows.Length);
        int margin = Mathf.Min(ScrollMargin, (Rows.Length - 1) / 2);

        if (line - margin < _firstLine) _firstLine = line - margin;
        if (line + margin > _firstLine + Rows.Length - 1) _firstLine = line + margin - Rows.Length + 1;
        _firstLine = Mathf.Clamp(_firstLine, 0, most);
    }

    // ------------------------------------------------------------------
    // BUY, WEAR
    // ------------------------------------------------------------------
    private void BuyOrEquip()
    {
        int index = SkinIndex;
        SkinCatalog.Skin skin = Catalog.Skins[index];
        string money = Catalog.Currency.ToString().ToLowerInvariant();

        if (Catalog.IsOwned(index))
        {
            if (Synthesis != null && index != Catalog.EquippedIndex) Synthesis.StartWear();
            Equip(skin);
            _message = string.Format(ActiveNote, skin.Name);
            Sfx.Play(SfxType.SkinEquip);
        }
        else if (ShopSave.Balance(Catalog.Currency) < skin.Price)
        {
            _message = string.Format(DeniedNote, skin.Price - ShopSave.Balance(Catalog.Currency), money);
            Sfx.Play(SfxType.MenuDeny);
        }
        else if (ConfirmPurchase && _confirming != index)
        {
            _confirming = index;
            _message = string.Format(AskNote, skin.Price, money);
            Sfx.Play(SfxType.MenuConfirm);
        }
        else
        {
            int before = ShopSave.Balance(Catalog.Currency);
            if (ShopSave.TryBuy(skin, Catalog.Currency))
            {
                // bought, worn and saved: whatever happens to the show, nothing is lost
                Equip(skin);
                Sfx.Play(SfxType.ShopPurchase);

                if (Synthesis != null && Synthesis.StartBuying(before, ShopSave.Balance(Catalog.Currency)))
                {
                    Write(NoteText, string.Format(NoteFormat, skin.Description));
                    return;   // the list and the plate do not know it yet: Secure() tells them
                }
                Secure();
                return;
            }
        }

        Redraw();
    }

    // the skin just bought moves to the other group: the choice stays on it
    public void Secure()
    {
        int index = SkinIndex;
        _message = string.Format(BoughtNote, Catalog.Skins[index].Name);
        SortSkins();
        _selected = _order.IndexOf(index);
        ShowBall();
        Redraw();
    }

    public string SecuredWords() => string.Format(SecuredFormat, CountOwned(), _order.Count);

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
        float time = Mathf.Max(0f, _time - SlateDelay);
        float boot = BootTime > 0f ? Mathf.Clamp01(time / BootTime) : 1f;

        for (int i = 0; i < _screenMaterials.Length; i++)
        {
            Material material = _screenMaterials[i];
            if (material == null) continue;

            Rect rect = ScreenGraphics[i].rectTransform.rect;
            material.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
            material.SetFloat(CardTimeId, _time);
            material.SetFloat(BootId, boot);
            ScreenGraphics[i].canvasRenderer.SetAlpha(time > 0f ? 1f : 0f);
        }

        // written only while it changes: the canvas is not rebuilt for nothing
        float alpha = Mathf.Clamp01((boot - 0.4f) / 0.6f);
        if (Content != null && Content.alpha != alpha) Content.alpha = alpha;
        if (Plate != null && Plate.alpha != alpha) Plate.alpha = alpha;
    }

    // ------------------------------------------------------------------
    // WRITING (only when something changes, never every frame)
    // ------------------------------------------------------------------
    private void Redraw()
    {
        KeepSelectedVisible();
        DrawList();
        DrawPlate();

        Write(ArchiveText, ArchiveWord);
        Write(TitleText, TitleWord);
        Write(CountText, string.Format(SampleCountFormat, CountOwned(), _order.Count));
        WriteBank(ShopSave.Balance(Catalog.Currency));
        Write(NoteText, string.Format(NoteFormat, _message));
    }

    private int CountOwned()
    {
        int owned = 0;
        foreach (int index in _order)
            if (Catalog.IsOwned(index)) owned++;
        return owned;
    }

    // no garbage: it is also called while the diamonds fly
    public void WriteBank(int money)
    {
        if (BankText != null) BankText.SetText("{0}", money);

        // the diamond stands just before the number, which is written from the right
        if (BankIcon != null && BankText != null)
        {
            RectTransform bank = BankText.rectTransform;
            BankIcon.anchoredPosition = new Vector2(
                bank.anchoredPosition.x + bank.sizeDelta.x - BankText.preferredWidth - 12f - BankIcon.sizeDelta.x,
                BankIcon.anchoredPosition.y);
        }
    }

    private void DrawList()
    {
        int worn = Catalog.EquippedIndex;

        for (int i = 0; i < Rows.Length; i++)
        {
            int line = _firstLine + i;
            if (line >= _lines.Count)
            {
                Rows[i].ShowNothing();
                continue;
            }

            int index = _lines[line];
            if (index < 0)
            {
                Rows[i].ShowTitle(index == StableTitle ? StableGroup : UnstableGroup, GroupColor);
                continue;
            }

            SkinCatalog.Skin skin = Catalog.Skins[index];
            bool own = Catalog.IsOwned(index);
            bool selected = index == SkinIndex;
            Color ink = selected ? SelectedColor : index == worn ? ActiveColor : own ? StableColor : UnstableColor;
            string state = index == worn ? ActiveWord : own ? SynthesizedWord : skin.Price.ToString();
            Rows[i].ShowSkin(skin.ShownSymbol, skin.Name, state, !own, selected, ink, ink);
        }

        if (ScrollTrack == null || ScrollHandle == null) return;
        bool scrolls = _lines.Count > Rows.Length;
        if (ScrollTrack.gameObject.activeSelf != scrolls) ScrollTrack.gameObject.SetActive(scrolls);
        if (!scrolls) return;
        float height = ScrollTrack.rect.height;
        ScrollHandle.sizeDelta = new Vector2(ScrollHandle.sizeDelta.x, height * Rows.Length / _lines.Count);
        ScrollHandle.anchoredPosition = new Vector2(0f, -height * _firstLine / _lines.Count);
    }

    private void DrawPlate()
    {
        int index = SkinIndex;
        SkinCatalog.Skin skin = Catalog.Skins[index];
        bool own = Catalog.IsOwned(index);
        bool worn = index == Catalog.EquippedIndex;

        Write(NameText, skin.Name);
        Write(NumberText, skin.Kind == SkinCatalog.SkinKind.Molecule ? MoleculeWord : string.Format(NumberFormat, skin.Number));
        if (NumberText != null && NameText != null)
        {
            // the number follows the name
            RectTransform name = NameText.rectTransform;
            float width = Mathf.Min(NameText.preferredWidth, name.sizeDelta.x);
            NumberText.rectTransform.anchoredPosition = new Vector2(name.anchoredPosition.x + width + 18f, NumberText.rectTransform.anchoredPosition.y);
        }

        Write(PriceText, own ? "" : skin.Price.ToString());
        if (PriceIcon != null) PriceIcon.enabled = !own;
        Write(StateText, !own ? "" : worn ? OwnedAndActive : SynthesizedWord);
        if (StateText != null) StateText.color = worn ? ActiveColor : StableColor;

        string action = worn ? ActiveWord : own ? WearWord : _confirming == index ? ConfirmWord : SynthesizeWord;
        Write(ButtonText, string.Format(KeyFormat, _usingPad ? PadBuyKey : BuyKey, action));
        if (Button != null && ButtonText != null)
            Button.sizeDelta = new Vector2(ButtonText.preferredWidth + 56f, Button.sizeDelta.y);

        Write(UpHint, string.Format(KeyFormat, _usingPad ? PadUpKey : UpKey, UpHintWord));
        Write(DownHint, string.Format(KeyFormat, _usingPad ? PadDownKey : DownKey, DownHintWord));
        Write(SpinHint, string.Format(KeyFormat, _usingPad ? PadSpinKey : TurnKey, SpinHintWord));
        Write(BackHint, string.Format(KeyFormat, _usingPad ? PadBackKey : BackKey, BackHintWord));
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
        if (Synthesis != null) Synthesis.Cancel();
        ShopSave.Reset(Catalog);
        if (!IsOpen) return;

        int index = SkinIndex;
        SortSkins();
        _selected = _order.IndexOf(index);
        ShowBall();
        Redraw();
    }
}
