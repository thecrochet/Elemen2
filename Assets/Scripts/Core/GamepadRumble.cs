using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// How ONE game event feels in the hands (one line of the list in the Inspector)
[System.Serializable]
public class RumbleEntry
{
    public string Name;   // just a label for you

    [Tooltip("The game event that vibrates. Same names as the sounds.")]
    public SfxType Event;

    [Tooltip("The big motor: deep and heavy (impacts).")]
    [Range(0f, 1f)] public float Heavy = 0.5f;

    [Tooltip("The small motor: light and buzzy (speed, electricity).")]
    [Range(0f, 1f)] public float Light = 0.5f;

    [Tooltip("Seconds. Under 0.08 many pads have no time to start.")]
    [Range(0.02f, 1.5f)] public float Duration = 0.15f;

    [Tooltip("0 = stops dead at the end. 1 = fades out during the whole vibration.")]
    [Range(0f, 1f)] public float Fade = 0.5f;

    public RumbleEntry() { }

    public RumbleEntry(SfxType type, float heavy, float light, float duration, float fade)
    {
        Name = type.ToString();
        Event = type;
        Heavy = heavy;
        Light = light;
        Duration = duration;
        Fade = fade;
    }
}

// Gamepad vibration. Put it on the Sfx PREFAB, next to the Sfx script: every scene then has it.
//
// Nothing to call by hand: Sfx.Play(...) already announces every event of the game, and it tells this script.
// To make another event vibrate, press + on the list and choose it.
//
// Desktop and Editor: the Input System moves the motors.
// Web build: Unity has no vibration there, so WebRumble.jslib asks the browser.
public class GamepadRumble : MonoBehaviour
{
    public static GamepadRumble Instance { get; private set; }

    [Header("What vibrates")]
    public RumbleEntry[] Events =
    {
        //                                       heavy  light  time   fade
        new RumbleEntry(SfxType.Dash,              0.25f, 0.60f, 0.12f, 0.5f),
        new RumbleEntry(SfxType.DashBoost,         0.35f, 0.70f, 0.16f, 0.5f),
        new RumbleEntry(SfxType.GroundPoundImpact, 1.00f, 0.50f, 0.22f, 0.7f),
        new RumbleEntry(SfxType.PadLaunch,         0.45f, 0.25f, 0.12f, 0.5f),
        new RumbleEntry(SfxType.Death,             0.80f, 1.00f, 0.25f, 0.6f),
        new RumbleEntry(SfxType.CeremonyClimax,    0.80f, 0.80f, 0.60f, 0.8f),
        new RumbleEntry(SfxType.BossExplode,       1.00f, 1.00f, 0.80f, 0.8f),
    };

    [Header("General")]
    [Tooltip("Multiplies everything. The player's own VIBRATION option (0 to 10) comes on top.")]
    [Range(0f, 1f)] public float MasterStrength = 1f;

    [Tooltip("ON = a player on the keyboard feels nothing, even with a gamepad plugged in.")]
    public bool OnlyWhenUsingGamepad = true;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    // the vibrations running now. Fixed size, created once: no garbage.
    private struct Pulse
    {
        public float Heavy, Light, Duration, Fade, Age;
        public bool InMenus;   // also runs while the game is paused
    }

    private readonly Pulse[] _pulses = new Pulse[6];

    private Gamepad _pad;          // the pad that vibrates now
    private float _sentHeavy;      // the last values sent to the motors
    private float _sentLight;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void ElementoRumble(float heavy, float light, float milliseconds);

    private const float WebInterval = 0.05f;   // seconds between two messages to the browser
    private const float WebHold = 120f;        // milliseconds: if the game stops talking, the pad stops by itself
    private float _webNextTime;
#endif

    // ------------------------------------------------------------------
    // CALLED BY OTHER SCRIPTS
    // ------------------------------------------------------------------
    // Called by Sfx for every event. strength = 1 for the player, less for something far from the camera.
    public static void Notify(SfxType type, float strength)
    {
        if (Instance != null && Instance.isActiveAndEnabled)
            Instance.PlayEvent(type, strength, false);
    }

    // A short sample for the options menu (the game is paused there)
    public static void Preview()
    {
        if (Instance == null || !Instance.isActiveAndEnabled) return;

        Instance.StopAll();   // the sample of the previous value must not cover the new one
        Instance.PlayEvent(SfxType.GroundPoundImpact, 1f, true);
    }

    private void PlayEvent(SfxType type, float strength, bool forced)
    {
        if (!forced && OnlyWhenUsingGamepad && !ButtonPrompt.UsingGamepad) return;
        if (Events == null) return;

        for (int i = 0; i < Events.Length; i++)
        {
            RumbleEntry entry = Events[i];
            if (entry == null || entry.Event != type) continue;

            float scale = strength * MasterStrength * GameSettings.Vibration / GameSettings.MaxVolume;
            if (scale > 0f) AddPulse(entry, scale, forced);
            return;
        }
    }

