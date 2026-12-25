using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the DATA // STATUS panel (icon, label, small pill on the right).
// The Power Card copies a hidden template of it for each Status Line of the power's data.
public class PowerCardRow : MonoBehaviour
{
    public Image Icon;
    public TMP_Text Label;

    [Tooltip("Icon of a normal line, and of a warning line. Empty = the Icon keeps its picture")]
    public Sprite NormalIcon;
    public Sprite WarningIcon;

    [Tooltip("The pill frame (hidden when the line has no badge)")]
    public Image BadgeFrame;
    public TMP_Text Badge;

    [Tooltip("The smallest pill, in pixels (a short word like ON)")]
    public float MinBadgeWidth = 92f;

    public void Set(string label, string badge, Color colour, TMP_FontAsset font, bool warning)
    {
        if (font != null)
        {
            Label.font = font;
            Badge.font = font;
        }

        Label.text = label;
        Icon.color = colour;

        // the label keeps the colour set in the prefab: only the icon and the pill take the line's colour
        Sprite icon = warning ? WarningIcon : NormalIcon;
        if (icon != null) Icon.sprite = icon;

        bool hasBadge = !string.IsNullOrEmpty(badge);
        BadgeFrame.gameObject.SetActive(hasBadge);

        if (!hasBadge) return;

        Badge.text = badge;
        Badge.color = colour;
        BadgeFrame.color = new Color(colour.r, colour.g, colour.b, 0.7f);

        // a long label shrinks its own text (Auto Size on the Label), it never squeezes the pill
        LayoutElement size = BadgeFrame.GetComponent<LayoutElement>();
        LayoutGroup box = BadgeFrame.GetComponent<LayoutGroup>();
        if (size != null && box != null)
            size.minWidth = Mathf.Max(MinBadgeWidth, Badge.GetPreferredValues(badge).x + box.padding.horizontal);
    }
}
