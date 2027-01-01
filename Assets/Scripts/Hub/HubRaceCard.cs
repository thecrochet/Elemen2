using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The card of a hub race, in the style of the level list (LevelSelectTerminal): the offer, the pause and the result.
// Built by Elemento > Hub > Build Races inside HubRaceHud.prefab. It only draws: HubRace freezes the game, reads the buttons and decides.
public class HubRaceCard : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public TMP_Text Label;
        public TMP_Text Value;
    }

    [Serializable]
    public class Button
    {
        public GameObject Root;
        public TMP_Text Text;
        [Tooltip("Shown only while this button is selected: the box, halo, caret.")]
        public GameObject Selected;
    }

    [Header("Links (filled by the builder)")]
    [Tooltip("The dark screen, its frame, corners and faint grid (the slate of the menus).")]
    public Image Slate;
    public TMP_Text AlertText;
    public TMP_Text TitleText;
    public TMP_Text HeaderText;
    public TMP_Text KeysText;
    [Tooltip("The big ring on the right: gold when the travel ring of the race is online, thin and grey when it is not.")]
    public ShopRing[] RingIcon = new ShopRing[0];
    [Tooltip("The soft light behind it, only when it is online.")]
    public Graphic RingGlow;
    [Tooltip("The electric ring (Elemento > Hub > Race Card: Electric Ring). It replaces the three lines and the soft light when the travel ring is online. Empty = the plain ring.")]
    public Graphic ElectricRing;
    public Row[] Rows = new Row[0];
    public Button[] Buttons = new Button[0];
    [Tooltip("Lines, boxes, halos: they take the world's color and keep their own transparency.")]
    public Graphic[] Tinted = new Graphic[0];

    [Header("Look")]
    [Tooltip("The travel rings are gold in every world.")]
    public Color RingOnline = new Color(1f, 0.82f, 0.25f, 1f);
    public Color RingOffline = new Color(0.45f, 0.47f, 0.53f, 0.7f);
    [Tooltip("When the card opens: seconds for the electricity to start. The rest of its look is on its material.")]
    [Min(0f)] public float ElectricStart = 0.7f;
    public Color DimColor = new Color(0.55f, 0.57f, 0.64f, 1f);
    [Tooltip("Text of the selected button: 0 = the world color, 1 = white.")]
    [Range(0f, 1f)] public float SelectedWhiten = 1f;
    [Tooltip("The title is near white. This is the strength of the light around it, in the world color.")]
    [Range(0f, 1f)] public float GlowAlpha = 0.75f;
    [Tooltip("How much the dark screen hides the hub.")]
    [Range(0f, 1f)] public float ScreenOpacity = 0.94f;
    [Tooltip("How much of the world color goes in the dark screen.")]
    [Range(0f, 0.3f)] public float ScreenTint = 0.03f;

    [Header("Words")]
    [Tooltip("{0} = the world's color, {1} = the line under the title.")]
    public string HeaderFormat = "<color=#{0}>//</color> {1}";
    public MenuSlate.KeyName ConfirmKey = new MenuSlate.KeyName { Keyboard = "ENTER", Gamepad = "A" };
    public MenuSlate.KeyName BackKey = new MenuSlate.KeyName { Keyboard = "ESC", Gamepad = "B" };
    [Tooltip("Between the two key names.")]
    public string KeyGap = "     ";

    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int PowerId = Shader.PropertyToID("_Power");
    private static readonly int CalmId = Shader.PropertyToID("_Calm");

    private readonly HubSlateLook _look = new HubSlateLook();
    private Material _electric;   // our own copy: the clock never changes the shared asset
    private float _electricTime;
    private string _confirm = "", _back = "";
    private bool _shownPad;
    private Color _color = Color.white;
    private string[] _options = new string[0];

    private void OnDestroy()
    {
        _look.Destroy();
        if (_electric != null) Destroy(_electric);
    }

    // only while the card is up
    private void Update()
    {
        _look.Tick();
        HubSlateLook.NoteDevice(Keyboard.current, Gamepad.current);
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteKeys();

        if (_electric != null && ElectricRing != null && ElectricRing.enabled)
        {
            _electricTime += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            SendElectric();
        }
    }

    private void SendElectric()
    {
        _electric.SetFloat(ClockId, _electricTime);
        _electric.SetFloat(PowerId, ElectricStart > 0f ? Mathf.Clamp01(_electricTime / ElectricStart) : 1f);
        _electric.SetFloat(CalmId, GameSettings.Flashes ? 0f : 1f);
    }

    // false = there is no electric ring, or it is not its moment: the plain ring is drawn
    private bool ShowElectric(bool online)
    {
        if (ElectricRing == null) return false;

        bool on = online && ElectricRing.material != null && ElectricRing.material != ElectricRing.defaultMaterial;
        ElectricRing.enabled = on;
        if (!on) return false;

        if (_electric == null)
        {
            _electric = new Material(ElectricRing.material) { name = ElectricRing.material.name + " (Race Card)" };
            ElectricRing.material = _electric;
        }
        _electricTime = 0f;
        SendElectric();
        return true;
    }

    private void WriteKeys()
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        SetText(KeysText, HubSlateLook.KeyText(ConfirmKey, _confirm) + KeyGap + HubSlateLook.KeyText(BackKey, _back));
    }

    public void SetColor(Color color)
    {
        color.a = 1f;
        _color = color;
        foreach (Graphic item in Tinted)
        {
            if (item == null) continue;
            color.a = item.color.a;
            item.color = color;
        }
    }

    // labels and values: one per row (a missing one hides the row). confirm, back: what the two buttons do
    public void Show(string alert, string title, string header, string[] labels, string[] values, bool ringOnline, string[] options, string confirm, string back)
    {
        gameObject.SetActive(true);
        _look.Paint(Slate, TitleText, _color, ScreenOpacity, ScreenTint, GlowAlpha);

        SetText(AlertText, alert);
        SetText(TitleText, title);
        SetText(HeaderText, string.IsNullOrEmpty(header) ? "" : string.Format(HeaderFormat, ColorUtility.ToHtmlStringRGB(_color), header));
        _confirm = confirm;
        _back = back;
        WriteKeys();
        bool electric = ShowElectric(ringOnline);
        foreach (ShopRing line in RingIcon)
        {
            if (line == null) continue;
            line.enabled = !electric;
            line.color = ringOnline ? RingOnline : RingOffline;
        }
        if (RingGlow != null) RingGlow.enabled = ringOnline && !electric;

        for (int i = 0; i < Rows.Length; i++)
        {
            bool used = i < labels.Length;
            SetText(Rows[i].Label, used ? labels[i] : "");
            SetText(Rows[i].Value, used ? values[i] : "");
        }

        _options = options;
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (Buttons[i].Root != null) Buttons[i].Root.SetActive(i < options.Length);
            if (i < options.Length) SetText(Buttons[i].Text, options[i]);
        }
        Select(0);
    }

    public void Select(int selected)
    {
        for (int i = 0; i < Buttons.Length && i < _options.Length; i++)
        {
            bool on = i == selected;
            if (Buttons[i].Selected != null) Buttons[i].Selected.SetActive(on);
            if (Buttons[i].Text != null) Buttons[i].Text.color = on ? Color.Lerp(_color, Color.white, SelectedWhiten) : DimColor;
        }
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private static void SetText(TMP_Text item, string words)
    {
        if (item != null) item.text = words;
    }
}
