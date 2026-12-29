using Elemento.Cinematics;
using UnityEngine;

// THE WATCHERS of OVERHEAT.SYS: eyes that open in the rows of the HeatWaveShardWall and look at the ball.
//
// IT ONLY READS THE WALL. The rows, their movement and the kill stay in HeatWaveShardWall and HeatWave: nothing here can kill.
// Each eye sits on a row and slides with it.
//
//   Calm   : the eye of the row at the height of the ball is open. Change height: it closes, another one opens.
//            Smaller eyes further back stay half open and blink.
//   Frenzy : (HeatWave > Speed Zones > Intensity) all the eyes near the ball open wide and the main one fills with fire.
//   Chase  : (Chase Morph) far away, the films are drawn with small characters. When he gets close they break suddenly into big ones.
//   Front  : a thin bright line on the front of each row, in the plane of the ball. On the screen it is exactly the kill line.
//
// COST: one mesh and one draw call for all the eyes and lines. The shader places them from 3 lists.
//
// SETUP: GameObject > Elemento > Hazards > Heat Wave: Add Watchers. It builds and wires everything.
[DefaultExecutionOrder(-40)]   // after HeatWaveShardWall (-50) gave the rows their size, before BossDefeatFinale measures the boss
public class HeatWaveWatchers : MonoBehaviour, IResettable
{
    // rows that can have eyes around the ball: 8 above, 8 below, and its own. The camera shows 14 rows at most.
    private const int RowsAround = 17;
    // one main eye, one small eye and one front line per row. The shader has the same number.
    public const int Squares = RowsAround * 3;

    [Header("Parts (wired by the builder)")]
    public HeatWaveShardWall Wall;
    public HeatWave Wave;
    [Tooltip("The ball. Empty = found at the start.")]
    public CC_ELEMENTO Player;
    [Tooltip("The object that draws the eyes (its mesh is made by the script).")]
    public MeshFilter Eyes;
    public CodeVisualPlayer CalmPlayer;
    public CodeVisualPlayer FrenzyPlayer;

    [Header("Films (from the Code-Visual Studio, both optional)")]
    [Tooltip("Empty = a simple drawn pupil.")]
    public CodeVisualAsset CalmFilm;
    public CodeVisualAsset FrenzyFilm;

    [Header("Main eyes (one per row)")]
    [Tooltip("Size when fully open. Keep the height under the Row Height of the wall.")]
    public Vector2 MainSize = new Vector2(6.6f, 2.5f);
    [Tooltip("From the front of the row to the middle of the eye. Small = still on screen when the boss is close and the camera is near.")]
    [Min(1f)] public float MainDistance = 3.7f;
    [Range(0f, 1f)] public float CalmOpen = 0.62f;
    [Range(0f, 1f)] public float FrenzyOpen = 1f;

    [Header("Small eyes (further back)")]
    public Vector2 SmallSize = new Vector2(4.2f, 1.7f);
    [Tooltip("Nearest and farthest place, from the front of the row.")]
    public Vector2 SmallDistance = new Vector2(12f, 18f);
    [Tooltip("How many rows have one. 0 = none, 1 = all.")]
    [Range(0f, 1f)] public float SmallAmount = 0.5f;

    [Header("Movement")]
    [Tooltip("Seconds to open or close.")]
    [Min(0.02f)] public float OpenTime = 0.18f;
    [Tooltip("The ball must go this far into another row before its eye wakes up (stops flickering between two rows).")]
    [Min(0f)] public float RowMargin = 0.4f;
    [Tooltip("In frenzy, the eyes open this many rows above and below the ball.")]
    [Range(0, 8)] public int FrenzyRows = 3;
    [Tooltip("How much a surge (the boss catching up) counts as frenzy, for the look only.")]
    [Range(0f, 1f)] public float SurgeAmount = 0.35f;
    [Tooltip("How far the pupil moves up and down to look at the ball.")]
    [Range(0f, 1f)] public float LookUpDown = 0.45f;

    [Header("Chase Morph")]
    [Tooltip("The eyes break suddenly into big characters when he gets close to the ball. Off = the films decide alone.")]
    public bool ChaseMorph = true;
    [Tooltip("The eyes break when the front of the HeatWave is this close to the ball (measured like Catch Up Gap: from the straight front, not from the moving rows).")]
    [Min(0f)] public float ChaseDistance = 10f;
    [Tooltip("The ball must get this far away for the eyes to calm down. Keep it above Chase Distance, so they do not flicker at the limit.")]
    [Min(0f)] public float EscapeDistance = 13f;
    [Tooltip("Number of characters across the film when the eyes break. Small = big rough characters.")]
    [Range(40f, 240f)] public float RoughColumns = 72f;
    [Tooltip("Number of characters across the film when he is far. Big = fine detail.")]
    [Range(40f, 240f)] public float FineColumns = 240f;
    [Tooltip("Seconds to break, in quick jumps (240, 161, 108, 72), never a slide.")]
    [Min(0f)] public float BreakTime = 0.1f;
    [Tooltip("Seconds the eyes stay broken. After that the film follows its own Columns Over Time, as long as he stays close.")]
    [Min(0f)] public float BreakHold = 0.8f;
    [Tooltip("Seconds to get the fine detail back when the ball escapes, in jumps too.")]
    [Min(0f)] public float RefocusTime = 0.4f;

