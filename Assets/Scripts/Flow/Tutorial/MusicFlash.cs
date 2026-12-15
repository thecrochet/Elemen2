using Elemento.Audio;
using UnityEngine;

// MusicFlash: the last remnant of life in a dead machine. Rare, short, intense electric flickers, on the beat of the music.
//   a NOTE (slow, lonely)  = one prop on the screen flickers like a failing neon tube: 2 or 3 fast pulses, then a faint after-glow
//   a TICK (dry, metallic) = a tiny crackle on a close prop, and the loose cables on the screen throw sparks
//   SHINE (some bars)      = one big far silhouette buzzes on for a moment
// The music engine calls at the moment the sound is HEARD, not when it is computed (OnLayerHeard).
// Only props inside the camera view are picked, never the same one twice in a row. The whole prop lights up, nothing around it.
//
// SAFETY (flashing lights): at most 3 bright pulses in any second and a quarter of the screen. A hit over the limit is only a dim glimmer.
// Menu option "Flashes" OFF = no pulses and no sparks at all, one soft fade instead.
//
// ElectricArcs (optional) asks this script for its props, its pulses and its part of the screen, so both stay under the SAME limits.
// DustPlumes (optional, far props) shares the part of the screen too. It never pulses, so it uses no pulse.
//
// MORE / LESS: Strength and Shine Chance here, Flicker Color in TutorialLightDirector.
[DefaultExecutionOrder(-10)]   // its LateUpdate runs before the one of TutorialLightDirector, which sends the light to the shader
[DisallowMultipleComponent]
public class MusicFlash : MonoBehaviour
{
    public ElementoMusicEngine Engine;
    public TutorialLightDirector Lights;
    [Tooltip("Optional: a spark effect (Looping OFF) that is moved to the prop of a tick, when no loose cable is on the screen.")]
    public ParticleSystem Sparks;
    [Tooltip("Optional: some ticks become an electric arc between two props instead of a crackle.")]
    public ElectricArcs Arcs;
    [Tooltip("Optional: the plumes of specks on the far props. They count in the part of the screen.")]
    public DustPlumes Plumes;
    [Tooltip("Optional: the wandering wisps that softly light the props they pass. They count in the part of the screen.")]
    public AmbientMotes Motes;

    [Header("Note = a failing neon tube")]
    [Tooltip("Number of the layer in the track (0 = the first one).")]
    public int NoteLayer = 3;
    [Tooltip("Brightness. 1 = the Flicker Color of TutorialLightDirector.")]
    [Range(0f, 3f)] public float NoteStrength = 1f;
    [Tooltip("Number of fast pulses: between X and Y.")]
    public Vector2Int NotePulses = new Vector2Int(2, 3);
    [Tooltip("Seconds of light in one pulse.")]
    [Min(0.01f)] public float PulseTime = 0.045f;
    [Tooltip("Seconds of dark between two pulses.")]
    [Min(0.01f)] public float PulseGap = 0.035f;
    [Tooltip("Seconds in total, with the after-glow.")]
    [Min(0.05f)] public float NoteTime = 0.35f;
    [Tooltip("Brightness of the after-glow, compared to a pulse.")]
    [Range(0f, 1f)] public float AfterGlow = 0.2f;
    [Tooltip("Seconds of wait after the start of the note. The notes swell slowly: if the light feels early, try 0.08.")]
    [Range(0f, 0.3f)] public float NoteDelay = 0f;
    [Tooltip("Distance from the ball (depth counts too). Nothing there = any other prop on the screen.")]
    public Vector2 NoteDistance = new Vector2(12f, 40f);

    [Header("Tick = a tiny crackle")]
    public int TickLayer = 2;
    [Range(0f, 3f)] public float TickStrength = 0.7f;
    [Min(0.02f)] public float TickTime = 0.06f;
    public Vector2 TickDistance = new Vector2(3f, 20f);
    [Tooltip("Number of sparks: between X and Y.")]
    public Vector2Int SparkCount = new Vector2Int(5, 9);
    [Tooltip("Chance of a few sparks on the prop itself, when no loose cable is on the screen.")]
    [Range(0f, 1f)] public float SparkChance = 0.35f;

