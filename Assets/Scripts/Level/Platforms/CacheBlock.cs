using System.Collections.Generic;
using UnityEngine;

// ------------------------------------------------------------------
// CACHE BLOCK (the volatile glass block)
// ------------------------------------------------------------------
// One rule, from every side: TOUCHING a cache block arms it, LEAVING it flushes it.
//   - land on it, roll on it, jump off   -> it explodes the moment you leave
//   - bump it with your head (Mario)     -> you touch it, fall away, it explodes
//   - roll against its side, then leave  -> same
//   - dash into it / ground pound on it  -> it explodes right away (see the toggles)
//   - Explode On Touch ON                -> ANY touch explodes it right away (trap version)
//
// CHAIN: when one block explodes, every CACHE BLOCK touching it explodes too, one ring after the
// other (Chain Delay apart), in ALL directions, starting from the block you left last.
// It never breaks other kinds of blocks, and other blocks never break it.
//
// CLUSTER: blocks that touch each other form one cluster (found by the script, nothing to link).
// With "Whole Cluster Is One Platform" on, you can roll across the whole cluster; it flushes
// when you touch NONE of its blocks any more.
//
// HIDDEN ITEMS: a collectible or a hazard placed INSIDE a cache block stays visible through the glass
// but cannot be touched until the block explodes (Lock Items Inside).
//
// FUSE (the explosion cube): the first touch also LIGHTS A FUSE (Fuse Time). Leave the cluster before it runs
// out and it flushes harmlessly as always. Still touching it (or still within Blast Radius during a Leave Delay)
// when the fuse ends = it DETONATES: the chain ripples out from where you are and every block kills the ball
// if it is within Blast Radius of that block. The pulse speeds up while the fuse burns (the warning).
// Dash / ground pound / Explode On Touch explosions are never lethal (they are the player's own attack).
// Fuse Detonates OFF = the old harmless block.
//
// CHASE RACE (a chain reaction behind the player): tick Chase Race on ONE block and its whole cluster becomes a race.
//   - the first touch lights the fuse. After Fuse Time, the chain starts from the FIRST block touched (behind the player)
//     and runs through the cluster, one ring every Chain Delay
//   - every block stays SOLID until its own turn: the floor ahead never disappears early
//   - leaving, dashing and slamming do nothing (no early flush)
//   - Fuse Detonates ON = the chain kills the ball if it catches it. OFF = it only removes the floor
//   - the whole cluster uses the Fuse Time, Chain Delay, Blast Radius and Fuse Detonates of the block that is ticked
//
// Apart from the fuse it does not hurt, kill or collect anything. It comes back when the player respawns,
// unless the player reached a checkpoint after it exploded (same rule as the DashWall).
//
// SETUP (all on ONE object, the root):
//   - a NeonBlock (Size 1,1,1 - Anchor Center) with its Visual child (no collider on the Visual)
//   - a solid Box Collider (NOT a trigger)
//   - a SECOND Box Collider with "Is Trigger" on (this script sizes it: a bit bigger on every side)
//   - this script
//   - optional: a child Particle System "Shards" (Play On Awake OFF) in Break Effect
[DisallowMultipleComponent]
public class CacheBlock : MonoBehaviour, IResettable
{
    [Header("Touch")]
    [Tooltip("On = the cluster flushes only when you touch NONE of its blocks. Off = it flushes as soon as you leave ANY block (the ripple then catches the block you are on)")]
    public bool WholeClusterIsOnePlatform = true;

    [Tooltip("Seconds between leaving and the explosion. 0 = instant (timerunner)")]
    public float LeaveDelay = 0f;

    [Tooltip("On = ANY touch explodes it right away and the ball flies straight through (land, bump, roll into it). Off = it explodes when you leave it")]
    public bool ExplodeOnTouch = false;

    [Tooltip("A dash that touches the block explodes it right away")]
    public bool ExplodeOnDash = true;

    [Tooltip("A ground pound slam that touches the block explodes it right away (the ball drops through)")]
    public bool ExplodeOnSlam = true;

    [Tooltip("How much bigger than the block the touch trigger is, on every side (world units)")]
    public float TriggerPadding = 0.08f;

