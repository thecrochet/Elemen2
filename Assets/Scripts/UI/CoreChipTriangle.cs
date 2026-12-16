using UnityEngine;

// The Core icon: 3 PC chips in a triangle, joined by circuit traces, inside a ring with tick marks.
// Players call them "Cores". Used small in the HUD and big on the Level End Card.
//
//   Chips:  0 = bottom-left (Core 1), 1 = bottom-right (Core 2), 2 = top (Core 3)
//   Traces: 0 = bottom (chips 0-1), 1 = right (chips 1-2), 2 = left (chips 2-0)
//   Ring:   one arc per Core, next to its chip. The arc of the next Core to lose drains with the clock.
//
// A chip is lit or dead. A trace is lit only when BOTH chips it joins are lit:
// 3 Cores = a closed circuit, 2 = one trace, 1 or 0 = no trace.
// The ring takes the color of the Core count (blue, yellow, orange, red). The chips stay cyan when lit
// (tick "Chips Use Ring Color" to color them like the ring).
//
// This script only SHOWS things. Something else tells it what to show:
// LevelHUD during play, the Level End Card at the finish, TimeBonusHud for Time Orbs.
// Built for you by Elemento > UI > Build Core Chip.
//
// Animations only run when something changes, and they make no garbage.
public class CoreChipTriangle : MonoBehaviour
{
    [Header("Parts (filled by the builder)")]
    public CanvasGroup Group;

    [Tooltip("Everything inside: it is scaled for the pulses.")]
    public RectTransform Body;

    [Tooltip("The chip roots (0 = bottom-left, 1 = bottom-right, 2 = top). Scaled for the stamp punch.")]
    public RectTransform[] Chips = new RectTransform[3];
    public CoreChipGraphic[] ChipGlows = new CoreChipGraphic[3];
    public CoreChipGraphic[] ChipDead = new CoreChipGraphic[3];
    public CoreChipGraphic[] ChipLit = new CoreChipGraphic[3];

    [Tooltip("The dim traces always shown under the lit ones (0 = bottom, 1 = right, 2 = left).")]
    public CoreChipGraphic[] TraceBase = new CoreChipGraphic[3];
    public CoreChipGraphic[] TraceLit = new CoreChipGraphic[3];

    [Tooltip("One ring arc per Core, same order as the chips.")]
    public CoreChipGraphic[] ArcTracks = new CoreChipGraphic[3];
    public CoreChipGraphic[] Arcs = new CoreChipGraphic[3];
    public CoreChipGraphic Ticks;

    [Tooltip("Small glows reused for the sparks (one per trace).")]
    public CoreChipGraphic[] Sparks = new CoreChipGraphic[3];

    [Header("Layout (pixels, for the icon at scale 1)")]
    [Tooltip("Size of one chip body (pins not included).")]
    public float ChipSize = 20f;

    [Tooltip("Distance from the middle of the icon to the middle of each chip.")]
    public float ChipDistance = 30f;

    public float RingRadius = 56f;
    public float RingWidth = 4f;

    [Tooltip("Degrees of empty space between two ring arcs.")]
    [Range(0f, 40f)] public float ArcGap = 14f;

    [Tooltip("Off = no ring and no ticks (only the chips and traces).")]
    public bool ShowRing = true;

    [Header("Colors")]
    public Color ThreeCoresColor = new Color32(0x2E, 0xE6, 0xFF, 0xFF);
    public Color TwoCoresColor = new Color32(0xFF, 0xD8, 0x4A, 0xFF);
    public Color OneCoreColor = new Color32(0xFF, 0x7A, 0x3A, 0xFF);
    public Color ZeroCoresColor = new Color32(0xFF, 0x2E, 0x3F, 0xFF);

    [Tooltip("Color of a lit chip and a lit trace.")]
    public Color ChipLitColor = new Color(0.35f, 0.95f, 1f, 1f);

    [Tooltip("On = lit chips take the ring color instead of cyan.")]
    public bool ChipsUseRingColor = false;

