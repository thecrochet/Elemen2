using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Adds the line "STICK SENSITIVITY (XBOX)   5" to an OPTIONS page. Put it on the OptionsPage object
// of the pause menu (CabinetMenu) and of the title menu (MainMenu). Those two scripts are not changed.
//
// WHAT IT CREATES, at Play only: one copy of the last option line, named "StickButton", under it.
// It then moves the lines a little closer together so everything fits. Nothing is saved in the scene or the prefab.
//
// The line shows the pad in use, and each kind of pad keeps its own value (see StickSettings).
public class StickSensitivityRow : MonoBehaviour
{
    [Tooltip("The option line to copy. Empty = the child named FlashButton.")]
    public Button LineToCopy;

    [Tooltip("The BACK button of the page (it does not move). Empty = the child named OptionsBackButton. Not needed on a MenuSlate.")]
    public Button BackButton;

    public string Label = "STICK SENSITIVITY";
    public string NoPadText = "NO GAMEPAD";

    private Button _row;
    private TMP_Text _text;
    private MenuSlate _slate;   // the page is on a slate: it draws the line (name, value, bar)
    private Color _textColor = Color.white;
    private Color _darkColor = Color.black;

    // what is written now, so the text is only rebuilt on a change
    private bool _shownSelected;
    private int _shownKind = -2;   // -1 = no gamepad
    private int _shownLevel;

    private void OnEnable()
    {
        if (_row == null) Build();
        _shownKind = -2;   // forces the text to be written
    }

    private void Build()
    {
        if (LineToCopy == null) LineToCopy = FindButton("FlashButton");
        if (BackButton == null) BackButton = FindButton("OptionsBackButton");

        _slate = GetComponentInParent<MenuSlate>(true);
        if (LineToCopy == null || (BackButton == null && _slate == null))
        {
            Debug.LogWarning("StickSensitivityRow: fill Line To Copy and Back Button (or put this script on the OptionsPage).", this);
            enabled = false;
            return;
        }

        // same colours as the menu around us
        CabinetMenu cabinet = GetComponentInParent<CabinetMenu>(true);
        MainMenu title = GetComponentInParent<MainMenu>(true);
        if (cabinet != null) { _textColor = cabinet.TextColor; _darkColor = cabinet.ScreenColor; }
        else if (title != null) { _textColor = title.TextColor; _darkColor = title.ScreenColor; }
        _darkColor.a = 1f;

        Transform parent = LineToCopy.transform.parent;
        _row = Instantiate(LineToCopy, parent);
        _row.name = "StickButton";
        _row.transform.SetSiblingIndex(LineToCopy.transform.GetSiblingIndex() + 1);
        _text = _row.GetComponentInChildren<TMP_Text>(true);

        // Enter / A / click = one step up, and from 10 back to 1
        _row.onClick.AddListener(() => Change(1, true));

        // hovering with the mouse selects the line, like the other ones
        EventTrigger trigger = _row.GetComponent<EventTrigger>();
        if (trigger == null) trigger = _row.gameObject.AddComponent<EventTrigger>();
        trigger.triggers.Clear();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ =>
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_row.gameObject);
        });
        trigger.triggers.Add(entry);

        MakeRoom(parent);
    }

    private Button FindButton(string objectName)
    {
        foreach (Button button in GetComponentsInChildren<Button>(true))
            if (button.name == objectName) return button;
        return null;
    }

    // The first line and BACK stay where they are, the lines between them share the space
    private void MakeRoom(Transform parent)
    {
        // a Layout Group already places its lines by itself
        if (parent.GetComponent<LayoutGroup>() != null) return;

        System.Collections.Generic.List<RectTransform> lines = new System.Collections.Generic.List<RectTransform>();
        foreach (Transform child in parent)
            if (child != _row.transform && child != BackButton.transform && child.GetComponent<Button>() != null)
                lines.Add((RectTransform)child);

        lines.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));   // top to bottom
        lines.Add((RectTransform)_row.transform);

        float top = lines[0].anchoredPosition.y;
        float back = ((RectTransform)BackButton.transform).anchoredPosition.y;
        float step = (top - back) / (lines.Count + 0.25f);   // a slightly bigger gap before BACK

        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].anchoredPosition = new Vector2(lines[i].anchoredPosition.x, top - step * i);
            lines[i].sizeDelta = new Vector2(lines[i].sizeDelta.x, Mathf.Min(lines[i].sizeDelta.y, step - 4f));
        }
    }

    // Time.timeScale is 0 in the pause menu, Update still runs
    private void Update()
    {
        EventSystem events = EventSystem.current;
        bool selected = events != null && events.currentSelectedGameObject == _row.gameObject;

        if (selected)
        {
            int step = HorizontalPress();
            if (step != 0) Change(step, false);
        }

        Write(selected);
    }

    private static void Change(int step, bool wrap)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return;   // no pad: nothing to set

        StickSettings.PadKind kind = StickSettings.KindOf(pad);
        int next = StickSettings.Get(kind) + step;
        if (wrap && next > StickSettings.Max) next = StickSettings.Min;
        StickSettings.Set(kind, next);
    }

    private void Write(bool selected)
    {
        Gamepad pad = Gamepad.current;
        int kind = pad != null ? (int)StickSettings.KindOf(pad) : -1;
        int level = pad != null ? StickSettings.Get((StickSettings.PadKind)kind) : 0;

        if (kind == _shownKind && level == _shownLevel && selected == _shownSelected) return;
        _shownKind = kind;
        _shownLevel = level;
        _shownSelected = selected;

        if (_slate != null)
        {
            if (kind < 0) _slate.WriteRow(_row, Label, NoPadText, -1f, selected);
            else _slate.WriteRow(_row, Label + " (" + StickSettings.NameOf((StickSettings.PadKind)kind) + ")", level.ToString(), (float)level / StickSettings.Max, selected);
            return;
        }

        if (_text == null) return;

        string line = kind < 0
            ? Label + "   " + NoPadText
            : Label + " (" + StickSettings.NameOf((StickSettings.PadKind)kind) + ")   " + level;

        _text.text = selected ? "> " + line : line;
        _text.color = selected ? _darkColor : _textColor;
    }

    private static int HorizontalPress()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;

        if ((keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame))) return -1;

        if ((keyboard != null && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)) ||
            (pad != null && (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame))) return 1;

        return 0;
    }
}
