using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line of the shop's list: the title of a group, or a skin (symbol, name, and its price or its state).
// Made by the builder. ShopTerminal writes in it only when something changes.
public class ShopRow : MonoBehaviour
{
    public Image Fill;
    public Image Outline;
    [Tooltip("The > of the selected line.")]
    public TMP_Text Cursor;
    public TMP_Text Symbol;
    public TMP_Text Name;
    [Tooltip("The price or the state, on the right.")]
    public TMP_Text State;
    public Image Diamond;
    [Tooltip("The title of a group (the other parts are then empty).")]
    public TMP_Text Title;

    public RectTransform Rect => (RectTransform)transform;

    public void ShowNothing()
    {
        ShowParts(false, false, false, false);
    }

    public void ShowTitle(string words, Color ink)
    {
        ShowParts(true, false, false, false);
        Title.text = words;
        Title.color = ink;
    }

    public void ShowSkin(string symbol, string skinName, string state, bool price, bool selected, Color ink, Color stateInk)
    {
        ShowParts(false, true, selected, price);
        Symbol.text = symbol;
        Name.text = skinName;
        State.text = state;
        Symbol.color = ink;
        Name.color = ink;
        State.color = stateInk;
    }

    private void ShowParts(bool title, bool skin, bool selected, bool price)
    {
        Title.enabled = title;
        Symbol.enabled = skin;
        Name.enabled = skin;
        State.enabled = skin;
        Diamond.enabled = price;
        Cursor.enabled = selected;
        Fill.enabled = selected;
        Outline.enabled = selected;
    }
}
