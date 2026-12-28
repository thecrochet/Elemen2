using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The show of ISO.EXE when a skin is bought (REBUILD, 5 s), and the little jump when an owned one is worn (0.6 s).
// The skin and the money are already saved when it starts: it is only a show, stopping it at any moment loses nothing.
//
// ShopTerminal drives it: StartBuying / StartWear, Tick and Draw every frame, Skip, Cancel. Everything runs on the time
// given by the terminal, because the game is frozen (Time.timeScale = 0).
//
// HOW IT WORKS FOR EVERY SKIN: a twin of the big ball, far below the hub, wears the same skin and is photographed
// by its own small camera, from the same angle. From the first frame, 384 pieces wearing this photo take the exact place of
// the real ball (ShopPieces.shader, one mesh). They break, fly and come back; the missing ones arrive in gold.
// ShopGlitch.shader makes the light in the middle, then shows the photo with the light of the snap. No skin shader knows about it.
// That camera only works from the start to a little after the snap, and for one frame when the shop opens
// (so the browser prepares the shaders before the first purchase).
//
// It sits on the ShopKiosk. Its parts are made by GameObject > Elemento > Hub > Skin Shop Buying Animation,
// which never erases the values below. The push of the camera is on ShopCamera.
[DisallowMultipleComponent]
public class ShopSynthesis : MonoBehaviour
{
    [Header("Times (seconds from the purchase)")]
    [Tooltip("The ball loses its colour and starts to shake.")]
    [Min(0f)] public float UnstableAt = 0.45f;
    [Tooltip("The diamonds reach the middle, the ball breaks into its pieces.")]
    [Min(0f)] public float BreakAt = 0.95f;
    [Tooltip("The first piece leaves to come back.")]
    [Min(0f)] public float ReturnAt = 1.5f;
    [Tooltip("The first gold square leaves to come back.")]
    [Min(0f)] public float GoldAt = 1.95f;
    [Tooltip("The last gold square is in its place.")]
    [Min(0f)] public float LastPieceAt = 2.75f;
    [Tooltip("Everything stops, only the gold lines between the pieces glow.")]
    [Min(0f)] public float StopAt = 2.82f;
    [Tooltip("The ball is whole, the light comes back.")]
    [Min(0.1f)] public float SnapAt = 3f;
    [Min(0f)] public float StampAt = 3.12f;
    [Tooltip("The jump. The list moves the skin to the stable ones.")]
    [Min(0f)] public float JumpAt = 3.55f;
    [Tooltip("The player has control again.")]
    [Min(0f)] public float EndAt = 5f;
    [Tooltip("The A button does nothing before this, so a double press does not skip the show. Then: jump to the snap. After the snap: the end.")]
    [Min(0f)] public float SkipFrom = 0.5f;
    [Tooltip("Seconds after the snap for the band of light to go up the ball. Then the real ball replaces its picture.")]
    [Range(0.05f, 0.5f)] public float SettleTime = 0.35f;

    [Header("Diamonds")]
    [Tooltip("Seconds between two diamonds.")]
    [Min(0f)] public float DiamondStep = 0.03f;
    [Tooltip("From the bank to the spiral.")]
    [Min(0.05f)] public float DiamondFlight = 0.34f;
    [Tooltip("The point that bends their way, in a 1920 x 1080 picture, from the top left.")]
    public Vector2 DiamondBend = new Vector2(1010f, 120f);
    [Tooltip("Size of the spiral (ball radius = 1).")]
    [Range(1f, 2f)] public float SpiralSize = 1.22f;
    [Tooltip("Turns per second.")]
    [Range(-3f, 3f)] public float SpiralSpeed = 0.8f;
    [Tooltip("Seconds to dive into the middle of the ball, just before it breaks.")]
    [Range(0.05f, 0.5f)] public float DiveTime = 0.2f;

    [Header("The ball")]
    [Range(0f, 1f)] public float RoomDark = 0.7f;
    [Tooltip("How much colour it loses.")]
    [Range(0f, 1f)] public float Grey = 0.9f;
    [Tooltip("The biggest shake (units).")]
    [Min(0f)] public float Shake = 0.09f;

