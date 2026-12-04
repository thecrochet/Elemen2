using UnityEngine;
using UnityEngine.UI;
using TMPro;

// An optional speedrun timer drawn like neon tubes (segments), M:SS.cc. Off by default.
// The player's choice is saved. The pause menu button calls Toggle().
// It makes no garbage: it only switches segment colors.
public class NeonTimer : MonoBehaviour
{
    public CanvasGroup Group;

    // 5 digits x 7 segments: minutes, seconds tens, seconds, tenths, hundredths
    public Image[] Segments;

    // the text of the pause menu button
    public TMP_Text ButtonLabel;

    public Color LitColor = new Color(0.35f, 0.95f, 1f, 1f);
    public Color OffColor = new Color(0.35f, 0.95f, 1f, 0.08f);

    private const string Key = "ShowSpeedrunTimer";

    // which segments are lit for 0..9 (bit 0 = top, then clockwise, bit 6 = middle)
    private static readonly int[] Digits = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

    private bool _show;
    private int _lastCentis = -1;

    private void Start()
    {
        _show = PlayerPrefs.GetInt(Key, 0) == 1;
        UpdateLabel();
    }

    public void Toggle()
    {
        _show = !_show;
        PlayerPrefs.SetInt(Key, _show ? 1 : 0);
        PlayerPrefs.Save();
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        if (ButtonLabel != null)
            ButtonLabel.text = _show ? "TIMER: ON" : "TIMER: OFF";
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        bool visible = _show && level != null && !level.IsFinished;

        Group.alpha = visible ? 0.9f : 0f;
        if (!visible) return;

        int centis = (int)(level.LevelTime * 100f);
        if (centis == _lastCentis) return;
        _lastCentis = centis;

        // one minute digit: stops at 9:59.99
        int c = Mathf.Min(centis, 59999);

        SetDigit(0, c / 6000);
        SetDigit(1, (c / 1000) % 6);
        SetDigit(2, (c / 100) % 10);
        SetDigit(3, (c / 10) % 10);
        SetDigit(4, c % 10);
    }

    private void SetDigit(int position, int value)
    {
        for (int s = 0; s < 7; s++)
            Segments[position * 7 + s].color = (Digits[value] & (1 << s)) != 0 ? LitColor : OffColor;
    }
}