    [Header("Shine = a big far silhouette, on the first beat of some bars")]
    [Range(0f, 1f)] public float ShineChance = 0.35f;
    [Range(0f, 3f)] public float ShineStrength = 0.7f;
    [Tooltip("Seconds: between X and Y.")]
    public Vector2 ShineTime = new Vector2(0.3f, 0.6f);
    [Tooltip("How much the light trembles. Keep it under 0.1: more counts as a flashing light.")]
    [Range(0f, 0.1f)] public float ShineBuzz = 0.1f;
    [Tooltip("Only props at least this tall...")]
    [Min(0f)] public float ShineMinHeight = 10f;
    [Tooltip("...and this far behind the ball.")]
    [Min(0f)] public float ShineMinDepth = 20f;

    [Header("Which props")]
    [Tooltip("Size of the light compared to the prop. 1 = exactly the prop.")]
    [Range(0.5f, 2f)] public float PropRadius = 1.05f;
    [Tooltip("A prop is 'on the screen' when at least this part of it is visible.")]
    [Range(0.1f, 1f)] public float MinVisible = 0.6f;
    [Tooltip("Bigger things (the floor grids) are never picked.")]
    [Min(1f)] public float MaxPropSize = 40f;
    [Tooltip("No prop on the screen: a round light of this radius on the floor instead.")]
    [Min(0.1f)] public float FloorRadius = 5f;

    [Header("Safety")]
    [Range(1, 3)] public int MaxPulsesPerSecond = 3;
    [Tooltip("Part of the screen that can be lit at the same time.")]
    [Range(0.02f, 0.25f)] public float MaxScreenShare = 0.25f;
    [Tooltip("Brightness of a hit that came too soon after the others (no pulse, under the Bloom).")]
    [Range(0f, 0.2f)] public float DimGlimmer = 0.1f;
    [Tooltip("Option Flashes OFF: brightness of the soft fade.")]
    [Range(0f, 1f)] public float SoftStrength = 0.3f;
    [Tooltip("Option Flashes OFF: seconds of the soft fade.")]
    [Min(0.3f)] public float SoftTime = 1.4f;

    [Header("Live readout")]
    [Tooltip("Last light compared to its sound, in milliseconds. Above 0 = the light was late.")]
    [SerializeField] private float _lastOffsetMs;
    public float LastOffsetMs => _lastOffsetMs;

    // One object of the scene, whole: all its pieces together
    public struct Prop
    {
        public Vector3 Middle;
        public Vector3 HalfSize;
    }

    private enum Shape { Neon, Crackle, Buzz, Glimmer, Soft }

    // One light that is running. There is one for the notes, one for the ticks, one for the shines.
    private struct Flicker
    {
        public int Slot;          // its flash point in TutorialLightDirector
        public bool On;
        public Shape Shape;
        public float Start;       // Time.unscaledTime: the music does not slow down with the game
        public float Length;
        public float Strength;
        public int Pulses;
        public float Share;       // part of the screen it covers
        public Vector3 Position;
        public Vector3 HalfSize;  // zero = a round light on the floor
    }

    private const int Note = 0, Tick = 1, Shine = 2;

    // For ElectricArcs
    public Prop[] Props => _props;                       // null until Start
    public bool MachineAwake => _ready && _ticksStarted; // false until the first tick is heard

    private static readonly int LightGroupId = Shader.PropertyToID("_LightGroup");

    private Transform _ball;
    private Camera _camera;
    private Prop[] _props;                // found once at the start
    private ParticleSystem[] _cables;     // the sparks of the loose cables
    private int _last = -1;               // the prop lit last
    private bool _ticksStarted;           // no shine before the first tick: the start of the level stays dead
    private bool _ready;

    private readonly Flicker[] _flickers = new Flicker[3];
    private readonly float[] _pulses = { -10f, -10f, -10f };   // when the last 3 bright pulses were

