using UnityEngine;
using UnityEngine.Serialization;

// CeremonyProfile: how the celebration LOOKS for one power (an asset: one for Base, Fire, Earth, Water, Air).
// PowerUnlockCeremony plays the same steps for every power: rise, charge, break free, light wave, reveal.
// This asset only changes the colors, the rhythm and the effects.
// New one: right-click in the Project window > Create > Elemento > Ceremony Profile.
[CreateAssetMenu(fileName = "Ceremony_New", menuName = "Elemento/Ceremony Profile")]
public class CeremonyProfile : ScriptableObject
{
    [Header("Look")]
    [Tooltip("The color of the power: arcs, shockwave, hot edges of the broken shell.")]
    [ColorUsage(false, true)] public Color PowerColor = new Color(3f, 2.1f, 0.5f, 1f);

    [Tooltip("The effects (a prefab with a CeremonyEffects). Empty = no extra effects.")]
    public CeremonyEffects EffectsPrefab;

    [Tooltip("The TRUE look of the ball, revealed at the climax and kept. Only for the base power (it replaces BallVisuals > No Power Material). Empty = not changed.")]
    public Material BallMaterial;

    [Tooltip("The big 3D power slate shown right after the break (texts, colours, timings). Empty = no slate.")]
    public PowerSlateProfile Slate;

    [Header("Charge")]
    [Tooltip("Seconds. Arcs crawl over the ball, the pulse speeds up.")]
    [Min(0.1f)] public float ChargeTime = 2.6f;
    [Tooltip("The ball (and the portal) rise this much more during the charge, in world units.")]
    public float ChargeRise = 1.5f;
    [Tooltip("Pulses per second at the start and at the end.")]
    public float PulseStart = 1.2f;
    [FormerlySerializedAs("PulseEnd")]
    [SerializeField] private float _pulseEnd = 7f;
    [Tooltip("Menu option Flashes OFF: the pulse never goes faster than this many per second.")]
    [Min(0.1f)] public float PulseMaxFlashesOff = 2f;

    // The pulses per second at the end of the charge, as the ceremony reads it: the value above,
    // capped when the menu option Flashes is OFF (fewer than 3 flashes per second, for players sensitive to light)
    public float PulseEnd => GameSettings.Flashes ? _pulseEnd : Mathf.Min(_pulseEnd, PulseMaxFlashesOff);
    [Tooltip("How much the ball swells on each pulse (0.2 = 20 percent).")]
    [Range(0f, 1f)] public float PulseAmount = 0.22f;
    [Tooltip("The ball trembles at the end of the charge (world units).")]
    public float Tremble = 0.06f;
    [Tooltip("The held breath: just before the break everything stops and the ball shrinks, for this many seconds.")]
    [Min(0f)] public float BreathTime = 0.22f;

    [Header("Broken shell (only when the ball uses the Ball/Broken shader)")]
    [Tooltip("The color of the cracks when they are full of light.")]
    [ColorUsage(false, true)] public Color CrackColor = new Color(5f, 3.6f, 1f, 1f);
    [Tooltip("The width of the cracks at the end of the charge.")]
    [Range(0.005f, 0.3f)] public float CrackWidth = 0.16f;

    [Header("Break free")]
    [Tooltip("White flash, 0 to 1. The option 'Flashes' of the menu can switch it off.")]
    [Range(0f, 1f)] public float Flash = 0.9f;
    [Tooltip("Camera shake (world units).")]
    [Min(0f)] public float Shake = 0.45f;
    [Min(0.01f)] public float ShakeTime = 0.6f;
    [Tooltip("The ball appears this much bigger, then settles. 0.6 = 60 percent.")]
    [Range(0f, 2f)] public float BirthPop = 0.6f;
}
