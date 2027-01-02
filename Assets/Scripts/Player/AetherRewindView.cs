using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// What the player SEES of the Aether rewind (AetherRewind decides everything, this script only draws):
//   - the cracks of the ball: faint after the gate, the 5 colours blaze during a rewind
//   - LB / RB next to the ball, only while it is about to die
//   - the coloured line of the past (in colour behind the ball, grey ahead of it) and a small A
//   - the grey world: only the ball, its line and the danger (red) keep their colour
//
// The canvas is made by this script when the level starts. The grey is one full-screen pass, added only while it is needed:
// outside a rewind it costs nothing.
[DisallowMultipleComponent]
[DefaultExecutionOrder(2000)]   // after the camera, so the buttons stick to the ball
[RequireComponent(typeof(AetherRewind))]
[AddComponentMenu("Elemento/Player/Aether Rewind View")]
public class AetherRewindView : MonoBehaviour
{
    [Header("Links (made by the builder)")]
    [Tooltip("The cracked shell around the ball (material M_Aether_Cracks).")]
    public Renderer Shell;
    public Material GreyMaterial;
    public TMP_FontAsset Font;

    [Header("Ball")]
    [Tooltip("Strength of the cracks after an Aether gate. 0 = none.")]
    [Range(0f, 1f)] public float RestingCracks = 0.35f;
    [Tooltip("Seconds for the 5 colours to blaze, and to calm down.")]
    [Range(0.01f, 1f)] public float BlazeTime = 0.12f;

    [Header("Grey world")]
    [Tooltip("How grey it is while the ball is about to die.")]
    [Range(0f, 1f)] public float WindowGrey = 0.55f;
    [Tooltip("How grey it is during the rewind.")]
    [Range(0f, 1f)] public float RewindGrey = 0.95f;
    [Range(0.01f, 1f)] public float GreyTime = 0.12f;
    [Tooltip("Size of the circle around the ball that keeps its colours (the ball is 1).")]
    [Range(0.5f, 5f)] public float BallCircle = 1.6f;

    [Header("Buttons (the screen is 1920 x 1080)")]
    public float ButtonHeight = 92f;
    public float ButtonSpacing = 50f;
    public Color ButtonColor = Color.white;

    [Header("Line of the past")]
    public Color[] PastColors =
    {
        new Color(1f, 0.77f, 0.24f), new Color(1f, 0.35f, 0.16f), new Color(0.31f, 0.82f, 0.35f),
        new Color(0.89f, 0.97f, 1f), new Color(0.23f, 0.63f, 1f)
    };
    public Color AheadColor = new Color(0.5f, 0.47f, 0.58f, 0.6f);
    public Color DangerColor = new Color(1f, 0.25f, 0.33f);
    [Tooltip("World units between two dots.")]
    [Range(0.1f, 2f)] public float DotSpacing = 0.34f;
    public float SmallDot = 3.5f;
    public float BigDot = 7f;

    private static readonly int CrackId = Shader.PropertyToID("_Crack");
    private static readonly int FlareId = Shader.PropertyToID("_Flare");
    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int GreyId = Shader.PropertyToID("_Grey");
    private static readonly int BallId = Shader.PropertyToID("_BallCircle");

    private AetherRewind _rewind;
    private MaterialPropertyBlock _block;
    private GreyPass _pass;
    private bool _listening;

    private Canvas _canvas;
    private RectTransform _root;
    private AetherPathGraphic _line;
    private Prompt _back, _forward, _confirm;
    private bool _labelsPad;
    private bool _labelsReady;

    private float _flare;
    private float _grey;
    private Camera _camera;

    private class Prompt
    {
        public RectTransform Rect;
        public AetherBoxGraphic Box;
        public TMP_Text Label;
    }

    private void Start()
    {
        _rewind = GetComponent<AetherRewind>();
        _block = new MaterialPropertyBlock();
        if (Shell != null) Shell.enabled = false;
        if (GreyMaterial != null) _pass = new GreyPass(GreyMaterial);

        MakeCanvas();
    }

    private void OnDisable()
    {
        Listen(false);
        if (_canvas != null) _canvas.enabled = false;
        if (Shell != null) Shell.enabled = false;
        _grey = 0f;
        _flare = 0f;
    }