    [Header("The pieces")]
    [Tooltip("How far they fly (ball radius = 1).")]
    [Range(1.2f, 3f)] public float Spread = 2f;
    [Tooltip("Seconds for one piece to come back.")]
    [Range(0.1f, 1f)] public float PieceFlight = 0.45f;
    [Tooltip("Off = the ball is rebuilt from the bottom to the top. On = from the top to the bottom.")]
    public bool TopFirst;
    [Tooltip("The light of a piece that lands. Never with the option Flashes off.")]
    [Range(0f, 2f)] public float LandLight = 0.7f;
    [Tooltip("The warm light in the middle.")]
    [Range(0f, 2f)] public float CoreLight = 1f;
    [Range(0f, 2f)] public float GoldLines = 1f;

    [Header("The snap")]
    [Tooltip("Never with the option Flashes off.")]
    [Range(0f, 2f)] public float Flash = 0.42f;
    [Tooltip("Seconds for the light of the room to come back after the snap (Settle Time with the option Flashes off).")]
    [Range(0.02f, 0.5f)] public float LightTime = 0.12f;
    [Tooltip("The sound of the snap also splits the colours of the whole screen (CabinetGlass). How much of it is kept.")]
    [Range(0f, 1f)] public float ScreenSplit = 0.12f;
    [Min(0.05f)] public float RingTime = 0.7f;
    [Min(0.05f)] public float SparkTime = 0.8f;

    [Header("The jump")]
    [Min(0f)] public float JumpHeight = 0.8f;
    [Min(0.1f)] public float JumpTime = 0.65f;
    [Tooltip("The ball turns around this line, one full turn.")]
    public Vector3 JumpAxis = new Vector3(1f, 0f, 0.45f);
    [Tooltip("Wearing a skin already owned: the same jump, faster.")]
    [Min(0.1f)] public float WearTime = 0.6f;
    [Min(0f)] public float WearHeight = 0.7f;

    [Header("Sounds")]
    [Tooltip("Each diamond that arrives. Its pitch climbs.")]
    public SfxType DiamondSound = SfxType.DiamondCollect;
    public Vector2 DiamondPitch = new Vector2(0.85f, 1.45f);
    [Tooltip("The ball breaks.")]
    public SfxType BreakSound = SfxType.BlockBreak;
    [Tooltip("Each group of pieces that lands. Its pitch climbs. Not used when there is a Riser.")]
    public SfxType PieceSound = SfxType.CoreChipLight;
    public Vector2 PiecePitch = new Vector2(0.75f, 1.6f);
    [Tooltip("How many groups. The last one sounds just before the last piece, so nothing is heard while everything stops.")]
    [Range(1, 20)] public int PieceSounds = 10;
    public SfxType SnapSound = SfxType.CeremonyClimax;
    public SfxType StampSound = SfxType.CoreStamp;
    public SfxType LandSound = SfxType.Land;
    [Tooltip("Optional. One sound that climbs, instead of the sounds of the pieces: it ends exactly when everything stops, and at once if the player skips. " +
             "Any length: a short one starts later, a long one starts in its middle.")]
    public AudioClip Riser;
    [Range(0f, 1f)] public float RiserVolume = 0.8f;

    [Header("Testing (Editor only)")]
    [Tooltip("Stops the show at this second, to look at it and to tune. 0 = off.")]
    [Range(0f, 5f)] public float HoldAt;

    [Header("The picture")]
    [Tooltip("Size of the picture of the ball, in pixels.")]
    [Range(256, 1024)] public int Resolution = 768;

    [Header("Parts (made by the builder)")]
    public ShopTerminal Terminal;
    [Tooltip("The ball that is photographed, far below the hub.")]
    public Renderer Twin;
    public Camera TwinCamera;
    [Tooltip("The light in the middle, then the photo with the light of the snap.")]
    public Renderer Picture;
    [Tooltip("The 384 pieces. Their mesh is made when the shop opens for the first time.")]
    public Renderer Pieces;
    public Renderer Veil;
    public ShopBurst Burst;
    public Canvas Overlay;
    public RectTransform[] Diamonds;
    public CanvasGroup Bar;
    [Tooltip("Its scale along X is the progress.")]
    public RectTransform BarFill;
    public TMP_Text StateText;
    public CanvasGroup Stamp;
    public RectTransform StampBand;
    public RectTransform StampWords;
    public TMP_Text StableText;
    public TMP_Text SecuredText;

    // a skin is being bought: the list waits
    public bool IsBuying => _act == Act.Buy;

    private enum Act { None, Buy, Wear }

