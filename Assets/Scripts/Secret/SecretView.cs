using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// The look of the BAD SECTORS (the secret levels). ONE per scene, in LEVEL_TEMPLATE_SECRET. It changes only what the camera shows:
//   1) Flat    : the camera has no perspective and no tilt. The level is really 2D. Same framing as a normal level, Camera Zones work.
//   2) Pixels  : the whole picture is drawn in big pixels (SecretPixel.shader). The menus and the HUD stay sharp.
//   3) Look    : the theme of the portal (SecretLook): 8 colors, the background, the light of the ball. One slot changes the whole level.
//   4) Sky     : paints the background (SecretSky.shader) once per game pixel, and moves it slower than the level.
//   5) Arrival : the purple ball puts itself together at the start of the level. Never after a death.
//   6) Diamonds and cracked walls: they get their look by themselves when the level starts (the Level Table Builder can only put
//                ONE material on an object, they need two). Nothing to do after a build. In the Editor they look normal until Play.
// The prefabs, the colliders and the controls are the ones of every other level: nothing is made twice.
//
// THE LIGHT: the blocks and the background read the place of the ball from BallGlow (on the Player). When the ball dies,
// its light stays where it died until the respawn: the screen never goes dark.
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

    [Header("Look")]
    [Tooltip("The theme of the portal: colors, background, light. Nothing else to touch.")]
    public SecretLook Look;
    [Tooltip("Same theme, other background: other fins, chains and holes. Give each level of a portal its own number.")]
    [Range(0, 50)] public int Variation = 1;
    [Tooltip("The light of the ball. 0 = the fairness test: everything the player needs must still be easy to find.")]
    [Range(0f, 1.5f)] public float BallLight = 1f;
    [Tooltip("How much the background follows the camera: 0 = not at all, 1 = like the level. X = sideways, Y = up and down.")]
    public Vector2 SkyMoves = new Vector2(0.3f, 0.1f);

    [Header("Flat")]
    [Tooltip("On = real 2D. Off = the camera of the normal levels (you see the side of the blocks).")]
    public bool Flat = true;
    [Tooltip("Width of the picture, in world units, when the camera is at its normal distance (32). 24 = 384 pixels = each one is 5 x 5 on a 1080p screen. A Camera Zone that goes farther shows more.")]
    [Range(12f, 48f)] public float WidthShown = 24f;

    [Header("Pixels")]
    public bool Pixels = true;
    [Tooltip("Pixels in one world unit. The bricks are made for 16: keep it.")]
    [Range(4, 32)] public int PixelsPerUnit = 16;

    [Header("Arrival of the ball")]
    [Tooltip("Seconds for the ball to put itself together. 0 = it is there at once.")]
    [Range(0f, 3f)] public float ArrivalTime = 0.7f;
    [Tooltip("The dark ball of the tutorial cannot fall in cells like the other skins: it grows instead. Untick it if you give these levels another ball.")]
    public bool ArrivalGrows = true;

    [Header("Diamonds and cracks (they dress themselves at the start)")]
    [Tooltip("The gem. Empty = the diamonds keep the look of the normal levels.")]
    public Material DiamondMaterial;
    [Tooltip("The small glow around the gem. Empty = no glow.")]
    public Material DiamondGlowMaterial;
    [Tooltip("The cracks drawn over a dash wall (DashWall_Cracked). Empty = the white cracks of the normal levels.")]
    public Material CrackMaterial;

    private const string GlowShader = "Elemento/PickupGlow";
    private const float NormalDistance = 32f;   // Camera Distance of CameraRig
    private const float SkyFloor = 108f;        // the row of the sky at the height 0 of the world
    private static readonly int ColorsId = Shader.PropertyToID("_SecretColors");
    private static readonly int LightId = Shader.PropertyToID("_SecretLight");
    private static readonly int FarId = Shader.PropertyToID("_SecretFar");
    private static readonly int SkyLightId = Shader.PropertyToID("_SecretSkyLight");
    private static readonly int SkyPlaceId = Shader.PropertyToID("_SecretSkyPlace");
    private static readonly int SkyViewId = Shader.PropertyToID("_SecretSkyView");
    private static readonly int SkyModeId = Shader.PropertyToID("_SecretSkyMode");
    private static readonly int SkyTexId = Shader.PropertyToID("_SecretSkyTex");
    private static readonly int DepthId = Shader.PropertyToID("_SecretDepth");

    // the black hole has the same violet in every theme
    private static readonly Color32[] HoleColors =
    {
        new Color32(0xd9, 0xb8, 0xff, 255), new Color32(0x8f, 0x62, 0xd8, 255), new Color32(0x55, 0x36, 0x92, 255), new Color32(0x2d, 0x1a, 0x55, 255)
    };
    private static readonly Vector4[] Colors = new Vector4[12];   // used again each time: no garbage
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int ShiftId = Shader.PropertyToID("_Shift");

    private Camera _camera;
    private UniversalAdditionalCameraData _cameraData;
    private CinemachineCamera _vcam;
    private CinemachinePositionComposer _composer;
    private PixelPass _pass;
    private Material _pixels;      // our own copies: the assets on disk never change
    private Material _sky;
    private Material _skyFrom;    // the asset _sky was copied from
    private RenderTexture _skyPicture;
    private CommandBuffer _paintSky;
    private int _wideMade, _highMade;   // size of the small pictures. They only grow: no new picture at each step of a zoom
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
        DressDiamonds();
        DressCracks();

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
            CopySky();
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
        if (_skyPicture != null) { _skyPicture.Release(); Destroy(_skyPicture); }
        if (_paintSky != null) _paintSky.Release();
    }

    private void LateUpdate()
    {
        if (Flat != _flatNow) SetFlat(Flat);
        Zoom();
        if (Look != null && Look.Background != null && Look.Background != _skyFrom && Sky != null) CopySky();

        bool pixels = Pixels && _pass != null;
        Listen(pixels);
        // the smoothing of the edges would blur the pixels
        AntialiasingMode smooth = pixels ? AntialiasingMode.None : _wasSmooth;
        if (_cameraData.antialiasing != smooth) _cameraData.antialiasing = smooth;

        Arrive();
    }

    // ------------------------------------------------------------------
    // DIAMONDS: here and not in Start, because a diamond you already own makes its ghost from this look in its own Start
    // ------------------------------------------------------------------
    private void DressDiamonds()
    {
        if (DiamondMaterial == null) return;
        foreach (Diamond diamond in FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (Renderer look in diamond.GetComponentsInChildren<Renderer>(true))
            {
                if (look is ParticleSystemRenderer || look.sharedMaterial == null) continue;

                if (look.TryGetComponent(out NeonShapeMesh _)) look.sharedMaterial = DiamondMaterial;
                else if (look.sharedMaterial.shader.name == GlowShader && DiamondGlowMaterial != null) look.sharedMaterial = DiamondGlowMaterial;
                else look.gameObject.SetActive(false);   // the white light inside the glass: this gem is solid. (The object, not the renderer: a respawn turns the renderers back on)
            }
        }
    }

    // the cracks still grow with each hit: that number is not in the material
    private void DressCracks()
    {
        if (CrackMaterial == null) return;
        foreach (DestructibleObject wall in FindObjectsByType<DestructibleObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (wall.CrackRenderer != null) wall.CrackRenderer.sharedMaterial = CrackMaterial;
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
        return Mathf.Max(0.1f, distance * (_flatNow ? WidthShown * 0.5f / NormalDistance : _widthPerDistance));
    }

    // ------------------------------------------------------------------
    // LOOK
    // ------------------------------------------------------------------
    // our own copy of the background of the theme: the asset on disk never changes
    private void CopySky()
    {
        Material from = Look != null && Look.Background != null ? Look.Background : Sky.sharedMaterial;
        if (from == null) return;
        if (_sky != null) Destroy(_sky);
        _skyFrom = from;
        _sky = new Material(from);
        Sky.sharedMaterial = _sky;
        if (_paintSky != null) { _paintSky.Release(); _paintSky = null; }   // it was made for the old copy
    }

    // colors and light, for all the secret shaders
    public void SendLook()
    {
        if (Look == null || Look.Colors == null || Look.Colors.Length < 8) return;
        for (int i = 0; i < 8; i++) Colors[i] = Look.Colors[i].linear * Look.Brightness;
        Colors[7] *= Look.Glow;
        for (int i = 0; i < HoleColors.Length; i++) Colors[8 + i] = ((Color)HoleColors[i]).linear * Look.Brightness;
        Shader.SetGlobalVectorArray(ColorsId, Colors);

        // no ball in the Scene view: an even light, so a level is easy to build
        Shader.SetGlobalVector(LightId, new Vector4(Look.LightRadius, Look.LightStrength * BallLight, Application.isPlaying ? 0f : 1f, Variation));
        Shader.SetGlobalVector(FarId, new Vector4(Look.TopEdgeFar, Look.SideEdgeFar, Look.BricksFar, Look.BackgroundFar));
        Shader.SetGlobalVector(SkyLightId, new Vector4(Look.LightOnBackground, 0f, 0f, 0f));
    }

#if UNITY_EDITOR
    // the Scene view shows the theme without Play
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        Shader.SetGlobalFloat(SkyModeId, 0f);
        SendLook();
        if (Sky != null && Look != null && Look.Background != null && Sky.sharedMaterial != Look.Background) Sky.sharedMaterial = Look.Background;
    }
