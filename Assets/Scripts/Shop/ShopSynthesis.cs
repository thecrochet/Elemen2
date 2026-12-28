using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The show of ISO.EXE when a skin is bought (3.9 s), and the little jump when an owned one is worn (0.6 s).
// The skin and the money are already saved when it starts: it is only a show, stopping it at any moment loses nothing.
//
// ShopTerminal drives it: StartBuying / StartWear, Tick and Draw every frame, Skip, Cancel. Everything runs on the time
// given by the terminal, because the game is frozen (Time.timeScale = 0).
//
// HOW THE GLITCH WORKS FOR EVERY SKIN: a twin of the big ball, far below the hub, wears the same skin and is photographed
// by its own small camera, from the same angle. The picture takes the exact place of the real ball, and ShopGlitch.shader
// takes the colour away, cuts the copies and makes the flash. No skin shader knows about it.
// That camera only works from the start to a little after the snap, and for one frame when the shop opens
// (so the browser prepares the shaders before the first purchase).
//
// It sits on the ShopKiosk. Its parts are made by GameObject > Elemento > Hub > Skin Shop Buying Animation,
// which never erases the values below.
[DisallowMultipleComponent]
public class ShopSynthesis : MonoBehaviour
{
    [Header("Times (seconds from the purchase)")]
    [Tooltip("The ball loses its colour and starts to shake.")]
    [Min(0f)] public float UnstableAt = 0.6f;
    [Tooltip("It shrinks for an instant.")]
    [Min(0f)] public float ShrinkAt = 1.9f;
    [Tooltip("It comes back in full colour.")]
    [Min(0.1f)] public float SnapAt = 2f;
    [Min(0f)] public float StampAt = 2.1f;
    [Tooltip("The jump. The list moves the skin to the stable ones.")]
    [Min(0f)] public float JumpAt = 2.6f;
    [Tooltip("The player has control again.")]
    [Min(0f)] public float EndAt = 3.9f;
    [Tooltip("The A button does nothing before this, so a double press does not skip the show. Then: jump to the snap. After the snap: the end.")]
    [Min(0f)] public float SkipFrom = 0.5f;
    [Tooltip("Seconds after the snap for the light to be back and the ball to have its size. Then the real ball replaces its picture.")]
    [Range(0.05f, 0.55f)] public float SettleTime = 0.32f;

    [Header("Diamonds")]
    [Tooltip("Seconds between two diamonds.")]
    [Min(0f)] public float DiamondStep = 0.055f;
    [Min(0.05f)] public float DiamondFlight = 0.45f;
    [Tooltip("Where they arrive, in a 1920 x 1080 picture, from the top left.")]
    public Vector2 DiamondTo = new Vector2(1235f, 480f);
    [Tooltip("The point that bends their way.")]
    public Vector2 DiamondBend = new Vector2(1010f, 200f);
    [Tooltip("How far each one is from the way of the others (pixels).")]
    [Min(0f)] public float DiamondSpread = 26f;

    [Header("The ball")]
    [Range(0f, 1f)] public float RoomDark = 0.6f;
    [Tooltip("How much colour it loses.")]
    [Range(0f, 1f)] public float Grey = 0.85f;
    [Tooltip("The biggest shake (units).")]
    [Min(0f)] public float Shake = 0.16f;
    [Tooltip("The slices change this many times per second. Never with the option Flashes off.")]
    [Range(1f, 30f)] public float SliceRate = 14f;
    [Range(0f, 1f)] public float SliceStrength = 1f;
    [Range(0.2f, 1f)] public float ShrinkSize = 0.7f;
    [Range(0f, 1f)] public float ShrinkDark = 0.75f;
    [Range(1f, 1.5f)] public float SnapSize = 1.15f;
    [Tooltip("The light of the snap. Never with the option Flashes off.")]
    [Range(0f, 2f)] public float Flash = 0.42f;
    [Tooltip("Seconds for the light of the room to come back after the snap (Settle Time with the option Flashes off).")]
    [Range(0.02f, 0.5f)] public float LightTime = 0.12f;
    [Tooltip("The sound of the snap also splits the colours of the whole screen (CabinetGlass). How much of it is kept.")]
    [Range(0f, 1f)] public float ScreenSplit = 0.12f;

    [Header("The orbits")]
    [Tooltip("Times the normal speed, at the end of the shake.")]
    [Min(1f)] public float OrbitBoost = 11f;
    [Tooltip("Degrees away from their place.")]
    [Range(0f, 90f)] public float OrbitDisorder = 36f;

