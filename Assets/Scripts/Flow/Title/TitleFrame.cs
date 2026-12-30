using UnityEngine;
using UnityEngine.UI;

// TitleFrame: the look of the HUB title screen, on its overlay canvas (Screen Space Overlay, Canvas Scaler matched on
// the HEIGHT, so 1 canvas unit = 1 pixel of a 1080 p screen, like the frame shader).
//   - FrameImage: a full-screen Image with M_Title_Frame (the frame, its corners, the grid, the dark around it, the veil)
//   - Content: the texts (the big "EKA-87", its halo copy, and the small ones: "87", the path, the 2 lab lines). They grow with the frame when the camera
//     passes through it.
// TitleScreen drives it with the Set... calls below; this script only turns numbers into the look (no garbage).
public class TitleFrame : MonoBehaviour
{
    [Header("Links")]
    [Tooltip("Full-screen Image with the material M_Title_Frame (shader Elemento/Title/TitleFrame).")]
    public Image FrameImage;
    [Tooltip("Parent of the texts, in the middle of the screen. Scaled with the frame when the camera passes through.")]
    public RectTransform Content;
    [Tooltip("The big title \"EKA-87\" and its glow copy.")]
    public CanvasGroup TitleGroup;
    [Tooltip("The small texts in the corners: \"87\", the path, the 2 lab lines.")]
    public CanvasGroup CornerGroup;

    private static readonly int DrawId = Shader.PropertyToID("_Draw");
    private static readonly int DetailId = Shader.PropertyToID("_Detail");
    private static readonly int DetailAlphaId = Shader.PropertyToID("_DetailAlpha");
    private static readonly int BackgroundId = Shader.PropertyToID("_Background");
    private static readonly int InsideDimId = Shader.PropertyToID("_InsideDim");
    private static readonly int PassId = Shader.PropertyToID("_Pass");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int BlackId = Shader.PropertyToID("_Black");
    private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");

    private Material _layout;    // the shared material (the frame geometry is read from it)
    private Material _copy;      // our own copy, animated
    private float _veil = 1f;    // the strength of the inside veil set in the material
    private Vector2 _sentSize;

    // the material that holds the frame geometry (TitleLayout reads it)
    public Material Layout => _layout;

    private void Awake()
    {
        if (FrameImage == null)
        {
            Debug.LogWarning("TitleFrame: Frame Image is not linked.", this);
            return;
        }

        _layout = FrameImage.material;
        _copy = new Material(_layout);
        FrameImage.material = _copy;
        FrameImage.raycastTarget = false;
        _veil = _layout.GetFloat(InsideDimId);
    }

    private void OnDestroy()
    {
        if (_copy != null) Destroy(_copy);
    }

    private void LateUpdate()
    {
        if (_copy == null) return;

        Vector2 size = FrameImage.rectTransform.rect.size;
        if (size == _sentSize) return;

        _sentSize = size;
        _copy.SetVector(RectSizeId, size);
    }

    // frame lines drawn (0..1), crosshairs + ticks + overshoot (0..1)
    public void SetLines(float draw, float detail, float strength)
    {
        if (_copy == null) return;
        _copy.SetFloat(DrawId, draw);
        _copy.SetFloat(DetailId, detail);
        _copy.SetFloat(AlphaId, strength);
    }

    // charcoal outside (0..1), the dark veil inside (0..1 of the material's own strength), black cover (0..1)
    public void SetBackground(float outside, float veil, float black)
    {
        if (_copy == null) return;
        _copy.SetFloat(BackgroundId, outside);
        _copy.SetFloat(InsideDimId, _veil * veil);
        _copy.SetFloat(BlackId, black);
    }

    // 1 = normal; bigger = the frame (and the texts) grow from the middle of the screen
    public void SetPass(float scale)
    {
        if (_copy != null) _copy.SetFloat(PassId, scale);
        if (Content != null) Content.localScale = new Vector3(scale, scale, 1f);
    }

    // The first title, after the tutorial: a bigger name (1 = normal) and lighter details (crosshairs, ticks, dots,
    // corner overshoots; 1 = normal). Never called = the normal look.
    public void SetEmphasis(float titleScale, float detailAlpha)
    {
        if (_copy != null) _copy.SetFloat(DetailAlphaId, detailAlpha);
        if (TitleGroup != null) TitleGroup.transform.localScale = new Vector3(titleScale, titleScale, 1f);
    }

    public void SetTitle(float title, float corner)
    {
        if (TitleGroup != null) TitleGroup.alpha = title;
        if (CornerGroup != null) CornerGroup.alpha = corner;
    }
}