    private void OnDestroy()
    {
        Listen(false);
        if (_canvas != null) Destroy(_canvas.gameObject);
    }

    private void LateUpdate()
    {
        AetherRewind.Phase phase = _rewind.Current;
        bool window = phase == AetherRewind.Phase.Window;
        bool rewinding = phase == AetherRewind.Phase.Rewinding;
        float dt = Time.unscaledDeltaTime;   // the game is frozen: our own time goes on

        _flare = Mathf.MoveTowards(_flare, rewinding ? 1f : 0f, dt / BlazeTime);
        _grey = Mathf.MoveTowards(_grey, rewinding ? RewindGrey : (window ? WindowGrey : 0f), dt / GreyTime);

        DrawBall();
        DrawGrey();

        bool show = (window || rewinding) && _canvas != null;
        if (_canvas != null && _canvas.enabled != show) _canvas.enabled = show;
        if (show) DrawScreen(window, rewinding);
    }

    // ------------------------------------------------------------------
    // THE BALL
    // ------------------------------------------------------------------
    private void DrawBall()
    {
        if (Shell == null) return;

        CC_ELEMENTO player = _rewind.Player;

        // the gate made the ball Aether: faint cracks. A captured power rests in the skin of the player: no cracks.
        bool gateBall = player.CurrentPower == PowerUpType.Aether && player.AetherCharges > 0;
        float crack = gateBall ? RestingCracks : 0f;
        bool visible = (crack > 0f || _flare > 0f) && player.CurrentState != CharacterState.Dead;

        if (Shell.enabled != visible) Shell.enabled = visible;
        if (!visible) return;

        Shell.GetPropertyBlock(_block);
        _block.SetFloat(CrackId, crack);
        _block.SetFloat(FlareId, _flare);
        _block.SetFloat(ClockId, Time.unscaledTime % 1000f);
        Shell.SetPropertyBlock(_block);
    }

    // ------------------------------------------------------------------
    // THE GREY WORLD
    // ------------------------------------------------------------------
    private Camera GameCamera()
    {
        if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
        return _camera;
    }

    private void DrawGrey()
    {
        bool on = _grey > 0.001f && _pass != null && GameCamera() != null;
        Listen(on);
        if (!on) return;

        Vector3 ball = _rewind.Player.BallCenterPosition;
        Vector3 middle = _camera.WorldToViewportPoint(ball);
        Vector3 top = _camera.WorldToViewportPoint(ball + _camera.transform.up * BallCircle);

        // x, y = the ball on the screen (0 to 1), z = the circle (part of the screen's height), w = the screen's shape
        GreyMaterial.SetVector(BallId, new Vector4(middle.x, middle.y, Mathf.Abs(top.y - middle.y), _camera.aspect));
        GreyMaterial.SetFloat(GreyId, _grey);
    }

    private void Listen(bool on)
    {
        if (on == _listening) return;
        _listening = on;

        if (on) RenderPipelineManager.beginCameraRendering += AddPass;
        else RenderPipelineManager.beginCameraRendering -= AddPass;
    }

    private void AddPass(ScriptableRenderContext context, Camera camera)
    {
        if (camera == _camera)
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
    }

    // copies the picture through the grey shader, before Bloom
    private class GreyPass : ScriptableRenderPass
    {
        private readonly Material _material;

