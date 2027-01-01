using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Elemento.Audio
{
    /// <summary>
    /// Real-time procedural music engine for Elemento.
    /// Lives on the "Music" child of LevelCore (or its own "Music" object), plays the MusicTrackAsset in its Track field.
    /// Zero GC allocations in Update() and OnAudioFilterRead(); safe for Pause Menu muffling (ignoreListenerPause = true).
    /// Also sends _BeatPulse, _AudioSub, _AudioMid, _AudioHigh and _AudioVisualScale to every shader (for music-lit props).
    ///
    /// Changing scene: game scripts call ElementoMusicEngine.LoadSceneWithFade("W1_L02") instead of SceneManager.LoadScene.
    /// The music fades out for "Scene Fade Out Time" (0.15 s), then the scene loads: no click from a note cut in the middle.
    ///
    /// Web builds (browser): OnAudioFilterRead does not exist there. With "Web Music" = Live Synth, the same synth is computed
    /// in small pieces by WebMusicStreamer (Editor + Web only). PC builds never run any of that code: it is not even compiled in.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ElementoMusicEngine : MonoBehaviour
    {
        public static ElementoMusicEngine Instance { get; private set; }

        [Header("Track")]
        [Tooltip("The song of this scene. Empty = this engine stays silent (and steps aside if the scene has another engine with a track).")]
        public MusicTrackAsset Track;
        [Tooltip("Off = the music waits until a script starts it (the tutorial does this).")]
        public bool PlayOnStart = true;
        [Range(0f, 1.5f)] public float MasterVolume = 0.8f;
        [Tooltip("On = the MUSIC option of the pause/main menu changes the volume.")]
        public bool FollowMusicOption = true;

        [Header("Mix (on top of the reverb and delay of each layer)")]
        [Tooltip("1 = like the track. 0 = no reverb. 2 = double.")]
        [Range(0f, 2f)] public float ReverbMix = 1.0f;
        [Tooltip("1 = like the track. 0 = no echo. 2 = double.")]
        [Range(0f, 2f)] public float DelayMix = 1.0f;
        [Tooltip("How muffled the music is behind the pause menu. Lower = more muffled.")]
        [Range(80f, 2000f)] public float PauseCutoffHz = 260f;

        [Header("Reactive Momentum (Flow)")]
        [Tooltip("Optional player Transform. If left empty, auto-finds GameObject tagged 'Player' or named 'Player'.")]
        public Transform PlayerTransform;
        public float WalkSpeedRef = 11f;
        public float RunSpeedRef = 16f;
        public float FlowRiseRate = 1.6f;
        public float FlowDecayRate = 0.42f;
        public bool OverrideFlowManually = false;
        [Range(0f, 1f)] public float ManualFlowSlider = 0.5f;

        [Header("The music answers the game sounds (Sfx.Play)")]
        [Tooltip("Master switch. Off = none of the 4 reactions below.")]
        public bool ReactToSfx = true;
        [Tooltip("Dash, pads, wall jumps, broken blocks, orbs, gates: the sound opens up a little (flow burst).")]
        public bool FlowBurstOnMoves = true;
        [Tooltip("Death sound: the music dips for a blink (never restarts).")]
        public bool DeathDipOnDeath = true;
        [Tooltip("Gate, checkpoint and power-up sounds unlock the next locked layer.\nKeep OFF in scenes where a script or an event already unlocks layers (the tutorial).")]
        public bool UnlockLayerOnGates = false;
        [Tooltip("Stomp / ground-pound impacts: the synth plays a short accent in the key of the song.")]
        public bool AnswerHazardsInKey = true;

        [Header("Pause & Death Wink")]
        public bool MuffleOnTimeScaleZero = true;
        public float PauseMuffleSpeed = 8f;
        public float DeathDipDuration = 0.22f;

        [Header("Beat Pulse & Background Prop Glow")]
        public bool BroadcastBeatPulseShader = true;
        public float BeatPulseDecay = 7.5f;
        [Tooltip("How quickly _AudioSub / _AudioMid / _AudioHigh fall back toward 0 between notes.")]
        public float BandDecaySpeed = 6.0f;
        [Tooltip("Glow strength of music-lit props when the Flashes option is OFF (1 = same as ON).")]
        [Range(0f, 1f)] public float FlashesOffVisualScale = 0.28f;

        [Header("Scene change")]
        [Tooltip("Seconds the music fades out before LoadSceneWithFade loads the next scene. 0 = load at once (the click comes back).")]
        [Range(0f, 1f)] public float SceneFadeOutTime = 0.15f;

        [Header("Light on the beat (OnLayerHeard, OnBarHeard)")]
        [Tooltip("Extra wait in milliseconds. 0 = wired headphones / speakers. Bluetooth headphones are late: try 150.")]
        [Range(-50f, 300f)] public float ExtraLatencyMs = 0f;

        public enum WebMusicMode { LiveSynth, BakedClip }

        [Header("Web build only (browser). PC builds ignore this block.")]
        [Tooltip("Live Synth = the same synth as on PC, computed in small pieces: layers, Flow, death dip, stomp accents and note lights all work.\nBaked Clip = the old recording (WebGLFallbackClip of the track): nothing reacts.")]
        public WebMusicMode WebMusic = WebMusicMode.LiveSynth;
        [Tooltip("Length of each piece in milliseconds. Bigger = fewer seams between pieces.")]
        [Range(40f, 200f)] public float WebChunkMs = 80f;
        [Tooltip("Pieces computed in advance. More = safer against stutters, but the music reacts later.\nDelay = Web Chunk Ms x this (80 x 4 = 0.32 s).")]
        [Range(2, 8)] public int WebChunksAhead = 4;
        [Tooltip("EDITOR ONLY. On = Play Mode uses the web method, to hear the seams and see the cost before building.\nSet it BEFORE pressing Play. Never used in any build.")]
        public bool TestWebStreamingInEditor = false;

        [Header("Live Runtime Readout (Read-Only)")]
        [SerializeField] private int _currentBar;
        [SerializeField] private int _currentBeat;
        [SerializeField] private float _effectiveBpm;
        [SerializeField, Range(0f, 1f)] private float _flowEnergy;
        [SerializeField, Range(0f, 1f)] private float _beatPulse;
        [SerializeField, Range(0f, 1f)] private float _audioSub;
        [SerializeField, Range(0f, 1f)] private float _audioMid;
        [SerializeField, Range(0f, 1f)] private float _audioHigh;
        [SerializeField] private int _unlockedLayerCount;
        [Tooltip("Web method only: true when the music is computed in pieces.")]
        [SerializeField] private bool _webLiveSynth;
        [Tooltip("Web method only: milliseconds per frame spent computing the music. Under 2 is comfortable.")]
        [SerializeField] private float _webSynthMs;
        [Tooltip("Web method only: how many times the music ran dry (a gap was heard). Should stay 0 while playing.")]
        [SerializeField] private int _webGaps;

        /// <summary>Fired on the main thread on every quarter-note beat: (barIndex, beatInBar 0..3).</summary>
        public event Action<int, int> OnBeat;

        /// <summary>Fired on the main thread when a layer starts a note or a drum hit: (layerIndex). At most once per layer per frame.</summary>
        public event Action<int> OnLayerHit;

        /// <summary>
        /// Like OnLayerHit, but on the frame where the hit comes OUT OF THE SPEAKERS (OnLayerHit comes earlier, when the sound is computed).
        /// (layerIndex, heardAt): heardAt is on the AudioClock.
        /// Web builds: sent with Web Music = Live Synth. Not sent with Baked Clip (the recording has no notes to follow).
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
        public float AudioSub => _audioSub;
        public float AudioMid => _audioMid;
        public float AudioHigh => _audioHigh;
        public int CurrentBar => _currentBar;
        public int CurrentBeat => _currentBeat;
        public float EffectiveBpm => _effectiveBpm;

        /// <summary>Bar position with the fraction (3.5 = the middle of the 4th bar).</summary>
        public double CurrentBarPosition => _usingWebGlClip ? _webglBarPos : (_dsp != null ? _dsp.CurrentBarPositionFloat : 0.0);

        public bool IsPlaying => _usingWebGlClip ? (_source != null && _source.isPlaying) : (_dsp != null && _dsp.IsPlaying);

        private static readonly int BeatPulseShaderId = Shader.PropertyToID("_BeatPulse");
        private static readonly int AudioSubShaderId = Shader.PropertyToID("_AudioSub");
        private static readonly int AudioMidShaderId = Shader.PropertyToID("_AudioMid");
        private static readonly int AudioHighShaderId = Shader.PropertyToID("_AudioHigh");
        private static readonly int AudioVisualScaleShaderId = Shader.PropertyToID("_AudioVisualScale");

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

        private bool _switchingScene;        // a LoadSceneWithFade is running: ignore a second click

        // WebGL fallback (Unity WebGL does not run OnAudioFilterRead: the baked clip of the track plays instead)
        private bool _usingWebGlClip;
        private double _webglBarPos;
        private int _webglLastBeat = -1;

        // Web method (Live Synth in pieces). Always false in PC builds.
        private bool _webStreaming;
        private int _webKicks;
        private float _webSub;
        private float _webMid;
        private float _webHigh;
#if UNITY_EDITOR || UNITY_WEBGL
        private WebMusicStreamer _streamer;
#endif

        private void Awake()
        {
            // An empty engine steps aside when the scene already has an engine with a track.
            // Example: the tutorial has its own "Music" object AND the one inside LevelCore: only the tutorial one plays.
            if (Track == null && OtherEngineHasTrack())
            {
                Destroy(this);
                return;
            }

            if (Instance != null && Instance != this)
            {
                // Music is already playing (carried from the last scene): give it our track, then leave.
                // Only this component goes: the object may hold other things.
                Instance.TakeOver(this);
                Destroy(this);
                return;
            }
            Instance = this;

            // The old music script must not fight over the volume of the same AudioSource
            MusicVolume oldScript = GetComponent<MusicVolume>();
            if (oldScript != null && oldScript.enabled)
            {
                oldScript.enabled = false;
                Debug.LogWarning($"[Music] '{name}' still has the old MusicVolume script: it is switched off. Remove it from the object.", this);
            }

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

#if UNITY_WEBGL && !UNITY_EDITOR
            _webStreaming = WebMusic == WebMusicMode.LiveSynth;
#elif UNITY_EDITOR
            _webStreaming = TestWebStreamingInEditor;
#endif
#if UNITY_EDITOR || UNITY_WEBGL
            if (_webStreaming)
            {
                _streamer = new WebMusicStreamer(_dsp, transform, sampleRate, WebChunkMs, WebChunksAhead);
#if UNITY_EDITOR
                Debug.Log("[Music] Test Web Streaming In Editor is ON: the music is computed in pieces, like in the browser.", this);
#endif
            }
#endif
            _webLiveSynth = _webStreaming;
            WebBuild.KeepAudioClock = _webStreaming;   // the menus then pause the world's sounds without freezing the audio clock

            FindPlayerIfNeeded();
        }

        // true when another engine in the loaded scenes has a track (only used when this one has none)
        private bool OtherEngineHasTrack()
        {
            ElementoMusicEngine[] all = FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != this && all[i].Track != null)
                    return true;
            }
            return false;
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

#if UNITY_EDITOR || UNITY_WEBGL
            if (_streamer != null)
            {
                _streamer.Dispose();
                _streamer = null;
            }
#endif

            // a duplicate must not stop the beat light of the real engine
            if (Instance != this) return;

            Instance = null;
            WebBuild.KeepAudioClock = false;
            if (BroadcastBeatPulseShader)
            {
                Shader.SetGlobalFloat(BeatPulseShaderId, 0f);
                Shader.SetGlobalFloat(AudioSubShaderId, 0f);
                Shader.SetGlobalFloat(AudioMidShaderId, 0f);
                Shader.SetGlobalFloat(AudioHighShaderId, 0f);
                Shader.SetGlobalFloat(AudioVisualScaleShaderId, 1f);
            }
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

        // ---------------------------------------------------------------- scene change with a fade

        /// <summary>
        /// Use instead of SceneManager.LoadScene: the music fades out (Scene Fade Out Time), then the scene loads.
        /// unpause = true: Time.timeScale = 1 and the world's sounds unpaused (WebBuild.PauseWorldAudio) right before the load
        /// (for pause-menu buttons: the game stays frozen during the short fade, so the ball cannot move).
        /// No music playing = the scene loads at once.
        /// </summary>
        public static void LoadSceneWithFade(string sceneName, bool unpause = false)
        {
            SwitchScene(sceneName, -1, unpause);
        }

        /// <summary>Same, with a Build Settings index.</summary>
        public static void LoadSceneWithFade(int buildIndex, bool unpause = false)
        {
            SwitchScene(null, buildIndex, unpause);
        }

        private static void SwitchScene(string sceneName, int buildIndex, bool unpause)
        {
            ElementoMusicEngine music = Instance;
            bool canFade = music != null && music.isActiveAndEnabled && !music._carrying && music.IsPlaying && music.SceneFadeOutTime > 0f;

            if (!canFade)
            {
                LoadNow(sceneName, buildIndex, unpause);
                return;
            }
            if (music._switchingScene) return;   // a second click while fading

            music._switchingScene = true;
            music.StartCoroutine(music.FadeThenLoad(sceneName, buildIndex, unpause));
        }

        private IEnumerator FadeThenLoad(string sceneName, int buildIndex, bool unpause)
        {
            FadeTo(0f, SceneFadeOutTime);

            // real time: works while the game is paused (timeScale 0). +0.05 s: the synth smooths its volume a little behind.
            float wait = SceneFadeOutTime + 0.05f;
            for (float t = 0f; t < wait; t += Time.unscaledDeltaTime)
                yield return null;

            LoadNow(sceneName, buildIndex, unpause);
        }

        private static void LoadNow(string sceneName, int buildIndex, bool unpause)
        {
            if (unpause)
            {
                Time.timeScale = 1f;
                WebBuild.PauseWorldAudio(false);
            }
            if (sceneName != null) SceneManager.LoadScene(sceneName);
            else SceneManager.LoadScene(buildIndex);
        }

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
        // An engine with no track changes nothing (it is only the spare one inside LevelCore).
        private void TakeOver(ElementoMusicEngine other)
        {
            if (other.Track == null) return;

            MasterVolume = other.MasterVolume;
            ReverbMix = other.ReverbMix;
            DelayMix = other.DelayMix;
            PauseCutoffHz = other.PauseCutoffHz;
            if (other.PlayOnStart && other.Track != Track)
                LoadTrack(other.Track, true);
        }

        /// <summary>Loads and starts a MusicTrackAsset with zero runtime audio-thread allocations.</summary>
        public void LoadTrack(MusicTrackAsset track, bool resetClock = true)
        {
            LoadTrackInternal(track, resetClock, -1.0, false);
        }

        /// <summary>Switches tracks at the exact same bar position while keeping Flow Energy (for A/B Compare).</summary>
        public void LoadTrackSeamless(MusicTrackAsset track)
        {
            LoadTrackInternal(track, false, CurrentBarPosition, true);
        }

        private void LoadTrackInternal(MusicTrackAsset track, bool resetClock, double startBarPos, bool preserveFlow)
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
            if (!preserveFlow)
            {
                float denom = Mathf.Max(1f, track.FlowCutoffMax - track.FlowCutoffMin);
                _flowEnergy = Mathf.Clamp01((track.FlowCutoffDefault - track.FlowCutoffMin) / denom);
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            // Browser build, "Web Music" = Baked Clip: play the baked clip of the track (Audio Studio Mixer > Bake), if there is one
            if (!_webStreaming && track.WebGLFallbackClip != null)
            {
                _usingWebGlClip = true;
                _dsp.IsPlaying = false;
                _source.clip = track.WebGLFallbackClip;
                _source.loop = track.LoopTrack;
                _source.volume = OutputVolume();
                _webglBarPos = startBarPos >= 0.0 ? (startBarPos % Math.Max(1, track.TotalBars)) : 0.0;
                float secPerBar = 240f / Mathf.Max(40f, track.Bpm);
                _source.time = Mathf.Clamp((float)(_webglBarPos * secPerBar), 0f, Mathf.Max(0f, track.WebGLFallbackClip.length - 0.02f));
                _source.Play();
                return;
            }
#endif
            _usingWebGlClip = false;
            if (_source.clip != _silentCarrierClip)
                _source.clip = _silentCarrierClip;
            _source.volume = 1f;

            _dsp.SetTrack(_compiled, initialActive, resetClock, startBarPos);
            _dsp.MasterVolume = OutputVolume();
            _dsp.ReverbTrim = ReverbMix;
            _dsp.DelayTrim = DelayMix;
            _dsp.PauseCutoffHz = PauseCutoffHz;
            _dsp.TargetFlowEnergy = _flowEnergy;
            _dsp.IsPlaying = true;

#if UNITY_EDITOR || UNITY_WEBGL
            if (_webStreaming)
            {
                // The pieces play on their own AudioSources: the main one must stay silent (in the Editor it would run the synth twice).
                if (_source.isPlaying) _source.Stop();
                _streamer.Start(AudioSettings.dspTime);
                return;
            }
#endif
            if (!_source.isPlaying)
                _source.Play();
        }

        /// <summary>Stops the music (LoadTrack starts it again).</summary>
        public void StopPlayback()
        {
            if (_dsp != null)
            {
                _dsp.IsPlaying = false;
                _dsp.ClearVoices();
                _dsp.ClearHits();
            }
            if (_source != null && _source.isPlaying)
                _source.Stop();
#if UNITY_EDITOR || UNITY_WEBGL
            if (_streamer != null) _streamer.Stop();
#endif
        }

        /// <summary>Jumps to a bar (0 = the first bar). For testing in the Audio Studio Mixer.</summary>
        public void SeekToBar(double barPos)
        {
            if (Track == null) return;
            if (_usingWebGlClip && _source != null && _source.clip != null)
            {
                float secPerBar = 240f / Mathf.Max(40f, Track.Bpm);
                _webglBarPos = barPos % Mathf.Max(1, Track.TotalBars);
                _source.time = Mathf.Clamp((float)(_webglBarPos * secPerBar), 0f, Mathf.Max(0f, _source.clip.length - 0.02f));
            }
            else if (_dsp != null)
            {
                _dsp.RequestSeekBar(barPos);
                _dsp.ClearHits();   // the lights waiting for the old position must not fire
            }
        }

        /// <summary>Turns one layer on or off. immediate = now, otherwise on the next bar line.</summary>
        public void SetLayerActive(int layerIndex, bool active, bool immediate = true)
        {
            if (_dsp != null) _dsp.SetLayerActive(layerIndex, active, immediate);
        }

        /// <summary>True when the layer is on (or will be at the next bar line).</summary>
        public bool IsLayerActive(int layerIndex)
        {
            return _dsp != null && _dsp.IsLayerQueuedActive(layerIndex);
        }

        /// <summary>Called by Sfx.cs every time a game sound plays, so the music can answer it (see the "answers" switches).</summary>
        public void NotifySfx(SfxType type)
        {
            if (!ReactToSfx || _dsp == null) return;

            switch (type)
            {
                case SfxType.Dash:
                case SfxType.DashBoost:
                case SfxType.PadLaunch:
                case SfxType.WallJump:
                case SfxType.BlockBreak:
                case SfxType.TimeOrbCollect:
                case SfxType.RechargeUse:
                    if (FlowBurstOnMoves) AddFlowBurst(0.18f);
                    break;

                case SfxType.GateCross:
                case SfxType.Checkpoint:
                case SfxType.PowerUp:
                    if (FlowBurstOnMoves) AddFlowBurst(0.28f);
                    if (UnlockLayerOnGates) UnlockNextLayer();
                    break;

                case SfxType.Death:
                    if (DeathDipOnDeath) TriggerDeathDip();
                    break;

                case SfxType.StompImpact:
                case SfxType.GroundPoundImpact:
                    if (AnswerHazardsInKey) _dsp.RequestInKeyHazardAccent(0.8f);
                    break;
            }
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

        /// <summary>A short synth hit in the key of the song (what a stomp impact plays).</summary>
        [ContextMenu("Test: In-Key Hazard Accent (Stomp)")]
        public void TriggerInKeyHazardAccent()
        {
            if (_dsp != null) _dsp.RequestInKeyHazardAccent(0.85f);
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
                    _flowEnergy = Mathf.MoveTowards(_flowEnergy, speedNorm, dt * FlowRiseRate);
                else
                    _flowEnergy = Mathf.MoveTowards(_flowEnergy, speedNorm, dt * FlowDecayRate);
            }

            _fade = Mathf.MoveTowards(_fade, _fadeTarget, _fadeSpeed * dt);

            // Browser build with a baked clip: a simpler clock, see UpdateWebGlFallback
            if (_usingWebGlClip && Track != null)
            {
                UpdateWebGlFallback(dt);
                return;
            }

            // Push thread-safe targets to DSP
            _dsp.MasterVolume = OutputVolume();
            _dsp.ReverbTrim = ReverbMix;
            _dsp.DelayTrim = DelayMix;
            _dsp.PauseCutoffHz = PauseCutoffHz;
            _dsp.TargetFlowEnergy = _flowEnergy;
            _dsp.TargetPauseMuffle = _pauseMuffle;
            _dsp.TargetDeathDip = deathDip;

#if UNITY_EDITOR || UNITY_WEBGL
            if (_webStreaming)
            {
                // Web method: compute the next pieces now (with the values above), then read the pieces that started playing
                double now = AudioSettings.dspTime;
                _streamer.Pump(now);
                _streamer.ReadHeard(now, ref _currentBar, ref _currentBeat, ref _effectiveBpm, out _webKicks, out _webSub, out _webMid, out _webHigh);
                _webSynthMs = _streamer.AverageMs;
                _webGaps = _streamer.Gaps;
            }
            else
#endif
            {
                // Pull telemetry from DSP
                _currentBar = _dsp.CurrentBarIndex;
                _currentBeat = _dsp.CurrentBeatInBar;
                _effectiveBpm = _dsp.EffectiveBpm;
            }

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
            // (web method: the kicks and bands come from the pieces that START PLAYING now, not from the ones just computed)
            int kicks = _webStreaming ? _webKicks : _dsp.ConsumeKickPulses();
            if (kicks > 0)
                _beatPulse = 1f;
            else
                _beatPulse = Mathf.MoveTowards(_beatPulse, 0f, dt * BeatPulseDecay);

            // The 3 bands: jump up at once, fall back smoothly
            float bandDecay = dt * BandDecaySpeed;
            float subNow = _webStreaming ? _webSub : _dsp.AudioSubEnergy;
            float midNow = _webStreaming ? _webMid : _dsp.AudioMidEnergy;
            float highNow = _webStreaming ? _webHigh : _dsp.AudioHighEnergy;
            _audioSub = Mathf.Max(subNow, Mathf.MoveTowards(_audioSub, 0f, bandDecay));
            _audioMid = Mathf.Max(midNow, Mathf.MoveTowards(_audioMid, 0f, bandDecay));
            _audioHigh = Mathf.Max(highNow, Mathf.MoveTowards(_audioHigh, 0f, bandDecay));

            BroadcastShaderTelemetry();
        }

        // Browser build: no live synth, so the beat comes from the time of the clip, and the bands are faked on each beat
        private void UpdateWebGlFallback(float dt)
        {
            if (_source != null)
                _source.volume = OutputVolume() * (1f - _pauseMuffle * 0.45f);

            float effBpm = Track.Bpm;
            _effectiveBpm = effBpm;
            double secPerBar = 240.0 / Math.Max(40.0, effBpm);
            if (_source != null && _source.isPlaying)
                _webglBarPos = (_source.time / secPerBar) % Math.Max(1, Track.TotalBars);

            _currentBar = (int)Math.Floor(_webglBarPos) % Math.Max(1, Track.TotalBars);
            _currentBeat = Mathf.Clamp((int)Math.Floor((_webglBarPos - Math.Floor(_webglBarPos)) * 4.0), 0, 3);

            if (_currentBeat != _webglLastBeat)
            {
                _webglLastBeat = _currentBeat;
                _beatPulse = 1f;
                _audioSub = 0.85f;
                _audioMid = 0.55f + 0.3f * _flowEnergy;
                _audioHigh = 0.4f + 0.5f * _flowEnergy;
                OnBeat?.Invoke(_currentBar, _currentBeat);
                if (_currentBeat == 0) OnBarHeard?.Invoke(AudioClock);
            }
            else
            {
                _beatPulse = Mathf.MoveTowards(_beatPulse, 0f, dt * BeatPulseDecay);
                float d = dt * BandDecaySpeed;
                _audioSub = Mathf.MoveTowards(_audioSub, 0f, d);
                _audioMid = Mathf.MoveTowards(_audioMid, 0f, d);
                _audioHigh = Mathf.MoveTowards(_audioHigh, 0f, d);
            }

            BroadcastShaderTelemetry();
        }

        // Sends the music values to every shader. With the Flashes option OFF, the glow is scaled down.
        private void BroadcastShaderTelemetry()
        {
            if (!BroadcastBeatPulseShader) return;

            float visScale = GameSettings.Flashes ? 1f : FlashesOffVisualScale;
            Shader.SetGlobalFloat(BeatPulseShaderId, _beatPulse);
            Shader.SetGlobalFloat(AudioSubShaderId, _audioSub);
            Shader.SetGlobalFloat(AudioMidShaderId, _audioMid);
            Shader.SetGlobalFloat(AudioHighShaderId, _audioHigh);
            Shader.SetGlobalFloat(AudioVisualScaleShaderId, visScale);
        }

        // Unity computes the sound a few blocks ahead, and they wait in two lines before the speakers:
        //   the line of the sound engine, on average (number of blocks - 1.5), then the line of Windows, as long again.
        // Measured on the PC (Editor, 1024 x 4 blocks at 48 kHz): 138 ms. This formula gives 139 ms.
        private void MeasureLatency()
        {
            _clockReady = false;

            // Web method: each hit is already dated with the moment its piece plays (Extra Latency Ms still adds on top)
            if (_webStreaming)
            {
                OutputLatency = 0.0;
                return;
            }

            AudioSettings.GetDSPBufferSize(out int blockSize, out int blocks);
            OutputLatency = blockSize * Math.Max(blocks * 2 - 1.5, 0.5) / AudioSettings.outputSampleRate;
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
            if (_dsp != null && !_usingWebGlClip && !_webStreaming)
                _dsp.ProcessBlock(data, channels, AudioSettings.dspTime);
        }
    }
}