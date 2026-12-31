using System;
using KinematicCharacterController;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The window of a secret portal, in the look of the race card (HubRaceCard) but dark violet. ONE in the hub, under HubUI.
// StarGate opens it when the ball rolls up to its portal:
//   not enough chips : ACCESS DENIED, the count, ROLLBACK
//   enough chips     : the name of the world, DESCEND (loads its first level) and ABORT
//   DESCEND, but the level is not in this build : DATA UNREADABLE, ROLLBACK. The ball is not touched.
//
// Built by Elemento > Hub > Build Secret Card. This script is on the canvas, which stays active: only the panel goes on and off.
// While it is open the game is frozen (Time.timeScale = 0) and the pause menu is off, as with the level list (LevelSelectTerminal).
// Whatever interrupts it (scene change, script disabled): the time, the menu and the ball are given back.
[DisallowMultipleComponent]
public class HubSecretCard : MonoBehaviour
{
    public static HubSecretCard Instance { get; private set; }

    [Header("Links (filled by the builder)")]
    public GameObject Panel;
    [Tooltip("The dark screen, its frame, corners and faint grid (the slate of the menus).")]
    public Image Slate;
    public TMP_Text AlertText;
    public TMP_Text TitleText;
    [Tooltip("The line under the title: INSUFFICIENT CHIPS, or the warning.")]
    public TMP_Text LineText;
    [Tooltip("The chip icon beside the count.")]
    public Graphic ChipIcon;
    public TMP_Text CountText;
    public TMP_Text KeysText;
    public HubRaceCard.Button[] Buttons = new HubRaceCard.Button[0];
    [Tooltip("The bright parts: they take the Window Color and keep their own transparency.")]
    public Graphic[] Tinted = new Graphic[0];
    [Tooltip("The dark parts (the two lines, the halo of a button): they take the Frame Color.")]
    public Graphic[] FrameParts = new Graphic[0];

    [Header("Words: not enough chips")]
    public string DeniedTitle = "ACCESS DENIED";
    public string DeniedLine = "INSUFFICIENT CHIPS";
    [Tooltip("{0} = chips you have, {1} = chips needed")]
    public string CountFormat = "{0} / {1}";
    public string RollbackWord = "ROLLBACK";

    [Header("Words: enough chips (the title is the one of the world)")]
    public string WarningLine = "WARNING: CORE REBOOT";
    public string DescendWord = "DESCEND";
    public string AbortWord = "ABORT";

    [Header("Words: after DESCEND")]
    public string DecompilingTitle = "DECOMPILING...";
    [Tooltip("The first level of the world is not in this build.")]
    public string UnreadableTitle = "DATA UNREADABLE";

    [Header("Keys (the names follow the device in use)")]
    public MenuSlate.KeyName ConfirmKey = new MenuSlate.KeyName { Keyboard = "ENTER", Gamepad = "A" };
    public MenuSlate.KeyName BackKey = new MenuSlate.KeyName { Keyboard = "ESC", Gamepad = "B" };
    [Tooltip("Between the two key names.")]
    public string KeyGap = "     ";

    [Header("Look")]
    [Tooltip("The bright parts: selected button, chip, small line at the top.")]
    public Color WindowColor = new Color(0.56f, 0.3f, 1f, 1f);
    [Tooltip("The frame, its corners and grid, the two lines, and the tint of the dark screen.")]
    public Color FrameColor = new Color(0.26f, 0.11f, 0.55f, 1f);
    [Tooltip("The light around the title.")]
    public Color GlowColor = new Color(0.34f, 0.14f, 0.75f, 1f);
    public Color LineColor = new Color(0.92f, 0.93f, 0.95f, 1f);
    [Min(8f)] public float LineSize = 40f;
    public Color WarningColor = new Color(0.52f, 0.42f, 0.74f, 1f);
    [Min(8f)] public float WarningSize = 28f;
    [Tooltip("Text of a button that is not selected.")]
    public Color DimColor = new Color(0.55f, 0.57f, 0.64f, 1f);
    [Tooltip("Text of the selected button: 0 = the window color, 1 = white.")]
    [Range(0f, 1f)] public float SelectedWhiten = 1f;
    [Tooltip("Strength of the light around the title.")]
    [Range(0f, 1f)] public float GlowAlpha = 0.75f;
    [Tooltip("How much the dark screen hides the hub.")]
    [Range(0f, 1f)] public float ScreenOpacity = 0.975f;
    [Tooltip("How much of the frame color goes in the dark screen.")]
    [Range(0f, 0.3f)] public float ScreenTint = 0.03f;