    private void Start()
    {
        _camera = CameraView.GameCamera();

        if (Engine == null || Lights == null || Lights.Player == null || _camera == null)
        {
            Debug.LogWarning("MusicFlash: Engine, Lights or the game camera is missing, the machine will not react to the music.", this);
            enabled = false;
            return;
        }

        _ball = Lights.Player.transform;
        for (int i = 0; i < _flickers.Length; i++) _flickers[i].Slot = Lights.ReserveFlash();

        _props = FindProps(MaxPropSize);
        FindCables();
        _ready = true;
    }

    private void OnEnable()
    {
        if (Engine == null) return;
        Engine.OnLayerHeard += OnLayerHeard;
        Engine.OnBarHeard += OnBarHeard;
    }

    private void OnDisable()
    {
        if (Engine != null)
        {
            Engine.OnLayerHeard -= OnLayerHeard;
            Engine.OnBarHeard -= OnBarHeard;
        }

        // never leave a light on
        for (int i = 0; _ready && i < _flickers.Length; i++)
        {
            _flickers[i].On = false;
            Lights.SetFlash(_flickers[i].Slot, Vector3.zero, 0f, Vector3.zero, 0f);
        }
    }

    // ------------------------------------------------------------------
    // WHAT CAN LIGHT UP (once, at the start)
    // ------------------------------------------------------------------
    // Every visible piece whose material has "Light Group" = 1, grouped by prop (the object with the PropPaletteTarget)
    // Nothing bigger than maxSize. DustPlumes uses it too, for the far props.
    public static Prop[] FindProps(float maxSize)
    {
        MeshRenderer[] all = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        var boxes = new System.Collections.Generic.Dictionary<Transform, Bounds>();

        foreach (MeshRenderer part in all)
        {
            Material look = part.sharedMaterial;
            if (!part.enabled || look == null || !look.HasProperty(LightGroupId) || look.GetFloat(LightGroupId) < 0.5f) continue;

            PropPaletteTarget whole = part.GetComponentInParent<PropPaletteTarget>();
            Transform key = whole != null ? whole.transform : part.transform;

            if (boxes.TryGetValue(key, out Bounds box)) box.Encapsulate(part.bounds);
            else box = part.bounds;
            boxes[key] = box;
        }

        var found = new System.Collections.Generic.List<Prop>();
        foreach (Bounds box in boxes.Values)
        {
            if (Mathf.Max(box.size.x, box.size.y) <= maxSize)
                found.Add(new Prop { Middle = box.center, HalfSize = box.extents });
        }
        return found.ToArray();
    }

    // The loose cables have their own random timer: switched off here, so they only spark with the music
    private void FindCables()
    {
        PropSparkBurst[] timers = FindObjectsByType<PropSparkBurst>(FindObjectsSortMode.None);
        var found = new System.Collections.Generic.List<ParticleSystem>();

        foreach (PropSparkBurst timer in timers)
        {
            timer.enabled = false;
            ParticleSystem sparks = timer.GetComponent<ParticleSystem>();
            if (sparks != Sparks) found.Add(sparks);
        }
        _cables = found.ToArray();
    }

    // ------------------------------------------------------------------
    // THE MUSIC
    // ------------------------------------------------------------------
    private void OnLayerHeard(int layer, double heardAt)
    {
        if (!_ready || Time.timeScale < 0.01f) return;   // nothing behind the pause menu

        if (layer == NoteLayer)
        {
            Play(Note, heardAt);
        }
        else if (layer == TickLayer)
        {
            _ticksStarted = true;
            if (Arcs != null && Arcs.TryTick()) SetOffset(heardAt);   // an arc INSTEAD of the crackle: one pulse, not two
            else Play(Tick, heardAt);
        }
    }

    private void OnBarHeard(double heardAt)
    {
        if (!_ready || !_ticksStarted || Time.timeScale < 0.01f) return;
        if (Random.value < ShineChance) Play(Shine, heardAt);
    }

