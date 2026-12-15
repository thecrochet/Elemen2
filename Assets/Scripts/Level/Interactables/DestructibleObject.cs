using System.Collections.Generic;
using UnityEngine;

// What hit the object
public enum HitSource
{
    Dash,
    GroundPound
}

// Put this on any object with a (non-trigger) Collider that the player can break.
// The player calls TakeHit() from CC_ELEMENTO:
//   - during a dash, in OnMovementHit
//   - on a ground pound landing, in GroundPoundImpact (shockwave)
//
// CHAIN REACTION: when a block breaks, the blocks touching it in the direction of the hit break one
// after the other (ChainDelay apart), like a Mario ground pound through a column or a Sonic dash
// through a row. The chain only goes FORWARD in the hit direction, so a ground pound never eats a
// whole floor sideways.
//
// GROUND POUND FROM ABOVE ONLY (on by default): the player's shockwave is a sphere, so it used to
// break blocks BESIDE the ball too (a wall next to you, the floor block next to the one you land on).
// With "Ground Pound From Above Only" ticked, a ground pound only counts on a block that is UNDER the
// ball (its top face at the ball's feet). Blocks deeper in a column still break through the chain.
//
// CRACKS: every block with a crack picture starts a little cracked (Start Cracks), so the player sees
// from the first look that it is breakable. Each hit then makes the cracks bigger until it breaks.
//
// When broken it is hidden (not destroyed) and comes back when the player respawns,
// unless the player reached a checkpoint after breaking it.
public class DestructibleObject : MonoBehaviour, IResettable
{
    // Which power can break this object?
    public bool BreakableByDash = true;
    public bool BreakableByGroundPound = true;

    // How many hits it takes to break (1 = breaks right away)
    public int HitsToBreak = 1;

    // A dash touches the object on many physics steps, this avoids counting them all as new hits
    public float HitCooldown = 0.2f;

    [Header("Ground pound direction")]
    // ON = a ground pound only breaks this block when the ball lands ON it (from above).
    // OFF = the old behaviour: the shockwave also breaks it from the sides.
    [Tooltip("ON: a ground pound only breaks this block when the ball slams onto its top. OFF: the shockwave also breaks it from the sides.")]
    public bool GroundPoundFromAboveOnly = true;

    // How far (world units, sideways) the ball's feet may be from the block and still count as "on it".
    // 0.3 = only the block(s) really under the ball. Landing on the seam between two blocks hits both.
    [Tooltip("Sideways distance (units) from the ball's feet to the block that still counts as landing on it. 0.3 = only the block under the ball.")]
    [Range(0f, 1f)] public float PoundFootprint = 0.3f;

    [Header("Chain reaction")]
    // Turn it off to make a block that never passes the hit on
    public bool ChainReaction = true;

    // Seconds between one block and the next one of the chain (0.05 = a fast ripple)
    public float ChainDelay = 0.05f;

    // How far from this block we look for neighbors (a small gap between blocks is OK)
    public float ChainReach = 0.15f;

    // 1 = only the block exactly in front of the hit, lower = also blocks a bit diagonal
    [Range(0.3f, 1f)] public float ChainMinDot = 0.7f;

    // Only objects on these layers can be reached by the chain
    public LayerMask ChainLayers = ~0;

    // Optional: a ParticleSystem that is a CHILD of this object (Play On Awake OFF).
    // It plays when the object breaks. No object is created while playing.
    public ParticleSystem BreakEffect;

    // Optional: a small CHILD burst (FX_CrackHit) that plays on a hit that does NOT break the object yet.
    public ParticleSystem CrackEffect;

    [Header("Cracks (optional)")]
    // A renderer (usually a child quad "Cracks" with the CrackOverlay material) that shows the damage.
    // Leave empty for a block with no cracks.
    public Renderer CrackRenderer;

    // How cracked EVERY block looks before it is touched (0 to 1.5).
    // Below 0.5 shows no cracks (only the scratches of the material). 0.6 = a few thin cracks. 1 = clearly cracked.
    [Tooltip("How cracked the block looks before any hit. Below 0.5 = no cracks. 0.6 = a few thin cracks. 1 = clearly cracked.")]
    [Range(0f, 1.5f)] public float StartCracks = 0.6f;

    // Old setting, still works: the block starts at this crack stage if it is bigger than Start Cracks.
    // A block with HitsToBreak 1 and PreCracked 2 looks damaged but still breaks with ONE hit.
    [Tooltip("Optional: start at a bigger crack stage (1 to 3). The bigger of this and Start Cracks is used.")]
    [Range(0, 3)] public int PreCracked = 0;

    // The most advanced crack picture (the overlay has 3 stages)
    private const float MaxStage = 3f;
    private static readonly int StageId = Shader.PropertyToID("_Stage");
    private MaterialPropertyBlock _crackBlock;

