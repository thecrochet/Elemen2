using System;
using TMPro;
using UnityEngine;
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
        [Tooltip("Shown only while this button is selected: brackets, fill, halo, caret.")]
        public GameObject Selected;
    }

    [Header("Links (filled by the builder)")]
    public TMP_Text AlertText;
    public TMP_Text TitleText;
    public TMP_Text HeaderText;
    public TMP_Text KeysText;
    [Tooltip("The big ring on the right: gold when the travel ring of the race is online, thin and grey when it is not.")]
    public ShopRing[] RingIcon = new ShopRing[0];
    [Tooltip("The soft light behind it, only when it is online.")]
    public Graphic RingGlow;
    public Row[] Rows = new Row[0];
    public Button[] Buttons = new Button[0];
    [Tooltip("Brackets, lines, halos: they take the world's color and keep their own transparency.")]
    public Graphic[] Tinted = new Graphic[0];

    [Header("Look")]
    [Tooltip("The travel rings are gold in every world.")]
    public Color RingOnline = new Color(1f, 0.82f, 0.25f, 1f);
    public Color RingOffline = new Color(0.45f, 0.47f, 0.53f, 0.7f);
    public Color DimColor = new Color(0.55f, 0.57f, 0.64f, 1f);
    [Tooltip("Text of the selected button: 0 = the world color, 1 = white.")]
    [Range(0f, 1f)] public float SelectedWhiten = 0.55f;
    [Tooltip("Soft glow around the title (overlay canvas: no Bloom, so the text draws its own).")]
    [Range(0f, 1f)] public float GlowAlpha = 0.35f;
    [Range(0f, 1f)] public float GlowDilate = 0.1f;
    [Range(0f, 1f)] public float GlowSoftness = 0.6f;

    private static readonly int UnderlayColorId = Shader.PropertyToID("_UnderlayColor");
    private static readonly int UnderlayDilateId = Shader.PropertyToID("_UnderlayDilate");
    private static readonly int UnderlaySoftnessId = Shader.PropertyToID("_UnderlaySoftness");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    private Material _glow;   // our own copy: the world color never changes the shared asset
    private Color _color = Color.white;
    private string[] _options = new string[0];

    private void OnDestroy()
    {
        if (_glow != null) Destroy(_glow);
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

    // labels and values: one per row (a missing one hides the row)
    public void Show(string alert, string title, string header, string[] labels, string[] values, bool ringOnline, string[] options, string keys)
    {
        gameObject.SetActive(true);
        SetGlow();

        SetText(AlertText, alert);
        SetText(TitleText, title);
        SetText(HeaderText, header);
        SetText(KeysText, keys);
        foreach (ShopRing line in RingIcon)
            if (line != null) line.color = ringOnline ? RingOnline : RingOffline;
        if (RingGlow != null) RingGlow.enabled = ringOnline;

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

    private void SetGlow()
    {
        if (TitleText == null || TitleText.fontSharedMaterial == null) return;

        if (_glow == null)
        {
            _glow = new Material(TitleText.fontSharedMaterial) { name = TitleText.fontSharedMaterial.name + " (Race Card)" };
            _glow.SetFloat(OutlineWidthId, 0f);   // the base material has a thick black outline
            _glow.DisableKeyword("OUTLINE_ON");
            TitleText.fontSharedMaterial = _glow;
        }

        Color color = _color;
        color.a = GlowAlpha;
        _glow.SetColor(UnderlayColorId, color);
        _glow.SetFloat(UnderlayDilateId, GlowDilate);
        _glow.SetFloat(UnderlaySoftnessId, GlowSoftness);
    }
}
