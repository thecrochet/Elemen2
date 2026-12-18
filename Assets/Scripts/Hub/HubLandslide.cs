using System.Collections.Generic;
using UnityEngine;

// HubLandslide: a pile of breakable blocks held by ONE keystone. Dash the keystone and the whole pile comes down,
// block after block, from the nearest to the farthest. Dashing any other block does nothing.
// (The chain reaction of DestructibleObject only goes forward, so it can never reach the sides of a pile.)
[DisallowMultipleComponent]
public class HubLandslide : MonoBehaviour
{
    public DestructibleObject Keystone;
    [Tooltip("Every other block under this object belongs to the pile.")]
    public Transform Pile;
    [Tooltip("Speed of the collapse (units per second).")]
    [Min(1f)] public float CollapseSpeed = 22f;

    private readonly List<DestructibleObject> _blocks = new List<DestructibleObject>();
    private readonly List<float> _delays = new List<float>();
    private bool _falling;
    private float _time;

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
    }

    private void Update()
    {
        // the ball died before a checkpoint: the keystone is back, and so is the pile
        if (!Keystone.IsBroken)
        {
            _falling = false;
            return;
        }

        if (!_falling)
        {
            _falling = true;
            _time = 0f;
        }

        _time += Time.deltaTime;

        for (int i = 0; i < _blocks.Count; i++)
        {
            if (_blocks[i] == null || _blocks[i].IsBroken || _time < _delays[i]) continue;

            // a hit without a direction never starts a chain of its own
            _blocks[i].BreakableByDash = true;
            _blocks[i].TakeHit(HitSource.Dash);
            _blocks[i].BreakableByDash = false;
        }
    }
}