    [Header("Ring and sparks")]
    [Min(0.05f)] public float RingTime = 0.7f;
    [Min(0.05f)] public float SparkTime = 0.65f;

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
    [Tooltip("The shake, closer and closer. Not used when there is a Riser.")]
    public SfxType ShakeSound = SfxType.ChargeGain;
    public Vector2 ShakePitch = new Vector2(0.75f, 1.75f);
    [Tooltip("Seconds between two shake sounds, at the start and at the end.")]
    public Vector2 ShakeSoundStep = new Vector2(0.24f, 0.08f);
    public SfxType SnapSound = SfxType.CeremonyClimax;
    public SfxType StampSound = SfxType.CoreStamp;
    public SfxType LandSound = SfxType.Land;
    [Tooltip("Optional. One sound that climbs, instead of the shake sounds: it ends exactly on the snap, and stops at once if the player skips. " +
             "Any length: a short one starts later, a long one starts in its middle.")]
    public AudioClip Riser;
    [Range(0f, 1f)] public float RiserVolume = 0.8f;

    [Header("Testing (Editor only)")]
    [Tooltip("Stops the show at this second, to look at it and to tune. 0 = off.")]
    [Range(0f, 3.9f)] public float HoldAt;

    [Header("The picture")]
    [Tooltip("Size of the picture of the ball, in pixels.")]
    [Range(256, 1024)] public int Resolution = 768;

    [Header("Parts (made by the builder)")]
    public ShopTerminal Terminal;
    [Tooltip("The ball that is photographed, far below the hub.")]
    public Renderer Twin;
    public Camera TwinCamera;
    [Tooltip("The picture that takes the place of the big ball.")]
    public Renderer Picture;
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
    private const float QuadRoom = 1.7f;       // the quad is bigger than the picture: room for the copies and the halo
    private const int VeilOrder = 10;          // drawn after the room...
    private const int OrbitOrder = 11;         // ...then what stays bright
    private const int PictureOrder = 12;
    private const int BurstOrder = 13;

    private static readonly int ExtraTimeId = Shader.PropertyToID("_ExtraTime");
    private static readonly int PictureId = Shader.PropertyToID("_Picture");
    private static readonly int ExtentId = Shader.PropertyToID("_Extent");
    private static readonly int BallRadiusId = Shader.PropertyToID("_BallRadius");
    private static readonly int ShowId = Shader.PropertyToID("_Show");
    private static readonly int GreyId = Shader.PropertyToID("_Grey");
    private static readonly int DarkId = Shader.PropertyToID("_Dark");
    private static readonly int SlicesId = Shader.PropertyToID("_Slices");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int AmountId = Shader.PropertyToID("_Amount");

    private Act _act;
    private float _time;
    private bool _flashes;
    private bool _unstable, _snapped, _stamped, _secured, _landed;
    private int _bankFrom, _bankTo, _bankShown;
    private int _arrived;             // diamonds
    private float _nextShakeSound;
    private int _warm;                // 0 = not yet, 1 = this frame, 2 = done

    private MaterialPropertyBlock _block;
    private RenderTexture _picture;
    private Image[] _diamondImages;
    private Renderer[] _orbits;
    private Material[] _orbitLooks, _orbitCopies;
    private int[] _orbitOrders;
    private bool _orbitsAbove;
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
        if (_orbitCopies == null) return;
        foreach (Material copy in _orbitCopies)
            if (copy != null) Destroy(copy);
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
        PrepareOrbits();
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
        return isActiveAndEnabled && Terminal != null && Twin != null && TwinCamera != null && Picture != null && Veil != null && Burst != null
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
        PutOrbitsAbove(false);
        if (!was || Terminal == null) return;

