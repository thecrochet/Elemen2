using System.Collections.Generic;
using UnityEngine;

// Every sound event of the game. To add a new sound later, add a name at the END of this list.
public enum SfxType
{
    Jump,
    DoubleJump,
    WallJump,
    Land,
    Dash,
    GroundPoundStart,
    GroundPoundImpact,
    PadLaunch,
    GlideOpen,
    GravityFlip,
    Death,
    Respawn,
    PowerUp,
    Checkpoint,
    BlockBreak,
    LevelFinish,
    CrumbleWarn,
    CrumbleFall,
    StompWarn,
    StompImpact,

    // added in Kit 7 (always add new events at the END of this list)
    FireJetWarn,
    FireJetOn,
    LeaperWarn,
    LeaperLeap,
    LeaperSplash,
    DashBoost,
    LaneEnter,
    ChargeGain,
    GateCross,
    DiamondCollect,
    AtomCollect,
    CannonShoot,
    HazardHit,
    CrackHit,
    StarLost,

    // added with the recharge orbs (always add new events at the END of this list)
    RechargeUse,
    RechargeReturn,

    // added with the time orbs (always add new events at the END of this list)
    TimeOrbCollect,
    TimeOrbMalus,    // the red orb: time added to the clock

    // added with the cache block (always add new events at the END of this list)
    CacheFlush,      // one cache block exploding (plays for every block of the ripple, use MinInterval to thin it)

    // added with the level End Card (always add new events at the END of this list)
    CoreChipLight,   // a Core chip lights up on the card
    CoreStamp,       // a NEW Core lands with its "+1 CORE" stamp
    CircuitComplete, // all 3 Cores: the pulse runs around the circuit
    NewBestStamp,    // the NEW BEST stamp
    TimeDecrypt,     // a hidden Core time decrypts
    EndCardOpen,     // the card boots in
    MenuMove,        // the selection moves to another button
    MenuConfirm,     // a button is chosen

    // added with the boss defeat finale (always add new events at the END of this list)
    BossLunge,       // boss surges up toward the camera
    BossExplode,     // boss implodes/explodes in front of the lens

    // added after the SFX audit, Dec 2026 (always add new events at the END of this list)
    // --- menus, shop and cards ---
    MenuOpen,            // a menu, the shop or the level select opens
    MenuClose,           // it closes
    MenuBack,            // back / cancel
    MenuDeny,            // locked level, missing note, not enough diamonds
    ShopPurchase,        // a skin is bought
    SkinEquip,           // an owned skin is equipped
    PowerCardOpen,       // the "NEW POWER" card opens
    AlertAlarm,          // one ring of the boss alert card
    AlertShatter,        // the boss alert card breaks apart

    // --- hub ---
    HubLockOpen,         // a hub world opens for good
    HubContactActivate,  // a contact pad turns on
    HubContactExpire,    // a timed contact pad runs out

    // --- tutorial and power ceremony ---
    GridReveal,          // the neon grid fades in
    CeremonyCharge,      // the ball charges in the portal (about 2.6 s)
    CeremonyClimax,      // the shell breaks, the power is yours
    PowerOnWave,         // the light wave runs through the level

    // --- world mechanics and hazards ---
    DashHoldCatch,       // the barrel catches the ball
    WaterSplashIn,       // into the coolant pool
    WaterSplashOut,      // out of the coolant pool
    SwimStroke,          // one stroke in the Swim pool
    GustEnter,           // gliding into a gust lane
    UpdraftLift,         // gliding into an updraft
    AirCurrentWarn,      // an intermittent wind is about to come back
    LaserWarn,
    LaserOn,
    PolarityWarn,
    PolarityOn,
    MemoryLeakWarn,
    MemoryLeakDischarge,
    DataStreamWarn,
    DataStreamOn,

    // --- boss: OVERHEAT.SYS ---
    HeatWaveSurge,       // the wave speeds up to catch the ball
    HeatMeltBite,        // the wave eats a block

    // added with the electric cable (always add new events at the END of this list)
    CableEnter,          // the ball turns into a spark and goes into the cable
    CableExit,           // it leaves it (jump, or the end of the cable)

