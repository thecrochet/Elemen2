using System.Collections;
using Elemento.Audio;
using Elemento.Cinematics;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// DemoEndCard: the end of the web demo (World 1 only). ONE in the hub.
//
// WHEN: the Earth lock opens -> its unlock shot plays to the end -> the game freezes -> (optional closing film) -> the card.
//   After that, rolling into the Earth portal shows the card again instead of a list of levels that are not in this build.
// WHERE: only in a web build (Only In Web Build). PC builds and the Editor play as before, unless "Test In Editor" is on.
//
// THE CLOSING FILM (choose later, nothing to code):
//   - Film          : a Code-Visual film. Used first.
//   - Web File Name : a video of Assets/StreamingAssets (example: TRAILER.mp4). Used when Film is empty.
//   - both empty    : only the card.
//   - Show Card off : only the film.
// If the film cannot play, the card shows anyway: the player is never stuck.
//
// Built by Elemento > Hub > Build Demo End Card. Every text, colour and place is on the prefab.
[DisallowMultipleComponent]
public class DemoEndCard : MonoBehaviour
{
    public enum AfterCard { BackToTheHub, TitleScreen }

    public static DemoEndCard Instance { get; private set; }

    [Header("When")]
    [Tooltip("The card shows once this lock has opened and its camera shot is over (Lock_Earth).")]
    public HubLock WaitFor;
    [Tooltip("On = the card only exists in a web build. Off = in every build (a PC demo).")]
    public bool OnlyInWebBuild = true;
    [Tooltip("EDITOR ONLY. On = Play mode behaves like the web demo. Also works with the HubUnlockDirector's 'Play Test Shot'.")]
    public bool TestInEditor = false;
    [Tooltip("Seconds on the open world, once the camera is back, before the screen goes dark. The game is already frozen.")]
    [Min(0f)] public float DelayAfterShot = 0.6f;
    [Tooltip("On = once the lock is open, a portal whose levels are not in this build shows the card instead of the level list.")]
    public bool ReplaceMissingWorlds = true;

    [Header("Closing film (optional, plays before the card)")]
    [Tooltip("A film made in Elemento > Cinematics > Code-Visual Studio.")]
    public CodeVisualAsset Film;
    [Tooltip("A video file inside Assets/StreamingAssets (example: TRAILER.mp4). Used when Film is empty.")]
    public string WebFileName = "";
    [Range(0f, 1f)] public float FilmVolume = 1f;
    [Tooltip("Seconds at the start of the film where the skip button does nothing.")]
    [Min(0f)] public float SkipLockTime = 1f;
    [Tooltip("The video cannot load, or freezes this long: the card shows without it.")]
    [Min(1f)] public float StuckTime = 5f;

    [Header("Card")]
    [Tooltip("Off = only the film.")]
    public bool ShowCard = true;
    [Tooltip("What the button of the card does.")]
    public AfterCard After = AfterCard.BackToTheHub;
    public string HubSceneName = "HUB";
    [Tooltip("{0} = the button.")]
    public string PromptText = "PRESS {0} TO RETURN TO THE HUB";
    public string KeyboardButton = "SPACE";
    public string GamepadButton = "A";
    [Tooltip("Seconds where the card ignores the buttons (a jump pressed at the wrong moment).")]
    [Min(0f)] public float InputLockTime = 0.6f;

    [Header("Timing (seconds)")]
    [Min(0.05f)] public float FadeTime = 0.6f;
    [Tooltip("The time each text takes to type itself.")]
    [Min(0.05f)] public float TypeTime = 0.6f;
    [Tooltip("The time the ball takes to roll from the first world to the second.")]
    [Min(0.05f)] public float RollTime = 1.5f;

    [Header("Look")]
    [Tooltip("How dark the hub is behind the card. 1 = black.")]
    [Range(0f, 1f)] public float BackdropAlpha = 0.88f;
    [Tooltip("The colour of the worlds that are still closed.")]
    public Color ClosedColor = new Color(0.42f, 0.46f, 0.54f, 0.5f);
    [Tooltip("The colour of a world the moment it lights up fades from white to its own colour in this time.")]
    [Min(0.05f)] public float LightUpTime = 0.5f;
    [Tooltip("Turns of the ball while it rolls.")]
    public float RollTurns = 1.5f;