    [Tooltip("Color of a dead chip outline and pins (its body is drawn darker).")]
    public Color ChipDeadColor = new Color(0.25f, 0.35f, 0.45f, 0.8f);

    [Tooltip("Color of the dim traces under the lit ones.")]
    public Color TraceDeadColor = new Color(0.2f, 0.3f, 0.4f, 0.45f);

    [Tooltip("The empty part of the ring is this much of the ring color.")]
    [Range(0f, 1f)] public float TrackStrength = 0.25f;

    [Tooltip("How strong the glow behind a lit chip is.")]
    [Range(0f, 1f)] public float GlowStrength = 0.3f;

    [Tooltip("Color of the sparks (Flashes OFF: the sparks use the chip color, softer).")]
    public Color SparkColor = Color.white;

    [Range(0f, 1f)] public float Opacity = 0.9f;

    [Header("Feel (seconds)")]
    [Tooltip("How long a chip takes to light up or die.")]
    [Min(0.01f)] public float LightTime = 0.15f;

    [Tooltip("How long a trace flickers before it goes dark (Flashes OFF: a soft fade).")]
    [Min(0.01f)] public float DisconnectTime = 0.35f;

    [Tooltip("How long the spark takes to run along a trace when it connects.")]
    [Min(0.01f)] public float ConnectTime = 0.25f;

    [Tooltip("How long the circuit pulse takes to run once around the 3 traces.")]
    [Min(0.01f)] public float CircuitTime = 0.6f;

    [Tooltip("How long the ring takes to change color.")]
    [Min(0.01f)] public float ColorBlendTime = 0.25f;

    [Tooltip("How much the icon grows when a Core is lost.")]
    [Range(0f, 0.5f)] public float LostPulseSize = 0.15f;
    [Min(0.01f)] public float PulseTime = 0.25f;

    [Tooltip("Size of a spark (pixels).")]
    public float SparkSize = 12f;

    [Header("Time bonus (Time Orbs)")]
    [Tooltip("How much the icon grows when a Time Orb lands (0 = no swell).")]
    [Range(0f, 0.5f)] public float BonusPulseSize = 0.12f;

    [Tooltip("Seconds the glow takes to settle back to normal.")]
    [Min(0.01f)] public float BonusFlashTime = 0.4f;

    [Tooltip("How much the ring takes the orb's color too (0 = only the chips glow).")]
    [Range(0f, 1f)] public float BonusArcGlow = 0.6f;

    // ------------------------------------------------------------------
    // STATE (arrays created once: no garbage)
    // ------------------------------------------------------------------
    private const int Count = 3;

    private readonly float[] _chipShown = new float[Count];    // 0 = dead, 1 = lit
    private readonly float[] _chipTarget = new float[Count];
    private readonly float[] _chipPunch = new float[Count];    // extra scale, back to 0
    private readonly float[] _chipPunchFrom = new float[Count];

    private readonly bool[] _traceOn = new bool[Count];
    private readonly float[] _traceAlpha = new float[Count];
    private readonly float[] _traceT = new float[Count];       // -1 = idle, else 0..1 of the running animation
    private readonly bool[] _traceConnecting = new bool[Count];

    private readonly float[] _sparkT = new float[Count];       // -1 = hidden
    private readonly bool[] _sparkTravels = new bool[Count];   // true = runs along the trace, false = pops in place

    private int _cores = -1;
    private float _circuitT = -1f;
    private Color _ringColor;
    private Color _ringFrom;
    private Color _ringTo;
    private float _ringBlend = 1f;

    private float _pulse;
    private float _flash;
    private Color _flashColor = Color.white;
    private bool _softFlashes;     // Flashes OFF in the options (read when an animation starts)
    private bool _animating;
    private bool _ready;

    public int Cores => _cores;