    // added with the hub races (always add new events at the END of this list)
    RaceEnter,           // SEAL: the race begins
    MiniAtom,            // a mini atom is taken (HubRace raises the pitch a little each time)
    RaceTick,            // each of the last 10 seconds
    RaceWin,             // the last mini atom: the lights fly in and form the real atom
    RaceLose,            // time out
    RaceSuck,            // SEAL: the hole pulls the ball in (about 1.3 s)
    RaceLand,            // the ball hits the start of the race, the wave runs over the floor
    RaceHatchShut,       // the blades of a sealed race slam shut
    RaceHatchOpen,       // the ball comes near: they open to about half (often: keep it quiet)
    RaceBreach           // BREACH: they are torn open
}

// The settings of ONE sound event (it shows as one line in the Inspector list)
[System.Serializable]
public class SfxEntry
{
    public string Name;              // filled automatically, just a label
    public SfxType Type;
    public AudioClip[] Clips;        // one is picked at random: 2 or 3 clips make the game feel alive
    [Range(0f, 1f)] public float Volume = 1f;
    [Range(0f, 0.3f)] public float PitchVariation = 0.05f;   // a tiny random pitch, so repeats don't sound identical
    public float MinInterval = 0.05f;   // seconds before the same sound can play again (stops machine-gun repeats)
}

// The sound player. Put it on ONE object in each level (for example an empty object called "Sfx").
//
// Any script plays a sound with one line:
//     Sfx.Play(SfxType.Jump);                              a sound that belongs to the player
//     Sfx.PlayAt(SfxType.StompImpact, transform.position); a sound in the level: quieter and panned
//                                                          when it is far from the camera
// If there is no Sfx object in the scene, these lines simply do nothing.
//
// It makes NO garbage while playing: the AudioSources are created once, and reused in turns.
//
// PAUSE: the menus pause every sound of the game (AudioListener.pause). The menu and card sounds (see IsMenuSound)
// have their own AudioSources that ignore that pause, so you hear them while the game is frozen.
public class Sfx : MonoBehaviour
{
    public static Sfx Instance { get; private set; }

    public static void Play(SfxType type)
    {
        CameraShake.OnSound(type);   // some sounds also shake the camera (the list is on CameraRig)

        if (Instance != null)
        {
            TellTheMusic(type);
            GamepadRumble.Notify(type, 1f);
            CabinetGlass.Notify(type, 1f);
            Instance.PlayInternal(type, 1f, 0f, IsMenuSound(type));
        }
    }

    // hub races: the same sound, higher or lower (1 = normal)
    public static void Play(SfxType type, float pitch)
    {
        if (Instance == null) return;

        Instance._pitch = pitch;
        Play(type);
        Instance._pitch = 1f;
    }

    // The same sound, quieter: volume 0 to 1, the gamepad and the screen answer less too
    public static void Play(SfxType type, float pitch, float volume)
    {
        CameraShake.OnSound(type);
        if (Instance == null) return;

        TellTheMusic(type);
        GamepadRumble.Notify(type, volume);
        CabinetGlass.Notify(type, volume);
        Instance._pitch = pitch;
        Instance.PlayInternal(type, volume, 0f, IsMenuSound(type));
        Instance._pitch = 1f;
    }

    public static void PlayAt(SfxType type, Vector3 position)
    {
        CameraShake.OnSound(type, position);   // some sounds also shake the camera (the list is on CameraRig)

        if (Instance != null)
            Instance.PlayAtInternal(type, position);
    }

    // ------------------------------------------------------------------
    // SETTINGS
    // ------------------------------------------------------------------
    // One entry per sound event. The list fills itself with every event when you add the script.
    public SfxEntry[] Sounds;

    [Range(0f, 1f)] public float MasterVolume = 1f;

    // How many sounds can play at the same time
    public int VoiceCount = 12;

    // Same, for the menu and card sounds. They keep playing while the game is paused.
    [Tooltip("AudioSources kept for the menu and card sounds: they are heard while the game is paused.")]
    public int MenuVoiceCount = 6;

    // A sound placed in the level (PlayAt) can't be heard further than this (in units from the camera)
    public float HearDistance = 25f;