        if (Terminal.Stage != null) Terminal.Stage.Calm();
        ShowButton(true);
    }

    private void HideAll()
    {
        if (TwinCamera != null) TwinCamera.enabled = false;
        if (Twin != null) Twin.enabled = false;
        if (Picture != null) Picture.enabled = false;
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
        _unstable = _snapped = _stamped = _secured = _landed = false;
        _bankFrom = _bankShown = bankFrom;
        _bankTo = bankTo;
        _arrived = 0;
        _nextShakeSound = UnstableAt;
        _riserPlayed = false;

        Terminal.WriteBank(bankFrom);
        ShowButton(false);
        PutOrbitsAbove(true);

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

        // the diamonds and the shake are over, without their sounds
        _time = SnapAt;
        _arrived = Diamonds.Length;
        _nextShakeSound = float.MaxValue;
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
        MoveDiamonds();

        if (!_unstable && _time >= UnstableAt)
        {
            _unstable = true;
            StateText.enabled = true;
            Terminal.ShowBall();   // it is owned now: the gold orbits come
        }
        if (_unstable && !_snapped) ShakeSounds();

        if (!_snapped && _time >= SnapAt)
        {
            _snapped = true;
            StopRiser();
            PlaySnap();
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

        // the orbits: faster and faster, then back to their place
        float unstable = Mathf.Clamp01((_time - UnstableAt) / Mathf.Max(SnapAt - UnstableAt, 0.01f));
        float locked = Mathf.Clamp01((_time - SnapAt) / SettleTime);
        Stage.OrbitBoost = !_snapped ? Mathf.Lerp(1f, OrbitBoost, unstable) : Mathf.Lerp(OrbitBoost * 0.4f, 1f, locked);
        Stage.OrbitDisorder = OrbitDisorder * (!_snapped ? Mathf.Clamp01(unstable * 3f) : (1f - locked) * (1f - locked));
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

    private void MoveDiamonds()
    {
        int left = 0;
        Vector2 from = new Vector2(760f, 146f);
        if (Terminal.BankIcon != null)
        {
            Vector2 icon = Terminal.BankIcon.anchoredPosition;   // from the top left of the same 1920 x 1080 picture
            from = new Vector2(icon.x + Terminal.BankIcon.sizeDelta.x * 0.5f, -icon.y + Terminal.BankIcon.sizeDelta.y * 0.5f);
        }

        for (int i = 0; i < Diamonds.Length; i++)
        {
            float t = (_time - i * DiamondStep) / DiamondFlight;
            if (t > 0f) left++;
            bool flies = t > 0f && t < 1f && _arrived <= i;
            if (_diamondImages[i].enabled != flies) _diamondImages[i].enabled = flies;

            if (t >= 1f && _arrived == i)
            {
                _arrived++;
                Sfx.Play(DiamondSound, Mathf.Lerp(DiamondPitch.x, DiamondPitch.y, Diamonds.Length > 1 ? i / (Diamonds.Length - 1f) : 1f));
            }
            if (!flies) continue;

            // slow start, fast end, on a bent way. Each one has its own
            float way = t * t * (1.6f - 0.6f * t);
            Vector2 aside = new Vector2(Mathf.Sin(i * 2.4f), Mathf.Cos(i * 3.7f)) * DiamondSpread;
            Vector2 bend = DiamondBend + aside;
            Vector2 to = DiamondTo + aside * 1.5f;
            Vector2 place = Vector2.Lerp(Vector2.Lerp(from, bend, way), Vector2.Lerp(bend, to, way), way);
            Diamonds[i].anchoredPosition = new Vector2(place.x, -place.y);
            Diamonds[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, way);
            _diamondImages[i].canvasRenderer.SetAlpha(Mathf.Clamp01(way * 7f - 0.25f) * Mathf.Clamp01((1f - t) * 8f));
        }

        // the bank goes down with each one that leaves
        int money = left >= Diamonds.Length ? _bankTo : _bankFrom - (_bankFrom - _bankTo) * left / Mathf.Max(Diamonds.Length, 1);
        if (money == _bankShown) return;
        _bankShown = money;
        Terminal.WriteBank(money);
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
    private void ShakeSounds()
    {
        if (Riser != null || _time < _nextShakeSound || _time >= ShrinkAt) return;
        float t = Mathf.InverseLerp(UnstableAt, ShrinkAt, _time);
        Sfx.Play(ShakeSound, Mathf.Lerp(ShakePitch.x, ShakePitch.y, t));
        _nextShakeSound = _time + Mathf.Max(0.05f, Mathf.Lerp(ShakeSoundStep.x, ShakeSoundStep.y, t));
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

    // its end is on the snap: "place" = where the clip must be now
    private void PlayRiser()
    {
        if (Riser == null || _riserSource == null) return;
        float place = _time - (SnapAt - Riser.length);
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
                PutOrbitsAbove(false);
            }
        }
        else
        {
            Stage.HideBall = true;
            float unstable = Mathf.Clamp01((_time - UnstableAt) / Mathf.Max(ShrinkAt - UnstableAt, 0.01f));
            float shrink = _snapped ? 0f : Mathf.Clamp01((_time - ShrinkAt) / Mathf.Max(SnapAt - ShrinkAt, 0.01f));
            bool shaking = _unstable && !_snapped;

            float grey = shaking ? Grey * Mathf.Clamp01((_time - UnstableAt) / 0.35f) : 0f;
            float slices = shaking && _flashes ? SliceStrength * Mathf.Clamp01(unstable * 5f) * (1f - shrink) : 0f;
            float size = _snapped ? Mathf.Lerp(SnapSize, 1f, Mathf.SmoothStep(0f, 1f, settled)) : Mathf.Lerp(1f, ShrinkSize, shrink);
            float flash = _snapped && _flashes ? Flash * (1f - settled) * (1f - settled) : 0f;
            float room = _snapped ? 1f - Mathf.Clamp01((_time - SnapAt) / (_flashes ? LightTime : SettleTime)) : Mathf.Clamp01(_time / 0.35f);

            Vector2 shake = Vector2.zero;
            if (shaking)
            {
                float strength = Shake * (0.12f + 0.88f * unstable * unstable);
                shake.x = (Mathf.PerlinNoise(_time * 27f, 3.1f) - 0.5f) * 2f * strength;
                shake.y = (Mathf.PerlinNoise(7.7f, _time * 31f) - 0.5f) * 1.4f * strength;
            }
            if (size > 1f) shake.y += radius * (size - 1f);   // it grows from the podium, not into it

            TakePicture(size, shake, 1f, grey, shrink * ShrinkDark, slices, flash);
            PlaceVeil(room * RoomDark);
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
        TakePicture(1f, Vector2.zero, 0f, 0f, 0f, 0f, 0f);
        PlaceVeil(0f);
        PlaceBurst(1f, 1f, Stage.BigBall.lossyScale.x * 0.5f);
    }

    // the twin is photographed as the shop camera sees the big ball. The quad stands in the middle of the ball, turned to the camera,
    // so the orbits still pass in front of it and behind it
    private void TakePicture(float size, Vector2 shake, float show, float grey, float dark, float slices, float flash)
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

        Transform quad = Picture.transform;
        quad.SetPositionAndRotation(ball.position + look * new Vector3(shake.x, shake.y, 0f), look);
        quad.localScale = Vector3.one * (ball.localScale.x * PictureRoom * QuadRoom * size);
        _block.Clear();
        _block.SetTexture(PictureId, _picture);
        _block.SetFloat(ExtentId, QuadRoom);
        _block.SetFloat(BallRadiusId, 1f / PictureRoom);
        _block.SetFloat(ShowId, show);
        _block.SetFloat(GreyId, grey);
        _block.SetFloat(DarkId, dark);
        _block.SetFloat(SlicesId, slices);
        _block.SetFloat(SeedId, Mathf.Floor(_time * SliceRate) % 61f);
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
        Burst.transform.position = _act == Act.Wear ? Terminal.Stage.BallPlace : Stage.BigBall.position;
        Burst.Show(Mathf.Clamp01(ring), Mathf.Clamp01(sparks), radius, BurstOrder);
    }

    // ------------------------------------------------------------------
    // THE GOLD ORBITS STAY BRIGHT IN THE DARK ROOM: copies of their materials, drawn after the veil
    // ------------------------------------------------------------------
    private void PrepareOrbits()
    {
        if (_orbits != null || Stage.GoldOrbits == null) return;
        _orbits = Stage.GoldOrbits.GetComponentsInChildren<Renderer>(true);
        _orbitLooks = new Material[_orbits.Length];
        _orbitCopies = new Material[_orbits.Length];
        _orbitOrders = new int[_orbits.Length];

        for (int i = 0; i < _orbits.Length; i++)
        {
            _orbitLooks[i] = _orbits[i].sharedMaterial;
            _orbitOrders[i] = _orbits[i].sortingOrder;
            _orbitCopies[i] = new Material(_orbitLooks[i])
            {
                name = _orbitLooks[i].name + " (bright)",
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent
            };
        }
    }

    private void PutOrbitsAbove(bool above)
    {
        if (_orbits == null || _orbitsAbove == above) return;
        _orbitsAbove = above;
        for (int i = 0; i < _orbits.Length; i++)
        {
            if (_orbits[i] == null) continue;
            _orbits[i].sharedMaterial = above ? _orbitCopies[i] : _orbitLooks[i];
            _orbits[i].sortingOrder = above ? OrbitOrder : _orbitOrders[i];
        }
    }
}