    [Header("Links (made by the builder)")]
    public Canvas Canvas;
    public Image Backdrop;
    public CanvasGroup CardGroup;
    public TMP_Text TopLine;
    public TMP_Text Title;
    public TMP_Text Line;
    public TMP_Text Prompt;
    public TMP_Text SkipHint;
    [Tooltip("The line between the first two worlds. It fills behind the ball.")]
    public Image Trace;
    public MenuShapeGraphic Ball;
    [Tooltip("The 5 worlds, in order.")]
    public MenuShapeGraphic[] Worlds;
    public TMP_Text[] WorldNames;
    [Tooltip("The real colours of the first two worlds.")]
    public WorldData FirstWorld;
    public WorldData SecondWorld;

    private bool _running;
    private bool _frozen;
    private bool _releasing;
    private CabinetMenu[] _menus;
    private PauseMenu[] _pauses;
    private bool[] _menuWasOn;
    private bool[] _pauseWasOn;

    private float _cardTime;
    private bool _firstLit, _secondLit;
    private bool _promptGamepad;

    // the film
    private GameObject _filmObject;
    private RenderTexture _videoPicture;
    private bool _videoEnded, _videoFailed;

    private bool Active => Application.isEditor ? TestInEditor : (!OnlyInWebBuild || WebBuild.IsWeb);
    private bool HasFilm => Film != null || !string.IsNullOrEmpty(WebFileName);

    private void Awake()
    {
        Instance = this;
        if (Canvas != null) Canvas.enabled = false;
        if (Active && (WaitFor == null || Canvas == null || CardGroup == null))
            Debug.LogWarning("DemoEndCard: a link is missing. Run Elemento > Hub > Build Demo End Card.", this);
    }

    private void OnEnable()
    {
        if (WaitFor != null) WaitFor.Revealed += OnRevealed;
    }