    [Header("Front line (it is the kill line)")]
    [Min(0f)] public float LineWidth = 0.16f;
    [Range(0f, 2f)] public float LineBright = 0.3f;
    [Tooltip("Added at the height of the ball.")]
    [Range(0f, 2f)] public float LineBrightNear = 1f;

    private static readonly int StateId = Shader.PropertyToID("_HeatBossState");
    private static readonly int PlaceId = Shader.PropertyToID("_HeatEyePlace");
    private static readonly int SizeId = Shader.PropertyToID("_HeatEyeSize");
    private static readonly int LookId = Shader.PropertyToID("_HeatEyeLook");
    private static readonly int FilmsId = Shader.PropertyToID("_HeatEyeFilms");
    private static readonly int CalmId = Shader.PropertyToID("_HeatEyeCalm");
    private static readonly int FrenzyId = Shader.PropertyToID("_HeatEyeFrenzy");

    private readonly Vector4[] _place = new Vector4[Squares];
    private readonly Vector4[] _size = new Vector4[Squares];
    private readonly Vector4[] _look = new Vector4[Squares];
    private readonly float[] _open = new float[RowsAround * 2];
    private readonly int[] _rowOfSlot = new int[RowsAround];
    private Mesh _mesh;
    private int _ballRow = -1;
    private float _frenzy;

    // the detail of one film. It always jumps, in 3 steps: a slow change would make the characters slide
    private struct Detail
    {
        public bool Broken;     // he is close (calm film), or the frenzy started (frenzy film)
        public float From;      // columns at the start of the break or of the refocus
        public float Clock;
    }

    private const int DetailSteps = 3;
    // the frenzy film breaks when it is half visible (see the main eye in UpdateRow), and can break again after a calm moment
    private const float FrenzyBreak = 0.6f, FrenzyEnd = 0.4f;
    private Detail _calmDetail, _frenzyDetail;