    private const float PictureRoom = 1.25f;   // the ball fills 1 / 1.25 of its picture
    private const float QuadRoom = 1.7f;       // the quad is bigger than the picture: room for the light
    private const int VeilOrder = 10;          // drawn after the room...
    private const int PiecesOrder = 12;        // ...then what stays bright
    private const int HolesOrder = 13;
    private const int PictureOrder = 14;
    private const int BurstOrder = 15;

    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");
    private static readonly int PictureId = Shader.PropertyToID("_Picture");
    private static readonly int ExtentId = Shader.PropertyToID("_Extent");
    private static readonly int BallRadiusId = Shader.PropertyToID("_BallRadius");
    private static readonly int ShowId = Shader.PropertyToID("_Show");
    private static readonly int LightId = Shader.PropertyToID("_Light");
    private static readonly int BandId = Shader.PropertyToID("_Band");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int AmountId = Shader.PropertyToID("_Amount");
    private static readonly int ModeId = Shader.PropertyToID("_Mode");
    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int TimesId = Shader.PropertyToID("_Times");
    private static readonly int FlightId = Shader.PropertyToID("_Flight");
    private static readonly int FloatId = Shader.PropertyToID("_Float");
    private static readonly int EyeRightId = Shader.PropertyToID("_EyeRight");
    private static readonly int EyeUpId = Shader.PropertyToID("_EyeUp");
    private static readonly int EyeBackId = Shader.PropertyToID("_EyeBack");

    private Act _act;
    private float _time;
    private bool _flashes;
    private bool _unstable, _broken, _snapped, _stamped, _secured, _landed;
    private int _bankFrom, _bankTo, _bankShown;
    private int _arrived;             // diamonds
    private int _piecesHeard;
    private int _warm;                // 0 = not yet, 1 = this frame, 2 = done

    private MaterialPropertyBlock _block;
    private RenderTexture _picture;
    private Image[] _diamondImages;
    private Mesh _piecesMesh;
    private readonly List<Vector4> _piecePlaces = new List<Vector4>();
    private readonly ShopCells.Kind[] _wholeBall = new ShopCells.Kind[ShopCells.Count];   // no hole at all
    private Vector4 _float = Vector4.one;
    private bool _holesReady;         // the pieces know the holes of this skin
    private AudioSource _riserSource;
    private bool _riserPlayed;

    private ShopStage Stage => Terminal.Stage;

    // ------------------------------------------------------------------
    // READY / GIVE BACK
    // ------------------------------------------------------------------
    private void Awake()
    {
        HideAll();
    }

    private void OnDisable()
    {
        GiveBack();
    }

    private void OnDestroy()
    {
        if (_piecesMesh != null) Destroy(_piecesMesh);
    }

    // the window lost the focus: straight to the end. The shop stays open
    private void OnApplicationFocus(bool focused)
    {
        if (!focused && _act != Act.None) End();
    }

    // the shop opens
    public void Open(ShopTerminal terminal)
    {
        Terminal = terminal;
        if (!IsComplete())
        {
            Debug.LogWarning("ShopSynthesis: parts are missing, skins are bought without the show. Run GameObject > Elemento > Hub > Skin Shop Buying Animation.", this);
            return;
        }

        _block ??= new MaterialPropertyBlock();
        Burst.Prepare();
        if (_piecesMesh == null)
        {
            _piecesMesh = ShopCells.MakePieces(_piecePlaces);
            Pieces.GetComponent<MeshFilter>().sharedMesh = _piecesMesh;
        }
        PrepareRiser();
        if (_diamondImages == null)
        {
            _diamondImages = new Image[Diamonds.Length];
            for (int i = 0; i < Diamonds.Length; i++) _diamondImages[i] = Diamonds[i].GetComponent<Image>();
        }

        // over the slate, also after the shop was drawn again
        Overlay.transform.SetAsLastSibling();

        if (_picture == null)
        {
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            _picture = new RenderTexture(Resolution, Resolution, 16, format) { name = "ShopTwin", antiAliasing = 4 };
        }
        TwinCamera.targetTexture = _picture;
        _warm = 0;
    }

    private bool IsComplete()
    {
        return isActiveAndEnabled && Terminal != null && Twin != null && TwinCamera != null && Picture != null && Pieces != null
               && Veil != null && Burst != null
               && Overlay != null && Diamonds != null && Bar != null && BarFill != null && Stamp != null && StampBand != null && StampWords != null;
    }

    // the shop is closed: also gives the memory of the picture back
    public void GiveBack()
    {
        Cancel();
        if (_picture == null) return;
        if (TwinCamera != null) TwinCamera.targetTexture = null;
        _picture.Release();
        Destroy(_picture);
        _picture = null;
    }

