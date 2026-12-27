using System.Collections;
using Elemento.Cinematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// Plays one video full screen, then loads the next scene (the HUB by default).
// START (gamepad) or ESC (keyboard) skips it at any time.
// ONE per cutscene scene. Put it on the same object as the VideoPlayer.
//
// CODE-VISUAL FILM: put a film in the Film slot and it plays instead of the video, everywhere (desktop and web).
// It makes its own full-screen picture, nothing else to link.
//
// OLD VIDEOS, ONE COPY OF THE VIDEO: put the .mp4 in Assets/StreamingAssets, type its file name in "Web File Name",
// leave "Clip" empty. Works in the Editor, desktop and web builds.
// (Clip is only for desktop-only videos: a browser cannot play a VideoClip.)
[RequireComponent(typeof(VideoPlayer))]
public class CutsceneVideo : MonoBehaviour
{
    [Header("Code-Visual film")]
    [Tooltip("The film made in Elemento > Cinematics > Code-Visual Studio. When it is set, the video slots below are not used.")]
    public CodeVisualAsset Film;
    [Tooltip("When the Voice Over of the film is longer than the film: start the film again, or stay on its last picture.")]
    public CodeVisualPlayer.WhenVoiceIsLonger WhenVoiceIsLonger = CodeVisualPlayer.WhenVoiceIsLonger.LoopFilm;

    [Header("Old video (used when Film is empty)")]
    [Tooltip("Optional, desktop only. Leave empty to use the Web File Name everywhere.")]
    public VideoClip Clip;
    [Tooltip("The file name inside Assets/StreamingAssets (example: CINE_ENDING.mp4). Used on web always, and everywhere when Clip is empty.")]
    public string WebFileName = "";

    [Header("After the video")]
    [Tooltip("The scene loaded when the video ends or is skipped.")]
    public string NextSceneName = "HUB";
    [Tooltip("The HUB thinks you come back from this level, so the ball appears at that world's portal.\nExample: W1_L16_BOOS. Empty = the HUB uses its normal spawn.")]
    public string ArriveInHubAs = "W1_L16_BOOS";
    [Tooltip("Seconds of black after the last picture, before the next scene loads.")]
    [Min(0f)] public float HoldAtEnd = 0.3f;

    [Header("Skip")]
    [Tooltip("On = START / ESC skips the video.")]
    public bool CanSkip = true;
    [Tooltip("Optional: your own skip button. Empty = gamepad START and keyboard ESC.")]
    public InputActionReference SkipAction;
    [Tooltip("Seconds at the start where the skip button is ignored (so a press from the level does not skip at once).")]
    [Min(0f)] public float SkipLockTime = 0.5f;

    [Header("Only once")]
    [Tooltip("On = once the video has been seen (or skipped) one time, later wins go straight to the next scene.")]
    public bool PlayOnlyFirstTime = false;

    [Header("Safety")]
    [Tooltip("If the video cannot load or freezes this many seconds, the game goes on without it.")]
    [Min(1f)] public float StuckTime = 5f;

    private VideoPlayer _video;
    private CodeVisualPlayer _filmPlayer;
    private bool _leaving;
    private bool _ended;
    private bool _failed;
    private float _startTime;

    private string SeenKey => "CutsceneSeen_" + gameObject.scene.name;

    private void Awake()
    {
        _video = GetComponent<VideoPlayer>();
        _video.playOnAwake = false;
        _video.isLooping = false;
        _video.waitForFirstFrame = true;
    }

    private void Start()
    {
        _startTime = Time.unscaledTime;
        Time.timeScale = 1f;

        if (PlayOnlyFirstTime && SaveFile.GetInt(SeenKey, 0) == 1)
        {
            Leave();
            return;
        }

        StartCoroutine(Film != null ? PlayFilm() : Play());
    }

