using UnityEngine;

// LOOK A of OVERHEAT.SYS: a glowing mouth on the face of the wall, with two rows of triangle teeth.
// It is ONLY a look: it never changes where the wave kills (the kill line is the straight front of the wall).
//
//   - It breathes a little all the time.
//   - It opens wide while the wave SURGES (the ball is far ahead) and in FRENZY zones (HeatWave.Intensity).
//   - It slowly follows the height of the ball, so the wave seems to look at you.
//
// SETUP: GameObject > Elemento > Hazards > Heat Wave: Build Look A builds it for you.
//   Mouth                this script
//    +- Core              a glowing quad (its height follows the opening)
//    +- UpperJaw          teeth that point down (the jaw moves up when the mouth opens)
//    +- LowerJaw          teeth that point up (the jaw moves down)
public class HeatWaveMouth : MonoBehaviour
{
    [Header("Parts")]
    public Transform UpperJaw;
    public Transform LowerJaw;

    // the glowing quad between the teeth: its height becomes the opening
    public Transform Core;

    [Header("Opening (units between the tips of the teeth)")]
    [Min(0f)] public float ClosedGap = 1.2f;
    [Min(0f)] public float OpenGap = 5f;

    // the small breathing movement
    [Min(0f)] public float BreathAmount = 0.35f;
    [Min(0f)] public float BreathSpeed = 1.4f;

    [Header("Follow the ball (look only)")]
    public bool FollowPlayerHeight = true;

    // seconds the mouth takes to catch up with the ball's height
    [Min(0.01f)] public float FollowSmoothTime = 0.35f;

    // the mouth never goes lower or higher than this (world Y)
    public float MinY = 1.5f;
    public float MaxY = 7f;

    public CC_ELEMENTO Player;

    private HeatWave _wave;
    private float _followVelocity;

    private void Awake()
    {
        _wave = GetComponentInParent<HeatWave>();

        if (_wave == null)
            Debug.LogWarning("HeatWaveMouth: no HeatWave on a parent object, the mouth will only breathe.", this);
    }

    private void Start()
    {
        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();
    }

    private void LateUpdate()
    {
        // a surge (ball far ahead) or a frenzy zone both open the mouth wider
        float surge = _wave != null ? Mathf.Max(_wave.Surge, _wave.Intensity) : 0f;

        float gap = Mathf.Lerp(ClosedGap, OpenGap, surge);
        gap += Mathf.Sin(Time.time * BreathSpeed) * BreathAmount * (1f - surge * 0.6f);
        gap = Mathf.Max(gap, 0f);

        SetLocalY(UpperJaw, gap * 0.5f);
        SetLocalY(LowerJaw, -gap * 0.5f);

        if (Core != null)
        {
            Vector3 scale = Core.localScale;
            scale.y = Mathf.Max(gap, 0.01f);
            Core.localScale = scale;
        }

        // once the wave cools down (end of the boss) the mouth stops following and sinks with the wall
        if (FollowPlayerHeight && Player != null && (_wave == null || !_wave.IsCooling))
        {
            float targetY = Mathf.Clamp(Player.BallCenterPosition.y, MinY, MaxY);

            Vector3 position = transform.position;
            position.y = Mathf.SmoothDamp(position.y, targetY, ref _followVelocity, FollowSmoothTime);
            transform.position = position;
        }
    }

    private static void SetLocalY(Transform target, float y)
    {
        if (target == null) return;

        Vector3 position = target.localPosition;
        position.y = y;
        target.localPosition = position;
    }
}