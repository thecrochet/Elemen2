using Elemento.Cinematics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// The media page of the ARCHIVE: it opens when you choose a recovered Voice, Video or Image note
// (Text notes still use the reader page). Its title and its button names are written on the slate by the CabinetMenu.
//
//   Voice : live neon oscilloscope + the caption under it
//   Video : the Code-Visual film, its voice, a thin live waveform under it + the caption
//           (an old Video Clip still plays when the note has no Film)
//   Image : the picture (Sprite) + the caption
//
// The media plays as soon as the window opens. When it ends: A / Space / Enter (or a click on the media) replays it.
// B / Esc closes it (the CabinetMenu handles that). The game music fades out while voice or video plays,
// and comes back when the window closes.
//
// Everything runs on unscaled time: the game is frozen (Time.timeScale = 0) while the menu is open,
// and the menu pauses all sound (AudioListener.pause), so the Voice Source ignores that pause.
//
// SETUP: Elemento > UI > Pause Menu Slate (Sectors, Archive, Controls) draws it and fills these slots.
[DisallowMultipleComponent]
public class ArchiveMediaWindow : MonoBehaviour
{
    [Header("Parts (filled by the builder)")]
    public RectTransform Panel;
    public TMP_Text TitleText;
    public TMP_Text CaptionText;
    public TMP_Text StatusText;
    public RawImage VideoImage;
    public Image PictureImage;
    public OscilloscopeGraphic Oscilloscope;
    public Button CloseButton;

    // plays the voice notes AND the sound of the videos
    public AudioSource VoiceSource;
    public VideoPlayer VideoPlayer;

    [Header("Sound")]
    [Tooltip("Volume of voice notes and films, with their ambience and cues (the Master option is applied on top).")]
    [Range(0f, 1f)] public float VoiceVolume = 1f;

    [Tooltip("Music volume while a voice note or video plays. 0 = silent.")]
    [Range(0f, 1f)] public float MusicVolumeWhilePlaying = 0f;

    [Tooltip("Seconds the music takes to fade out, and to come back.")]
    [Min(0f)] public float MusicFadeTime = 0.6f;

    [Header("Code-Visual film")]
    [Tooltip("Height of the thin waveform under the film, in canvas pixels. 0 = no waveform, the film uses all the room.")]
    [Min(0f)] public float WaveformHeight = 64f;

    [Tooltip("Size of the drawn film. 1920 x 1080 is sharp at 240 columns.")]
    public Vector2Int FilmResolution = new Vector2Int(1920, 1080);

    [Tooltip("How strongly the picture answers to the voice (each shot also has its own Beat Reactivity).")]
    [Range(0f, 12f)] public float FilmVoicePulse = 5f;

    [Tooltip("How much brighter the film gets on a loud word. 0 = no extra light.")]
    [Range(0f, 2f)] public float FilmVoiceLight = 0.8f;

    [Header("Old video clips")]
    [Tooltip("Size of the picture the videos are drawn into. Match your Recorder export (1280 x 720).")]
    public Vector2Int VideoResolution = new Vector2Int(1280, 720);

    [Tooltip("Seconds to wait for a video to load before showing the error text.")]
    [Min(0.5f)] public float VideoLoadTimeout = 5f;

    [Header("Look")]
    [Tooltip("Seconds the window takes to open (it grows from a thin line, like an old screen).")]
    [Min(0f)] public float OpenTime = 0.15f;

    [Tooltip("PLAYING blinks this many times per second. 0 = no blink.")]
    [Min(0f)] public float BlinkSpeed = 1.5f;

    [Header("Texts")]
    public string PlayingText = "> PLAYING";
    public string LoadingText = "> LOADING...";
    public string EndedText = "A / SPACE : REPLAY      B / ESC : CLOSE";
    public string ImageText = "B / ESC : CLOSE";
    public string MissingText = "NO MEDIA IN THIS FILE YET";
    public string ErrorText = "FILE CORRUPTED: THE VIDEO CANNOT PLAY";

