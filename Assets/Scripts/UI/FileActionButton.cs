using TMPro;
using UnityEngine;
using UnityEngine.UI;

// COPY / ERASE / OPTIONS / QUIT under the save files: an icon and a word in a small panel.
// Selected = a solid bar with dark letters, like the other lines of the menu. MainMenu calls it on a change only.
// Built by Elemento > UI > Add File Slots To Title Menu.
[RequireComponent(typeof(CanvasGroup))]
public class FileActionButton : MonoBehaviour
{
    [Header("Parts (filled by the builder)")]
    public MenuShapeGraphic Panel;
    public MenuShapeGraphic Icon;
    public TMP_Text Label;

    [Header("Look")]
    [Range(0f, 1f)] public float NormalAlpha = 1f;
    [Range(0f, 1f)] public float DisabledAlpha = 0.25f;
    [Tooltip("The words and icons when not selected: lighter than the menu color, so they read well.")]
    [Range(0f, 1f)] public float WhiteInText = 0.55f;
    [Min(0f)] public float SelectedGlow = 10f;
    [Tooltip("Room between the icon and the word.")]
    [Min(0f)] public float IconGap = 10f;

    private CanvasGroup _group;

    public void SetContent(MenuShapeGraphic.ShapeType icon, string word)
    {
        Icon.SetShape(icon);
        Label.text = word;

        // the icon and the word are centred together
        float iconWidth = Icon.rectTransform.sizeDelta.x;
        float wordWidth = Label.GetPreferredValues(word).x;
        float left = -(iconWidth + IconGap + wordWidth) * 0.5f;
        Icon.rectTransform.anchoredPosition = new Vector2(left + iconWidth * 0.5f, 0f);
        Label.rectTransform.sizeDelta = new Vector2(wordWidth + 4f, Label.rectTransform.sizeDelta.y);
        Label.rectTransform.anchoredPosition = new Vector2(left + iconWidth + IconGap + wordWidth * 0.5f, 0f);
    }

    public void Refresh(bool selected, bool available, Color tint, Color dark)
    {
        if (_group == null) _group = GetComponent<CanvasGroup>();
        _group.alpha = !available ? DisabledAlpha : selected ? 1f : NormalAlpha;

        Panel.Set(tint, fill: selected ? 1f : 0.05f, glow: selected ? SelectedGlow : 0f);
        Color words = selected ? dark : Color.Lerp(tint, Color.white, WhiteInText);
        Icon.Set(words);
        Label.color = words;
    }
}