    private void Awake()
    {
        if (Wall == null) Wall = GetComponentInParent<HeatWaveShardWall>();
        if (Wave == null) Wave = GetComponentInParent<HeatWave>();
        if (Player == null) Player = FindFirstObjectByType<CC_ELEMENTO>();

        if (Wall == null || Wave == null || Eyes == null || Wall.Rows.Length == 0)
        {
            Debug.LogWarning("HeatWaveWatchers: a part is missing. Run 'Heat Wave: Add Watchers' again.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < _rowOfSlot.Length; i++) _rowOfSlot[i] = -1;
        BuildMesh();
    }

    private void Start()
    {
        if (CalmPlayer != null && CalmFilm != null) CalmPlayer.Play(CalmFilm, null);
        if (FrenzyPlayer != null && FrenzyFilm != null) FrenzyPlayer.Play(FrenzyFilm, null);

        ResetObject();
        if (RespawnManager.Instance != null) RespawnManager.Instance.Register(this);
    }

    private void OnDisable()
    {
        Shader.SetGlobalVector(StateId, Vector4.zero);
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
        if (RespawnManager.Instance != null) RespawnManager.Instance.Unregister(this);
    }

    public void CommitState() { }

    // after a death: fine detail at once
    public void ResetObject()
    {
        _calmDetail = _frenzyDetail = new Detail { From = FineColumns, Clock = RefocusTime };
    }

    private void LateUpdate()
    {
        // BossDefeatFinale turns the HeatWave off: the middle of the wall is then the middle of the screen
        bool finale = !Wave.enabled;
        float dt = Time.deltaTime;
        float middle = Wall.BottomY + Wall.Rows.Length * Wall.RowHeight * 0.5f;
        float focusY = finale || Player == null ? middle : Player.BallCenterPosition.y - Wall.transform.position.y;

        float frenzy = finale ? 1f : Wave.IsCooling ? 0f : Mathf.Max(Wave.Intensity, Wave.Surge * SurgeAmount);
        _frenzy = Mathf.MoveTowards(_frenzy, frenzy, dt * 2f);

        UpdateBallRow(focusY);

        for (int i = 0; i < RowsAround; i++)
        {
            int row = _ballRow - RowsAround / 2 + i;
            int slot = (row % RowsAround + RowsAround) % RowsAround;   // a row keeps its slot while the ball moves
            UpdateRow(slot, row, focusY, finale, dt);
        }

        Shader.SetGlobalVectorArray(PlaceId, _place);
        Shader.SetGlobalVectorArray(SizeId, _size);
        Shader.SetGlobalVectorArray(LookId, _look);

        float worldY = Wall.transform.TransformPoint(0f, focusY, 0f).y;
        Shader.SetGlobalVector(StateId, new Vector4(worldY, _frenzy, Wall.transform.lossyScale.y, finale ? 2f : 1f));   // 2 = lit even when the arena is dark
        UpdateChaseMorph(finale, frenzy, dt);
        SendFilms();
    }

    // the players draw with this number of columns at their next picture. 0 = the film decides
    // wanted = the frenzy asked by the HeatWave, before the blend
    private void UpdateChaseMorph(bool finale, float wanted, float dt)
    {
        float calm = 0f, frenzy = 0f;

        if (ChaseMorph && !finale && Player != null)
        {
            float gap = Player.BallCenterPosition.x - Wave.BallRadius - Wave.FrontX;
            bool close = gap < (_calmDetail.Broken ? Mathf.Max(EscapeDistance, ChaseDistance) : ChaseDistance);
            // it only starts when he moves: after a respawn the eyes stay fine until the chase begins again
            bool wild = _frenzyDetail.Broken ? _frenzy >= FrenzyEnd
                      : Mathf.Min(_frenzy, wanted) >= FrenzyBreak && Wave.CurrentSpeed > 0f;
            calm = UpdateDetail(ref _calmDetail, close, CalmPlayer, dt);
            frenzy = UpdateDetail(ref _frenzyDetail, wild, FrenzyPlayer, dt);
        }

        if (CalmPlayer != null) CalmPlayer.LiveColumns = calm;
        if (FrenzyPlayer != null) FrenzyPlayer.LiveColumns = frenzy;
    }

    private float UpdateDetail(ref Detail detail, bool broken, CodeVisualPlayer player, float dt)
    {
        if (broken != detail.Broken)
        {
            detail.From = ColumnsNow(player);
            detail.Broken = broken;
            detail.Clock = 0f;
        }
        else detail.Clock += dt;

        if (!broken) return Jump(detail.From, FineColumns, detail.Clock, RefocusTime);
        return detail.Clock < BreakTime + BreakHold ? Jump(detail.From, RoughColumns, detail.Clock, BreakTime) : 0f;
    }

    // equal jumps for the eye: each one multiplies the number of columns by the same amount
    private static float Jump(float from, float to, float clock, float time)
    {
        if (clock >= time) return to;
        float step = Mathf.Floor(clock / time * DetailSteps) / DetailSteps;
        return from * Mathf.Pow(to / from, step);
    }

    // what the player shows now
    private float ColumnsNow(CodeVisualPlayer player)
    {
        if (player == null || player.Film == null) return FineColumns;
        if (player.LiveColumns > 0f) return player.LiveColumns;
        int shot = player.Film.ShotAt(player.CurrentTime, out float local);
        return shot >= 0 ? player.Film.Shots[shot].ColumnsAt(local) : FineColumns;
    }

    private void UpdateBallRow(float y)
    {
        float inRows = (y - Wall.BottomY) / Wall.RowHeight;
        int row = Mathf.FloorToInt(inRows);
        if (row == _ballRow) return;

        float margin = RowMargin / Wall.RowHeight;
        bool stillNear = _ballRow >= 0 && inRows > _ballRow - margin && inRows < _ballRow + 1 + margin;
        if (!stillNear) _ballRow = Mathf.Clamp(row, 0, Wall.Rows.Length - 1);
    }

    private void UpdateRow(int slot, int row, float focusY, bool finale, float dt)
    {
        int main = slot, small = RowsAround + slot, line = RowsAround * 2 + slot;

        if (_rowOfSlot[slot] != row)   // another row takes this slot, off screen (or after a respawn): start closed
        {
            _rowOfSlot[slot] = row;
            _open[main] = 0f;
            _open[small] = 0f;
        }

        if (row < 0 || row >= Wall.Rows.Length || Wall.Rows[row] == null)
        {
            _look[main] = _look[small] = _look[line] = Vector4.zero;
            return;
        }

        Transform slab = Wall.Rows[row];
        Vector3 at = slab.localPosition;
        float front = at.x + Wall.WallWidth * 0.5f;
        float face = -slab.localScale.z * 0.5f - 0.04f;   // the camera is on the negative Z side
        int away = Mathf.Abs(row - _ballRow);
        float up = Mathf.Clamp((focusY - at.y) * 0.12f, -1f, 1f) * LookUpDown;

        // main eye. In the finale it goes to the middle of the wall, which is the middle of the screen
        float open = away == 0 ? Mathf.Lerp(CalmOpen, FrenzyOpen, _frenzy)
                   : _frenzy > 0.4f && away <= (finale ? 8 : FrenzyRows) ? 0.34f + 0.3f * Hash(row, 9) : 0f;
        float x = finale ? -Wall.WallWidth * 0.5f + (away == 0 ? 0f : (Hash(row, 5) - 0.5f) * 12f) : front - MainDistance;
        SetEye(main, new Vector3(x, at.y, face), MainSize, open, MainSize.x * 0.5f - 1.7f, up, away == 0 ? Mathf.InverseLerp(0.3f, 0.9f, _frenzy) : 0f, dt);

        // small eye: half open, blinks. None in the finale: the main eyes are in their place
        bool has = !finale && Hash(row, 3) < SmallAmount;
        float blink = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 1.1f + row * 2.3f)), 60f);
        float smallX = front - Mathf.Lerp(SmallDistance.x, SmallDistance.y, Hash(row, 4));
        SetEye(small, new Vector3(smallX, at.y, face), SmallSize, has ? (0.42f + 0.4f * _frenzy) * (1f - blink) : 0f, SmallSize.x * 0.5f - 1.1f, up, 0f, dt);

