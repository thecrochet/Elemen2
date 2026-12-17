using System;
using System.Threading;

namespace Elemento.Audio
{
    /// <summary>
    /// Thread-safe, zero-allocation real-time synthesizer & step sequencer for Unity's OnAudioFilterRead().
    /// All buffers and voice pools are pre-allocated once on the main thread.
    /// Also: Inspector DSP trims (Reverb/Delay/PauseCutoff), seamless bar seek, in-key hazard accents, and offline baking.
    /// </summary>
    public sealed class ElementoSynthDsp
    {
        private const int MaxSynthVoices = 28;
        private const int MaxDrumVoices = 12;
        public const int MaxTrackedLayers = 128;
        private const float TwoPi = 6.283185307179586f;

        private static readonly float[] SupersawDetune = { -0.011f, -0.0052f, 0f, 0.0055f, 0.0115f };

        private struct SynthVoice
        {
            public bool Active;
            public int LayerIndex;
            public int Orbit;
            public SynthWaveform Waveform;
            public float FreqHz;
            public float Phase0;
            public float Phase1;
            public float Phase2;
            public float Phase3;
            public float Phase4;
            public float Gain;

            // Envelope
            public int EnvStage; // 0=Attack, 1=Decay, 2=Sustain, 3=Release
            public float EnvValue;
            public float AttackRate;
            public float DecayRate;
            public float SustainLevel;
            public float ReleaseRate;
            public int GateSamplesRemaining;

            // Per-voice SVF filter state
            public bool FollowsFlow;
            public float BaseLpfHz;
            public float LpfLfoMin;
            public float LpfLfoMax;
            public float LpfLfoSlowBars;
            public bool LpfLfoIsSaw;
            public float ResonanceQ;
            public float HpfHz;
            public float BpfHz;
            public float SvLow;
            public float SvBand;
            public float HpfState;
            public float HpfPrevIn;

            // Grit & Space
            public float Distort;
            public float BitCrush;
            public float CrushHold;
            public int CrushCounter;
            public float DelayMix;
            public float ReverbSend;
            public float StaticPan;
            public float PanLfoSlowBars;
            public ulong Age;
        }

        private struct DrumVoice
        {
            public bool Active;
            public int LayerIndex;
            public DrumHitFlags Kind;
            public float TimeSec;
            public float Phase;
            public float Phase2;
            public float Gain;
            public float LpfHz;
            public float HpfHz;
            public float BpfHz;
            public float BpfLfoMin;
            public float BpfLfoMax;
            public float BpfLfoSlowBars;
            public float Distort;
            public float BitCrush;
            public float DelayMix;
            public float ReverbSend;
            public float StaticPan;
            public float PanLfoSlowBars;
            public float FilterLow;
            public float FilterBand;
            public float HpfState;
            public float HpfPrevIn;
            public float CrushHold;
            public int CrushCounter;
            public ulong Age;
        }

        public sealed class CompiledEvent
        {
            public float NormalizedTime;
            public float DurationBars;
            public int[] MidiNotes;
            public DrumHitFlags DrumMask;
        }

        public sealed class CompiledBar
        {
            public CompiledEvent[] Events;
        }

        public sealed class CompiledLayer
        {
            public MusicLayerRole Role;
            public SynthWaveform Waveform;
            public float Gain;
            public int Orbit;
            public float DuckDepth;
            public float DuckAttack;
            public bool FollowsFlowFilter;
            public float BaseLpfHz;
            public float LpfLfoMinHz;
            public float LpfLfoMaxHz;
            public float LpfLfoSlowBars;
            public bool LpfLfoIsSaw;
            public float ResonanceQ;
            public float HpfHz;
            public float BpfHz;
            public float BpfLfoMinHz;
            public float BpfLfoMaxHz;
            public float BpfLfoSlowBars;
            public float Distort;
            public float BitCrush;
            public float Attack;
            public float Decay;
            public float Sustain;
            public float Release;
            public float DelayMix;
            public float DelayTimeSec;
            public float DelayFeedback;
            public float ReverbSend;
            public float StaticPan;
            public float PanLfoSlowBars;
            public int StartBar;
            public int EndBar;
            public CompiledBar[] Bars;
        }

        public sealed class CompiledTrack
        {
            public float Bpm;
            public int TotalBars;
            public bool LoopTrack;
            public float FlowCutoffMin;
            public float FlowCutoffDefault;
            public float FlowCutoffMax;
            public float FlowBpmBoostPercent;
            public CompiledLayer[] Layers;
        }

        // Pre-allocated pools & FX buffers
        private readonly float _sampleRate;
        private readonly float _invSampleRate;
        private readonly SynthVoice[] _synthVoices = new SynthVoice[MaxSynthVoices];
        private readonly DrumVoice[] _drumVoices = new DrumVoice[MaxDrumVoices];
        private readonly float[] _layerGainSmooth = new float[MaxTrackedLayers];
        private readonly int[] _activeLayerFlags = new int[MaxTrackedLayers];
        private readonly int[] _queuedLayerFlags = new int[MaxTrackedLayers];

        // Stereo ping-pong delay (2.2s buffer)
        private readonly float[] _delayL;
        private readonly float[] _delayR;
        private int _delayWriteIdx;
        private float _activeDelayTimeSec = 0.375f;
        private float _activeDelayFeedback = 0.45f;

        // Compact stereo Schroeder reverb (4 combs + 2 allpasses per channel)
        private readonly float[][] _combL = new float[4][];
        private readonly float[][] _combR = new float[4][];
        private readonly int[] _combIdxL = new int[4];
        private readonly int[] _combIdxR = new int[4];
        private readonly float[] _combDampL = new float[4];
        private readonly float[] _combDampR = new float[4];
        private readonly float[][] _apL = new float[2][];
        private readonly float[][] _apR = new float[2][];
        private readonly int[] _apIdxL = new int[2];
        private readonly int[] _apIdxR = new int[2];

        // Master pause / death low-pass filter state (stereo)
        private float _masterLpL;
        private float _masterLpR;
        private float _smoothFlowCutoff = 1200f;
        private float _smoothMasterLpf = 18000f;
        private float _smoothMasterGain = 0.85f;
        private float _smoothFlowEnergy = 0f;

        // Sidechain ducking state (Orbit 2)
        private float _duckEnv = 0f;
        private float _duckDepthCurrent = 0.7f;
        private float _duckReleaseRate = 7f;

        // Sequencer clock
        private volatile CompiledTrack _track;
        private double _barPosition;      // Continuous bar index (0..TotalBars)
        private double _totalBarsElapsed; // Monotonic bar counter for LFOs
        private int _lastBeatIndex = -1;
        private ulong _voiceAgeCounter;
        private uint _rngState = 0x9E3779B9u;

        // Thread-safe runtime controls written from Main Thread
        public volatile float TargetFlowEnergy = 0f;
        public volatile float TargetPauseMuffle = 0f; // 0 = open, 1 = muffled pause
        public volatile float TargetDeathDip = 0f;    // 0 = open, 1 = brief death dip
        public volatile float MasterVolume = 0.8f;
        public volatile float ReverbTrim = 1.0f;      // Inspector DSP trim (0..2)
        public volatile float DelayTrim = 1.0f;       // Inspector DSP trim (0..2)
        public volatile float PauseCutoffHz = 260f;   // Inspector Pause LPF cutoff (80..2000)
        public volatile bool IsPlaying = true;

        // Pending seek & in-key hazard accent requests (written on Main Thread, consumed on Audio Thread)
        private int _seekPending;
        private float _pendingSeekBar;
        private int _hazardAccentPending;
        private float _hazardAccentVelocity;
        private volatile int _lastBassMidi = 33; // A1 default root for in-key hazard accents