    // ------------------------------------------------------------------
    // API
    // ------------------------------------------------------------------
    // Shows "count" Cores (0 to 3). animate = false: snaps at once. true: chips fade, traces spark,
    // the ring blends to its new color, and losing a Core gives a small pulse.
    public void SetCores(int count, bool animate)
    {
        Init();
        count = Mathf.Clamp(count, 0, Count);
        if (count == _cores && animate) return;

        bool lost = _cores >= 0 && count < _cores;
        _cores = count;
        _softFlashes = !GameSettings.Flashes;

        for (int i = 0; i < Count; i++)
        {
            _chipTarget[i] = i < count ? 1f : 0f;
            if (!animate) _chipShown[i] = _chipTarget[i];
        }

        for (int b = 0; b < Count; b++)
        {
            bool on = b < count && (b + 1) % Count < count;

            if (!animate)
            {
                _traceOn[b] = on;
                _traceAlpha[b] = on ? 1f : 0f;
                _traceT[b] = -1f;
                _sparkT[b] = -1f;
                if (TraceLit[b] != null) TraceLit[b].Fill = 1f;
            }
            else if (on && !_traceOn[b]) Connect(b);
            else if (!on && _traceOn[b]) Disconnect(b);
        }

        Color target = RingColorFor(count);

        if (animate)
        {
            _ringFrom = _ringColor;
            _ringTo = target;
            _ringBlend = 0f;
            if (lost) _pulse = 1f;
        }
        else
        {
            _ringColor = _ringFrom = _ringTo = target;
            _ringBlend = 1f;
        }

        Wake();
    }

    // The ring arc of one Core: 1 = full, 0 = empty. index 0 = Core 1 ... 2 = Core 3.
    // Called every frame by the HUD: an unchanged value costs nothing.
    public void SetChipFill(int index, float fill)
    {
        if (index < 0 || index >= Count || Arcs[index] == null) return;
        Arcs[index].Fill = fill;
    }

    // A trace goes dark: it flickers with a spark, then fades (Flashes OFF: one soft fade).
    public void Disconnect(int bundle)
    {
        if (bundle < 0 || bundle >= Count) return;
        Init();
        _softFlashes = !GameSettings.Flashes;

        _traceOn[bundle] = false;
        _traceConnecting[bundle] = false;
        _traceT[bundle] = 0f;
        _sparkT[bundle] = 0f;
        _sparkTravels[bundle] = false;
        if (TraceLit[bundle] != null) TraceLit[bundle].Fill = 1f;
        Wake();
    }

    // A trace lights up: a spark runs from one chip to the other and the trace grows behind it.
    public void Connect(int bundle)
    {
        if (bundle < 0 || bundle >= Count) return;
        Init();
        _softFlashes = !GameSettings.Flashes;

        _traceOn[bundle] = true;
        _traceConnecting[bundle] = true;
        _traceT[bundle] = 0f;
        _traceAlpha[bundle] = 1f;
        _sparkT[bundle] = 0f;
        _sparkTravels[bundle] = true;
        if (TraceLit[bundle] != null) TraceLit[bundle].Fill = 0f;
        Wake();
    }

    // All 3 Cores: a pulse runs once around the closed loop and the ring glows.
    // Flashes OFF: no running spark, the ring and traces brighten softly once.
    public void CircuitComplete()
    {
        Init();
        _softFlashes = !GameSettings.Flashes;
        _circuitT = 0f;
        Wake();
    }

    // A Time Orb landed: the icon swells a little and glows in the orb's color, then settles.
    public void BonusPulse(Color color)
    {
        Init();
        _flashColor = color;
        _flashColor.a = 1f;
        _flash = 1f;
        Wake();
    }

    // Shows or hides the whole icon (alpha only, the animations keep their state).
    public void SetVisible(bool visible)
    {
        if (Group != null) Group.alpha = visible ? Opacity : 0f;
    }

    // A chip "lands": it starts at startScale (for example 1.6) and settles back to 1. Used by the End Card stamp.
    public void PunchChip(int index, float startScale)
    {
        if (index < 0 || index >= Count) return;
        Init();
        _chipPunchFrom[index] = startScale - 1f;
        _chipPunch[index] = 1f;
        Wake();
    }

