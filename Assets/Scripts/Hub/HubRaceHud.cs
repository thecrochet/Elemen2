using TMPro;
using UnityEngine;

// The screen of a hub race: the time left and the charges taken. The card (offer, pause, result) is HubRaceCard.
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
    public HubRaceCard Card;

    private readonly char[] _time = new char[12];
    private int _shownCentis = -1;
    private bool _late;
    private Color _color = Color.white;

    private void Awake()
    {
        ShowRun(false);
        if (Card != null) Card.Hide();
        else Debug.LogWarning("HubRaceHud: Card is empty. Run Elemento > Hub > Build Races.", this);
    }

    public void SetColor(Color color)
    {
        color.a = 1f;
        _color = color;
        _late = false;
        if (TimeText != null) TimeText.color = color;
        if (CountText != null) CountText.color = color;
        if (Card != null) Card.SetColor(color);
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
        if (CountText != null) CountText.SetText("CHARGES {0} / {1}", taken, total);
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
}