    private void AddPulse(RumbleEntry entry, float scale, bool inMenus)
    {
        // a free place, or else the one that is closest to its end
        int slot = 0;
        float least = float.MaxValue;

        for (int i = 0; i < _pulses.Length; i++)
        {
            float left = _pulses[i].Duration - _pulses[i].Age;
            if (left < least)
            {
                least = left;
                slot = i;
            }
        }

        _pulses[slot] = new Pulse
        {
            Heavy = entry.Heavy * scale,
            Light = entry.Light * scale,
            Duration = Mathf.Max(entry.Duration, 0.02f),
            Fade = entry.Fade,
            Age = 0f,
            InMenus = inMenus
        };
    }

    // ------------------------------------------------------------------
    // THE MOTORS
    // ------------------------------------------------------------------
    // LateUpdate: every event of this frame is already here, so the vibration starts on the same frame
    private void LateUpdate()
    {
        bool paused = Time.timeScale == 0f;
        float deltaTime = Time.unscaledDeltaTime;
        float heavy = 0f;
        float light = 0f;

        for (int i = 0; i < _pulses.Length; i++)
        {
            if (_pulses[i].Age >= _pulses[i].Duration) continue;

            // a menu or a card froze the game: its vibrations end now
            if (paused && !_pulses[i].InMenus)
            {
                _pulses[i].Age = _pulses[i].Duration;
                continue;
            }

            // the strongest one wins: a dash into a slam never adds up to a mess
            float power = PowerOf(_pulses[i]);
            heavy = Mathf.Max(heavy, _pulses[i].Heavy * power);
            light = Mathf.Max(light, _pulses[i].Light * power);

            _pulses[i].Age += deltaTime;
        }

        Send(Mathf.Clamp01(heavy), Mathf.Clamp01(light));
    }

    // 1 = full strength, then down to 0 during the fade
    private static float PowerOf(Pulse pulse)
    {
        float fadeTime = pulse.Duration * pulse.Fade;
        if (fadeTime <= 0f) return 1f;
        return Mathf.Clamp01((pulse.Duration - pulse.Age) / fadeTime);
    }

    private void Send(float heavy, float light)
    {
        bool silent = heavy <= 0f && light <= 0f;
        if (silent && _sentHeavy <= 0f && _sentLight <= 0f) return;   // already still

#if UNITY_WEBGL && !UNITY_EDITOR
        // the browser gets a short message every 0.05 s, at once for a start, a stop or a stronger hit
        bool stronger = heavy > _sentHeavy + 0.05f || light > _sentLight + 0.05f;
        if (!silent && !stronger && Time.unscaledTime < _webNextTime) return;

        _webNextTime = Time.unscaledTime + WebInterval;
        ElementoRumble(heavy, light, silent ? 0f : WebHold);
#else
        Gamepad pad = Gamepad.current;

        // the player took another pad: the old one must not keep vibrating
        if (pad != _pad)
        {
            StopPad();
            _pad = pad;
        }

        if (_pad == null) return;

        // only talk to the pad on a real change
        if (!silent && Mathf.Abs(heavy - _sentHeavy) < 0.01f && Mathf.Abs(light - _sentLight) < 0.01f) return;
        _pad.SetMotorSpeeds(heavy, light);
#endif

        _sentHeavy = heavy;
        _sentLight = light;
    }

    private void StopPad()
    {
        if (_pad != null && _pad.added) _pad.SetMotorSpeeds(0f, 0f);
        _sentHeavy = 0f;
        _sentLight = 0f;
    }

    // Everything stops now (scene change, the window loses the focus, the game quits)
    private void StopAll()
    {
        for (int i = 0; i < _pulses.Length; i++)
            _pulses[i].Age = _pulses[i].Duration;

#if UNITY_WEBGL && !UNITY_EDITOR
        if (_sentHeavy > 0f || _sentLight > 0f) ElementoRumble(0f, 0f, 0f);
#endif
        StopPad();
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        StopAll();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) StopAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // TESTS: in Play mode, right-click the title of this component
    // ------------------------------------------------------------------
    [ContextMenu("Test Dash")]
    private void TestDash() => PlayEvent(SfxType.Dash, 1f, true);

    [ContextMenu("Test Slam")]
    private void TestSlam() => PlayEvent(SfxType.GroundPoundImpact, 1f, true);

    [ContextMenu("Test Death")]
    private void TestDeath() => PlayEvent(SfxType.Death, 1f, true);
}
