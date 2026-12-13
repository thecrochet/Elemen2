using TMPro;
using UnityEngine;

// TitleCard: the world-space title ("EKA-87" in its neon cell, like a square of the periodic table).
// Show() draws the frame, then the small number and the name light up like a neon tube.
// Hidden (no cost) until Show() is called.
public class TitleCard : MonoBehaviour
{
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

    private static readonly int DrawId = Shader.PropertyToID("_Draw");
    private static readonly int FaceId = Shader.PropertyToID("_FaceColor");

    private Material _frameMaterial;        // our own copies, so the assets never change
    private Material[] _textMaterials;
    private float _time;
    private float _length;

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

        _time = 0f;
        _length = ShowTime;
        Apply();
        SetVisible(true);
        enabled = true;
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
            float light = k >= 1f ? 1f : k * (Mathf.Sin(k * 22f) > -0.2f ? 1f : 0.15f);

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
