using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Elemento.Audio
{
    /// <summary>
    /// Standalone Phase 1 real-time procedural music engine for Elemento.
    /// Drop onto LevelCore (or any scene GameObject), assign any imported MusicTrackAsset, and press Play.
    /// Zero GC allocations in Update() and OnAudioFilterRead(); safe for Pause Menu muffling (ignoreListenerPause = true).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ElementoMusicEngine : MonoBehaviour
    {
        public static ElementoMusicEngine Instance { get; private set; }

        [Header("Track")]
        public MusicTrackAsset Track;
        public bool PlayOnStart = true;
        [Range(0f, 1.5f)] public float MasterVolume = 0.8f;
        [Tooltip("On = the MUSIC option of the pause menu changes the volume.")]
        public bool FollowMusicOption = true;

        [Header("Reactive Momentum (Flow)")]
        [Tooltip("Optional player Transform. If left empty, auto-finds GameObject tagged 'Player' or named 'Player'.")]
        public Transform PlayerTransform;
        public float WalkSpeedRef = 11f;
        public float RunSpeedRef = 16f;
        public float FlowRiseRate = 1.6f;
        public float FlowDecayRate = 0.42f;
        public bool OverrideFlowManually = false;
        [Range(0f, 1f)] public float ManualFlowSlider = 0.5f;

        [Header("Pause & Death Wink")]
        public bool MuffleOnTimeScaleZero = true;
        public float PauseMuffleSpeed = 8f;
        public float DeathDipDuration = 0.22f;

        [Header("Beat Pulse & Rhythm Hooks (Phase 2 & 3 Ready)")]
        public bool BroadcastBeatPulseShader = true;
        public float BeatPulseDecay = 7.5f;

        [Header("Light on the beat (OnLayerHeard, OnBarHeard)")]
        [Tooltip("Extra wait in milliseconds. 0 = wired headphones / speakers. Bluetooth headphones are late: try 150.")]
        [Range(-50f, 300f)] public float ExtraLatencyMs = 0f;

        [Header("Live Runtime Readout (Read-Only)")]
        [SerializeField] private int _currentBar;
        [SerializeField] private int _currentBeat;
        [SerializeField] private float _effectiveBpm;
        [SerializeField, Range(0f, 1f)] private float _flowEnergy;
        [SerializeField, Range(0f, 1f)] private float _beatPulse;
        [SerializeField] private int _unlockedLayerCount;

        /// <summary>Fired on the main thread on every quarter-note beat: (barIndex, beatInBar 0..3).</summary>
        public event Action<int, int> OnBeat;

        /// <summary>Fired on the main thread when a layer starts a note or a drum hit: (layerIndex). At most once per layer per frame.</summary>
        public event Action<int> OnLayerHit;

        /// <summary>
        /// Like OnLayerHit, but on the frame where the hit comes OUT OF THE SPEAKERS (OnLayerHit comes earlier, when the sound is computed).
        /// (layerIndex, heardAt): heardAt is on the AudioClock.
        /// </summary>
        public event Action<int, double> OnLayerHeard;

        /// <summary>The first beat of a bar comes out of the speakers: (heardAt).</summary>
        public event Action<double> OnBarHeard;

        /// <summary>AudioSettings.dspTime, but smooth: the real one only moves once per audio block (21 ms).</summary>
        public double AudioClock => Time.realtimeSinceStartupAsDouble + _clockOffset;

        /// <summary>Seconds between "the sound is computed" and "the sound is heard".</summary>
        public double OutputLatency { get; private set; }

        public float FlowEnergy => _flowEnergy;
        public float BeatPulse => _beatPulse;
        public int CurrentBar => _currentBar;
        public int CurrentBeat => _currentBeat;
        public float EffectiveBpm => _effectiveBpm;

        private static readonly int BeatPulseShaderId = Shader.PropertyToID("_BeatPulse");

        private AudioSource _source;
        private AudioClip _silentCarrierClip;
        private ElementoSynthDsp _dsp;
        private ElementoSynthDsp.CompiledTrack _compiled;

        private Vector3 _lastPlayerPos;
        private bool _hasPlayerPos;
        private float _pauseMuffle;
        private float _deathDipTimer;
        private int _lastReportedBar = -1;
        private int _lastReportedBeat = -1;

        private float _fade = 1f;            // multiplies the volume (FadeTo)
        private float _fadeTarget = 1f;
        private float _fadeSpeed;
        private bool _carrying;              // true between CarryIntoNextScene() and the arrival in that scene
        private float _nextPlayerSearch;
        private double _clockOffset;         // dspTime minus the clock of the computer
        private bool _clockReady;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Music is already playing (carried from the last scene): give it our track, then leave.
                // Only this component goes: the object may hold other things.
                Instance.TakeOver(this);
                Destroy(this);
                return;
            }
            Instance = this;

            int sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate < 8000) sampleRate = 48000;
            _dsp = new ElementoSynthDsp(sampleRate);

            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.volume = 1f;
            _source.ignoreListenerPause = true; // Keep grooving muffled behind PauseMenu

            // Tiny silent carrier clip guarantees OnAudioFilterRead stays alive in Unity 6 even when paused
            _silentCarrierClip = AudioClip.Create("Elemento_MusicCarrier", 4096, 2, sampleRate, false);
            _source.clip = _silentCarrierClip;

            FindPlayerIfNeeded();
        }

        private void Start()
        {
            if (Track != null && PlayOnStart)
                LoadTrack(Track, true);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (_silentCarrierClip != null)
                Destroy(_silentCarrierClip);

            // a duplicate must not stop the beat light of the real engine
            if (Instance != this) return;

            Instance = null;
            if (BroadcastBeatPulseShader)
                Shader.SetGlobalFloat(BeatPulseShaderId, 0f);
        }

        /// <summary>Volume fade, on top of MasterVolume. 0 = silent, 1 = normal.</summary>
        public void FadeTo(float volume, float seconds)
        {
            _fadeTarget = Mathf.Max(0f, volume);
            if (seconds <= 0f) _fade = _fadeTarget;
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fade) / Mathf.Max(seconds, 0.01f);
        }

        /// <summary>True when the last FadeTo is finished.</summary>
        public bool FadeDone => Mathf.Approximately(_fade, _fadeTarget);

        /// <summary>
        /// The music keeps playing while the next scene loads, then belongs to that scene (it stops when that scene closes).
        /// Needs its own object: everything on this GameObject travels with it.
        /// </summary>
        public void CarryIntoNextScene()
        {
            if (_carrying) return;

            _carrying = true;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            _carrying = false;
            SceneManager.MoveGameObjectToScene(gameObject, scene);

            // the old player is gone
            PlayerTransform = null;
            _hasPlayerPos = false;
            FindPlayerIfNeeded();
        }

        // Another engine woke up while this one plays: continue with its track. The same track just keeps going.
        private void TakeOver(ElementoMusicEngine other)
        {
            MasterVolume = other.MasterVolume;
            if (other.Track != null && other.PlayOnStart && other.Track != Track)
                LoadTrack(other.Track, true);
        }

        /// <summary>Loads and starts a MusicTrackAsset with zero runtime audio-thread allocations.</summary>
        public void LoadTrack(MusicTrackAsset track, bool resetClock = true)
        {
            Track = track;
            if (track == null || _dsp == null) return;

            _compiled = ElementoSynthDsp.Compile(track);
            _dsp.ClearHits();
            MeasureLatency();
            _unlockedLayerCount = 0;

            int count = track.Layers != null ? track.Layers.Length : 0;
            bool[] initialActive = new bool[count];
            for (int i = 0; i < count; i++)
                initialActive[i] = track.Layers[i].StartActive;

            // Initialize flow energy to match the Strudel slider's default position
            float denom = Mathf.Max(1f, track.FlowCutoffMax - track.FlowCutoffMin);
            _flowEnergy = Mathf.Clamp01((track.FlowCutoffDefault - track.FlowCutoffMin) / denom);

            _dsp.SetTrack(_compiled, initialActive, resetClock);
            _dsp.MasterVolume = OutputVolume();
            _dsp.TargetFlowEnergy = _flowEnergy;
            _dsp.IsPlaying = true;

            if (!_source.isPlaying)
                _source.Play();
        }

        /// <summary>Unlocks the next locked Gate/Checkpoint layer cleanly on the next bar boundary.</summary>
        [ContextMenu("Test: Unlock Next Layer (Gate / Checkpoint)")]
        public void UnlockNextLayer()
        {
            if (Track == null || Track.Layers == null || _dsp == null) return;

            int count = Mathf.Min(Track.Layers.Length, ElementoSynthDsp.MaxTrackedLayers);
            int bestIdx = -1;
            int bestOrder = int.MaxValue;

            for (int i = 0; i < count; i++)
            {
                if (_dsp.IsLayerQueuedActive(i)) continue;
                MusicLayerData layer = Track.Layers[i];
                if (layer.Role == MusicLayerRole.Unlockable || !layer.StartActive)
                {
                    if (layer.UnlockOrder < bestOrder)
                    {
                        bestOrder = layer.UnlockOrder;
                        bestIdx = i;
                    }
                }
            }

            if (bestIdx >= 0)
            {
                _dsp.SetLayerActive(bestIdx, true, false);
                _unlockedLayerCount++;
            }
        }

        /// <summary>Activates or mutes ALL layers belonging to a Hub Quadrant (0=Fire, 1=Earth, 2=Air, 3=Water, 4=Core).</summary>
        public void SetQuadrantActive(int quadrantIndex, bool active, bool immediate = false)
        {
            if (Track == null || Track.Layers == null || _dsp == null) return;

            int count = Mathf.Min(Track.Layers.Length, ElementoSynthDsp.MaxTrackedLayers);
            for (int i = 0; i < count; i++)
            {
                MusicLayerData layer = Track.Layers[i];
                if (layer.Role == MusicLayerRole.HubQuadrant && layer.QuadrantIndex == quadrantIndex)
                    _dsp.SetLayerActive(i, active, immediate);
            }
        }

        /// <summary>Adds an immediate momentum burst (Dash, BouncePad, WallJump, BlockBreak, Orb).</summary>
        public void AddFlowBurst(float amount = 0.25f)
        {
            _flowEnergy = Mathf.Clamp01(_flowEnergy + amount);
        }

        /// <summary>Subtle 0.22s low-pass dip on death without ever breaking or restarting the beat.</summary>
        [ContextMenu("Test: Death Dip Wink")]
        public void TriggerDeathDip()
        {
            _deathDipTimer = DeathDipDuration;
        }

        [ContextMenu("Test: Add Flow Burst (+0.3)")]
        private void TestFlowBurst() => AddFlowBurst(0.3f);

        [ContextMenu("Test: Hub — Enable Fire Quadrant (0)")]
        private void TestQuad0() => SetQuadrantActive(0, true, false);

        [ContextMenu("Test: Hub — Enable Earth Quadrant (1)")]
        private void TestQuad1() => SetQuadrantActive(1, true, false);

        [ContextMenu("Test: Hub — Enable Air Quadrant (2)")]
        private void TestQuad2() => SetQuadrantActive(2, true, false);

        [ContextMenu("Test: Hub — Enable Water Quadrant (3)")]
        private void TestQuad3() => SetQuadrantActive(3, true, false);

        [ContextMenu("Test: Hub — Enable Core Quadrant (4)")]
        private void TestQuad4() => SetQuadrantActive(4, true, false);

        [ContextMenu("Test: Unlock All Layers Now")]
        public void UnlockAllLayersImmediate()
        {
            if (Track == null || Track.Layers == null || _dsp == null) return;
            int count = Mathf.Min(Track.Layers.Length, ElementoSynthDsp.MaxTrackedLayers);
            for (int i = 0; i < count; i++)
                _dsp.SetLayerActive(i, true, true);
        }

        [ContextMenu("Test: Reload Current Track")]
        private void TestReloadTrack() => LoadTrack(Track, true);

        private void Update()
        {
            if (_dsp == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) dt = 0.016f;

            // 1. Pause Menu Muffling (works while Time.timeScale == 0)
            bool isPaused = MuffleOnTimeScaleZero && Time.timeScale < 0.01f;
            float targetPause = isPaused ? 1f : 0f;
            _pauseMuffle = Mathf.MoveTowards(_pauseMuffle, targetPause, dt * PauseMuffleSpeed);

            // 2. Subtle Death Dip decay
            float deathDip = 0f;
            if (_deathDipTimer > 0f)
            {
                _deathDipTimer -= dt;
                if (_deathDipTimer < 0f) _deathDipTimer = 0f;
                deathDip = Mathf.Clamp01(_deathDipTimer / Mathf.Max(0.05f, DeathDipDuration));
            }

            // 3. Flow Energy from Player speed (or manual Inspector test slider)
            if (OverrideFlowManually)
            {
                _flowEnergy = ManualFlowSlider;
            }
            else if (!isPaused)
            {
                float speed = SamplePlayerSpeed(Time.deltaTime);
                float speedNorm = Mathf.Clamp01(speed / Mathf.Max(1f, RunSpeedRef));
                if (speedNorm > _flowEnergy)
                {
                    _flowEnergy = Mathf.MoveTowards(_flowEnergy, speedNorm, dt * FlowRiseRate);
                }
                else
                {
                    _flowEnergy = Mathf.MoveTowards(_flowEnergy, speedNorm, dt * FlowDecayRate);
                }
            }

            _fade = Mathf.MoveTowards(_fade, _fadeTarget, _fadeSpeed * dt);

            // Push thread-safe targets to DSP
            _dsp.MasterVolume = OutputVolume();
            _dsp.TargetFlowEnergy = _flowEnergy;
            _dsp.TargetPauseMuffle = _pauseMuffle;
            _dsp.TargetDeathDip = deathDip;

            // Pull telemetry from DSP
            _currentBar = _dsp.CurrentBarIndex;
            _currentBeat = _dsp.CurrentBeatInBar;
            _effectiveBpm = _dsp.EffectiveBpm;

            // Fire main-thread OnBeat event (for Phase 3 StompBlocks / FireJets)
            if (_currentBar != _lastReportedBar || _currentBeat != _lastReportedBeat)
            {
                _lastReportedBar = _currentBar;
                _lastReportedBeat = _currentBeat;
                OnBeat?.Invoke(_currentBar, _currentBeat);
            }

            // Per-layer hits. The counters are always emptied, so a late listener never gets old hits.
            int layers = _compiled != null ? Mathf.Min(_compiled.Layers.Length, ElementoSynthDsp.MaxTrackedLayers) : 0;
            for (int i = 0; i < layers; i++)
            {
                if (_dsp.ConsumeLayerHits(i) > 0)
                    OnLayerHit?.Invoke(i);
            }

            UpdateClock();
            SendHeardHits();

            // Kick-driven _BeatPulse for NeonGrid / NeonShape shaders
            int kicks = _dsp.ConsumeKickPulses();
            if (kicks > 0)
                _beatPulse = 1f;
            else
                _beatPulse = Mathf.MoveTowards(_beatPulse, 0f, dt * BeatPulseDecay);

            if (BroadcastBeatPulseShader)
                Shader.SetGlobalFloat(BeatPulseShaderId, _beatPulse);
        }

        // Unity computes the sound a few blocks ahead, and they wait in two lines before the speakers:
        //   the line of the sound engine, on average (number of blocks - 1.5), then the line of Windows, as long again.
        // Measured on the PC (Editor, 1024 x 4 blocks at 48 kHz): 138 ms. This formula gives 139 ms.
        private void MeasureLatency()
        {
            AudioSettings.GetDSPBufferSize(out int blockSize, out int blocks);
            OutputLatency = blockSize * Math.Max(blocks * 2 - 1.5, 0.5) / AudioSettings.outputSampleRate;
            _clockReady = false;
        }

        // dspTime jumps once per block and then stands still. Right after a jump it is exact, later it is too old:
        // so the biggest "dspTime - computer clock" is the true one. It is let down very slowly, in case the two clocks drift apart.
        private void UpdateClock()
        {
            double offset = AudioSettings.dspTime - Time.realtimeSinceStartupAsDouble;

            if (!_clockReady || Math.Abs(offset - _clockOffset) > 0.2)   // start, or the sound stopped for a moment
            {
                _clockOffset = offset;
                _clockReady = true;
                return;
            }

            _clockOffset = Math.Max(offset, _clockOffset - 0.001 * Time.unscaledDeltaTime);
        }

        // A frame computed now is on the screen about one frame later: each hit goes to the frame that is SHOWN closest to it.
        private void SendHeardHits()
        {
            double wait = OutputLatency + ExtraLatencyMs * 0.001;
            double limit = AudioClock + 1.5 * Math.Min(Time.unscaledDeltaTime, 0.034f);

            while (_dsp.PeekHit(out int layer, out double time))
            {
                double heardAt = time + wait;
                if (heardAt > limit) return;   // not yet: look again next frame

                _dsp.RemoveHit();
                if (limit - heardAt > 0.25) continue;   // the game was frozen: too late for a light

                if (layer == ElementoSynthDsp.DownbeatLayer) OnBarHeard?.Invoke(heardAt);
                else OnLayerHeard?.Invoke(layer, heardAt);
            }
        }

        private float OutputVolume()
        {
            float option = FollowMusicOption ? (float)GameSettings.Music / GameSettings.MaxVolume : 1f;
            return MasterVolume * _fade * option;
        }

        private float SamplePlayerSpeed(float gameDt)
        {
            if (PlayerTransform == null)
            {
                // searching the scene is slow: try once per second, not every frame
                if (Time.unscaledTime >= _nextPlayerSearch)
                {
                    _nextPlayerSearch = Time.unscaledTime + 1f;
                    FindPlayerIfNeeded();
                }
                return 0f;
            }

            Vector3 pos = PlayerTransform.position;
            if (!_hasPlayerPos)
            {
                _lastPlayerPos = pos;
                _hasPlayerPos = true;
                return 0f;
            }

            float dist = Vector2.Distance(new Vector2(pos.x, pos.y), new Vector2(_lastPlayerPos.x, _lastPlayerPos.y));
            _lastPlayerPos = pos;

            // Ignore instant respawn teleports (> 6 units in a single frame)
            if (gameDt <= 0.0001f || dist > 6f)
                return 0f;

            return dist / gameDt;
        }

        private void FindPlayerIfNeeded()
        {
            if (PlayerTransform != null) return;
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) { PlayerTransform = tagged.transform; return; }
            GameObject named = GameObject.Find("Player");
            if (named != null) PlayerTransform = named.transform;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_dsp != null)
                _dsp.ProcessBlock(data, channels, AudioSettings.dspTime);
        }
    }
}
