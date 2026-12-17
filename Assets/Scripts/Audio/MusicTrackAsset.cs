using System;
using UnityEngine;

namespace Elemento.Audio
{
    public enum SynthWaveform
    {
        Sine = 0,
        Triangle = 1,
        Sawtooth = 2,
        Supersaw = 3,
        DrumKit = 4
    }

    public enum MusicLayerRole
    {
        AlwaysOn = 0,       // Base pulse, pad, or CRT hum (always active)
        Drive = 1,          // Kick / Snare core groove
        Unlockable = 2,     // Enters cleanly on next bar after Gate / Checkpoint
        FlowOverdrive = 3,  // Fades in with player speed / combo flowEnergy
        HubQuadrant = 4     // Toggled by Hub quadrant unlock state (QuadrantIndex 0..4)
    }

    [Flags]
    public enum DrumHitFlags
    {
        None = 0,
        Kick = 1 << 0,      // bd
        Snare = 1 << 1,     // sd
        Clap = 1 << 2,      // cp
        ClosedHat = 1 << 3, // hh
        OpenHat = 1 << 4,   // oh
        Rim = 1 << 5        // rim
    }

    [Serializable]
    public struct MusicStepEvent
    {
        [Range(0f, 1f)] public float NormalizedTime;  // 0.0 to < 1.0 inside bar
        public float DurationBars;                    // Note gate length in bars
        public int[] MidiNotes;                       // Empty for drum events
        public DrumHitFlags DrumMask;                 // Non-zero for drum events
    }

    [Serializable]
    public class MusicBarData
    {
        public MusicStepEvent[] Events = Array.Empty<MusicStepEvent>();
    }

    [Serializable]
    public class MusicLayerData
    {
        public string Name = "Layer";
        public MusicLayerRole Role = MusicLayerRole.AlwaysOn;
        public bool StartActive = true;
        public int UnlockOrder = 0;
        public int QuadrantIndex = -1; // 0=Fire, 1=Earth, 2=Air, 3=Water, 4=Core (-1 = N/A)

        [Header("Synth / Kit")]
        public SynthWaveform Waveform = SynthWaveform.Sawtooth;
        [Range(0f, 1.5f)] public float Gain = 0.6f;

        [Header("Sidechain & Routing")]
        public int Orbit = 2; // 2 = ducked by kick layers with DuckDepth > 0
        [Range(0f, 0.95f)] public float DuckDepth = 0f;
        [Range(0.02f, 0.5f)] public float DuckAttack = 0.14f;

        [Header("Filter & Tone")]
        public bool FollowsFlowFilter = false;
        public float BaseLpfHz = 18000f;
        public float LpfLfoMinHz = 0f;
        public float LpfLfoMaxHz = 0f;
        public float LpfLfoSlowBars = 0f;
        public bool LpfLfoIsSaw = false;
        [Range(0.5f, 14f)] public float ResonanceQ = 1.0f;
        public float HpfHz = 0f;
        public float BpfHz = 0f;
        public float BpfLfoMinHz = 0f;
        public float BpfLfoMaxHz = 0f;
        public float BpfLfoSlowBars = 0f;
        [Range(0f, 1f)] public float Distort = 0f;
        [Range(0f, 16f)] public float BitCrush = 0f; // 0 = off, 4..8 = lo-fi crunch

        [Header("Envelope (seconds)")]
        public float Attack = 0.01f;
        public float Decay = 0.22f;
        [Range(0f, 1f)] public float Sustain = 0.25f;
        public float Release = 0.15f;

        [Header("Space & Pan")]
        [Range(0f, 1f)] public float DelayMix = 0f;
        public float DelayTimeSec = 0.375f;
        [Range(0f, 0.85f)] public float DelayFeedback = 0.45f;
        [Range(0f, 1f)] public float ReverbSend = 0f;
        [Range(-1f, 1f)] public float StaticPan = 0f;
        public float PanLfoSlowBars = 0f; // > 0 enables stereo sine auto-pan

        [Header("Arrangement Window")]
        public int StartBar = 0;   // Inclusive bar index inside track
        public int EndBar = -1;    // Exclusive bar index (-1 = loop forever)
        public MusicBarData[] Bars = Array.Empty<MusicBarData>();
    }

    [CreateAssetMenu(fileName = "NewMusicTrack", menuName = "Elemento/Audio/Music Track Asset")]
    public class MusicTrackAsset : ScriptableObject
    {
        [Header("Track Identity")]
        public string TrackName = "Untitled Track";
        public string SourceFileName = "";

        [Header("Tempo & Loop")]
        [Range(40f, 200f)] public float Bpm = 120f;
        public int TotalBars = 4;
        public bool LoopTrack = true;

        [Header("Reactive Flow Filter (Hz)")]
        public float FlowCutoffMin = 240f;
        public float FlowCutoffDefault = 1200f;
        public float FlowCutoffMax = 4500f;

        [Header("Reactive Speed Tempo Boost")]
        [Range(0f, 0.15f)] public float FlowBpmBoostPercent = 0.06f;

        [Header("WebGL Fallback (Optional Baked Clip)")]
        [Tooltip("Unity WebGL does not run OnAudioFilterRead(). Use Elemento > Audio > Audio Studio Mixer to bake this track to a compressed AudioClip and assign it here for WebGL builds.")]
        public AudioClip WebGLFallbackClip;

        [Header("Layers")]
        public MusicLayerData[] Layers = Array.Empty<MusicLayerData>();
    }
}
