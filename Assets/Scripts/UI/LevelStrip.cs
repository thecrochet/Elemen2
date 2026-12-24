using TMPro;
using UnityEngine;

// The line under the totals of the pause menu: THIS level at a glance.
// Its Chips, its Diamonds, your best time, and the time to beat for 3, 2 and 1 Chips.
// CabinetMenu fills it when the main page opens in a level, and hides it in the hub.
public class LevelStrip : MonoBehaviour
{
    [Tooltip("{0} = your best time in this level.")]
    public string BestLabel = "BEST {0}";
    [Range(0f, 1f)] public float TargetAlpha = 0.6f;
    [Tooltip("Size of the small chips in front of the times to beat, and the distance between them.")]
    public Vector2 TargetMarkSize = new Vector2(13f, 18f);

    [Header("Parts (filled by the builder)")]
    public SectorMarks Chips;
    public SectorMarks Diamonds;
    public TMP_Text BestText;
    [Tooltip("The times to beat: 3 Chips, 2 Chips, 1 Chip.")]
    public GameObject TargetsRoot;
    public SectorMarks[] TargetMarks;
    public TMP_Text[] TargetTexts;

    // targets: ready to read, 3 Chips first. null = this level has no Chips.
    public void Show(Color color, int chips, int diamonds, string best, string[] targets)
    {
        if (Chips != null)
        {
            Chips.gameObject.SetActive(targets != null);
            Chips.Set(chips, color);
        }

        if (Diamonds != null) Diamonds.Set(diamonds, color);

        if (BestText != null)
        {
            BestText.color = color;
            BestText.text = string.Format(BestLabel, best);
        }

        if (TargetsRoot != null) TargetsRoot.SetActive(targets != null);
        if (targets == null) return;

        Color dim = color;
        dim.a = TargetAlpha;

        for (int i = 0; i < targets.Length; i++)
        {
            if (TargetMarks != null && i < TargetMarks.Length && TargetMarks[i] != null)
            {
                TargetMarks[i].Size = TargetMarkSize.x;
                TargetMarks[i].Spacing = TargetMarkSize.y;
                TargetMarks[i].LineWidth = 1.5f;
                TargetMarks[i].Set(3 - i, dim);
            }

            if (TargetTexts == null || i >= TargetTexts.Length || TargetTexts[i] == null) continue;

            TargetTexts[i].color = dim;
            TargetTexts[i].text = targets[i];
        }
    }
}
