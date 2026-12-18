using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the DATA // STATUS panel (icon, label, small pill on the right).
// The Power Card copies a hidden template of it for each Status Line of the power's data.
public class PowerCardRow : MonoBehaviour
{
    public Image Icon;
    public TMP_Text Label;

    [Tooltip("The pill frame (hidden when the line has no badge)")]
    public Image BadgeFrame;
    public TMP_Text Badge;

    public void Set(string label, string badge, Color colour, TMP_FontAsset font)
    {
        if (font != null)
        {
            Label.font = font;
            Badge.font = font;
        }

        Label.text = label;
        Label.color = colour;
        Icon.color = colour;

        bool hasBadge = !string.IsNullOrEmpty(badge);
        BadgeFrame.gameObject.SetActive(hasBadge);

        if (!hasBadge) return;

        Badge.text = badge;
        Badge.color = colour;
        BadgeFrame.color = new Color(colour.r, colour.g, colour.b, 0.7f);
    }
}
