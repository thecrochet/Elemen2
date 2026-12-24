using Unity.Cinemachine;
using UnityEngine;

// A TELEPORT PORTAL. The ball rolls, jumps, dashes or slams into it and comes out of the portal in the "Exit" field.
//
// ONE portal = this script on one object. Two portals that point at each other = a two-way pair
// (the prefab TeleportPortals has the pair already connected: drag it in, then move Portal_A and Portal_B).
//   Two-way        A.Exit = B   and   B.Exit = A
//   One-way        A.Exit = B   and   B.Exit = empty   (B only lets the ball out)
//   Chain          A.Exit = B,  B.Exit = C,  C.Exit = A
//
// WHAT THE BALL KEEPS: its speed, its dash (it goes on at the other side), its ground pound, its held orbs, its power.
// A teleport is NOT a landing: it never gives back the dash, the double jump, the glide or the flip.
// The ball never goes straight back: the portal it comes out of sleeps until the ball has left it.
//
// STRUCTURE (GameObject > Elemento > Interactables > Teleport Portals builds it):
//   Portal_A       this script + a Sphere Collider [trigger]
//    +- Visual     a Quad with the portal material (the picture only, no collider)
//
// CHANGE THE LOOK LATER: put another material on Visual, or drag another object into the Visual field
// (then tune Visual Scale). The gameplay does not depend on the picture.
//
// The pivot is the MIDDLE. To put it on a floor: Y = floor + Size / 2.
// Resize with Size, never with the scale.
[DisallowMultipleComponent]
[RequireComponent(typeof(SphereCollider))]
public class TeleportPortal : MonoBehaviour
{
    public enum ExitMotion
    {
        KeepMovement,   // the ball goes on exactly the way it was moving
        AlongArrow      // the ball is thrown along the red arrow (+X) of THIS portal, with the speed it came in with
    }

    [Header("Link")]
    [Tooltip("The portal where the ball comes out. Empty = this portal is an exit only.")]
    public TeleportPortal Exit;

    [Header("Size")]
    [Tooltip("Width of the black hole, in units (the ball is 1). On a floor: portal Y = floor + Size / 2.")]
    [Min(1f)] public float Size = 2.4f;

    [Tooltip("The part of the hole that teleports. Smaller = the ball must go deeper before it leaves.")]
    [Range(0.2f, 1f)] public float TriggerScale = 0.6f;

    [Header("How the ball comes OUT of this portal")]
    [Tooltip("Keep Movement: same speed, same direction as it came in.\n" +
             "Along Arrow: thrown along the red arrow (+X) of this portal. Rotate the portal around Z to aim (90 = up).")]
    public ExitMotion ComesOut = ExitMotion.KeepMovement;

    [Tooltip("Along Arrow only: the ball never comes out slower than this. 21 = the height of a normal jump when it points up.")]
    public float MinExitSpeed = 14f;

    [Tooltip("Along Arrow only: the ball never comes out faster than this.")]
    public float MaxExitSpeed = 28f;

    [Tooltip("Along Arrow only: how long (seconds) a sideways speed above the normal air speed is kept.")]
    public float KeepSpeedTime = 0.4f;

    [Header("Camera")]
    [Tooltip("Exit closer than this (units) = the camera slides quickly to the ball. Farther = it cuts there at once, like a respawn. 0 = always cut.")]
    [Min(0f)] public float CameraCutDistance = 14f;

    [Header("Effects and sound (existing ones)")]
    public bool PlayEffects = true;
    [Tooltip("Ball effect where the ball goes in")]
    public VfxType EnterEffect = VfxType.DashStart;
    [Tooltip("Ball effect where the ball comes out. Must be a DIFFERENT one than Enter Effect.")]
    public VfxType ExitEffect = VfxType.GravityFlip;
    [Tooltip("The colour of both effects")]
    public PowerUpType EffectColor = PowerUpType.Air;
    public bool PlaySound = true;
    public SfxType Sound = SfxType.GravityFlip;