    // THE ONLY WAY OUT: the end, the shop that closes, another skin chosen, an error. Everything is as before. Safe to call twice
    public void Cancel()
    {
        if (_riserSource != null && _riserSource.isPlaying) _riserSource.Stop();

        bool was = _act != Act.None;
        _act = Act.None;
        if (_warm == 1) _warm = 2;
        HideAll();
        if (!was || Terminal == null) return;

        if (Terminal.Stage != null) Terminal.Stage.Calm();
        ShowButton(true);
    }

    private void HideAll()
    {
        if (TwinCamera != null) TwinCamera.enabled = false;
        if (Twin != null) Twin.enabled = false;
        if (Picture != null) Picture.enabled = false;
        if (Pieces != null) Pieces.enabled = false;
        if (Veil != null) Veil.enabled = false;
        if (Burst != null) Burst.Hide();
        if (Overlay != null) Overlay.enabled = false;
    }

    private void ShowButton(bool on)
    {
        if (Terminal.Button != null && Terminal.Button.gameObject.activeSelf != on) Terminal.Button.gameObject.SetActive(on);
    }

    // ------------------------------------------------------------------
    // START / SKIP / END
    // ------------------------------------------------------------------
    // the money before and after. False = no show (a part is missing)
    public bool StartBuying(int bankFrom, int bankTo)
    {
        Cancel();
        if (_picture == null || !IsComplete()) return false;

        Begin(Act.Buy);
        _unstable = _broken = _snapped = _stamped = _secured = _landed = false;
        _bankFrom = _bankShown = bankFrom;
        _bankTo = bankTo;
        _arrived = 0;
        _piecesHeard = 0;
        _riserPlayed = false;

        Terminal.WriteBank(bankFrom);
        ShowButton(false);
        _holesReady = false;

        StateText.enabled = false;
        if (Terminal.PriceText != null)
        {
            // just after the price
            RectTransform price = Terminal.PriceText.rectTransform;
            StateText.rectTransform.anchoredPosition =
                new Vector2(price.anchoredPosition.x + Terminal.PriceText.preferredWidth + 16f, StateText.rectTransform.anchoredPosition.y);
        }
        StateText.text = Terminal.StabilizingWord;
        Stamp.alpha = 0f;
        Bar.alpha = 1f;
        BarFill.localScale = new Vector3(0f, 1f, 1f);
        foreach (Image diamond in _diamondImages) diamond.enabled = false;
        Overlay.enabled = true;
        return true;
    }

    public void StartWear()
    {
        Cancel();
        if (_picture == null || !IsComplete()) return;
        Begin(Act.Wear);
        _landed = false;
    }

    private void Begin(Act act)
    {
        _act = act;
        _time = 0f;
        _flashes = GameSettings.Flashes;
        _warm = 2;
    }

    // the player presses A during the show
    public void Skip()
    {
        if (_act != Act.Buy || _time < SkipFrom) return;
        if (_time >= SnapAt)
        {
            End();
            return;
        }

        // the diamonds and the pieces are over, without their sounds
        _time = SnapAt;
        _arrived = Diamonds.Length;
        _broken = true;
        _piecesHeard = PieceSounds;
        StopRiser();
    }

    // the show is over, or stops now: the skin is in its place in the list
    private void End()
    {
        bool secure = _act == Act.Buy && !_secured;
        Cancel();
        if (secure) Terminal.Secure();
    }

