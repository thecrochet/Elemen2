using System.Text;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The skin shop screen: a terminal list on the left, a spinning 3D preview on the right.
// Put it on an object that stays ACTIVE (the Canvas) and give it the panel to show and hide.
//
// Controls: up/down (arrows, W/S, d-pad, stick), Enter/Space/A = buy or equip, Esc/Backspace/B = back,
// left/right (A/D, stick) = spin the preview, mouse hover and click on a line.
// While it is open the game is frozen (Time.timeScale = 0), like the level select.
public class ShopTerminal : MonoBehaviour
{
    [Header("Data")]
    public SkinCatalog Catalog;

    [Header("Links")]
    public GameObject Panel;
    public TMP_Text ScreenText;
    public RawImage PreviewImage;
    public Camera PreviewCamera;
    public Renderer PreviewBall;

    [Header("Text")]
    public string Title = "SKINS.EXE";
    public string Welcome = "SELECT A SHELL TO PREVIEW.";
    public Color AccentColor = new Color(1f, 0.35f, 0.9f);

    [Header("Feel")]
    // true = a purchase needs a second press
    public bool ConfirmPurchase = true;
    [Min(0f)] public float AutoSpin = 45f;
    [Min(0f)] public float ManualSpin = 180f;
    [Min(0.1f)] public float HoldDelay = 0.35f;
    [Min(0.02f)] public float HoldRepeat = 0.12f;
    [Range(256, 1024)] public int PreviewResolution = 768;

    public bool IsOpen { get; private set; }

    private readonly StringBuilder _text = new StringBuilder(1024);
    private ShopPortal _portal;
    private CC_ELEMENTO _player;
    private CabinetMenu _menu;
    private RenderTexture _previewTexture;
    private Material _previewMaterial;
    private int _selected;
    private int _confirming = -1;
    private int _heldDirection;
    private float _nextRepeat;
    private int _openedFrame;
    private bool _closing;
    private string _message = "";
    private Vector2 _lastMouse;
    private CursorLockMode _previousLockMode;
    private bool _previousCursorVisible;

    private void Awake()
    {
        if (Panel != null) Panel.SetActive(false);
        if (PreviewCamera != null) PreviewCamera.enabled = false;
        if (ScreenText != null) ScreenText.richText = true;
    }

    private void OnDestroy()
    {
        if (IsOpen || _closing) Time.timeScale = 1f;

        if (_previewTexture != null)
        {
            if (PreviewCamera != null) PreviewCamera.targetTexture = null;
            _previewTexture.Release();
            Destroy(_previewTexture);
        }

        if (_previewMaterial != null) Destroy(_previewMaterial);
    }