    private void OnDisable()
    {
        if (WaitFor != null) WaitFor.Revealed -= OnRevealed;

        // never leave the game frozen
        StopAllCoroutines();
        RemoveFilm();
        if (Canvas != null) Canvas.enabled = false;
        Release();
        _running = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------
    // WHO ASKS FOR IT
    // ------------------------------------------------------------------
    // the light of the world comes on, in the middle of its shot
    private void OnRevealed(HubLock hubLock)
    {
        if (!Active || _running || Canvas == null || CardGroup == null) return;
        StartCoroutine(Run(true));
    }

    // HubPortal: true = the card takes this portal, the level list must not open
    public static bool TakesPortal(WorldData world, CC_ELEMENTO player)
    {
        DemoEndCard card = Instance;
        if (card == null || world == null || !card.isActiveAndEnabled) return false;
        if (!card.Active || !card.ReplaceMissingWorlds || card.Canvas == null || card.CardGroup == null) return false;
        if (card.WaitFor == null || !card.WaitFor.IsOpen) return false;
        if (Application.CanStreamedLevelBeLoaded(world.SceneName(0))) return false;
        if (card._running) return true;

        // the ball must not go on rolling when the card closes
        if (player != null && player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.BaseVelocity = Vector3.zero;

        card.StartCoroutine(card.Run(false));
        return true;
    }

    // ------------------------------------------------------------------
    // THE SEQUENCE
    // ------------------------------------------------------------------
    private IEnumerator Run(bool afterShot)
    {
        _running = true;

        if (afterShot)
        {
            // the cinematic plays to its end, the ball is back and alive
            HubUnlockDirector director = HubUnlockDirector.Instance;
            while (director != null && director.IsPlaying) yield return null;
            while (director != null && director.Player != null && director.Player.CurrentState == CharacterState.Dead) yield return null;
        }

        Freeze();
        if (afterShot) yield return Wait(DelayAfterShot);

        // the film plays after the cinematic. From the portal: only if there is no card to show.
        bool film = HasFilm && (afterShot || !ShowCard);
        CardGroup.alpha = 0f;
        SetBackdrop(0f);
        if (SkipHint != null) SkipHint.enabled = false;
        Canvas.enabled = true;

        if (film)
        {
            yield return FadeBackdrop(0f, 1f);
            yield return PlayFilm();
        }

        if (ShowCard)
        {
            yield return PlayCard(film ? 1f : 0f);
            if (After == AfterCard.TitleScreen)
            {
                // the hub loads again on its title frame, like SAVE & RETURN TO MENU. The screen stays dark until then.
                SaveFile.SaveNow();
                TitleScreen.RequestTitle(false);
                ElementoMusicEngine.LoadSceneWithFade(HubSceneName, true);
                yield break;
            }
        }

        // back to the hub
        float from = Backdrop.color.a;
        for (float t = 0f; t < 1f; t += Step(FadeTime * 0.5f))
        {
            SetBackdrop(Mathf.Lerp(from, 0f, t));
            CardGroup.alpha = Mathf.Min(CardGroup.alpha, 1f - t);
            yield return null;
        }
        Canvas.enabled = false;
        _releasing = true;   // time starts again at the end of the frame: the button of the card is not also a jump
    }

    private void LateUpdate()
    {
        if (!_releasing) return;
        _releasing = false;
        Release();
        _running = false;
    }

    // ------------------------------------------------------------------
    // THE CARD
    // ------------------------------------------------------------------
    // Fade -> top line -> title -> the ball rolls from the first world to the second -> line -> button
    private float TitleAt => FadeTime * 0.5f + TypeTime * 0.5f;
    private float RollAt => TitleAt + TypeTime;
    private float LineAt => RollAt + RollTime;
    private float CardLength => LineAt + TypeTime;

    private IEnumerator PlayCard(float backdropFrom)
    {
        _cardTime = 0f;
        _firstLit = _secondLit = false;
        WritePrompt();
        Prepare(TopLine);
        Prepare(Title);
        Prepare(Line);
        if (Prompt != null) Prompt.enabled = false;
        Sfx.Play(SfxType.PowerCardOpen);
        DrawCard(backdropFrom);
        yield return null;

        float open = 0f;
        while (true)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // a slow browser frame must not jump over the animation
            open += dt;
            _cardTime += dt;

            if (open > InputLockTime && ConfirmPressed())
            {
                if (_cardTime >= CardLength) break;
                _cardTime = CardLength;   // first press: the whole card at once
            }

            DrawCard(backdropFrom);
            yield return null;
        }

        Sfx.Play(SfxType.MenuConfirm);
    }

    private void DrawCard(float backdropFrom)
    {
        float t = _cardTime;
        float fade = Mathf.SmoothStep(0f, 1f, t / FadeTime);
        SetBackdrop(Mathf.Lerp(backdropFrom, BackdropAlpha, fade));
        CardGroup.alpha = fade;

        Type(TopLine, t - FadeTime * 0.5f);
        Type(Title, t - TitleAt);
        Type(Line, t - LineAt);

        DrawWorlds(t);

        if (Prompt == null) return;
        bool ready = t >= CardLength;
        Prompt.enabled = ready;
        if (!ready) return;
        if (_promptGamepad != ButtonPrompt.UsingGamepad) WritePrompt();
        float breath = GameSettings.Flashes ? 0.72f + 0.28f * Mathf.Cos((t - CardLength) * 3.5f) : 1f;
        Prompt.alpha = breath;
    }

    private void DrawWorlds(float t)
    {
        if (Worlds == null || Worlds.Length < 2 || Worlds[0] == null || Worlds[1] == null) return;

        Color first = FirstWorld != null ? FirstWorld.Color : new Color(1f, 0.45f, 0.25f);
        Color second = SecondWorld != null ? SecondWorld.Color : new Color(0.3f, 1f, 0.43f);
        first.a = second.a = 1f;

        float firstTime = t - TitleAt;
        float secondTime = t - LineAt;
        if (firstTime >= 0f && !_firstLit) { _firstLit = true; Sfx.Play(SfxType.CoreChipLight); }
        if (secondTime >= 0f && !_secondLit) { _secondLit = true; Sfx.Play(SfxType.CircuitComplete); }

        SetWorld(0, first, firstTime);
        SetWorld(1, second, secondTime);
        for (int i = 2; i < Worlds.Length; i++) SetWorld(i, ClosedColor, -1f);

        float roll = Mathf.SmoothStep(0f, 1f, (t - RollAt) / RollTime);
        if (Trace != null)
        {
            Trace.rectTransform.localScale = new Vector3(roll, 1f, 1f);
            Trace.color = Color.Lerp(first, second, roll);
        }

        if (Ball == null) return;
        RectTransform ball = Ball.rectTransform;
        float x = Mathf.Lerp(Worlds[0].rectTransform.anchoredPosition.x, Worlds[1].rectTransform.anchoredPosition.x, roll);
        ball.anchoredPosition = new Vector2(x, ball.anchoredPosition.y);
        ball.localRotation = Quaternion.Euler(0f, 0f, -360f * RollTurns * roll);
    }

    // time = seconds since this world lit up, below 0 = still closed
    private void SetWorld(int index, Color color, float time)
    {
        MenuShapeGraphic chip = Worlds[index];
        if (chip == null) return;

        bool lit = time >= 0f;
        Color shown = !lit ? ClosedColor
                    : GameSettings.Flashes ? Color.Lerp(Color.white, color, time / LightUpTime)
                    : Color.Lerp(ClosedColor, color, time / LightUpTime);
        float glow = lit ? 18f : 0f;
        if (chip.color != shown || !Mathf.Approximately(chip.GlowSize, glow)) chip.Set(shown, null, null, glow);

        if (WorldNames != null && index < WorldNames.Length && WorldNames[index] != null)
            WorldNames[index].color = shown;
    }

    private static void Prepare(TMP_Text text)
    {
        if (text == null) return;
        text.maxVisibleCharacters = 0;
        text.ForceMeshUpdate();
    }

    private void Type(TMP_Text text, float time)
    {
        if (text == null) return;
        int count = text.textInfo.characterCount;
        int visible = Mathf.Clamp(Mathf.CeilToInt(count * Mathf.Clamp01(time / TypeTime)), 0, count);
        if (visible != text.maxVisibleCharacters) text.maxVisibleCharacters = visible;
    }

    private void WritePrompt()
    {
        _promptGamepad = ButtonPrompt.UsingGamepad;
        if (Prompt != null) Prompt.text = PromptText.Replace("{0}", _promptGamepad ? GamepadButton : KeyboardButton);
    }

    private void SetBackdrop(float alpha)
    {
        if (Backdrop == null) return;
        Color color = Backdrop.color;
        color.a = alpha;
        Backdrop.color = color;
    }

    private IEnumerator FadeBackdrop(float from, float to)
    {
        for (float t = 0f; t < 1f; t += Step(FadeTime))
        {
            SetBackdrop(Mathf.Lerp(from, to, t));
            yield return null;
        }
        SetBackdrop(to);
    }

    private static float Step(float seconds) => Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(seconds, 0.01f);

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    // ------------------------------------------------------------------
    // THE FILM (the game is frozen: everything here runs on real time)
    // ------------------------------------------------------------------
    private IEnumerator PlayFilm()
    {
        ElementoMusicEngine music = ElementoMusicEngine.Instance;
        if (music != null) music.FadeTo(0f, 0.4f);

        // the picture: 16:9 in the middle, between the black and the card
        _filmObject = new GameObject("Film", typeof(RectTransform));
        _filmObject.transform.SetParent(Canvas.transform, false);
        _filmObject.transform.SetSiblingIndex(Backdrop.transform.GetSiblingIndex() + 1);
        RawImage picture = _filmObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        AspectRatioFitter fit = _filmObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;

        if (Film != null) yield return PlayCodeVisual(picture);
        else yield return PlayVideo(picture, fit);

        RemoveFilm();
        if (SkipHint != null) SkipHint.enabled = false;

        music = ElementoMusicEngine.Instance;
        if (music != null) music.FadeTo(1f, 1f);
    }

    private IEnumerator PlayCodeVisual(RawImage picture)
    {
        AudioSource voice = _filmObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.volume = FilmVolume;

        CodeVisualPlayer player = _filmObject.AddComponent<CodeVisualPlayer>();
        player.IgnorePause = true;
        player.Screen = picture;
        player.VoiceSource = voice;
        player.SoundVolume = FilmVolume;
        player.Play(Film, Film.VoiceOver);

        float time = 0f;
        while (player.IsPlaying && !Skipped(ref time)) yield return null;
        player.Stop();
    }

    private IEnumerator PlayVideo(RawImage picture, AspectRatioFitter fit)
    {
        _videoEnded = _videoFailed = false;
        picture.enabled = false;

        VideoPlayer video = _filmObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = false;
        video.waitForFirstFrame = true;
        video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;   // the game is frozen
        video.renderMode = VideoRenderMode.RenderTexture;
        video.audioOutputMode = VideoAudioOutputMode.Direct;           // the only one a browser knows
        video.source = VideoSource.Url;
        video.url = System.IO.Path.Combine(Application.streamingAssetsPath, WebFileName);
        video.loopPointReached += _ => _videoEnded = true;
        video.errorReceived += (_, message) =>
        {
            _videoFailed = true;
            Debug.LogWarning("DemoEndCard: the video cannot play, the card shows without it. " + message, this);
        };

        video.Prepare();
        float wait = 0f;
        while (!video.isPrepared && !_videoFailed && wait < StuckTime)
        {
            wait += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            yield return null;
        }
        if (!video.isPrepared || _videoFailed) yield break;

        int width = Mathf.Max(16, (int)video.width), height = Mathf.Max(16, (int)video.height);
        _videoPicture = new RenderTexture(width, height, 0) { name = "DemoEndVideo" };
        _videoPicture.Create();
        video.targetTexture = _videoPicture;
        picture.texture = _videoPicture;
        fit.aspectRatio = (float)width / height;

        // a video with Direct sound does not follow the volume option by itself
        float volume = FilmVolume * GameSettings.Master / GameSettings.MaxVolume;
        for (ushort i = 0; i < video.audioTrackCount; i++) video.SetDirectAudioVolume(i, volume);

        video.Play();

        long last = -1;
        float stuck = 0f, time = 0f;
        while (!_videoEnded && !_videoFailed && stuck < StuckTime && !Skipped(ref time))
        {
            if (video.frame != last)
            {
                last = video.frame;
                stuck = 0f;
                if (last >= 0) picture.enabled = true;   // never the empty picture before the first frame
            }
            else stuck += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            yield return null;
        }
        video.Stop();
    }

    private bool Skipped(ref float time)
    {
        time += Time.unscaledDeltaTime;
        if (time < SkipLockTime) return false;

        if (SkipHint != null && !SkipHint.enabled) SkipHint.enabled = true;

        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool skip = (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame))
                    || (pad != null && pad.startButton.wasPressedThisFrame);
        if (skip) Sfx.Play(SfxType.MenuConfirm);
        return skip;
    }

