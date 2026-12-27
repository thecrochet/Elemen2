using UnityEngine;
using UnityEngine.UI;

// The balls of the save file page, wearing the skin equipped in each file.
// One camera, far below the hub, draws ONE ball per frame: the selected one, which turns. The others keep their last
// picture, so they stand still and cost nothing. The camera is off when the page is closed.
// Built by Elemento > UI > Add File Slots To Title Menu.
public class FileBalls : MonoBehaviour
{
    [Tooltip("The skins of the shop.")]
    public SkinCatalog Catalog;

    [Header("Parts (filled by the builder)")]
    public Camera Camera;
    public Renderer Ball;

    [Header("Look")]
    [Tooltip("Degrees per second of the selected ball.")]
    public float SpinSpeed = 28f;
    [Tooltip("Size of each picture, in pixels.")]
    [Range(64, 512)] public int Resolution = 256;
    [Tooltip("Seconds after the page opens during which every ball is drawn (its shader may still be loading).")]
    [Range(0.1f, 2f)] public float WarmUpTime = 0.5f;

    private RenderTexture[] _pictures;
    private Material[] _skins;
    private RawImage[] _images;
    private float[] _angles;
    private int _selected = -1;
    private int _drawn = -1;      // the ball the camera draws in this frame
    private int _turn;
    private float _warmUntil;
    private bool _open;

    private void Awake()
    {
        if (!_open) Close();
    }

    // The skin worn in a file. Call it inside SaveFile.LookAt(file).
    public Material EquippedSkin()
    {
        if (Catalog == null || Catalog.Count == 0) return null;
        return Catalog.Skins[Catalog.EquippedIndex].Material;
    }

    // skins: null = no ball in this row
    public void Open(RawImage[] images, Material[] skins)
    {
        if (Camera == null || Ball == null) return;

        if (_pictures == null || _pictures.Length != images.Length)
        {
            Release();
            _pictures = new RenderTexture[images.Length];
            _angles = new float[images.Length];
        }

        // a new ball shows once its picture is drawn. The ones already there stay (COPY, ERASE and NO open the page again)
        bool newBall = false;
        for (int i = 0; i < images.Length; i++)
        {
            bool same = skins[i] != null && _pictures[i] != null && _skins != null && _skins[i] == skins[i];
            if (images[i] != null) images[i].enabled = same && images[i].texture == _pictures[i];
            if (skins[i] != null && !same) newBall = true;
        }

        _images = images;
        _skins = skins;
        _selected = -1;
        TurnOff();
        if (newBall) _warmUntil = Time.unscaledTime + WarmUpTime;
        _open = true;
        enabled = true;
    }

    public void Close()
    {
        _open = false;
        TurnOff();
        enabled = false;
    }

    // -1 = no file selected (the cursor is on a button)
    public void Select(int index)
    {
        _selected = index;
    }

    private void TurnOff()
    {
        _drawn = -1;
        if (Camera != null) Camera.enabled = false;
        if (Ball != null) Ball.enabled = false;
    }

    private void LateUpdate()
    {
        if (!_open) return;

        // the picture asked for in the last frame is ready
        if (_drawn >= 0 && _images[_drawn] != null)
        {
            _images[_drawn].texture = _pictures[_drawn];
            _images[_drawn].enabled = true;
        }

        int next = HasBall(_selected) ? _selected : -1;

        // just opened: each ball in turn
        if (Time.unscaledTime < _warmUntil)
        {
            for (int i = 0; i < _skins.Length; i++)
            {
                _turn = (_turn + 1) % _skins.Length;
                if (!HasBall(_turn)) continue;
                next = _turn;
                break;
            }
        }

        if (HasBall(_selected)) _angles[_selected] += SpinSpeed * Time.unscaledDeltaTime;

        if (next < 0)
        {
            TurnOff();
            return;
        }

        Draw(next);
    }

    private bool HasBall(int index)
    {
        return index >= 0 && _skins != null && index < _skins.Length && _skins[index] != null;
    }

    private void Draw(int index)
    {
        if (_pictures[index] == null) _pictures[index] = NewPicture();

        if (_drawn != index)
        {
            Ball.sharedMaterial = _skins[index];
            Camera.targetTexture = _pictures[index];
        }

        Ball.transform.localRotation = Quaternion.Euler(14f, _angles[index], 0f);
        Ball.enabled = true;
        Camera.enabled = true;   // it draws at the end of this frame
        _drawn = index;
    }

    // with transparency, and colors brighter than white when the computer can (the browser cannot always)
    private RenderTexture NewPicture()
    {
        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;

        return new RenderTexture(Resolution, Resolution, 16, format) { name = "FileBall", antiAliasing = 4 };
    }

    private void Release()
    {
        if (Camera != null) Camera.targetTexture = null;
        if (_pictures == null) return;

        foreach (RenderTexture picture in _pictures)
        {
            if (picture == null) continue;
            picture.Release();
            Destroy(picture);
        }
        _pictures = null;
    }

    private void OnDestroy()
    {
        _open = false;
        Release();
    }
}