    // How much a sound on the left or right side is moved in the stereo (0 = none, 1 = fully)
    [Range(0f, 1f)] public float MaxPan = 0.6f;

    [Tooltip("OFF (the levels, a side view): the distance and the pan use the world X and Y only, as today.\n" +
             "ON (the 3D hub only): the full 3D distance to the camera, and the pan from the camera's own right side.")]
    public bool Use3DDistance = false;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private SfxEntry[] _entries;     // the entries, sorted by SfxType so the lookup is instant
    private float[] _lastPlayTime;   // when each event played last
    private AudioSource[] _sources;
    private int _nextSource;
    private AudioSource[] _menuSources;   // these ignore AudioListener.pause
    private int _nextMenuSource;
    private Transform _listener;     // the camera (the AudioListener)
    private float _pitch = 1f;       // only for the sound being started (see Play with a pitch)

    private void Awake()
    {
        Instance = this;

        // sort the entries by event, once
        int count = System.Enum.GetValues(typeof(SfxType)).Length;
        _entries = new SfxEntry[count];
        _lastPlayTime = new float[count];

        for (int i = 0; i < count; i++)
            _lastPlayTime[i] = -999f;

        if (Sounds != null)
        {
            for (int i = 0; i < Sounds.Length; i++)
            {
                if (Sounds[i] != null)
                    _entries[(int)Sounds[i].Type] = Sounds[i];
            }
        }

        // create the AudioSources once (2D sounds: the distance is handled by PlayAt)
        _sources = MakeSources(VoiceCount, false);
        _menuSources = MakeSources(MenuVoiceCount, true);
    }

    private AudioSource[] MakeSources(int count, bool heardWhilePaused)
    {
        AudioSource[] sources = new AudioSource[Mathf.Max(count, 1)];

        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = heardWhilePaused;
            sources[i] = source;
        }

