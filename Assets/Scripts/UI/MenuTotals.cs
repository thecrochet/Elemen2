using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The counters of the cabinet menu: Chips, Diamonds and Atoms of the WHOLE game, readable at a glance.
// CabinetMenu calls Show() when the PRESS START screen or the main page opens. Nothing runs every frame.
//
// SETUP: GameObject > Elemento > UI > Menu Upgrade builds it (icons drawn by code, no picture).
public class MenuTotals : MonoBehaviour
{
    [Tooltip("Small line under the diamonds: what is left after the skin shop. {0} = the number. Empty = hidden.")]
    public string ToSpendLabel = "{0} TO SPEND";
    [Range(0f, 1f)] public float ToSpendAlpha = 0.6f;

    [Header("Parts (filled by the builder)")]
    public TMP_Text ChipsText;
    public TMP_Text DiamondsText;
    public TMP_Text ToSpendText;
    public TMP_Text FilesText;
    public AtomGraphic Atom;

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

        Write(ChipsText, chips, chipsMax);
        Write(DiamondsText, diamonds, diamondsMax);
        Write(FilesText, NoteLibrary.RecoveredCount(), NoteLibrary.NoteCount);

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

    private static void Write(TMP_Text text, int count, int max)
    {
        if (text != null) text.text = count + "<alpha=#80> / " + max;
    }
}