    public bool IsOpen { get; private set; }

    // the media ended: A / Space plays it again. Changed = it became true or false (the menu writes the button names again)
    public bool CanReplay => _state == State.Ended;
    public System.Action Changed;

    private enum State { Closed, Loading, Playing, Ended, Still }

    private State _state = State.Closed;
    private NoteLibrary.MediaType _type;
    private RenderTexture _videoTexture;
    private float _openAge;
    private float _loadAge;
    private bool _musicFaded;
    private System.Action _closeRequest;

    // the film player is added by this script, so the ElementoMenu prefab needs no change
    private CodeVisualPlayer _filmPlayer;
    private NoteLibrary.Note _note;
    private bool _isFilm;
    private Vector2 _videoHomePosition;
    private Vector2 _scopeHomePosition, _scopeHomeSize;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        if (VoiceSource != null)
        {
            VoiceSource.playOnAwake = false;
            VoiceSource.loop = false;
            VoiceSource.spatialBlend = 0f;
            VoiceSource.ignoreListenerPause = true;   // the menu pauses all sound, not this one
        }

        if (VideoPlayer != null)
        {
            VideoPlayer.playOnAwake = false;
            VideoPlayer.isLooping = false;
            VideoPlayer.source = VideoSource.VideoClip;
            VideoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;   // runs while the game is frozen
            VideoPlayer.renderMode = VideoRenderMode.RenderTexture;
            VideoPlayer.skipOnDrop = true;
            VideoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            VideoPlayer.controlledAudioTrackCount = 1;
            VideoPlayer.EnableAudioTrack(0, true);
            if (VoiceSource != null) VideoPlayer.SetTargetAudioSource(0, VoiceSource);

            VideoPlayer.prepareCompleted += OnVideoPrepared;
            VideoPlayer.loopPointReached += OnVideoEnded;
            VideoPlayer.errorReceived += OnVideoError;
        }

        if (Oscilloscope != null)
        {
            Oscilloscope.Source = VoiceSource;
            _scopeHomePosition = Oscilloscope.rectTransform.anchoredPosition;
            _scopeHomeSize = Oscilloscope.rectTransform.sizeDelta;
        }
        if (VideoImage != null) _videoHomePosition = VideoImage.rectTransform.anchoredPosition;

        _filmPlayer = GetComponent<CodeVisualPlayer>();
        if (_filmPlayer == null) _filmPlayer = gameObject.AddComponent<CodeVisualPlayer>();
        _filmPlayer.IgnorePause = true;      // the menu freezes the game
        _filmPlayer.LoopForever = false;
        _filmPlayer.VoiceSource = VoiceSource;
        _filmPlayer.Screen = VideoImage;

