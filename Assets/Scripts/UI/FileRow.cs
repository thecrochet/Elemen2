using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the save file page: the ball with its skin, FILE 1, the progress bar, the chips, diamonds and atoms.
// An empty file shows a wireframe ball. MainMenu fills it and tells it when it is selected. Nothing runs every frame.
// Built by Elemento > UI > Add File Slots To Title Menu.
[RequireComponent(typeof(CanvasGroup))]
public class FileRow : MonoBehaviour
{
    public struct Data
    {
        public bool Used;
        public int Percent, Chips, Diamonds, Atoms;
        public string EmptyText;   // NEW GAME, or EMPTY while a file is copied or erased
    }

    [Header("Parts (filled by the builder)")]
    public MenuShapeGraphic Panel;
    public MenuShapeGraphic Ring;
    public RawImage Ball;
    public MenuShapeGraphic EmptyBall;
    public TMP_Text NameText;
    public TMP_Text EmptyText;
    [Tooltip("Everything that only a used file shows.")]
    public GameObject Progress;
    public MenuShapeGraphic Bar;
    public TMP_Text PercentText;
    public MenuShapeGraphic ChipIcon;
    public MenuShapeGraphic DiamondIcon;
    public ProgressIconGraphic AtomIcon;
    public TMP_Text ChipsText;
    public TMP_Text DiamondsText;
    public TMP_Text AtomsText;

    [Header("Look")]
    [Tooltip("Brightness of a row that is not selected.")]
    [Range(0f, 1f)] public float NormalAlpha = 0.8f;
    [Tooltip("Brightness of a row that cannot be chosen now.")]
    [Range(0f, 1f)] public float DisabledAlpha = 0.22f;
    [Range(0f, 1f)] public float SelectedFill = 0.07f;
    [Range(0f, 1f)] public float NormalFill = 0.02f;
    [Min(0f)] public float SelectedGlow = 14f;
    public Color SelectedTextColor = new Color(0.91f, 1f, 1f, 1f);
    [Tooltip("The atoms stay white in the whole game.")]
    public Color AtomColor = new Color(0.95f, 0.99f, 1f, 1f);

    private CanvasGroup _group;

    public void Fill(int number, Data data)
    {
        NameText.text = "FILE " + number;
        Progress.SetActive(data.Used);
        EmptyText.gameObject.SetActive(!data.Used);
        EmptyBall.gameObject.SetActive(!data.Used);
        if (!data.Used) Ball.enabled = false;
        EmptyText.text = data.EmptyText;
        if (!data.Used) return;

        Bar.Value = data.Percent / 100f;
        PercentText.text = data.Percent + "%";
        ChipsText.text = data.Chips.ToString();
        DiamondsText.text = data.Diamonds.ToString();
        AtomsText.text = data.Atoms.ToString();
    }

    // tint = the color of the menu. accent = the color of the selected row (red while erasing, amber while copying).
    // copied = this is the file being copied: it keeps its color, but cannot be chosen.
    public void Refresh(bool selected, bool available, Color tint, Color accent, bool copied = false)
    {
        if (_group == null) _group = GetComponent<CanvasGroup>();
        _group.alpha = copied ? NormalAlpha : !available ? DisabledAlpha : selected ? 1f : NormalAlpha;

        Color main = selected || copied ? accent : tint;
        Color words = selected ? SelectedTextColor : tint;

        Panel.Set(main, fill: selected ? SelectedFill : NormalFill, glow: selected ? SelectedGlow : 0f, line: selected ? 2.6f : 1.5f);
        Ring.Set(main);
        EmptyBall.Set(main);
        Bar.Set(main, glow: selected ? 8f : 0f);
        ChipIcon.Set(tint);
        DiamondIcon.Set(tint);
        AtomIcon.Set(true, AtomColor);

        NameText.color = words;
        EmptyText.color = words;
        PercentText.color = words;
        ChipsText.color = SelectedTextColor;
        DiamondsText.color = SelectedTextColor;
        AtomsText.color = SelectedTextColor;
    }
}
