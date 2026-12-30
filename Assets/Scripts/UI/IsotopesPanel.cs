using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The page TRANSMUTATIONS of the player menu (code name: isotopes): every skin of the ball in the periodic table, and the way to change it, also during a level.
// Nothing is sold here: a skin that is not owned says where to get it (the shop, TRANSMUTE.EXE).
//
// It reads the buttons itself (nothing is selected in the EventSystem, like the media window of the archive):
//   arrows / WASD / d-pad / stick = the next skin in that direction, Enter / A / click = wear it. Esc / B and Start = CabinetMenu.
//   The mouse chooses by moving over a square.
//
// A POWER ON THE BALL (a gate of the level, a dash in the air, the broken ball of the tutorial): the skin is saved, but the ball keeps
// its special look. BallVisuals puts the new skin on by itself when that look ends. The note says it (Saved Note).
//
// SETUP: GameObject > Elemento > UI > Isotopes Page builds it inside the menu. Run it again after a change of the builder: these values stay.
public class IsotopesPanel : MonoBehaviour
{
    [Header("Words: the frame")]
    public string MenuWord = "PLAYER MENU";
    public string PathWord = "C:\\TRANSMUTE.EXE";
    public string TitleWord = "TRANSMUTATIONS";
    public string SubtitleWord = "<color=#5FE3FF>//</color> YOUR SPECIMENS";
    public string FooterLeft = "NEON ARCADE LAB — EXPERIMENTAL DIVISION";
    public string FooterRight = "© LAB SYSTEM v2.4 // STABLE";

    [Header("Words: the table")]
    [Tooltip("{0} = skins owned, {1} = all the skins of the shop. A secret skin counts once it is found.")]
    public string CountFormat = "STABLE SAMPLES {0} / {1}";
    public string ActiveWord = "ACTIVE";
    public string SynthesizedWord = "SYNTHESIZED";
    public string UnstableWord = "UNSTABLE";
    public string MysteryWord = "UNDISCOVERED";
    public string MysteryHint = "BELOW FRANCIUM";
    public string MoleculeWord = "MOLECULES";
    public string MoleculeHint = "ATOMS, TOGETHER";

    [Header("Words: the card and the note")]
    public string StatusWord = "STATUS";
    public string PriceWord = "DIAMONDS";
    [Tooltip("Instead of the price, for a skin that is owned or not found.")]
    public string NoPrice = "-";
    public string NoteWord = "NOTE";
    [Tooltip("The note of the \"?\".")]
    public string MysteryNote = "No data.";
    [Tooltip("Instead of the note, when a skin is chosen while the ball has a special look (a power, the tutorial ball).")]
    public string SavedNote = "SAVED. VISIBLE WHEN YOUR POWER ENDS.";

    [Header("Words: the buttons")]
    public string WearWord = "TRANSMUTE";
    public string BuyElsewhereWord = "SYNTHESIZE IT IN TRANSMUTE.EXE";
    public string SelectWord = "SELECT";
    public string BackWord = "BACK";
    [Tooltip("{0} = the button, {1} = the word.")]
    public string KeyFormat = "[{0}] {1}";
    public string WearKey = "ENTER";
    public string SelectKey = "ARROWS";
    public string BackKey = "ESC";
    public string PadWearKey = "A";
    public string PadSelectKey = "STICK";
    public string PadBackKey = "B";

    [Header("Colours")]
    public Color ButtonColor = Color.white;
    [Tooltip("A button that does nothing here.")]
    public Color DeadButtonColor = new Color(0.5f, 0.62f, 0.68f, 1f);
    public Color NoteColor = Color.white;
    public Color SavedNoteColor = new Color(1f, 0.608f, 0.933f);
    public Color ActiveColor = new Color(1f, 0.608f, 0.933f);
    public Color StatusColor = new Color(0.9f, 0.96f, 1f);

    [Header("Feel")]
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.12f;
    [Tooltip("Seconds of the old-screen start-up. 0 = opens at once.")]
    [Min(0f)] public float BootTime = 0.3f;

