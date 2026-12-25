using System.Collections.Generic;
using UnityEngine;

// In the hub, the gravity flip (Water power) only works inside one of these.
// The pivot is on the FLOOR of the shaft; Size.y goes up to the ceiling.
// Leaving the last shaft while upside down puts the ball back on the ground (like an Ice pad).
//
// The BoxCollider (trigger) only shows the volume. Instead of OnTriggerEnter/Exit, we check every frame
// whether the ball's centre is inside the box: a respawn or teleport can never leave a wrong count.
[RequireComponent(typeof(BoxCollider))]
public class GravityShaft : MonoBehaviour
{
    public CC_ELEMENTO Player;           // empty = found automatically
    public Vector3 Size = new Vector3(8f, 12f, 8f);

    // the column picture: a cylinder with the Elemento/HubGravityShaft material
    public Transform Visual;

    // Every power except Water: what the hub allows outside the shafts
    private const PowerMask Outside = PowerMask.Fire | PowerMask.Air | PowerMask.Earth | PowerMask.Aether;
    private const PowerMask Inside = Outside | PowerMask.Water;

    // shared by all shafts (they can overlap)
    private static readonly List<GravityShaft> Shafts = new List<GravityShaft>();
    private static bool _applied;        // has a loadout been sent to the player yet?
    private static bool _waterAllowed;
    private static bool _returning;      // we are asking the player to come back down

    // how many shafts the ball is in right now
    public static int Count { get; private set; }

    private BoxCollider _box;

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        Size = new Vector3(Mathf.Max(1f, Size.x), Mathf.Max(1f, Size.y), Mathf.Max(1f, Size.z));

        if (TryGetComponent(out BoxCollider box))
        {
            box.isTrigger = true;
            box.size = Size;
            box.center = new Vector3(0f, Size.y * 0.5f, 0f);
        }

        if (Visual != null)
        {
            // Unity's cylinder is 2 tall and 1 wide. A hair shorter so the end rings do not flicker in the floor.
            Visual.localPosition = new Vector3(0f, Size.y * 0.5f, 0f);
            Visual.localScale = new Vector3(Size.x, Size.y * 0.5f - 0.03f, Size.z);
        }
    }

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();

        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();
    }

    private void OnEnable()
    {
        Shafts.Add(this);
    }

    private void OnDisable()
    {
        Shafts.Remove(this);

        if (Shafts.Count > 0) return;

        _applied = false;
        _waterAllowed = false;
        _returning = false;
        Count = 0;
    }

    private void Update()
    {
        // one shaft does the work for all of them, so two shafts side by side never flicker
        if (Shafts[0] != this || Player == null) return;

        int count = 0;
        Vector3 center = Player.BallCenterPosition;

        foreach (GravityShaft shaft in Shafts)
        {
            if (shaft.Contains(center))
                count++;
        }

        Count = count;

        if (count > 0)
            AllowWater();
        else
            RemoveWater();
    }

    private bool Contains(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
        Vector3 half = _box.size * 0.5f;

        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void AllowWater()
    {
        // back inside before the ball had turned over: cancel the order
        if (_returning)
        {
            if (Player.IsGravityFlipped)
                Player.RequestGravity(true);

            _returning = false;
        }

        if (_applied && _waterAllowed) return;

        Player.SetLoadout(Inside, false, false);
        _applied = true;
        _waterAllowed = true;
    }

    private void RemoveWater()
    {
        if (_applied && !_waterAllowed) return;

        // Left while upside down: ask the player to come down first (a dash finishes first).
        // Water is removed only once the ball is the right way up.
        if (_applied && Player.IsGravityFlipped)
        {
            Player.RequestGravity(false);
            _returning = true;
            return;
        }

        _returning = false;
        Player.SetLoadout(Outside, false, false);
        _applied = true;
        _waterAllowed = false;
    }

    // After a hub race changed the loadout: sends the hub's own loadout again, now.
    // (Update only sends it when the ball enters or leaves a shaft.)
    public static void Reapply(CC_ELEMENTO player)
    {
        _applied = true;
        _returning = false;
        _waterAllowed = Count > 0;
        player.SetLoadout(_waterAllowed ? Inside : Outside, false, false);
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.7f, 0.3f, 1f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(0f, Size.y * 0.5f, 0f), Size);
    }
}
