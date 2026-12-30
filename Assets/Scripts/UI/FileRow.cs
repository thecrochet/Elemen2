using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the save file page: the ball with its skin, ENTRY 1, the progress bar, the chips, diamonds and atoms.
// An empty file shows a wireframe ball. MainMenu fills it and tells it when it is selected. Nothing runs every frame.
// Built by Elemento > UI > Title Menu Slates.
[RequireComponent(typeof(CanvasGroup))]
public class FileRow : MonoBehaviour
{
    public struct Data
    {
        public string Name;        // ENTRY 1
        public bool Used;
        public int Percent, Chips, Diamonds, Atoms;
        public string EmptyText;   // NEW GAME, or EMPTY while an entry is copied or erased
    }

    [Header("Parts (filled by the builder)")]
    public Image Back;
    public Image Frame;
    [Tooltip("The small > of the selected row.")]
    public TMP_Text Cursor;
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
    [Range(0f, 1f)] public float NormalAlpha = 0.9f;
    [Tooltip("Brightness of a row that cannot be chosen now.")]
    [Range(0f, 1f)] public float DisabledAlpha = 0.22f;
    public Color NameColor = Color.white;
    public Color NumberColor = Color.white;
    [Tooltip("The atoms stay white in the whole game.")]
    public Color AtomColor = new Color(0.95f, 0.99f, 1f, 1f);

    private CanvasGroup _group;

    public void Fill(Data data)
    {
        NameText.text = data.Name;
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

    // The slate gives the colours of the selected row (purple and pink, red while erasing, amber while copying).
    // copied = this is the entry being copied: it keeps its colored border, but cannot be chosen.
    public void Refresh(bool selected, bool available, MenuSlate slate, bool copied = false)
    {
        if (_group == null) _group = GetComponent<CanvasGroup>();
        _group.alpha = copied ? NormalAlpha : !available ? DisabledAlpha : selected ? 1f : NormalAlpha;

        Color tint = slate.TextColor;
        Color main = selected || copied ? slate.ChosenLine : tint;

        Back.color = selected ? slate.ChosenBack : slate.RowBack;
        Frame.color = selected || copied ? slate.ChosenLine : slate.RowLine;
        Cursor.enabled = selected;
        Cursor.color = slate.ChosenLine;
        Ring.Set(main);
        EmptyBall.Set(main);
        Bar.Set(main, glow: selected ? 8f : 0f);
        ChipIcon.Set(tint);
        DiamondIcon.Set(tint);
        AtomIcon.Set(true, AtomColor);

        NameText.color = NameColor;
        EmptyText.color = selected ? NameColor : tint;
        PercentText.color = NumberColor;
        ChipsText.color = NumberColor;
        DiamondsText.color = NumberColor;
        AtomsText.color = NumberColor;
    }
}
