using TMPro;
using UnityEngine;

// Shows all the saved Chips (code name: stars) of the levels in the scene list, as "[chip icon] x 12".
// Hidden while the title screen is up and while the level-select terminal is open.
// During play it sits in a corner of the screen (Inspector fields). The icon is drawn by code (CoreChipGraphic, the chip of the end card).
[RequireComponent(typeof(TMP_Text))]
public class HubStarCounter : MonoBehaviour
{
    [Tooltip("Text before the number, for example \"x \" gives \"x 12\".")]
    public string Label = "x ";

    [Header("Place (play)")]
    [Tooltip("Screen corner: (0,0) = lower left, (1,1) = upper right.")]
    public Vector2 Anchor = new Vector2(0f, 0f);
    [Tooltip("Distance from that corner, in canvas units. Right and up are positive.")]
    public Vector2 Offset = new Vector2(24f, 24f);
    [Min(8f)] public float FontSize = 28f;

    [Header("Chip icon")]
    public bool ShowIcon = true;
    [Min(4f)] public float IconSize = 26f;
    [Tooltip("Gap between the icon and the number.")]
    public float IconGap = 8f;
    public Color IconColor = new Color(0.35f, 0.95f, 1f, 1f);

    private TMP_Text _text;
    private CoreChipGraphic _icon;
    private int _lastShown = -1;
    private bool _visible = true;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        PlaceText();
        if (ShowIcon) BuildIcon();
    }

    private void Start()
    {
        Refresh();
    }

    // the corner, the size and the left alignment come from the fields above (no scene change needed)
    private void PlaceText()
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = Anchor;
        rect.pivot = new Vector2(Anchor.x, Anchor.y);
        // the number starts after the icon, which sits to its left (made for a LEFT corner)
        float iconRoom = ShowIcon ? IconSize + IconGap : 0f;
        rect.sizeDelta = new Vector2(160f, FontSize * 1.4f);
        rect.anchoredPosition = new Vector2(Offset.x + iconRoom, Offset.y);
        _text.fontSize = FontSize;
        _text.enableAutoSizing = false;
        _text.alignment = TextAlignmentOptions.MidlineLeft;
        _text.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private void BuildIcon()
    {
        var go = new GameObject("ChipIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(CoreChipGraphic));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-(IconSize * 0.5f + IconGap), 0f);
        rect.sizeDelta = new Vector2(IconSize, IconSize);

        _icon = go.GetComponent<CoreChipGraphic>();
        _icon.Shape = CoreChipGraphic.ChipShape.Chip;
        _icon.raycastTarget = false;
        _icon.color = IconColor;
        // the chip body (without pins) fills about 60 % of the box
        _icon.BodySize = IconSize * 0.6f;
        _icon.PinLength = IconSize * 0.14f;
        _icon.PinWidth = Mathf.Max(1f, IconSize * 0.07f);
        _icon.OutlineWidth = Mathf.Max(1f, IconSize * 0.06f);
        _icon.Redraw();
    }

    private void Update()
    {
        bool show = TitleScreen.Current == null
                    && !(LevelSelectTerminal.Instance != null && LevelSelectTerminal.Instance.IsOpen);
        if (show != _visible)
        {
            _visible = show;
            _text.enabled = show;
            if (_icon != null) _icon.enabled = show;
        }

        if (show) Refresh();
    }

    private void Refresh()
    {
        int total = LevelManager.GetTotalSavedStars();
        if (total == _lastShown) return;
        _lastShown = total;
        _text.text = Label + total;
    }
}
