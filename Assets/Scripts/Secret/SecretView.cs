using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// The look of the BAD SECTORS (the secret levels). ONE per scene, in LEVEL_TEMPLATE_SECRET. It changes only what the camera shows:
//   1) Flat    : the camera has no perspective and no tilt. The level is really 2D. Same framing as a normal level, Camera Zones work.
//   2) Pixels  : the whole picture is drawn in big pixels (SecretPixel.shader). The menus and the HUD stay sharp.
//   3) Sky     : tells the background (SecretSky.shader) where the camera is, so its layers move.
//   4) Arrival : the purple ball puts itself together at the start of the level. Never after a death.
// The prefabs, the colliders and the controls are the ones of every other level: nothing is made twice.
//
// Everything can be changed while the game runs: untick Flat or Pixels to compare.
// Made by Elemento > Secret > Build Secret Template.
[DefaultExecutionOrder(-200)]   // the camera is flat before Cinemachine looks at it
[DisallowMultipleComponent]
[AddComponentMenu("Elemento/Secret/Secret View")]
public class SecretView : MonoBehaviour
{
    [Header("Links (made by the builder)")]
    public Material PixelMaterial;
    [Tooltip("The big quad behind the level (material M_SecretSky).")]
    public Renderer Sky;

    [Header("Flat")]
    [Tooltip("On = real 2D. Off = the camera of the normal levels (you see the side of the blocks).")]
    public bool Flat = true;

    [Header("Pixels")]
    public bool Pixels = true;
    [Tooltip("How many pixels from the bottom to the top of the screen. Smaller = bigger pixels. 270 = each pixel is 4 x 4 on a 1080p screen.")]
    [Range(120, 540)] public int PixelsHigh = 270;

    [Header("Arrival of the ball")]
    [Tooltip("Seconds for the ball to put itself together. 0 = it is there at once.")]
    [Range(0f, 3f)] public float ArrivalTime = 0.7f;
    [Tooltip("The dark ball of the tutorial cannot fall in cells like the other skins: it grows instead. Untick it if you give these levels another ball.")]
    public bool ArrivalGrows = true;

    private static readonly int ViewId = Shader.PropertyToID("_View");
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int ShiftId = Shader.PropertyToID("_Shift");

    private Camera _camera;
    private UniversalAdditionalCameraData _cameraData;
    private CinemachineCamera _vcam;
    private CinemachinePositionComposer _composer;
    private PixelPass _pass;
    private Material _pixels;      // our own copies: the assets on disk never change
    private Material _sky;
    private bool _listening;

    // how the camera was
    private bool _flatNow;
    private bool _wasPhysical;
    private float _widthPerDistance;   // half the width seen at a distance of 1
    private Quaternion _wasTurned;
    private AntialiasingMode _wasSmooth;

    private BallVisuals _ball;
    private float _arrival = -1f;      // -1 = not arriving
    private bool _arriving;

    private void Awake()
    {
        _camera = CameraView.GameCamera();
        _vcam = FindFirstObjectByType<CinemachineCamera>();
        if (_camera == null || _vcam == null)
        {
            Debug.LogWarning("SecretView: no game camera in this scene. Is LevelCore there?", this);
            enabled = false;
            return;
        }

        _composer = _vcam.GetComponent<CinemachinePositionComposer>();
        _cameraData = _camera.GetUniversalAdditionalCameraData();
        _wasPhysical = _camera.usePhysicalProperties;
        _widthPerDistance = CameraView.HalfWidth(_camera, _vcam.Lens.FieldOfView);
        _wasTurned = _vcam.transform.rotation;
        _wasSmooth = _cameraData.antialiasing;

        if (PixelMaterial != null)
        {
            _pixels = new Material(PixelMaterial);
            _pass = new PixelPass(_pixels);
        }
        else Debug.LogWarning("SecretView: no Pixel Material. Run Elemento > Secret > Build Secret Template.", this);

        if (Sky != null)
        {
            _sky = Sky.material;                                        // a copy
            Sky.localBounds = new Bounds(Vector3.zero, Vector3.one * 100000f);   // always drawn
        }

        SetFlat(Flat);
        Zoom();
    }

    private void Start()
    {
        _ball = FindFirstObjectByType<BallVisuals>();
        if (_ball != null && ArrivalTime > 0f) _arrival = 0f;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= SendView;
        Listen(false);
        if (_cameraData != null) _cameraData.antialiasing = _wasSmooth;
        EndArrival();
    }

    private void OnDestroy()
    {
        if (_pixels != null) Destroy(_pixels);
        if (_sky != null) Destroy(_sky);
    }