    [Tooltip("Height of the first button when there is no chip count (the world and DATA UNREADABLE), from the middle of the screen. ACCESS DENIED keeps the place of the prefab.")]
    public float HighButtonsY = 175f;

    [Header("Feel")]
    [Tooltip("Presses are ignored for this long after the window opens: a jump button being mashed must not choose (unscaled seconds).")]
    [Min(0f)] public float InputDelay = 0.25f;

    [Header("DESCEND (unscaled seconds)")]
    [Tooltip("From the press to the loading of the level.")]
    [Min(0.1f)] public float DecompileTime = 1f;
    [Tooltip("The ball comes apart in this time.")]
    [Min(0.05f)] public float DissolveTime = 0.7f;
    [Tooltip("At the end, the screen goes black in this time.")]
    [Min(0.01f)] public float DarkTime = 0.25f;
    [Tooltip("The dark screen while the ball comes apart. It hides the ball too: keep it low, and dim the hub with Decompile Hub Light.")]
    [Range(0f, 1f)] public float DecompileOpacity = 0.35f;
    [Tooltip("What stays of the light of the hub blocks and of the portal behind the ball. The ball keeps its own light. 0 = black, 1 = as usual.")]
    [Range(0f, 1f)] public float DecompileHubLight = 0.015f;
    [Tooltip("The hub gets dark in this time, from far away toward the ball.")]
    [Min(0.01f)] public float DimTime = 0.3f;

    private enum State { Closed, Denied, Offer, Decompiling, Loading, Unreadable }

    public bool IsOpen => _state != State.Closed;

    private State _state = State.Closed;
    private bool _closing;           // the time restarts at the end of the frame, so the same press is not also a jump
    private StarGate _gate;
    private WorldData _world;
    private CC_ELEMENTO _player;
    private CabinetMenu _menu;       // the pause menu we switched off (null = none)

    private int _buttonCount;
    private int _selected;
    private int _heldDirection;
    private float _inputAt;
    private bool _shownPad;          // the key names on screen are the ones of a gamepad

    private readonly HubSlateLook _look = new HubSlateLook();

    // the ball that comes apart (the parts of HubVoidFade)
    private float _time;
    private BallVisuals _visuals;    // null = not dissolving
    private ParticleSystem _squares;
    private bool _squaresUnscaled;   // what it was before
    private AudioSource _audio;
    private bool _masked;            // the light mask of the hub is ours
    private HubPortalVisual _portal; // the portal we dim, and its light before
    private float _portalLight;
    private float[] _buttonY;        // the places of the prefab

    // the light mask of HubLightDirector (NeonGrid.shader, Lava.shader): it dims the hub outside a circle, never the ball. Nobody else uses it once the hub is lit.
    private const float MaskReach = 480f;    // farther than everything in the hub
    private const float MaskEdge = 40f;      // a very soft edge: no line is seen
    private static readonly int MaskId = Shader.PropertyToID("_ElementoReveal");
    private static readonly int MaskLookId = Shader.PropertyToID("_ElementoRevealLook");
    private static readonly int MaskTintId = Shader.PropertyToID("_ElementoRevealTint");
    private static readonly int MaskFaintId = Shader.PropertyToID("_ElementoRevealFaint");
    private static readonly int MaskGlowId = Shader.PropertyToID("_ElementoRevealGlow");
    private static readonly int MaskFlashId = Shader.PropertyToID("_ElementoRevealFlash");
    private static readonly int MaskRingId = Shader.PropertyToID("_ElementoRevealRing");

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;

        _buttonY = new float[Buttons.Length];
        for (int i = 0; i < Buttons.Length; i++)
            if (Buttons[i].Root != null) _buttonY[i] = ((RectTransform)Buttons[i].Root.transform).anchoredPosition.y;

        if (Panel != null) Panel.SetActive(false);
        if (Panel == null || Slate == null || TitleText == null || Buttons.Length < 2)
            Debug.LogWarning("HubSecretCard: a link is missing. Run Elemento > Hub > Build Secret Card.", this);
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;

