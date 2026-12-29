using Elemento.Cinematics;
using UnityEngine;

// LOOK C of OVERHEAT.SYS: a wall of blocks with a long black slot and an eye that watches the ball.
// In a frenzy zone (HeatWave > Speed Zones > Intensity) or a surge, the slot opens into a mouth with teeth and gets brighter.
//
// WHAT YOU SEE IS WHAT KILLS
//   The front is made of rows (2 units tall) that slide forward and back by whole steps, with the same movement as Look B.
//   The eye section (frame, teeth, films) moves as ONE piece: a short pull back, then a bite forward.
//   This script computes the offsets in Update, keeps them in ONE array, sends that array to the shader, and answers
//   the kill of the HeatWave from it (ForwardOffsetAt). 0 = at the HeatWave position, never in front of it.
//   An open mouth kills at the line of its front. The leaning blocks and the flying cubes go past the edge,
//   but BEHIND the ball, and they are darker: decoration.
//   Select this object to see the real kill edge as a line (Scene view, or Game view with Gizmos on, in Play mode too).
//
// HOW IT IS MADE
//   Blocks : one mesh, one draw call. The shader Elemento/Boss/HeatBossWall moves every block. This script only sends a few numbers.
//            The wall is a tall piece that repeats for ever, so it always fills the screen, at any height of the level.
//   Eye    : a plate behind the hole. It shows two Code-Visual films (calm and frenzy). No film yet = a simple drawn eye.
//
// SETUP: GameObject > Elemento > Hazards > Heat Wave: Build Look C (eye wall). It builds and wires everything.
[ExecuteAlways]
[DefaultExecutionOrder(-50)]   // before HeatWave (it uses our offsets), and it has its size before BossDefeatFinale measures the boss
public class HeatEyeWall : HeatWaveEdge, IResettable
{
    [Header("Parts (wired by the builder)")]
    public HeatWave Wave;
    [Tooltip("The ball. Empty = found at the start.")]
    public CC_ELEMENTO Player;
    public MeshRenderer Blocks;
    public MeshRenderer Eye;
    public CodeVisualPlayer CalmPlayer;
    public CodeVisualPlayer FrenzyPlayer;

    [Header("Films (from the Code-Visual Studio, both optional)")]
    [Tooltip("The eye in the slot. Its background must be black.")]
    public CodeVisualAsset CalmFilm;
    [Tooltip("The fire in the throat. Its background must be black.")]
    public CodeVisualAsset FrenzyFilm;
    [Tooltip("Where the pupil is in the calm film: 0,0 = bottom left, 1,1 = top right.")]
    public Vector2 CalmPupilSpot = new Vector2(0.625f, 0.5f);
    [Tooltip("Height of the whole calm film in the level (world units). Bigger = bigger pupil.")]
    [Min(0.5f)] public float CalmFilmHeight = 8.4f;
    [Tooltip("Where the white core is in the frenzy film.")]
    public Vector2 FrenzyCoreSpot = new Vector2(0.32f, 0.5f);
    [Min(0.5f)] public float FrenzyFilmHeight = 13f;

    [Header("Slot and mouth (world units)")]
    [Tooltip("Length of the slot, from the front of the wall. Long slots leave the screen on the left.")]
    [Min(4f)] public float SlotLength = 14f;
    [Min(0.4f)] public float SlotHeight = 3f;
    [Tooltip("Height of the mouth at the front when it is fully open.")]
    [Min(1f)] public float MouthHeight = 12f;

    [Header("Watching the ball")]
    [Tooltip("Seconds the eye takes to reach the height of the ball.")]
    [Min(0.01f)] public float FollowTime = 0.35f;
    [Tooltip("The pupil is this far behind the front when the ball is close, and when it is far.")]
    [Min(1f)] public float PupilNear = 3f;
    [Min(1f)] public float PupilFar = 7f;
    [Tooltip("Distance of the ball that counts as far.")]
    [Min(1f)] public float FarDistance = 25f;