        // front line: at Z = 0, the plane of the ball
        float near = Mathf.Exp(-Mathf.Abs(focusY - at.y) / 5f);
        _place[line] = new Vector4(front - LineWidth * 0.5f, at.y, 0f, 1f);
        _size[line] = new Vector4(LineWidth, Wall.RowHeight - 0.1f, 0f, 0f);
        _look[line] = new Vector4(1f, 0f, _frenzy, LineBright + LineBrightNear * near);
    }

    private void SetEye(int i, Vector3 middle, Vector2 size, float open, float pupilX, float up, float fire, float dt)
    {
        _open[i] = Mathf.MoveTowards(_open[i], open, dt / OpenTime);
        _place[i] = new Vector4(middle.x, middle.y, middle.z, _open[i]);
        _size[i] = new Vector4(size.x, size.y, pupilX, up * _open[i]);
        _look[i] = new Vector4(0f, fire, _frenzy, Mathf.Clamp01(_open[i] * 12f));
    }

    // the film that is not needed is paused
    private void SendFilms()
    {
        bool calm = CalmPlayer != null && CalmFilm != null && CalmPlayer.Picture != null;
        bool fire = FrenzyPlayer != null && FrenzyFilm != null && FrenzyPlayer.Picture != null;
        Shader.SetGlobalVector(FilmsId, new Vector4(calm ? 1f : 0f, fire ? 1f : 0f, 0f, 0f));

        if (calm) Shader.SetGlobalTexture(CalmId, CalmPlayer.Picture);
        if (!fire) return;

        Shader.SetGlobalTexture(FrenzyId, FrenzyPlayer.Picture);
        bool needed = _frenzy > 0.2f;
        if (FrenzyPlayer.enabled != needed) FrenzyPlayer.enabled = needed;
    }

    // squares of size 1 at the origin: the shader moves them. The number of the square is in the UV.
    private void BuildMesh()
    {
        var corners = new Vector3[Squares * 4];
        var index = new Vector2[Squares * 4];
        var triangles = new int[Squares * 6];

        for (int i = 0; i < Squares; i++)
        {
            int v = i * 4, t = i * 6;
            corners[v] = new Vector3(-0.5f, -0.5f, 0f);
            corners[v + 1] = new Vector3(-0.5f, 0.5f, 0f);
            corners[v + 2] = new Vector3(0.5f, 0.5f, 0f);
            corners[v + 3] = new Vector3(0.5f, -0.5f, 0f);
            for (int k = 0; k < 4; k++) index[v + k] = new Vector2(i, 0f);
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }

        // the box of the whole wall: never hidden by mistake, and the size measured by BossDefeatFinale does not change
        float height = Wall.Rows.Length * Wall.RowHeight;
        _mesh = new Mesh { name = "HeatWaveWatchers (made by the script)" };
        _mesh.vertices = corners;
        _mesh.uv = index;
        _mesh.triangles = triangles;
        _mesh.bounds = new Bounds(new Vector3(-Wall.WallWidth * 0.5f, Wall.BottomY + height * 0.5f, 0f), new Vector3(Wall.WallWidth, height, 1f));
        Eyes.sharedMesh = _mesh;
    }

    // a stable "random" number between 0 and 1 from two whole numbers
    private static float Hash(int a, int b)
    {
        return Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f, 1f);
    }
}
