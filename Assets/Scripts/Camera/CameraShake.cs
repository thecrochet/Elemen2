using System;
using Unity.Cinemachine;
using UnityEngine;

// The gameplay camera shake: ground pound, dash, explosion blocks... for every level and the hub.
//
// SETUP: put this script ONCE on the root of Assets/Prefabs/Camera/CameraRig.prefab. Nothing to link.
//   LevelCore and the HUB both use that prefab, so every scene gets it.
//
// HOW IT WORKS: one line of the "Shakes" list = one moment of the game that shakes the camera.
//   To shake on something new: add a line, Moment = Game Sound, and pick the sound in "Sound". No code needed.
//   (It works even if the sound has no clip, or if the player turned the sound volume down.)
//   If several shakes run together, only the strongest one is seen. They never add up.
//
// NO SHAKE IN A SCENE (the hub): untick this component on the CameraRig of that scene.
//
// The size is a percentage of the SCREEN HEIGHT, so a shake looks the same in a zoomed-out Camera Zone and in the hub.
// The player's own setting is the CAMERA SHAKE line of the OPTIONS page (see CameraShakeRow).
//
// It turns the real camera a tiny bit AFTER Cinemachine placed it, and takes that away before the next frame.
// So the controls, the Camera Zones and the bounds never feel it. A cinematic that switches the Cinemachine Brain
// off has no gameplay shake.
public enum ShakeMoment
{
    GameSound,            // any sound of the game: pick it in "Sound"
    PoundLanding,         // the ground pound ends on the floor
    PoundThroughBlock,    // the ground pound smashes a block and keeps falling
    EarthOrbSlam,         // the ground pound destroys an Orb_Earth
    EarthChargeLaunch,    // the ground pound that uses the charge given by that orb
    DashBreaksBlock,
    ExplosionHarmless,    // explosion block: you left in time, or broke it with a dash or a slam
    ExplosionDeadly,      // explosion block: the fuse ran out
    HeatWaveSurge,        // Overheat boss: the wave speeds up
    BigPadLaunch          // a bounce pad launch at "Big Pad Speed" or more
    // always add new moments at the END of this list
}

[DisallowMultipleComponent]
[DefaultExecutionOrder(-10000)]   // its Update removes the last shake before any other script looks at the camera
[AddComponentMenu("Elemento/Camera Shake")]
public class CameraShake : MonoBehaviour
{
    [Serializable]
    public class Shake
    {
        [Tooltip("Just a label for you.")]
        public string Name = "New shake";

        [Tooltip("Untick = this one never shakes.")]
        public bool Enabled = true;

        [Tooltip("What starts this shake.")]
        public ShakeMoment Moment = ShakeMoment.GameSound;

        [Tooltip("Only used when Moment = Game Sound: the sound that starts this shake.")]
        public SfxType Sound = SfxType.Dash;

        [Tooltip("How far the picture moves at the start, in percent of the screen height. 1 = about 11 pixels in 1080p.")]
        [Range(0f, 5f)] public float Strength = 1f;

        [Tooltip("Seconds until it is completely calm.")]
        [Range(0.05f, 1f)] public float Duration = 0.2f;

        [Tooltip("X = left/right, Y = up/down. A ground pound is mostly Y, a dash mostly X.")]
        public Vector2 Direction = Vector2.one;

        [Tooltip("Only for things placed in the level: it fades with the distance to the ball, and is gone this far away (world units). 0 = always full.")]
        [Min(0f)] public float MaxDistance = 0f;

        // the shake that is running now
        [NonSerialized] public float Size;
        [NonSerialized] public float Age;
    }

    [Tooltip("All the shakes together. 1 = as set below, 0 = none.")]
    [Range(0f, 2f)] public float GlobalStrength = 1f;

    [Tooltip("Shakes per second. Lower = heavy and slow, higher = nervous.")]
    [Range(5f, 30f)] public float Frequency = 16f;

    [Tooltip("A bounce pad launch shakes the camera from this launch strength. The Mega pad is 36 (55 after a ground pound), the normal pad 26 (36.5 after a ground pound).")]
    [Min(0f)] public float BigPadSpeed = 35f;