    [Header("Jagged edge (it kills. Copied from the ShardWall of Look B by the builder)")]
    [Tooltip("How far the shortest row sits behind the longest one (calm).")]
    [Min(0f)] public float JagDepth = 4f;
    [Tooltip("Size of one step. 1 = one block.")]
    [Min(0.1f)] public float Step = 1f;
    [Tooltip("How fast the edge changes (calm).")]
    [Min(0f)] public float JagSpeed = 0.9f;
    [Tooltip("Smaller = rows next to each other look alike, bigger = noisier.")]
    [Min(0.01f)] public float JagScale = 0.8f;
    [Tooltip("At full frenzy the jag depth is multiplied by 1 + this.")]
    [Min(0f)] public float FrenzyJagDepthBonus = 0.75f;
    [Tooltip("At full frenzy the grinding speed is multiplied by 1 + this.")]
    [Min(0f)] public float FrenzyJagSpeedBonus = 1.5f;
    [Tooltip("Seconds a row or the eye takes to slide one step. 0 = it jumps. The kill follows the slide.")]
    [Range(0f, 0.3f)] public float StepTime = 0.06f;
    [Tooltip("Time between two bites of the eye, on the clock of the rows. 3 = 3.3 seconds when calm, 1.3 in full frenzy (with Jag Speed 0.9).")]
    [Min(0.5f)] public float LungeLength = 3f;

    [Header("Movement (only the look)")]
    [Tooltip("How much a surge (the boss catching up) opens the mouth. Frenzy zones open it fully.")]
    [Range(0f, 1f)] public float SurgeOpens = 0.35f;
    [Tooltip("How much faster the blocks move in frenzy.")]
    [Min(0f)] public float FrenzySpeed = 1.5f;
    [Tooltip("Small turns of the front rows. They never move the front more than 0.1 away from the kill.")]
    [Range(0f, 1f)] public float RowTilt = 1f;
    [Tooltip("How far the top leans over the player (behind him, harmless). 0 = a flat wall.")]
    [Range(0f, 20f)] public float Lean = 7f;
    [Tooltip("How far the cubes fly.")]
    [Range(0f, 30f)] public float CubeReach = 12f;

    [Header("Size of the wall")]
    [Range(10, 60)] public int WallWidth = 40;
    [Tooltip("Must be taller than what the camera shows. The piece repeats for ever. Always an even number (the rows are 2 tall).")]
    [Range(30, 120)] public int PieceHeight = 80;
    [Tooltip("Another number = another arrangement of the blocks.")]
    public int Arrangement = 7;

    [Header("Preview in the editor (no effect in the game)")]
    [Range(0f, 1f)] public float PreviewOpen = 0f;
    public float PreviewHeight = 3f;

    private static readonly int EyeYId = Shader.PropertyToID("_EyeY");
    private static readonly int ViewYId = Shader.PropertyToID("_ViewY");
    private static readonly int PupilXId = Shader.PropertyToID("_PupilX");
    private static readonly int PupilYId = Shader.PropertyToID("_PupilY");
    private static readonly int CoreXId = Shader.PropertyToID("_CoreX");
    private static readonly int OpenId = Shader.PropertyToID("_Open");
    private static readonly int RageId = Shader.PropertyToID("_Rage");
    private static readonly int ClockId = Shader.PropertyToID("_Clock");
    private static readonly int ChunkHeightId = Shader.PropertyToID("_ChunkHeight");
    private static readonly int SlotLengthId = Shader.PropertyToID("_SlotLength");
    private static readonly int SlotHalfId = Shader.PropertyToID("_SlotHalf");
    private static readonly int JawOpenId = Shader.PropertyToID("_JawOpen");
    private static readonly int TiltId = Shader.PropertyToID("_Tilt");
    private static readonly int EyeXId = Shader.PropertyToID("_EyeX");
    private static readonly int RowOffsetsId = Shader.PropertyToID("_RowOffsets");
    private static readonly int BandHalfId = Shader.PropertyToID("_BandHalf");
    private static readonly int WallEdgeId = Shader.PropertyToID("_WallEdge");
    private static readonly int LeanId = Shader.PropertyToID("_Lean");
    private static readonly int CubeReachId = Shader.PropertyToID("_CubeReach");
    private static readonly int CalmFilmId = Shader.PropertyToID("_CalmFilm");
    private static readonly int RageFilmId = Shader.PropertyToID("_RageFilm");
    private static readonly int HasCalmId = Shader.PropertyToID("_HasCalm");
    private static readonly int HasRageId = Shader.PropertyToID("_HasRage");
    private static readonly int CalmSpotId = Shader.PropertyToID("_CalmSpot");
    private static readonly int RageSpotId = Shader.PropertyToID("_RageSpot");
    private static readonly int PlateSizeId = Shader.PropertyToID("_PlateSize");