        public GreyPass(Material material)
        {
            _material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;

            TextureHandle source = resources.activeColorTexture;
            TextureDesc desc = graph.GetTextureDesc(source);
            desc.name = "_AetherGrey";
            desc.clearBuffer = false;
            TextureHandle target = graph.CreateTexture(desc);

            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, _material, 0), "Aether Grey");
            resources.cameraColor = target;
        }
    }

    // ------------------------------------------------------------------
    // THE SCREEN
    // ------------------------------------------------------------------
    private void DrawScreen(bool window, bool rewinding)
    {
        Camera cam = GameCamera();
        if (cam == null) return;

        RefreshLabels();

        Vector2 ball = ToCanvas(cam, _rewind.Player.BallCenterPosition);

        Place(_back, window, ball + new Vector2(-ButtonSpacing, ButtonHeight));
        Place(_forward, window, ball + new Vector2(ButtonSpacing, ButtonHeight));
        Place(_confirm, rewinding, ball + new Vector2(0f, ButtonHeight));

        if (_line.enabled != rewinding) _line.enabled = rewinding;
        if (rewinding) FillLine(cam);
    }

    private static void Place(Prompt prompt, bool on, Vector2 position)
    {
        if (prompt.Rect.gameObject.activeSelf != on) prompt.Rect.gameObject.SetActive(on);
        if (on) prompt.Rect.anchoredPosition = position;
    }

    private Vector2 ToCanvas(Camera cam, Vector3 world)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, cam.WorldToScreenPoint(world), null, out Vector2 local);
        return local;
    }

    private void FillLine(Camera cam)
    {
        _line.Begin();

        int count = _rewind.PathCount;
        float gap = 0f;
        int dot = 0;

        for (int i = 0; i < count; i++)
        {
            Vector3 place = _rewind.PathCenter(i);

            if (i > 0)
            {
                gap += Vector3.Distance(place, _rewind.PathCenter(i - 1));
                if (gap < DotSpacing) continue;   // the ball stood still: one dot is enough
            }

            gap = 0f;
            Color color;

            if (_rewind.PathDeadly(i)) color = DangerColor;
            else if (i <= _rewind.Cursor && PastColors.Length > 0)
                color = PastColors[Mathf.Min(i * PastColors.Length / Mathf.Max(count, 1), PastColors.Length - 1)];
            else color = AheadColor;

            _line.Dot(ToCanvas(cam, place), dot % 4 == 0 ? BigDot : SmallDot, color);
            dot++;
        }

        // the cross: where the ball was going to die
        if (count > 0) _line.Cross(ToCanvas(cam, _rewind.PathCenter(count - 1)), 11f, DangerColor);

        _line.SetVerticesDirty();
    }

    // the names follow the device in use, and the buttons typed in AetherRewind
    private void RefreshLabels()
    {
        if (_labelsReady && _labelsPad == ButtonPrompt.UsingGamepad) return;

        _labelsReady = true;
        _labelsPad = ButtonPrompt.UsingGamepad;

        SetLabel(_back, _rewind.BackAction);
        SetLabel(_forward, _rewind.ForwardAction);

        InputActionReference jump = _rewind.Player.JumpAction;
        SetLabel(_confirm, jump != null ? jump.action : null);
    }

    private static void SetLabel(Prompt prompt, InputAction action)
    {
        prompt.Label.text = ButtonPrompt.NameOf(action).ToUpperInvariant();
        float width = Mathf.Max(44f, prompt.Label.preferredWidth + 24f);
        prompt.Rect.sizeDelta = new Vector2(width, 42f);
        prompt.Box.SetVerticesDirty();
    }

    // ------------------------------------------------------------------
    // MAKING THE CANVAS (once)
    // ------------------------------------------------------------------
    private void MakeCanvas()
    {
        GameObject go = new GameObject("AetherRewindCanvas", typeof(Canvas), typeof(CanvasScaler));
        _canvas = go.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 50;
        _canvas.enabled = false;
        _root = (RectTransform)go.transform;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        RectTransform line = Child("Line", _root);
        _line = line.gameObject.AddComponent<AetherPathGraphic>();
        _line.raycastTarget = false;

        _back = MakePrompt("Back");
        _forward = MakePrompt("Forward");
        _confirm = MakePrompt("Confirm");
    }

    private Prompt MakePrompt(string label)
    {
        Prompt prompt = new Prompt { Rect = Child(label, _root) };
        prompt.Rect.sizeDelta = new Vector2(56f, 42f);

        prompt.Box = prompt.Rect.gameObject.AddComponent<AetherBoxGraphic>();
        prompt.Box.color = ButtonColor;
        prompt.Box.raycastTarget = false;

        RectTransform text = Child("Label", prompt.Rect);
        text.sizeDelta = new Vector2(200f, 42f);

        TextMeshProUGUI tmp = text.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) tmp.font = Font;
        tmp.fontSize = 22f;
        tmp.color = ButtonColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        prompt.Label = tmp;

        prompt.Rect.gameObject.SetActive(false);
        return prompt;
    }

    private static RectTransform Child(string label, Transform parent)
    {
        GameObject go = new GameObject(label, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }
}
