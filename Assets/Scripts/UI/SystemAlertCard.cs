using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The "SYSTEM ALERT" card of a boss level.
// It waits (hidden) until the player first moves or jumps in the level (or shows at once, see Show).
// Then it opens in the middle of the screen, the game freezes and the ball can't move.
// It flashes like an alarm and rings a bell. It closes when the player presses Jump
// (after Skip After), or by itself when Hold Time is over. Then the level goes on.
// It only shows once per scene load, never after a death.
//
// THE LOOK
//   Panel      = the card in the middle (it opens from a thin line to full height).
//   Background = an Image inside the Panel with the Elemento/UI/AlertGrid material (grid, debris, embers, frame).
//   Backdrop   = an optional dark layer over the whole screen, around the card.
//   This script gives the material its clock (the game is frozen, so the shader clock is stopped), the alarm flash,
//   and the SHATTER when the card closes: the grid breaks apart and flies right while the level goes on.
//   Colors, sizes and amounts are all in the material. Another boss = duplicate the material, change its colors.
//
// SETUP: Elemento > UI > Build System Alert Card builds everything and fills these slots.
// Every slot under "Alarm" and "Look" is optional: leave it empty and that part is simply skipped.
[RequireComponent(typeof(CanvasGroup))]
public class SystemAlertCard : MonoBehaviour
{
    public enum ShowMode
    {
        OnFirstMove,      // hidden until the player moves the stick or presses Jump
        WhenSceneLoads    // at once, before the player can do anything (the old way)
    }

    public enum PulseShape
    {
        Breathe,     // slow and smooth, in and out
        Heartbeat,   // two quick thumps (lub-dub), then a rest
        Flash        // a hard flash that fades (the old siren)
    }

    [Header("When")]
    public ShowMode Show = ShowMode.OnFirstMove;

    // how far the move stick must be pushed to count as "moving" (0 to 1)
    [Range(0.05f, 0.95f)] public float MoveDeadZone = 0.3f;

    [Header("Words (optional)")]
    [Tooltip("The world of this boss: the card writes the four texts from it when the level loads. Empty = the typed texts stay.")]
    public WorldData World;
    public TMP_Text SystemText;   // AlertLine
    public TMP_Text TitleText;    // BossName
    public TMP_Text SubText;      // BossLine1
    public TMP_Text EscapeText;   // BossLine2

    [Header("Timing")]
    // seconds the card stays before it closes by itself
    [Min(0f)] public float HoldTime = 3f;

    // the card can't be skipped before this (avoids skipping it by accident)
    [Min(0f)] public float SkipAfter = 0.6f;

    // how long the card takes to open (fade in, the panel grows from a line)
    [Min(0.01f)] public float OpenTime = 0.35f;

    // how long the texts and the backdrop take to fade out when the card closes
    [Min(0.01f)] public float FadeTime = 0.8f;

    [Header("Input (both optional)")]
    // the button that skips the card. Empty = the Jump action of the player.
    public InputActionReference SkipAction;

    // the move stick that is switched off while the card is up. Empty = the Move action of the player.
    public InputActionReference MoveAction;

    [Header("Alarm")]
    // the rhythm of the whole card: grid glow, red tint, texts and bell
    public PulseShape Pulse = PulseShape.Breathe;

    // beats per second (0.4 = one slow breath every 2.5 s, 1.2 = a heartbeat, 2 = a siren)
    [Min(0.05f)] public float FlashesPerSecond = 0.4f;

    // OLD LOOK (optional): a red image with a Canvas Group that pulses.
    // The new Background does the red tint itself, so the builder leaves this empty.
    public CanvasGroup FlashGroup;

    // how bright the red pulse of the Flash Group gets (0 to 1)
    [Range(0f, 1f)] public float FlashMaxAlpha = 0.45f;

    // the texts (a child object with a Canvas Group). They blink with each flash.
    public CanvasGroup BlinkGroup;

    // how dim the texts get between two flashes (0 = invisible, 1 = no blinking)
    [Range(0f, 1f)] public float BlinkMinAlpha = 0.25f;