    public Shake[] Shakes =
    {
        new Shake { Name = "Pound: landing", Moment = ShakeMoment.PoundLanding, Strength = 2f, Duration = 0.28f, Direction = new Vector2(0.25f, 1f) },
        new Shake { Name = "Pound: through a block", Moment = ShakeMoment.PoundThroughBlock, Strength = 0.8f, Duration = 0.14f, Direction = new Vector2(0.25f, 1f) },
        new Shake { Name = "Pound: Earth orb destroyed", Moment = ShakeMoment.EarthOrbSlam, Strength = 2.6f, Duration = 0.32f, Direction = new Vector2(0.25f, 1f) },
        new Shake { Name = "Pound: Earth charge launch", Moment = ShakeMoment.EarthChargeLaunch, Strength = 0.6f, Duration = 0.16f, Direction = new Vector2(0.2f, 1f) },
        new Shake { Name = "Dash", Moment = ShakeMoment.GameSound, Sound = SfxType.Dash, Strength = 0.3f, Duration = 0.1f, Direction = new Vector2(1f, 0.3f) },
        new Shake { Name = "Dash breaks a block", Moment = ShakeMoment.DashBreaksBlock, Strength = 1f, Duration = 0.16f, Direction = new Vector2(1f, 0.4f) },
        new Shake { Name = "Explosion: harmless", Moment = ShakeMoment.ExplosionHarmless, Strength = 0.5f, Duration = 0.18f, Direction = Vector2.one, MaxDistance = 14f },
        new Shake { Name = "Explosion: deadly", Moment = ShakeMoment.ExplosionDeadly, Strength = 1.6f, Duration = 0.32f, Direction = Vector2.one, MaxDistance = 18f },
        new Shake { Name = "Stomp block", Moment = ShakeMoment.GameSound, Sound = SfxType.StompImpact, Strength = 0.6f, Duration = 0.18f, Direction = new Vector2(0.2f, 1f), MaxDistance = 12f },
        new Shake { Name = "Overheat wave speeds up", Moment = ShakeMoment.HeatWaveSurge, Strength = 0.8f, Duration = 0.45f, Direction = new Vector2(1f, 0.5f) },
        new Shake { Name = "Big bounce pad launch", Moment = ShakeMoment.BigPadLaunch, Strength = 1.2f, Duration = 0.2f, Direction = new Vector2(0.2f, 1f) },
    };

    private static CameraShake _current;

    private CinemachineBrain _brain;
    private Transform _ball;

    // the camera we turned, and its rotation before and after
    private Transform _turned;
    private Quaternion _clean;
    private Quaternion _shaken;

    // ------------------------------------------------------------------
    // CALLED BY THE GAME (they do nothing if the scene has no CameraShake)
    // ------------------------------------------------------------------
    public static void Play(ShakeMoment moment)
    {
        if (_current != null) _current.StartShakes(moment, default, false, Vector3.zero);
    }

    // Something placed in the level: weaker with the distance to the ball
    public static void PlayAt(ShakeMoment moment, Vector3 position)
    {
        if (_current != null) _current.StartShakes(moment, default, true, position);
    }

    public static void PadLaunched(float launchStrength)
    {
        if (_current != null && launchStrength >= _current.BigPadSpeed) Play(ShakeMoment.BigPadLaunch);
    }

    // Called by Sfx for every sound
    public static void OnSound(SfxType type)
    {
        if (_current != null) _current.StartShakes(ShakeMoment.GameSound, type, false, Vector3.zero);
    }

    public static void OnSound(SfxType type, Vector3 position)
    {
        if (_current != null) _current.StartShakes(ShakeMoment.GameSound, type, true, position);
    }

    private static void OnBlockBroken(DestructibleObject block, HitSource source, Bounds bounds)
    {
        if (source == HitSource.Dash) Play(ShakeMoment.DashBreaksBlock);
    }

    // ------------------------------------------------------------------
    // LIFE
    // ------------------------------------------------------------------
    private void Awake()
    {
        _brain = GetComponentInChildren<CinemachineBrain>(true);
        if (_brain == null)
            Debug.LogWarning("CameraShake: no Cinemachine Brain under '" + name + "'. Put this script on the root of CameraRig.", this);
    }