    // ------------------------------------------------------------------
    // EVERY FRAME, 1: the clock, and what happens once. Before ShopStage.Move
    // ------------------------------------------------------------------
    public void Tick(float dt)
    {
        if (_act == Act.None) return;

        // the right ball is still rolling in: it hurries, the clock waits
        if (Stage.IsRolling)
        {
            Stage.HurryUp();
            return;
        }

        _time += dt;
#if UNITY_EDITOR
        if (HoldAt > 0f && _act == Act.Buy) _time = Mathf.Min(_time, HoldAt);
#endif

        if (_act == Act.Wear)
        {
            Jump(_time / WearTime, WearHeight);
            if (_time >= WearTime) End();
            return;
        }

        if (!_snapped) PlayRiser();
        CountDiamonds();

        if (!_unstable && _time >= UnstableAt)
        {
            _unstable = true;
            StateText.enabled = true;
        }
        if (!_broken && _time >= BreakAt)
        {
            _broken = true;
            Sfx.Play(BreakSound);
        }
        if (_broken && !_snapped) PieceSoundsClimb();

        Stage.Still = !_snapped && _time >= StopAt;
        if (!_snapped && _time >= SnapAt)
        {
            _snapped = true;
            Stage.Still = false;
            StopRiser();
            PlaySnap();
            Terminal.ShowBall();   // it is owned now: no more holes
            if (_flashes) Terminal.View.Shake();
        }
        // slow at first, the closest when everything stops. After the snap the camera jumps back by itself
        if (!_snapped)
        {
            float push = Mathf.Clamp01(_time / Mathf.Max(StopAt, 0.01f));
            Terminal.View.Push(push * push * (3f - 2f * push));
        }
        if (!_stamped && _time >= StampAt)
        {
            _stamped = true;
            StableText.text = Terminal.StableWord;
            SecuredText.text = Terminal.SecuredWords();
            Sfx.Play(StampSound);
        }
        if (!_secured && _time >= JumpAt)
        {
            _secured = true;
            StateText.enabled = false;
            ShowButton(true);
            Terminal.Secure();
        }
        if (_time >= EndAt)
        {
            End();
            return;
        }

        if (_time >= JumpAt) Jump((_time - JumpAt) / JumpTime, JumpHeight);

        MoveWords();
    }

    private void Jump(float t, float height)
    {
        if (t >= 1f)
        {
            Stage.JumpOffset = Vector3.zero;
            Stage.JumpTurn = Quaternion.identity;
            if (_landed) return;
            _landed = true;
            Sfx.Play(LandSound);
            return;
        }

        Stage.JumpOffset = new Vector3(0f, 4f * height * t * (1f - t), 0f);
        Stage.JumpTurn = Quaternion.AngleAxis(360f * Mathf.SmoothStep(0f, 1f, t), JumpAxis);
    }

    // their sounds, and the money. Where they are: DrawDiamonds
    private void CountDiamonds()
    {
        int left = 0;
        for (int i = 0; i < Diamonds.Length; i++)
        {
            float t = (_time - i * DiamondStep) / DiamondFlight;
            if (t > 0f) left++;
            if (t < 1f || _arrived != i) continue;
            _arrived++;
            Sfx.Play(DiamondSound, Mathf.Lerp(DiamondPitch.x, DiamondPitch.y, Diamonds.Length > 1 ? i / (Diamonds.Length - 1f) : 1f));
        }

        // the bank goes down with each one that leaves
        int money = left >= Diamonds.Length ? _bankTo : _bankFrom - (_bankFrom - _bankTo) * left / Mathf.Max(Diamonds.Length, 1);
        if (money == _bankShown) return;
        _bankShown = money;
        Terminal.WriteBank(money);
    }

    // from the bank to a spiral around the ball, then into its middle. After the camera has moved
    private void DrawDiamonds(float radius)
    {
        Vector2 from = new Vector2(760f, 146f);
        if (Terminal.BankIcon != null)
        {
            Vector2 icon = Terminal.BankIcon.anchoredPosition;   // from the top left of the same 1920 x 1080 picture
            from = new Vector2(icon.x + Terminal.BankIcon.sizeDelta.x * 0.5f, -icon.y + Terminal.BankIcon.sizeDelta.y * 0.5f);
        }

        Vector3 middle = Stage.BigBall.position;
        Vector3 toBall = middle - Terminal.View.ShotCamera.transform.position;
        Vector2 heart = Terminal.View.ToPicture(middle, 0f, out bool _);
        Vector2 side = Terminal.View.ToPicture(middle + Terminal.View.ShotCamera.transform.right * radius, 0f, out bool _);
        float outline = (side - heart).magnitude;

        for (int i = 0; i < Diamonds.Length; i++)
        {
            float t = (_time - i * DiamondStep) / DiamondFlight;
            float dive = Mathf.Clamp01((_time - BreakAt + DiveTime) / DiveTime);
            bool flies = t > 0f && dive < 1f && !_snapped;
            if (_diamondImages[i].enabled != flies) _diamondImages[i].enabled = flies;
            if (!flies) continue;

            float along = Diamonds.Length > 1 ? i / (Diamonds.Length - 1f) : 0f;
            float angle = (along * 1.35f + _time * SpiralSpeed) * Mathf.PI * 2f;
            float height = Mathf.Lerp(1.05f, -0.45f, along);
            Vector3 place = new Vector3(Mathf.Cos(angle), height, Mathf.Sin(angle)) * (radius * SpiralSize);
            place *= 1f - dive * dive * dive;
            Vector2 to = Terminal.View.ToPicture(middle + place, toBall.magnitude, out bool front);
            bool hidden = !front && (to - heart).magnitude < outline;

            float way = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            Vector2 at = Vector2.Lerp(Vector2.Lerp(from, DiamondBend, way), Vector2.Lerp(DiamondBend, to, way), way);
            Diamonds[i].anchoredPosition = new Vector2(at.x, -at.y);
            Diamonds[i].localScale = Vector3.one * (Mathf.Lerp(1f, front ? 0.95f : 0.75f, way) * (1f - 0.6f * dive));
            _diamondImages[i].canvasRenderer.SetAlpha(Mathf.Clamp01(way * 7f - 0.1f) * (hidden && dive <= 0f ? Mathf.Lerp(1f, 0.12f, way) : 1f));
        }
    }

