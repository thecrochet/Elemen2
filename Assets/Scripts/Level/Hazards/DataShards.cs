using UnityEngine;

// Corrupted data shards. They kill on touch and cannot be destroyed.
//
//   Drift  = separate shards falling slowly, swaying left and right
//   Stream = a twisting double column (like a data tunnel) that switches OFF on a rhythm so you can pass.
//            It blinks (harmless) just before coming back.
//
// The pivot is the TOP CENTER: shards fall downward for Height units.
// The "Template" child is one shard (picture + sphere trigger + Hazard). It is copied when the level starts.
// FAIRNESS: every position is calculated from the LEVEL CLOCK, so every retry is identical.
public class DataShards : MonoBehaviour, IResettable
{
    public enum ShardMode
    {
        Drift,
        Stream
    }

    public ShardMode Mode = ShardMode.Drift;

    [Header("Area")]
    public float Height = 10f;
    // downward speed, units per second
    public float FallSpeed = 3f;

    [Header("Drift mode")]
    public int DriftCount = 4;
    // the shards are spread across this width
    public float Width = 6f;
    public float SwayAmount = 1.2f;
    // seconds for one left-right swing
    public float SwayPeriod = 2.4f;

    [Header("Stream mode")]
    // vertical distance between two shards of a strand (bigger = fewer shards on a long column)
    public float ShardSpacing = 0.7f;
    // total width of the tunnel, in world units (the pink box in the Scene view shows it)
    public float StreamWidth = 4f;
    // how many strands twist around each other (more = a fuller tunnel)
    [Range(1, 6)] public int StrandCount = 3;
    // vertical length of one full twist
    public float TwistLength = 5f;
    public float OnTime = 2.5f;
    public float OffTime = 1.5f;
    public float WarnTime = 0.5f;

    [Header("All modes")]
    public float TimeOffset = 0f;
    // spinning of each shard, degrees per second
    public float SpinSpeed = 120f;
    public GameObject Template;

    private Transform[] _shards;
    private Collider[] _colliders;
    private Renderer[][] _renderers;
    private float _time;
    private float _committedTime;
    private bool _wasWarning;
    private bool _wasDeadly;

    private void Start()
    {
        if (Template == null)
        {
            Debug.LogWarning("DataShards: no Template assigned.", this);
            enabled = false;
            return;
        }

        int count = Mode == ShardMode.Drift
            ? Mathf.Clamp(DriftCount, 1, 30)
            : Mathf.Clamp(Mathf.CeilToInt(Height / Mathf.Max(ShardSpacing, 0.3f)), 2, 60) * Mathf.Clamp(StrandCount, 1, 6);

        _shards = new Transform[count];
        _colliders = new Collider[count];
        _renderers = new Renderer[count][];

        for (int i = 0; i < count; i++)
        {
            GameObject shard = i == 0 ? Template : Instantiate(Template, Template.transform.parent);
            shard.name = "Shard_" + i;
            shard.SetActive(true);

            // a kinematic body, so the moving trigger is detected reliably
            if (!shard.TryGetComponent(out Rigidbody body))
                body = shard.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            _shards[i] = shard.transform;
            _colliders[i] = shard.GetComponent<Collider>();
            _renderers[i] = shard.GetComponentsInChildren<Renderer>();
        }

        // Copying a NeonShapeMesh makes the copy delete the picture it shares with the first shard,
        // so the first shard builds its picture again (otherwise it would be invisible but still deadly)
        foreach (NeonShapeMesh picture in _shards[0].GetComponentsInChildren<NeonShapeMesh>())
            picture.Build();

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        Place(true);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void FixedUpdate()
    {
        LevelManager level = LevelManager.Instance;

        if (level == null || level.IsClockRunning || level.IsFinished)
            _time += Time.fixedDeltaTime;

        Place(false);
    }

    // silent = at the start and after a respawn: no sound
    private void Place(bool silent)
    {
        float t = _time + TimeOffset;
        float height = Mathf.Max(Height, 1f);

        bool deadly = true;
        bool visible = true;

        if (Mode == ShardMode.Stream)
        {
            float on = Mathf.Max(OnTime, 0.1f);
            float off = Mathf.Max(OffTime, 0.1f);
            float phase = Mathf.Repeat(t, on + off);

            deadly = phase < on;
            visible = deadly;

            bool warning = !deadly && phase > on + off - WarnTime;
            if (warning)
                visible = Mathf.Repeat(phase, 0.12f) < 0.06f;

            if (!silent)
            {
                // the pivot is the top: the sound comes from the middle of the column
                Vector3 middle = transform.position + Vector3.down * (height * 0.5f);
                if (warning && !_wasWarning) Sfx.PlayAt(SfxType.DataStreamWarn, middle);
                if (deadly && !_wasDeadly) Sfx.PlayAt(SfxType.DataStreamOn, middle);
            }

            _wasWarning = warning;
            _wasDeadly = deadly;
        }

        int count = _shards.Length;

        for (int i = 0; i < count; i++)
        {
            Vector3 local;

            if (Mode == ShardMode.Drift)
            {
                // each shard is shifted in height, width and swing so they never move as one block
                float fall = Mathf.Repeat(t * FallSpeed + height * i / count, height);
                float lane = Mathf.Repeat(i * 0.618f + 0.2f, 1f) - 0.5f;
                float swing = Mathf.Sin((t / Mathf.Max(SwayPeriod, 0.2f) + i * 0.37f) * Mathf.PI * 2f);

                local = new Vector3(lane * Width + swing * SwayAmount, -fall, 0f);
            }
            else
            {
                int strands = Mathf.Clamp(StrandCount, 1, 6);
                int perStrand = count / strands;
                int strand = i % strands;
                float fall = Mathf.Repeat(t * FallSpeed + height * (i / strands) / perStrand, height);
                float angle = fall / Mathf.Max(TwistLength, 0.5f) * Mathf.PI * 2f + strand * Mathf.PI * 2f / strands;

                local = new Vector3(Mathf.Sin(angle) * StreamWidth * 0.5f, -fall, 0f);
            }

            _shards[i].SetPositionAndRotation(
                transform.position + local,
                Quaternion.Euler(0f, t * SpinSpeed + i * 47f, Mathf.Sin(t * 2f + i) * 25f));

            if (_colliders[i] != null && _colliders[i].enabled != deadly)
                _colliders[i].enabled = deadly;

            for (int r = 0; r < _renderers[i].Length; r++)
                _renderers[i][r].enabled = visible;
        }
    }

    public void CommitState()
    {
        _committedTime = _time;
    }

    public void ResetObject()
    {
        _time = _committedTime;

        if (_shards != null)
            Place(true);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        float width = Mode == ShardMode.Drift ? Width + SwayAmount * 2f : StreamWidth + 0.6f;
        Vector3 center = transform.position + Vector3.down * (Height * 0.5f);

        // the pink zone: where the shards can be. The TOP is the pivot, the zone hangs down from it.
        Gizmos.color = new Color(1f, 0.2f, 0.4f, 0.1f);
        Gizmos.DrawCube(center, new Vector3(width, Height, 1f));
        Gizmos.color = new Color(1f, 0.2f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(center, new Vector3(width, Height, 1f));
        Gizmos.DrawSphere(transform.position, 0.15f);
        UnityEditor.Handles.Label(transform.position + Vector3.up * 0.4f, "top (pivot)   Height " + Height + "   Width " + width.ToString("0.0"));
    }
#endif
}
