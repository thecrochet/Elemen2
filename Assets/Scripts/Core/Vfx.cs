using System;
using UnityEngine;

public enum VfxType
{
    Jump,
    Land,
    DoubleJump,
    WallJump,
    DashStart,
    GroundPoundImpact,
    GlideOpen,
    GravityFlip,
    GateSwitch,
    Death,
    Respawn,
    DashTrail,
    RunTrail,
    GlideStream,
    WallSlide,
    AmbientFire,
    AmbientAir,
    AmbientEarth,
    AmbientWater,
    AmbientBase,
    AmbientAether
}

// Manages one-shot and looping particle effects, matched automatically by child GameObject name.
public class Vfx : MonoBehaviour
{
    public static Vfx Instance { get; private set; }

    [Header("Tint Colors")]
    public Color BaseColor = new Color(1f, 0.85f, 0.25f, 1f);
    public Color FireColor = new Color(1f, 0.35f, 0.05f, 1f);
    public Color AirColor = new Color(0.8f, 0.95f, 1f, 1f);
    public Color EarthColor = new Color(0.45f, 1f, 0.3f, 1f);
    public Color WaterColor = new Color(0.2f, 0.75f, 1f, 1f);
    public Color AetherColor = new Color(0.75f, 0.3f, 1f, 1f);

    private ParticleSystem[] _effects;
    private ParticleSystem.MainModule[] _mains;
    private bool[] _isLoop;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        int count = Enum.GetValues(typeof(VfxType)).Length;
        _effects = new ParticleSystem[count];
        _mains = new ParticleSystem.MainModule[count];
        _isLoop = new bool[count];

        // Auto-register any child ParticleSystem whose name matches a VfxType
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            if (Enum.TryParse(ps.gameObject.name, true, out VfxType type))
            {
                int index = (int)type;
                _effects[index] = ps;
                _mains[index] = ps.main;
                _isLoop[index] = ps.main.loop;
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static void Play(VfxType type, Vector3 position, Quaternion rotation)
    {
        if (Instance != null)
            Instance.PlayOneShot(type, position, rotation, false, Color.white);
    }

    public static void PlayTinted(VfxType type, Vector3 position, Quaternion rotation, PowerUpType power)
    {
        if (Instance != null)
            Instance.PlayOneShot(type, position, rotation, true, Instance.GetColor(power));
    }

    public static void SetLoop(VfxType type, bool active)
    {
        if (Instance != null)
            Instance.ToggleLoop(type, active);
    }

    // Enables only the ambient particle loop for the player's current element
    public static void SetAmbient(PowerUpType power)
    {
        if (Instance == null) return;

        Instance.ToggleLoop(VfxType.AmbientFire, power == PowerUpType.Fire);
        Instance.ToggleLoop(VfxType.AmbientAir, power == PowerUpType.Air);
        Instance.ToggleLoop(VfxType.AmbientEarth, power == PowerUpType.Earth);
        Instance.ToggleLoop(VfxType.AmbientWater, power == PowerUpType.Water);
        Instance.ToggleLoop(VfxType.AmbientBase, power == PowerUpType.None);
        Instance.ToggleLoop(VfxType.AmbientAether, power == PowerUpType.Aether);
    }

    public static void StopAllLoops()
    {
        if (Instance == null) return;
        for (int i = 0; i < Instance._effects.Length; i++)
        {
            if (Instance._effects[i] != null && Instance._isLoop[i])
                Instance._effects[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void PlayOneShot(VfxType type, Vector3 position, Quaternion rotation, bool tint, Color color)
    {
        int index = (int)type;
        if (_effects == null || index < 0 || index >= _effects.Length) return;

        ParticleSystem ps = _effects[index];
        if (ps == null || _isLoop[index]) return;

        if (tint)
            _mains[index].startColor = color;

        ps.transform.SetPositionAndRotation(position, rotation);
        ps.Play(true);
    }

    private void ToggleLoop(VfxType type, bool active)
    {
        int index = (int)type;
        if (_effects == null || index < 0 || index >= _effects.Length) return;

        ParticleSystem ps = _effects[index];
        if (ps == null || !_isLoop[index]) return;

        if (active && !ps.isPlaying)
            ps.Play(true);
        else if (!active && ps.isPlaying)
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public Color GetColor(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return FireColor;
            case PowerUpType.Air: return AirColor;
            case PowerUpType.Earth: return EarthColor;
            case PowerUpType.Water: return WaterColor;
            case PowerUpType.Aether: return AetherColor;
            default: return BaseColor;
        }
    }
}