    private void LateUpdate()
    {
        if (Flat != _flatNow) SetFlat(Flat);
        Zoom();

        bool pixels = Pixels && _pass != null;
        Listen(pixels);
        // the smoothing of the edges would blur the pixels
        AntialiasingMode smooth = pixels ? AntialiasingMode.None : _wasSmooth;
        if (_cameraData.antialiasing != smooth) _cameraData.antialiasing = smooth;

        Arrive();
    }

    // ------------------------------------------------------------------
    // FLAT
    // ------------------------------------------------------------------
    private void SetFlat(bool flat)
    {
        _flatNow = flat;
        _camera.usePhysicalProperties = !flat && _wasPhysical;
        _camera.orthographic = flat;    // Cinemachine reads it from here
        _vcam.transform.rotation = flat ? Quaternion.identity : _wasTurned;
        _vcam.PreviousStateIsValid = false;
    }

    // a flat camera does not see more when it goes back: the distance (Camera Zones) becomes a size
    private void Zoom()
    {
        if (!_flatNow) return;
        float size = HalfWidthSeen() / _camera.aspect;
        if (!Mathf.Approximately(_vcam.Lens.OrthographicSize, size)) _vcam.Lens.OrthographicSize = size;
    }

    private float HalfWidthSeen()
    {
        float distance = _composer != null ? _composer.CameraDistance : 32f;
        return Mathf.Max(0.1f, distance * _widthPerDistance);
    }

    // ------------------------------------------------------------------
    // PIXELS AND SKY (just before the picture is drawn: the camera is at its final place, shake included)
    // ------------------------------------------------------------------
    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += SendView;
    }

    private void Listen(bool on)
    {
        if (on == _listening) return;
        _listening = on;
        if (on) RenderPipelineManager.beginCameraRendering += AddPass;
        else RenderPipelineManager.beginCameraRendering -= AddPass;
    }

    private void SendView(ScriptableRenderContext context, Camera camera)
    {
        if (!this || camera != _camera || _sky == null) return;
        float half = HalfWidthSeen();
        Vector3 place = camera.transform.position;
        _sky.SetVector(ViewId, new Vector4(place.x, place.y, half * 2f, half * 2f / camera.aspect));
    }

    private void AddPass(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _camera) return;

        float high = PixelsHigh;
        float wide = PixelsHigh * camera.aspect;
        _pass.Wide = Mathf.CeilToInt(wide) + 1;   // one more: the pixels slide with the world
        _pass.High = PixelsHigh + 1;
        _pixels.SetVector(CellsId, new Vector4(wide, high, _pass.Wide, _pass.High));

        // where the middle of the world falls in the grid of pixels: the grid moves with it
        Vector3 middle = camera.WorldToViewportPoint(Vector3.zero);
        float x = middle.x * wide, y = middle.y * high;
        int cellX = Mathf.FloorToInt(x), cellY = Mathf.FloorToInt(y);
        _pixels.SetVector(ShiftId, new Vector4(x - cellX, y - cellY, Mathf.Repeat(-cellX, 4f), Mathf.Repeat(-cellY, 4f)));

        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
    }

    // the picture becomes small, then big again with hard pixels. Before Bloom: the neon still glows.
    private class PixelPass : ScriptableRenderPass
    {
        public int Wide;
        public int High;
        private readonly Material _material;

        public PixelPass(Material material)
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
            desc.name = "_SecretBig";
            desc.clearBuffer = false;
            TextureHandle big = graph.CreateTexture(desc);

            desc.name = "_SecretSmall";
            desc.sizeMode = TextureSizeMode.Explicit;
            desc.width = Wide;
            desc.height = High;
            desc.msaaSamples = MSAASamples.None;
            desc.filterMode = FilterMode.Point;
            TextureHandle small = graph.CreateTexture(desc);

            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, small, _material, 0), "Secret Small");
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(small, big, _material, 1), "Secret Big Pixels");
            resources.cameraColor = big;
        }
    }

    // ------------------------------------------------------------------
    // ARRIVAL: only the drawn ball. The character is there from the first frame and can already move.
    // ------------------------------------------------------------------
    private void Arrive()
    {
        if (_arrival < 0f) return;

        // the first time here every Start is done: the ball knows its own size
        if (!_arriving)
        {
            _arriving = true;
            _ball.BeginFade(ArrivalGrows, 0.8f);
            _ball.FadeComeBack(ArrivalGrows);
        }

        _arrival += Mathf.Min(Time.deltaTime, 0.05f);
        if (_arrival >= ArrivalTime || _ball.Player.CurrentState == CharacterState.Dead)
        {
            EndArrival();
            return;
        }
        _ball.SetFade(1f - _arrival / ArrivalTime, Vector3.zero);
    }

    private void EndArrival()
    {
        if (_arriving && _ball != null) _ball.EndFade();
        _arriving = false;
        _arrival = -1f;
    }
}
