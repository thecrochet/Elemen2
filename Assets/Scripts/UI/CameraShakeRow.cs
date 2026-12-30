using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Adds the line "CAMERA SHAKE   10" to an OPTIONS page (0 = OFF). Put it on the OptionsPage object of the pause menu
// and of the title menu, next to StickSensitivityRow. It works the same way, and the menu scripts are not changed.
//
// WHAT IT CREATES, at Play only: one copy of the last option line, named "ShakeButton".
// It then moves the lines a little closer together so everything fits. Nothing is saved in the scene or the prefab.
public class CameraShakeRow : MonoBehaviour
{
    [Tooltip("The option line to copy. Empty = the child named FlashButton.")]
    public Button LineToCopy;

    [Tooltip("The BACK button of the page (it does not move). Empty = the child named OptionsBackButton. Not needed on a MenuSlate.")]
    public Button BackButton;

    public string Label = "CAMERA SHAKE";

    private Button _row;
    private TMP_Text _text;
    private MenuSlate _slate;   // the page is on a slate: it draws the line (name, value, bar)
    private Color _textColor = Color.white;
    private Color _darkColor = Color.black;

    // what is written now, so the text is only rebuilt on a change
    private bool _shownSelected;
    private int _shownLevel = -1;

    private void OnEnable()
    {
        if (_row == null) Build();
        _shownLevel = -1;   // forces the text to be written
    }

    private void Build()
    {
        if (LineToCopy == null) LineToCopy = FindButton("FlashButton");
        if (BackButton == null) BackButton = FindButton("OptionsBackButton");

        _slate = GetComponentInParent<MenuSlate>(true);
        if (LineToCopy == null || (BackButton == null && _slate == null))
        {
            Debug.LogWarning("CameraShakeRow: fill Line To Copy and Back Button (or put this script on the OptionsPage).", this);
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
        _row.name = "ShakeButton";
        _row.transform.SetSiblingIndex(LineToCopy.transform.GetSiblingIndex() + 1);
        _text = _row.GetComponentInChildren<TMP_Text>(true);

        // Enter / A / click = one step up, and from 10 back to 0
        _row.onClick.AddListener(() =>
        {
            Change(1, true);
            Sfx.Play(SfxType.MenuConfirm);
        });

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
        int next = GameSettings.CameraShake + step;
        if (wrap && next > GameSettings.MaxCameraShake) next = 0;
        GameSettings.CameraShake = next;   // it stays between 0 and 10 by itself
    }

    private void Write(bool selected)
    {
        int level = GameSettings.CameraShake;
        if (level == _shownLevel && selected == _shownSelected) return;
        _shownLevel = level;
        _shownSelected = selected;

        if (_slate != null)
        {
            _slate.WriteRow(_row, Label, level > 0 ? level.ToString() : "OFF", (float)level / GameSettings.MaxCameraShake, selected);
            return;
        }

        if (_text == null) return;

        string line = Label + "   " + (level == 0 ? "OFF" : level.ToString());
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