    // OPTIONAL: your own bell for this boss, an Audio Source WITH a clip (Play On Awake OFF, Loop OFF).
    // Empty, or no clip = the AlertAlarm sound of the Sfx prefab.
    public AudioSource Bell;

    // the bell rings with each of the first flashes
    [Min(0)] public int BellRings = 3;

    [Header("Alarm line (optional)")]
    // one line that blinks harder than the others (ESCAPE SEQUENCE REQUIRED). A Canvas Group, NOT inside Blink Group.
    public CanvasGroup AlarmLine;

    // untick = the alarm line stays steady
    public bool BlinkAlarmLine = true;

    // how dim the alarm line gets between two blinks (0 = invisible, 1 = no blinking)
    [Range(0f, 1f)] public float AlarmLineMinAlpha = 0.3f;

    // the alarm line has its own, faster rhythm (blinks per second)
    [Min(0.05f)] public float AlarmLineBlinksPerSecond = 1.6f;

    // the alarm line alternates between these two colors (alpha is ignored: each graphic keeps its own)
    public Color AlarmLineColorA = new Color(1f, 0.43f, 0.04f, 1f);
    public Color AlarmLineColorB = new Color(1f, 0.12f, 0.06f, 1f);

    // the graphics that change color (the text, its side lines and squares). Empty = no color change.
    public Graphic[] AlarmLineTints;

    [Header("Look (optional)")]
    // the card in the middle. It opens from a thin line to its full height.
    public RectTransform Panel;

    // a dark layer over the whole screen around the card (a Canvas Group). Its own alpha is kept as the maximum.
    public CanvasGroup Backdrop;

    // the Image with the Elemento/UI/AlertGrid material
    public Graphic Background;

    // how long the grid takes to shatter and vanish when the card closes (the level already runs)
    [Min(0.05f)] public float ShatterTime = 1.5f;

    // how much faster the debris and embers drift while it shatters (0 = same speed)
    [Min(0f)] public float ShatterSpeedUp = 6f;

    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
    private static readonly int CardTimeId = Shader.PropertyToID("_CardTime");
    private static readonly int FlowTimeId = Shader.PropertyToID("_FlowTime");
    private static readonly int FlareId = Shader.PropertyToID("_Flare");
    private static readonly int ShatterId = Shader.PropertyToID("_Shatter");

    private CanvasGroup _group;
    private InputAction _skip;
    private InputAction _move;
    private bool _moveSwitchedOff;
    private bool _opened;
    private float _time;
    private float _flowTime;
    private float _closeTime = -1f;
    private int _flashIndex = -1;
    private bool _unfreezeNow;
    private Material _backgroundMaterial;
    private float _backdropAlpha = 1f;
    private Vector3 _panelScale = Vector3.one;
    private float[] _tintAlphas;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();

        // first: the texts must be there before anything measures them
        WriteWords();

        // hidden until it opens (it never blocks clicks while hidden)
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        if (FlashGroup != null) FlashGroup.alpha = 0f;
        if (Backdrop != null) _backdropAlpha = Backdrop.alpha;
        if (Panel != null) _panelScale = Panel.localScale;

        // each tinted graphic keeps its own alpha (the side lines are a bit transparent)
        if (AlarmLineTints != null)
        {
            _tintAlphas = new float[AlarmLineTints.Length];
            for (int i = 0; i < AlarmLineTints.Length; i++)
                _tintAlphas[i] = AlarmLineTints[i] != null ? AlarmLineTints[i].color.a : 1f;
        }

