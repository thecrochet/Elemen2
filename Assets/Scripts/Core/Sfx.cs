using System;
using UnityEngine;

public enum SfxType
{
    Jump,
    DoubleJump,
    WallJump,
    Land,
    Dash,
    DashBoost,
    GroundPoundStart,
    GroundPoundImpact,
    GlideOpen,
    GravityFlip,
    GateSwitch,
    Checkpoint,
    PadLaunch,
    BlockCrack,
    BlockBreak,
    StompWarn,
    StompImpact,
    Death,
    LevelFinish
}

[Serializable]
public struct SfxEntry
{
    public SfxType Type;
    public AudioClip Clip;
    [Range(0f, 1f)] public float Volume;
    [Range(0f, 0.4f)] public float PitchVariation;
}

// Centralized 2D audio manager using a lookup array indexed by SfxType.
public class Sfx : MonoBehaviour
{
    public static Sfx Instance { get; private set; }

    public SfxEntry[] Sounds;
    [Range(0f, 1f)] public float MasterVolume = 1f;

    private AudioSource _source;
    private SfxEntry[] _lookup;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;

        // Map inspector entries into an enum-indexed array for fast playback lookups
        int count = Enum.GetValues(typeof(SfxType)).Length;
        _lookup = new SfxEntry[count];
        for (int i = 0; i < count; i++)
            _lookup[i].Volume = 1f;

        if (Sounds != null)
        {
            for (int i = 0; i < Sounds.Length; i++)
            {
                int index = (int)Sounds[i].Type;
                if (index >= 0 && index < count)
                    _lookup[index] = Sounds[i];
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static void Play(SfxType type)
    {
        if (Instance != null)
            Instance.PlaySound(type);
    }

    public static void PlayAt(SfxType type, Vector3 position)
    {
        if (Instance != null)
            Instance.PlaySound(type);
    }

    private void PlaySound(SfxType type)
    {
        int index = (int)type;
        if (_lookup == null || index < 0 || index >= _lookup.Length) return;

        SfxEntry entry = _lookup[index];
        if (entry.Clip == null) return;

        // Randomize pitch slightly so repeated sound effects feel less repetitive
        _source.pitch = 1f + UnityEngine.Random.Range(-entry.PitchVariation, entry.PitchVariation);
        _source.PlayOneShot(entry.Clip, entry.Volume * MasterVolume);
    }
}