    private void RemoveFilm()
    {
        if (_filmObject != null) Destroy(_filmObject);
        _filmObject = null;

        if (_videoPicture == null) return;
        _videoPicture.Release();
        Destroy(_videoPicture);
        _videoPicture = null;
    }

    // ------------------------------------------------------------------
    // FREEZE AND BUTTONS (the same rules as the level list)
    // ------------------------------------------------------------------
    private static bool ConfirmPressed()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
        {
            ButtonPrompt.SetDevice(false);
            return true;
        }

        Gamepad pad = Gamepad.current;
        if (pad != null && pad.buttonSouth.wasPressedThisFrame)
        {
            ButtonPrompt.SetDevice(true);
            return true;
        }

        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    private void Freeze()
    {
        if (_frozen) return;
        _frozen = true;

        // the pause menus must not answer Esc / Start behind the card
        _menus = FindObjectsByType<CabinetMenu>(FindObjectsSortMode.None);
        _menuWasOn = new bool[_menus.Length];
        for (int i = 0; i < _menus.Length; i++) { _menuWasOn[i] = _menus[i].enabled; _menus[i].enabled = false; }
        _pauses = FindObjectsByType<PauseMenu>(FindObjectsSortMode.None);
        _pauseWasOn = new bool[_pauses.Length];
        for (int i = 0; i < _pauses.Length; i++) { _pauseWasOn[i] = _pauses[i].enabled; _pauses[i].enabled = false; }

        Time.timeScale = 0f;
    }

    private void Release()
    {
        if (!_frozen) return;
        _frozen = false;

        Time.timeScale = 1f;
        for (int i = 0; i < _menus.Length; i++) if (_menus[i] != null) _menus[i].enabled = _menuWasOn[i];
        for (int i = 0; i < _pauses.Length; i++) if (_pauses[i] != null) _pauses[i].enabled = _pauseWasOn[i];
    }

    // ------------------------------------------------------------------
    // TEST (Play mode)
    // ------------------------------------------------------------------
    [ContextMenu("Test: Film + Card")]
    private void TestAll() => Test(true);

    [ContextMenu("Test: Card Only")]
    private void TestCard() => Test(false);

    private void Test(bool film)
    {
        if (!Application.isPlaying || Canvas == null || CardGroup == null)
        {
            Debug.LogWarning("DemoEndCard: the test works in Play mode, once the card is built.", this);
            return;
        }
        if (!_running) StartCoroutine(Run(film));
    }
}
