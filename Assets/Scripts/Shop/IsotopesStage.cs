using System.Collections.Generic;
using UnityEngine;

// The photo place of the ISOTOPES page of the player menu (same idea as PowersStage).
//   small balls: 36 in a square block. One picture of all of them when the page opens, and one more a moment later
//                (a shader may still be loading). Then they are off.
//   big ball:    the only thing drawn while the page is open. It turns.
// The skins move by _ExtraTime, like in the shop: the game's clock is stopped. (Glass has no _ExtraTime: it stays still.)
//
// SETUP: GameObject > Elemento > UI > Isotopes Page makes it inside the menu. Leave this object switched OFF.
// At Play it leaves the menu canvas (the canvas scale would shrink it) and waits at Stage Position.
public class IsotopesStage : MonoBehaviour
{
    // a picture of a ball is this much bigger than the ball itself
    public const float PictureOverBall = 1.16f;

    [Header("Where it waits during Play")]
    [Tooltip("Far from every level and from the photo place of the POWERS page, so no other camera ever sees it.")]
    public Vector3 StagePosition = new Vector3(200f, -5000f, 0f);

    [Header("The small balls")]
    [Tooltip("On = a skin for sale shows its missing pieces, like in the shop. Off = only grey.")]
    public bool SmallHoles = true;
    [Tooltip("Pixels of one small ball.")]
    [Range(32, 192)] public int SmallSize = 96;
    [Tooltip("Seconds before the second picture.")]
    [Min(0f)] public float SecondPicture = 0.5f;

    [Header("The big ball")]
    [Range(128, 1024)] public int BigSize = 512;
    [Tooltip("Degrees per second.")]
    public float SpinSpeed = 25f;

    [Header("Parts (made by the builder)")]
    public Camera SmallCamera;
    [Tooltip("In a square block, from the top left.")]
    public Renderer[] SmallBalls;
    [Tooltip("The dark holes: a child of each small ball.")]
    public MeshFilter[] Holes;
    public Camera BigCamera;
    public MeshFilter BigBall;