        // interrupted: nothing stays frozen, switched off or half dissolved
        if (!IsOpen && !_closing) return;
        _state = State.Closed;
        if (Panel != null) Panel.SetActive(false);
        GiveBack();
    }

    private void OnDestroy()
    {
        _look.Destroy();
    }

    // ------------------------------------------------------------------
    // OPEN AND CLOSE (called by StarGate)
    // ------------------------------------------------------------------
    // Not during a race, a ring trip or its map, a fall, a world opening shot, the title or the light reveal of an arrival
    public bool CanOpen(CC_ELEMENTO player)
    {
        if (!isActiveAndEnabled || IsOpen || _closing || player == null || Panel == null || Buttons.Length < 2) return false;
        if (Time.timeScale == 0f || TitleScreen.Current != null) return false;

        CharacterState state = player.CurrentState;
        if (state != CharacterState.Default && state != CharacterState.Dashing && state != CharacterState.GroundPound) return false;

        if (HubRace.Instance != null && HubRace.Instance.State != HubRace.RaceState.Off) return false;
        if (HubMap.Instance != null && HubMap.Instance.IsOpen) return false;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.IsRunning) return false;
        if (HubUnlockDirector.Instance != null && HubUnlockDirector.Instance.IsPlaying) return false;
        if (HubLightDirector.Instance != null && HubLightDirector.Instance.IsRevealing) return false;
        return true;
    }

    public void Open(StarGate gate, CC_ELEMENTO player)
    {
        WorldData world = gate.Portal != null ? gate.Portal.World : null;
        if (world == null || !CanOpen(player)) return;

        _world = world;
        _gate = gate;
        _player = player;

        // the ball stops here: a dash or a speed left over must not throw it off when the window closes
        player.CutDashForPad();
        if (player.TryGetComponent(out KinematicCharacterMotor motor)) motor.BaseVelocity = Vector3.zero;

        // the pause menu must not also react to Escape / Start
        _menu = FindFirstObjectByType<CabinetMenu>();
        if (_menu != null && _menu.enabled) _menu.enabled = false;
        else _menu = null;

        gate.HideLabel(true);
        Time.timeScale = 0f;
        Panel.SetActive(true);
        Tint();
        Write(AlertText, world.AlertLine);
        Write(CountText, string.Format(CountFormat, gate.Stars, gate.RequiredStars));
        Show(gate.IsUnlocked ? State.Offer : State.Denied);
        Sfx.Play(SfxType.MenuOpen);
    }

    private void Close(SfxType sound)
    {
        _state = State.Closed;
        _closing = true;
        Panel.SetActive(false);
        Sfx.Play(sound);
    }

    private void LateUpdate()
    {
        if (!_closing) return;
        GiveBack();   // the menu is back on next frame: the Esc that closed this window is already used
    }

    // everything we borrowed. Safe to call twice.
    private void GiveBack()
    {
        _closing = false;
        EndDissolve();
        Time.timeScale = 1f;
        if (_menu != null) _menu.enabled = true;
        _menu = null;
        _player = null;
        if (_gate != null) _gate.HideLabel(false);
        _gate = null;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (only while it is open)
    // ------------------------------------------------------------------
    private void Update()
    {
        if (!IsOpen) return;

        if (_state == State.Decompiling || _state == State.Loading)
        {
            Decompile();
            return;
        }

        _look.Tick();
        Keyboard keys = Keyboard.current;
        Gamepad pad = Gamepad.current;
        HubSlateLook.NoteDevice(keys, pad);
        if (_shownPad != ButtonPrompt.UsingGamepad) WriteKeys();

        int direction = Direction(keys, pad);
        if (Time.unscaledTime < _inputAt)
        {
            _heldDirection = direction;   // already held: not a new push
            return;
        }

        if ((keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
        {
            Close(SfxType.MenuClose);
            return;
        }

        if ((keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
            || (pad != null && pad.buttonSouth.wasPressedThisFrame))
        {
            if (_state == State.Offer && _selected == 0) Descend();
            else Close(SfxType.MenuClose);
            return;
        }

        if (direction != 0 && direction != _heldDirection && _buttonCount > 1)
        {
            Select((_selected + direction + _buttonCount) % _buttonCount);
            Sfx.Play(SfxType.MenuMove);
        }
        _heldDirection = direction;
    }

    private static int Direction(Keyboard keys, Gamepad pad)
    {
        int direction = 0;
        if (keys != null)
        {
            if (keys.upArrowKey.isPressed || keys.wKey.isPressed) direction = -1;
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed) direction = 1;
        }
        if (pad != null)
        {
            float stick = pad.leftStick.ReadValue().y;
            if (pad.dpad.up.isPressed || stick > 0.5f) direction = -1;
            if (pad.dpad.down.isPressed || stick < -0.5f) direction = 1;
        }
        return direction;
    }

    // ------------------------------------------------------------------
    // DESCEND
    // ------------------------------------------------------------------
    private void Descend()
    {
        if (!Application.CanStreamedLevelBeLoaded(_world.SceneName(0)))
        {
            Show(State.Unreadable);
            Sfx.Play(SfxType.MenuDeny);
            return;
        }

        Show(State.Decompiling);
        Sfx.Play(SfxType.MenuConfirm);
        _time = 0f;
        _portal = _gate.OpenVisual != null ? _gate.OpenVisual.GetComponentInChildren<HubPortalVisual>() : null;
        if (_portal != null) _portalLight = _portal.RestOpacity;
        BeginDissolve();
    }

    // The game stays frozen: the ball comes apart on our own clock, then the screen goes black and the level loads
    private void Decompile()
    {
        _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        float dark = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DecompileTime - DarkTime, DecompileTime, _time));
        PaintScreen(Mathf.Lerp(DecompileOpacity, 1f, dark));

        float amount = _visuals != null ? Mathf.Clamp01(_time / DissolveTime) : 0f;
        DimHub(amount);
        if (_visuals != null)
        {
            _visuals.SetFade(amount, Vector3.zero);
            if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f - Mathf.SmoothStep(0f, 1f, amount);
            if (amount >= 1f && _squares != null) _squares.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (_state == State.Loading || _time < DecompileTime) return;
        _state = State.Loading;
        // true = the time runs again right before the level loads
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(_world.SceneName(0), true);
    }

    // the same look as a fall in the void: BallVisuals draws it, the squares, the sound and the glow are the ones of HubVoidFade
    private void BeginDissolve()
    {
        HubVoidFade fade = HubVoidFade.Instance;
        if (fade == null || !_player.TryGetComponent(out _visuals)) return;

        Material skin = _visuals.WornMaterial;
        bool shrinks = skin == null || Array.IndexOf(fade.ShrinkInstead, skin.shader) >= 0;
        _visuals.BeginFade(shrinks, GameSettings.Flashes ? fade.EdgeGlow : 0f);

        _squares = fade.DissolveEffect;
        if (_squares != null)
        {
            ParticleSystem.MainModule main = _squares.main;
            _squaresUnscaled = main.useUnscaledTime;
            main.useUnscaledTime = true;   // the game is frozen
            main.startColor = Accent;
            _squares.transform.SetPositionAndRotation(_visuals.DrawnCenter, Quaternion.FromToRotation(Vector3.up, _player.transform.up));
            _squares.Play(true);
        }

        if (fade.DissolveClip == null) return;
        float master = Sfx.Instance != null ? Sfx.Instance.MasterVolume : 1f;
        _audio.volume = master * GameSettings.SfxVolume / GameSettings.MaxVolume;
        _audio.PlayOneShot(fade.DissolveClip, fade.DissolveVolume);
    }

    // the light of the hub draws back toward the ball. gone: how much of the ball is gone, its small glow on the floor goes with it
    private void DimHub(float gone)
    {
        HubLightDirector lights = HubLightDirector.Instance;
        if (lights == null) return;

        _masked = true;
        Vector3 ball = _player.BallCenterPosition;
        float left = 1f - Mathf.SmoothStep(0f, 1f, _time / DimTime);
        float light = Mathf.Lerp(DecompileHubLight, 1f, left);
        if (_portal != null) _portal.RestOpacity = _portalLight * light;   // the mask does not reach the portal

        Shader.SetGlobalVector(MaskId, new Vector4(ball.x, ball.y, ball.z, left > 0f ? (MaskReach + MaskEdge) * left * left : -1000f));
        Shader.SetGlobalVector(MaskFaintId, new Vector4(DecompileHubLight, DecompileHubLight, DecompileHubLight, MaskEdge));
        Shader.SetGlobalVector(MaskGlowId, new Vector4(lights.SmallGlowRadius, lights.SmallGlowStrength * (1f - gone), 1f, 0f));
        Shader.SetGlobalVector(MaskTintId, Vector4.zero);                    // no bright front, no flash, no ring
        Shader.SetGlobalVector(MaskFlashId, new Vector4(0f, 0f, 0f, 1f));
        Shader.SetGlobalVector(MaskRingId, new Vector4(0f, 0f, 0f, 1f));
        Shader.SetGlobalVector(MaskLookId, new Vector4(1f, 1f, 0f, 0f));     // x = on
    }

    private void EndDissolve()
    {
        if (_masked) Shader.SetGlobalVector(MaskLookId, Vector4.zero);
        if (_masked && _portal != null) _portal.RestOpacity = _portalLight;
        _masked = false;
        _portal = null;

        if (_squares != null)
        {
            _squares.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _squares.main;
            main.useUnscaledTime = _squaresUnscaled;
        }
        _squares = null;

        if (_visuals != null)
        {
            _visuals.EndFade();
            if (HubLightDirector.Instance != null) HubLightDirector.Instance.HaloScale = 1f;
        }
        _visuals = null;
    }

    // ------------------------------------------------------------------
    // DRAWING (only when something changes)
    // ------------------------------------------------------------------
    private Color Accent => new Color(WindowColor.r, WindowColor.g, WindowColor.b, 1f);

    private void Show(State state)
    {
        _state = state;
        bool denied = state == State.Denied, offer = state == State.Offer, decompiling = state == State.Decompiling;

        Write(TitleText, denied ? DeniedTitle : offer ? _world.Title : decompiling ? DecompilingTitle : UnreadableTitle);
        if (LineText != null)
        {
            LineText.text = denied ? DeniedLine : offer ? WarningLine : "";
            LineText.color = offer ? WarningColor : LineColor;
            LineText.fontSize = offer ? WarningSize : LineSize;
        }
        if (ChipIcon != null) ChipIcon.gameObject.SetActive(denied);
        if (CountText != null) CountText.gameObject.SetActive(denied);

        _buttonCount = decompiling ? 0 : offer ? 2 : 1;
        float up = denied ? 0f : HighButtonsY - _buttonY[0];
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (Buttons[i].Root == null) continue;
            Buttons[i].Root.SetActive(i < _buttonCount);
            RectTransform place = (RectTransform)Buttons[i].Root.transform;
            place.anchoredPosition = new Vector2(place.anchoredPosition.x, _buttonY[i] + up);
        }
        Write(Buttons[0].Text, offer ? DescendWord : RollbackWord);
        Write(Buttons[1].Text, AbortWord);
        Select(0);
        WriteKeys();

        _heldDirection = Direction(Keyboard.current, Gamepad.current);
        _inputAt = Time.unscaledTime + InputDelay;
        PaintScreen(decompiling ? DecompileOpacity : ScreenOpacity);
    }

    // the dark screen and its frame in one color, the light of the title in another
    private void PaintScreen(float opacity)
    {
        _look.Paint(Slate, null, FrameColor, opacity, ScreenTint, GlowAlpha);
        _look.Paint(null, TitleText, GlowColor, opacity, ScreenTint, GlowAlpha);
    }

    private void Select(int selected)
    {
        _selected = selected;
        for (int i = 0; i < _buttonCount; i++)
        {
            bool on = i == selected;
            if (Buttons[i].Selected != null) Buttons[i].Selected.SetActive(on);
            if (Buttons[i].Text != null) Buttons[i].Text.color = on ? Color.Lerp(Accent, Color.white, SelectedWhiten) : DimColor;
        }
    }

    // "[ENTER] DESCEND     [ESC] ABORT". One button: one key
    private void WriteKeys()
    {
        _shownPad = ButtonPrompt.UsingGamepad;
        string keys = _state == State.Decompiling ? ""
            : _state == State.Offer ? HubSlateLook.KeyText(ConfirmKey, DescendWord) + KeyGap + HubSlateLook.KeyText(BackKey, AbortWord)
            : HubSlateLook.KeyText(ConfirmKey, RollbackWord);
        Write(KeysText, keys);
    }

    private void Tint()
    {
        Tint(Tinted, WindowColor);
        Tint(FrameParts, FrameColor);
    }

    private static void Tint(Graphic[] parts, Color color)
    {
        foreach (Graphic item in parts)
        {
            if (item == null) continue;
            color.a = item.color.a;
            item.color = color;
        }
    }

    private static void Write(TMP_Text item, string words)
    {
        if (item != null) item.text = words;
    }
}