        return sources;
    }

    // The sounds of the menus and cards: they must be heard while the game is paused
    private static bool IsMenuSound(SfxType type)
    {
        switch (type)
        {
            case SfxType.MenuMove:
            case SfxType.MenuConfirm:
            case SfxType.MenuOpen:
            case SfxType.MenuClose:
            case SfxType.MenuBack:
            case SfxType.MenuDeny:
            case SfxType.ShopPurchase:
            case SfxType.SkinEquip:
            case SfxType.PowerCardOpen:
            case SfxType.AlertAlarm:
            case SfxType.AlertShatter:
            case SfxType.EndCardOpen:
            case SfxType.CoreChipLight:
            case SfxType.CoreStamp:
            case SfxType.CircuitComplete:
            case SfxType.NewBestStamp:
            case SfxType.TimeDecrypt:
                return true;
            default:
                return false;
        }
    }

    private void Start()
    {
        AudioListener listener = FindFirstObjectByType<AudioListener>();

        if (listener != null)
            _listener = listener.transform;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // A sound in the level: quieter with the distance, and moved left or right like on the screen
    private void PlayAtInternal(SfxType type, Vector3 position)
    {
        if (_listener == null)
        {
            GamepadRumble.Notify(type, 1f);
            CabinetGlass.Notify(type, 1f);
            PlayInternal(type, 1f, 0f, IsMenuSound(type));
            return;
        }

        Vector3 offset = position - _listener.position;
        float distance, dx;
        if (Use3DDistance)
        {
            distance = offset.magnitude;
            dx = Vector3.Dot(offset, _listener.right);   // how far to the camera's right
        }
        else
        {
            dx = offset.x;
            distance = Mathf.Sqrt(offset.x * offset.x + offset.y * offset.y);
        }

        // too far: nobody hears it, so don't even start it
        if (distance >= HearDistance) return;

        float closeness = 1f - distance / HearDistance;
        float pan = Mathf.Clamp(dx / (HearDistance * 0.5f), -1f, 1f) * MaxPan;

        // only the sounds near the camera (in the closer half of HearDistance) move the music,
        // the gamepad and the screen (chosen on the GamepadRumble and CabinetGlass components)
        if (closeness > 0.5f)
        {
            TellTheMusic(type);
            GamepadRumble.Notify(type, closeness);
            CabinetGlass.Notify(type, closeness);
        }

        PlayInternal(type, closeness * closeness, pan, IsMenuSound(type));
    }

    // The music engine (if the scene has one) can answer some sounds: a dash opens the music a little, a death dips it...
    // What it answers is chosen on the engine: "The music answers the game sounds" in its Inspector.
    private static void TellTheMusic(SfxType type)
    {
        Elemento.Audio.ElementoMusicEngine music = Elemento.Audio.ElementoMusicEngine.Instance;
        if (music == null) return;

        // the ceremony used to play PowerUp: the music must still answer it the same way
        music.NotifySfx(type == SfxType.CeremonyClimax ? SfxType.PowerUp : type);
    }

    // A new event with no clip yet plays the sound it used before, so nothing goes silent while you add clips
    private static SfxType FallbackOf(SfxType type)
    {
        switch (type)
        {
            case SfxType.GateCross:
            case SfxType.DiamondCollect:
            case SfxType.AtomCollect:
            case SfxType.ChargeGain:
            case SfxType.TimeOrbCollect:
                return SfxType.PowerUp;

            case SfxType.TimeOrbMalus:
                return SfxType.StarLost;

            // End Card events (picked by name: replace them with real clips when they exist)
            case SfxType.CoreChipLight: return SfxType.ChargeGain;
            case SfxType.CoreStamp: return SfxType.PowerUp;
            case SfxType.CircuitComplete: return SfxType.GateCross;
            case SfxType.NewBestStamp: return SfxType.Checkpoint;
            case SfxType.TimeDecrypt: return SfxType.TimeOrbCollect;
            case SfxType.EndCardOpen: return SfxType.RechargeReturn;
            case SfxType.MenuMove: return SfxType.LaneEnter;
            case SfxType.MenuConfirm: return SfxType.RechargeUse;

            // Boss defeat finale
            case SfxType.BossLunge: return SfxType.StompWarn;
            case SfxType.BossExplode: return SfxType.GroundPoundImpact;

            // Added after the SFX audit: a stand-in until each one gets its own clip
            case SfxType.MenuOpen: return SfxType.EndCardOpen;
            case SfxType.MenuClose: return SfxType.RechargeReturn;
            case SfxType.MenuBack: return SfxType.MenuMove;
            case SfxType.MenuDeny: return SfxType.TimeOrbMalus;
            case SfxType.ShopPurchase: return SfxType.DiamondCollect;
            case SfxType.SkinEquip: return SfxType.RechargeUse;
            case SfxType.PowerCardOpen: return SfxType.EndCardOpen;
            case SfxType.AlertAlarm: return SfxType.StompWarn;
            case SfxType.AlertShatter: return SfxType.BlockBreak;

            case SfxType.HubLockOpen: return SfxType.PowerUp;
            case SfxType.HubContactActivate: return SfxType.ChargeGain;
            case SfxType.HubContactExpire: return SfxType.CrackHit;

            case SfxType.GridReveal: return SfxType.GateCross;
            case SfxType.CeremonyCharge: return SfxType.ChargeGain;
            case SfxType.CeremonyClimax: return SfxType.PowerUp;
            case SfxType.PowerOnWave: return SfxType.GateCross;

            case SfxType.DashHoldCatch: return SfxType.RechargeUse;
            case SfxType.WaterSplashIn: return SfxType.LeaperSplash;
            case SfxType.WaterSplashOut: return SfxType.LeaperSplash;
            case SfxType.SwimStroke: return SfxType.Jump;
            case SfxType.GustEnter: return SfxType.LaneEnter;
            case SfxType.UpdraftLift: return SfxType.GlideOpen;
            case SfxType.AirCurrentWarn: return SfxType.FireJetWarn;
            case SfxType.LaserWarn: return SfxType.StompWarn;
            case SfxType.LaserOn: return SfxType.FireJetOn;
            case SfxType.PolarityWarn: return SfxType.CrumbleWarn;
            case SfxType.PolarityOn: return SfxType.GravityFlip;
            case SfxType.MemoryLeakWarn: return SfxType.LeaperWarn;
            case SfxType.MemoryLeakDischarge: return SfxType.FireJetOn;
            case SfxType.DataStreamWarn: return SfxType.CrumbleWarn;
            case SfxType.DataStreamOn: return SfxType.TimeDecrypt;

            case SfxType.HeatWaveSurge: return SfxType.LeaperLeap;
            case SfxType.HeatMeltBite: return SfxType.CrumbleFall;

            // Electric cable
            case SfxType.CableEnter: return SfxType.DashBoost;
            case SfxType.CableExit: return SfxType.RechargeUse;

            // Hub races
            case SfxType.RaceEnter: return SfxType.GateCross;
            case SfxType.MiniAtom: return SfxType.DiamondCollect;
            case SfxType.RaceTick: return SfxType.MenuMove;
            case SfxType.RaceWin: return SfxType.CircuitComplete;
            case SfxType.RaceLose: return SfxType.StarLost;
            case SfxType.RaceSuck: return SfxType.GravityFlip;
            case SfxType.RaceLand: return SfxType.GroundPoundImpact;
            case SfxType.RaceHatchShut: return SfxType.StompImpact;
            case SfxType.RaceHatchOpen: return SfxType.MenuBack;
            case SfxType.RaceBreach: return SfxType.BlockBreak;
            default:
                return type;
        }
    }

    // A slot whose clip was deleted ("Missing") counts as empty, so the stand-in sound still plays
    private static bool HasClip(SfxEntry entry)
    {
        if (entry == null || entry.Clips == null) return false;

        for (int i = 0; i < entry.Clips.Length; i++)
        {
            if (entry.Clips[i] != null) return true;
        }

        return false;
    }

    // menuSound is decided by the sound that was ASKED for, so a stand-in is heard in the menus too
    private void PlayInternal(SfxType type, float volumeScale, float pan, bool menuSound)
    {
        int index = (int)type;
        if (index < 0 || index >= _entries.Length) return;

        SfxEntry entry = _entries[index];

        if (!HasClip(entry))
        {
            // no clip yet for this event: use the sound of the older event it replaces (one step only)
            SfxType fallback = FallbackOf(type);
            if (fallback != type)
                PlayInternal(fallback, volumeScale, pan, menuSound);

            return;
        }

        // the same sound can't repeat too fast
        float now = Time.unscaledTime;
        if (now - _lastPlayTime[index] < entry.MinInterval) return;
        _lastPlayTime[index] = now;

        AudioClip clip = entry.Clips[Random.Range(0, entry.Clips.Length)];
        if (clip == null) return;

        // use the AudioSources in turns, so sounds can overlap
        AudioSource source;
        if (menuSound)
        {
            source = _menuSources[_nextMenuSource];
            _nextMenuSource = (_nextMenuSource + 1) % _menuSources.Length;
        }
        else
        {
            source = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Length;
        }

        source.clip = clip;
        source.volume = entry.Volume * MasterVolume * volumeScale
                        * GameSettings.SfxVolume / GameSettings.MaxVolume;
        source.pitch = _pitch * (1f + Random.Range(-entry.PitchVariation, entry.PitchVariation));
        source.panStereo = pan;
        source.Play();
    }

#if UNITY_EDITOR
    // In the Editor only: fills the Inspector list with one line per event, and adds new events later
    private void Reset()
    {
        FillMissingEntries();
    }

    private void OnValidate()
    {
        FillMissingEntries();
    }

    private void FillMissingEntries()
    {
        List<SfxEntry> list = new List<SfxEntry>();

        if (Sounds != null)
            list.AddRange(Sounds);

        bool changed = false;

        foreach (SfxType type in System.Enum.GetValues(typeof(SfxType)))
        {
            bool found = false;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Type == type)
                {
                    found = true;

                    if (list[i].Name != type.ToString())
                    {
                        list[i].Name = type.ToString();
                        changed = true;
                    }
                }
            }

            if (!found)
            {
                SfxEntry entry = new SfxEntry();
                entry.Type = type;
                entry.Name = type.ToString();
                list.Add(entry);
                changed = true;
            }
        }

        if (changed)
            Sounds = list.ToArray();
    }
#endif
}