    [Tooltip("On = the trigger is resized from the solid collider when the game starts (and with the right click menu)")]
    public bool AutoFitTrigger = true;

    [Header("Fuse (explosion cube)")]
    [Tooltip("ON = touching the cluster lights a fuse: still on it (or near it) when the fuse ends = it detonates and kills the ball. OFF = the old harmless block")]
    public bool FuseDetonates = true;

    [Tooltip("Seconds from the FIRST touch of the cluster to the deadly detonation. Leaving before that = the normal harmless flush")]
    public float FuseTime = 1.5f;

    [Tooltip("A detonating block kills the ball if the ball is this close to the block's surface (world units, 0 = only when touching)")]
    public float BlastRadius = 0.75f;

    [Tooltip("The pulse speed at the very end of the fuse (it climbs from Armed Pulse Speed to this). Needs Armed Pulse on")]
    public float FuseEndPulseSpeed = 60f;

    [Tooltip("Optional: a CHILD Particle System played (on top of Break Effect) when the block DETONATES from the fuse")]
    public ParticleSystem BlastEffect;

    [Header("Chase race")]
    [Tooltip("Tick it on ONE block: its whole cluster becomes a race. The chain starts at the FIRST block touched, Fuse Time seconds later, and every block stays solid until its turn. The cluster then uses the Fuse Time, Chain Delay, Blast Radius and Fuse Detonates of THIS block")]
    public bool ChaseRace = false;

    [Header("Chain reaction")]
    [Tooltip("Seconds between one ring of the chain and the next (0.05 = a fast ripple)")]
    public float ChainDelay = 0.05f;

    [Tooltip("A small gap between two cache blocks still counts as touching (world units)")]
    public float ChainReach = 0.15f;

    [Tooltip("Off = only blocks touching by a FACE chain. On = blocks touching only by a corner chain too")]
    public bool ChainDiagonal = false;

    [Header("Armed look (optional)")]
    [Tooltip("While the player touches the cluster, its blocks pulse faster: the 'fuse is lit' hint, with no delay")]
    public bool ArmedPulse = true;

    [Range(0f, 1f)] public float ArmedPulseAmount = 0.85f;
    public float ArmedPulseSpeed = 22f;

    [Header("Hidden items")]
    [Tooltip("A collectible or hazard whose center is inside this block can't be touched until the block explodes")]
    public bool LockItemsInside = true;

    [Header("Effects")]
    [Tooltip("Optional: a CHILD Particle System (Play On Awake OFF, Looping OFF) played when this block explodes")]
    public ParticleSystem BreakEffect;

    [Tooltip("Sound of one block exploding. To thin out a long ripple, raise Min Interval on this sound in the Sfx object")]
    public SfxType BreakSound = SfxType.CacheFlush;

    // ------------------------------------------------------------------
    // The cluster: the blocks that touch each other share ONE of these (built the first time it is needed)
    // ------------------------------------------------------------------
    private class Cluster
    {
        public readonly List<CacheBlock> Blocks = new List<CacheBlock>();
        public int Touches;              // how many blocks of the cluster the player touches right now
        public bool Armed;               // the player touched the cluster since the last reset
        public bool Flushing;            // the chain is running
        public float LeaveTimer = -1f;   // > = 0: counting down to the explosion
        public CacheBlock LastLeft;      // where the ripple starts
        public float IgnoreLeaveUntil;   // right after a respawn, leaving does not count
        public float FuseTimer = -1f;    // > = 0: the fuse is burning (seconds left)
        public bool Lethal;              // this flush came from the fuse: the blocks kill the ball near them
        public CacheBlock LastTouched;   // where the deadly ripple starts
        public CacheBlock FirstTouched;  // where a Chase Race starts
        public CacheBlock Race;          // the block with Chase Race on (null = a normal cluster)
        public CC_ELEMENTO Player;
    }

    private static readonly int PulseAmountId = Shader.PropertyToID("_PulseAmount");
    private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");

    private Cluster _cluster;
    private readonly List<CacheBlock> _neighbors = new List<CacheBlock>(6);
    private bool _neighborsFound;