    [Header("Parts (made by the builder)")]
    public IsotopeTable Table;
    public IsotopesStage Stage;
    [Tooltip("The whole page: it gets smaller on a narrow screen.")]
    public RectTransform Slate;
    [Tooltip("The image that uses the PowerCardGrid shader. It gets its own copy and the page's clock.")]
    public Graphic Screen;
    [Tooltip("Everything written on the slate. It fades in after the frame.")]
    public CanvasGroup Content;
    public TMP_Text MenuText;
    public TMP_Text PathText;
    public TMP_Text TitleText;
    public TMP_Text SubtitleText;
    public TMP_Text FooterLeftText;
    public TMP_Text FooterRightText;
    public TMP_Text CountText;
    public TMP_Text LegendActiveText;
    public TMP_Text LegendOwnedText;
    public TMP_Text LegendSaleText;
    public TMP_Text MysteryText;
    public TMP_Text MysteryHintText;
    public TMP_Text MoleculeText;
    public TMP_Text MoleculeHintText;
    public TMP_Text StatusLabel;
    public TMP_Text PriceLabel;
    public TMP_Text NoteLabel;
    public TMP_Text NoteText;
    public TMP_Text WearText;
    public TMP_Text SelectText;
    public TMP_Text BackText;

    private static readonly int FrameSizeId = Shader.PropertyToID("_FrameSize");
    private static readonly int MarkGapId = Shader.PropertyToID("_MarkGap");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int BootId = Shader.PropertyToID("_Boot");

    private Material _screenLook;
    private Action _back;
    private bool _open;
    private int _openedFrame;
    private float _time;
    private int _selected;             // a square of the table (not the number of the skin)
    private int _savedUnseen;          // the skin chosen under a special look, -1 = none
    private bool _shownPad;            // the button names on screen

    private Vector2Int _held;
    private float _nextRepeat;
    private Vector2 _mouse;

    private CC_ELEMENTO _player;
    private BallVisuals _ball;
    private ShopPortal _shop;          // only in the hub

    private SkinCatalog Catalog => Table.Catalog;
    private int SkinIndex => Table.Shown[_selected];

    // ------------------------------------------------------------------
    // OPEN / CLOSE (called by CabinetMenu)
    // ------------------------------------------------------------------
    // back = what a click on BACK does
    public void Show(Action back)
    {
        _back = back;
        _open = true;
        _openedFrame = Time.frameCount;    // the press that opened the page must not also wear a skin
        _time = 0f;
        _held = Vector2Int.zero;
        _nextRepeat = float.MaxValue;      // a direction already held waits for a new press
        _savedUnseen = -1;
        _mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        _player = FindFirstObjectByType<CC_ELEMENTO>();
        _ball = _player != null ? _player.GetComponentInChildren<BallVisuals>(true) : null;
        _shop = FindFirstObjectByType<ShopPortal>();

        FitScreen();
        WriteFixedWords();

        // everything is read again from the save file: the shop may have changed it
        Table.Arrange();
        Table.DrawCells();
        _selected = 0;
        for (int i = 0; i < Table.Shown.Count; i++)
            if (Table.Shown[i] == Catalog.EquippedIndex) _selected = i;

        Stage.Open(Catalog, Table.Shown);
        Table.ShowPictures(Stage.SmallPicture, Stage.Side);
        Table.PreviewImage.texture = Stage.BigPicture;

        AnimateScreen();
        ShowSelected();
        WriteHints();
    }

    public void Hide()
    {
        if (!_open) return;
        _open = false;
        if (Stage != null) Stage.Close();
        _player = null;
        _ball = null;
        _shop = null;
    }

    private void OnDestroy()
    {
        if (_screenLook != null) Destroy(_screenLook);
        if (Stage != null) Destroy(Stage.gameObject);   // it left the menu: it does not go with it
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (the game is stopped: unscaled time)
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!_open) return;

        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        AnimateScreen();
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteHints();