    private void Play(int kind, double heardAt)
    {
        bool soft = !GameSettings.Flashes;
        ref Flicker flicker = ref _flickers[kind];

        if (soft && flicker.On) return;             // a soft fade always finishes: starting again would be a jump of light
        int allowed = soft ? 0 : PulsesLeft();
        if (kind == Shine && !soft && allowed == 0) return;

        flicker.On = false;                         // its old place is free again
        if (!PickPlace(kind, ref flicker)) return;

        flicker.Start = Time.unscaledTime;
        flicker.Pulses = 1;

        if (kind == Note)
        {
            flicker.Shape = Shape.Neon;
            flicker.Length = NoteTime;
            flicker.Strength = NoteStrength;
            flicker.Pulses = Mathf.Min(Random.Range(NotePulses.x, NotePulses.y + 1), allowed);
            flicker.Start += NoteDelay;
        }
        else if (kind == Tick)
        {
            flicker.Shape = Shape.Crackle;
            flicker.Length = TickTime;
            flicker.Strength = TickStrength;
        }
        else
        {
            flicker.Shape = Shape.Buzz;
            flicker.Length = Random.Range(ShineTime.x, ShineTime.y);
            flicker.Strength = ShineStrength;
        }

        if (soft)
        {
            flicker.Shape = Shape.Soft;
            flicker.Length = SoftTime;
            flicker.Strength *= SoftStrength;
        }
        else if (allowed == 0)
        {
            flicker.Shape = Shape.Glimmer;
            flicker.Length = NoteTime;
            flicker.Strength = DimGlimmer;
        }
        else
        {
            for (int i = 0; i < flicker.Pulses; i++) RememberPulse(flicker.Start + i * (PulseTime + PulseGap));
        }

        if (kind == Tick && !soft) ThrowSparks(flicker.Position);

        flicker.On = true;
        SetOffset(heardAt);
    }

    private void SetOffset(double heardAt)
    {
        _lastOffsetMs = (float)((Engine.AudioClock + Time.unscaledDeltaTime - heardAt) * 1000.0);   // this picture is seen one frame later
    }

    public int PulsesLeft()
    {
        int recent = 0;
        for (int i = 0; i < _pulses.Length; i++)
        {
            if (_pulses[i] > Time.unscaledTime - 1f) recent++;
        }
        return Mathf.Max(0, MaxPulsesPerSecond - recent);
    }

    // The oldest one is forgotten. (Not simply "the next place": the pulses of a note are written before they happen.)
    public void RememberPulse(float time)
    {
        int oldest = 0;
        for (int i = 1; i < _pulses.Length; i++)
        {
            if (_pulses[i] < _pulses[oldest]) oldest = i;
        }
        _pulses[oldest] = time;
    }

    public void ThrowSparks(Vector3 prop)
    {
        int count = Random.Range(SparkCount.x, SparkCount.y + 1);
        bool cable = false;

        for (int i = 0; i < _cables.Length; i++)
        {
            Vector3 seen = _camera.WorldToViewportPoint(_cables[i].transform.position);
            if (seen.z < 0f || seen.x < 0f || seen.x > 1f || seen.y < 0f || seen.y > 1f) continue;

            _cables[i].Emit(count);
            cable = true;
        }

        if (!cable && Sparks != null && Random.value < SparkChance)
        {
            Sparks.transform.position = prop;
            Sparks.Emit(count);
        }
    }

    // ------------------------------------------------------------------
    // WHERE
    // ------------------------------------------------------------------
    // The part of the screen that may still light up now
    public float FreeScreen()
    {
        float free = MaxScreenShare;
        for (int i = 0; i < _flickers.Length; i++)
        {
            if (_flickers[i].On) free -= _flickers[i].Share;
        }
        if (Arcs != null) free -= Arcs.ScreenShare;
        if (Plumes != null) free -= Plumes.ScreenShare;
        if (Motes != null) free -= Motes.ScreenShare;
        return free;
    }