        // our own copy of the material, so the shared material asset is never changed while playing
        if (Background != null && Background.material != null && Background.material.HasProperty(CardTimeId))
        {
            _backgroundMaterial = new Material(Background.material);
            _backgroundMaterial.name = Background.material.name + " (card)";
            Background.material = _backgroundMaterial;
        }
    }

    private void WriteWords()
    {
        if (World == null) return;

        Write(SystemText, World.AlertLine);
        Write(TitleText, World.BossName);
        Write(SubText, World.BossLine1);
        Write(EscapeText, World.BossLine2);
    }

    // an empty field keeps the typed text
    private static void Write(TMP_Text text, string value)
    {
        if (text != null && !string.IsNullOrEmpty(value)) text.text = value;
    }

    private void Start()
    {
        // by default we use the buttons of the player
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();

        _skip = SkipAction != null ? SkipAction.action : (player != null && player.JumpAction != null ? player.JumpAction.action : null);
        _move = MoveAction != null ? MoveAction.action : (player != null && player.MoveAction != null ? player.MoveAction.action : null);

        if (Show == ShowMode.WhenSceneLoads)
            Open();
    }

    private void Update()
    {
        if (!_opened)
        {
            if (PlayerStartedMoving()) Open();
            else return;
        }

        // unscaled: the game is frozen while the card is up
        float dt = Time.unscaledDeltaTime;
        _time += dt;

        if (_closeTime < 0f)
        {
            // other scripts (the PauseMenu does it in its Start) can set the time back to 1, so we keep it frozen
            Freeze();

            float open = Mathf.Clamp01(_time / OpenTime);
            ApplyOpen(open);

            float pulse = UpdateAlarm(1f, true);
            UpdateBackground(dt, pulse, 0f);
            if (Backdrop != null) Backdrop.alpha = _backdropAlpha * open;

            bool skip = _time >= SkipAfter && _skip != null && _skip.WasPressedThisFrame();

            if (skip || _time >= HoldTime)
            {
                _closeTime = _time;
                ApplyOpen(1f);
                Sfx.Play(SfxType.AlertShatter);

                // the game starts in LateUpdate: every other script already read this frame's buttons
                // while the game was frozen, so the skip press can't turn into a jump
                _unfreezeNow = true;
            }

            return;
        }

        // ---- closing: the level already runs ----
        float elapsed = _time - _closeTime;
        float textFade = 1f - Mathf.Clamp01(elapsed / FadeTime);

        if (Backdrop != null) Backdrop.alpha = _backdropAlpha * textFade;

        if (_backgroundMaterial != null)
        {
            // the texts fade, the background shatters and fades by itself
            float shatter = Mathf.Clamp01(elapsed / ShatterTime);
            float pulse = UpdateAlarm(textFade, false);
            UpdateBackground(dt, pulse, shatter);

            if (elapsed >= Mathf.Max(FadeTime, ShatterTime))
                gameObject.SetActive(false);
        }
        else
        {
            // no new background: the old plain fade of the whole card
            UpdateAlarm(1f, false);
            _group.alpha = textFade;

            if (elapsed >= FadeTime)
                gameObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (!_unfreezeNow) return;

        _unfreezeNow = false;
        Release();
    }

    // true the first frame the player pushes the move stick or presses Jump
    private bool PlayerStartedMoving()
    {
        // no buttons found at all: don't wait forever
        if (_move == null && _skip == null) return true;

        if (_skip != null && _skip.WasPressedThisFrame()) return true;

        return _move != null && _move.ReadValue<Vector2>().sqrMagnitude >= MoveDeadZone * MoveDeadZone;
    }

    private void Open()
    {
        if (_opened) return;

        _opened = true;
        _time = 0f;
        _group.blocksRaycasts = true;

        ApplyOpen(0f);
        Freeze();
    }

    // 0 = closed (a thin line, invisible), 1 = fully open
    private void ApplyOpen(float open)
    {
        float eased = open * open * (3f - 2f * open);

        // without a Background the card fades as a whole; with one, the whole card is visible and the panel grows
        _group.alpha = Mathf.Clamp01(open * 2.5f);

        if (Panel != null)
            Panel.localScale = new Vector3(_panelScale.x, _panelScale.y * Mathf.Lerp(0.02f, 1f, eased), _panelScale.z);
    }

    // time stops and the ball ignores the move stick
    private void Freeze()
    {
        if (Time.timeScale != 0f)
            Time.timeScale = 0f;

        if (_move != null && _move.enabled)
        {
            _move.Disable();
            _moveSwitchedOff = true;
        }
    }

    // time runs and the ball moves again
    private void Release()
    {
        Time.timeScale = 1f;

        if (_moveSwitchedOff && _move != null)
            _move.Enable();

        _moveSwitchedOff = false;
    }

    // the red pulse, the blinking texts and the bell, all on the same beat. Returns the pulse (1 at a flash, then 0).
    // textFade multiplies the texts (1 = normal, 0 = gone) while the card closes.
    private float UpdateAlarm(float textFade, bool ringBell)
    {
        float beat = _time * FlashesPerSecond;
        int index = Mathf.FloorToInt(beat);
        float phase = beat - index;

        // 1 at the top of a beat, 0 at rest
        float pulse = Shape(Pulse, phase);

        if (FlashGroup != null)
            FlashGroup.alpha = pulse * FlashMaxAlpha * textFade;

        if (BlinkGroup != null)
            BlinkGroup.alpha = Mathf.Lerp(BlinkMinAlpha, 1f, pulse) * textFade;

        if (AlarmLine != null)
        {
            // its own faster rhythm: a smooth blink that also swaps between the two colors
            float linePhase = _time * AlarmLineBlinksPerSecond;
            float blink = 0.5f + 0.5f * Mathf.Cos(linePhase * Mathf.PI * 2f);

            float line = BlinkAlarmLine ? Mathf.Lerp(AlarmLineMinAlpha, 1f, blink) : 1f;
            AlarmLine.alpha = line * textFade;

            if (AlarmLineTints != null && _tintAlphas != null)
            {
                // color A on the bright half, color B on the dim half (a soft switch, not a hard cut)
                float swap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.5f - blink) * 3f + 0.5f));
                Color c = Color.Lerp(AlarmLineColorA, AlarmLineColorB, swap);

                for (int i = 0; i < AlarmLineTints.Length && i < _tintAlphas.Length; i++)
                {
                    if (AlarmLineTints[i] == null) continue;
                    c.a = _tintAlphas[i];
                    AlarmLineTints[i].color = c;
                }
            }
        }

        if (ringBell && index != _flashIndex)
        {
            _flashIndex = index;

            if (index < BellRings)
            {
                if (Bell != null && Bell.clip != null) Bell.Play();
                else Sfx.Play(SfxType.AlertAlarm);
            }
        }

        return pulse;
    }

    // the shape of one beat: phase goes 0 to 1 during a beat, the result 0 (rest) to 1 (top)
    private static float Shape(PulseShape shape, float phase)
    {
        switch (shape)
        {
            case PulseShape.Heartbeat:
                // lub (strong) then dub (softer), then a long rest
                float lubX = phase > 0.5f ? phase - 1f : phase;   // a soft rise just before the beat too
                float lub = Mathf.Exp(-(lubX * lubX) / 0.004f);
                float dubX = phase - 0.2f;
                float dub = 0.7f * Mathf.Exp(-(dubX * dubX) / 0.004f);
                return Mathf.Max(lub, dub);

            case PulseShape.Flash:
                float f = 1f - phase;
                return f * f;

            default:
                // breathe: top at the start of the beat (when the bell rings), slow and smooth
                return 0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
        }
    }

    // the clock, the flash and the shatter for the AlertGrid material
    private void UpdateBackground(float dt, float pulse, float shatter)
    {
        if (_backgroundMaterial == null) return;

        // the drift clock runs faster while the grid shatters, so everything bursts to the right
        _flowTime += dt * (1f + ShatterSpeedUp * shatter);

        Rect rect = Background.rectTransform.rect;

        _backgroundMaterial.SetVector(RectSizeId, new Vector4(Mathf.Max(rect.width, 1f), Mathf.Max(rect.height, 1f), 0f, 0f));
        _backgroundMaterial.SetFloat(CardTimeId, _time);
        _backgroundMaterial.SetFloat(FlowTimeId, _flowTime);
        _backgroundMaterial.SetFloat(FlareId, pulse);
        _backgroundMaterial.SetFloat(ShatterId, shatter);
    }

    // never leave the game frozen (or the stick off) if the scene changes while the card is up
    private void OnDestroy()
    {
        if (_opened && _closeTime < 0f)
            Release();

        if (_backgroundMaterial != null)
            Destroy(_backgroundMaterial);
    }
}