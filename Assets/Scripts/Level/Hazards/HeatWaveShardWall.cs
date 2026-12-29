using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// LOOK B of OVERHEAT.SYS: a wall of red voxel slabs with a jagged, stepping front edge and flying cubes.
//
// THE EDGE
//   The wall is a stack of rows (1 unit tall). Each row sticks out a different distance, in whole steps,
//   like pixels. The steps keep changing, so the front looks like it is crumbling and grinding forward.
//
// "WHAT YOU SEE IS WHAT KILLS"
//   HeatWave asks this script how far forward the rows at the ball's height reach (ForwardOffsetAt).
//   So the ball dies when it touches the row it is touching on screen. The longest row sits at the HeatWave position.
//
// THE CUBES
//   Small cubes peel off the front and fly a short way forward, then shrink away. Look only, no kill.
//   Each cube picks its height ONCE, when it appears (around the ball), then flies straight. It does not follow the ball.
//
// CALM / FRENZY
//   Reads HeatWave.Intensity: in a frenzy zone the edge grinds faster and deeper.
//
// MAKE THE WALL BIGGER (never use the Transform Scale: the kill would not match the picture any more)
//   Taller : Row Height (40 rows x Row Height = total height) and Bottom Y (where it starts).
//   Wider  : Wall Width. It only grows BACKWARD, the front edge and the kill line do not move.
//   The size is applied when the game starts. To see it in the Scene view: right-click the component title
//   > "Preview size in Scene view".
//
// SETUP: GameObject > Elemento > Hazards > Heat Wave: Build Shard Wall. It builds and wires everything.
// The eyes and the bright kill line are added by Heat Wave: Add Watchers (HeatWaveWatchers script).
//
// Runs early (-50): the wall has its final size before BossDefeatFinale measures the boss in its own Awake.
[DefaultExecutionOrder(-50)]
public class HeatWaveShardWall : MonoBehaviour
{
    [Header("Parts (wired by the builder)")]
    public Transform[] Rows = new Transform[0];
    public Transform[] Shards = new Transform[0];

    [Header("Rows")]
    [Tooltip("Height of one row. Whole numbers look best.")]
    [Min(0.25f)] public float RowHeight = 1f;
    [Tooltip("World Y of the bottom of the first row. Rows cover Bottom Y up to Bottom Y + rows x Row Height.")]
    public float BottomY = -12f;
    [Tooltip("Length of each slab, from the front edge back.")]
    [Min(1f)] public float WallWidth = 10f;
    [Tooltip("Thickness of the slabs, picked per row between these two numbers.")]
    [Min(0.5f)] public float MinThickness = 1.6f;
    [Min(0.5f)] public float MaxThickness = 3.2f;

    [Header("Jagged edge")]
    [Tooltip("How far the shortest row sits behind the longest one (calm).")]
    [Min(0f)] public float JagDepth = 4f;
    [Tooltip("Size of one step. 1 = one block.")]
    [Min(0.1f)] public float Step = 1f;
    [Tooltip("How fast the edge changes (calm).")]
    [Min(0f)] public float JagSpeed = 0.9f;
    [Tooltip("Smaller = rows next to each other look alike, bigger = noisier.")]
    [Min(0.01f)] public float JagScale = 0.8f;

    [Header("Flying cubes (look only)")]
    [Tooltip("How far in front of the wall a cube can fly.")]
    [Min(0f)] public float ShardReach = 2.5f;
    [Min(0.05f)] public float ShardSpeed = 0.7f;
    [Min(0.05f)] public float ShardMinSize = 0.25f;
    [Min(0.05f)] public float ShardMaxSize = 0.6f;
    [Tooltip("Cubes appear this far above and below the ball.")]
    [Min(1f)] public float ShardSpread = 14f;
    [Min(0f)] public float ShardSpin = 180f;

    [Header("Calm / frenzy (HeatWave.Intensity 0 to 1)")]
    [Tooltip("At full frenzy the jag depth is multiplied by 1 + this.")]
    [Min(0f)] public float FrenzyJagDepthBonus = 0.75f;
    [Tooltip("At full frenzy the grinding speed is multiplied by 1 + this.")]
    [Min(0f)] public float FrenzyJagSpeedBonus = 1.5f;

    public CC_ELEMENTO Player;

    private HeatWave _wave;
    private float[] _offsets;
    private int[] _shardCycle;
    private float[] _shardY;
    private float _jagClock;

