using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One card of the TRIALS page. The page has 12 of them and writes them again when the list scrolls.
public class TrialRow : MonoBehaviour
{
    public RectTransform Root;
    public Image Back;
    public Image Frame;
    public Image Cursor;
    public HexBadge Badge;
    public TMP_Text NameText;
    public TMP_Text Text;
    public TMP_Text StateText;
    public RectTransform BarBack;
    public Image BarFill;

    public void Write(string title, string text, string state, float progress, bool won, TrialsPanel look)
    {
        Color line = won ? look.GoldColor : look.LineColor;
        Back.color = won ? look.GoldBack : look.Back;
        Frame.color = line;
        Badge.Set(won, won ? look.GoldColor : look.EmptyBadgeColor, won ? 3f : 1.5f);

        NameText.text = title;
        NameText.color = won ? look.GoldTextColor : look.NameColor;
        Text.text = text;
        Text.color = look.TextColor;
        StateText.text = state;
        StateText.color = won ? look.GoldColor : look.ProgressColor;

        BarFill.color = won ? look.GoldColor : look.ProgressColor;
        BarFill.rectTransform.sizeDelta = new Vector2(BarBack.rect.width * Mathf.Clamp01(progress), BarFill.rectTransform.sizeDelta.y);
    }
}