#endif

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

    // pixels on the screen. Height of the view x 16: a wider view shows MORE pixels, never bigger ones
    private Vector2 PixelsShown(Camera camera)
    {
        float high = camera.orthographic ? camera.orthographicSize * 2f : HalfWidthSeen() * 2f / camera.aspect;
        high *= PixelsPerUnit;
        return new Vector2(high * camera.aspect, high);
    }

    private void SendView(ScriptableRenderContext context, Camera camera)
    {
        if (!this) return;
        if (camera != _camera)
        {
            Shader.SetGlobalFloat(SkyModeId, 0f);   // the Scene view draws the sky by itself
            return;
        }

        SendLook();
        Vector2 shown = PixelsShown(camera);
        int wide = (Mathf.CeilToInt(shown.x) + 32) / 32 * 32;   // at least one more: the pixels slide with the world
        int high = (Mathf.CeilToInt(shown.y) + 32) / 32 * 32;
        _wideMade = Mathf.Max(_wideMade, wide);
        _highMade = Mathf.Max(_highMade, high);

        // the sky has its own grid of pixels, slower than the world
        if (_sky == null) return;
        Vector2 place = camera.transform.position;
        Vector2 slow = Vector2.Scale(place, SkyMoves);
        Vector2 start = slow * PixelsPerUnit - shown * 0.5f + new Vector2(0f, SkyFloor);
        Vector2 first = new Vector2(Mathf.Floor(start.x), Mathf.Floor(start.y));
        Vector2 toWorld = place - slow - new Vector2(0f, SkyFloor / PixelsPerUnit);
        Shader.SetGlobalVector(SkyPlaceId, new Vector4(first.x, first.y, toWorld.x, toWorld.y));
        Shader.SetGlobalVector(SkyViewId, new Vector4(shown.x, shown.y, start.x - first.x, start.y - first.y));

        // the big pixels add the sky themselves, where nothing is in front of it (they cannot see that with MSAA)
        UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
        bool smooth = camera.allowMSAA && pipeline != null && pipeline.msaaSampleCount > 1;
        Shader.SetGlobalFloat(SkyModeId, _listening && !smooth ? 1f : 2f);

        PaintSky();
        context.ExecuteCommandBuffer(_paintSky);
    }

    private void PaintSky()
    {
        if (_skyPicture == null || _skyPicture.width != _wideMade || _skyPicture.height != _highMade)
        {
            if (_skyPicture != null) { _skyPicture.Release(); Destroy(_skyPicture); }
            _skyPicture = new RenderTexture(_wideMade, _highMade, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "SecretSky", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            _skyPicture.Create();
            Shader.SetGlobalTexture(SkyTexId, _skyPicture);
            if (_paintSky != null) { _paintSky.Release(); _paintSky = null; }
        }
        if (_paintSky != null) return;   // the orders are always the same: written once

        _paintSky = new CommandBuffer { name = "Secret Sky" };
        _paintSky.SetRenderTarget(_skyPicture, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
        _paintSky.DrawProcedural(Matrix4x4.identity, _sky, 1, MeshTopology.Triangles, 3);
    }

    private void AddPass(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _camera) return;

        Vector2 shown = PixelsShown(camera);
        _pass.Wide = _wideMade;
        _pass.High = _highMade;
        _pixels.SetVector(CellsId, new Vector4(shown.x, shown.y, _wideMade, _highMade));

        // where the middle of the world falls in the grid of pixels: the grid moves with it
        Vector3 middle = camera.WorldToViewportPoint(Vector3.zero);
        float x = middle.x * shown.x, y = middle.y * shown.y;
        int cellX = Mathf.FloorToInt(x), cellY = Mathf.FloorToInt(y);
        _pixels.SetVector(ShiftId, new Vector4(x - cellX, y - cellY, Mathf.Repeat(-cellX, 4f), Mathf.Repeat(-cellY, 4f)));

        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
    }

    // the picture becomes small, then big again with hard pixels. Before Bloom: the neon still glows.
    private class PixelPass : ScriptableRenderPass
    {
        private class SmallData
        {
            public TextureHandle Source;
            public TextureHandle Depth;
            public Material Material;
        }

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
            desc.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;   // alpha = the sky is open here
            TextureHandle small = graph.CreateTexture(desc);

            using (var builder = graph.AddRasterRenderPass("Secret Small", out SmallData data))
            {
                data.Source = source;
                data.Depth = resources.activeDepthTexture;
                data.Material = _material;
                builder.UseTexture(data.Source);
                builder.UseTexture(data.Depth);
                builder.SetRenderAttachment(small, 0);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (SmallData d, RasterGraphContext graphContext) =>
                {
                    graphContext.cmd.SetGlobalTexture(DepthId, d.Depth);
                    Blitter.BlitTexture(graphContext.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, 0);
                });
            }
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
