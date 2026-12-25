using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The screen of a hub race: the time left and the atom count, plus a plain card (offer, pause, result).
// It only draws: HubRace reads the buttons and decides.
public class HubRaceHud : MonoBehaviour
{
    [Header("During the race")]
    public GameObject RunPanel;
    public TMP_Text TimeText;
    public TMP_Text CountText;
    [Tooltip("The time turns to this color for the last seconds.")]
    public Color LateColor = new Color(1f, 0.12f, 0.12f, 1f);
    [Min(0f)] public float LateSeconds = 10f;

    [Header("Card")]
    public GameObject CardPanel;
    public Graphic Accent;
    public TMP_Text TitleText;
    public TMP_Text HeaderText;
    public TMP_Text BodyText;
    [Tooltip("One text per button (3).")]
    public TMP_Text[] OptionTexts = new TMP_Text[0];
    public Color DimColor = new Color(0.55f, 0.57f, 0.64f, 1f);

    private readonly char[] _time = new char[12];
    private int _shownCentis = -1;
    private bool _late;
    private Color _color = Color.white;
    private string[] _options = new string[0];

    private void Awake()
    {
        ShowRun(false);
        HideCard();
    }

    public void SetColor(Color color)
    {
        color.a = 1f;
        _color = color;
        _late = false;
        if (TimeText != null) TimeText.color = color;
        if (CountText != null) CountText.color = color;
        if (TitleText != null) TitleText.color = color;
        if (Accent != null) Accent.color = color;
    }

    public void ShowRun(bool shown)
    {
        if (RunPanel != null) RunPanel.SetActive(shown);
    }

    // called every frame: rewritten only when the shown number changes, no garbage
    public void SetTime(float left)
    {
        // rounded up: 0:00.00 is only shown once the time is really over
        int centis = Mathf.CeilToInt(Mathf.Max(0f, left) * 100f - 0.001f);
        if (centis == _shownCentis || TimeText == null) return;

        _shownCentis = centis;
        TimeText.SetCharArray(_time, 0, Write(_time, centis));

        bool late = left < LateSeconds;
        if (late == _late) return;
        _late = late;
        TimeText.color = late ? LateColor : _color;
    }

    public void SetCount(int taken, int total)
    {
        if (CountText != null) CountText.SetText("ATOMS {0} / {1}", taken, total);
    }

    // "60.00"
    private static int Write(char[] buffer, int centis)
    {
        int seconds = Mathf.Min(centis / 100, 999);
        int n = 0;
        if (seconds >= 100) buffer[n++] = (char)('0' + seconds / 100);
        buffer[n++] = (char)('0' + seconds / 10 % 10);
        buffer[n++] = (char)('0' + seconds % 10);
        buffer[n++] = '.';
        buffer[n++] = (char)('0' + centis / 10 % 10);
        buffer[n++] = (char)('0' + centis % 10);
        return n;
    }

    public void ShowCard(string title, string header, string body, string[] options, int selected)
    {
        if (CardPanel == null) return;

        _options = options;
        if (TitleText != null) TitleText.text = title;
        if (HeaderText != null) HeaderText.text = header;
        if (BodyText != null) BodyText.text = body;
        for (int i = 0; i < OptionTexts.Length; i++)
            if (OptionTexts[i] != null) OptionTexts[i].gameObject.SetActive(i < options.Length);

        CardPanel.SetActive(true);
        Select(selected);
    }

    public void Select(int selected)
    {
        for (int i = 0; i < OptionTexts.Length && i < _options.Length; i++)
        {
            if (OptionTexts[i] == null) continue;
            OptionTexts[i].text = i == selected ? "> " + _options[i] + " <" : _options[i];
            OptionTexts[i].color = i == selected ? _color : DimColor;
        }
    }

    public void HideCard()
    {
        if (CardPanel != null) CardPanel.SetActive(false);
    }
}