    public Texture SmallPicture => _smallPicture;
    public Texture BigPicture => _bigPicture;
    // squares on each side of the block
    public int Side => Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(SmallBalls.Length)));

    private const int PictureFrames = 2;       // a camera switched on draws at the end of the frame
    private const float LongestFrame = 0.05f;  // a slow frame never makes the ball jump

    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");
    private static readonly int BlinkId = Shader.PropertyToID("_Blink");

    private bool _prepared;
    private RenderTexture _smallPicture;
    private RenderTexture _bigPicture;
    private Renderer _big;
    private Mesh _sphere;
    private MaterialPropertyBlock _block;
    private readonly Dictionary<int, Mesh> _holes = new Dictionary<int, Mesh>();   // of each skin already seen
    private MeshRenderer[] _holesLook;
    private bool[] _ballOn;
    private bool[] _holesOn;

    private float _clock;
    private float _yaw;
    private float _second;      // seconds before the second picture. Under 0 = taken
    private int _framesLeft;    // of the picture being taken

    // ------------------------------------------------------------------
    // OPEN / CLOSE (called by IsotopesPanel)
    // ------------------------------------------------------------------
    // shown = the skins of the squares, in order
    public void Open(SkinCatalog catalog, IReadOnlyList<int> shown)
    {
        gameObject.SetActive(true);
        Prepare();

        for (int i = 0; i < SmallBalls.Length; i++)
        {
            int index = i < shown.Count && !catalog.IsMystery(shown[i]) ? shown[i] : -1;
            Material look = index >= 0 ? catalog.Skins[index].Material : null;

            _ballOn[i] = look != null;
            _holesOn[i] = look != null && SmallHoles && !catalog.IsOwned(index);
            if (_ballOn[i]) SmallBalls[i].sharedMaterial = look;
            if (_holesOn[i]) Holes[i].sharedMesh = HolesOf(catalog.Skins[index], index);
        }

        _second = SecondPicture;
        TakePicture();
        BigCamera.enabled = true;
    }

    public void Close()
    {
        if (!_prepared) return;
        ShowSmall(false);
        BigCamera.enabled = false;
        gameObject.SetActive(false);
    }

    // look = null: nothing to see (the "?")
    public void ShowBig(Material look)
    {
        _yaw = 0f;   // it starts with its front to the player
        _big.enabled = look != null;
        if (look != null) _big.sharedMaterial = look;
        MoveBig();
    }

    private void TakePicture()
    {
        ShowSmall(true);
        _framesLeft = PictureFrames;
    }

    private void ShowSmall(bool on)
    {
        SmallCamera.enabled = on;
        for (int i = 0; i < SmallBalls.Length; i++)
        {
            SmallBalls[i].enabled = on && _ballOn[i];
            _holesLook[i].enabled = on && _holesOn[i];
        }
        if (!on) _framesLeft = 0;
    }

    private Mesh HolesOf(SkinCatalog.Skin skin, int index)
    {
        if (_holes.TryGetValue(index, out Mesh mesh)) return mesh;
        mesh = ShopCells.HolesOnly(skin.Id, skin.HolePattern);
        _holes.Add(index, mesh);
        return mesh;
    }

    // ------------------------------------------------------------------
    // EVERY FRAME (only while the page is open)
    // ------------------------------------------------------------------
    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);

        if (_framesLeft > 0 && --_framesLeft == 0) ShowSmall(false);
        if (_second >= 0f && _framesLeft == 0)
        {
            _second -= dt;
            if (_second < 0f) TakePicture();
        }

        _clock += dt;
        _yaw = Mathf.Repeat(_yaw + SpinSpeed * dt, 360f);
        MoveBig();
    }

    private void MoveBig()
    {
        BigBall.transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        _block.SetFloat(ExtraTimeId, _clock);
        _big.SetPropertyBlock(_block);
    }

    // ------------------------------------------------------------------
    // SETUP (once, the first time the page opens)
    // ------------------------------------------------------------------
    private void Prepare()
    {
        if (_prepared) return;
        _prepared = true;

        transform.SetParent(null, false);
        transform.SetPositionAndRotation(StagePosition, Quaternion.identity);
        transform.localScale = Vector3.one;

        _smallPicture = NewPicture("IsotopesSmall", SmallSize * Side, true);
        _bigPicture = NewPicture("IsotopesBig", BigSize, false);
        SmallCamera.targetTexture = _smallPicture;
        BigCamera.targetTexture = _bigPicture;

        _block = new MaterialPropertyBlock();
        _big = BigBall.GetComponent<Renderer>();
        _sphere = ShopSphere.Smooth(BigBall.sharedMesh, 1);
        BigBall.sharedMesh = _sphere;

        _ballOn = new bool[SmallBalls.Length];
        _holesOn = new bool[SmallBalls.Length];
        _holesLook = new MeshRenderer[Holes.Length];
        MaterialPropertyBlock still = new MaterialPropertyBlock();
        still.SetFloat(BlinkId, 0f);
        for (int i = 0; i < Holes.Length; i++)
        {
            _holesLook[i] = Holes[i].GetComponent<MeshRenderer>();
            _holesLook[i].sortingOrder = 1;   // after the ball
            _holesLook[i].SetPropertyBlock(still);
        }
    }

    // the skins are brighter than 1 and partly see-through: the picture must keep both
    private static RenderTexture NewPicture(string name, int size, bool mips)
    {
        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
        RenderTexture picture = new RenderTexture(size, size, 24, format) { name = name, antiAliasing = 4 };
        if (mips)
        {
            // drawn much smaller than they are photographed: without this the thin lines of the skins would sparkle
            picture.useMipMap = true;
            picture.filterMode = FilterMode.Trilinear;
        }
        return picture;
    }

    private void OnDestroy()
    {
        if (!_prepared) return;
        if (SmallCamera != null) SmallCamera.targetTexture = null;
        if (BigCamera != null) BigCamera.targetTexture = null;
        _smallPicture.Release();
        _bigPicture.Release();
        Destroy(_smallPicture);
        Destroy(_bigPicture);
        Destroy(_sphere);
        foreach (Mesh mesh in _holes.Values) Destroy(mesh);
    }
}