    [Header("Picture")]
    [Tooltip("The picture (a child, no collider)")]
    public Transform Visual;

    [Tooltip("Scale of the picture for a hole of 1 unit. 3 fits the Singularity shader (its hole is a third of the Quad).")]
    [Min(0.01f)] public float VisualScale = 3f;

    [Tooltip("The portal swells for a moment when the ball goes through. 0.25 = 25 percent. 0 = off.")]
    [Range(0f, 1f)] public float PulseAmount = 0.25f;
    public float PulseTime = 0.25f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private const float BallRadius = 0.47f;

    private CC_ELEMENTO _arrived;           // the ball that just came out here: ignored until it leaves
    private float _pulseTimer;

    // found once, the first time the ball goes through
    private CC_ELEMENTO _cachedPlayer;
    private TrailRenderer[] _trails;
    private ParticleSystem[] _particles;

    // where the red arrow points, in world space
    public Vector3 Direction => transform.right;

    private float TriggerRadius => Size * 0.5f * TriggerScale;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------
    private void Awake()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    // Puts the trigger and the picture at the size you chose
    public void Apply()
    {
        if (TryGetComponent(out SphereCollider sphere))
        {
            sphere.isTrigger = true;
            sphere.center = Vector3.zero;
            sphere.radius = TriggerRadius;
        }

        SetVisualScale(1f);
    }

    private void SetVisualScale(float factor)
    {
        if (Visual != null)
            Visual.localScale = Vector3.one * (Size * VisualScale * factor);
    }

    // ------------------------------------------------------------------
    // GOING IN
    // ------------------------------------------------------------------
    private void OnTriggerEnter(Collider other)
    {
        if (Exit == null || Exit == this || !Exit.isActiveAndEnabled || !isActiveAndEnabled) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (player == _arrived) return;     // it just came out here

        // the character teleports itself at the start of its next step (the safe moment for the motor)
        player.EnterTeleport(this);
    }

    // The ball that came out here can use this portal again once it is really outside
    private void FixedUpdate()
    {
        if (_arrived == null) return;

        Vector3 away = _arrived.BallCenterPosition - transform.position;
        away.z = 0f;

        float outside = TriggerRadius + BallRadius + 0.15f;

        if (away.sqrMagnitude > outside * outside)
            _arrived = null;
    }

    private void OnDisable()
    {
        _arrived = null;
        _pulseTimer = 0f;
        SetVisualScale(1f);
    }

    // the small pulse
    private void Update()
    {
        if (_pulseTimer <= 0f) return;

        _pulseTimer -= Time.deltaTime;
        float k = Mathf.Clamp01(_pulseTimer / Mathf.Max(PulseTime, 0.01f));
        SetVisualScale(1f + PulseAmount * k * k);
    }

    // ------------------------------------------------------------------
    // COMING OUT (called by CC_ELEMENTO)
    // ------------------------------------------------------------------
    // Where the middle of the ball appears. It keeps its height inside the hole, so a ball that rolls on the
    // floor into one portal rolls on the floor out of the other one (no small fall).
    public Vector3 ArrivalPoint(TeleportPortal entry, Vector3 ballCenter)
    {
        float room = Mathf.Max(0f, Size * 0.5f - BallRadius - 0.02f);
        float height = Mathf.Clamp(ballCenter.y - entry.transform.position.y, -room, room);

        return transform.position + Vector3.up * height;
    }

    // The ball has moved from "from" to "to" (this = the portal it went into)
    public void OnTeleported(CC_ELEMENTO player, Vector3 from, Vector3 to)
    {
        Exit._arrived = player;

        _pulseTimer = PulseTime;
        Exit._pulseTimer = Exit.PulseTime;

        CleanTrails(player, to - from);
        MoveCamera(player, to - from, to);

        if (PlayEffects)
        {
            Vfx.PlayTinted(EnterEffect, from, Quaternion.identity, EffectColor);
            Vfx.PlayTinted(ExitEffect, to, Quaternion.identity, EffectColor);
        }

        if (PlaySound)
            Sfx.Play(Sound);
    }