        public void SetLayerActive(int layerIndex, bool active, bool immediate)
        {
            if (layerIndex < 0 || layerIndex >= MaxTrackedLayers) return;
            int val = active ? 1 : 0;
            Volatile.Write(ref _queuedLayerFlags[layerIndex], val);
            if (immediate) Volatile.Write(ref _activeLayerFlags[layerIndex], val);
        }

        public bool IsLayerQueuedActive(int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= MaxTrackedLayers) return true;
            return Volatile.Read(ref _queuedLayerFlags[layerIndex]) != 0;
        }

        public bool IsLayerCurrentlyActive(int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= MaxTrackedLayers) return true;
            return Volatile.Read(ref _activeLayerFlags[layerIndex]) != 0;
        }

        // Requests from the main thread: the audio thread does them at the start of its next block (~21 ms later)
        public void RequestSeekBar(double barPos)
        {
            _pendingSeekBar = (float)Math.Max(0.0, barPos);
            Volatile.Write(ref _seekPending, 1);
        }

        /// <summary>
        /// Deterministic "Music Answers Hazards" accent: spawns a tight sub+fifth synth hit
        /// in the current track's bass root key without disturbing the musical clock.
        /// </summary>
        public void RequestInKeyHazardAccent(float velocity = 0.85f)
        {
            _hazardAccentVelocity = Clamp(velocity, 0.1f, 1.5f);
            Volatile.Write(ref _hazardAccentPending, 1);
        }

        // Thread-safe telemetry read by Main Thread
        public volatile int CurrentBarIndex;
        public volatile int CurrentBeatInBar;
        public volatile float CurrentBarPositionFloat;
        public volatile float EffectiveBpm;
        public volatile float AudioSubEnergy;  // 0..1 low end: kicks + notes under 165 Hz
        public volatile float AudioMidEnergy;  // 0..1 middle: snares, claps + notes from 165 to 740 Hz
        public volatile float AudioHighEnergy; // 0..1 high: hats, rims + notes over 740 Hz

        private int _kickPulseCounter;
        private readonly int[] _layerHitCounters = new int[MaxTrackedLayers];   // one counter per layer: every note or drum hit it starts

        // The exact moment of every hit, as a small waiting line: the audio thread writes, the main thread reads.
        // No lock needed: each side only moves its own number. Full = the newest hit is dropped.
        public const int DownbeatLayer = -1;         // "layer" of the hit written at the start of every bar
        private const int HitLineSize = 512;
        private readonly int[] _hitLayers = new int[HitLineSize];
        private readonly double[] _hitTimes = new double[HitLineSize];
        private int _hitsWritten;
        private int _hitsRead;
        private double _blockTime;                   // AudioSettings.dspTime of the first sample of this block
        private int _frameInBlock;

        private void WriteHit(int layerIndex)
        {
            int written = _hitsWritten;
            if (written - Volatile.Read(ref _hitsRead) >= HitLineSize) return;

            int slot = written & (HitLineSize - 1);
            _hitLayers[slot] = layerIndex;
            _hitTimes[slot] = _blockTime + _frameInBlock * (double)_invSampleRate;
            Volatile.Write(ref _hitsWritten, written + 1);
        }

        // Main thread: the oldest hit that was not read yet. dspTime = the moment of its first sample (not heard yet).
        public bool PeekHit(out int layerIndex, out double dspTime)
        {
            int read = _hitsRead;
            if (read == Volatile.Read(ref _hitsWritten))
            {
                layerIndex = 0;
                dspTime = 0.0;
                return false;
            }

            int slot = read & (HitLineSize - 1);
            layerIndex = _hitLayers[slot];
            dspTime = _hitTimes[slot];
            return true;
        }

        public void RemoveHit()
        {
            Volatile.Write(ref _hitsRead, _hitsRead + 1);
        }

        // Forget the hits of the old track
        public void ClearHits()
        {
            Volatile.Write(ref _hitsRead, Volatile.Read(ref _hitsWritten));
        }

        public ElementoSynthDsp(int sampleRate)
        {
            _sampleRate = sampleRate > 8000 ? sampleRate : 48000f;
            _invSampleRate = 1f / _sampleRate;

            int delayLen = (int)(_sampleRate * 2.2f);
            _delayL = new float[delayLen];
            _delayR = new float[delayLen];

            float scale = _sampleRate / 44100f;
            int[] combBaseL = { 1116, 1188, 1277, 1356 };
            int[] combBaseR = { 1139, 1211, 1300, 1379 };
            for (int i = 0; i < 4; i++)
            {
                _combL[i] = new float[Math.Max(64, (int)(combBaseL[i] * scale))];
                _combR[i] = new float[Math.Max(64, (int)(combBaseR[i] * scale))];
            }

            int[] apBaseL = { 556, 441 };
            int[] apBaseR = { 579, 464 };
            for (int i = 0; i < 2; i++)
            {
                _apL[i] = new float[Math.Max(32, (int)(apBaseL[i] * scale))];
                _apR[i] = new float[Math.Max(32, (int)(apBaseR[i] * scale))];
            }

            for (int i = 0; i < _layerGainSmooth.Length; i++)
                _layerGainSmooth[i] = 1f;
        }

        public static CompiledTrack Compile(MusicTrackAsset asset)
        {
            if (asset == null) return null;

            int layerCount = asset.Layers != null ? asset.Layers.Length : 0;
            CompiledLayer[] layers = new CompiledLayer[layerCount];

            for (int i = 0; i < layerCount; i++)
            {
                MusicLayerData src = asset.Layers[i];
                int barCount = src.Bars != null ? src.Bars.Length : 0;
                CompiledBar[] bars = new CompiledBar[barCount];

                for (int b = 0; b < barCount; b++)
                {
                    MusicBarData srcBar = src.Bars[b];
                    int evCount = (srcBar != null && srcBar.Events != null) ? srcBar.Events.Length : 0;
                    CompiledEvent[] evs = new CompiledEvent[evCount];
                    for (int e = 0; e < evCount; e++)
                    {
                        MusicStepEvent se = srcBar.Events[e];
                        int[] notesCopy = null;
                        if (se.MidiNotes != null && se.MidiNotes.Length > 0)
                        {
                            notesCopy = new int[se.MidiNotes.Length];
                            Array.Copy(se.MidiNotes, notesCopy, se.MidiNotes.Length);
                        }
                        evs[e] = new CompiledEvent
                        {
                            NormalizedTime = Clamp(se.NormalizedTime, 0f, 0.9999f),
                            DurationBars = se.DurationBars > 0.001f ? se.DurationBars : 0.125f,
                            MidiNotes = notesCopy,
                            DrumMask = se.DrumMask
                        };
                    }
                    bars[b] = new CompiledBar { Events = evs };
                }

                layers[i] = new CompiledLayer
                {
                    Role = src.Role,
                    Waveform = src.Waveform,
                    Gain = src.Gain,
                    Orbit = src.Orbit,
                    DuckDepth = src.DuckDepth,
                    DuckAttack = src.DuckAttack > 0.01f ? src.DuckAttack : 0.14f,
                    FollowsFlowFilter = src.FollowsFlowFilter,
                    BaseLpfHz = src.BaseLpfHz > 20f ? src.BaseLpfHz : 18000f,
                    LpfLfoMinHz = src.LpfLfoMinHz,
                    LpfLfoMaxHz = src.LpfLfoMaxHz,
                    LpfLfoSlowBars = src.LpfLfoSlowBars,
                    LpfLfoIsSaw = src.LpfLfoIsSaw,
                    ResonanceQ = Clamp(src.ResonanceQ, 0.5f, 12f),
                    HpfHz = src.HpfHz,
                    BpfHz = src.BpfHz,
                    BpfLfoMinHz = src.BpfLfoMinHz,
                    BpfLfoMaxHz = src.BpfLfoMaxHz,
                    BpfLfoSlowBars = src.BpfLfoSlowBars,
                    Distort = Clamp(src.Distort, 0f, 1f),
                    BitCrush = Clamp(src.BitCrush, 0f, 16f),
                    Attack = Math.Max(0.002f, src.Attack),
                    Decay = Math.Max(0.01f, src.Decay),
                    Sustain = Clamp(src.Sustain, 0f, 1f),
                    Release = Math.Max(0.015f, src.Release),
                    DelayMix = Clamp(src.DelayMix, 0f, 1f),
                    DelayTimeSec = Clamp(src.DelayTimeSec, 0.05f, 1.5f),
                    DelayFeedback = Clamp(src.DelayFeedback, 0f, 0.82f),
                    ReverbSend = Clamp(src.ReverbSend, 0f, 1f),
                    StaticPan = Clamp(src.StaticPan, -1f, 1f),
                    PanLfoSlowBars = src.PanLfoSlowBars,
                    StartBar = src.StartBar,
                    EndBar = src.EndBar,
                    Bars = bars
                };
            }

            return new CompiledTrack
            {
                Bpm = Clamp(asset.Bpm, 40f, 220f),
                TotalBars = Math.Max(1, asset.TotalBars),
                LoopTrack = asset.LoopTrack,
                FlowCutoffMin = Clamp(asset.FlowCutoffMin, 80f, 8000f),
                FlowCutoffDefault = Clamp(asset.FlowCutoffDefault, 100f, 12000f),
                FlowCutoffMax = Clamp(asset.FlowCutoffMax, 300f, 16000f),
                FlowBpmBoostPercent = Clamp(asset.FlowBpmBoostPercent, 0f, 0.2f),
                Layers = layers
            };
        }

        public void SetTrack(CompiledTrack compiled, bool[] initialActive, bool resetClock = true, double startBarPos = -1.0)
        {
            _track = compiled;
            for (int i = 0; i < MaxTrackedLayers; i++)
            {
                int on = (initialActive != null && i < initialActive.Length) ? (initialActive[i] ? 1 : 0) : 1;
                Volatile.Write(ref _activeLayerFlags[i], on);
                Volatile.Write(ref _queuedLayerFlags[i], on);
                _layerGainSmooth[i] = on;
            }

            if (compiled != null)
            {
                _smoothFlowCutoff = compiled.FlowCutoffDefault;
                EffectiveBpm = compiled.Bpm;
                // Adopt first non-zero delay config found in track
                for (int i = 0; i < compiled.Layers.Length; i++)
                {
                    if (compiled.Layers[i].DelayMix > 0.01f)
                    {
                        _activeDelayTimeSec = compiled.Layers[i].DelayTimeSec;
                        _activeDelayFeedback = compiled.Layers[i].DelayFeedback;
                        break;
                    }
                }
            }

            if (startBarPos >= 0.0 && compiled != null)
            {
                double wrapped = startBarPos % compiled.TotalBars;
                if (wrapped < 0.0) wrapped += compiled.TotalBars;
                _barPosition = wrapped;
                _totalBarsElapsed = wrapped;
                CurrentBarIndex = (int)Math.Floor(wrapped) % compiled.TotalBars;
                CurrentBarPositionFloat = (float)wrapped;
                _lastBeatIndex = -1;
                ClearVoices();
            }
            else if (resetClock)
            {
                _barPosition = 0.0;
                _totalBarsElapsed = 0.0;
                _lastBeatIndex = -1;
                CurrentBarIndex = 0;
                CurrentBeatInBar = 0;
                CurrentBarPositionFloat = 0f;
                ClearVoices();
            }
        }

        public void ClearVoices()
        {
            for (int i = 0; i < MaxSynthVoices; i++) _synthVoices[i].Active = false;
            for (int i = 0; i < MaxDrumVoices; i++) _drumVoices[i].Active = false;
        }

        public int ConsumeKickPulses()
        {
            return Interlocked.Exchange(ref _kickPulseCounter, 0);
        }

        // How many hits this layer started since the last call (read by the engine, on the main thread)
        public int ConsumeLayerHits(int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= MaxTrackedLayers) return 0;
            return Interlocked.Exchange(ref _layerHitCounters[layerIndex], 0);
        }

        /// <summary>
        /// Renders a full seamless loop of the compiled track offline (Editor-only WebGL fallback baker).
        /// </summary>
        public static float[] RenderOfflineStereo(MusicTrackAsset asset, int sampleRate = 44100, float flowEnergy = -1f, float reverbTrim = 1f, float delayTrim = 1f)
        {
            CompiledTrack compiled = Compile(asset);
            if (compiled == null) return Array.Empty<float>();

            var dsp = new ElementoSynthDsp(sampleRate);
            int count = asset.Layers != null ? asset.Layers.Length : 0;
            bool[] init = new bool[count];
            for (int i = 0; i < count; i++) init[i] = asset.Layers[i].StartActive;

            float flow = flowEnergy >= 0f
                ? Clamp(flowEnergy, 0f, 1f)
                : Clamp((asset.FlowCutoffDefault - asset.FlowCutoffMin) / Math.Max(1f, asset.FlowCutoffMax - asset.FlowCutoffMin), 0f, 1f);

            dsp.SetTrack(compiled, init, true);
            dsp.TargetFlowEnergy = flow;
            dsp.MasterVolume = 0.9f;
            dsp.ReverbTrim = reverbTrim;
            dsp.DelayTrim = delayTrim;
            dsp.IsPlaying = true;

            float effBpm = compiled.Bpm * (1f + flow * compiled.FlowBpmBoostPercent);
            double totalSec = (240.0 / Math.Max(40.0, effBpm)) * compiled.TotalBars;
            int totalFrames = Math.Max(1024, (int)Math.Round(totalSec * sampleRate));

            // Pre-roll 1 bar so reverb/delay tails wrap seamlessly when looping
            int preRollFrames = Math.Min(totalFrames, (int)Math.Round((240.0 / Math.Max(40.0, effBpm)) * sampleRate));
            float[] scratch = new float[1024 * 2];
            int donePre = 0;
            while (donePre < preRollFrames)
            {
                int chunk = Math.Min(1024, preRollFrames - donePre);
                if (chunk != 1024) scratch = new float[chunk * 2];
                dsp.ProcessBlock(scratch, 2, 0.0);
                donePre += chunk;
            }
            dsp.RequestSeekBar(0.0);

            float[] output = new float[totalFrames * 2];
            float[] block = new float[1024 * 2];
            int frameCursor = 0;
            while (frameCursor < totalFrames)
            {
                int chunk = Math.Min(1024, totalFrames - frameCursor);
                float[] target = chunk == 1024 ? block : new float[chunk * 2];
                dsp.ProcessBlock(target, 2, 0.0);
                Array.Copy(target, 0, output, frameCursor * 2, chunk * 2);
                frameCursor += chunk;
            }
            return output;
        }
        // blockTime = AudioSettings.dspTime of this block (only used to date the hits)
        public void ProcessBlock(float[] data, int channels, double blockTime = 0.0)
        {
            _blockTime = blockTime;
            if (channels < 1) return;
            int frames = data.Length / channels;

            CompiledTrack track = _track;
            if (track == null || !IsPlaying)
            {
                for (int i = 0; i < data.Length; i++) data[i] = 0f;
                AudioSubEnergy = 0f;
                AudioMidEnergy = 0f;
                AudioHighEnergy = 0f;
                return;
            }

            // Apply pending seek from main thread cleanly
            if (Interlocked.Exchange(ref _seekPending, 0) != 0)
            {
                double target = _pendingSeekBar % track.TotalBars;
                if (target < 0.0) target += track.TotalBars;
                _barPosition = target;
                _lastBeatIndex = -1;
                ClearVoices();
            }

            // Apply pending in-key hazard accent (deterministic StompImpact answer)
            if (Interlocked.Exchange(ref _hazardAccentPending, 0) != 0)
            {
                SpawnInKeyHazardAccent(_hazardAccentVelocity);
            }
            // Smooth reactive parameters per block
            float flowTarget = Clamp(TargetFlowEnergy, 0f, 1f);
            float pauseMuffle = Clamp(TargetPauseMuffle, 0f, 1f);
            float deathDip = Clamp(TargetDeathDip, 0f, 1f);
            float masterVol = Clamp(MasterVolume, 0f, 1.5f);
            float revTrim = Clamp(ReverbTrim, 0f, 2f);
            float delTrim = Clamp(DelayTrim, 0f, 2f);
            float pauseHz = Clamp(PauseCutoffHz, 80f, 2000f);

            float effBpm = track.Bpm * (1f + flowTarget * track.FlowBpmBoostPercent * (1f - pauseMuffle));
            EffectiveBpm = effBpm;

            // Bars per second (4 beats per bar)
            double barsPerSample = (effBpm / 240.0) * _invSampleRate;
            float targetFlowCutoff = ExpLerp(track.FlowCutoffMin, track.FlowCutoffMax, flowTarget);
            float muffleAmount = Math.Max(pauseMuffle, deathDip * 0.85f);
            float targetMasterLpf = ExpLerp(18000f, pauseHz, muffleAmount);
            float targetMasterGain = masterVol * (1f - pauseMuffle * 0.28f - deathDip * 0.25f);

            int totalBars = track.TotalBars;
            int delayLen = _delayL.Length;
            int delayOffsetL = ClampInt((int)(_activeDelayTimeSec * _sampleRate), 64, delayLen - 2);
            int delayOffsetR = ClampInt((int)(_activeDelayTimeSec * 0.75f * _sampleRate), 64, delayLen - 2);

            float smoothAlpha = 1f - (float)Math.Exp(-25.0 * _invSampleRate);
            float layerFadeAlpha = 1f - (float)Math.Exp(-14.0 * _invSampleRate);

            for (int f = 0; f < frames; f++)
            {
                _frameInBlock = f;
                _smoothFlowCutoff += (targetFlowCutoff - _smoothFlowCutoff) * smoothAlpha;
                _smoothMasterLpf += (targetMasterLpf - _smoothMasterLpf) * smoothAlpha;
                _smoothMasterGain += (targetMasterGain - _smoothMasterGain) * smoothAlpha;
                _smoothFlowEnergy += (flowTarget - _smoothFlowEnergy) * smoothAlpha;

                // Update per-layer smooth mute/unmute gains
                int layerCount = track.Layers.Length;
                int maxTracked = layerCount < MaxTrackedLayers ? layerCount : MaxTrackedLayers;
                for (int li = 0; li < maxTracked; li++)
                {
                    float targetLayerGain = (Volatile.Read(ref _activeLayerFlags[li]) != 0) ? 1f : 0f;
                    if (track.Layers[li].Role == MusicLayerRole.FlowOverdrive)
                    {
                        // Flow overdrive layers fade in dynamically with player momentum
                        float flowGain = Clamp((_smoothFlowEnergy - 0.15f) / 0.55f, 0f, 1f);
                        targetLayerGain *= (0.18f + 0.82f * flowGain);
                    }
                    _layerGainSmooth[li] += (targetLayerGain - _layerGainSmooth[li]) * layerFadeAlpha;
                }

                // Advance musical clock
                double prevBarPos = _barPosition;
                double nextBarPos = prevBarPos + barsPerSample;
                _totalBarsElapsed += barsPerSample;

                int prevBarInt = (int)Math.Floor(prevBarPos);
                int nextBarInt = (int)Math.Floor(nextBarPos);
                double prevFrac = prevBarPos - prevBarInt;
                double nextFrac = nextBarPos - prevBarInt; // May exceed 1.0 on bar wrap

                bool wrappedBar = nextBarInt > prevBarInt;
                if (wrappedBar)
                {
                    // Apply any queued Gate / Checkpoint / Quadrant layer unlocks right on the bar line
                    for (int li = 0; li < maxTracked; li++)
                        Volatile.Write(ref _activeLayerFlags[li], Volatile.Read(ref _queuedLayerFlags[li]));
                }

                // Trigger events falling inside [prevFrac, nextFrac)
                if (wrappedBar)
                {
                    TriggerEventsInRange(track, prevBarInt % totalBars, prevFrac, 1.0, effBpm);
                    int newBar = nextBarInt;
                    if (newBar >= totalBars)
                    {
                        if (track.LoopTrack)
                        {
                            newBar = 0;
                            nextBarPos -= totalBars;
                        }
                        else
                        {
                            newBar = totalBars - 1;
                            IsPlaying = false;
                        }
                    }
                    TriggerEventsInRange(track, newBar, 0.0, nextBarPos - Math.Floor(nextBarPos), effBpm);
                    WriteHit(DownbeatLayer);   // after the notes of this beat
                    CurrentBarIndex = newBar;
                }
                else
                {
                    TriggerEventsInRange(track, prevBarInt % totalBars, prevFrac, nextFrac, effBpm);
                    CurrentBarIndex = prevBarInt % totalBars;
                }

                _barPosition = nextBarPos;
                CurrentBarPositionFloat = (float)_barPosition;

                int beatNow = (int)Math.Floor((_barPosition - Math.Floor(_barPosition)) * 4.0);
                if (beatNow < 0) beatNow = 0;
                if (beatNow > 3) beatNow = 3;
                if (beatNow != _lastBeatIndex)
                {
                    _lastBeatIndex = beatNow;
                    CurrentBeatInBar = beatNow;
                }

                // Decay sidechain ducking envelope
                if (_duckEnv > 0.0001f)
                {
                    _duckEnv -= _duckReleaseRate * _invSampleRate;
                    if (_duckEnv < 0f) _duckEnv = 0f;
                }
                float orbit2DuckGain = 1f - (_duckEnv * _duckDepthCurrent);

                // Mix all active synth + drum voices
                float dryL = 0f, dryR = 0f;
                float delayInL = 0f, delayInR = 0f;
                float revInL = 0f, revInR = 0f;

                float totalBarsF = (float)_totalBarsElapsed;

                // --- SYNTH VOICES ---
                for (int v = 0; v < MaxSynthVoices; v++)
                {
                    if (!_synthVoices[v].Active) continue;
                    RenderSynthVoice(ref _synthVoices[v], totalBarsF, orbit2DuckGain,
                        ref dryL, ref dryR, ref delayInL, ref delayInR, ref revInL, ref revInR);
                }

                // --- DRUM VOICES ---
                for (int v = 0; v < MaxDrumVoices; v++)
                {
                    if (!_drumVoices[v].Active) continue;
                    RenderDrumVoice(ref _drumVoices[v], totalBarsF,
                        ref dryL, ref dryR, ref delayInL, ref delayInR, ref revInL, ref revInR);
                }

                // --- STEREO PING-PONG DELAY ---
                int readIdxL = _delayWriteIdx - delayOffsetL;
                if (readIdxL < 0) readIdxL += delayLen;
                int readIdxR = _delayWriteIdx - delayOffsetR;
                if (readIdxR < 0) readIdxR += delayLen;

                float delOutL = _delayL[readIdxL];
                float delOutR = _delayR[readIdxR];

                // Cross-feed slightly for wide stereo electro echo
                _delayL[_delayWriteIdx] = Clamp(delayInL + delOutR * _activeDelayFeedback, -2f, 2f);
                _delayR[_delayWriteIdx] = Clamp(delayInR + delOutL * _activeDelayFeedback, -2f, 2f);
                _delayWriteIdx++;
                if (_delayWriteIdx >= delayLen) _delayWriteIdx = 0;

                // --- SCHROEDER STEREO REVERB ---
                float revOutL = ProcessReverbChannel(revInL + delOutL * 0.25f, _combL, _combIdxL, _combDampL, _apL, _apIdxL);
                float revOutR = ProcessReverbChannel(revInR + delOutR * 0.25f, _combR, _combIdxR, _combDampR, _apR, _apIdxR);

                float outL = dryL + delOutL * 0.55f * delTrim + revOutL * 0.42f * revTrim;
                float outR = dryR + delOutR * 0.55f * delTrim + revOutR * 0.42f * revTrim;

                // --- MASTER PAUSE / DEATH LOW-PASS FILTER ---
                float lpCoeff = 1f - (float)Math.Exp(-TwoPi * _smoothMasterLpf * _invSampleRate);
                _masterLpL += (outL - _masterLpL) * lpCoeff;
                _masterLpR += (outR - _masterLpR) * lpCoeff;

                // Soft analog saturation limiter
                float finalL = SoftLimit(_masterLpL * _smoothMasterGain);
                float finalR = SoftLimit(_masterLpR * _smoothMasterGain);

                int baseIdx = f * channels;
                if (channels >= 2)
                {
                    data[baseIdx] = finalL;
                    data[baseIdx + 1] = finalR;
                    for (int c = 2; c < channels; c++) data[baseIdx + c] = 0f;
                }
                else
                {
                    data[baseIdx] = 0.5f * (finalL + finalR);
                }
            }

            // Compute zero-FFT 3-band telemetry once per audio block (~46 Hz, zero allocations)
            float subE = 0f, midE = 0f, highE = 0f;
            for (int v = 0; v < MaxSynthVoices; v++)
            {
                if (!_synthVoices[v].Active) continue;
                float e = _synthVoices[v].EnvValue * _synthVoices[v].Gain * 2.4f;
                float hz = _synthVoices[v].FreqHz;
                if (hz < 165f) subE += e;
                else if (hz < 740f) midE += e;
                else highE += e;
            }
            for (int v = 0; v < MaxDrumVoices; v++)
            {
                if (!_drumVoices[v].Active) continue;
                float env = (float)Math.Exp(-_drumVoices[v].TimeSec * 14f) * _drumVoices[v].Gain * 1.4f;
                switch (_drumVoices[v].Kind)
                {
                    case DrumHitFlags.Kick: subE += env * 1.35f; break;
                    case DrumHitFlags.Snare:
                    case DrumHitFlags.Clap: midE += env; break;
                    default: highE += env * 1.15f; break;
                }
            }
            AudioSubEnergy = Clamp(subE, 0f, 1f);
            AudioMidEnergy = Clamp(midE, 0f, 1f);
            AudioHighEnergy = Clamp(highE, 0f, 1f);
        }

        private void SpawnInKeyHazardAccent(float velocity)
        {
            int rootMidi = ClampInt(_lastBassMidi, 28, 48);
            int fifthMidi = rootMidi + 7;
            SpawnAccentVoice(rootMidi, velocity * 0.55f, 0.16f);
            SpawnAccentVoice(fifthMidi, velocity * 0.36f, 0.12f);
        }

        private void SpawnAccentVoice(int midiNote, float gain, float gateSec)
        {
            int slot = -1;
            ulong oldestAge = ulong.MaxValue;
            for (int i = 0; i < MaxSynthVoices; i++)
            {
                if (!_synthVoices[i].Active) { slot = i; break; }
                if (_synthVoices[i].Age < oldestAge) { oldestAge = _synthVoices[i].Age; slot = i; }
            }
            if (slot < 0) slot = 0;

            float freq = 440f * (float)Math.Pow(2.0, (midiNote - 69) / 12.0);
            ref SynthVoice v = ref _synthVoices[slot];
            v.Active = true;
            v.LayerIndex = MaxTrackedLayers; // Always full gain (bypasses per-layer mute)
            v.Orbit = 0;
            v.Waveform = SynthWaveform.Sawtooth;
            v.FreqHz = freq;
            v.Phase0 = 0f;
            v.Gain = gain;
            v.EnvStage = 0;
            v.EnvValue = 0f;
            v.AttackRate = 1f / (0.004f * _sampleRate);
            v.DecayRate = 1f / (0.14f * _sampleRate);
            v.SustainLevel = 0.05f;
            v.ReleaseRate = 1f / (0.10f * _sampleRate);
            v.GateSamplesRemaining = (int)(gateSec * _sampleRate);
            v.FollowsFlow = false;
            v.BaseLpfHz = 950f;
            v.LpfLfoSlowBars = 0f;
            v.ResonanceQ = 2.8f;
            v.HpfHz = 0f;
            v.BpfHz = 0f;
            v.SvLow = 0f;
            v.SvBand = 0f;
            v.HpfState = 0f;
            v.HpfPrevIn = 0f;
            v.Distort = 0.45f;
            v.BitCrush = 0f;
            v.DelayMix = 0f;
            v.ReverbSend = 0.28f;
            v.StaticPan = 0f;
            v.PanLfoSlowBars = 0f;
            v.Age = ++_voiceAgeCounter;
        }

        private void TriggerEventsInRange(CompiledTrack track, int barIdx, double startFrac, double endFrac, float effBpm)
        {
            if (endFrac <= startFrac) return;
            float secPerBar = 240f / effBpm;
            for (int li = 0; li < track.Layers.Length; li++)
            {
                CompiledLayer layer = track.Layers[li];
                if (layer.Bars == null || layer.Bars.Length == 0) continue;

                // Respect arrange() window
                if (barIdx < layer.StartBar) continue;
                if (layer.EndBar >= 0 && barIdx >= layer.EndBar) continue;

                // Skip triggering muted layers (saves voice pool)
                bool isLayerOn = li >= MaxTrackedLayers || Volatile.Read(ref _activeLayerFlags[li]) != 0;
                if (!isLayerOn) continue;

                int localBar = (barIdx - layer.StartBar) % layer.Bars.Length;
                if (localBar < 0) localBar += layer.Bars.Length;

                CompiledBar bar = layer.Bars[localBar];
                if (bar == null || bar.Events == null) continue;

                for (int e = 0; e < bar.Events.Length; e++)
                {
                    CompiledEvent ev = bar.Events[e];
                    double t = ev.NormalizedTime;
                    if (t >= startFrac && t < endFrac)
                    {
                        if (li < MaxTrackedLayers) Interlocked.Increment(ref _layerHitCounters[li]);
                        if (li < MaxTrackedLayers) WriteHit(li);

                        if (layer.Waveform == SynthWaveform.DrumKit || ev.DrumMask != DrumHitFlags.None)
                        {
                            TriggerDrumEvent(li, layer, ev.DrumMask);
                        }
                        if (ev.MidiNotes != null && ev.MidiNotes.Length > 0)
                        {
                            // Track active bass root note so in-key hazard accents match the song's key
                            if (ev.MidiNotes[0] >= 24 && ev.MidiNotes[0] <= 52)
                                _lastBassMidi = ev.MidiNotes[0];

                            float gateSec = Math.Max(0.02f, ev.DurationBars * secPerBar * 0.88f);
                            float chordAtten = ev.MidiNotes.Length > 1 ? (1f / (float)Math.Sqrt(ev.MidiNotes.Length)) : 1f;
                            for (int n = 0; n < ev.MidiNotes.Length; n++)
                            {
                                SpawnSynthVoice(li, layer, ev.MidiNotes[n], gateSec, chordAtten);
                            }
                        }
                    }
                }
            }
        }

        private void TriggerDrumEvent(int layerIndex, CompiledLayer layer, DrumHitFlags mask)
        {
            if ((mask & DrumHitFlags.Kick) != 0)
            {
                SpawnDrumVoice(layerIndex, layer, DrumHitFlags.Kick);
                Interlocked.Increment(ref _kickPulseCounter);
                if (layer.DuckDepth > 0.01f)
                {
                    _duckEnv = 1f;
                    _duckDepthCurrent = layer.DuckDepth;
                    _duckReleaseRate = 1f / Math.Max(0.03f, layer.DuckAttack);
                }
            }
            if ((mask & DrumHitFlags.Snare) != 0) SpawnDrumVoice(layerIndex, layer, DrumHitFlags.Snare);
            if ((mask & DrumHitFlags.Clap) != 0) SpawnDrumVoice(layerIndex, layer, DrumHitFlags.Clap);
            if ((mask & DrumHitFlags.ClosedHat) != 0) SpawnDrumVoice(layerIndex, layer, DrumHitFlags.ClosedHat);
            if ((mask & DrumHitFlags.OpenHat) != 0) SpawnDrumVoice(layerIndex, layer, DrumHitFlags.OpenHat);
            if ((mask & DrumHitFlags.Rim) != 0) SpawnDrumVoice(layerIndex, layer, DrumHitFlags.Rim);
        }

        private void SpawnSynthVoice(int layerIndex, CompiledLayer layer, int midiNote, float gateSec, float chordAtten)
        {
            int slot = -1;
            ulong oldestAge = ulong.MaxValue;
            for (int i = 0; i < MaxSynthVoices; i++)
            {
                if (!_synthVoices[i].Active) { slot = i; break; }
                if (_synthVoices[i].Age < oldestAge) { oldestAge = _synthVoices[i].Age; slot = i; }
            }
            if (slot < 0) slot = 0;

            float freq = 440f * (float)Math.Pow(2.0, (midiNote - 69) / 12.0);
            ref SynthVoice v = ref _synthVoices[slot];
            v.Active = true;
            v.LayerIndex = layerIndex;
            v.Orbit = layer.Orbit;
            v.Waveform = layer.Waveform;
            v.FreqHz = freq;
            v.Phase0 = 0f;
            v.Phase1 = NextRand01();
            v.Phase2 = NextRand01();
            v.Phase3 = NextRand01();
            v.Phase4 = NextRand01();
            v.Gain = layer.Gain * chordAtten * 0.42f;

            v.EnvStage = 0;
            v.EnvValue = 0f;
            v.AttackRate = 1f / (Math.Max(0.002f, layer.Attack) * _sampleRate);
            v.DecayRate = 1f / (Math.Max(0.01f, layer.Decay) * _sampleRate);
            v.SustainLevel = layer.Sustain;
            v.ReleaseRate = 1f / (Math.Max(0.015f, layer.Release) * _sampleRate);
            v.GateSamplesRemaining = (int)(gateSec * _sampleRate);

            v.FollowsFlow = layer.FollowsFlowFilter;
            v.BaseLpfHz = layer.BaseLpfHz;
            v.LpfLfoMin = layer.LpfLfoMinHz;
            v.LpfLfoMax = layer.LpfLfoMaxHz;
            v.LpfLfoSlowBars = layer.LpfLfoSlowBars;
            v.LpfLfoIsSaw = layer.LpfLfoIsSaw;
            v.ResonanceQ = layer.ResonanceQ;
            v.HpfHz = layer.HpfHz;
            v.BpfHz = layer.BpfHz;
            v.SvLow = 0f;
            v.SvBand = 0f;
            v.HpfState = 0f;
            v.HpfPrevIn = 0f;

            v.Distort = layer.Distort;
            v.BitCrush = layer.BitCrush;
            v.CrushHold = 0f;
            v.CrushCounter = 0;
            v.DelayMix = layer.DelayMix;
            v.ReverbSend = layer.ReverbSend;
            v.StaticPan = layer.StaticPan;
            v.PanLfoSlowBars = layer.PanLfoSlowBars;
            v.Age = ++_voiceAgeCounter;
        }

        private void SpawnDrumVoice(int layerIndex, CompiledLayer layer, DrumHitFlags kind)
        {
            int slot = -1;
            ulong oldestAge = ulong.MaxValue;
            for (int i = 0; i < MaxDrumVoices; i++)
            {
                if (!_drumVoices[i].Active) { slot = i; break; }
                if (_drumVoices[i].Age < oldestAge) { oldestAge = _drumVoices[i].Age; slot = i; }
            }
            if (slot < 0) slot = 0;

            ref DrumVoice d = ref _drumVoices[slot];
            d.Active = true;
            d.LayerIndex = layerIndex;
            d.Kind = kind;
            d.TimeSec = 0f;
            d.Phase = 0f;
            d.Phase2 = 0f;
            d.Gain = layer.Gain * 0.55f;
            d.LpfHz = layer.BaseLpfHz;
            d.HpfHz = layer.HpfHz;
            d.BpfHz = layer.BpfHz;
            d.BpfLfoMin = layer.BpfLfoMinHz;
            d.BpfLfoMax = layer.BpfLfoMaxHz;
            d.BpfLfoSlowBars = layer.BpfLfoSlowBars;
            d.Distort = layer.Distort;
            d.BitCrush = layer.BitCrush;
            d.DelayMix = layer.DelayMix;
            d.ReverbSend = layer.ReverbSend;
            d.StaticPan = layer.StaticPan;
            d.PanLfoSlowBars = layer.PanLfoSlowBars;
            d.FilterLow = 0f;
            d.FilterBand = 0f;
            d.HpfState = 0f;
            d.HpfPrevIn = 0f;
            d.CrushHold = 0f;
            d.CrushCounter = 0;
            d.Age = ++_voiceAgeCounter;
        }

        private void RenderSynthVoice(ref SynthVoice v, float totalBarsF, float orbit2Duck,
            ref float dryL, ref float dryR, ref float delL, ref float delR, ref float revL, ref float revR)
        {
            // Advance ADSR envelope
            if (v.GateSamplesRemaining > 0)
            {
                v.GateSamplesRemaining--;
                if (v.GateSamplesRemaining == 0 && v.EnvStage < 3)
                    v.EnvStage = 3;
            }

            switch (v.EnvStage)
            {
                case 0: // Attack
                    v.EnvValue += v.AttackRate;
                    if (v.EnvValue >= 1f) { v.EnvValue = 1f; v.EnvStage = 1; }
                    break;
                case 1: // Decay
                    v.EnvValue -= v.DecayRate * (1f - v.SustainLevel);
                    if (v.EnvValue <= v.SustainLevel)
                    {
                        v.EnvValue = v.SustainLevel;
                        v.EnvStage = v.SustainLevel <= 0.001f ? 3 : 2;
                    }
                    break;
                case 2: // Sustain
                    break;
                default: // Release
                    v.EnvValue -= v.ReleaseRate;
                    if (v.EnvValue <= 0.0002f) { v.Active = false; return; }
                    break;
            }

            // Generate oscillator sample
            float sampleL = 0f, sampleR = 0f;
            float dt = v.FreqHz * _invSampleRate;

            if (v.Waveform == SynthWaveform.Sine)
            {
                v.Phase0 += dt;
                if (v.Phase0 >= 1f) v.Phase0 -= 1f;
                float s = (float)Math.Sin(v.Phase0 * TwoPi);
                sampleL = sampleR = s;
            }
            else if (v.Waveform == SynthWaveform.Triangle)
            {
                v.Phase0 += dt;
                if (v.Phase0 >= 1f) v.Phase0 -= 1f;
                float s = 4f * Math.Abs(v.Phase0 - 0.5f) - 1f;
                sampleL = sampleR = s;
            }
            else if (v.Waveform == SynthWaveform.Sawtooth)
            {
                v.Phase0 += dt;
                if (v.Phase0 >= 1f) v.Phase0 -= 1f;
                float s = PolyBlepSaw(v.Phase0, dt);
                sampleL = sampleR = s;
            }
            else // Supersaw (5 detuned polyBLEP saws with subtle stereo spread)
            {
                v.Phase0 += dt * (1f + SupersawDetune[0]); if (v.Phase0 >= 1f) v.Phase0 -= 1f;
                v.Phase1 += dt * (1f + SupersawDetune[1]); if (v.Phase1 >= 1f) v.Phase1 -= 1f;
                v.Phase2 += dt * (1f + SupersawDetune[2]); if (v.Phase2 >= 1f) v.Phase2 -= 1f;
                v.Phase3 += dt * (1f + SupersawDetune[3]); if (v.Phase3 >= 1f) v.Phase3 -= 1f;
                v.Phase4 += dt * (1f + SupersawDetune[4]); if (v.Phase4 >= 1f) v.Phase4 -= 1f;

                float s0 = PolyBlepSaw(v.Phase0, dt);
                float s1 = PolyBlepSaw(v.Phase1, dt);
                float s2 = PolyBlepSaw(v.Phase2, dt);
                float s3 = PolyBlepSaw(v.Phase3, dt);
                float s4 = PolyBlepSaw(v.Phase4, dt);

                sampleL = (s0 * 0.85f + s1 * 0.7f + s2 * 0.65f + s3 * 0.45f + s4 * 0.35f) * 0.36f;
                sampleR = (s0 * 0.35f + s1 * 0.45f + s2 * 0.65f + s3 * 0.7f + s4 * 0.85f) * 0.36f;
            }

            float mono = 0.5f * (sampleL + sampleR);
            float stereoDiff = 0.5f * (sampleL - sampleR);

            // Compute active filter cutoff (Flow slider OR LFO sweep OR static)
            float cutoff = v.FollowsFlow ? _smoothFlowCutoff : v.BaseLpfHz;
            if (v.LpfLfoSlowBars > 0.01f && v.LpfLfoMax > v.LpfLfoMin)
            {
                float cyc = (totalBarsF / v.LpfLfoSlowBars) % 1f;
                float lfo01 = v.LpfLfoIsSaw ? cyc : (0.5f + 0.5f * (float)Math.Sin(cyc * TwoPi));
                cutoff = v.LpfLfoMin + (v.LpfLfoMax - v.LpfLfoMin) * lfo01;
            }

            // Resonant SVF Low-Pass (or Band-Pass)
            if (cutoff < 15000f || v.BpfHz > 20f)
            {
                float fc = v.BpfHz > 20f ? v.BpfHz : cutoff;
                fc = Clamp(fc, 40f, _sampleRate * 0.24f);
                float f = 2f * (float)Math.Sin(Math.PI * fc * _invSampleRate);
                float q = Clamp(1f / Math.Max(0.6f, v.ResonanceQ * 0.45f), 0.14f, 1.4f);

                float hp = mono - v.SvLow - q * v.SvBand;
                v.SvBand += f * hp;
                v.SvLow += f * v.SvBand;
                mono = v.BpfHz > 20f ? v.SvBand : v.SvLow;
            }

            // Optional High-Pass
            if (v.HpfHz > 20f)
            {
                float rc = 1f / (TwoPi * v.HpfHz);
                float a = rc / (rc + _invSampleRate);
                v.HpfState = a * (v.HpfState + mono - v.HpfPrevIn);
                v.HpfPrevIn = mono;
                mono = v.HpfState;
            }

            // Soft overdrive
            if (v.Distort > 0.01f)
            {
                float drive = 1f + v.Distort * 7.5f;
                mono = (float)Math.Tanh(mono * drive);
            }

            // Optional bitcrush
            if (v.BitCrush > 0.5f)
            {
                int holdSamples = Math.Max(1, (int)(10f - v.BitCrush));
                if (v.CrushCounter <= 0)
                {
                    float levels = (float)Math.Pow(2.0, Math.Max(2f, v.BitCrush));
                    v.CrushHold = (float)Math.Round(mono * levels) / levels;
                    v.CrushCounter = holdSamples;
                }
                v.CrushCounter--;
                mono = v.CrushHold;
            }

            // Apply envelope, layer fade, and Orbit 2 sidechain ducking
            float layerFade = v.LayerIndex < _layerGainSmooth.Length ? _layerGainSmooth[v.LayerIndex] : 1f;
            float amp = v.EnvValue * v.Gain * layerFade;
            if (v.Orbit == 2) amp *= orbit2Duck;

            float pan = v.StaticPan;
            if (v.PanLfoSlowBars > 0.01f)
                pan = (float)Math.Sin((totalBarsF / v.PanLfoSlowBars) * TwoPi) * 0.7f;

            float panL = (float)Math.Cos((pan + 1f) * 0.78539816f);
            float panR = (float)Math.Sin((pan + 1f) * 0.78539816f);

            float outL = (mono + stereoDiff * 0.35f) * amp * panL;
            float outR = (mono - stereoDiff * 0.35f) * amp * panR;

            dryL += outL;
            dryR += outR;
            if (v.DelayMix > 0.01f)
            {
                delL += outL * v.DelayMix;
                delR += outR * v.DelayMix;
            }
            if (v.ReverbSend > 0.01f)
            {
                revL += outL * v.ReverbSend;
                revR += outR * v.ReverbSend;
            }
        }

        private void RenderDrumVoice(ref DrumVoice d, float totalBarsF,
            ref float dryL, ref float dryR, ref float delL, ref float delR, ref float revL, ref float revR)
        {
            float t = d.TimeSec;
            d.TimeSec += _invSampleRate;
            float s = 0f;

            switch (d.Kind)
            {
                case DrumHitFlags.Kick:
                    {
                        if (t > 0.36f) { d.Active = false; return; }
                        float pitchEnv = (float)Math.Exp(-t * 36f);
                        float freq = 44f + 135f * pitchEnv;
                        d.Phase += freq * _invSampleRate;
                        if (d.Phase >= 1f) d.Phase -= 1f;
                        float ampEnv = (float)Math.Exp(-t * 10.5f);
                        float click = (t < 0.005f) ? (1f - t / 0.005f) * 0.45f : 0f;
                        s = ((float)Math.Sin(d.Phase * TwoPi) * ampEnv + click) * 1.15f;
                        break;
                    }
                case DrumHitFlags.Snare:
                    {
                        if (t > 0.24f) { d.Active = false; return; }
                        float toneEnv = (float)Math.Exp(-t * 28f);
                        float freq = 155f + 75f * (float)Math.Exp(-t * 45f);
                        d.Phase += freq * _invSampleRate;
                        if (d.Phase >= 1f) d.Phase -= 1f;
                        float body = (float)Math.Sin(d.Phase * TwoPi) * toneEnv * 0.55f;
                        float noise = NextNoise() * (float)Math.Exp(-t * 15f) * 0.72f;
                        s = body + noise;
                        break;
                    }
                case DrumHitFlags.Clap:
                    {
                        if (t > 0.26f) { d.Active = false; return; }
                        float burst = 0f;
                        if (t < 0.011f) burst = 1f - t / 0.011f;
                        else if (t >= 0.013f && t < 0.024f) burst = 1f - (t - 0.013f) / 0.011f;
                        else if (t >= 0.026f && t < 0.038f) burst = 1f - (t - 0.026f) / 0.012f;
                        float tail = t >= 0.025f ? (float)Math.Exp(-(t - 0.025f) * 14f) * 0.75f : 0f;
                        s = NextNoise() * (burst * 0.85f + tail) * 0.85f;
                        break;
                    }
                case DrumHitFlags.ClosedHat:
                    {
                        if (t > 0.065f) { d.Active = false; return; }
                        float env = (float)Math.Exp(-t * 62f);
                        d.Phase += 3240f * _invSampleRate; if (d.Phase >= 1f) d.Phase -= 1f;
                        d.Phase2 += 4870f * _invSampleRate; if (d.Phase2 >= 1f) d.Phase2 -= 1f;
                        float metal = ((d.Phase < 0.5f ? 1f : -1f) * (d.Phase2 < 0.5f ? 1f : -1f)) * 0.35f;
                        s = (NextNoise() * 0.65f + metal) * env * 0.6f;
                        break;
                    }
                case DrumHitFlags.OpenHat:
                    {
                        if (t > 0.28f) { d.Active = false; return; }
                        float env = (float)Math.Exp(-t * 13f);
                        d.Phase += 3180f * _invSampleRate; if (d.Phase >= 1f) d.Phase -= 1f;
                        d.Phase2 += 4920f * _invSampleRate; if (d.Phase2 >= 1f) d.Phase2 -= 1f;
                        float metal = ((d.Phase < 0.5f ? 1f : -1f) * (d.Phase2 < 0.5f ? 1f : -1f)) * 0.35f;
                        s = (NextNoise() * 0.65f + metal) * env * 0.55f;
                        break;
                    }
                case DrumHitFlags.Rim:
                    {
                        if (t > 0.055f) { d.Active = false; return; }
                        float env = (float)Math.Exp(-t * 78f);
                        d.Phase += 1480f * _invSampleRate; if (d.Phase >= 1f) d.Phase -= 1f;
                        d.Phase2 += 620f * _invSampleRate; if (d.Phase2 >= 1f) d.Phase2 -= 1f;
                        s = ((float)Math.Sin(d.Phase * TwoPi) * 0.65f + (float)Math.Sin(d.Phase2 * TwoPi) * 0.35f + NextNoise() * 0.25f) * env;
                        break;
                    }
                default:
                    d.Active = false;
                    return;
            }

            // Optional BPF (static or sweeping — e.g., FAN.DRV sweeping wind-rush hats)
            float bpfFreq = d.BpfHz;
            if (d.BpfLfoSlowBars > 0.01f && d.BpfLfoMax > d.BpfLfoMin)
            {
                float cyc = (totalBarsF / d.BpfLfoSlowBars) % 1f;
                float lfo01 = 0.5f + 0.5f * (float)Math.Sin(cyc * TwoPi);
                bpfFreq = d.BpfLfoMin + (d.BpfLfoMax - d.BpfLfoMin) * lfo01;
            }

            if (bpfFreq > 40f || d.LpfHz < 14000f)
            {
                float fc = bpfFreq > 40f ? bpfFreq : d.LpfHz;
                fc = Clamp(fc, 60f, _sampleRate * 0.24f);
                float f = 2f * (float)Math.Sin(Math.PI * fc * _invSampleRate);
                float q = bpfFreq > 40f ? 0.35f : 0.9f;
                float hp = s - d.FilterLow - q * d.FilterBand;
                d.FilterBand += f * hp;
                d.FilterLow += f * d.FilterBand;
                s = bpfFreq > 40f ? d.FilterBand : d.FilterLow;
            }

            if (d.HpfHz > 40f)
            {
                float rc = 1f / (TwoPi * d.HpfHz);
                float a = rc / (rc + _invSampleRate);
                d.HpfState = a * (d.HpfState + s - d.HpfPrevIn);
                d.HpfPrevIn = s;
                s = d.HpfState;
            }

            if (d.Distort > 0.01f)
                s = (float)Math.Tanh(s * (1f + d.Distort * 5.5f));

            if (d.BitCrush > 0.5f)
            {
                int hold = Math.Max(1, (int)(9f - d.BitCrush));
                if (d.CrushCounter <= 0)
                {
                    float levels = (float)Math.Pow(2.0, Math.Max(2f, d.BitCrush));
                    d.CrushHold = (float)Math.Round(s * levels) / levels;
                    d.CrushCounter = hold;
                }
                d.CrushCounter--;
                s = d.CrushHold;
            }

            float layerFade = d.LayerIndex < _layerGainSmooth.Length ? _layerGainSmooth[d.LayerIndex] : 1f;
            float amp = d.Gain * layerFade;

            float pan = d.StaticPan;
            if (d.PanLfoSlowBars > 0.01f)
                pan = (float)Math.Sin((totalBarsF / d.PanLfoSlowBars) * TwoPi) * 0.7f;

            float panL = (float)Math.Cos((pan + 1f) * 0.78539816f);
            float panR = (float)Math.Sin((pan + 1f) * 0.78539816f);

            float outL = s * amp * panL;
            float outR = s * amp * panR;

            dryL += outL;
            dryR += outR;
            if (d.DelayMix > 0.01f)
            {
                delL += outL * d.DelayMix;
                delR += outR * d.DelayMix;
            }
            if (d.ReverbSend > 0.01f)
            {
                revL += outL * d.ReverbSend;
                revR += outR * d.ReverbSend;
            }
        }

        private float ProcessReverbChannel(float input, float[][] combs, int[] combIdx, float[] combDamp,
            float[][] aps, int[] apIdx)
        {
            float sum = 0f;
            const float feedback = 0.78f;
            const float damp = 0.25f;

            for (int i = 0; i < 4; i++)
            {
                float[] buf = combs[i];
                int idx = combIdx[i];
                float delayed = buf[idx];
                combDamp[i] = delayed * (1f - damp) + combDamp[i] * damp;
                buf[idx] = input + combDamp[i] * feedback;
                idx++;
                if (idx >= buf.Length) idx = 0;
                combIdx[i] = idx;
                sum += delayed;
            }

            float y = sum * 0.25f;
            for (int i = 0; i < 2; i++)
            {
                float[] buf = aps[i];
                int idx = apIdx[i];
                float delayed = buf[idx];
                float outVal = -y + delayed;
                buf[idx] = y + delayed * 0.5f;
                idx++;
                if (idx >= buf.Length) idx = 0;
                apIdx[i] = idx;
                y = outVal;
            }
            return y;
        }

        private static float PolyBlepSaw(float phase, float dt)
        {
            float raw = 2f * phase - 1f;
            if (phase < dt)
            {
                float t = phase / dt;
                raw -= (t + t - t * t - 1f);
            }
            else if (phase > 1f - dt)
            {
                float t = (phase - 1f) / dt;
                raw -= (t * t + t + t + 1f);
            }
            return raw;
        }

        private float NextNoise()
        {
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return (x / 2147483648f) - 1f;
        }

        private float NextRand01()
        {
            return (NextNoise() + 1f) * 0.5f;
        }

        private static float SoftLimit(float x)
        {
            if (x > 3f) return 1f;
            if (x < -3f) return -1f;
            return (float)Math.Tanh(x);
        }

        private static float ExpLerp(float a, float b, float t)
        {
            t = Clamp(t, 0f, 1f);
            if (a < 1f) a = 1f;
            if (b < 1f) b = 1f;
            return a * (float)Math.Pow(b / a, t);
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
