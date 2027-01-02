using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;

// Kills the ball when a MOVING block squeezes it against something solid: a wall, the floor, a ceiling,
// or another moving block.
//
// SETUP: add this script to the Player prefab, on the same object as CC_ELEMENTO. Nothing to link.
// Every level uses that prefab, so every level gets it.
//
// WHAT CAN CRUSH: anything with a PhysicsMover and a solid collider (MovingPlatform, ElevatorPlatform,
// the solid parts of StompBlock). Blocks that do not move never crush.
//
// HOW IT WORKS, after every physics step:
//   1) is a moving block touching the ball AND coming toward it?
//   2) put the ball exactly against the face of that block. Does it still fit?
//   3) if a solid on the OPPOSITE side is in the way by more than "Crush Tolerance" = crushed
// So being pushed along by a block is safe, and so is riding a platform.
//
// It runs after the KCC asset (which runs at -100), so the ball and the blocks have finished moving.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(CC_ELEMENTO))]
public class CrushDetector : MonoBehaviour
{
    [Header("Crush")]
    [Tooltip("OFF = the ball is never crushed (it is pushed into the wall, like before).")]
    public bool CanBeCrushed = true;

    [Tooltip("How much room must be missing before the ball dies, in units (the ball is about 0.95 wide). Smaller = dies sooner. Bigger = more forgiving.")]
    [Range(0.05f, 0.4f)] public float CrushTolerance = 0.15f;

    [Tooltip("ON = the flying platforms of the ShipCannon can crush too. OFF = they stay harmless.")]
    public bool ShipPlatformsCrush = false;

    [Header("Testing")]
    [Tooltip("Writes in the Console which block crushed the ball, and against what.")]
    public bool LogCrush = false;

    // The ball is tested this much closer to the block, so a block that only touches it is noticed
    private const float ContactSkin = 0.05f;

    // How far around the ball we look for blocks. Bigger than one step of the fastest block.
    private const float SearchMargin = 0.6f;

    // The two sides must really face each other (-1 = perfectly opposite).
    // -0.8 lets a ball that is only clipped by a corner slide out instead of dying.
    private const float OppositeDot = -0.8f;

    // A block slower than this is standing still
    private const float MinBlockSpeed = 0.05f;

    private CC_ELEMENTO _player;
    private KinematicCharacterMotor _motor;

    // created once, so nothing is allocated while playing
    private readonly Collider[] _near = new Collider[32];

    private void Awake()
    {
        _player = GetComponent<CC_ELEMENTO>();
        _motor = GetComponent<KinematicCharacterMotor>();
    }

    private void FixedUpdate()
    {
        if (!CanBeCrushed) return;

        // no moving block in this scene: nothing to check
        if (KinematicCharacterSystem.PhysicsMovers.Count == 0) return;

        // only while the ball is really playing (not dead, finished, or carried by a barrel or a cable)
        CharacterState state = _player.CurrentState;
        if (state != CharacterState.Default && state != CharacterState.Dashing && state != CharacterState.GroundPound)
            return;

        // the capsule is a trigger while a script moves the ball (portals, ceremonies)
        if (_motor.Capsule == null || _motor.Capsule.isTrigger) return;

        Vector3 ball = _motor.TransientPosition;

        int count = _motor.CharacterOverlap(ball, _motor.TransientRotation, _near,
            _motor.CollidableLayers, QueryTriggerInteraction.Ignore, SearchMargin);

        for (int i = 0; i < count; i++)
        {
            PhysicsMover block = FindMover(_near[i]);
            if (block == null || !CanCrush(block)) continue;

            Vector3 velocity = block.Velocity;
            float speed = velocity.magnitude;
            if (speed < MinBlockSpeed) continue;

            Vector3 moveDirection = velocity / speed;

            // 1) does the block touch the ball, and does it come toward it?
            if (!IsSolidForBall(_near[i])) continue;
            if (!Overlap(ball - moveDirection * ContactSkin, _near[i], block, out Vector3 push, out float depth)) continue;

            float toward = Vector3.Dot(push, moveDirection);
            if (toward <= 0.1f) continue;

            // 2) the ball placed exactly against the face of the block
            Vector3 pushedBall = ball + push * (depth - ContactSkin * toward);

            // 3) is something solid in the way on the other side?
            for (int j = 0; j < count; j++)
            {
                if (j == i) continue;

                PhysicsMover otherBlock = FindMover(_near[j]);
                if (otherBlock == block || !IsSolidForBall(_near[j])) continue;

                if (!Overlap(pushedBall, _near[j], otherBlock, out Vector3 pushBack, out float missingRoom)) continue;
                if (missingRoom < CrushTolerance || Vector3.Dot(pushBack, push) > OppositeDot) continue;

                Crush(block, _near[j], missingRoom);
                return;
            }
        }
    }

    private void Crush(PhysicsMover block, Collider against, float missingRoom)
    {
        if (RespawnManager.Instance == null) return;

        if (LogCrush)
            Debug.Log("Crushed by " + block.name + " against " + against.name
                + " (missing room: " + missingRoom.ToString("0.00") + ")", block);

        RespawnManager.Instance.KillPlayer(DeathCause.Crush);
    }

    // The moving block this collider belongs to (null = it does not move)
    private static PhysicsMover FindMover(Collider coll)
    {
        Rigidbody body = coll.attachedRigidbody;
        if (body == null) return null;

        List<PhysicsMover> movers = KinematicCharacterSystem.PhysicsMovers;

        for (int i = 0; i < movers.Count; i++)
        {
            if (movers[i].Rigidbody == body)
                return movers[i];
        }

        return null;
    }

    private bool CanCrush(PhysicsMover block)
    {
        return ShipPlatformsCrush || !(block.MoverController is ShipPlatform);
    }

    // Same rules as the player: loose physics objects and one-way platforms seen from below are not solid
    private bool IsSolidForBall(Collider coll)
    {
        Rigidbody body = coll.attachedRigidbody;
        if (body != null && !body.isKinematic) return false;

        if (coll.TryGetComponent(out OneWayPlatform oneWay))
            return oneWay.IsSolidFor(_player.FeetWorldPosition, false);

        return true;
    }

    // Does the ball, placed at "ballPosition", overlap this collider? push = the way out, depth = how far.
    // A moving block is tested where it is at the END of this step (its Transform can still be one step behind).
    private bool Overlap(Vector3 ballPosition, Collider coll, PhysicsMover mover, out Vector3 push, out float depth)
    {
        Transform t = coll.transform;
        Vector3 position = t.position;
        Quaternion rotation = t.rotation;

        if (mover != null)
        {
            Transform root = mover.transform;
            Quaternion toRoot = Quaternion.Inverse(root.rotation);

            position = mover.TransientPosition + mover.TransientRotation * (toRoot * (position - root.position));
            rotation = mover.TransientRotation * (toRoot * rotation);
        }

        return Physics.ComputePenetration(_motor.Capsule, ballPosition, _motor.TransientRotation,
            coll, position, rotation, out push, out depth);
    }
}
