using TMPro;
using UnityEngine;

// The box under the totals of the pause menu: THIS level at a glance.
// Its name, its Chips, its Diamonds, your best time, and the time to beat for 3, 2 and 1 Chips.
// CabinetMenu fills it when the main page opens in a level, and hides it in the hub.
public class LevelStrip : MonoBehaviour
{
    [Tooltip("{0} = your best time in this level.")]
    public string BestLabel = "BEST {0}";
    [Tooltip("The times to beat: 3 Chips, 2 Chips, 1 Chip. {0} = the time.")]
    public string[] TargetFormats = { "3 CHIPS {0}", "2 CHIPS {0}", "1 CHIP {0}" };

    [Header("Parts (filled by the builder)")]
    public SectorMarks Chips;
    public SectorMarks Diamonds;
    public TMP_Text NameText;
    public TMP_Text BestText;
    public GameObject TargetsRoot;
    public TMP_Text[] TargetTexts;

    // targets: ready to read, 3 Chips first. null = this level has no Chips.
    public void Show(Color color, string place, int chips, int diamonds, string best, string[] targets)
    {
        if (Chips != null)
        {
            Chips.gameObject.SetActive(targets != null);
            Chips.Set(chips, color);
        }

        if (Diamonds != null) Diamonds.Set(diamonds, color);

        if (NameText != null) NameText.text = place;
        if (BestText != null) BestText.text = string.Format(BestLabel, best);

        if (TargetsRoot != null) TargetsRoot.SetActive(targets != null);
        if (targets == null || TargetTexts == null) return;

        for (int i = 0; i < targets.Length && i < TargetTexts.Length && i < TargetFormats.Length; i++)
            if (TargetTexts[i] != null) TargetTexts[i].text = string.Format(TargetFormats[i], targets[i]);
    }
}
