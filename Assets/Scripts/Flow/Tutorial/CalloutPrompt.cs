using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// CalloutPrompt: the small hint that comes out of the ball: a dot on its edge, a thin line going up diagonally, then a
// horizontal part with a short label on it ("[A] JUMP"). One prefab (CalloutPrompt), shared by the hints of the level.
//
// HesitationHint decides WHEN (Show / Hide). This script only draws:
//   - appear: the line draws out of the ball, then the label fades in. Hide: the reverse.
//     Flashes OFF: the whole callout simply fades.
//   - the dot stays on the edge of the ball, the rest follows with a light delay, never more than Max Lag.
//   - near an edge of the screen it goes back into the ball and comes out on the other side.
// Screen Space Overlay canvas (no bloom there: the soft glow is in its 2 materials). Hidden = switched off, no cost.
// (Execution order 1000: its LateUpdate runs after the camera has moved.)
[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(Canvas))]
public class CalloutPrompt : MonoBehaviour
{
    [Header("Links (inside the prefab)")]
    [Tooltip("The RawImage that draws the line (material M_Callout_Line).")]
    public RawImage Line;
    [Tooltip("The text (Share Tech Mono).")]
    public TMP_Text Label;

    [Header("Sizes (1 unit = 1 pixel on a 1080p screen)")]
    [Tooltip("Font size of the label.")]
    [Min(6f)] public float FontSize = 28f;
    [Tooltip("Length of the diagonal part.")]
    [Min(5f)] public float DiagonalLength = 80f;
    [Tooltip("Angle of the diagonal, in degrees above the horizontal.")]
    [Range(15f, 80f)] public float Angle = 50f;
    [Tooltip("Shortest horizontal part. It gets longer by itself to carry the whole label.")]
    [Min(0f)] public float HorizontalLength = 80f;

    [Header("Offsets (same units)")]
    [Tooltip("Space between the edge of the ball and the dot.")]
    [Min(0f)] public float BallGap = 4f;
    [Tooltip("Space between the line and the label.")]
    public float LabelGap = 2f;
    [Tooltip("The line goes this much further than the label on each side.")]
    [Min(0f)] public float LabelInset = 8f;
    [Tooltip("The callout always stays this far from the edges of the screen.")]
    [Min(0f)] public float ScreenMargin = 40f;
    [Tooltip("Radius of the ball in the world (the line starts on its edge).")]
    [Min(0f)] public float BallRadius = 0.5f;

    [Header("Colours")]
    public Color LabelColor = new Color(0.82f, 0.97f, 1f, 0.85f);
    public Color LineColor = new Color(0.55f, 0.93f, 1f, 0.7f);

    [Header("Times (seconds)")]
    [Tooltip("The line draws out of the ball.")]
    [Min(0.01f)] public float DrawTime = 0.25f;
    [Tooltip("Then the label fades in (and out first when it hides).")]
    [Min(0.01f)] public float LabelFadeTime = 0.15f;
    [Tooltip("The line goes back into the ball.")]
    [Min(0.01f)] public float HideTime = 0.2f;

    [Header("Follow")]
    [Tooltip("Delay of the label behind the ball (0 = stuck to it).")]
    [Min(0f)] public float FollowTime = 0.07f;
    [Tooltip("The label is never further behind than this (keep it well under the Diagonal Length: the ball stays visible).")]
    [Min(0f)] public float MaxLag = 25f;

    // the hint using the callout right now (null = free)
    public Object Owner { get; private set; }

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int StartId = Shader.PropertyToID("_Start");
    private static readonly int EndId = Shader.PropertyToID("_End");
    private static readonly int DrawnId = Shader.PropertyToID("_Drawn");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");


    private const float LineRoom = 40f;   // room for the glow around the line

    private Canvas _canvas;
    private RectTransform _screen;
    private RectTransform _lineRect;
    private RectTransform _labelRect;
    private Material _material;       // our own copy, so the asset never changes
    private Camera _camera;
    private CC_ELEMENTO _player;