        if (VideoImage != null)
        {
            // a click on the media replays it (mouse players)
            EventTrigger trigger = VideoImage.gameObject.GetComponent<EventTrigger>();
            if (trigger == null) trigger = VideoImage.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => Replay());
            trigger.triggers.Add(entry);
        }

        if (CloseButton != null)
        {
            // mouse only: no gamepad navigation, so A never presses it by accident
            Navigation none = new Navigation { mode = Navigation.Mode.None };
            CloseButton.navigation = none;
            CloseButton.onClick.AddListener(() => _closeRequest?.Invoke());
        }

        if (VideoImage == null) Debug.LogWarning("ArchiveMediaWindow: Video Image is empty.", this);
        if (VoiceSource == null) Debug.LogWarning("ArchiveMediaWindow: Voice Source is empty, voice notes and video sound will be silent.", this);
    }

    private void OnDestroy()
    {
        if (VideoPlayer != null)
        {
            VideoPlayer.prepareCompleted -= OnVideoPrepared;
            VideoPlayer.loopPointReached -= OnVideoEnded;
            VideoPlayer.errorReceived -= OnVideoError;
        }

        RestoreMusic();

        if (_videoTexture != null)
        {
            _videoTexture.Release();
            Destroy(_videoTexture);
        }
    }

    // the menu colours (the CabinetMenu calls this)
    public void ApplyColors(Color text, Color screen)
    {
        if (Oscilloscope != null) Oscilloscope.color = text;
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    // onCloseRequest: what the [X] button does (the CabinetMenu goes back to the archive page)
    public void Open(int number, NoteLibrary.Note note, System.Action onCloseRequest)
    {
        _closeRequest = onCloseRequest;
        IsOpen = true;
        gameObject.SetActive(true);

        _note = note;
        _type = note != null ? note.Type : NoteLibrary.MediaType.Text;
        _isFilm = _type == NoteLibrary.MediaType.Video && note.Film != null;
        _openAge = 0f;
        if (Panel != null) Panel.localScale = new Vector3(1f, OpenTime > 0f ? 0.02f : 1f, 1f);

        if (TitleText != null)
            TitleText.text = "FILE_" + number.ToString("00") + NoteLibrary.Extension(_type)
                             + (note != null ? " : " + note.Title : "");

        if (CaptionText != null)
            CaptionText.text = note != null ? note.Caption : "";

        StopMedia();
        SetVisible(_type);
        PlaceParts();

        switch (_type)
        {
            case NoteLibrary.MediaType.Voice: StartVoice(note.Voice); break;
            case NoteLibrary.MediaType.Video:
                if (_isFilm) StartFilm();
                else StartVideo(note.Video);
                break;
            default: ShowPicture(note != null ? note.Picture : null); break;
        }
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        _state = State.Closed;
        StopMedia();
        RestoreMusic();
        gameObject.SetActive(false);
    }

    private void SetVisible(NoteLibrary.MediaType type)
    {
        if (Oscilloscope != null) Oscilloscope.gameObject.SetActive(type == NoteLibrary.MediaType.Voice || (_isFilm && WaveformHeight > 0f && FilmVoice() != null));

        // the video picture also catches the "click to replay", so it stays for voice (transparent) and video
        if (VideoImage != null)
        {
            VideoImage.gameObject.SetActive(type != NoteLibrary.MediaType.Image);
            VideoImage.color = type == NoteLibrary.MediaType.Video ? Color.white : Color.clear;
        }

        if (PictureImage != null) PictureImage.gameObject.SetActive(type == NoteLibrary.MediaType.Image);
    }

    // film: the picture on top, the thin waveform under it. Everything else: the places set by the builder.
    private void PlaceParts()
    {
        bool wave = Oscilloscope != null && Oscilloscope.gameObject.activeSelf && _isFilm;

        if (Oscilloscope != null && !wave)
        {
            Oscilloscope.rectTransform.anchoredPosition = _scopeHomePosition;
            Oscilloscope.rectTransform.sizeDelta = _scopeHomeSize;
        }
        if (VideoImage == null) return;
        VideoImage.rectTransform.anchoredPosition = _videoHomePosition;
        if (!_isFilm) return;

        RectTransform area = VideoImage.rectTransform.parent as RectTransform;
        if (area == null) return;
        Vector2 room = area.rect.size;
        float strip = wave ? Mathf.Min(WaveformHeight, room.y * 0.4f) : 0f;

        float height = Mathf.Min(room.y - strip, room.x * 9f / 16f);
        VideoImage.rectTransform.sizeDelta = new Vector2(height * 16f / 9f, height);
        VideoImage.rectTransform.anchoredPosition = _videoHomePosition + new Vector2(0f, strip * 0.5f);

        if (!wave) return;
        Oscilloscope.rectTransform.sizeDelta = new Vector2(height * 16f / 9f, strip - 8f);
        Oscilloscope.rectTransform.anchoredPosition = _videoHomePosition + new Vector2(0f, (strip - room.y) * 0.5f);
    }

    // ------------------------------------------------------------------
    // CODE-VISUAL FILM
    // ------------------------------------------------------------------
    // the voice of the note, or the one of the film
    private AudioClip FilmVoice()
    {
        if (_note == null || _note.Film == null) return null;
        return _note.Voice != null ? _note.Voice : _note.Film.VoiceOver;
    }

    private void StartFilm()
    {
        if (VideoImage == null)
        {
            SetStatus(State.Still, MissingText);
            return;
        }

        FadeMusicOut();
        PlayFilm();
    }

    private void PlayFilm()
    {
        if (VoiceSource != null) VoiceSource.volume = VoiceVolume;
        _filmPlayer.PictureSize = FilmResolution;
        _filmPlayer.SoundVolume = VoiceVolume;
        _filmPlayer.VoicePulse = FilmVoicePulse;
        _filmPlayer.VoiceLight = FilmVoiceLight;
        _filmPlayer.VoiceLonger = _note.WhenVoiceIsLonger;
        _filmPlayer.Play(_note.Film, FilmVoice());
        SetStatus(_filmPlayer.IsPlaying ? State.Playing : State.Still, _filmPlayer.IsPlaying ? PlayingText : MissingText);
    }

    // ------------------------------------------------------------------
    // VOICE
    // ------------------------------------------------------------------
    private void StartVoice(AudioClip clip)
    {
        if (clip == null || VoiceSource == null)
        {
            SetStatus(State.Still, MissingText);
            return;
        }

        VoiceSource.clip = clip;
        if (Oscilloscope != null) Oscilloscope.Clear();
        FadeMusicOut();
        PlayVoice();
    }

    private void PlayVoice()
    {
        VoiceSource.volume = VoiceVolume;
        VoiceSource.time = 0f;
        VoiceSource.Play();
        SetStatus(State.Playing, PlayingText);
    }

    // ------------------------------------------------------------------
    // VIDEO
    // ------------------------------------------------------------------
    private void StartVideo(VideoClip clip)
    {
        if (clip == null || VideoPlayer == null || VideoImage == null)
        {
            SetStatus(State.Still, MissingText);
            return;
        }

        MakeVideoTexture();
        ClearVideoTexture();
        FitVideo(clip);

        VideoPlayer.clip = clip;
        VideoPlayer.targetTexture = _videoTexture;
        VideoImage.texture = _videoTexture;
        if (VoiceSource != null) VoiceSource.volume = VoiceVolume;

        FadeMusicOut();
        _loadAge = 0f;
        SetStatus(State.Loading, LoadingText);
        VideoPlayer.Prepare();   // OnVideoPrepared starts it
    }

    private void OnVideoPrepared(VideoPlayer player)
    {
        if (!IsOpen || _type != NoteLibrary.MediaType.Video) return;

        player.Play();
        SetStatus(State.Playing, PlayingText);
    }

    private void OnVideoEnded(VideoPlayer player)
    {
        if (!IsOpen || _type != NoteLibrary.MediaType.Video) return;
        SetStatus(State.Ended, EndedText);
    }

    private void OnVideoError(VideoPlayer player, string message)
    {
        Debug.LogWarning("ArchiveMediaWindow: the video cannot play. " + message, this);
        if (IsOpen) SetStatus(State.Still, ErrorText);
    }

    private void MakeVideoTexture()
    {
        int width = Mathf.Max(16, VideoResolution.x);
        int height = Mathf.Max(16, VideoResolution.y);

        if (_videoTexture != null && _videoTexture.width == width && _videoTexture.height == height) return;

        if (_videoTexture != null)
        {
            _videoTexture.Release();
            Destroy(_videoTexture);
        }

        _videoTexture = new RenderTexture(width, height, 0) { name = "ArchiveVideo" };
        _videoTexture.Create();
    }

    // black, so the last frame of the previous video never flashes
    private void ClearVideoTexture()
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = _videoTexture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = previous;
    }

    // the video keeps its shape inside the media area
    private void FitVideo(VideoClip clip)
    {
        RectTransform area = VideoImage.rectTransform.parent as RectTransform;
        if (area == null || clip.width == 0 || clip.height == 0) return;

        Vector2 room = area.rect.size;
        float aspect = clip.width / (float)clip.height;
        Vector2 size = room.x / room.y > aspect ? new Vector2(room.y * aspect, room.y) : new Vector2(room.x, room.x / aspect);

        VideoImage.rectTransform.sizeDelta = size;
    }

    // ------------------------------------------------------------------
    // IMAGE
    // ------------------------------------------------------------------
    private void ShowPicture(Sprite picture)
    {
        if (PictureImage != null)
        {
            PictureImage.sprite = picture;
            PictureImage.preserveAspect = true;
            PictureImage.enabled = picture != null;
        }

        SetStatus(State.Still, picture != null ? ImageText : MissingText);
    }

    // ------------------------------------------------------------------
    // EVERY FRAME
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!IsOpen) return;

        float dt = Time.unscaledDeltaTime;

        // the window grows from a thin line
        if (Panel != null && _openAge < OpenTime)
        {
            _openAge += dt;
            float k = Mathf.Clamp01(_openAge / OpenTime);
            Panel.localScale = new Vector3(1f, Mathf.Lerp(0.02f, 1f, 1f - (1f - k) * (1f - k)), 1f);
        }

        switch (_state)
        {
            case State.Loading:
                _loadAge += Mathf.Min(dt, 0.1f);
                if (_loadAge > VideoLoadTimeout) SetStatus(State.Still, ErrorText);
                break;

            case State.Playing:
                if (StatusText != null)
                    StatusText.enabled = !GameSettings.Flashes || BlinkSpeed <= 0f
                                         || Mathf.Repeat(Time.unscaledTime * BlinkSpeed, 1f) < 0.6f;

                if (_type == NoteLibrary.MediaType.Voice && VoiceSource != null && !VoiceSource.isPlaying)
                    SetStatus(State.Ended, EndedText);

                if (_isFilm && _filmPlayer.Finished)
                    SetStatus(State.Ended, EndedText);
                break;

            case State.Ended:
                if (ReplayPressed()) Replay();
                break;
        }
    }

    private static bool ReplayPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;

        if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                                 || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;

        return pad != null && pad.buttonSouth.wasPressedThisFrame;
    }

    public void Replay()
    {
        if (!IsOpen || _state != State.Ended) return;

        if (_type == NoteLibrary.MediaType.Voice && VoiceSource != null && VoiceSource.clip != null)
        {
            PlayVoice();
        }
        else if (_isFilm)
        {
            PlayFilm();
        }
        else if (_type == NoteLibrary.MediaType.Video && VideoPlayer != null && VideoPlayer.clip != null)
        {
            VideoPlayer.time = 0;
            VideoPlayer.Play();
            SetStatus(State.Playing, PlayingText);
        }
    }

    private void SetStatus(State state, string text)
    {
        bool before = CanReplay;
        _state = state;
        if (CanReplay != before) Changed?.Invoke();

        if (StatusText == null) return;
        StatusText.text = text;
        StatusText.enabled = true;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private void StopMedia()
    {
        if (_filmPlayer != null) _filmPlayer.Stop();

        if (VoiceSource != null)
        {
            VoiceSource.Stop();
            VoiceSource.clip = null;
        }

        if (VideoPlayer != null && (VideoPlayer.isPlaying || VideoPlayer.isPrepared))
            VideoPlayer.Stop();

        if (Oscilloscope != null) Oscilloscope.Clear();
    }

    private void FadeMusicOut()
    {
        Elemento.Audio.ElementoMusicEngine music = Elemento.Audio.ElementoMusicEngine.Instance;
        if (music == null) return;

        music.FadeTo(MusicVolumeWhilePlaying, MusicFadeTime);
        _musicFaded = true;
    }

    private void RestoreMusic()
    {
        if (!_musicFaded) return;
        _musicFaded = false;

        Elemento.Audio.ElementoMusicEngine music = Elemento.Audio.ElementoMusicEngine.Instance;
        if (music != null) music.FadeTo(1f, MusicFadeTime);
    }
}