    private void Start()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
        if (player != null) _ball = player.transform;
    }

    private void OnEnable()
    {
        _current = this;
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraPlaced);
        DestructibleObject.Broken += OnBlockBroken;
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraPlaced);
        DestructibleObject.Broken -= OnBlockBroken;
        TakeShakeAway();
        StopAll();
        if (_current == this) _current = null;
    }

    private void StartShakes(ShakeMoment moment, SfxType sound, bool placed, Vector3 position)
    {
        // a retry always starts calm
        if (moment == ShakeMoment.GameSound && sound == SfxType.Respawn) StopAll();
        if (Shakes == null) return;

        for (int i = 0; i < Shakes.Length; i++)
        {
            Shake shake = Shakes[i];
            if (shake == null || !shake.Enabled || shake.Moment != moment) continue;
            if (moment == ShakeMoment.GameSound && shake.Sound != sound) continue;

            float size = shake.Strength;
            if (placed && shake.MaxDistance > 0f && _ball != null)
                size *= 1f - Mathf.Clamp01(Vector3.Distance(position, _ball.position) / shake.MaxDistance);

            Begin(shake, size);
        }
    }

    // A chain of explosions restarts the same shake, it never adds up. A weaker one does not cut a stronger one.
    private static void Begin(Shake shake, float size)
    {
        if (size <= 0f || size < SizeNow(shake)) return;
        shake.Size = size;
        shake.Age = 0f;
    }

    private static float SizeNow(Shake shake)
    {
        float left = 1f - Mathf.Clamp01(shake.Age / Mathf.Max(0.01f, shake.Duration));
        return shake.Size * left * left;
    }

    private void StopAll()
    {
        if (Shakes == null) return;
        for (int i = 0; i < Shakes.Length; i++)
            if (Shakes[i] != null) Shakes[i].Size = 0f;
    }

    // ------------------------------------------------------------------
    // THE CAMERA
    // ------------------------------------------------------------------
    private void Update()
    {
        TakeShakeAway();
    }

    private void TakeShakeAway()
    {
        // only if nobody else turned the camera since
        if (_turned != null && _turned.rotation == _shaken) _turned.rotation = _clean;
        _turned = null;
    }

    // Cinemachine has just placed the camera for this frame
    private void OnCameraPlaced(CinemachineBrain brain)
    {
        // the menus and cards freeze the game: the picture stays still behind them
        if (brain != _brain || Shakes == null || Time.timeScale == 0f) return;

        // the strongest shake of this frame wins
        Shake strongest = null;
        float size = 0f;

        for (int i = 0; i < Shakes.Length; i++)
        {
            Shake shake = Shakes[i];
            if (shake == null || shake.Size <= 0f) continue;

            float now = SizeNow(shake);
            if (now <= 0f) shake.Size = 0f;   // over
            else if (now > size) { size = now; strongest = shake; }
        }

        if (strongest == null) return;

        // Cos = full size on the very first frame: the hit is felt at once.
        // X is a little faster than Y, so the picture never just slides along a line.
        float turn = strongest.Age * Frequency * 2f * Mathf.PI;
        Vector2 offset = new Vector2(strongest.Direction.x * Mathf.Cos(turn * 1.3f), strongest.Direction.y * Mathf.Cos(turn));

        for (int i = 0; i < Shakes.Length; i++)
            if (Shakes[i] != null) Shakes[i].Age += Time.deltaTime;

        offset *= size * GlobalStrength;
        offset *= GameSettings.CameraShake / (float)GameSettings.MaxCameraShake;   // the player's own setting
        if (offset == Vector2.zero) return;

        Camera view = brain.OutputCamera;
        if (view == null) return;

        // percent of the screen height -> degrees
        TakeShakeAway();
        float degrees = view.fieldOfView / 100f;
        _turned = view.transform;
        _clean = _turned.rotation;
        _turned.rotation = _clean * Quaternion.Euler(offset.y * degrees, offset.x * degrees, 0f);
        _shaken = _turned.rotation;
    }

    // ------------------------------------------------------------------
    // TESTING (in Play mode: right click the component title, or its three dots)
    // ------------------------------------------------------------------
    [ContextMenu("Test/Pound landing")] private void TestPoundLanding() => Play(ShakeMoment.PoundLanding);
    [ContextMenu("Test/Pound through a block")] private void TestPoundThroughBlock() => Play(ShakeMoment.PoundThroughBlock);
    [ContextMenu("Test/Earth orb destroyed")] private void TestEarthOrbSlam() => Play(ShakeMoment.EarthOrbSlam);
    [ContextMenu("Test/Earth charge launch")] private void TestEarthChargeLaunch() => Play(ShakeMoment.EarthChargeLaunch);
    [ContextMenu("Test/Dash breaks a block")] private void TestDashBreaksBlock() => Play(ShakeMoment.DashBreaksBlock);
    [ContextMenu("Test/Deadly explosion")] private void TestExplosionDeadly() => Play(ShakeMoment.ExplosionDeadly);
    [ContextMenu("Test/Heat wave")] private void TestHeatWaveSurge() => Play(ShakeMoment.HeatWaveSurge);
    [ContextMenu("Test/Big pad launch")] private void TestBigPadLaunch() => Play(ShakeMoment.BigPadLaunch);
    [ContextMenu("Test/Dash")] private void TestDash() => OnSound(SfxType.Dash);
}
