using Elemento.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Elemento.Cinematics
{
    // Plays a CodeVisualAsset (a film made of characters).
    //
    // THE VOICE IS THE CLOCK: while the voice plays, the picture follows its position, so they can never drift apart.
    // Without a voice (or when it ends before the film), the film counts its own seconds.
    //
    // WHERE IT SHOWS: Screen (a RawImage of the UI) and / or Surfaces (any Renderer: a quad, a wall, a boss).
    // The archive window and CutsceneVideo add and drive this component themselves.
    [DisallowMultipleComponent]
    public class CodeVisualPlayer : MonoBehaviour
    {
        public enum WhenVoiceIsLonger { LoopFilm, HoldLastPicture }

        [Header("Film")]
        public CodeVisualAsset Film;
        [Tooltip("Off = a script (archive, cutscene) starts it.")]
        public bool PlayOnStart = false;
        [Tooltip("On = starts again at the end, for ever (moving background, boss).")]
        public bool LoopForever = false;
        [Tooltip("On = keeps playing while the game is paused.")]
        public bool IgnorePause = false;

        [Header("Voice (optional)")]
        [Tooltip("Plays the voice. Empty = the film is silent.")]
        public AudioSource VoiceSource;
        public WhenVoiceIsLonger VoiceLonger = WhenVoiceIsLonger.LoopFilm;
        [Tooltip("How strongly the picture answers to the voice.")]
        [Range(0f, 12f)] public float VoicePulse = 5f;
        [Tooltip("How much brighter the picture gets on a loud word. 0 = only the light pulse of the HTML.")]
        [Range(0f, 2f)] public float VoiceLight = 0.8f;

        [Header("Sounds of the film (Ambience and Cues)")]
        [Range(0f, 1f)] public float SoundVolume = 1f;

        [Header("Where it shows")]
        public RawImage Screen;
        [Tooltip("Objects that show the film in the level.")]
        public Renderer[] Surfaces = new Renderer[0];
        [Tooltip("Name of the picture slot in the shader of the Surfaces.")]
        public string SurfaceTexture = "_BaseMap";
        [Tooltip("Size of the drawn picture. 1920 x 1080 is sharp at 240 columns. A far background can use 1280 x 720.")]
        public Vector2Int PictureSize = new Vector2Int(1920, 1080);

        public bool IsPlaying { get; private set; }
        // true when the film (and the voice) reached the end
        public bool Finished { get; private set; }
        public float CurrentTime { get; private set; }
        public Texture Picture => _picture;
        // for scripts: 0 = the film decides its number of columns. Above 0 = this number (40 to 240)
        public float LiveColumns { get; set; }

        private readonly CodeVisualRenderer _renderer = new CodeVisualRenderer();
        private readonly CodeVisualSound _sound = new CodeVisualSound();
        private readonly float[] _samples = new float[256];
        private GameObject _soundHost;
        private float _voiceLevel;
        private RenderTexture _picture;
        private MaterialPropertyBlock _block;
        private AudioClip _voice;
        private bool _voiceRunning;
        private float _pulse;
        private bool _warned;

        private void Start()
        {
            if (PlayOnStart && !IsPlaying) Play(Film, Film != null ? Film.VoiceOver : null);
        }

        // voice = null: no voice
        public void Play(CodeVisualAsset film, AudioClip voice)
        {
            Film = film;
            _voice = voice;
            CurrentTime = 0f;
            Finished = false;
            _pulse = 0f;
            _warned = false;
            IsPlaying = film != null && film.Duration > 0f;
            if (!IsPlaying) return;

            MakePicture();
            _voiceRunning = voice != null && VoiceSource != null;
            if (_voiceRunning)
            {
                VoiceSource.clip = voice;
                VoiceSource.loop = false;
                VoiceSource.time = 0f;
                VoiceSource.Play();
            }

            if (film.Ambience != null || (film.Cues != null && film.Cues.Length > 0))
            {
                if (_soundHost == null)
                {
                    _soundHost = new GameObject("FilmSounds");
                    _soundHost.transform.SetParent(transform, false);
                }
                _sound.Begin(_soundHost, film, 0f, SoundVolume, IgnorePause);
            }
            else _sound.Stop();
            DrawNow();
        }

        public void Stop()
        {
            if (_voiceRunning && VoiceSource != null) VoiceSource.Stop();
            _voiceRunning = false;
            IsPlaying = false;
            _sound.Stop();
        }

        private void Update()
        {
            float dt = IgnorePause ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime;
            if (!IsPlaying || Film == null)
            {
                _sound.FadeOut(dt);
                return;
            }

            if (_voiceRunning && VoiceSource != null)
            {
                if (VoiceSource.isPlaying)
                    CurrentTime = VoiceSource.timeSamples / (float)_voice.frequency;
                else if (IgnorePause || !AudioListener.pause)
                {
                    _voiceRunning = false;   // the voice ended: the film goes on alone if it is longer
                    CurrentTime = Mathf.Max(CurrentTime, _voice.length);
                }
            }
            else CurrentTime += dt;

            float length = Film.Duration;
            if (!_voiceRunning && CurrentTime >= length)
            {
                if (LoopForever) CurrentTime = Mathf.Repeat(CurrentTime, length);
                else
                {
                    IsPlaying = false;
                    Finished = true;
                    return;   // the last picture stays on the screen
                }
            }

            _renderer.PulseLight = _voiceRunning ? VoiceLight : 0f;
            ListenToVoice();
            UpdatePulse(dt);
            _sound.Follow(Film, PictureTime(out bool held), 0f, length, held, _voiceLevel, SoundVolume, dt);
            DrawNow();
        }

        // the moment of the film on the screen. held = waiting on the last picture for the end of the voice
        private float PictureTime(out bool held)
        {
            float length = Film.Duration;
            held = false;
            if (CurrentTime < length) return CurrentTime;
            if (LoopForever || VoiceLonger == WhenVoiceIsLonger.LoopFilm) return Mathf.Repeat(CurrentTime, length);
            held = true;
            return HoldTime(length);
        }

        private void DrawNow()
        {
            float at = PictureTime(out _);
            if (!_picture.IsCreated()) _picture.Create();
            _renderer.LiveColumns = LiveColumns;
            if (!_renderer.Draw(Film, at, _pulse, GameSettings.Flashes, _picture) && !_warned)
            {
                _warned = true;
                Debug.LogWarning("CodeVisualPlayer: '" + Film.name + "' cannot be drawn. Open it in Elemento > Cinematics > Code-Visual Studio and press Bake.", this);
            }
        }

        // the last picture BEFORE its fade out, so holding it never shows a black screen
        private float HoldTime(float length)
        {
            CodeVisualShot last = Film.Shots[Film.Shots.Length - 1];
            float fade = Mathf.Max(last.FadeOut, last.CutToBlackEnd ? 0.9f : 0f);
            return Mathf.Max(0f, length - Mathf.Min(fade, last.SafeDuration * 0.5f) - 0.02f);
        }

        private void ListenToVoice()
        {
            _voiceLevel = 0f;
            if (!_voiceRunning || VoiceSource == null) return;
            VoiceSource.GetOutputData(_samples, 0);
            float sum = 0f;
            for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
            _voiceLevel = Mathf.Sqrt(sum / _samples.Length);
        }

        private void UpdatePulse(float dt)
        {
            float target = 0f;
            CodeVisualAsset.ReactSource source = Film.ReactTo;
            ElementoMusicEngine music = ElementoMusicEngine.Instance;
            bool musicHeard = music != null && music.IsPlaying && !AudioListener.pause;

            if (source == CodeVisualAsset.ReactSource.Auto)
                source = _voice != null && VoiceSource != null ? CodeVisualAsset.ReactSource.Voice
                       : musicHeard ? CodeVisualAsset.ReactSource.Music
                       : CodeVisualAsset.ReactSource.FilmBpm;

            switch (source)
            {
                case CodeVisualAsset.ReactSource.Voice:
                    target = Mathf.Clamp01(_voiceLevel * VoicePulse);
                    // rises fast, falls slowly: it breathes with the words instead of trembling
                    _pulse = Mathf.MoveTowards(_pulse, target, dt * (target > _pulse ? 12f : 3f));
                    return;

                case CodeVisualAsset.ReactSource.Music:
                    if (musicHeard) target = Mathf.Max(music.BeatPulse, music.AudioSub);
                    break;

                case CodeVisualAsset.ReactSource.FilmBpm:
                    target = Mathf.Pow(1f - Mathf.Repeat(CurrentTime * Film.Bpm / 60f, 1f), 3.2f);
                    break;
            }
            _pulse = target;
        }

        private void MakePicture()
        {
            int width = Mathf.Max(64, PictureSize.x), height = Mathf.Max(36, PictureSize.y);
            if (_picture == null || _picture.width != width || _picture.height != height)
            {
                FreePicture();
                _picture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "CodeVisualPicture" };
                _picture.Create();
            }

            if (Screen != null) Screen.texture = _picture;
            if (Surfaces == null || Surfaces.Length == 0) return;

            if (_block == null) _block = new MaterialPropertyBlock();
            int id = Shader.PropertyToID(SurfaceTexture);
            for (int i = 0; i < Surfaces.Length; i++)
            {
                if (Surfaces[i] == null) continue;
                Surfaces[i].GetPropertyBlock(_block);
                _block.SetTexture(id, _picture);
                Surfaces[i].SetPropertyBlock(_block);
            }
        }

        private void FreePicture()
        {
            if (_picture == null) return;
            if (Screen != null && Screen.texture == _picture) Screen.texture = null;
            _picture.Release();
            Destroy(_picture);
            _picture = null;
        }

        private void OnDestroy()
        {
            _renderer.Dispose();
            FreePicture();
        }
    }
}