    private int _touches;               // the player touches THIS block
    private bool _isBroken;
    private bool _committedBroken;
    private float _explodeTimer = -1f;  // > = 0: this block explodes when it reaches 0 (its turn in the chain)

    private Collider[] _colliders;
    private Renderer[] _renderers;
    private BoxCollider _solid;
    private MaterialPropertyBlock _pulseBlock;
    private bool _pulseShown;
    private float _pulseSpeedShown;
    private Collider _playerBody;

    // hidden items (see LockItemsInside)
    private readonly List<Collider> _lockedItems = new List<Collider>(2);
    private Collider[] _playerColliders;
    private bool _relockPending;

    // reused, so nothing is created while playing
    private static readonly Collider[] _overlapHits = new Collider[32];
    private static readonly Queue<CacheBlock> _queue = new Queue<CacheBlock>(32);
    private static readonly Dictionary<CacheBlock, int> _depth = new Dictionary<CacheBlock, int>(32);

    public bool IsBroken => _isBroken;

    private void Start()
    {
        FitTrigger();

        _colliders = GetComponents<Collider>();

        List<Renderer> found = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is ParticleSystemRenderer))
                found.Add(r);
        }
        _renderers = found.ToArray();

        FindLockedItems();
        SetItemsLocked(true);

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Right click the component title > "Fit Trigger" to see the trigger in the Scene view without pressing Play.
    [ContextMenu("Fit Trigger")]
    public void FitTrigger()
    {
        BoxCollider trigger = null;
        _solid = null;

        foreach (BoxCollider box in GetComponents<BoxCollider>())
        {
            if (box.isTrigger)
            {
                if (trigger == null) trigger = box;
            }
            else if (_solid == null)
            {
                _solid = box;
            }
        }

        if (_solid == null)
        {
            Debug.LogWarning("CacheBlock '" + name + "': no solid Box Collider found.", this);
            return;
        }

        if (trigger == null)
        {
            Debug.LogWarning("CacheBlock '" + name + "': add a second Box Collider with Is Trigger on.", this);
            return;
        }

        if (!AutoFitTrigger) return;

        // the padding is in world units, the collider size is local: divide by the scale
        Vector3 scale = transform.lossyScale;
        Vector3 pad = new Vector3(
            TriggerPadding * 2f / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
            TriggerPadding * 2f / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
            TriggerPadding * 2f / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));

        trigger.center = _solid.center;
        trigger.size = _solid.size + pad;
    }

    // ------------------------------------------------------------------
    // TOUCH
    // ------------------------------------------------------------------
    private void OnTriggerEnter(Collider other)
    {
        if (_isBroken) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        Cluster cluster = GetCluster();
        if (cluster.Flushing) return;

        _touches++;
        cluster.Touches++;
        cluster.LastTouched = this;
        cluster.Player = player;
        if (cluster.FirstTouched == null) cluster.FirstTouched = this;

        // Chase Race: the first touch lights the fuse, and nothing else matters (no leaving, no dash, no slam)
        if (cluster.Race != null)
        {
            if (!cluster.Armed)
            {
                cluster.Armed = true;
                cluster.FuseTimer = Mathf.Max(0f, cluster.Race.FuseTime);
                SetClusterPulse(cluster, true);
            }
            return;
        }

        // the FIRST touch lights the fuse (coming back on the cluster does NOT restart it)
        if (!cluster.Armed && FuseDetonates && FuseTime > 0f && !ExplodeOnTouch)
            cluster.FuseTimer = FuseTime;

        cluster.Armed = true;
        cluster.LeaveTimer = -1f;   // back on the cluster before the delay ran out: wait again
        SetClusterPulse(cluster, true);

        // a dash or a slam does not wait for the player to leave
        bool dashing = ExplodeOnDash && player.CurrentState == CharacterState.Dashing;
        bool slamming = ExplodeOnSlam && player.IsSlamming;

        if (ExplodeOnTouch || dashing || slamming)
            StartFlush(cluster, this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        Cluster cluster = GetCluster();

        _touches = Mathf.Max(0, _touches - 1);
        cluster.Touches = Mathf.Max(0, cluster.Touches - 1);

        if (_isBroken || cluster.Flushing || !cluster.Armed) return;
        if (cluster.Race != null) return;   // a Chase Race does not care about leaving

        // a respawn teleport or a death is not "leaving"
        if (Time.time < cluster.IgnoreLeaveUntil) return;
        if (player.CurrentState == CharacterState.Dead || player.CurrentState == CharacterState.Finished) return;

        bool left = WholeClusterIsOnePlatform ? cluster.Touches == 0 : _touches == 0;
        if (!left) return;

        cluster.LastLeft = this;
        cluster.LeaveTimer = Mathf.Max(0f, LeaveDelay);

        if (cluster.LeaveTimer <= 0f)
            StartFlush(cluster, this);
    }

    private void Update()
    {
        // after a respawn, lock the hidden items again (one frame later, once every object has reset itself)
        if (_relockPending)
        {
            _relockPending = false;
            SetItemsLocked(!_isBroken);
        }

        if (_cluster == null) return;

        bool leader = _cluster.Blocks.Count > 0 && _cluster.Blocks[0] == this;

        // the first block of the cluster burns the FUSE for everyone
        if (leader && _cluster.FuseTimer >= 0f && !_cluster.Flushing)
        {
            _cluster.FuseTimer -= Time.deltaTime;

            // the warning: the pulse climbs faster and faster
            float burnt = 1f - Mathf.Clamp01(_cluster.FuseTimer / Mathf.Max(0.01f, _cluster.Race != null ? _cluster.Race.FuseTime : FuseTime));
            SetClusterPulseSpeed(_cluster, Mathf.Lerp(ArmedPulseSpeed, FuseEndPulseSpeed, burnt * burnt));

            if (_cluster.FuseTimer <= 0f)
            {
                _cluster.FuseTimer = -1f;

                // Chase Race: the chain starts behind the player, wherever he is now
                if (_cluster.Race != null)
                {
                    _cluster.Lethal = _cluster.Race.FuseDetonates;
                    StartFlush(_cluster, _cluster.FirstTouched != null ? _cluster.FirstTouched : this);
                }
                // still touching the cluster, or waiting out a Leave Delay nearby = DETONATE
                else if (_cluster.Touches > 0 || _cluster.LeaveTimer >= 0f)
                {
                    _cluster.Lethal = true;
                    CacheBlock start = _cluster.Touches > 0 && _cluster.LastTouched != null ? _cluster.LastTouched
                                     : (_cluster.LastLeft != null ? _cluster.LastLeft : this);
                    StartFlush(_cluster, start);
                }
            }
        }

        // the first block of the cluster counts the leave delay for everyone
        if (leader && _cluster.LeaveTimer >= 0f && !_cluster.Flushing)
        {
            _cluster.LeaveTimer -= Time.deltaTime;

            if (_cluster.LeaveTimer <= 0f)
                StartFlush(_cluster, _cluster.LastLeft != null ? _cluster.LastLeft : this);
        }

        // this block waits for its turn in the chain
        if (_explodeTimer >= 0f)
        {
            _explodeTimer -= Time.deltaTime;

            if (_explodeTimer <= 0f)
            {
                _explodeTimer = -1f;
                Explode();
            }
        }
    }

    // ------------------------------------------------------------------
    // PASS THROUGH (called by CC_ELEMENTO BEFORE the ball hits the block)
    // ------------------------------------------------------------------
    // Returns true = the block is not solid for the ball: it explodes right now and the ball keeps its speed.
    // Used by Explode On Touch, and by Explode On Dash / Explode On Slam.
    public bool LetPlayerThrough(bool dashing, bool slamming)
    {
        if (_isBroken) return true;

        bool instant = ExplodeOnTouch || (ExplodeOnDash && dashing) || (ExplodeOnSlam && slamming);
        Cluster cluster = GetCluster();

        // Chase Race: solid until its own turn in the chain
        if (cluster.Race != null) return false;

        // the ripple is already coming: a block in the ball's way goes now, so the ball never bumps into it
        if (!instant && !cluster.Flushing) return false;

        cluster.Armed = true;
        StartFlush(cluster, this);   // the rest of the cluster ripples out from here (does nothing if already flushing)
        _explodeTimer = -1f;
        Explode();                   // this block goes NOW, in this physics step
        return true;
    }

    // ------------------------------------------------------------------
    // CHAIN
    // ------------------------------------------------------------------
    // Every block of the cluster gets its turn: rings around the first block, Chain Delay apart.
    private void StartFlush(Cluster cluster, CacheBlock first)
    {
        if (cluster.Flushing) return;

        cluster.Flushing = true;
        cluster.LeaveTimer = -1f;
        cluster.FuseTimer = -1f;

        float raceDelay = cluster.Race != null ? cluster.Race.ChainDelay : -1f;   // one speed for the whole race

        _queue.Clear();
        _depth.Clear();

        _queue.Enqueue(first);
        _depth[first] = 0;

        while (_queue.Count > 0)
        {
            CacheBlock block = _queue.Dequeue();
            int depth = _depth[block];

            if (!block._isBroken)
            {
                // ring 0 explodes in this frame (a tiny positive timer = next Update)
                block._explodeTimer = Mathf.Max(0.0001f, depth * (raceDelay >= 0f ? raceDelay : block.ChainDelay));
            }

            block.FindNeighbors();

            for (int i = 0; i < block._neighbors.Count; i++)
            {
                CacheBlock next = block._neighbors[i];
                if (next == null || _depth.ContainsKey(next)) continue;

                _depth[next] = depth + 1;
                _queue.Enqueue(next);
            }
        }

        _queue.Clear();
        _depth.Clear();
    }

    private void Explode()
    {
        if (_isBroken) return;

        // a fuse detonation kills the ball near THIS block (checked before the collider is switched off)
        bool lethal = _cluster != null && _cluster.Lethal;
        if (lethal)
            BlastPlayer();

        _isBroken = true;
        SetVisibleAndSolid(false);
        ShowPulse(false);

        SetItemsLocked(false);

        if (BreakEffect != null)
            BreakEffect.Play();

        if (lethal && BlastEffect != null)
            BlastEffect.Play();

        Sfx.PlayAt(BreakSound, transform.position);
        CameraShake.PlayAt(lethal ? ShakeMoment.ExplosionDeadly : ShakeMoment.ExplosionHarmless, transform.position);
    }

    // Kills the ball if it is within Blast Radius of this block's surface
    private void BlastPlayer()
    {
        CC_ELEMENTO player = _cluster.Player;
        if (player == null || _solid == null || RespawnManager.Instance == null) return;
        if (player.CurrentState == CharacterState.Dead || player.CurrentState == CharacterState.Finished) return;

        if (_playerBody == null || _playerBody.gameObject != player.gameObject)
            _playerBody = player.GetComponent<Collider>();

        Bounds blast = _solid.bounds;
        blast.Expand(Mathf.Max(0f, _cluster.Race != null ? _cluster.Race.BlastRadius : BlastRadius) * 2f);

        bool hit = _playerBody != null ? blast.Intersects(_playerBody.bounds)
                                       : blast.Contains(player.transform.position);
        if (hit)
            RespawnManager.Instance.KillPlayer();
    }

    // ------------------------------------------------------------------
    // HIDDEN ITEMS
    // ------------------------------------------------------------------
    // The triggers (collectibles, hazards) whose center is inside this block. Found once.
    private void FindLockedItems()
    {
        _lockedItems.Clear();
        if (!LockItemsInside || _solid == null) return;

        Bounds mine = _solid.bounds;
        int count = Physics.OverlapBoxNonAlloc(mine.center, mine.extents, _overlapHits,
                                               Quaternion.identity, ~0, QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            Collider c = _overlapHits[i];
            if (c == null || !c.isTrigger) continue;
            if (c.GetComponentInParent<CacheBlock>() != null) continue;      // our own trigger, or another cache block
            if (c.GetComponentInParent<CC_ELEMENTO>() != null) continue;     // the player
            if (!mine.Contains(c.bounds.center)) continue;

            _lockedItems.Add(c);
        }

        if (_lockedItems.Count > 0)
        {
            CC_ELEMENTO player = FindAnyObjectByType<CC_ELEMENTO>();
            if (player != null)
                _playerColliders = player.GetComponentsInChildren<Collider>(true);
        }
    }

    // Locked = the player's colliders ignore the hidden items (nothing is switched off, so the
    // items keep their own logic: a diamond still hides itself when it is collected)
    private void SetItemsLocked(bool locked)
    {
        if (_lockedItems.Count == 0 || _playerColliders == null) return;

        for (int i = 0; i < _lockedItems.Count; i++)
        {
            Collider item = _lockedItems[i];

            // Unity refuses (and logs an error) when a collider is switched off: skip it, the relock catches it later
            if (item == null || !item.enabled || !item.gameObject.activeInHierarchy) continue;

            for (int j = 0; j < _playerColliders.Length; j++)
            {
                Collider body = _playerColliders[j];
                if (body != null && body.enabled && body.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(body, item, locked);
            }
        }
    }

    // ------------------------------------------------------------------
    // CLUSTER (found once, the first time a block of it is touched)
    // ------------------------------------------------------------------
    private Cluster GetCluster()
    {
        if (_cluster != null) return _cluster;

        Cluster cluster = new Cluster();

        _queue.Clear();
        _queue.Enqueue(this);
        _cluster = cluster;
        cluster.Blocks.Add(this);

        while (_queue.Count > 0)
        {
            CacheBlock block = _queue.Dequeue();
            block.FindNeighbors();

            for (int i = 0; i < block._neighbors.Count; i++)
            {
                CacheBlock next = block._neighbors[i];
                if (next == null || next._cluster != null) continue;

                next._cluster = cluster;
                cluster.Blocks.Add(next);
                _queue.Enqueue(next);
            }
        }

        _queue.Clear();

        // one block with Chase Race on is enough for the whole cluster
        for (int i = 0; i < cluster.Blocks.Count; i++)
        {
            if (!cluster.Blocks[i].ChaseRace) continue;
            cluster.Race = cluster.Blocks[i];
            break;
        }

        return cluster;
    }

    // The cache blocks touching this one (by a face, or a corner too with Chain Diagonal)
    private void FindNeighbors()
    {
        if (_neighborsFound) return;
        _neighborsFound = true;

        if (_solid == null) FitTrigger();
        if (_solid == null) return;

        Bounds mine = _solid.bounds;
        Bounds search = mine;
        search.Expand(ChainReach * 2f);

        int count = Physics.OverlapBoxNonAlloc(search.center, search.extents, _overlapHits,
                                               Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            CacheBlock other = _overlapHits[i].GetComponentInParent<CacheBlock>();
            if (other == null || other == this || _neighbors.Contains(other)) continue;
            if (other._solid == null) other.FitTrigger();
            if (other._solid == null) continue;

            if (Touches(mine, other._solid.bounds))
                _neighbors.Add(other);
        }
    }

    private bool Touches(Bounds a, Bounds b)
    {
        int overlapAxes = 0;

        for (int axis = 0; axis < 3; axis++)
        {
            float overlap = Mathf.Min(a.max[axis], b.max[axis]) - Mathf.Max(a.min[axis], b.min[axis]);

            // a gap bigger than the reach on any axis = not touching
            if (overlap < -ChainReach) return false;

            // the two boxes really share some length on this axis
            if (overlap > 0.05f) overlapAxes++;
        }

        // face to face: they share length on 2 axes (the 3rd is the side where they touch)
        return ChainDiagonal || overlapAxes >= 2;
    }

    // ------------------------------------------------------------------
    // ARMED PULSE (uses the Pulse fields of the Elemento/NeonGrid material)
    // ------------------------------------------------------------------
    private void SetClusterPulse(Cluster cluster, bool on)
    {
        for (int i = 0; i < cluster.Blocks.Count; i++)
        {
            CacheBlock block = cluster.Blocks[i];
            if (block != null && !block._isBroken)
                block.ShowPulse(on);
        }
    }

    // The fuse warning: every block of the cluster pulses at this speed
    private void SetClusterPulseSpeed(Cluster cluster, float speed)
    {
        for (int i = 0; i < cluster.Blocks.Count; i++)
        {
            CacheBlock block = cluster.Blocks[i];
            if (block != null && !block._isBroken)
                block.ShowPulseSpeed(speed);
        }
    }

    private void ShowPulseSpeed(float speed)
    {
        if (!ArmedPulse || _renderers == null || !_pulseShown) return;
        if (Mathf.Abs(speed - _pulseSpeedShown) < 0.5f) return;   // only when it really changed
        _pulseSpeedShown = speed;

        for (int i = 0; i < _renderers.Length; i++)
        {
            _renderers[i].GetPropertyBlock(_pulseBlock);
            _pulseBlock.SetFloat(PulseAmountId, ArmedPulseAmount);
            _pulseBlock.SetFloat(PulseSpeedId, speed);
            _renderers[i].SetPropertyBlock(_pulseBlock);
        }
    }

    private void ShowPulse(bool on)
    {
        if (!ArmedPulse || _renderers == null) return;
        if (on == _pulseShown) return;
        _pulseShown = on;
        _pulseSpeedShown = ArmedPulseSpeed;

        if (_pulseBlock == null)
            _pulseBlock = new MaterialPropertyBlock();

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (on)
            {
                _renderers[i].GetPropertyBlock(_pulseBlock);
                _pulseBlock.SetFloat(PulseAmountId, ArmedPulseAmount);
                _pulseBlock.SetFloat(PulseSpeedId, ArmedPulseSpeed);
                _renderers[i].SetPropertyBlock(_pulseBlock);
            }
            else
            {
                // back to the material's own pulse
                _renderers[i].SetPropertyBlock(null);
            }
        }
    }

    // ------------------------------------------------------------------
    // RESPAWN
    // ------------------------------------------------------------------
    public void CommitState()
    {
        _committedBroken = _isBroken;
    }

    public void ResetObject()
    {
        _isBroken = _committedBroken;
        _explodeTimer = -1f;
        _touches = 0;

        SetVisibleAndSolid(!_isBroken);
        ShowPulse(false);

        // Unity forgets an "ignore" when a collider is switched off and on (a diamond does that on reset),
        // so the lock is applied again on the next frame
        SetItemsLocked(!_isBroken);
        _relockPending = true;

        if (BreakEffect != null)
            BreakEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (BlastEffect != null)
            BlastEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (_cluster != null)
        {
            _cluster.Touches = 0;
            _cluster.Armed = false;
            _cluster.Flushing = false;
            _cluster.LeaveTimer = -1f;
            _cluster.LastLeft = null;
            _cluster.IgnoreLeaveUntil = Time.time + 0.1f;
            _cluster.FuseTimer = -1f;
            _cluster.Lethal = false;
            _cluster.LastTouched = null;
            _cluster.FirstTouched = null;
        }
    }

    private void SetVisibleAndSolid(bool value)
    {
        if (_renderers != null)
            for (int i = 0; i < _renderers.Length; i++)
                _renderers[i].enabled = value;

        if (_colliders != null)
            for (int i = 0; i < _colliders.Length; i++)
                _colliders[i].enabled = value;
    }

#if UNITY_EDITOR
    // Selected in the Scene view: a yellow line to every cache block this one would chain to
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying) return;

        BoxCollider solid = null;
        foreach (BoxCollider box in GetComponents<BoxCollider>())
            if (!box.isTrigger) { solid = box; break; }
        if (solid == null) return;

        Bounds search = solid.bounds;
        search.Expand(ChainReach * 2f);
        Collider[] hits = Physics.OverlapBox(search.center, search.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        Gizmos.color = Color.yellow;
        foreach (Collider hit in hits)
        {
            CacheBlock other = hit.GetComponentInParent<CacheBlock>();
            if (other == null || other == this) continue;

            BoxCollider otherSolid = null;
            foreach (BoxCollider box in other.GetComponents<BoxCollider>())
                if (!box.isTrigger) { otherSolid = box; break; }

            if (otherSolid != null && Touches(solid.bounds, otherSolid.bounds))
                Gizmos.DrawLine(solid.bounds.center, otherSolid.bounds.center);
        }
    }
#endif
}