    private IEnumerator PlayFilm()
    {
        // a full-screen canvas: black, with the 16:9 picture in the middle
        GameObject canvasGo = new GameObject("FilmCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        Image black = Full("Black", canvasGo.transform).AddComponent<Image>();
        black.color = Color.black;
        RawImage picture = Full("Picture", canvasGo.transform).AddComponent<RawImage>();
        AspectRatioFitter fit = picture.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;

        AudioSource voice = canvasGo.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;

        _filmPlayer = canvasGo.AddComponent<CodeVisualPlayer>();
        _filmPlayer.Screen = picture;
        _filmPlayer.VoiceSource = voice;
        _filmPlayer.VoiceLonger = WhenVoiceIsLonger;
        _filmPlayer.Play(Film, Film.VoiceOver);

        while (_filmPlayer.IsPlaying) yield return null;

        for (float t = 0f; t < HoldAtEnd; t += Time.unscaledDeltaTime)
            yield return null;

        Leave();
    }

    private static GameObject Full(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return go;
    }

    private IEnumerator Play()
    {
        // pick the source: the StreamingAssets file when there is one (works on web AND desktop),
        // otherwise the Clip (desktop / Editor only, a browser cannot play a Clip)
        bool useFile = !string.IsNullOrEmpty(WebFileName);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
        if (Clip != null) useFile = false;
#endif
        if (useFile)
        {
            _video.source = VideoSource.Url;
            _video.url = System.IO.Path.Combine(Application.streamingAssetsPath, WebFileName);
        }
        else
        {
            if (Clip == null)
            {
                Debug.LogWarning("CutsceneVideo: no Clip and no Web File Name set, going to the next scene.", this);
                Leave();
                yield break;
            }
            _video.source = VideoSource.VideoClip;
            _video.clip = Clip;
        }

        _video.loopPointReached += _ => _ended = true;
        _video.errorReceived += (_, message) =>
        {
            _failed = true;
            Debug.LogWarning("CutsceneVideo: the video cannot play, going on without it. " + message, this);
        };

        // wait until the video is ready (a video is not "playing" while it loads)
        _video.Prepare();
        float wait = 0f;
        while (!_video.isPrepared && !_failed && wait < StuckTime)
        {
            wait += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            yield return null;
        }

        if (!_video.isPrepared || _failed)
        {
            Leave();
            yield break;
        }

        _video.Play();

        // wait for the last picture (or a freeze)
        long lastFrame = -1;
        float stuck = 0f;
        while (!_ended && !_failed && stuck < StuckTime)
        {
            if (_video.frame != lastFrame)
            {
                lastFrame = _video.frame;
                stuck = 0f;
            }
            else
            {
                stuck += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            }
            yield return null;
        }

        for (float t = 0f; t < HoldAtEnd; t += Time.unscaledDeltaTime)
            yield return null;

        Leave();
    }

    private void Update()
    {
        if (!CanSkip || _leaving) return;
        if (Time.unscaledTime - _startTime < SkipLockTime) return;

        if (SkipPressed())
        {
            Sfx.Play(SfxType.MenuConfirm);
            Leave();
        }
    }

    private bool SkipPressed()
    {
        if (SkipAction != null && SkipAction.action != null)
        {
            if (!SkipAction.action.enabled) SkipAction.action.Enable();
            return SkipAction.action.WasPressedThisFrame();
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) return true;

        Gamepad gamepad = Gamepad.current;
        return gamepad != null && gamepad.startButton.wasPressedThisFrame;
    }

    private void Leave()
    {
        if (_leaving) return;
        _leaving = true;

        StopAllCoroutines();
        if (_video != null) _video.Stop();
        if (_filmPlayer != null) _filmPlayer.Stop();

        SaveFile.SetInt(SeenKey, 1);
        SaveFile.Save();

        // the HUB places the ball at the world portal of this level, not at the normal spawn
        if (!string.IsNullOrEmpty(ArriveInHubAs))
            HubMemory.ReportNextLeaveAs(ArriveInHubAs);

        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(NextSceneName, true);
    }
}