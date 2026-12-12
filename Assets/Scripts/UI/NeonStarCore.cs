using UnityEngine;
using UnityEngine.UI;

// The star pace without numbers: a golden ball with 3 arcs around it, one arc per star.
// The current arc drains with the level clock. Zero stars = the ball turns into a hollow red ring.
// Built for you by Elemento > UI > Build Neon HUD.
//
// TIME ORBS: the arcs follow the clock, so a bonus refills them and a malus drains them by itself.
// TimeBonusHud calls BonusPulse(color) when the flying ring lands: the core swells a little and the core + arcs
// glow in the orb's color (bright yellow for a gold orb, red for a malus), then settle back to normal.
public class NeonStarCore : MonoBehaviour
{
    [Header("Parts (filled by the builder)")]
    public CanvasGroup Group;
    public Image[] Arcs;          // 0 = third star (drains first), 1 = second, 2 = first
    public Image Ball;
    public Image EmptyRing;       // shown at 0 stars

    [Header("Look")]
    [Range(0f, 1f)] public float Opacity = 0.8f;
    public Color GoldColor = new Color(1f, 0.8f, 0.25f, 1f);
    public Color EmptyColor = new Color(1f, 0.2f, 0.28f, 1f);

    [Header("Feel")]
    public float RefillSpeed = 4f;     // how fast the arcs rewind after a death
    public float PulseSize = 0.2f;     // how much the core grows when a star is lost
    public float PulseTime = 0.25f;

    [Header("Time bonus (Time Orbs)")]
    [Tooltip("How much the core grows when a Time Orb lands (0 = no swell).")]
    [Range(0f, 0.5f)] public float BonusPulseSize = 0.12f;

    [Tooltip("Seconds the glow takes to settle back to normal.")]
    [Min(0.01f)] public float BonusFlashTime = 0.4f;

    [Tooltip("How much the arcs take the orb's color too (0 = only the core glows).")]
    [Range(0f, 1f)] public float BonusArcGlow = 0.6f;

    // a sprite arc covers 108 degrees = 0.3 of the full circle
    private const float ArcFill = 0.3f;

    private readonly float[] _shown = { 1f, 1f, 1f };
    private int _stars = -1;
    private float _pulse;
    private float _bonusPulse;
    private float _flash;
    private Color _ballColor;
    private Color _flashColor = Color.white;

    // Called by TimeBonusHud when a Time Orb lands on the core. "color" = the orb's color.
    public void BonusPulse(Color color)
    {
        _flashColor = color;
        _flashColor.a = 1f;
        _bonusPulse = 1f;
        _flash = 1f;
    }

    private void Update()
    {
        LevelManager level = LevelManager.Instance;
        bool visible = level != null && level.EnableStars && !level.IsFinished;

        Group.alpha = visible ? Opacity : 0f;
        if (!visible) return;

        float time = level.LevelTime;

        Drain(0, 1f - Passed(0f, level.ThreeStarTime, time));
        Drain(1, 1f - Passed(level.ThreeStarTime, level.TwoStarTime, time));
        Drain(2, 1f - Passed(level.TwoStarTime, level.OneStarTime, time));

        int stars = level.GetStarsForTime(time);

        if (stars != _stars)
        {
            // losing a star: sound + pulse. Getting it back (after a death or a Time Orb) is silent.
            if (_stars >= 0 && stars < _stars)
            {
                Sfx.Play(SfxType.StarLost);
                _pulse = 1f;
            }

            _stars = stars;
            Ball.enabled = stars > 0;
            EmptyRing.enabled = stars == 0;

            // the ball gets a little dimmer with each lost star
            float light = 0.55f + 0.15f * stars;
            _ballColor = new Color(GoldColor.r * light, GoldColor.g * light, GoldColor.b * light, 1f);
            ApplyColors();
        }

        float dt = Time.unscaledDeltaTime;
        _pulse = Mathf.MoveTowards(_pulse, 0f, dt / Mathf.Max(PulseTime, 0.01f));

        // the bonus glow fades back to gold (colors are only rewritten while it fades: no per-frame work at rest)
        if (_flash > 0f)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt / BonusFlashTime);
            _bonusPulse = _flash;
            ApplyColors();
        }

        transform.localScale = Vector3.one * (1f + PulseSize * _pulse + BonusPulseSize * _bonusPulse);
    }

    private void ApplyColors()
    {
        // eased: the flash is strong at first, then melts into the gold
        float t = _flash * _flash;
        Ball.color = Color.Lerp(_ballColor, _flashColor, t);
        EmptyRing.color = Color.Lerp(EmptyColor, _flashColor, t);
    }

    // 0 = this time window has not started, 1 = it is over
    private static float Passed(float from, float to, float time)
    {
        if (to <= from) return time > to ? 1f : 0f;
        return Mathf.Clamp01((time - from) / (to - from));
    }

    private void Drain(int index, float target)
    {
        // draining follows the clock exactly, refilling is a quick rewind
        _shown[index] = target < _shown[index]
            ? target
            : Mathf.MoveTowards(_shown[index], target, RefillSpeed * Time.unscaledDeltaTime);

        Arcs[index].color = _flash > 0f ? Color.Lerp(GoldColor, _flashColor, _flash * _flash * BonusArcGlow) : GoldColor;
        Arcs[index].fillAmount = ArcFill * _shown[index];
    }
}