    // One chip only, without touching the traces or the ring (the End Card lights the chips one by one).
    // level: 0 = dead, 1 = lit, in between = dimly lit. animate = false: snaps; true: fades over LightTime.
    public void SetChipLevel(int index, float level, bool animate)
    {
        if (index < 0 || index >= Count) return;
        Init();
        _chipTarget[index] = Mathf.Clamp01(level);
        if (!animate) _chipShown[index] = _chipTarget[index];
        Wake();
    }

    // The ring color of a Core count (blue 3, yellow 2, orange 1, red 0), without touching chips or traces.
    // The End Card uses it while its ring drains past each Core limit.
    public void SetRingColor(int cores, bool animate)
    {
        Init();
        Color target = RingColorFor(Mathf.Clamp(cores, 0, Count));

        if (animate)
        {
            _ringFrom = _ringColor;
            _ringTo = target;
            _ringBlend = 0f;
        }
        else
        {
            _ringColor = _ringFrom = _ringTo = target;
            _ringBlend = 1f;
        }

        Wake();
    }

    // Writes all the colors now (the builder uses it so the Editor shows the real look).
    public void RefreshColors()
    {
        Init();
        ApplyColors();
    }

    // ------------------------------------------------------------------
    // UNITY
    // ------------------------------------------------------------------
    private void Awake()
    {
        Init();
    }

    private void Init()
    {
        if (_ready) return;
        _ready = true;

        for (int i = 0; i < Count; i++)
        {
            _traceT[i] = -1f;
            _sparkT[i] = -1f;
        }

        if (Body == null || Ticks == null)
            Debug.LogWarning("CoreChipTriangle: parts are missing. Run Elemento > UI > Build Core Chip again.", this);

        ApplyLayout();
        if (_cores < 0) SetCores(Count, false);
    }

    private void Wake()
    {
        _animating = true;
    }

    private void Update()
    {
        if (!_animating) return;

        float dt = Time.unscaledDeltaTime;
        bool busy = false;

        // chips fade between dead and lit, and settle after a punch
        for (int i = 0; i < Count; i++)
        {
            if (_chipShown[i] != _chipTarget[i])
            {
                _chipShown[i] = Mathf.MoveTowards(_chipShown[i], _chipTarget[i], dt / LightTime);
                busy = true;
            }

            if (_chipPunch[i] > 0f)
            {
                _chipPunch[i] = Mathf.MoveTowards(_chipPunch[i], 0f, dt / PulseTime);
                float p = _chipPunch[i];
                if (Chips[i] != null) Chips[i].localScale = Vector3.one * (1f + _chipPunchFrom[i] * p * p);
                busy = true;
            }
        }

        // traces: connect grows the line behind the spark, disconnect flickers then fades
        for (int b = 0; b < Count; b++)
        {
            if (_traceT[b] >= 0f)
            {
                float length = _traceConnecting[b] ? ConnectTime : DisconnectTime;
                _traceT[b] += dt / length;
                float t = Mathf.Min(_traceT[b], 1f);

                if (_traceConnecting[b])
                {
                    if (TraceLit[b] != null) TraceLit[b].Fill = t;
                    _traceAlpha[b] = 1f;
                }
                else if (_softFlashes)
                {
                    _traceAlpha[b] = 1f - t;
                }
                else
                {
                    // on / off flicker that dies out (a fixed pattern, no random numbers)
                    float on = Mathf.Sin(t * 47f) > 0f ? 1f : 0.15f;
                    _traceAlpha[b] = (1f - t) * on;
                }

                if (_traceT[b] >= 1f)
                {
                    _traceT[b] = -1f;
                    _traceAlpha[b] = _traceOn[b] ? 1f : 0f;
                }

                busy = true;
            }

            if (_sparkT[b] >= 0f)
            {
                float length = _sparkTravels[b] ? ConnectTime : DisconnectTime;
                _sparkT[b] += dt / length;
                if (_sparkT[b] >= 1f) _sparkT[b] = -1f;
                busy = true;
            }
        }

        // the circuit pulse runs once around the loop
        if (_circuitT >= 0f)
        {
            _circuitT += dt / CircuitTime;
            if (_circuitT >= 1f) _circuitT = -1f;
            busy = true;
        }

        if (_ringBlend < 1f)
        {
            _ringBlend = Mathf.MoveTowards(_ringBlend, 1f, dt / ColorBlendTime);
            _ringColor = Color.Lerp(_ringFrom, _ringTo, _ringBlend);
            busy = true;
        }

        if (_pulse > 0f)
        {
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt / PulseTime);
            busy = true;
        }

