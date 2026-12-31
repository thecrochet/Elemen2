using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HubUnlockText: the card of an unlock shot (left third of the screen): world PlaceName (big), UnlockLine, Subtitle.
// The texts come from the WorldData: nothing is typed in the code. Same family as the level list and the menu slates (HubSlateLook):
// same fonts, near white title with a glow in the world colour, thin frame with its corners, a soft dark band behind it.
// It types itself fast, stays, then fades out. Flashes OFF: no flicker, only soft fades (it never flickers anyway).
// Built by Elemento > Hub > Build Unlock Shots (D1). The canvas is switched off when no card is shown (no cost).
[DisallowMultipleComponent]
public class HubUnlockText : MonoBehaviour
{
    [Header("Links")]
    public Canvas Canvas;
    public CanvasGroup Group;
    public TMP_Text Title;
    public TMP_Text Line;
    public TMP_Text Subtitle;
    [Tooltip("The dark screen and its frame (the slate of the menus).")]
    public Image Slate;
    [Tooltip("Thin lines: tinted with the world colour.")]
    public Graphic[] Tinted;
    [Tooltip("The soft dark band behind the texts.")]
    public Graphic Band;

    [Header("Timing (seconds)")]
    [Tooltip("The whole card types itself in about this long.")]
    [Min(0.05f)] public float TypeTime = 0.4f;
    [Tooltip("The second and third lines start this long after the one above.")]
    [Min(0f)] public float LineStagger = 0.08f;
    [Min(0.01f)] public float FadeIn = 0.12f;
    [Min(0.01f)] public float FadeOut = 0.25f;

    [Header("Look")]
    [Tooltip("Alpha of the dark band.")]
    [Range(0f, 1f)] public float BandAlpha = 0.55f;
    [Tooltip("Alpha of the lines.")]
    [Range(0f, 1f)] public float AccentAlpha = 0.8f;
    [Tooltip("Colour of the UnlockLine and Subtitle (the big name has its own).")]
    public Color Ink = new Color(0.92f, 0.95f, 1f, 1f);
    public Color TitleColor = Color.white;
    [Tooltip("Strength of the light around the big name, in the world colour.")]
    [Range(0f, 1f)] public float GlowAlpha = 0.75f;
    [Tooltip("How dark it is inside the frame.")]
    [Range(0f, 1f)] public float ScreenOpacity = 0.6f;
    [Tooltip("How much of the world colour goes in the dark screen.")]
    [Range(0f, 0.3f)] public float ScreenTint = 0.03f;
    [Tooltip("{0} = the world colour, {1} = the Subtitle.")]
    public string SubtitleFormat = "<color=#{0}>//</color> {1}";

    public bool IsShown => _state != 0;

    private readonly HubSlateLook _look = new HubSlateLook();
    private int _state;   // 0 = off, 1 = typing / shown, 2 = fading out
    private float _time;
    private float _alpha;
    private int _titleCount, _lineCount, _subCount;
    private int _titleShown = -1, _lineShown = -1, _subShown = -1;

    private void Awake()
    {
        HideNow();
    }

    private void OnDestroy()
    {
        _look.Destroy();
    }

    // Shows the card of this world (types itself)
    public void Show(WorldData world)
    {
        if (world == null) return;

        Color color = world.Color;
        color.a = 1f;
        Set(Title, string.IsNullOrEmpty(world.PlaceName) ? world.Title : world.PlaceName, TitleColor, out _titleCount);
        Set(Line, world.UnlockLine, Ink, out _lineCount);
        Set(Subtitle, string.IsNullOrEmpty(world.Subtitle) ? "" : string.Format(SubtitleFormat, ColorUtility.ToHtmlStringRGB(color), world.Subtitle), Ink, out _subCount);
        _look.Paint(Slate, Title, color, ScreenOpacity, ScreenTint, GlowAlpha);

        if (Tinted != null)
            foreach (Graphic g in Tinted)
                if (g != null) g.color = new Color(color.r, color.g, color.b, AccentAlpha);

        if (Band != null)
        {
            Color band = Band.color;
            band.a = BandAlpha;
            Band.color = band;
        }

        _titleShown = _lineShown = _subShown = -1;
        _time = 0f;
        _alpha = 0f;
        _state = 1;
        if (Group != null) Group.alpha = 0f;
        if (Canvas != null) Canvas.enabled = true;
        enabled = true;
        Apply();
    }

    // Starts the fade out
    public void Hide()
    {
        if (_state == 1) _state = 2;
    }

    // Off at once
    public void HideNow()
    {
        _state = 0;
        if (Group != null) Group.alpha = 0f;
        if (Canvas != null) Canvas.enabled = false;
        enabled = false;
    }

    private static void Set(TMP_Text text, string value, Color color, out int count)
    {
        count = 0;
        if (text == null) return;
        text.text = value ?? "";
        text.color = color;
        text.maxVisibleCharacters = 0;
        text.ForceMeshUpdate();
        count = text.textInfo.characterCount;
    }

    private void Update()
    {
        if (_state == 0) return;

        _time += Time.deltaTime;
        if (_state == 1) _alpha = Mathf.MoveTowards(_alpha, 1f, Time.deltaTime / FadeIn);
        else _alpha = Mathf.MoveTowards(_alpha, 0f, Time.deltaTime / FadeOut);

        Apply();
        _look.Tick();

        if (_state == 2 && _alpha <= 0f) HideNow();
    }

    private void Apply()
    {
        if (Group != null) Group.alpha = _alpha * _alpha * (3f - 2f * _alpha);

        float lineTime = Mathf.Max(TypeTime - 2f * LineStagger, 0.05f);
        Type(Title, _titleCount, ref _titleShown, _time / lineTime);
        Type(Line, _lineCount, ref _lineShown, (_time - LineStagger) / lineTime);
        Type(Subtitle, _subCount, ref _subShown, (_time - 2f * LineStagger) / lineTime);
    }

    private static void Type(TMP_Text text, int count, ref int shown, float k)
    {
        if (text == null) return;
        int visible = Mathf.Clamp(Mathf.CeilToInt(count * Mathf.Clamp01(k)), 0, count);
        if (visible == shown) return;
        shown = visible;
        text.maxVisibleCharacters = visible;
    }
}