    private void Awake()
    {
        _wave = GetComponentInParent<HeatWave>();
        _offsets = new float[Rows.Length];
        _shardCycle = new int[Shards.Length];
        _shardY = new float[Shards.Length];

        for (int i = 0; i < _shardCycle.Length; i++)
            _shardCycle[i] = int.MinValue;

        LayoutRows();
    }

    // gives every row its size and its height, from the values of the Inspector
    private void LayoutRows()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            if (Rows[i] == null) continue;

            float thickness = Mathf.Lerp(MinThickness, MaxThickness, Hash(i, 7));
            Rows[i].localScale = new Vector3(WallWidth, RowHeight, thickness);
            Rows[i].localPosition = new Vector3(-WallWidth * 0.5f, BottomY + (i + 0.5f) * RowHeight, 0f);
        }
    }

    private void Start()
    {
        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();
    }

    // How far forward the rows reach between two world heights. 0 = at the HeatWave position, negative = behind it.
    // HeatWave uses it for the kill. The most forward row wins, so the ball never slips between two rows.
    public float ForwardOffsetAt(float yLow, float yHigh)
    {
        if (_offsets == null || _offsets.Length == 0) return 0f;

        float bottom = transform.position.y + BottomY;
        int first = Mathf.Clamp(Mathf.FloorToInt((yLow - bottom) / RowHeight), 0, _offsets.Length - 1);
        int last = Mathf.Clamp(Mathf.FloorToInt((yHigh - bottom) / RowHeight), 0, _offsets.Length - 1);

        float best = _offsets[first];

        for (int i = first + 1; i <= last; i++)
        {
            if (_offsets[i] > best)
                best = _offsets[i];
        }

        return best;
    }

    private void Update()
    {
        UpdateRows();
        UpdateShards();
    }

    private void UpdateRows()
    {
        float frenzy = _wave != null ? _wave.Intensity : 0f;

        // a running clock, so a change of speed never makes the edge jump
        _jagClock += Time.deltaTime * JagSpeed * (1f + frenzy * FrenzyJagSpeedBonus);
        float depth = JagDepth * (1f + frenzy * FrenzyJagDepthBonus);

        for (int i = 0; i < Rows.Length; i++)
        {
            if (Rows[i] == null) continue;

            // 0 = this row is the longest, 1 = this row is the shortest
            float noise = Mathf.PerlinNoise(i * JagScale + 17.3f, _jagClock);
            float shortness = 1f - Mathf.Clamp01((noise - 0.25f) * 2f);

            // snap to whole steps: the edge moves like pixels
            float offset = -Step * Mathf.Round(depth * shortness / Step);
            _offsets[i] = offset;

            Vector3 position = Rows[i].localPosition;
            position.x = offset - WallWidth * 0.5f;
            Rows[i].localPosition = position;
        }
    }

    private void UpdateShards()
    {
        float centerY = Player != null ? Player.BallCenterPosition.y : 4f;
        float rootY = transform.position.y;

        for (int i = 0; i < Shards.Length; i++)
        {
            if (Shards[i] == null) continue;

            float t = Time.time * ShardSpeed * (0.6f + 0.8f * Hash(i, 3)) + Hash(i, 5) * 10f;
            int cycle = Mathf.FloorToInt(t);
            float phase = t - cycle;

            // the height is picked ONCE per flight, around where the ball is at that moment
            if (cycle != _shardCycle[i])
            {
                _shardCycle[i] = cycle;
                _shardY[i] = centerY + (Hash(cycle, i) - 0.5f) * ShardSpread;
            }

            float x = Mathf.Lerp(-1f, ShardReach, phase);
            float size = Mathf.Lerp(ShardMinSize, ShardMaxSize, Hash(cycle, i + 101)) * (1f - phase);

            Shards[i].localPosition = new Vector3(x, _shardY[i] - rootY, 0f);
            Shards[i].localScale = new Vector3(size, size, size);
            Shards[i].localRotation = Quaternion.Euler(phase * ShardSpin, phase * ShardSpin * 0.7f, phase * ShardSpin * 0.5f);
        }
    }

    // a stable "random" number between 0 and 1 from two whole numbers
    private static float Hash(int a, int b)
    {
        return Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f, 1f);
    }

#if UNITY_EDITOR
    [ContextMenu("Preview size in Scene view")]
    private void PreviewSize()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            if (Rows[i] != null)
                Undo.RecordObject(Rows[i], "Preview heat wall size");
        }

        LayoutRows();
    }
#endif
}