        if (_flash > 0f)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt / BonusFlashTime);
            busy = true;
        }

        if (Body != null)
            Body.localScale = Vector3.one * (1f + LostPulseSize * _pulse + BonusPulseSize * _flash);

        ApplyColors();
        _animating = busy;
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    private Color RingColorFor(int count)
    {
        switch (count)
        {
            case 3: return ThreeCoresColor;
            case 2: return TwoCoresColor;
            case 1: return OneCoreColor;
            default: return ZeroCoresColor;
        }
    }

    // writes the colors of every part from the current state (Graphic.color skips unchanged values)
    private void ApplyColors()
    {
        // eased: the bonus glow is strong at first, then melts back
        float flash = _flash * _flash;

        // circuit pulse: a soft glow over the whole ring (with Flashes ON a spark also runs, below)
        float circuit = _circuitT >= 0f ? Mathf.Sin(_circuitT * Mathf.PI) : 0f;
        if (!_softFlashes) circuit *= 0.6f;

        Color ring = Color.Lerp(_ringColor, _flashColor, flash * BonusArcGlow);
        ring = Color.Lerp(ring, Color.white, circuit * 0.35f);
        Color track = ring * TrackStrength;
        track.a = ring.a * 0.6f;

        Color lit = ChipsUseRingColor ? _ringColor : ChipLitColor;
        lit = Color.Lerp(lit, _flashColor, flash);

        for (int i = 0; i < Count; i++)
        {
            float shown = _chipShown[i];
            SetColor(ChipLit[i], lit, shown);
            SetColor(ChipGlows[i], lit, shown * GlowStrength);
            SetColor(ChipDead[i], ChipDeadColor, 1f);
            SetColor(Arcs[i], ring, 1f);
            SetColor(ArcTracks[i], track, 1f);
            SetColor(TraceBase[i], TraceDeadColor, 1f);

            Color traceColor = Color.Lerp(lit, Color.white, circuit * 0.4f);
            SetColor(TraceLit[i], traceColor, _traceAlpha[i]);
        }

        SetColor(Ticks, ring, 0.8f);
        ApplySparks(lit);
    }

    private void ApplySparks(Color lit)
    {
        Color sparkColor = _softFlashes ? lit : SparkColor;
        float strength = _softFlashes ? 0.5f : 1f;

        for (int b = 0; b < Count; b++)
        {
            CoreChipGraphic spark = Sparks[b];
            CoreChipGraphic trace = TraceLit[b];
            if (spark == null || trace == null) continue;

            float alpha = 0f;
            float along = 0.5f;

            if (_sparkT[b] >= 0f)
            {
                float t = _sparkT[b];

                if (_sparkTravels[b])
                {
                    along = t;
                    alpha = strength;
                }
                else
                {
                    // pops in the middle of the trace and fades
                    alpha = strength * (1f - t);
                }
            }
            else if (_circuitT >= 0f && !_softFlashes)
            {
                // the pulse runs around the loop: trace 0, then 1, then 2
                float phase = _circuitT * Count;
                int current = Mathf.Min((int)phase, Count - 1);

                if (current == b)
                {
                    along = phase - current;
                    alpha = 1f;
                }
            }

            RectTransform rect = spark.rectTransform;
            rect.anchoredPosition = Vector2.LerpUnclamped(trace.From, trace.To, along);
            SetColor(spark, sparkColor, alpha);
        }
    }

    private static void SetColor(CoreChipGraphic graphic, Color color, float alpha)
    {
        if (graphic == null) return;
        color.a *= alpha;
        graphic.color = color;
    }

    // ------------------------------------------------------------------
    // LAYOUT: pushes the layout numbers into the parts (also live in the Inspector)
    // ------------------------------------------------------------------
    public void ApplyLayout()
    {
        if (Chips == null || Chips.Length < Count) return;

        for (int i = 0; i < Count; i++)
        {
            Vector2 at = ChipCenter(i);

            if (Chips[i] != null) Chips[i].anchoredPosition = at;
            Size(ChipLit[i], ChipSize);
            Size(ChipDead[i], ChipSize);

            if (ChipGlows[i] != null)
            {
                ChipGlows[i].GlowSize = Vector2.one * ChipSize * 2.4f;
                ChipGlows[i].Redraw();
            }

            // traces start and stop at the edge of the chips (pins included)
            Vector2 from = at;
            Vector2 to = ChipCenter((i + 1) % Count);
            Vector2 dir = (to - from).normalized;
            float edge = (ChipSize * 0.5f + PinLength() + 2f) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
            Trace(TraceBase[i], from + dir * edge, to - dir * edge);
            Trace(TraceLit[i], from + dir * edge, to - dir * edge);

            // ring arc of this Core, centered on the chip's own direction, drawn clockwise
            float center = Mathf.Atan2(at.y, at.x) * Mathf.Rad2Deg;
            float half = 60f - ArcGap * 0.5f;
            Arc(Arcs[i], center + half, center - half);
            Arc(ArcTracks[i], center + half, center - half);

            if (Sparks[i] != null)
            {
                Sparks[i].GlowSize = Vector2.one * SparkSize;
                Sparks[i].Redraw();
            }
        }

        if (Ticks != null)
        {
            Ticks.Radius = RingRadius + RingWidth * 0.5f + 2f;
            Show(Ticks, ShowRing);
            Ticks.Redraw();
        }

        for (int i = 0; i < Count; i++)
        {
            Show(Arcs[i], ShowRing);
            Show(ArcTracks[i], ShowRing);
        }
    }

    private static void Show(CoreChipGraphic part, bool on)
    {
        if (part != null && part.gameObject.activeSelf != on)
            part.gameObject.SetActive(on);
    }

    // 0 = bottom-left, 1 = bottom-right, 2 = top
    public Vector2 ChipCenter(int index)
    {
        float angle = index == 0 ? 210f : index == 1 ? -30f : 90f;
        float a = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ChipDistance;
    }

    private float PinLength()
    {
        return ChipLit[0] != null ? ChipLit[0].PinLength : 0f;
    }

    private static void Size(CoreChipGraphic chip, float size)
    {
        if (chip == null) return;
        chip.BodySize = size;
        chip.Redraw();
    }

    private static void Trace(CoreChipGraphic trace, Vector2 from, Vector2 to)
    {
        if (trace == null) return;
        trace.From = from;
        trace.To = to;
        trace.Redraw();
    }

    private void Arc(CoreChipGraphic arc, float start, float end)
    {
        if (arc == null) return;

        // drawn from the clockwise end, so the arc shrinks back towards it like a clock hand sweeping
        arc.StartAngle = end;
        arc.EndAngle = start;
        arc.Radius = RingRadius;
        arc.Width = RingWidth;
        arc.Redraw();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // redrawn a moment later: Unity does not allow SetActive during OnValidate itself.
        // Only for objects in a scene or prefab stage (not the prefab file on disk).
        if (Chips == null || Chips.Length < Count || Ticks == null || !gameObject.scene.IsValid()) return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            ApplyLayout();
            SetCores(_cores < 0 ? Count : _cores, false);
            ApplyColors();
        };
    }
#endif
}
