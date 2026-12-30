using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The counters of the cabinet menu: Chips, Diamonds and Atoms of the WHOLE game, readable at a glance.
// CabinetMenu calls Show() when the PRESS START screen or the main page opens. Nothing runs every frame.
//
// SETUP: Elemento > UI > Pause Menu Slate builds the one of the main page (icons drawn by code, no picture).
public class MenuTotals : MonoBehaviour
{
    [Tooltip("{0} = found, {1} = all of them.")]
    public string NumberFormat = "{0}<alpha=#80> / {1}";
    [Tooltip("Small line under the diamonds: what is left after the skin shop. {0} = the number. Empty = hidden.")]
    public string ToSpendLabel = "{0} TO SPEND";
    [Range(0f, 1f)] public float ToSpendAlpha = 0.6f;

    [Header("Parts (filled by the builder)")]
    public TMP_Text ChipsText;
    public TMP_Text DiamondsText;
    public TMP_Text ToSpendText;
    public TMP_Text FilesText;
    public AtomGraphic Atom;
    [Tooltip("The bar of each counter: the image inside gets longer. Empty = no bar.")]
    public Image ChipsBar;
    public Image DiamondsBar;
    public Image FilesBar;

    [Tooltip("Icons and lines: they take the menu's color and keep their own transparency.")]
    public Graphic[] Tinted;

    public void Show(Color color, int chips, int chipsMax, int diamonds, int diamondsMax, int toSpend)
    {
        if (Tinted != null)
        {
            foreach (Graphic graphic in Tinted)
            {
                if (graphic == null) continue;
                Color tint = color;
                tint.a = graphic.color.a;
                graphic.color = tint;
            }
        }

        Write(ChipsText, ChipsBar, chips, chipsMax);
        Write(DiamondsText, DiamondsBar, diamonds, diamondsMax);
        Write(FilesText, FilesBar, NoteLibrary.RecoveredCount(), NoteLibrary.NoteCount);

        if (ToSpendText != null)
        {
            Color dim = color;
            dim.a = ToSpendAlpha;
            ToSpendText.color = dim;
            ToSpendText.text = string.IsNullOrEmpty(ToSpendLabel) ? "" : string.Format(ToSpendLabel, toSpend);
        }

        // the small atom lights up piece by piece, like the big one of the ARCHIVE
        if (Atom != null) Atom.Refresh(0);
    }

    private void Write(TMP_Text text, Image bar, int count, int max)
    {
        if (text != null) text.text = string.Format(NumberFormat, count, max);
        if (bar == null) return;

        RectTransform fill = bar.rectTransform;
        float width = ((RectTransform)fill.parent).sizeDelta.x;
        fill.sizeDelta = new Vector2(max > 0 ? width * Mathf.Clamp01((float)count / max) : 0f, fill.sizeDelta.y);
    }
}