    private void MoveWords()
    {
        BarFill.localScale = new Vector3(Mathf.Clamp01(_time / SnapAt), 1f, 1f);

        float leave = Mathf.Clamp01((EndAt - _time) / 0.25f);
        if (Bar.alpha != leave) Bar.alpha = leave;

        float open = Mathf.Clamp01((_time - StampAt) / 0.14f);
        if (open <= 0f) return;
        float alpha = open * leave;
        if (Stamp.alpha != alpha) Stamp.alpha = alpha;
        StampBand.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, open), 1f);
        StampWords.localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, open * open);
    }

    // ------------------------------------------------------------------
    // THE CLIMBING SOUND
    // ------------------------------------------------------------------
    private void PieceSoundsClimb()
    {
        if (Riser != null || _piecesHeard >= PieceSounds) return;
        // from the first piece that lands to a little before the last one
        float t = PieceSounds > 1 ? _piecesHeard / (PieceSounds - 1f) : 1f;
        if (_time < Mathf.Lerp(ReturnAt + PieceFlight * 0.5f, LastPieceAt - 0.06f, t)) return;
        _piecesHeard++;
        Sfx.Play(PieceSound, Mathf.Lerp(PiecePitch.x, PiecePitch.y, t));
    }

    private void PrepareRiser()
    {
        if (Riser == null) return;
        if (_riserSource == null)
        {
            _riserSource = gameObject.AddComponent<AudioSource>();
            _riserSource.playOnAwake = false;
            _riserSource.spatialBlend = 0f;
            _riserSource.ignoreListenerPause = true;   // like the menu sounds of Sfx
        }
        _riserSource.clip = Riser;
        if (Riser.loadState == AudioDataLoadState.Unloaded) Riser.LoadAudioData();
    }

    // it ends when everything stops: "place" = where the clip must be now
    private void PlayRiser()
    {
        if (Riser == null || _riserSource == null) return;
        float place = _time - (StopAt - Riser.length);
        if (place < 0f || place >= Riser.length) return;

        if (!_riserPlayed)
        {
            _riserPlayed = true;
            float master = Sfx.Instance != null ? Sfx.Instance.MasterVolume : 1f;
            _riserSource.volume = RiserVolume * master * GameSettings.SfxVolume / GameSettings.MaxVolume;
            _riserSource.time = place;
            _riserSource.Play();
        }
        else if (_riserSource.isPlaying && Mathf.Abs(_riserSource.time - place) > 0.08f)
        {
            _riserSource.time = place;   // a slow frame: the sound waits for the picture, or catches up
        }
    }

    // the glass of the screen answers this sound: softer here, only for this one call
    private void PlaySnap()
    {
        CabinetGlass glass = CabinetGlass.Instance;
        float strength = glass != null ? glass.ReactionStrength : 0f;
        if (glass != null) glass.ReactionStrength = strength * ScreenSplit;
        Sfx.Play(SnapSound);
        if (glass != null) glass.ReactionStrength = strength;
    }

    private void StopRiser()
    {
        _riserPlayed = true;
        if (_riserSource != null && _riserSource.isPlaying) _riserSource.Stop();
    }

    // ------------------------------------------------------------------
    // EVERY FRAME, 2: the picture of the ball, the dark room, the ring. After ShopStage.Move: the ball and the camera are in place
    // ------------------------------------------------------------------
    public void Draw()
    {
        if (_act == Act.None)
        {
            WarmUp();
            return;
        }
        if (Stage.IsRolling) return;

        float radius = Stage.BigBall.lossyScale.x * 0.5f;
        if (_act == Act.Wear)
        {
            PlaceBurst(_time / RingTime, 1f, radius);
            return;
        }

        DrawDiamonds(radius);
        float settled = Mathf.Clamp01((_time - SnapAt) / SettleTime);
        if (settled >= 1f)
        {
            // the real ball again
            Stage.HideBall = false;
            if (Picture.enabled)
            {
                Picture.enabled = false;
                Twin.enabled = false;
                TwinCamera.enabled = false;
                Veil.enabled = false;
                if (Stage.Flaws != null) Stage.Flaws.Hide(false, false, 0);
            }
        }
        else
        {
            Stage.HideBall = true;
            float room = _snapped ? 1f - Mathf.Clamp01((_time - SnapAt) / (_flashes ? LightTime : SettleTime)) : Mathf.Clamp01(_time / 0.35f);
            TakePhoto();
            PlaceVeil(room * RoomDark);

            if (_snapped)
            {
                Pieces.enabled = false;
                PlacePicture(1f, 0f, settled, _flashes ? Flash * (1f - settled) * (1f - settled) : 0f);
            }
            else
            {
                PlacePieces(1f);
                // the warm light: it is born with the break, and closed in little by little
                float light = Mathf.Clamp01((_time - BreakAt + DiveTime * 0.5f) / 0.12f) * Mathf.Clamp01((StopAt - _time) / 0.3f);
                PlacePicture(0f, light * CoreLight * (0.92f + 0.08f * Mathf.Sin(_time * 17f)), 1f, 0f);
            }
        }

        if (_snapped) PlaceBurst((_time - SnapAt) / RingTime, (_time - SnapAt) / SparkTime, radius);
    }

    // one frame, invisible, while the camera flies to the shop: the shaders are ready before the first purchase
    private void WarmUp()
    {
        if (_warm == 1)
        {
            _warm = 2;
            HideAll();
        }
        if (_warm != 0 || _picture == null || Terminal == null || !Terminal.IsOpen || Terminal.View.Amount < 0.5f || Stage.BigBall == null) return;

        _warm = 1;
        TakePhoto();
        PlacePieces(0f);
        PlacePicture(0f, 0f, 1f, 0f);
        PlaceVeil(0f);
        PlaceBurst(1f, 1f, Stage.BigBall.lossyScale.x * 0.5f);
    }

    // the twin is photographed as the shop camera sees the big ball
    private void TakePhoto()
    {
        Transform ball = Stage.BigBall;
        Transform eye = Terminal.View.ShotCamera.transform;
        Vector3 toBall = ball.position - eye.position;
        float distance = toBall.magnitude;
        float diameter = ball.lossyScale.x;
        float half = diameter * 0.5f * PictureRoom;
        Quaternion look = Quaternion.LookRotation(toBall, eye.up);

        // the very same mesh as the two big balls (ShopSphere): the outline does not change
        if (Twin.TryGetComponent(out MeshFilter twin) && ball.TryGetComponent(out MeshFilter real) && twin.sharedMesh != real.sharedMesh)
            twin.sharedMesh = real.sharedMesh;
        if (Twin.sharedMaterial != Stage.BallLook) Twin.sharedMaterial = Stage.BallLook;
        Twin.transform.rotation = ball.rotation;
        Twin.transform.localScale = ball.localScale;
        _block.Clear();
        _block.SetFloat(ExtraTimeId, Stage.Clock);
        Twin.SetPropertyBlock(_block);
        Twin.enabled = true;

        TwinCamera.transform.SetPositionAndRotation(Twin.transform.position - toBall, look);
        TwinCamera.fieldOfView = 2f * Mathf.Atan(half / distance) * Mathf.Rad2Deg;
        TwinCamera.nearClipPlane = Mathf.Max(distance - diameter, 0.05f);
        TwinCamera.farClipPlane = distance + diameter;
        TwinCamera.enabled = true;
    }

    // the pieces stand exactly on the ball: each one finds its part of the photo in the shader. size 0 = nothing to see
    private void PlacePieces(float size)
    {
        Transform ball = Stage.BigBall;
        Transform eye = Terminal.View.ShotCamera.transform;
        Vector3 toBall = ball.position - eye.position;
        Quaternion look = Quaternion.LookRotation(toBall, eye.up);
        float radius = ball.lossyScale.x * 0.5f;

        ShopFlaws flaws = Stage.Flaws;
        if (!_holesReady && size > 0f)
        {
            _holesReady = true;
            bool holes = flaws != null && flaws.Cells != null;
            ShopCells.SetKinds(_piecesMesh, _piecePlaces, holes ? flaws.Cells.Kinds : _wholeBall);
            _float = holes ? flaws.Float : Vector4.one;
        }
        if (flaws != null)
        {
            // until it breaks, its holes stay on the ball, above the dark room
            if (!_broken) _float = flaws.Float;
            flaws.Hide(size > 0f, _broken && size > 0f, size > 0f ? HolesOrder : 0);
        }

        Vector3 shake = Vector3.zero;
        if (_unstable && !_broken)
        {
            float unstable = Mathf.Clamp01((_time - UnstableAt) / Mathf.Max(BreakAt - UnstableAt, 0.01f));
            float strength = Shake * (0.25f + 0.75f * unstable * unstable);
            shake.x = (Mathf.PerlinNoise(_time * 27f, 3.1f) - 0.5f) * 2f * strength;
            shake.y = (Mathf.PerlinNoise(7.7f, _time * 31f) - 0.5f) * 1.4f * strength;
        }
        // the real ball shakes too (nobody sees it): its holes are its children
        if (size > 0f) ball.position += look * shake;

        Pieces.transform.SetPositionAndRotation(ball.position, ball.rotation);
        Pieces.transform.localScale = ball.localScale;
        _block.Clear();
        _block.SetTexture(PictureId, _picture);
        _block.SetFloat(ModeId, 1f);
        _block.SetFloat(ClockId, _time);
        _block.SetVector(TimesId, new Vector4(BreakAt, ReturnAt, GoldAt, LastPieceAt));
        _block.SetVector(FlightId, new Vector4(PieceFlight, Spread, TopFirst ? 1f : 0f, size));
        _block.SetVector(LightId, new Vector4(
            Grey * Mathf.Clamp01((_time - UnstableAt) / 0.08f),
            _flashes ? LandLight : 0f,
            GoldLines * Mathf.Clamp01((_time - LastPieceAt) / Mathf.Max(StopAt - LastPieceAt, 0.01f)), 0f));
        _block.SetVector(FloatId, _float);
        Vector3 right = look * Vector3.right, up = look * Vector3.up, back = look * Vector3.back;
        _block.SetVector(EyeRightId, new Vector4(right.x, right.y, right.z, toBall.magnitude));
        _block.SetVector(EyeUpId, new Vector4(up.x, up.y, up.z, radius * PictureRoom));
        _block.SetVector(EyeBackId, new Vector4(back.x, back.y, back.z, radius));
        Pieces.SetPropertyBlock(_block);
        Pieces.sortingOrder = PiecesOrder;
        Pieces.enabled = true;
    }

    // the quad stands in the middle of the ball, turned to the camera: pieces pass in front of its light and behind it
    private void PlacePicture(float show, float light, float band, float flash)
    {
        Transform ball = Stage.BigBall;
        Transform eye = Terminal.View.ShotCamera.transform;
        Transform quad = Picture.transform;
        quad.SetPositionAndRotation(ball.position, Quaternion.LookRotation(ball.position - eye.position, eye.up));
        quad.localScale = Vector3.one * (ball.localScale.x * PictureRoom * QuadRoom);
        _block.Clear();
        _block.SetTexture(PictureId, _picture);
        _block.SetFloat(ExtentId, QuadRoom);
        _block.SetFloat(BallRadiusId, 1f / PictureRoom);
        _block.SetFloat(ShowId, show);
        _block.SetFloat(LightId, light);
        _block.SetFloat(BandId, band);
        _block.SetFloat(FlashId, flash);
        Picture.SetPropertyBlock(_block);
        Picture.sortingOrder = PictureOrder;
        Picture.enabled = true;
    }

    private void PlaceVeil(float amount)
    {
        Veil.transform.position = Stage.BigBall.position;   // always in the picture, so it is always drawn
        _block.Clear();
        _block.SetFloat(AmountId, amount);
        Veil.SetPropertyBlock(_block);
        Veil.sortingOrder = VeilOrder;
        Veil.enabled = true;
    }

    private void PlaceBurst(float ring, float sparks, float radius)
    {
        if (ring >= 1f && sparks >= 1f && _warm != 1)
        {
            Burst.Hide();
            return;
        }
        Burst.transform.position = Stage.BallPlace;   // not the ball: it jumps
        Burst.Show(Mathf.Clamp01(ring), Mathf.Clamp01(sparks), radius, _act == Act.Buy, BurstOrder);
    }
}