    // right edge of the black plate: just behind the front of the eye section, so it never shows past it
    private const float PlateRight = -1.2f;
    private const float PlateDepth = 1.4f;

    private Mesh _mesh;
    private MeshFilter _filter;
    private Material _blocksMaterial;
    private Material _eyeMaterial;
    private MaterialPropertyBlock _blocksPreview;   // editor preview only, so the material files never change
    private MaterialPropertyBlock _eyePreview;
    private int _builtWidth, _builtHeight, _builtBand, _builtArrangement;
    private float _builtSlot;
    private float _eyeY, _eyeVelocity, _pupilX, _pupilVelocity;
    private float _open, _rage, _clock;
    private float _measuredY;      // the height BossDefeatFinale measured us at
    private bool _playing;
    private bool _respawned;       // LateUpdate puts everything in place at once, no slide

    // THE EDGE: the only numbers of the kill AND of the picture
    private float[] _rowOffsets = new float[0];
    private float _eyeOffset;
    private float _jagClock, _lungeClock;
    private Texture2D _rowTexture;   // the array, as the shader reads it: one pixel per row

    private int RowCount => _rowOffsets.Length;

    // length of the sliding rows: a row that is fully back still covers the start of the fixed wall
    private int Band => Mathf.Clamp(Mathf.CeilToInt(JagDepth * (1f + FrenzyJagDepthBonus)) + 1, 2, WallWidth - 4);

    // half height of the eye section now, frame included (HeatBand in the shader)
    private float BandHalf => Mathf.Lerp(SlotHeight * 0.5f, MouthHeight * 0.5f, _open) + HeatEyeWallMesh.FrameHeight;

    private void OnEnable()
    {
        PrepareRows();
        BuildMesh();
        if (!Application.isPlaying) SendPreview();
    }

    // the editor forgets private fields at every compile: without this, one mesh per compile would stay in memory
    private void OnDisable()
    {
        if (!Application.isPlaying) RemoveOwn();
    }

    private void Awake()
    {
        if (!Application.isPlaying) return;

        if (Wave == null) Wave = GetComponentInParent<HeatWave>();
        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();

        if (Wave == null || Blocks == null || Eye == null)
        {
            Debug.LogWarning("HeatEyeWall: a part is missing. Run 'Heat Wave: Build Look C' again.", this);
            enabled = false;
            return;
        }

        // own copies: the game never writes into the material files
        _blocksMaterial = Blocks.material;
        _eyeMaterial = Eye.material;
        _playing = true;

        PrepareRows();

        // the ball script is not ready in Awake: its Transform is enough here, the first Update is exact
        _eyeY = Player != null ? Player.transform.position.y - transform.position.y : PreviewHeight;
        _pupilX = -PupilFar;
        _measuredY = _eyeY;
        _respawned = true;
        SendSizes();
        SendMoving(_eyeY);

        // BossDefeatFinale measures the boss in Start. We give it a box around the EYE, not the whole wall:
        // in the finale the open mouth is then in the middle of the screen. LateUpdate puts the real size back.
        Place(_eyeY, CoreDepth * 2f, 0f);
    }