    // ------------------------------------------------------------------
    // CAMERA
    // ------------------------------------------------------------------
    private void MoveCamera(CC_ELEMENTO player, Vector3 move, Vector3 ballCenter)
    {
        CinemachineCamera cam = player.PlayerCamera;
        if (cam == null) return;

        bool close = move.magnitude < CameraCutDistance;

        if (close && cam.Follow != null && cam.TryGetComponent(out CinemachinePositionComposer composer))
        {
            // SLIDE. Without this, the look-ahead would read the teleport as a huge speed and throw the camera too far:
            // we tell it that the target was moved, then put the camera back where it is so it slides from there.
            Vector3 position = cam.State.RawPosition;
            Quaternion rotation = cam.State.RawOrientation;

            composer.OnTargetObjectWarped(cam.Follow, move);
            composer.ForceCameraPosition(position, rotation);
            return;
        }

        // CUT: the same as a respawn, with the framing of the Camera Zone at the exit
        if (CameraZoneBlender.Current != null)
            CameraZoneBlender.Current.SnapTo(ballCenter);
        else
            cam.PreviousStateIsValid = false;
    }

    // ------------------------------------------------------------------
    // TRAILS
    // ------------------------------------------------------------------
    // Some ball effects leave particles for every unit travelled, and trails draw a line from the last position.
    // Without this, a teleport would draw a long streak across the level.
    private void CleanTrails(CC_ELEMENTO player, Vector3 move)
    {
        if (_cachedPlayer != player)
        {
            _cachedPlayer = player;
            _trails = player.GetComponentsInChildren<TrailRenderer>(true);
            _particles = Vfx.Instance != null
                ? Vfx.Instance.GetComponentsInChildren<ParticleSystem>(true)
                : new ParticleSystem[0];
        }

        for (int i = 0; i < _trails.Length; i++)
        {
            if (_trails[i] != null)
                _trails[i].Clear();
        }

        for (int i = 0; i < _particles.Length; i++)
        {
            ParticleSystem system = _particles[i];
            if (system == null || !system.isEmitting) continue;
            if (system.emission.rateOverDistanceMultiplier <= 0f) continue;

            // stop, move, start again: it begins fresh at the exit
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.transform.position += move;
            system.Play(false);
        }
    }

    // ------------------------------------------------------------------
    // SCENE VIEW
    // ------------------------------------------------------------------
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Vector3 here = transform.position;

        Gizmos.color = new Color(0.75f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireSphere(here, TriggerRadius);

        // the line to the exit, with an arrow head in the middle
        if (Exit != null && Exit != this)
        {
            Vector3 there = Exit.transform.position;
            Vector3 along = (there - here).normalized;
            Vector3 side = Vector3.Cross(along, Vector3.forward) * 0.35f;
            Vector3 head = Vector3.Lerp(here, there, 0.6f);

            Gizmos.DrawLine(here, there);
            Gizmos.DrawLine(head, head - along * 0.7f + side);
            Gizmos.DrawLine(head, head - along * 0.7f - side);
        }

        // the throw direction
        if (ComesOut == ExitMotion.AlongArrow)
        {
            Gizmos.color = new Color(1f, 0.35f, 0.3f, 1f);
            Vector3 tip = here + Direction * (Size * 0.5f + 1.5f);
            Vector3 up = transform.up * 0.3f;
            Gizmos.DrawLine(here, tip);
            Gizmos.DrawLine(tip, tip - Direction * 0.5f + up);
            Gizmos.DrawLine(tip, tip - Direction * 0.5f - up);
        }
    }
#endif
}
