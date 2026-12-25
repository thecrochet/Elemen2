using System;
using System.Collections.Generic;
using UnityEngine;

// HubLandslide: a pile of breakable blocks held by ONE keystone. Dash the keystone and the whole pile comes down,
// block after block, from the nearest to the farthest. Dashing any other block does nothing.
// (The chain reaction of DestructibleObject only goes forward, so it can never reach the sides of a pile.)
// Started is sent when the keystone breaks: the unlock shot of this world starts at that hit (HubUnlockShot > Early Start).
// Riders (optional): decoration resting on the pile. It falls with the blocks under it, and comes back with them.
[DisallowMultipleComponent]
public class HubLandslide : MonoBehaviour
{
    public DestructibleObject Keystone;
    [Tooltip("Every other block under this object belongs to the pile.")]
    public Transform Pile;
    [Tooltip("Speed of the collapse (units per second).")]
    [Min(1f)] public float CollapseSpeed = 22f;

    [Header("Decoration resting on the pile (optional)")]
    [Tooltip("It falls when the collapse reaches it, breaks on the ground, and comes back with the pile. Empty = nothing.")]
    public Transform[] Riders;
    [Min(1f)] public float RiderGravity = 30f;
    [Tooltip("Degrees per second it tips over while it falls.")]
    public float RiderTilt = 35f;
    [Tooltip("World height where it hits the ground.")]
    public float RiderGround = 1f;
    [Tooltip("Optional: a burst (Play On Awake OFF), moved to where the rider hits the ground.")]
    public ParticleSystem RiderBurst;

    // the keystone just broke (once per fall)
    public event Action<HubLandslide> Started;

    private readonly List<DestructibleObject> _blocks = new List<DestructibleObject>();
    private readonly List<float> _delays = new List<float>();
    private bool _falling;
    private float _time;

    private struct Rider
    {
        public Transform Item;
        public Renderer[] Drawn;
        public Vector3 Place;
        public Quaternion Turn;
        public float Delay;
        public bool Moved;
        public bool Down;
    }

    private Rider[] _riders = Array.Empty<Rider>();

    private void Start()
    {
        if (Keystone == null || Pile == null)
        {
            Debug.LogWarning("HubLandslide: Keystone or Pile is missing, the pile cannot fall.", this);
            enabled = false;
            return;
        }

        foreach (DestructibleObject block in Pile.GetComponentsInChildren<DestructibleObject>(true))
        {
            if (block == Keystone) continue;

            _blocks.Add(block);
            _delays.Add(Vector3.Distance(block.transform.position, Keystone.transform.position) / CollapseSpeed);
            block.BreakableByDash = false;   // only the keystone answers to a dash
        }

        if (Riders == null) return;
        _riders = new Rider[Riders.Length];
        for (int i = 0; i < Riders.Length; i++)
        {
            Transform item = Riders[i];
            if (item == null) continue;
            _riders[i] = new Rider
            {
                Item = item,
                Drawn = item.GetComponentsInChildren<Renderer>(true),
                Place = item.position,
                Turn = item.rotation,
                Delay = Vector3.Distance(item.position, Keystone.transform.position) / CollapseSpeed
            };
        }
    }

    // Test Shot: breaks the keystone like a dash does. Started is always sent, even if the keystone was already broken.
    public void Trigger()
    {
        if (Keystone == null) return;
        if (!Keystone.IsBroken) Keystone.TakeHit(HitSource.Dash);
        _falling = false;
        BeginFall();
    }

    private void BeginFall()
    {
        _falling = true;
        _time = 0f;
        Started?.Invoke(this);
    }

    private void Update()
    {
        // the ball died before a checkpoint: the keystone is back, and so is the pile
        if (!Keystone.IsBroken)
        {
            if (_falling) PutRidersBack();
            _falling = false;
            return;
        }

        if (!_falling) BeginFall();

        _time += Time.deltaTime;

        for (int i = 0; i < _blocks.Count; i++)
        {
            if (_blocks[i] == null || _blocks[i].IsBroken || _time < _delays[i]) continue;

            // a hit without a direction never starts a chain of its own
            _blocks[i].BreakableByDash = true;
            _blocks[i].TakeHit(HitSource.Dash);
            _blocks[i].BreakableByDash = false;
        }

        for (int i = 0; i < _riders.Length; i++) DropRider(ref _riders[i]);
    }

    private void DropRider(ref Rider rider)
    {
        float t = _time - rider.Delay;
        if (rider.Item == null || rider.Down || t < 0f) return;

        rider.Moved = true;
        Vector3 place = rider.Place + Vector3.down * (0.5f * RiderGravity * t * t);
        rider.Item.SetPositionAndRotation(place, Quaternion.AngleAxis(RiderTilt * t, Vector3.right) * rider.Turn);
        if (place.y > RiderGround) return;

        // on the ground: it breaks (hidden, not switched off: the lock owns the object)
        rider.Down = true;
        Show(rider.Drawn, false);
        if (!rider.Item.gameObject.activeInHierarchy) return;

        place.y = RiderGround;
        Sfx.PlayAt(SfxType.BlockBreak, place);
        if (RiderBurst != null)
        {
            RiderBurst.transform.position = place;
            RiderBurst.Play(true);
        }
    }

    private void PutRidersBack()
    {
        for (int i = 0; i < _riders.Length; i++)
        {
            if (_riders[i].Item == null || !_riders[i].Moved) continue;
            _riders[i].Moved = _riders[i].Down = false;
            _riders[i].Item.SetPositionAndRotation(_riders[i].Place, _riders[i].Turn);
            Show(_riders[i].Drawn, true);
        }
    }

    private static void Show(Renderer[] items, bool show)
    {
        foreach (Renderer item in items)
            if (item != null) item.enabled = show;
    }
}