    private void Start()
    {
        if (!_playing) return;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        if (CalmPlayer != null && CalmFilm != null) CalmPlayer.Play(CalmFilm, null);
        if (FrenzyPlayer != null && FrenzyFilm != null) FrenzyPlayer.Play(FrenzyFilm, null);
    }

    private void OnDestroy()
    {
        if (_playing && RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);

        RemoveOwn();
        if (_blocksMaterial != null) Remove(_blocksMaterial);
        if (_eyeMaterial != null) Remove(_eyeMaterial);
    }

    private void RemoveOwn()
    {
        if (_mesh != null) Remove(_mesh);
        if (_rowTexture != null) Remove(_rowTexture);
        _mesh = null;
        _rowTexture = null;
    }

    private static void Remove(Object thing)
    {
        if (Application.isPlaying) Destroy(thing);
        else DestroyImmediate(thing);
    }

    // SAVE: nothing to keep, the wall follows the ball
    public void CommitState() { }

    // LOAD: after a death the ball is already at its place. Everything goes there at once, and the eye starts a new lunge.
    public void ResetObject()
    {
        _respawned = true;
        _lungeClock = 0f;
    }

    // Everything the kill needs is decided HERE, before HeatWave.Update asks for it. LateUpdate only draws it.
    private void Update()
    {
        if (!_playing) return;

        float dt = Time.deltaTime;

        // the end of the boss: BossDefeatFinale turned the HeatWave off and moves us to the camera. Mouth wide open, centered.
        bool finale = !Wave.enabled;
        float openTarget = finale ? 1f : Wave.IsCooling ? 0f : Mathf.Max(Wave.Intensity, Wave.Surge * SurgeOpens);
        _open = Mathf.MoveTowards(_open, openTarget, dt * 2.5f);
        _rage = finale ? 1f : _open;
        _clock += dt * (1f + FrenzySpeed * _rage);

        if (finale)
        {
            _eyeY = _measuredY;
        }
        else if (!Wave.IsCooling)   // when he sinks, the eye stops following
        {
            _eyeY = Mathf.SmoothDamp(_eyeY, LocalBallY(), ref _eyeVelocity, FollowTime);

            float distance = Player != null ? Player.BallCenterPosition.x - Wave.FrontX : FarDistance;
            float target = -Mathf.Lerp(PupilNear, PupilFar, distance / FarDistance);
            _pupilX = Mathf.SmoothDamp(_pupilX, target, ref _pupilVelocity, FollowTime);
        }

        MoveEdge(dt, Wave.Intensity, false);
        if (finale) _eyeOffset = 0f;
    }

