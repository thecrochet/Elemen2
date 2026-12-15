using TMPro;
using UnityEngine;

// TitleCard: the world-space title ("EKA-87" in its neon cell, like a square of the periodic table).
// Show() draws the frame, then the small number and the name light up like a neon tube.
// Hidden (no cost) until Show() is called.
// CINE3: fill "Reveal" and Show() starts the world reveal instead (TitleReveal: the frame grows out of the level and
// the game moves on to the title of the HUB). This card then stays hidden.
public class TitleCard : MonoBehaviour
{
    [Tooltip("Optional. Filled = Show() starts this world reveal instead of the card (the ceremony calls Show at the start of its title move).")]
    public TitleReveal Reveal;

    [Tooltip("The quad with the TitleFrame shader.")]
    public Renderer Frame;
    [Tooltip("The big name and the small number.")]
    public TextMeshPro[] Texts;

    [Header("Timing (seconds)")]
    [Min(0.05f)] public float FrameTime = 1f;
    [Tooltip("The first text starts this long after the frame.")]
    [Min(0f)] public float TextDelay = 0.45f;
    [Tooltip("Time between two texts.")]
    [Min(0f)] public float TextStep = 0.25f;
    [Min(0.05f)] public float TextTime = 0.6f;

    [Header("Look")]
    [Tooltip("Color of the texts (HDR: above 1 = glow).")]
    [ColorUsage(false, true)] public Color TextColor = new Color(2.4f, 2.7f, 3f, 1f);

    [Header("Fill the screen (optional)")]
    [Tooltip("The ceremony whose Title View looks at this title. Filled = the frame goes from edge to edge of the screen, on any screen shape. Empty = the size of the prefab.")]
    public PowerUnlockCeremony FillViewOf;
    [Tooltip("Space between the bright line and the edge of the screen (world units).")]
    [Min(0f)] public float EdgeSpace = 0.8f;
    [Tooltip("Optional: this text stays at the same place from the top left corner of the frame (the small number).")]
    public Transform CornerText;

    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int MarginId = Shader.PropertyToID("_Margin");
    private static readonly int DrawId = Shader.PropertyToID("_Draw");
    private static readonly int FaceId = Shader.PropertyToID("_FaceColor");

    private Material _frameMaterial;        // our own copies, so the assets never change
    private Material[] _textMaterials;
    private float _time;
    private float _length;
    private bool _blink = true;   // menu option Flashes OFF = no blink, the letters light up in one smooth fade (read in Show)

    // how long the whole appearance takes
    public float ShowTime => Mathf.Max(FrameTime, TextDelay + TextStep * Mathf.Max(0, Texts.Length - 1) + TextTime);

    private void Awake()
    {
        if (Frame != null) _frameMaterial = Frame.material;

        _textMaterials = new Material[Texts.Length];
        for (int i = 0; i < Texts.Length; i++)
        {
            if (Texts[i] != null) _textMaterials[i] = Texts[i].fontMaterial;
        }

        SetVisible(false);
        enabled = false;
    }

    private void OnDestroy()
    {
        if (_frameMaterial != null) Destroy(_frameMaterial);
        // the copies of the text materials belong to TextMeshPro, which cleans them up
    }

    [ContextMenu("Test in Play mode: Show")]
    public void Show()
    {
        if (!Application.isPlaying || enabled) return;

        if (Reveal != null)
        {
            Reveal.Play();
            return;
        }

        _time = 0f;
        _length = ShowTime;
        _blink = GameSettings.Flashes;
        if (FillViewOf != null && FillViewOf.TitleView != null) FillScreen();
        Apply();
        SetVisible(true);
        enabled = true;
    }

    // Gives the frame the size of what the camera sees at the end of its move
    private void FillScreen()
    {
        if (_frameMaterial == null) return;

        Camera camera = CameraView.GameCamera();
        Transform view = FillViewOf.TitleView;
        float distance = Vector3.Dot(transform.position - view.position, view.forward);
        float width = 2f * distance * CameraView.HalfWidth(camera, FillViewOf.TitleFieldOfView);
        float height = width / (camera != null ? camera.aspect : 16f / 9f);

        float margin = _frameMaterial.GetFloat(MarginId);
        Vector2 before = _frameMaterial.GetVector(SizeId);
        Vector2 size = new Vector2(width, height) + Vector2.one * (2f * (margin - EdgeSpace));

        _frameMaterial.SetVector(SizeId, size);
        Frame.transform.localScale = new Vector3(size.x, size.y, 1f);

        // the corner of the frame moved: the small number follows it
        if (CornerText != null)
            CornerText.localPosition += new Vector3(before.x - size.x, size.y - before.y, 0f) * 0.5f;
    }

    private void Update()
    {
        if (_time >= _length) return;

        _time += Time.deltaTime;
        Apply();
    }

    private void Apply()
    {
        if (_frameMaterial != null)
            _frameMaterial.SetFloat(DrawId, Mathf.SmoothStep(0f, 1f, _time / FrameTime));

        for (int i = 0; i < _textMaterials.Length; i++)
        {
            if (_textMaterials[i] == null) continue;

            float k = Mathf.Clamp01((_time - TextDelay - TextStep * i) / TextTime);

            // a neon tube: two quick blinks, then steady
            float light = !_blink ? Mathf.SmoothStep(0f, 1f, k)
                        : k >= 1f ? 1f : k * (Mathf.Sin(k * 22f) > -0.2f ? 1f : 0.15f);

            Color color = TextColor * light;
            color.a = light;
            _textMaterials[i].SetColor(FaceId, color);
        }
    }

    private void SetVisible(bool visible)
    {
        if (Frame != null) Frame.enabled = visible;

        for (int i = 0; i < Texts.Length; i++)
        {
            if (Texts[i] != null) Texts[i].renderer.enabled = visible;
        }
    }
}