    public void Open(ShopPortal portal, CC_ELEMENTO player)
    {
        if (IsOpen || _closing || Time.timeScale == 0f) return;

        if (Catalog == null || Catalog.Count == 0 || Panel == null || ScreenText == null)
        {
            Debug.LogWarning("ShopTerminal: Catalog, Panel or Screen Text is missing.", this);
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

        IsOpen = true;
        Time.timeScale = 0f;
        Panel.SetActive(true);
        StartPreview();

        _selected = Catalog.EquippedIndex;
        _confirming = -1;
        _heldDirection = 0;
        _message = Welcome;
        _openedFrame = Time.frameCount;

        ShowPreview();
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

    private void Update()
    {
        if (!IsOpen) return;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;

        SpinPreview(keys, pad);

        if (Time.frameCount == _openedFrame) return;

        bool back = (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame))
                    || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (back)
        {
            Close();
            return;
        }

        bool buy = (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
                   || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (buy)
        {
            BuyOrEquip();
            return;
        }

        if (UpdateMouse()) return;

        Move(keys, pad);
    }

    // true = the mouse clicked a line this frame
    private bool UpdateMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;

        Vector2 position = mouse.position.ReadValue();
        bool moved = (position - _lastMouse).sqrMagnitude > 1f;
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        _lastMouse = position;

        if (!moved && !clicked) return false;

        // null camera: the canvas is Screen Space Overlay
        int link = TMP_TextUtilities.FindIntersectingLink(ScreenText, position, null);
        if (link < 0) return false;

        string id = ScreenText.textInfo.linkInfo[link].GetLinkID();

        if (id == "exit")
        {
            if (clicked) Close();
            return clicked;
        }

        if (!int.TryParse(id, out int index) || index < 0 || index >= Catalog.Count) return false;

        if (index != _selected) Select(index);
        if (clicked) BuyOrEquip();
        return clicked;
    }

    private void Move(Keyboard keys, Gamepad pad)
    {
        int direction = 0;

        if (keys != null)
        {
            if (keys.upArrowKey.isPressed || keys.wKey.isPressed) direction = -1;
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed) direction = 1;
        }

        if (pad != null)
        {
            float stick = pad.leftStick.ReadValue().y;
            if (pad.dpad.up.isPressed || stick > 0.5f) direction = -1;
            if (pad.dpad.down.isPressed || stick < -0.5f) direction = 1;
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
        Select((_selected + direction + Catalog.Count) % Catalog.Count);
    }

    private void Select(int index)
    {
        _selected = index;
        _confirming = -1;
        _message = Catalog.Skins[index].Description;
        ShowPreview();
        Redraw();
        Sfx.Play(SfxType.MenuMove);
    }

    private void BuyOrEquip()
    {
        SkinCatalog.Skin skin = Catalog.Skins[_selected];

        if (Catalog.IsOwned(_selected))
        {
            Equip(skin);
            _message = skin.Name + " EQUIPPED.";
            Sfx.Play(SfxType.SkinEquip);
        }
        else if (ShopSave.Balance(Catalog.Currency) < skin.Price)
        {
            int missing = skin.Price - ShopSave.Balance(Catalog.Currency);
            _message = "ACCESS DENIED. " + missing + " MORE " + Catalog.Currency.ToString().ToUpperInvariant() + " NEEDED.";
            Sfx.Play(SfxType.MenuDeny);
        }
        else if (ConfirmPurchase && _confirming != _selected)
        {
            _confirming = _selected;
            _message = "BUY " + skin.Name + " FOR " + skin.Price + "? PRESS AGAIN TO CONFIRM.";
            Sfx.Play(SfxType.MenuConfirm);
        }
        else if (ShopSave.TryBuy(skin, Catalog.Currency))
        {
            Equip(skin);
            _message = "DOWNLOAD COMPLETE. " + skin.Name + " EQUIPPED.";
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
    // PREVIEW
    // ------------------------------------------------------------------
    private void StartPreview()
    {
        if (PreviewCamera == null || PreviewImage == null) return;

        if (_previewTexture == null)
        {
            _previewTexture = new RenderTexture(PreviewResolution, PreviewResolution, 24, RenderTextureFormat.DefaultHDR);
            PreviewCamera.targetTexture = _previewTexture;
            PreviewImage.texture = _previewTexture;
        }

        PreviewCamera.enabled = true;
    }

    private void ShowPreview()
    {
        Material source = Catalog.Skins[_selected].Material;
        if (PreviewBall == null || source == null) return;

        if (_previewMaterial != null) Destroy(_previewMaterial);

        // a private copy, so we can animate it while the game time is frozen
        _previewMaterial = new Material(source);
        PreviewBall.sharedMaterial = _previewMaterial;
    }

    private void SpinPreview(Keyboard keys, Gamepad pad)
    {
        if (PreviewBall == null) return;

        float manual = 0f;
        if (keys != null)
        {
            if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) manual += 1f;
            if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) manual -= 1f;
        }
        if (pad != null)
        {
            float stick = pad.leftStick.ReadValue().x;
            if (Mathf.Abs(stick) > 0.3f) manual -= stick;
        }

        float speed = manual != 0f ? manual * ManualSpin : AutoSpin;
        PreviewBall.transform.Rotate(0f, speed * Time.unscaledDeltaTime, 0f, Space.World);

        if (_previewMaterial != null && _previewMaterial.HasProperty("_ExtraTime"))
            _previewMaterial.SetFloat("_ExtraTime", Time.unscaledTime);
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    private void Redraw()
    {
        string accent = "#" + ColorUtility.ToHtmlStringRGB(AccentColor);
        string money = Catalog.Currency.ToString().ToUpperInvariant();
        int equipped = Catalog.EquippedIndex;

        _text.Clear();
        _text.Append("<color=").Append(accent).Append("><size=200%>").Append(Title).Append("</size></color>\n");
        _text.Append(money).Append(": ").Append(ShopSave.Balance(Catalog.Currency)).Append('\n');
        _text.Append("--------------------------------\n\n");

        for (int i = 0; i < Catalog.Count; i++)
        {
            SkinCatalog.Skin skin = Catalog.Skins[i];

            string state;
            if (i == equipped) state = "[EQUIPPED]";
            else if (Catalog.IsOwned(i)) state = "[OWNED]";
            else state = "[" + skin.Price + " " + money + "]";

            string color = i == _selected ? accent : "#D8DCE6";

            _text.Append("<link=\"").Append(i).Append("\"><color=").Append(color).Append('>');
            _text.Append(i == _selected ? "> " : "  ").Append(skin.Name);
            _text.Append("<pos=62%>").Append(state);
            _text.Append("</color></link>\n");
        }

        _text.Append("\n--------------------------------\n");
        _text.Append("<color=").Append(accent).Append('>').Append(_message).Append("</color>\n\n");
        _text.Append("<size=70%>ENTER / A = BUY OR EQUIP    LEFT / RIGHT = SPIN\n");
        _text.Append("<link=\"exit\">ESC / B = BACK</link></size>");

        ScreenText.text = _text.ToString();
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