        if (Time.frameCount == _openedFrame) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool keyWear = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame);
        bool padWear = pad != null && pad.buttonSouth.wasPressedThisFrame;
        if (keyWear || padWear)
        {
            ButtonPrompt.SetDevice(padWear);
            Wear();
            return;
        }

        if (!ReadMouse()) ReadMove(keys, pad);
    }

    // true = a click: the page may be closed now
    private bool ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        Vector2 position = mouse.position.ReadValue();
        bool click = mouse.leftButton.wasPressedThisFrame;

        // a mouse that does not move leaves the choice to the arrows
        bool moved = (position - _mouse).sqrMagnitude > 1f;
        if (!moved && !click) return false;
        _mouse = position;

        int over = -1;
        for (int i = 0; i < Table.Shown.Count; i++)
            if (Contains(Table.Cells[i].Root, position)) over = i;
        if (over >= 0 && over != _selected) Select(over);
        if (!click) return false;

        if (Contains(BackText.rectTransform, position)) _back?.Invoke();
        else if (over >= 0 || Contains(WearText.rectTransform, position)) Wear();
        return true;
    }

    private static bool Contains(RectTransform rect, Vector2 position)
    {
        // null camera: the menu's canvas is Screen Space Overlay
        return RectTransformUtility.RectangleContainsScreenPoint(rect, position, null);
    }

    private void ReadMove(Keyboard keys, Gamepad pad)
    {
        Vector2Int way = Vector2Int.zero;
        bool byPad = false;

        if (keys != null)
        {
            if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) way = Vector2Int.left;
            else if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) way = Vector2Int.right;
            else if (keys.upArrowKey.isPressed || keys.wKey.isPressed) way = Vector2Int.up;
            else if (keys.downArrowKey.isPressed || keys.sKey.isPressed) way = Vector2Int.down;
        }
        if (pad != null && way == Vector2Int.zero)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            bool flat = Mathf.Abs(stick.x) >= Mathf.Abs(stick.y);   // only one direction at a time
            if (pad.dpad.left.isPressed || (flat && stick.x < -0.5f)) way = Vector2Int.left;
            else if (pad.dpad.right.isPressed || (flat && stick.x > 0.5f)) way = Vector2Int.right;
            else if (pad.dpad.up.isPressed || (!flat && stick.y > 0.5f)) way = Vector2Int.up;
            else if (pad.dpad.down.isPressed || (!flat && stick.y < -0.5f)) way = Vector2Int.down;
            byPad = way != Vector2Int.zero;
        }

        if (way == Vector2Int.zero)
        {
            _held = way;
            _nextRepeat = 0f;
            return;
        }

        bool newPress = way != _held && _nextRepeat < float.MaxValue;
        if (!newPress && Time.unscaledTime < _nextRepeat) return;

        _held = way;
        _nextRepeat = Time.unscaledTime + (newPress ? HoldDelay : HoldRepeat);
        ButtonPrompt.SetDevice(byPad);

        int next = Table.FindNext(_selected, way);
        if (next != _selected) Select(next);
    }

    private void Select(int square)
    {
        _selected = square;
        ShowSelected();
        Sfx.Play(SfxType.MenuMove);
    }

    // ------------------------------------------------------------------
    // WEAR
    // ------------------------------------------------------------------
    private void Wear()
    {
        int index = SkinIndex;
        if (!Catalog.IsOwned(index) || index == Catalog.EquippedIndex)
        {
            Sfx.Play(SfxType.MenuDeny);
            return;
        }

        bool special = HasSpecialLook();
        ShopSave.Equip(Catalog.Skins[index].Id);

        // Dead: the ball comes back with the new skin by itself.
        // Special look: never touched. BallVisuals reads the new skin when it ends.
        _savedUnseen = special ? index : -1;
        if (_ball != null && !special && !IsDead) _ball.RefreshSkin();
        if (_shop != null) _shop.RefreshDisplay();

        Sfx.Play(SfxType.SkinEquip);
        Table.DrawCells();
        ShowSelected();
    }

    private bool IsDead => _player != null && _player.CurrentState == CharacterState.Dead;

    // Does the ball show something else than a skin?
    // A gate, a dash, a dive, a glide, the charge of a Recharge Core, the broken ball of the tutorial (a ball without skins)...
    private bool HasSpecialLook()
    {
        if (_ball == null || _player == null || IsDead) return false;
        if (_ball.Skins == null || _player.CurrentPower != PowerUpType.None) return true;
        if (_ball.MorphShell != null && _ball.MorphShell.enabled) return true;

        // what it wears now is not a skin: a move that is not over yet
        Material look = _ball.WornMaterial;
        if (look == _ball.NoPowerMaterial) return false;
        for (int i = 0; i < Catalog.Count; i++)
            if (look == Catalog.Skins[i].Material) return false;
        return true;
    }

    // ------------------------------------------------------------------
    // WRITING (only when something changes, never every frame)
    // ------------------------------------------------------------------
    private void ShowSelected()
    {
        int index = SkinIndex;
        SkinCatalog.Skin skin = Catalog.Skins[index];
        bool mystery = Catalog.IsMystery(index), own = Catalog.IsOwned(index), worn = index == Catalog.EquippedIndex;

        Table.MoveCursor(_selected);
        Stage.ShowBig(mystery ? null : skin.Material);
        Table.PreviewImage.enabled = !mystery;

        // the "?" gives nothing away
        Table.SymbolText.text = mystery ? Table.MysterySymbol : skin.ShownSymbol;
        Table.NumberText.text = mystery ? "" : skin.ShownNumber;
        Table.NameText.text = mystery ? MysteryWord : skin.Name;
        Table.StatusText.text = mystery ? MysteryWord : worn ? ActiveWord : own ? SynthesizedWord : UnstableWord;
        Table.StatusText.color = worn ? ActiveColor : StatusColor;
        Table.PriceText.text = mystery || own ? NoPrice : skin.Price.ToString();

        bool saved = worn && index == _savedUnseen;
        NoteText.text = saved ? SavedNote : mystery ? MysteryNote : skin.Description;
        NoteText.color = saved ? SavedNoteColor : NoteColor;

        WriteWear();
    }

    private void WriteWear()
    {
        int index = SkinIndex;
        bool own = Catalog.IsOwned(index), worn = index == Catalog.EquippedIndex, mystery = Catalog.IsMystery(index);
        string word = mystery ? MysteryWord : worn ? ActiveWord : own ? WearWord : BuyElsewhereWord;
        WearText.text = string.Format(KeyFormat, _shownPad ? PadWearKey : WearKey, word);
        WearText.color = own && !worn ? ButtonColor : DeadButtonColor;
    }

    private void WriteHints()
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        SelectText.text = string.Format(KeyFormat, _shownPad ? PadSelectKey : SelectKey, SelectWord);
        BackText.text = string.Format(KeyFormat, _shownPad ? PadBackKey : BackKey, BackWord);
        SelectText.color = BackText.color = ButtonColor;
        WriteWear();
    }

    private void WriteFixedWords()
    {
        MenuText.text = MenuWord;
        PathText.text = PathWord;
        TitleText.text = TitleWord;
        SubtitleText.text = SubtitleWord;

        // the two parts of the title are centred together
        const float gap = 24f;
        float left = TitleText.preferredWidth, right = SubtitleText.preferredWidth;
        float start = (Slate.rect.width - left - gap - right) * 0.5f;
        Place(TitleText.rectTransform, start, left);
        Place(SubtitleText.rectTransform, start + left + gap, right);

        FooterLeftText.text = FooterLeft;
        FooterRightText.text = FooterRight;
        LegendActiveText.text = ActiveWord;
        LegendOwnedText.text = SynthesizedWord;
        LegendSaleText.text = UnstableWord;
        MoleculeText.text = MoleculeWord;
        MoleculeHintText.text = MoleculeHint;
        MysteryHintText.text = MysteryHint;
        StatusLabel.text = StatusWord;
        PriceLabel.text = PriceWord;
        NoteLabel.text = NoteWord;

        // the same count as the screens of the shop (ShopPortal): secret skins count only once they are found
        int owned = 0, total = 0;
        string ultimate = MysteryWord;
        for (int i = 0; i < Catalog.Count; i++)
        {
            bool mine = Catalog.IsOwned(i);
            if (mine && Catalog.Skins[i].Source == SkinCatalog.SkinSource.AllSecretLevels) ultimate = Catalog.Skins[i].Name;
            if (!mine && Catalog.Skins[i].Source != SkinCatalog.SkinSource.Shop) continue;
            total++;
            if (mine) owned++;
        }
        CountText.text = string.Format(CountFormat, owned, total);
        MysteryText.text = ultimate;
    }

    private static void Place(RectTransform rect, float x, float width)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(width + 4f, rect.sizeDelta.y);
    }

    // ------------------------------------------------------------------
    // THE OLD-SCREEN LOOK (shader clock, start-up)
    // ------------------------------------------------------------------
    private void AnimateScreen()
    {
        if (_screenLook == null)
        {
            // a private copy: the project's material is never changed
            _screenLook = new Material(Screen.material);
            _screenLook.SetVector(FrameSizeId, new Vector4(Slate.rect.width, Slate.rect.height, 0f, 0f));
            _screenLook.SetFloat(MarkGapId, 1000f);   // no + marks around the frame: far outside the picture
            Screen.material = _screenLook;
        }

        float boot = BootTime > 0f ? Mathf.Clamp01(_time / BootTime) : 1f;
        Rect rect = Screen.rectTransform.rect;
        _screenLook.SetVector(RectSizeId, new Vector4(rect.width, rect.height, 0f, 0f));
        _screenLook.SetFloat(CardTimeId, _time);
        _screenLook.SetFloat(BootId, boot);

        // written only while it changes: the canvas is not rebuilt for nothing
        float alpha = Mathf.Clamp01((boot - 0.4f) / 0.6f);
        if (Content.alpha != alpha) Content.alpha = alpha;
    }

    // the page is made for 16:9 and 16:10. Narrower: all of it gets smaller
    private void FitScreen()
    {
        Rect space = ((RectTransform)Slate.parent).rect;
        float size = Mathf.Min(1f, Mathf.Min(space.width / (Slate.rect.width + 20f), space.height / (Slate.rect.height + 20f)));
        Slate.localScale = new Vector3(size, size, 1f);
    }
}