    private InputAction _action;
    private string _message = "";
    private bool _newMessage;         // written once the old label is invisible
    private Vector2 _labelSize;
    private float _quad;              // size of the square the line is drawn in

    private float _line;              // 0 = in the ball, 1 = fully drawn
    private float _text;              // 0 = invisible, 1 = readable
    private Vector2 _side = Vector2.one;   // x: 1 = right, -1 = left. y: 1 = up, -1 = down
    private Vector2 _follow;
    private Vector2 _followSpeed;
    private bool _placed;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();
        _screen = (RectTransform)transform;

        if (Line == null || Label == null)
        {
            Debug.LogWarning("CalloutPrompt: the Line or the Label is not linked.", this);
            Sleep();
            return;
        }

        _lineRect = Line.rectTransform;
        _labelRect = Label.rectTransform;
        _material = new Material(Line.material);
        Line.material = _material;

        if (Owner == null) Sleep();
    }

    private void OnDestroy()
    {
        ButtonPrompt.DeviceChanged -= WriteLabel;
        if (_material != null) Destroy(_material);
    }

    // message: {button} is replaced by the button of "action" on the device in use ("[{button}] JUMP" -> "[A] JUMP")
    public void Show(Object owner, CC_ELEMENTO player, InputAction action, string message)
    {
        if (Line == null || Label == null || player == null) return;

        Owner = owner;
        _player = player;
        _action = action;
        _message = message;
        _newMessage = true;
        if (_camera == null) _camera = CameraView.GameCamera();

        if (enabled) return;

        _placed = false;
        _canvas.enabled = true;
        enabled = true;
        ButtonPrompt.DeviceChanged += WriteLabel;
    }

    // Only the hint that shows the callout can hide it
    public void Hide(Object owner)
    {
        if (Owner == owner) Owner = null;
    }

    private void Sleep()
    {
        ButtonPrompt.DeviceChanged -= WriteLabel;
        if (_canvas != null) _canvas.enabled = false;
        enabled = false;
    }

    // Runs when the label appears and when the player changes device, never every frame (it creates a string)
    private void WriteLabel()
    {
        string button = _action != null ? ButtonPrompt.NameOf(_action) : "?";
        Label.text = _message.Replace("{button}", button).ToUpperInvariant();
        Label.fontSize = FontSize;
        Label.color = LabelColor;
        _labelSize = Label.GetPreferredValues();
        _labelRect.sizeDelta = _labelSize;
        _material.SetColor(ColorId, LineColor);
        _newMessage = false;
    }

    private void LateUpdate()
    {
        if (_camera == null || _player == null)
        {
            Owner = null;
            Sleep();
            return;
        }

        bool hidden = _line <= 0f && _text <= 0f;
        if (hidden && Owner == null)
        {
            Sleep();
            return;
        }
        if (_newMessage && _text <= 0f) WriteLabel();

        // ---- where the ball is, in canvas units from the middle of the screen ----
        Vector2 size = _screen.rect.size;
        Vector3 world = _player.BallCenterPosition;
        Vector2 ball = OnCanvas(world, size);
        float radius = Vector2.Distance(ball, OnCanvas(world + _camera.transform.right * BallRadius, size)) + BallGap;

        // ---- the side with enough room ----
        float angle = Angle * Mathf.Deg2Rad;
        Vector2 reach = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius + DiagonalLength);
        float flat = Mathf.Max(HorizontalLength, _labelSize.x + 2f * LabelInset);
        Vector2 room = reach + new Vector2(flat, LabelGap + _labelSize.y);
        Vector2 limit = size * 0.5f - Vector2.one * ScreenMargin;

        Vector2 side = hidden ? Vector2.one : _side;   // a new callout prefers up and right
        side.x = BestSide(side.x, ball.x, room.x, limit.x);
        side.y = BestSide(side.y, ball.y, room.y, limit.y);
        if (hidden) _side = side;

        // ---- in / out: the line first, then the label. Back in the ball before a change of side. ----
        bool show = Owner != null && !_newMessage && side == _side;
        float dt = Time.deltaTime;
        if (show)
        {
            _line = Mathf.MoveTowards(_line, 1f, dt / DrawTime);
            if (_line >= 1f) _text = Mathf.MoveTowards(_text, 1f, dt / LabelFadeTime);
        }
        else
        {
            _text = Mathf.MoveTowards(_text, 0f, dt / LabelFadeTime);
            if (_text <= 0f) _line = Mathf.MoveTowards(_line, 0f, dt / HideTime);
        }

        // ---- follow: a light delay, never more than MaxLag ----
        if (!_placed || FollowTime <= 0f)
        {
            _follow = ball;
            _followSpeed = Vector2.zero;
            _placed = true;
        }
        else if (dt > 0f)
            _follow = Vector2.SmoothDamp(_follow, ball, ref _followSpeed, FollowTime, Mathf.Infinity, dt);
        _follow = ball + Vector2.ClampMagnitude(_follow - ball, MaxLag);

        // ---- the 3 points: elbow, end, dot. The elbow moves in if the label would leave the screen. ----
        Vector2 elbow = _follow + Vector2.Scale(_side, reach);
        elbow.x = _side.x > 0f ? Mathf.Clamp(elbow.x, -limit.x, limit.x - flat) : Mathf.Clamp(elbow.x, flat - limit.x, limit.x);
        float tall = LabelGap + _labelSize.y;
        elbow.y = _side.y > 0f ? Mathf.Clamp(elbow.y, -limit.y, limit.y - tall) : Mathf.Clamp(elbow.y, tall - limit.y, limit.y);
        Vector2 end = elbow + new Vector2(_side.x * flat, 0f);
        Vector2 dot = ball + (elbow - ball).normalized * radius;

        Draw(ball, dot, elbow, end);
        _labelRect.anchoredPosition = elbow + new Vector2(_side.x * flat * 0.5f, _side.y * (LabelGap + _labelSize.y * 0.5f));
    }

    private void Draw(Vector2 ball, Vector2 dot, Vector2 elbow, Vector2 end)
    {
        // the square only grows (a new size rebuilds its little mesh)
        float need = 2f * (Mathf.Max(Mathf.Abs(end.x - ball.x), Mathf.Abs(end.y - ball.y)) + LineRoom);
        if (need > _quad)
        {
            _quad = need + 60f;
            _lineRect.sizeDelta = new Vector2(_quad, _quad);
            _material.SetVector(SizeId, new Vector4(_quad, _quad, 0f, 0f));
        }

        _lineRect.anchoredPosition = ball;
        dot -= ball;
        elbow -= ball;
        end -= ball;
        _material.SetVector(StartId, new Vector4(dot.x, dot.y, elbow.x, elbow.y));
        _material.SetVector(EndId, new Vector4(end.x, end.y, 0f, 0f));

        // Flashes OFF: nothing is drawn on, the line fades like the label
        float k = _line * _line * (3f - 2f * _line);
        bool flashes = GameSettings.Flashes;
        _material.SetFloat(DrawnId, flashes || _line <= 0f ? k : 1f);
        _material.SetFloat(AlphaId, flashes ? Mathf.Clamp01(_line * 5f) : k);
        Label.canvasRenderer.SetAlpha(_text);   // no text rebuild, no garbage
    }

    // Keep the side we are on while it fits; change only if the other one has more room
    private static float BestSide(float side, float ball, float room, float limit)
    {
        bool fits = side * ball + room <= limit;
        bool otherIsBetter = side * ball > 0f;   // the ball is in the half of the screen we point to
        return !fits && otherIsBetter ? -side : side;
    }

    private Vector2 OnCanvas(Vector3 world, Vector2 size)
    {
        Vector3 view = _camera.WorldToViewportPoint(world);
        return new Vector2((view.x - 0.5f) * size.x, (view.y - 0.5f) * size.y);
    }
}