    // The player asks this to know if the block under it just broke (to keep slamming through)
    public bool IsBroken
    {
        get { return _isBroken; }
    }

    // Sent every time a block breaks (by the player OR by the chain reaction).
    // The player listens to it to make a dash follow a chain to its end (CC_ELEMENTO > Dash Chain Overshoot).
    // block = who broke, source = dash or ground pound, bounds = the box of its colliders
    public static event System.Action<DestructibleObject, HitSource, Bounds> Broken;

    // One shared array for every block: the neighbor search makes no garbage
    private static readonly Collider[] _neighborHits = new Collider[16];

    // The player, found once per scene (only used for the "from above" check)
    private static CC_ELEMENTO _player;

    private Renderer[] _renderers;
    private Collider[] _colliders;
    private Bounds _bounds;

    private int _hitsTaken;
    private float _lastHitTime = -999f;
    private bool _isBroken;

    // the chain hit that is waiting for its turn (while this component is enabled)
    private HitSource _chainSource;
    private Vector3 _chainDirection;
    private float _chainBreakTime;

    // the last saved state (see CommitState)
    private int _committedHits;
    private bool _committedBroken;

    private void Awake()
    {
        // Search everything ONCE at load, so nothing is searched or created while playing
        List<Renderer> renderers = new List<Renderer>();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            // the particle effect must stay on, it plays after the object is hidden
            if (!(r is ParticleSystemRenderer))
                renderers.Add(r);
        }

        _renderers = renderers.ToArray();
        _colliders = GetComponentsInChildren<Collider>(true);