    private bool PickPlace(int kind, ref Flicker flicker)
    {
        float free = FreeScreen();

        Vector2 range = kind == Note ? NoteDistance : TickDistance;
        int index = PickProp(kind, range.x, range.y, free, out float share);
        if (index < 0 && kind != Shine) index = PickProp(kind, 0f, float.MaxValue, free, out share, kind == Tick);

        flicker.Share = share;
        if (index >= 0)
        {
            _last = index;
            flicker.Position = _props[index].Middle;
            flicker.HalfSize = _props[index].HalfSize * PropRadius;
            return true;
        }

        if (kind == Shine) return false;

        // no prop on the screen: a point of the floor, more often ahead than behind
        float step = Random.Range(4f, 12f) * (Random.value < 0.75f ? 1f : -1f);
        Vector3 above = _ball.position + new Vector3(step, 2f + Mathf.Max(0f, step), 0f);
        if (!Physics.Raycast(above, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore)) return false;

        flicker.Position = hit.point + Vector3.back;
        flicker.HalfSize = Vector3.zero;
        return true;
    }

    // A random prop that fits (all of them have the same chance), or the nearest one. One pass, no list. -1 = none.
    private int PickProp(int kind, float near, float far, float freeScreen, out float share, bool nearest = false)
    {
        Vector3 ball = _ball.position;
        int chosen = -1;
        int count = 0;
        share = 0f;

        for (int i = 0; i < _props.Length; i++)
        {
            if (i == _last) continue;

            if (kind == Shine)
            {
                if (_props[i].HalfSize.y * 2f < ShineMinHeight || _props[i].Middle.z - ball.z < ShineMinDepth) continue;
            }
            else
            {
                float distance = Vector3.Distance(_props[i].Middle, ball);
                if (distance < near || distance > far) continue;
            }

            float size = ScreenShare(_props[i], MinVisible);
            if (size <= 0f || size > freeScreen) continue;

            count++;
            if (nearest) far = Vector3.Distance(_props[i].Middle, ball);   // the next one must be even closer
            else if (Random.Range(0, count) != 0) continue;

            chosen = i;
            share = size;
        }

        return chosen;
    }

    // The part of the screen this prop covers (0 to 1). 0 = not visible enough.
    public float ScreenShare(in Prop prop, float minVisible)
    {
        Vector3 half = prop.HalfSize;
        half.z = 0f;
        Vector3 a = _camera.WorldToViewportPoint(prop.Middle - half);
        Vector3 b = _camera.WorldToViewportPoint(prop.Middle + half);
        if (a.z <= 0f || b.z <= 0f) return 0f;

        float whole = (b.x - a.x) * (b.y - a.y);
        float width = Mathf.Min(b.x, 1f) - Mathf.Max(a.x, 0f);
        float height = Mathf.Min(b.y, 1f) - Mathf.Max(a.y, 0f);
        if (width <= 0f || height <= 0f || width * height < whole * minVisible) return 0f;

        return width * height;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void LateUpdate()
    {
        for (int i = 0; i < _flickers.Length; i++)
        {
            ref Flicker flicker = ref _flickers[i];
            if (!flicker.On) continue;

            float age = Time.unscaledTime - flicker.Start;
            if (age >= flicker.Length) flicker.On = false;

            float power = flicker.On ? flicker.Strength * Level(flicker, age) : 0f;
            Lights.SetFlash(flicker.Slot, flicker.Position, FloorRadius, flicker.HalfSize, power);
        }
    }

    // The light of a flicker at this age, 0 to 1
    private float Level(in Flicker flicker, float age)
    {
        if (age < 0f) return 0f;          // waiting (Note Delay)

        float k = age / flicker.Length;   // 0 = start, 1 = end

        switch (flicker.Shape)
        {
            case Shape.Neon:
                float step = PulseTime + PulseGap;
                float pulsesEnd = flicker.Pulses * step - PulseGap;
                if (age < pulsesEnd) return age % step < PulseTime ? 1f : 0.05f;

                float rest = Mathf.InverseLerp(flicker.Length, pulsesEnd, age);   // 1 to 0
                return AfterGlow * rest * rest;

            case Shape.Crackle:
                return 1f - 0.7f * k;

            case Shape.Buzz:
                float tremble = 1f - ShineBuzz * Mathf.PingPong(age * 60f, 1f);
                return tremble * Mathf.Clamp01((1f - k) * 5f);   // the last fifth fades out

            case Shape.Glimmer:
                return Mathf.Sin(k * Mathf.PI);

            default:   // Soft
                float wave = Mathf.Sin(k * Mathf.PI);
                return wave * wave;
        }
    }
}
