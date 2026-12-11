using System.Collections.Generic;
using UnityEngine;

public enum HitSource
{
    Dash,
    GroundPound
}

// Breakable block destroyed by Dash or Ground Pound, with optional directional chain reactions.
public class DestructibleObject : MonoBehaviour, IResettable
{
    public bool BreakableByDash = true;
    public bool BreakableByGroundPound = true;
    public int HitsToBreak = 1;
    public float HitCooldown = 0.2f;

    [Header("Chain Reaction")]
    public bool ChainReaction = true;
    public float ChainDelay = 0.05f;
    public float ChainReach = 0.15f;
    [Range(0.3f, 1f)] public float ChainMinDot = 0.7f;
    public LayerMask ChainLayers = ~0;
    public ParticleSystem BreakEffect;

    public bool IsBroken => _isBroken;

    private static readonly Collider[] _neighborHits = new Collider[16];
    private Renderer[] _renderers;
    private Collider[] _colliders;
    private Bounds _bounds;

    private int _hitsTaken;
    private float _lastHitTime = -999f;
    private bool _isBroken;

    private HitSource _chainSource;
    private Vector3 _chainDirection;
    private float _chainBreakTime;

    private int _committedHits;
    private bool _committedBroken;

    private void Awake()
    {
        List<Renderer> list = new List<Renderer>();
        // Exclude ParticleSystemRenderers so BreakEffect stays visible after the block hides
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is ParticleSystemRenderer))
                list.Add(r);
        }

        _renderers = list.ToArray();
        _colliders = GetComponentsInChildren<Collider>(true);

        // Combine child collider bounds for neighbor overlap checks
        if (_colliders.Length > 0)
        {
            _bounds = _colliders[0].bounds;
            for (int i = 1; i < _colliders.Length; i++)
                _bounds.Encapsulate(_colliders[i].bounds);
        }
    }

    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
        enabled = false;
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void Update()
    {
        if (Time.time < _chainBreakTime) return;
        enabled = false;
        ApplyHit(_chainSource, _chainDirection);
    }

    public void TakeHit(HitSource source, Vector3 direction)
    {
        if (_isBroken) return;
        if (source == HitSource.Dash && !BreakableByDash) return;
        if (source == HitSource.GroundPound && !BreakableByGroundPound) return;

        if (Time.time - _lastHitTime < HitCooldown) return;
        _lastHitTime = Time.time;

        ApplyHit(source, direction);
    }

    private void ApplyHit(HitSource source, Vector3 direction)
    {
        if (_isBroken) return;
        _hitsTaken++;
        if (_hitsTaken >= HitsToBreak)
            Break(source, direction);
    }

    private void Break(HitSource source, Vector3 direction)
    {
        _isBroken = true;
        SetVisibleAndSolid(false);
        Sfx.PlayAt(SfxType.BlockBreak, transform.position);

        if (BreakEffect != null)
            BreakEffect.Play();

        if (ChainReaction && direction.sqrMagnitude > 0.01f)
            HitNeighbors(source, direction.normalized);
    }

    private void HitNeighbors(HitSource source, Vector3 direction)
    {
        Vector3 halfExtents = _bounds.extents + Vector3.one * ChainReach;
        // Use NonAlloc overlap to avoid garbage allocations during chain breaks
        int count = Physics.OverlapBoxNonAlloc(_bounds.center, halfExtents, _neighborHits,
            Quaternion.identity, ChainLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            DestructibleObject other = _neighborHits[i].GetComponentInParent<DestructibleObject>();
            if (other != null && other != this)
                other.ScheduleChain(source, direction, _bounds.center);
        }
    }

    private void ScheduleChain(HitSource source, Vector3 direction, Vector3 fromCenter)
    {
        if (_isBroken || enabled) return;
        if (source == HitSource.Dash && !BreakableByDash) return;
        if (source == HitSource.GroundPound && !BreakableByGroundPound) return;

        Vector3 toMe = _bounds.center - fromCenter;
        if (toMe.sqrMagnitude < 0.0001f) return;
        // Only chain-break neighbors that lie roughly in the direction of the hit
        if (Vector3.Dot(toMe.normalized, direction) < ChainMinDot) return;

        _chainSource = source;
        _chainDirection = direction;
        _chainBreakTime = Time.time + ChainDelay;
        enabled = true;
    }

    public void CommitState()
    {
        _committedBroken = _isBroken;
        _committedHits = _hitsTaken;
    }

    public void ResetObject()
    {
        _isBroken = _committedBroken;
        _hitsTaken = _committedHits;
        _lastHitTime = -999f;
        enabled = false;
        SetVisibleAndSolid(!_isBroken);

        if (BreakEffect != null)
            BreakEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void SetVisibleAndSolid(bool value)
    {
        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = value;
        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = value;
    }
}