        // the box that wraps all the colliders (used to find the neighbors)
        _bounds = ComputeBounds();
    }

    private void Start()
    {
        UpdateCracks();

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        // Update only runs while a chain hit is waiting (ScheduleChain turns it on)
        enabled = false;
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // Only runs while a chain hit is waiting for its turn
    private void Update()
    {
        if (Time.time < _chainBreakTime) return;

        enabled = false;
        ApplyHit(_chainSource, _chainDirection);
    }

    // A hit with no direction: it never starts a chain
    public void TakeHit(HitSource source)
    {
        TakeHit(source, Vector3.zero);
    }

    // direction = where the hit goes (the dash direction, or down for a ground pound)
    public void TakeHit(HitSource source, Vector3 direction)
    {
        if (_isBroken) return;

        // is this power allowed to break this object?
        if (!CanBeBrokenBy(source)) return;

        // a ground pound from the side does nothing (see GroundPoundFromAboveOnly)
        if (source == HitSource.GroundPound && GroundPoundFromAboveOnly && !IsUnderPoundingPlayer(direction))
            return;

        // ignore hits that come too fast one after the other
        if (Time.time - _lastHitTime < HitCooldown) return;
        _lastHitTime = Time.time;

        ApplyHit(source, direction);
    }

    private bool CanBeBrokenBy(HitSource source)
    {
        if (source == HitSource.Dash && !BreakableByDash) return false;
        if (source == HitSource.GroundPound && !BreakableByGroundPound) return false;

        return true;
    }

    // Is this block UNDER the ball that is slamming down?
    // Hits that do not come from a slamming player (scripted hits, like the intro cube) always count.
    private bool IsUnderPoundingPlayer(Vector3 direction)
    {
        if (_player == null)
            _player = FindFirstObjectByType<CC_ELEMENTO>();

        if (_player == null) return true;
        if (_player.CurrentState != CharacterState.GroundPound) return true;

        // "down" for the player (it follows a gravity flip)
        Vector3 down = direction.sqrMagnitude > 0.01f ? direction.normalized : -_player.transform.up;

        // the pivot of the player is at its feet
        Vector3 feet = _player.transform.position;
        Bounds bounds = ComputeBounds();

        // 1. the top face of the block must not be above the feet (a wall beside the ball reaches above them)
        Vector3 extents = bounds.extents;
        float halfHeightAlongDown = Mathf.Abs(extents.x * down.x) + Mathf.Abs(extents.y * down.y) + Mathf.Abs(extents.z * down.z);
        float topAboveFeet = -Vector3.Dot(bounds.center - feet, down) + halfHeightAlongDown;

        const float TopTolerance = 0.25f;
        if (topAboveFeet > TopTolerance) return false;

        // 2. sideways, the block must be under the feet (not the floor block next to the one we land on)
        Vector3 toClosest = bounds.ClosestPoint(feet) - feet;
        Vector3 sideways = toClosest - down * Vector3.Dot(toClosest, down);

        return sideways.magnitude <= PoundFootprint;
    }

    // counts one hit, and breaks the object when it has taken enough of them
    private void ApplyHit(HitSource source, Vector3 direction)
    {
        if (_isBroken) return;

        _hitsTaken++;

        UpdateCracks();

        // a hit that does not break it yet
        if (_hitsTaken < HitsToBreak)
        {
            Sfx.PlayAt(SfxType.CrackHit, transform.position);

            if (CrackEffect != null)
                CrackEffect.Play(true);
        }

        if (_hitsTaken >= HitsToBreak)
            Break(source, direction);
    }

    private void Break(HitSource source, Vector3 direction)
    {
        _isBroken = true;

        // hidden + no collision right away, so the player passes through
        SetVisibleAndSolid(false);

        Sfx.PlayAt(SfxType.BlockBreak, transform.position);

        if (BreakEffect != null)
            BreakEffect.Play();

        // tell the listeners (the player's chain follow)
        Broken?.Invoke(this, source, _bounds);

        // pass the hit on to the blocks in front of this one
        if (ChainReaction && direction.sqrMagnitude > 0.01f)
            HitNeighbors(source, direction.normalized);
    }

    private void HitNeighbors(HitSource source, Vector3 direction)
    {
        Vector3 halfExtents = _bounds.extents + Vector3.one * ChainReach;

        // NonAlloc = fills the shared array instead of creating a new one
        int count = Physics.OverlapBoxNonAlloc(_bounds.center, halfExtents, _neighborHits,
            Quaternion.identity, ChainLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            DestructibleObject other = _neighborHits[i].GetComponentInParent<DestructibleObject>();

            if (other != null && other != this)
                other.ScheduleChain(source, direction, _bounds.center);
        }
    }

    // A neighbor asks this block to break in a moment (the chain never checks "from above": it goes down by itself)
    private void ScheduleChain(HitSource source, Vector3 direction, Vector3 fromCenter)
    {
        // already broken, or already waiting for its turn (enabled = waiting)
        if (_isBroken || enabled) return;

        if (!CanBeBrokenBy(source)) return;

        // only the blocks in FRONT of the hit: below for a ground pound, ahead for a dash
        Vector3 toMe = _bounds.center - fromCenter;
        if (toMe.sqrMagnitude < 0.0001f) return;
        if (Vector3.Dot(toMe.normalized, direction) < ChainMinDot) return;

        _chainSource = source;
        _chainDirection = direction;
        _chainBreakTime = Time.time + ChainDelay;
        enabled = true;
    }

    // SAVE: broken before a checkpoint = it stays broken
    public void CommitState()
    {
        _committedBroken = _isBroken;
        _committedHits = _hitsTaken;
    }

    // LOAD: back to the last saved state
    public void ResetObject()
    {
        _isBroken = _committedBroken;
        _hitsTaken = _committedHits;
        _lastHitTime = -999f;

        // forget a chain hit that was still waiting
        enabled = false;

        SetVisibleAndSolid(!_isBroken);
        UpdateCracks();

        if (BreakEffect != null)
            BreakEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // The crack stage (0 to 3):
    //   no hit yet         -> the starting cracks (the bigger of Start Cracks and PreCracked)
    //   each hit           -> grows evenly from there up to 3 ("nearly broken") on the last hit before it breaks
    // Example, HitsToBreak 3 and Start Cracks 0.6: 0.6 -> 1.8 -> 3 -> breaks.
    private float CurrentStage()
    {
        float start = Mathf.Clamp(Mathf.Max(PreCracked, StartCracks), 0f, MaxStage);

        if (_hitsTaken <= 0) return start;
        if (HitsToBreak <= 1) return MaxStage;

        float progress = Mathf.Clamp01((float)_hitsTaken / (HitsToBreak - 1));
        return Mathf.Lerp(start, MaxStage, progress);
    }

    private void UpdateCracks()
    {
        if (CrackRenderer == null) return;

        if (_crackBlock == null)
            _crackBlock = new MaterialPropertyBlock();

        CrackRenderer.GetPropertyBlock(_crackBlock);
        _crackBlock.SetFloat(StageId, CurrentStage());
        CrackRenderer.SetPropertyBlock(_crackBlock);
    }

    // the box that wraps all the colliders of this object
    private Bounds ComputeBounds()
    {
        if (_colliders == null || _colliders.Length == 0)
            return new Bounds(transform.position, Vector3.one);

        Bounds bounds = _colliders[0].bounds;

        for (int i = 1; i < _colliders.Length; i++)
            bounds.Encapsulate(_colliders[i].bounds);

        return bounds;
    }

    private void SetVisibleAndSolid(bool value)
    {
        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = value;

        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = value;
    }

#if UNITY_EDITOR
    // Edit mode preview: the Cracks quad shows the starting cracks while you build the level
    private void OnValidate()
    {
        if (Application.isPlaying || CrackRenderer == null) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || CrackRenderer == null) return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            CrackRenderer.GetPropertyBlock(block);
            block.SetFloat(StageId, Mathf.Clamp(Mathf.Max(PreCracked, StartCracks), 0f, MaxStage));
            CrackRenderer.SetPropertyBlock(block);
        };
    }
#endif
}