    private void LateUpdate()
    {
        if (!_playing)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) SendPreview();
#endif
            return;
        }

        // the first frame, and the frame of a respawn (which can come after our Update)
        if (_respawned)
        {
            _respawned = false;
            if (Wave.enabled && !Wave.IsCooling)
            {
                _eyeY = LocalBallY();
                _eyeVelocity = 0f;
                _pupilX = -PupilFar;
                _pupilVelocity = 0f;
                _open = Mathf.Max(Wave.Intensity, Wave.Surge * SurgeOpens);
                _rage = _open;
                MoveEdge(0f, Wave.Intensity, true);
            }
        }

        SendSizes();
        SendMoving(_eyeY);
        Place(_eyeY, WallWidth, CubeReach + Lean + 4f);
        RunFilms();
    }

    // ---------- the edge: what is drawn and what kills ----------

    // How far forward the wall reaches between two world heights. The most forward part the ball touches wins.
    public override float ForwardOffsetAt(float yLow, float yHigh)
    {
        if (RowCount == 0) return 0f;

        float low = yLow - transform.position.y;
        float high = yHigh - transform.position.y;
        float best = float.NegativeInfinity;

        if (high >= _eyeY - BandHalf && low <= _eyeY + BandHalf)
            best = _eyeOffset;

        int first = RowAt(low);
        int last = RowAt(high);

        for (int row = first; row <= last; row++)
        {
            if (!VisiblePart(row, out float bottom, out float top) || high < bottom || low > top) continue;
            best = Mathf.Max(best, _rowOffsets[Wrap(row)]);
        }

        return best > float.NegativeInfinity ? best : _eyeOffset;
    }

    // rows are counted for ever up and down. The array repeats, like the picture
    private int RowAt(float localY)
    {
        return Mathf.FloorToInt((localY + PieceHeight * 0.5f) / HeatEyeWallMesh.RowHeight);
    }

    private int Wrap(int row)
    {
        int rest = row % RowCount;
        return rest < 0 ? rest + RowCount : rest;
    }

    // The eye section takes the place of the rows at its height. Same cut as in the shader (HeatPlace, kind 6).
    private bool VisiblePart(int row, out float bottom, out float top)
    {
        bottom = row * HeatEyeWallMesh.RowHeight - PieceHeight * 0.5f;
        top = bottom + HeatEyeWallMesh.RowHeight;

        if ((bottom + top) * 0.5f > _eyeY) bottom = Mathf.Max(bottom, _eyeY + BandHalf);
        else top = Mathf.Min(top, _eyeY - BandHalf);

        return top - bottom > 0.001f;
    }

    // the same movement as HeatWaveShardWall (Look B)
    private void MoveEdge(float dt, float frenzy, bool atOnce)
    {
        // running clocks, so a change of speed never makes the edge jump
        float tick = dt * JagSpeed * (1f + frenzy * FrenzyJagSpeedBonus);
        _jagClock += tick;
        _lungeClock = Mathf.Repeat(_lungeClock + tick / LungeLength, 1f);

        float depth = JagDepth * (1f + frenzy * FrenzyJagDepthBonus);
        float slide = atOnce || StepTime <= 0f ? 1f : 1f - Mathf.Exp(-3f * dt / StepTime);

        for (int i = 0; i < _rowOffsets.Length; i++)
        {
            // 0 = this row is the longest, 1 = this row is the shortest
            float noise = Mathf.PerlinNoise(i * JagScale + 17.3f, _jagClock);
            float shortness = 1f - Mathf.Clamp01((noise - 0.25f) * 2f);
            _rowOffsets[i] = SlideTo(_rowOffsets[i], shortness * depth, slide);
        }

        _eyeOffset = SlideTo(_eyeOffset, LungeShortness(_lungeClock) * depth, slide);
    }

    // whole steps, like pixels. Always between two numbers that are 0 or less, so never in front of the HeatWave
    private float SlideTo(float from, float back, float slide)
    {
        float target = -Step * Mathf.Round(back / Step);
        float next = Mathf.Lerp(from, target, slide);
        return Mathf.Abs(next - target) < 0.01f ? target : next;
    }

    // One lunge of the eye, t from 0 to 1: it holds the front, settles half way back, pulls back, waits, bites.
    // On average it sits as far back as the rows do.
    private static float LungeShortness(float t)
    {
        if (t < 0.10f) return 0f;
        if (t < 0.35f) return Mathf.Lerp(0f, 0.5f, (t - 0.10f) / 0.25f);
        if (t < 0.64f) return 0.5f;
        if (t < 0.76f) return Mathf.Lerp(0.5f, 1f, (t - 0.64f) / 0.12f);
        if (t < 0.88f) return 1f;
        float bite = (t - 0.88f) / 0.12f;
        return 1f - bite * bite;
    }

    private void PrepareRows()
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(PieceHeight / HeatEyeWallMesh.RowHeight));
        if (_rowOffsets.Length != count) _rowOffsets = new float[count];

        if (_rowTexture != null && _rowTexture.width == count) return;
        if (_rowTexture != null) Remove(_rowTexture);

        _rowTexture = new Texture2D(count, 1, TextureFormat.RFloat, false, true)
        {
            name = "HeatEyeWall rows (made by the script)",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    private float LocalBallY()
    {
        return Player != null ? Player.BallCenterPosition.y - transform.position.y : PreviewHeight;
    }

    // a film that is not visible is paused
    private void RunFilms()
    {
        ShowFilm(CalmPlayer, CalmFilm, _open < 0.6f, CalmFilmId, HasCalmId);
        ShowFilm(FrenzyPlayer, FrenzyFilm, _open > 0.02f, RageFilmId, HasRageId);
    }

    private void ShowFilm(CodeVisualPlayer player, CodeVisualAsset film, bool visible, int textureId, int hasId)
    {
        bool ready = player != null && film != null && player.Picture != null;
        _eyeMaterial.SetFloat(hasId, ready ? 1f : 0f);
        if (!ready) return;

        _eyeMaterial.SetTexture(textureId, player.Picture);
        if (player.enabled != visible) player.enabled = visible;
    }

    // ---------- numbers for the shaders ----------

    // in frenzy the light sits this deep in the throat, from the front of the eye section
    private float CoreDepth => Mathf.Max(PupilFar, SlotLength * 0.6f);

    private void ToBlocks(int id, float value)
    {
        if (_playing) _blocksMaterial.SetFloat(id, value);
        else _blocksPreview.SetFloat(id, value);
    }

    private void ToEye(int id, float value)
    {
        if (_playing) _eyeMaterial.SetFloat(id, value);
        else _eyePreview.SetFloat(id, value);
    }

    private void ToEye(int id, Vector4 value)
    {
        if (_playing) _eyeMaterial.SetVector(id, value);
        else _eyePreview.SetVector(id, value);
    }

    private void SendSizes()
    {
        ToBlocks(ChunkHeightId, PieceHeight);
        ToBlocks(SlotLengthId, SlotLength);
        ToBlocks(SlotHalfId, SlotHeight * 0.5f);
        ToBlocks(JawOpenId, MouthHeight * 0.5f);
        ToBlocks(TiltId, RowTilt);
        ToBlocks(LeanId, Lean);
        ToBlocks(CubeReachId, CubeReach);

        ToEye(SlotHalfId, SlotHeight * 0.5f);
        ToEye(WallEdgeId, -Band);
        ToEye(CalmSpotId, new Vector4(CalmPupilSpot.x, CalmPupilSpot.y, CalmFilmHeight, 0f));
        ToEye(RageSpotId, new Vector4(FrenzyCoreSpot.x, FrenzyCoreSpot.y, FrenzyFilmHeight, 0f));
    }

    private void SendMoving(float eyeY)
    {
        // the array of the kill, sent as it is
        _rowTexture.GetPixelData<float>(0).CopyFrom(_rowOffsets);   // SetPixelData would make garbage every frame
        _rowTexture.Apply(false);

        if (_playing) _blocksMaterial.SetTexture(RowOffsetsId, _rowTexture);
        else _blocksPreview.SetTexture(RowOffsetsId, _rowTexture);

        ToBlocks(EyeXId, _eyeOffset);
        ToBlocks(EyeYId, eyeY);
        ToBlocks(ViewYId, eyeY);
        ToBlocks(PupilXId, Mathf.Lerp(_pupilX, -CoreDepth, _open) + _eyeOffset);
        ToBlocks(OpenId, _open);
        ToBlocks(RageId, _rage);
        ToBlocks(ClockId, _clock);

        ToEye(PlateSizeId, new Vector4(WallWidth, PieceHeight, PlateRight + _eyeOffset, 0f));
        ToEye(BandHalfId, BandHalf);
        ToEye(EyeYId, eyeY);
        ToEye(ViewYId, eyeY);
        ToEye(PupilXId, _pupilX + _eyeOffset);
        ToEye(PupilYId, eyeY);
        ToEye(CoreXId, -CoreDepth + _eyeOffset);
        ToEye(OpenId, _open);
        ToEye(ClockId, _clock);
    }

    // the plate, and the box Unity uses to know if we are on screen. reach = how far the harmless blocks go in front
    private void Place(float viewY, float width, float reach)
    {
        Transform plate = Eye.transform;
        plate.localPosition = new Vector3(PlateRight + _eyeOffset - width * 0.5f, viewY, PlateDepth);
        plate.localScale = new Vector3(width, PieceHeight, 1f);
        Blocks.localBounds = new Bounds(new Vector3((reach - width) * 0.5f, viewY, 0f), new Vector3(width + reach, PieceHeight, 18f));
    }

    private void SendPreview()
    {
        if (Blocks == null || Eye == null) return;

        if (_blocksPreview == null)
        {
            _blocksPreview = new MaterialPropertyBlock();
            _eyePreview = new MaterialPropertyBlock();
        }

        _open = PreviewOpen;
        _rage = PreviewOpen;
        _pupilX = -PupilNear;
        _eyeY = PreviewHeight;
        PrepareRows();
        _lungeClock = 0f;   // the eye is shown at the front
        MoveEdge(0f, PreviewOpen, true);
        SendSizes();
        SendMoving(PreviewHeight);
        Place(PreviewHeight, WallWidth, CubeReach + Lean + 4f);
        Blocks.SetPropertyBlock(_blocksPreview);
        Eye.SetPropertyBlock(_eyePreview);
    }

    // ---------- the mesh ----------

    private void BuildMesh()
    {
        if (Blocks == null) return;
        if (_filter == null) _filter = Blocks.GetComponent<MeshFilter>();
        if (_filter == null) return;

        bool same = _mesh != null && _builtWidth == WallWidth && _builtHeight == PieceHeight && _builtBand == Band
                    && _builtArrangement == Arrangement && Mathf.Approximately(_builtSlot, SlotLength);
        if (same)
        {
            _filter.sharedMesh = _mesh;
            return;
        }

        if (_mesh == null) _mesh = new Mesh { name = "HeatEyeWall (made by the script)", hideFlags = HideFlags.HideAndDontSave };
        _mesh.Clear();
        HeatEyeWallMesh.Build(_mesh, WallWidth, PieceHeight, Band, SlotLength, Arrangement);
        _filter.sharedMesh = _mesh;

        _builtWidth = WallWidth;
        _builtHeight = PieceHeight;
        _builtBand = Band;
        _builtArrangement = Arrangement;
        _builtSlot = SlotLength;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (PieceHeight % 2 != 0) PieceHeight++;   // whole rows, or the repeat would show

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || !isActiveAndEnabled) return;
            PrepareRows();
            BuildMesh();
            if (!Application.isPlaying) SendPreview();
        };
    }

    // the real kill edge, from the same numbers as the kill
    private void OnDrawGizmosSelected()
    {
        if (RowCount == 0) return;

        Gizmos.color = Color.cyan;
        Vector3 last = Vector3.zero;
        bool started = false, eyeDone = false;
        int first = RowAt(_eyeY - PieceHeight * 0.5f);

        for (int row = first; row <= first + RowCount; row++)
        {
            bool above = (row + 0.5f) * HeatEyeWallMesh.RowHeight - PieceHeight * 0.5f > _eyeY;
            if (above && !eyeDone)
            {
                DrawEdge(_eyeOffset, _eyeY - BandHalf, _eyeY + BandHalf, ref last, ref started);
                eyeDone = true;
            }

            if (VisiblePart(row, out float bottom, out float top))
                DrawEdge(_rowOffsets[Wrap(row)], bottom, top, ref last, ref started);
        }
    }

    private void DrawEdge(float x, float bottom, float top, ref Vector3 last, ref bool started)
    {
        Vector3 a = transform.position + new Vector3(x, bottom, 0f);
        Vector3 b = transform.position + new Vector3(x, top, 0f);
        if (started) Gizmos.DrawLine(last, a);
        Gizmos.DrawLine(a, b);
        last = b;
        started = true;
    }
#endif
}
