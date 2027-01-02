using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using KinematicCharacterController;

// The states the character can be in (same idea as the "Multiple movement states" + "Charging state"
// sections of the walkthrough)
public enum CharacterState
{
    Default,
    Dashing,
    GroundPound,
    Dead,
    Finished,
    Held,       // hovering in a Dash Hold zone (appended, keep the order)
    Cable       // zipping through an ElectricCable (appended last, keep the order)
}

// What happened to an orb the ball holds (read by HeldOrbDots for the little orbiting dot).
// Append only: never reorder.
public enum HeldOrbChange
{
    Gained,     // an extra on top of a ready power: the dot appears and circles the ball
    Refilled,   // the power was used up: the orb only refills it, so the dot appears and goes straight into the ball
    Used,       // the extra was spent: the dot flies into the ball
    Lost,       // landed (Fire, Air, Water), timer ran out (Earth), or the power was lost: the dot ghosts out
    Cleared     // death or respawn: the dot just disappears
}

[RequireComponent(typeof(KinematicCharacterMotor))]
public class CC_ELEMENTO : MonoBehaviour, ICharacterController
{
    // ------------------------------------------------------------------
    // INPUTS AND CAMERA
    // ------------------------------------------------------------------
    public InputActionReference MoveAction;
    public InputActionReference JumpAction;
    public InputActionReference DashAction;
    public InputActionReference GroundPoundAction;
    public InputActionReference RunAction;           // optional: hold to run (only used if UseRun is on)
    public InputActionReference GravityFlipAction;   // used by the Vapor power (can share the Dash button)
    // optional: a button you HOLD to glide (can share the Dash / Flip button, you only have one element at a time).
    // Empty = the glide uses the jump button instead (release it once, then hold it while falling)
    public InputActionReference GlideAction;
    public CinemachineCamera PlayerCamera;

    // true  = 2.5D side-scroller (left/right only, ignores the camera direction)
    // false = movement relative to the camera (your original 3D version)
    public bool IsSideScroller = true;

    // ------------------------------------------------------------------
    // STICK (2.5D only)
    // ------------------------------------------------------------------
    // A stick pushed "right but a little down" gives x = 0.87 instead of 1, so the ball ran at 87% speed.
    // ON = three zones on the stick:
    //   under Stick Dead Zone            -> no move (pushing straight DOWN never makes you drift)
    //   Dead Zone -> Full Speed Threshold -> SLOW WALK, the speed grows with the push (tiptoe for precision)
    //   past Full Speed Threshold         -> FULL speed, even if the stick also leans up or down
    [Header("Stick")]
    [Tooltip("ON: slow walk for a small push, FULL speed past the threshold (even with the stick leaning a bit up or down). OFF: the speed simply follows the stick (old behaviour).")]
    public bool FullSpeedStick = true;

    [Tooltip("Sideways push under this = no move. 0.1 is enough (the Input System already removes the stick's own small drift).")]
    [Range(0f, 0.5f)] public float StickDeadZone = 0.1f;

    [Tooltip("Sideways push from this value = FULL speed. 0.6 = the stick can point about 50 degrees down and still runs full speed. Between Dead Zone and this = slow walk (0% to 100%, growing with the push).")]
    [Range(0.2f, 0.95f)] public float StickFullSpeedThreshold = 0.6f;

    // ------------------------------------------------------------------
    // MOVEMENT SETTINGS
    // ------------------------------------------------------------------
    // How fast you can move on the ground
    [Header("Movement")]
    public float MaxGroundSpeed = 11f;
    // How fast you can move in the air (same as ground = full air control, Super Meat Boy style)
    public float MaxAirSpeed = 11f;

    // How fast the velocity changes on the ground (units per second, high = snappy)
    public float GroundAcceleration = 120f;
    // How fast the velocity slows down when no input is pressed on the ground
    public float GroundDeceleration = 150f;
    // How fast the velocity changes in the air
    public float AirAcceleration = 80f;

    // How quickly the character turns
    public float RotationRate = 25f;

    // How strong the character falls (high gravity = tight jumps)
    public Vector3 Gravity = new Vector3(0, -70, 0);

    // ------------------------------------------------------------------
    // RUN SETTINGS (optional, Super Meat Boy style)
    // ------------------------------------------------------------------
    // OFF = the character works exactly like before. ON = holding the Run button gives a higher top speed.
    public bool UseRun = false;
    // Top speed while running (MaxGroundSpeed above is the walking speed)
    public float RunSpeed = 16f;
    // How fast the speed builds up while running (lower = more momentum, higher = snappier)
    public float RunAcceleration = 45f;

    // ------------------------------------------------------------------
    // JUMP SETTINGS
    // ------------------------------------------------------------------
    // How much upward velocity the jump adds
    public float JumpStrength = 21f;

    // Gravity is multiplied by this while falling (falling feels heavier than rising)
    public float FallGravityMultiplier = 1.4f;
    // Gravity is multiplied by this when the jump button is released early (short hop)
    public float JumpCutMultiplier = 2.5f;
    // Limit of the falling speed
    public float MaxFallSpeed = 28f;

    // Time after leaving the ground where you can still jump
    // (= JumpPostGroundingGraceTime in the walkthrough)
    public float CoyoteTime = 0.1f;
    // Time before landing where a jump press is remembered
    // (= JumpPreGroundingGraceTime in the walkthrough)
    public float JumpBufferTime = 0.1f;

    private bool hasDoubleJump;   // set by SetPower()

    // ------------------------------------------------------------------
    // WALL JUMP SETTINGS (Super Meat Boy style)
    // ------------------------------------------------------------------
    // BASE SKILL, not an element power: false until the ball gets the base electricity
    // (the Gold Halo ceremony at the end of the tutorial). Water no longer gives it.
    // Inspector: tick "Cheat Electricity" (Powers section) or use the new row in the top panel.
    private bool hasWallJump;   // set by SetPower()

    // How long you stay glued to the wall (no falling) when you first touch it
    public float WallStickTime = 0.25f;
    // How fast you slide down the wall after the stick time is over
    public float WallSlideSpeed = 4f;

    // The push away from the wall (horizontal) and up (vertical) when wall jumping
    public float WallJumpHorizontalSpeed = 12f;
    public float WallJumpVerticalSpeed = 20f;

    // Short time after a wall jump where the air control is locked,
    // so the player can't instantly steer back into the wall
    public float WallJumpControlLockTime = 0.15f;

    // OnMovementHit is only called while we push into the wall, so we remember the contact
    // for a few moments. This also lets the player press jump a tiny bit late.
    public float WallContactGraceTime = 0.1f;

    // How far (in units) the ball looks left and right for a wall while in the air, even when you
    // are NOT pushing into it (gliding next to it, stick released, drifting past it).
    // A jump pressed this close to a wall is a WALL jump, so it wins over the double jump.
    // 0 = only a real push into the wall counts (the old behaviour). Good range: 0.2 to 0.5
    public float WallJumpReach = 0.3f;

    // WALL JUMP LOOK-AHEAD: a jump pressed in the air while flying TOWARD a wall that you will reach before the
    // press runs out (Jump Buffer Time) waits for the wall and becomes a WALL jump, instead of burning the double jump.
    // This is the seconds of travel looked ahead (it never waits longer than the jump buffer). 0 = off (the old way:
    // a press before the wall is a double jump).
    public float WallJumpLookAhead = 0.1f;

    // ------------------------------------------------------------------
    // DASH SETTINGS
    // ------------------------------------------------------------------
    // false until the player picks up the power-up
    private bool hasDash;   // set by SetPower()
    public float DashSpeed = 28f;
    // distance of the dash = DashSpeed x DashDuration
    public float DashDuration = 0.15f;
    // small delay before the dash can come back
    public float DashCooldown = 0.25f;

    // ------------------------------------------------------------------
    // BLOCK MOMENTUM - breaking blocks makes the dash / the slam stronger
    // ------------------------------------------------------------------
    // Every breakable block (DestructibleObject) the dash BREAKS adds to the dash: a bit of speed and a bit of TIME.
    // A long row of blocks therefore carries you all the way through it (the dash reach is extended).
    // Only a block that really breaks counts (a hit on a tough block that is not broken yet does not).
    [Header("Block Momentum")]
    [Tooltip("Speed added to the dash for every block it breaks (units/second)")]
    public float DashBreakSpeedBonus = 3f;

    [Tooltip("Time added to the dash for every block it breaks (seconds). This is what extends the reach.")]
    public float DashBreakTimeBonus = 0.045f;

    [Tooltip("The most extra time a dash can gain in total (the cap on the reach)")]
    public float DashMaxExtraTime = 0.6f;

    [Tooltip("The dash never gets faster than this (keep it under ~40 so the player cannot tunnel through walls)")]
    public float DashMaxSpeed = 40f;

    [Tooltip("After a dash that broke blocks you keep this part of the dash speed (0 = off, 0.6 = 60%). Never below the run speed, never above Boost Max Speed.")]
    [Range(0f, 1f)] public float DashKeepSpeedFraction = 0.6f;

    // CHAIN FOLLOW: the dash keeps going while it breaks blocks, and stops a little after the LAST one.
    // It works with the blocks the dash touches AND the ones the chain reaction breaks ahead of it.
    // 0 = the old system (every block adds Dash Break Time Bonus, which overshoots on long chains).
    [Tooltip("CHAIN FOLLOW: the dash stops when the middle of the ball is this many units PAST the last block it broke. 1 = you arrive just after the chain. 0 = old system (Dash Break Time Bonus per block). Dash Max Extra Time still caps it.")]
    [Min(0f)] public float DashChainOvershoot = 1f;

    [Tooltip("Speed added to the ground pound for every block it falls through (units/second)")]
    public float GroundPoundBreakSpeedBonus = 3f;

    [Tooltip("The ground pound never gets faster than this (keep it under ~60)")]
    public float GroundPoundMaxSpeed = 60f;

    // ------------------------------------------------------------------
    // BOOST (a DashZone in Boost mode, a "dash ring") - works without any power
    // ------------------------------------------------------------------
    // After the boost you keep its speed this long (seconds), as long as you keep pushing the same way.
    public float BoostMomentumTime = 1.2f;

    // SONIC STYLE: after a boost, as long as you keep pushing the way it threw you, the speed limit keeps growing.
    // How much the limit grows per second (0 = off, you just keep the exit speed).
    public float BoostAcceleration = 12f;

    // The limit never grows beyond this (the run speed is 16, a dash is 28)
    public float BoostMaxSpeed = 30f;

    // On = the momentum does not run out while you keep pushing the same way (it ends a moment after you let go or turn)
    public bool BoostKeepWhilePushing = true;

    // ------------------------------------------------------------------
    // SLOPE CLIMB (Sonic style): run up a slope with boost speed and keep going UP the wall at its top
    // ------------------------------------------------------------------
    // Master switch (off = the wall just stops you, like before)
    public bool SlopeClimb = true;

    // On = only works while the boost momentum is alive. Off (default) = only SPEED counts, like Sonic.
    public bool ClimbNeedsBoost = false;

    // On (default) = the run must come OFF A SLOPE. Running straight into a flat wall does not climb.
    public bool ClimbNeedsSlope = true;

    // A floor counts as a slope when it is tilted at least this many degrees (the 45 degree slope = 45)
    public float ClimbSlopeMinAngle = 20f;

    // On (default) = only slopes that have the ClimbSlope component send you up the wall (give them their own color).
    // Off = every slope does it, like before. Only matters while Climb Needs Slope is on.
    public bool ClimbOnlyFromClimbSlopes = true;

    // How long (seconds) after leaving a slope the wall still counts as 'reached from a slope'
    public float ClimbSlopeMemory = 0.3f;

    // You need at least this speed when you hit the wall (walking 11, running 16, boost exit speed 18)
    public float ClimbMinSpeed = 17f;

    // How much of your speed turns into upward speed (0.9 = 90 %)
    public float ClimbSpeedConversion = 0.9f;

    // The upward speed never starts above this
    public float ClimbMaxSpeed = 22f;

    // How fast the upward speed fades, per second. Height climbed = speed x speed / (2 x this), so 16 -> about 4.3 units
    public float ClimbDeceleration = 30f;

    // The climb never lasts longer than this (seconds)
    public float ClimbMaxTime = 0.8f;

    // Small push into the wall so we keep touching it while we go up (units per second)
    public float ClimbWallPress = 2f;

    // The wall must touch us at least this often (seconds). When it stops, we reached the top
    public float ClimbContactGrace = 0.08f;

    // At the top of the wall: push over the edge (horizontal units per second), so we land on top
    public float ClimbLedgeHop = 6f;

    // After a climb, a new one cannot start for this long (seconds)
    public float ClimbCooldown = 0.25f;

    // ------------------------------------------------------------------
    // ONE-WAY PLATFORMS
    // ------------------------------------------------------------------
    // Press DOWN + JUMP while standing on a one-way platform to drop through it.
    // For this long (seconds) one-way platforms do not exist for us. It only has to be long enough to leave the top.
    public float DropThroughTime = 0.2f;

    // ------------------------------------------------------------------
    // GROUND POUND SETTINGS
    // ------------------------------------------------------------------
    // false until the player picks up the power-up
    private bool hasGroundPound;   // set by SetPower()
    // Short pause in the air before slamming down (like Mario)
    public float GroundPoundWindup = 0.12f;
    // How fast the character slams down
    public float GroundPoundSpeed = 40f;
    // Size of the shockwave when landing (hits destructible objects around the feet)
    public float GroundPoundRadius = 2.5f;
    // Which layers the shockwave looks at
    public LayerMask DestructibleLayers = ~0;

    // Small bounce after landing (Mario style). Apex = strength² / (2 x gravity), so 12 is about 1 unit.
    // A jump pressed right at the landing beats it and gives a full jump instead.
    public float GroundPoundBounceStrength = 12f;

    // ------------------------------------------------------------------
    // GLIDE SETTINGS (parachute, Peach style)
    // ------------------------------------------------------------------
    // false until the player picks up the power-up
    private bool hasGlide;   // set by SetPower()
    // Maximum falling speed while the parachute is open
    public float GlideFallSpeed = 3f;
    // How hard the parachute brakes the fall (gravity while falling is about 98, so 160 slows you down)
    public float GlideBrake = 160f;
    // true  = release the jump button once in the air, then press it again while falling (keeps normal jumps tight)
    // false = holding jump through the whole jump also glides
    public bool GlideNeedsNewPress = true;
    // true = holding glide against a wall (touching it, or within Wall Jump Reach) folds the parachute:
    // the ball grabs the wall and does the normal wall slide (stick, then slide), no stick push needed.
    // Press jump = wall jump. Push AWAY from the wall = let go, the parachute opens again.
    public bool GlideClosesOnWall = true;
    // true (recommended) = the sail only folds when you really TOUCH the wall AND push the stick into it.
    //   Gliding past walls, columns and platform edges never closes the sail (same rule as the 3D Hub).
    // false = in 2.5D the sail also folds when a wall is only within Wall Jump Reach and you are not pushing away
    //   (easier wall grab, but the sail closes near every wall and that uses up your glide)
    public bool GlideFoldNeedsPush = true;
    // While the parachute is folded on a wall, this small push keeps the ball against it (units per second)
    public float GlideWallPress = 3f;
    // true = ONE glide per trip in the air, like the double jump and the dash: once the parachute closes
    // (you let go of the button, or it folds on a wall) it cannot open again until you touch the ground
    // (or take an Air recharge orb). Stops climbing a single wall with wall jump + glide.
    // false = the parachute can open again as often as you want in the air (the old behaviour)
    public bool GlideOncePerAir = true;
    // A glide shorter than this (seconds, all opens of this jump added up) does not use it up:
    // an accidental tap or a sail that opens for a split second at the top of a jump is forgiven
    public float GlideMinOpenTime = 0.15f;
    // A sail that closes and opens again within this time (seconds) is still the same glide
    // (a quick release of the button, the edge of a wind zone). 0 = any close uses it up at once
    public float GlideReopenGrace = 0.12f;
    // true = the glide is the SECOND HALF of the double jump: it only exists after you double jumped in this trip
    // in the air. Double jump, keep holding (or press again later) and the sail opens once you fall.
    // Air is ONE move: when the double jump diamond greys out, the glide is all you have left.
    // (Every double jump, including the extra one from an Air orb, gives a fresh glide.)
    // false = the glide works without a double jump (once per trip in the air).
    public bool GlideNeedsDoubleJump = true;

    // ------------------------------------------------------------------
    // VAPOR SETTINGS (gravity flip, Metal Storm style)
    // ------------------------------------------------------------------
    // false until the player picks up the power-up
    private bool hasGravityFlip;   // set by SetPower()
    // Speed given toward the new "floor" at the moment of the flip (so it feels instant, not floaty)
    public float FlipLaunchSpeed = 10f;
    // Short delay before the next flip
    public float FlipCooldown = 0.15f;
    // A flip pressed this many seconds BEFORE it becomes possible (just before an orb, just before landing) still happens
    public float FlipBufferTime = 0.12f;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    public CharacterState CurrentState = CharacterState.Default;

    // read by BallVisuals (parachute) and the debug overlay
    public bool IsGliding { get; private set; }
    public bool IsGravityFlipped => _gravityFlipped;

    // gravity is turned around while the Vapor power has flipped us
    private Vector3 CurrentGravity => _gravityFlipped ? -Gravity : Gravity;

    // inputs
    private Vector3 _moveInput;
    private Vector3 _lookInput;

    // 2.5D: the last way the player pushed (left or right). The character itself never turns in side-scroller mode,
    // so this is what a dash with no direction held uses.
    private Vector3 _facing = Vector3.right;

    // jump
    private float _jumpBufferTimer;
    private float _coyoteTimer;
    private bool _jumpConsumed;
    private bool _doubleJumpConsumed;
    private int _extraAirJumps;       // from an Air recharge orb: extra jumps in the air until we land (the triple jump)
    private int _extraFlips;          // from a Water recharge orb: extra gravity flips until we land

    // AFTERSHOCK (from slamming an Orb_Earth): the next ground pound on normal ground launches like the pad did.
    // It is the only held orb that survives landing; it has a timer instead.
    private float _aftershockTimer;       // seconds left (0 = none)
    private float _aftershockDuration;    // the full time it was given (for the pulse that speeds up)
    private float _aftershockStrength;    // the launch strength (the pad's Ground Pound Launch Strength)
    private bool _jumpedThisFrame;

    // wall jump
    private Vector3 _wallNormal;          // points away from the wall, towards the player
    private float _wallContactTimer;
    private float _wallStickTimer;
    private float _wallJumpLockTimer;
    private float _wallTouchTimer;         // a REAL touch (we pushed into the wall): drives the stick time, the slide and the glide fold
    private Vector3 _lastWallJumpNormal;   // the wall we just kicked off (the reach check ignores it for a moment)
    private readonly RaycastHit[] _wallProbeHits = new RaycastHit[8];

    // dash
    private bool _dashRequested;
    private bool _dashUsed;
    private Vector3 _dashDirection;
    private Vector3 _dashVelocity;
    private float _dashTimeRemaining;
    private float _dashSpeedNow;            // the dash speed, grows with every block broken
    private float _dashExtraTime;           // the time gained from broken blocks (capped)
    private int _dashBlocksBroken;          // blocks broken by this dash
    private float _slamSpeed;               // the slam speed, grows with every block fallen through
    private float _dashCooldownTimer;
    private bool _dashRefillPending;        // we LANDED: the dash comes back as soon as the cooldown is over, even if we left the ground since
    private bool _dashLeftGround;           // the ball was in the air at some point since the dash was used (so touching ground = a real landing)

    // boost (see BoostLaunch)
    private bool _boostRequested;
    private bool _boostActive;              // the current "dash" is a boost
    private Vector3 _boostDirection;
    private float _boostSpeed;
    private float _boostTime;
    private float _boostExitSpeed;
    // DASH ZONE: Lane (forces the dash direction while inside) and Charge (extra dashes until landing)
    private DashZone _laneZone;
    private Vector3 _laneDirection;
    private int _dashCharges;
    private float _superDashMultiplier = 1f;   // > 1 = the next dash is longer (from a Super Dash zone)

    private float _boostMomentumTimer;      // while > 0 the speed limit is raised to _boostCap
    private float _boostCap;

    // slope climb (see HandleClimbHit)
    private bool _climbing;
    private Vector3 _climbWallNormal;       // points away from the wall, towards the player
    private float _climbSpeed;
    private float _climbTimeLeft;
    private float _climbContactTimer;
    private float _climbCooldownTimer;
    private Vector3 _preMoveVelocity;       // the velocity we asked for this step, before the wall stopped us

    private float _slopeContactTimer;      // > 0 = we were on a slope a moment ago
    private Collider _lastSlopeCollider;    // the slope we checked last (so we only look for ClimbSlope when it changes)
    private ClimbSlope _lastClimbSlope;     // its ClimbSlope component (null = a normal slope)

    // read by BallVisuals / debug
    public bool IsClimbing => _climbing;

    // dash hold zone (the barrel)
    private DashZone _holdZone;
    private DashZone _holdLastZone;         // the zone we were just thrown from: it cannot catch us again until we leave it
    private bool _holdRequested;
    private float _holdTimer;

    // electric cable
    private ElectricCable _cable;
    private bool _cableRequested;
    private float _cableDistance;           // units from the start node
    private float _cableDirection = 1f;     // 1 = toward the end node, -1 = toward the start node
    private bool _cableAtEnd;
    private Vector2 _cablePush;             // the last stick direction (only a NEW push turns the ball around)
    private readonly Collider[] _cableOverlaps = new Collider[8];

    // teleport portal
    private TeleportPortal _teleportEntry;  // the portal we just touched (null = none), handled at the start of the next step

    // one-way platform drop-through: > 0 while one-way platforms are ignored
    private float _dropThroughTimer;

    // ground pound
    private bool _groundPoundRequested;
    private float _groundPoundWindupRemaining;
    private bool _bounceRequested;   // set on landing, applied in UpdateVelocity
    private bool _isBouncing;        // true while going up from the bounce

    // sound
    private float _airTime;            // how long we have been in the air (a landing sound needs a real fall)

    // Jump, Land, DoubleJump and GroundPoundImpact appear this many units ABOVE the pivot (0 = at the pivot).
    // Raise it if the effect looks too low under the ball, lower it if it floats.
    [Header("Effects")]
    public float EffectFeetHeight = 0.15f;

    // The run trail only shows when the ball is at least this fraction of the run speed (0.85 = near top speed)
    [Range(0.5f, 1f)] public float RunTrailSpeedFraction = 0.85f;

    // where the feet effects appear: just above the pivot, along the ball's up direction (follows a gravity flip)
    private Vector3 FeetPosition => _kinematicMotor.TransientPosition + _kinematicMotor.TransientRotation * Vector3.up * EffectFeetHeight;

    // where the effects appear: the middle of the ball (the pivot is at the feet)
    private Vector3 BallCenter => _kinematicMotor.TransientPosition + _kinematicMotor.TransientRotation * _capsule.center;

    // bounce pad
    private float _padLaunchSpeed;     // set by LaunchFromPad, applied in UpdateVelocity (0 = nothing waiting)
    private Vector3 _padLaunchDirection;   // world direction of a ROTATED pad (zero = straight up for the ball)
    private float _padLaunchKeepTime;      // diagonal launch: how long the sideways speed is kept in the air
    private bool _padLaunchResetsPowers;   // this launch counts as a landing (see ResetPowersOnPadLaunch)
    private Collider _lastSlamGround;      // the broken block the slam just went through (see PostGroundingUpdate)
    private float _recentSlamTimer;    // >0 for a moment after a ground pound landing

    // ice
    private Collider _lastGroundCollider;   // the ground we checked last (so we only look again when it changes)
    private IceSurface _currentIce;           // the ice under our feet (null = normal ground)

    // run
    private bool _isRunning;

    // glide
    private bool _glideReady;      // the jump button was released in the air, so the next press can open the parachute
    private bool _glideLatched;    // true while gliding: the speed limit is frozen (pressing/releasing run does nothing)
    private float _glideSpeedCap;  // the horizontal speed limit chosen when the parachute opened
    private bool _glideSpent;      // the parachute was open and closed in this trip in the air (see GlideOncePerAir)
    private bool _glideUnlocked;   // we double jumped in this trip in the air, so the glide exists (see GlideNeedsDoubleJump)
    private float _glideOpenTime;  // how long the parachute has been open in this trip in the air (all opens added up)
    private float _glideCloseTimer; // > 0 = the sail just closed: when it reaches 0 the glide is used up (see GlideReopenGrace)

    // wind (UpdraftFan and GustLane): the speed kept after leaving a gust
    private float _windKeepTimer;
    private float _windKeepSpeed;

    // conveyor panels
    private ConveyorPanel _currentBelt;      // the belt under our feet
    private Vector3 _beltVelocity;           // what the belt adds right now
    private float _beltKeepTimer;            // after leaving a belt, in the air
    private float _beltKeepSpeed;
    private ConveyorPanel _wallBelt;         // the belt wall we are touching
    private Vector3 _wallBeltNormal;
    private float _wallBeltTimer;
    private bool _beltClinging;              // stuck to a belt wall until we jump, push away, land or lose the wall

    // water
    private WaterZone _water;                // the pool we are in (null = none)
    private WaterZone _leftWater;            // the pool we have just left

    // the wind we already heard, so its sound plays once when the glide enters it
    private UpdraftFan _heardUpdraft;
    private GustLane _heardGust;

    // flip pads (Vapor and Ice)
    private bool _padGravityRequested;
    private bool _padGravityFlipped;         // what the pad asked for
    private bool _flippedByPad;              // upside down because of a pad: keep it without the Water power

    // used by MemoryLeak
    public bool IsSlamming => CurrentState == CharacterState.GroundPound && _groundPoundWindupRemaining <= 0f;
    public Vector3 UpDirection => _kinematicMotor.CharacterUp;

    // gravity flip (vapor)
    private bool _flipRequested;
    private bool _gravityFlipped;
    private bool _flipUsed;       // one flip per trip, given back when we land
    private bool _justFlipped;
    private float _flipCooldownTimer;
    private float _flipBufferTimer;
    private CapsuleCollider _capsule;

    // the Motor of the character
    private KinematicCharacterMotor _kinematicMotor;

    private void Start()
    {
        Initialize();
    }

    // CHAIN FOLLOW listens to every block that breaks (the ones the chain reaction breaks ahead of the ball too)
    private void OnEnable()
    {
        DestructibleObject.Broken += OnBlockBroken;
    }

    private void OnDisable()
    {
        DestructibleObject.Broken -= OnBlockBroken;
    }

    private void Initialize()
    {
        // connect the motor from the KCC asset to this game object
        _kinematicMotor = GetComponent<KinematicCharacterMotor>();
        _kinematicMotor.CharacterController = this;
        _capsule = GetComponent<CapsuleCollider>();

        // start with the power chosen in the Inspector (None = no power)
        _awakeDone = true;
        SetPower(StartingPower);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public Vector2 ReplayPosition => _kinematicMotor != null ? (Vector2)_kinematicMotor.TransientPosition : (Vector2)transform.position;
    public Vector2 ReplayVelocity => _kinematicMotor != null ? (Vector2)_kinematicMotor.BaseVelocity : Vector2.zero;

    public void SnapReplayState(Vector2 position, Vector2 velocity, bool bypassInterpolation = false)
    {
        if (_kinematicMotor == null) return;

        Vector3 currentPos = _kinematicMotor.TransientPosition;
        _kinematicMotor.SetPosition(new Vector3(position.x, position.y, currentPos.z), bypassInterpolation);

        Vector3 currentVel = _kinematicMotor.BaseVelocity;
        _kinematicMotor.BaseVelocity = new Vector3(velocity.x, velocity.y, currentVel.z);
    }

    private void ConsumeReplayFrameActions(float deltaTime)
    {
        if (Elemento.TrailerTools.TrailerReplayManager.ConsumeJumpPressed())
            _jumpBufferTimer = JumpBufferTime;
        else
            _jumpBufferTimer -= deltaTime;

        if (Elemento.TrailerTools.TrailerReplayManager.ConsumeDashPressed())
            _dashRequested = true;

        if (Elemento.TrailerTools.TrailerReplayManager.ConsumeGroundPoundPressed())
            _groundPoundRequested = true;

        if (Elemento.TrailerTools.TrailerReplayManager.ConsumeFlipPressed())
            _flipBufferTimer = FlipBufferTime;
        else
            _flipBufferTimer -= deltaTime;

        if (_flipBufferTimer > 0f)
            _flipRequested = true;
    }
#endif

    // Update runs every frame, so this is where we catch the button presses.
    // We only REMEMBER them here. The velocity is changed later, in UpdateVelocity,
    // because the walkthrough says all velocity must be handled there.
    private void Update()
    {
        // while the game is paused (PauseMenu sets Time.timeScale to 0) the buttons are ignored,
        // so a press made in the menu can't wait there and become a jump when the game resumes
        if (Time.timeScale == 0f) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Elemento.TrailerTools.TrailerReplayManager.IsReplaying) return;
#endif

        // the press that confirmed an Aether rewind is not a jump: wait until the button is let go once
        if (_ignoreJumpPress && !JumpAction.action.IsPressed())
            _ignoreJumpPress = false;

        if (!_ignoreJumpPress && JumpAction.action.WasPressedThisFrame())
            _jumpBufferTimer = JumpBufferTime;
        else
            _jumpBufferTimer -= Time.deltaTime;

        if (DashAction != null && DashAction.action.WasPressedThisFrame())
            _dashRequested = true;

        if (GroundPoundAction != null && GroundPoundAction.action.WasPressedThisFrame())
            _groundPoundRequested = true;

        // the flip press is remembered for a moment (like the jump), so pressing a hair early still works
        if (GravityFlipAction != null && GravityFlipAction.action.WasPressedThisFrame())
            _flipBufferTimer = FlipBufferTime;
        else
            _flipBufferTimer -= Time.deltaTime;

        if (_flipBufferTimer > 0f)
            _flipRequested = true;
    }

    // ------------------------------------------------------------------
    // ICharacterController CALLBACKS
    // ------------------------------------------------------------------
    public void BeforeCharacterUpdate(float deltaTime)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Elemento.TrailerTools.TrailerReplayManager.IsReplaying)
            ConsumeReplayFrameActions(deltaTime);
#endif
        // read the player input first
        UpdateInputs();

        // a teleport portal goes first, so everything below already looks at the new place
        HandleTeleportRequest();

        // is a wall within reach? (a jump near a wall = wall jump, even without pushing into it)
        ProbeWallReach();

        // are we in the water?
        UpdateWater();
        HandlePadGravity();

        // check if we should start a dash or a ground pound
        HandleCableRequest();
        HandleHoldRequest();
        HandleHold(deltaTime);
        HandleDashInput();
        HandleBoostRequest();
        HandleGroundPoundInput();
        HandleFlipInput();
    }

    private void UpdateInputs()
    {
        // read the 2D move action from the new input system
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Vector2 moveActionInput = Elemento.TrailerTools.TrailerReplayManager.IsReplaying
            ? Elemento.TrailerTools.TrailerReplayManager.MoveInput
            : (MoveAction != null ? MoveAction.action.ReadValue<Vector2>() : Vector2.zero);
#else
        Vector2 moveActionInput = MoveAction.action.ReadValue<Vector2>();
#endif

        if (IsSideScroller)
        {
            // side-scroller: only left / right (x axis), nothing on z
            float x = moveActionInput.x;

            // FULL SPEED STICK: dead zone = nothing, small push = slow walk, past the threshold = full speed
            if (FullSpeedStick)
            {
                float push = Mathf.Abs(x);
                float full = Mathf.Max(StickFullSpeedThreshold, StickDeadZone + 0.01f);

                if (push <= StickDeadZone)
                    x = 0f;
                else if (push >= full)
                    x = Mathf.Sign(x);
                else
                    x = Mathf.Sign(x) * Mathf.InverseLerp(StickDeadZone, full, push);
            }

            _moveInput = new Vector3(x, 0, 0);
            _moveInput = Vector3.ClampMagnitude(_moveInput, 1);

            if (Mathf.Abs(x) > 0.01f)
                _facing = new Vector3(Mathf.Sign(x), 0f, 0f);
        }
        else
        {
            // 3D: turn the 2D values into 3D (y is 0 because we don't move up/down with the stick)
            _moveInput = new Vector3(moveActionInput.x, 0, moveActionInput.y);
            _moveInput = Vector3.ClampMagnitude(_moveInput, 1);

            Quaternion cameraRotation = PlayerCamera.State.GetFinalOrientation();

            // walking on the ceiling (3D only): the ball's "up" points down but the camera stays upright,
            // so the turn below would swap left and right. Flip the stick's x back so "right" stays
            // right on screen.
            if (Vector3.Dot(_kinematicMotor.CharacterUp, cameraRotation * Vector3.up) < 0f)
            {
                _moveInput.x = -_moveInput.x;
            }

            // move relative to the camera direction
            _moveInput = GetCameraPlanarRotation(cameraRotation) * _moveInput;
        }

        // save the move direction as the look direction
        _lookInput = _moveInput;

        // is the run button held? (always false while UseRun is off, so nothing changes)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _isRunning = UseRun && (Elemento.TrailerTools.TrailerReplayManager.IsReplaying
            ? Elemento.TrailerTools.TrailerReplayManager.RunHeld
            : RunAction != null && RunAction.action.IsPressed());
#else
        _isRunning = UseRun && RunAction != null && RunAction.action.IsPressed();
#endif
    }

    // logic to get the camera direction flattened on the character's plane
    private Quaternion GetCameraPlanarRotation(Quaternion cameraRotation)
    {
        Vector3 cameraPlanarDirection = Vector3.ProjectOnPlane(cameraRotation * Vector3.forward, _kinematicMotor.CharacterUp).normalized;

        if (cameraPlanarDirection.sqrMagnitude == 0)
        {
            cameraPlanarDirection = Vector3.ProjectOnPlane(cameraRotation * Vector3.up, _kinematicMotor.CharacterUp).normalized;
        }

        return Quaternion.LookRotation(cameraPlanarDirection, _kinematicMotor.CharacterUp);
    }

    // this rotates the character
    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        // 2.5D: the character NEVER turns left/right. Its own X axis always points to the world's right.
        // Why: Cinemachine's Target Offset (and the Camera Zones' offsets) is measured in the character's own axes.
        // When the character turned around, an offset like (2, 0.5, 0) swung from one side of the depth axis to the
        // other, and the camera zoomed in and out. The ball's look is not affected (BallVisuals rolls the mesh itself).
        // Upside down (Vapor), "up" follows the gravity and X still points right.
        if (IsSideScroller)
        {
            Vector3 up = _kinematicMotor.CharacterUp;
            currentRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.right, up), up);
            return;
        }

        // no turning while dead or finished
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished || _lookInput == Vector3.zero) return;

        // 3D mode: turn toward the move direction, always around the character's UP axis
        Quaternion targetRotation = Quaternion.LookRotation(_lookInput, _kinematicMotor.CharacterUp);
        currentRotation = Quaternion.Slerp(currentRotation, targetRotation, Mathf.Clamp01(deltaTime * RotationRate));
    }

    // "What should my velocity be right now?"
    // "ref" means we change the motor's own velocity value, not a copy of it
    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        // AirMovement turns this on again if the parachute is open this frame
        IsGliding = false;

        switch (CurrentState)
        {
            case CharacterState.Default:
                {
                    // remember that we are on a slope (the climb needs it)
                    if (_kinematicMotor.GroundingStatus.IsStableOnGround
                        && Vector3.Angle(_kinematicMotor.GroundingStatus.GroundNormal, _kinematicMotor.CharacterUp) >= ClimbSlopeMinAngle
                        && SlopeAllowsClimb(_kinematicMotor.GroundingStatus.GroundCollider))
                    {
                        _slopeContactTimer = ClimbSlopeMemory;
                    }

                    // climbing a wall: its own movement, no ground, no air, no normal jump
                    if (_climbing)
                    {
                        ClimbMovement(ref currentVelocity, deltaTime);
                        break;
                    }

                    // stuck to a belt wall? (ends it when we land, push away, or the wall is gone)
                    UpdateBeltCling(ref currentVelocity);

                    // is the character standing on the ground?
                    if (_kinematicMotor.GroundingStatus.IsStableOnGround)
                    {
                        GroundMovement(ref currentVelocity, deltaTime);
                    }
                    // or in the air?
                    else
                    {
                        AirMovement(ref currentVelocity, deltaTime);
                    }

                    // check if a jump should happen
                    HandleJumping(ref currentVelocity);

                    // the small bounce after a ground pound (a jump wins over it)
                    HandleBounce(ref currentVelocity);

                    // a bounce pad launch (beats the small bounce)
                    HandlePadLaunch(ref currentVelocity);

                    // hopping out of the water
                    HandleWaterExit(ref currentVelocity);

                    // remember what we wanted, the wall hit that follows needs the speed from BEFORE the stop
                    _preMoveVelocity = currentVelocity;
                    break;
                }

            case CharacterState.Held:
                {
                    // hovering in a Dash Hold zone: no movement of its own (HandleHold places the ball)
                    currentVelocity = Vector3.zero;
                    break;
                }

            case CharacterState.Cable:
                {
                    CableMovement(ref currentVelocity, deltaTime);
                    break;
                }

            case CharacterState.Dashing:
                {
                    // constant velocity, no gravity while dashing (same as the Charging state)
                    currentVelocity = _dashVelocity;
                    break;
                }

            case CharacterState.GroundPound:
                {
                    if (_groundPoundWindupRemaining > 0f)
                    {
                        // 1) windup: hang in the air for a moment
                        currentVelocity = Vector3.zero;
                    }
                    else
                    {
                        // 2) slam: straight down, fast
                        currentVelocity = -_kinematicMotor.CharacterUp * _slamSpeed;
                    }
                    break;
                }

            case CharacterState.Dead:
                {
                    // dead = no movement at all
                    currentVelocity = Vector3.zero;
                    break;
                }

            case CharacterState.Finished:
                {
                    // During the exit animation a script moves the ball (see MoveBallCenterTo), so the motor adds nothing
                    if (_scriptedMotion)
                    {
                        currentVelocity = Vector3.zero;
                        break;
                    }

                    // The level is complete: slide to a stop. Gravity still works, so a finish
                    // touched in mid-air ends with the character landing instead of floating.
                    Vector3 up = _kinematicMotor.CharacterUp;
                    Vector3 vertical = Vector3.Project(currentVelocity, up);
                    Vector3 horizontal = currentVelocity - vertical;

                    horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, GroundDeceleration * deltaTime);

                    if (_kinematicMotor.GroundingStatus.IsStableOnGround)
                        vertical = Vector3.zero;
                    else
                        vertical += CurrentGravity * deltaTime;

                    currentVelocity = horizontal + vertical;
                    break;
                }
        }
    }

    // "Called after the character moved": timers, resets and state changes live here
    public void AfterCharacterUpdate(float deltaTime)
    {
        // timers that always count down, whatever the state
        _dashCooldownTimer -= deltaTime;
        _boostMomentumTimer -= deltaTime;
        _windKeepTimer -= deltaTime;
        _wallBeltTimer -= deltaTime;

        if (!_kinematicMotor.GroundingStatus.IsStableOnGround)
            _beltKeepTimer -= deltaTime;

        // landing ends the speed kept from a gust
        if (_kinematicMotor.GroundingStatus.IsStableOnGround)
            _windKeepTimer = 0f;

        _climbCooldownTimer -= deltaTime;
        _slopeContactTimer -= deltaTime;

        // the dash is used and we are in the air: the next ground touch will be a real LANDING
        if (_dashUsed && !_kinematicMotor.GroundingStatus.IsStableOnGround)
            _dashLeftGround = true;

        // SONIC STYLE: pushing the way the boost threw us raises the speed limit (and keeps the momentum alive)
        if (_boostMomentumTimer > 0f && BoostAcceleration > 0f && _moveInput.sqrMagnitude > 0.01f
            && Vector3.Dot(_moveInput.normalized, _boostDirection) > 0.7f)
        {
            _boostCap = Mathf.MoveTowards(_boostCap, BoostMaxSpeed, BoostAcceleration * deltaTime);

            if (BoostKeepWhilePushing)
                _boostMomentumTimer += deltaTime;
        }

        _dropThroughTimer -= deltaTime;
        _wallJumpLockTimer -= deltaTime;
        _wallContactTimer -= deltaTime;
        _wallTouchTimer -= deltaTime;
        _flipCooldownTimer -= deltaTime;
        _recentSlamTimer -= deltaTime;

        // the Earth charge runs out by itself (landing does NOT remove it)
        if (_aftershockTimer > 0f)
        {
            _aftershockTimer -= deltaTime;

            if (_aftershockTimer <= 0f)
            {
                _aftershockTimer = 0f;
                RaiseHeldOrb(PowerUpType.Earth, HeldOrbChange.Lost);
            }
        }

        // SOUND: a landing after a real fall (not a tiny bump)
        if (_kinematicMotor.GroundingStatus.IsStableOnGround)
        {
            if (_airTime > 0.15f && CurrentState == CharacterState.Default)
            {
                Sfx.Play(SfxType.Land);
                Vfx.Play(VfxType.Land, FeetPosition, _kinematicMotor.TransientRotation);
            }

            _airTime = 0f;
        }
        else
        {
            _airTime += deltaTime;
        }

        // the stick time only runs while we really touch the wall
        if (_wallTouchTimer > 0f)
            _wallStickTimer -= deltaTime;

        switch (CurrentState)
        {
            case CharacterState.Default:
                {
                    if (_kinematicMotor.GroundingStatus.IsStableOnGround && !_jumpedThisFrame && !_justFlipped)
                    {
                        // touching the ground: give back the jumps and refresh the coyote timer
                        _jumpConsumed = false;
                        _doubleJumpConsumed = false;
                        _coyoteTimer = CoyoteTime;
                        _isBouncing = false;
                        _flipUsed = false;   // a new flip is possible after landing
                        LoseAirExtras();     // recharge orb extras only last until we land (the dot ghosts out)

                        // give back the dash:
                        //   - standing on the ground when the cooldown ends (a dash along the floor) = back, like before
                        //   - a real LANDING (we were in the air since the dash) = back as soon as the cooldown ends,
                        //     even if we already jumped off again (the fast platform-hopping fix)
                        //   - a dash along the floor that rolls off a ledge gets nothing until the next landing
                        if (_dashUsed)
                        {
                            if (_dashCooldownTimer <= 0f)
                                _dashUsed = false;
                            else if (_dashLeftGround)
                                _dashRefillPending = true;
                        }

                        // extra dashes and the super dash only last until you land
                        if (_dashCharges > 0)
                        {
                            _dashCharges = 0;
                            RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Lost);
                        }
                        _superDashMultiplier = 1f;
                    }
                    else
                    {
                        // in the air: the coyote time runs out
                        _coyoteTimer -= deltaTime;
                    }

                    // we landed since the last dash: the dash is back as soon as the cooldown ends
                    if (_dashRefillPending && _dashCooldownTimer <= 0f)
                        _dashUsed = false;

                    // dash back = nothing waiting anymore
                    if (!_dashUsed)
                    {
                        _dashRefillPending = false;
                        _dashLeftGround = false;
                    }
                    break;
                }

            case CharacterState.Dashing:
                {
                    _dashTimeRemaining -= deltaTime;

                    // dash time is over, go back to the default state
                    if (_dashTimeRemaining <= 0f)
                        TransitionToState(CharacterState.Default);
                    break;
                }

            case CharacterState.GroundPound:
                {
                    // count down the windup
                    if (_groundPoundWindupRemaining > 0f)
                        _groundPoundWindupRemaining -= deltaTime;
                    break;
                }
        }

        _justFlipped = false;
    }

    // ------------------------------------------------------------------
    // MOVEMENT
    // ------------------------------------------------------------------
    // Looks at the ground under the feet, but only when it is a NEW ground (so it costs almost nothing)
    private void UpdateGroundSurface()
    {
        Collider ground = _kinematicMotor.GroundingStatus.GroundCollider;

        if (ground == _lastGroundCollider) return;

        _lastGroundCollider = ground;
        _currentIce = ground != null ? ground.GetComponentInParent<IceSurface>() : null;
        _currentBelt = ground != null ? ground.GetComponentInParent<ConveyorPanel>() : null;
    }

    // logic for the ground movement
    private void GroundMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        // holding the run button (only if UseRun is on) = higher top speed, slower build-up
        float maxSpeed = _isRunning ? RunSpeed : MaxGroundSpeed;

        // after a boost: the speed limit stays high for a moment
        if (_boostMomentumTimer > 0f)
            maxSpeed = Mathf.Max(maxSpeed, _boostCap);
        float pushAccel = _isRunning ? RunAcceleration : GroundAcceleration;
        float stopAccel = GroundDeceleration;

        // ICE: a slippery ground lowers the grip (slow to start, slow to stop, slow to turn around)
        UpdateGroundSurface();

        if (_currentIce != null)
        {
            pushAccel = Mathf.Min(pushAccel, _currentIce.Acceleration);
            stopAccel = Mathf.Min(stopAccel, _currentIce.Deceleration);
        }

        if (_water != null)
            maxSpeed *= _water.MoveSpeedScale;

        // CONVEYOR: work with our own speed (without the belt), then add the belt back at the end
        currentVelocity -= _beltVelocity;

        Vector3 targetVelocity = _moveInput * maxSpeed;

        // accelerate when pushing, decelerate (faster) when releasing
        float accel = _moveInput.sqrMagnitude > 0.01f ? pushAccel : stopAccel;

        // on the ground the glide is closed again (it needs a new press in the next jump)
        _glideReady = false;
        _glideLatched = false;
        _glideSpent = false;   // touching the ground gives the glide back
        _glideUnlocked = false;
        _glideOpenTime = 0f;
        _glideCloseTimer = 0f;
        _heardUpdraft = null;
        _heardGust = null;

        // the air loops only exist in the air: turn them off when we touch the ground
        // (SetLoop does nothing if the loop is already off, so this costs nothing)
        Vfx.SetLoop(VfxType.GlideStream, false);
        Vfx.SetLoop(VfxType.WallSlide, false);

        // MoveTowards changes the velocity by a fixed amount per second (snappier than Lerp)
        currentVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, accel * deltaTime);

        // only the sideways belts act on the ground (and on the ceiling when upside down)
        Vector3 beltTarget = _currentBelt != null
            ? Vector3.ProjectOnPlane(_currentBelt.Velocity, _kinematicMotor.CharacterUp)
            : Vector3.zero;
        float grip = _currentBelt != null ? _currentBelt.Grip : GroundDeceleration;

        _beltVelocity = Vector3.MoveTowards(_beltVelocity, beltTarget, grip * deltaTime);
        currentVelocity += _beltVelocity;

        // remember the speed, so jumping off the belt keeps it for a moment
        if (_currentBelt != null && beltTarget.sqrMagnitude > 0.01f)
        {
            _beltKeepTimer = _currentBelt.KeepTime;
            _beltKeepSpeed = currentVelocity.magnitude;
        }
        else
        {
            _beltKeepTimer = 0f;
        }

        // RUN TRAIL: a light trace behind us, only when we run AND are really fast (so it is earned, not constant)
        bool trailOn = _isRunning && currentVelocity.magnitude >= RunSpeed * RunTrailSpeedFraction;
        Vfx.SetLoop(VfxType.RunTrail, trailOn);
    }

    // logic for the air movement
    private void AirMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        // no run trail in the air
        Vfx.SetLoop(VfxType.RunTrail, false);

        // off the belt: its speed is now part of our own speed
        _beltVelocity = Vector3.zero;

        // split the velocity in a vertical part (up/down) and a horizontal part
        Vector3 up = _kinematicMotor.CharacterUp;
        Vector3 vertical = Vector3.Project(currentVelocity, up);
        Vector3 horizontal = currentVelocity - vertical;

        // air control on the horizontal part only
        // (locked for a very short time right after a wall jump)
        if (_moveInput.sqrMagnitude > 0.01f && _wallJumpLockTimer <= 0f)
        {
            // (running keeps the run speed in the air too, but while gliding the speed limit is frozen)
            float airMaxSpeed = _glideLatched ? _glideSpeedCap : (_isRunning ? RunSpeed : MaxAirSpeed);

            // after a boost: the speed limit stays high for a moment
            if (_boostMomentumTimer > 0f)
                airMaxSpeed = Mathf.Max(airMaxSpeed, _boostCap);

            // after a gust: same idea
            if (_windKeepTimer > 0f)
                airMaxSpeed = Mathf.Max(airMaxSpeed, _windKeepSpeed);

            // after a conveyor
            if (_beltKeepTimer > 0f)
                airMaxSpeed = Mathf.Max(airMaxSpeed, _beltKeepSpeed);

            // under water everything is slower
            if (_water != null)
                airMaxSpeed *= _water.MoveSpeedScale;
            Vector3 targetVelocity = _moveInput * airMaxSpeed;
            horizontal = Vector3.MoveTowards(horizontal, targetVelocity, AirAcceleration * deltaTime);
        }

        // choose how strong the gravity is this frame
        bool falling = Vector3.Dot(vertical, up) < 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool jumpHeld = Elemento.TrailerTools.TrailerReplayManager.IsReplaying
            ? Elemento.TrailerTools.TrailerReplayManager.JumpHeld
            : JumpAction.action.IsPressed();
#else
        bool jumpHeld = JumpAction.action.IsPressed();
#endif

        float gravityMultiplier = 1f;
        if (falling)
        {
            gravityMultiplier = FallGravityMultiplier;   // heavier when falling
            _isBouncing = false;                         // the bounce is over
        }
        else if (!jumpHeld && !_isBouncing)
        {
            // jump released early = short hop (not during the bounce, it always has the same height)
            gravityMultiplier = JumpCutMultiplier;
        }

        // WIND: are we inside an updraft or a gust? (they only act while gliding)
        FindAirCurrents(out UpdraftFan updraft, out GustLane gust);

        // the speeds before gravity and air control changed them (the wind builds on these)
        float upSpeedBefore = Vector3.Dot(currentVelocity, up);
        Vector3 horizontalBefore = currentVelocity - Vector3.Project(currentVelocity, up);

        // gravity only applies in the air, not on the ground
        vertical += CurrentGravity * gravityMultiplier * deltaTime;

        // WATER: weaker gravity, no short hop, slow sinking
        if (_water != null)
        {
            float upSpeed = upSpeedBefore;

            // a fast entry from above or below is slowed down smoothly
            if (upSpeed > _water.MaxRiseSpeed)
                upSpeed = Mathf.MoveTowards(upSpeed, _water.MaxRiseSpeed, Gravity.magnitude * deltaTime);

            upSpeed -= Gravity.magnitude * _water.GravityScale * deltaTime;

            // Float pool: letting go of Jump cuts the rise, so holding longer = a bigger jump
            if (_water.Mode == WaterZone.PoolMode.Float && upSpeed > 0f && !jumpHeld && !_isBouncing)
                upSpeed -= Gravity.magnitude * _water.GravityScale * (JumpCutMultiplier - 1f) * deltaTime;

            if (upSpeed < -_water.MaxSinkSpeed)
                upSpeed = Mathf.MoveTowards(upSpeed, -_water.MaxSinkSpeed, GlideBrake * deltaTime);

            vertical = up * upSpeed;

            // the parachute stays closed under water
            _glideLatched = false;
            Vfx.SetLoop(VfxType.GlideStream, false);
        }

        // the parachute folded on a wall this frame (see GlideClosesOnWall)
        bool glideFoldedOnWall = false;

        // the jump button was released in the air: the next press may open the parachute.
        // Tracked even BEFORE we have the glide, so a jump that picks up Air mid-air (an Air gate)
        // can still glide on the next press.
        if (!jumpHeld)
            _glideReady = true;

        // GLIDE (parachute): hold the glide button while falling and the fall speed is capped
        if (hasGlide && _water == null)
        {
            // with a GlideAction button the glide works at any moment of the fall (even on the first jump);
            // without one it uses the jump button, which must be released once in the air first
            bool ownButton = GlideAction != null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            bool glideHeld = ownButton
                ? (Elemento.TrailerTools.TrailerReplayManager.IsReplaying ? Elemento.TrailerTools.TrailerReplayManager.GlideHeld : GlideAction.action.IsPressed())
                : jumpHeld;
#else
            bool glideHeld = ownButton ? GlideAction.action.IsPressed() : jumpHeld;
#endif


            float fallSpeed = -Vector3.Dot(vertical, up);

            // inside wind the parachute stays open even while we go up
            bool inWind = updraft != null || gust != null;

            // holding glide at a wall (touching it or within reach) folds the parachute, unless we push away from it
            // the button is allowed (with the jump button: released once in the air first)
            bool buttonReady = ownButton || _glideReady || !GlideNeedsNewPress;
            // the parachute may OPEN (once per trip in the air when GlideOncePerAir is on)
            bool canGlide = buttonReady && !(GlideOncePerAir && _glideSpent) && (!GlideNeedsDoubleJump || _glideUnlocked);

            // holding glide on a wall still grabs it after the parachute is used up (it only stops it opening again)
            //   2.5D: touching the wall or within Wall Jump Reach, as long as we don't push away from it
            //   3D (the Hub): only a REAL touch while pushing INTO the wall, so walls, railings and props
            //   we fly past or along don't fold the sail
            //   (Glide Fold Needs Push on = the 3D rule in 2.5D too)
            bool wallFold = (IsSideScroller && !GlideFoldNeedsPush)
                ? _wallContactTimer > 0f && Vector3.Dot(_moveInput, _wallNormal) <= 0.1f
                : _wallTouchTimer > 0f && Vector3.Dot(_moveInput, -_wallNormal) > 0.5f;

            glideFoldedOnWall = GlideClosesOnWall && hasWallJump && glideHeld && buttonReady && wallFold;

            if (glideHeld && !glideFoldedOnWall && (fallSpeed > 0f || inWind) && canGlide)
            {
                IsGliding = true;

                // the sail is open: count the glide time, and a close that was waiting is cancelled
                _glideOpenTime += deltaTime;
                _glideCloseTimer = 0f;

                // freeze the horizontal speed limit at the moment the parachute opens
                if (!_glideLatched)
                {
                    _glideLatched = true;
                    Sfx.Play(SfxType.GlideOpen);
                    Vfx.PlayTinted(VfxType.GlideOpen, BallCenter, Quaternion.identity, PowerUpType.Air);
                    Vfx.SetLoop(VfxType.GlideStream, true, PowerUpType.Air);
                    _glideSpeedCap = _isRunning ? RunSpeed : MaxAirSpeed;
                }

                // slow down smoothly towards the glide speed (not an instant stop)
                if (fallSpeed > GlideFallSpeed)
                    vertical = -up * Mathf.MoveTowards(fallSpeed, GlideFallSpeed, GlideBrake * deltaTime);
            }
            else
            {
                // the parachute was open and closes now: after GlideReopenGrace it is used up until we land
                // (only if it was open long enough to count, see GlideMinOpenTime)
                if (_glideLatched && _glideOpenTime >= GlideMinOpenTime)
                {
                    _glideCloseTimer = Mathf.Max(GlideReopenGrace, 0.0001f);
                }
                else if (_glideCloseTimer > 0f)
                {
                    _glideCloseTimer -= deltaTime;
                    if (_glideCloseTimer <= 0f)
                        _glideSpent = true;
                }

                _glideLatched = false;   // the parachute is closed
                Vfx.SetLoop(VfxType.GlideStream, false);
            }
        }

        if (IsGliding)
            ApplyAirCurrents(updraft, gust, upSpeedBefore, horizontalBefore, ref horizontal, ref vertical, up, deltaTime);

        PlayWindSounds(IsGliding ? updraft : null, IsGliding ? gust : null);

        // wall slide: we touch a wall AND push towards it AND we are falling
        // (-_wallNormal points INTO the wall)
        bool pushingIntoWall = Vector3.Dot(_moveInput, -_wallNormal) > 0.1f;
        // (a real touch + push, OR the parachute folded on the wall, which grabs it with no push needed)
        bool onWall = hasWallJump && ((_wallTouchTimer > 0f && pushingIntoWall) || glideFoldedOnWall);

        // folded parachute: a small push keeps us against the wall (replaces our speed toward or away from it)
        if (glideFoldedOnWall)
            horizontal += -_wallNormal * (GlideWallPress + Vector3.Dot(horizontal, _wallNormal));

        // sparks while we slide down the wall
        Vfx.SetLoop(VfxType.WallSlide, onWall && Vector3.Dot(vertical, up) < 0f, PowerUpType.None);

        if (onWall && Vector3.Dot(vertical, up) < 0f)
        {
            // first we stick (no falling at all), then we slide down slowly
            float maxWallFallSpeed = _wallStickTimer > 0f ? 0f : WallSlideSpeed;

            if (Vector3.Dot(vertical, up) < -maxWallFallSpeed)
                vertical = -up * maxWallFallSpeed;
        }

        // CONVEYOR WALL: we are stuck to it. The belt carries us up or down, a small push keeps us touching it.
        // (UpdateBeltCling decides when we let go; nothing has to be held)
        if (_beltClinging && _wallBelt != null)
        {
            // the belt speed is a WORLD direction (Up belt = up the screen), so we do not use CharacterUp for the sign
            Vector3 beltVertical = Vector3.Project(_wallBelt.Velocity, up);
            vertical = Vector3.MoveTowards(Vector3.Project(currentVelocity, up), beltVertical, _wallBelt.Grip * deltaTime);

            horizontal = -_wallBeltNormal * _wallBelt.WallPress;

            _isBouncing = false;
            Vfx.SetLoop(VfxType.WallSlide, true, PowerUpType.None);
        }

        // limit the falling speed
        if (Vector3.Dot(vertical, up) < -MaxFallSpeed)
            vertical = -up * MaxFallSpeed;

        currentVelocity = horizontal + vertical;
    }

    // ------------------------------------------------------------------
    // WIND (UpdraftFan and GustLane, only while gliding)
    // ------------------------------------------------------------------
    // The first blowing updraft and the first blowing gust that contain the ball
    private void FindAirCurrents(out UpdraftFan updraft, out GustLane gust)
    {
        updraft = null;
        gust = null;

        if (!hasGlide) return;

        Vector3 center = BallCenter;

        for (int i = 0; i < AirCurrent.All.Count; i++)
        {
            AirCurrent current = AirCurrent.All[i];

            if (!current.IsBlowing || !current.Contains(center)) continue;

            if (updraft == null && current is UpdraftFan fan)
                updraft = fan;
            else if (gust == null && current is GustLane lane)
                gust = lane;
        }
    }

    // One sound when the glide catches a wind (null = not in it any more)
    private void PlayWindSounds(UpdraftFan updraft, GustLane gust)
    {
        if (updraft != null && updraft != _heardUpdraft) Sfx.Play(SfxType.UpdraftLift);
        if (gust != null && gust != _heardGust) Sfx.Play(SfxType.GustEnter);

        _heardUpdraft = updraft;
        _heardGust = gust;
    }

    private void ApplyAirCurrents(UpdraftFan updraft, GustLane gust, float upSpeedBefore, Vector3 horizontalBefore,
                                  ref Vector3 horizontal, ref Vector3 vertical, Vector3 up, float deltaTime)
    {
        if (updraft != null)
        {
            // smooth climb towards the fan's speed, slowing down near the apex (replaces gravity)
            float target = updraft.TargetSpeed(BallCenter) * Mathf.Sign(Vector3.Dot(updraft.Direction, up));

            // faster than wanted (a jump inside the fan): brake like gravity, so we do not fly past the apex
            float rate = upSpeedBefore > target
                ? Mathf.Max(updraft.LiftAcceleration, Gravity.magnitude)
                : updraft.LiftAcceleration;

            vertical = up * Mathf.MoveTowards(upSpeedBefore, target, rate * deltaTime);
            _isBouncing = false;
        }

        if (gust == null) return;

        Vector3 direction = gust.Direction;

        // sideways part of the gust
        Vector3 flat = Vector3.ProjectOnPlane(direction, up);

        if (flat.sqrMagnitude > 0.01f)
        {
            Vector3 flatDirection = flat.normalized;
            float target = gust.PushSpeed * flat.magnitude;
            float before = Vector3.Dot(horizontalBefore, flatDirection);
            float speed = Mathf.MoveTowards(before, Mathf.Max(target, before), gust.PushAcceleration * deltaTime);

            horizontal += flatDirection * (speed - Vector3.Dot(horizontal, flatDirection));

            _windKeepSpeed = Mathf.Max(0f, speed);
            _windKeepTimer = gust.KeepTime;
        }

        // up or down part of the gust (a tilted lane)
        float lift = Vector3.Dot(direction, up);

        if (updraft == null && Mathf.Abs(lift) > 0.1f)
            vertical = up * Mathf.MoveTowards(upSpeedBefore, gust.PushSpeed * lift, gust.PushAcceleration * deltaTime);
    }

    // ------------------------------------------------------------------
    // WATER
    // ------------------------------------------------------------------
    private void UpdateWater()
    {
        WaterZone found = null;
        Vector3 center = BallCenter;

        for (int i = 0; i < WaterZone.All.Count; i++)
        {
            if (WaterZone.All[i].Contains(center))
            {
                found = WaterZone.All[i];
                break;
            }
        }

        // the splashes (going straight from one pool into another is silent)
        if (CurrentState != CharacterState.Dead)
        {
            if (found != null && _water == null) Sfx.Play(SfxType.WaterSplashIn);
            else if (found == null && _water != null) Sfx.Play(SfxType.WaterSplashOut);
        }

        _leftWater = found == null ? _water : null;
        _water = found;

        if (_water != null && _water.Mode == WaterZone.PoolMode.Swim)
        {
            // the air jump is fresh again when we get out
            _jumpConsumed = true;
            _coyoteTimer = 0f;
            _doubleJumpConsumed = false;
        }
    }

    private void ApplySwimStroke(ref Vector3 currentVelocity)
    {
        float strength = _water.StrokeStrength;
        ApplyJump(ref currentVelocity);   // leaves the ground and uses up the press
        currentVelocity += _kinematicMotor.CharacterUp * (strength - JumpStrength);
        _isBouncing = true;
        Sfx.Play(SfxType.SwimStroke);
    }

    // leaving the surface upwards while holding Jump = a hop out of the pool
    private void HandleWaterExit(ref Vector3 currentVelocity)
    {
        if (_leftWater == null) return;

        // only the Swim pool gives a hop out
        if (_leftWater.Mode != WaterZone.PoolMode.Swim)
        {
            _leftWater = null;
            return;
        }

        Vector3 up = _kinematicMotor.CharacterUp;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool waterExitJump = Elemento.TrailerTools.TrailerReplayManager.IsReplaying
            ? Elemento.TrailerTools.TrailerReplayManager.JumpHeld
            : JumpAction.action.IsPressed();
        if (waterExitJump && Vector3.Dot(currentVelocity, up) > 0f)
#else
        if (JumpAction.action.IsPressed() && Vector3.Dot(currentVelocity, up) > 0f)
#endif
        {
            currentVelocity += up * _leftWater.ExitJumpStrength - Vector3.Project(currentVelocity, up);
            _isBouncing = true;
        }

        _leftWater = null;
    }

    // ------------------------------------------------------------------
    // FLIP PADS (called by GravityPad)
    // ------------------------------------------------------------------
    // flipped = true: go to the ceiling. false: come back to the ground.
    // Returns true if this changes something.
    public bool RequestGravity(bool flipped)
    {
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished) return false;
        if (CurrentState == CharacterState.Cable) return false;   // a pad crossed by a cable does nothing

        // the last pad touched wins
        _padGravityRequested = flipped != _gravityFlipped;
        _padGravityFlipped = flipped;
        return _padGravityRequested;
    }

    private void HandlePadGravity()
    {
        if (!_padGravityRequested) return;

        // a ground pound is cancelled, a dash is finished first
        if (CurrentState == CharacterState.GroundPound)
            TransitionToState(CharacterState.Default);

        if (CurrentState != CharacterState.Default) return;

        _padGravityRequested = false;

        if (_gravityFlipped == _padGravityFlipped) return;

        // a pad flip is free: it does not use up our own flip
        bool flipUsed = _flipUsed;
        int extraFlips = _extraFlips;

        FlipGravity(false);

        _flipUsed = flipUsed;
        _extraFlips = extraFlips;
        _flippedByPad = _gravityFlipped;
    }

    // ------------------------------------------------------------------
    // JUMPING
    // ------------------------------------------------------------------
    private void HandleJumping(ref Vector3 currentVelocity)
    {
        _jumpedThisFrame = false;

        // no jump was pressed (or the buffer ran out)
        if (_jumpBufferTimer <= 0f)
            return;

        bool isGrounded = _kinematicMotor.GroundingStatus.IsStableOnGround;

        // 0) DOWN + JUMP on a one-way platform = drop through it (no jump)
        if (isGrounded && IsHoldingDown && TryStartDropThrough())
            return;

        // SWIMMING: every press is a stroke (a wall jump still wins on a wall)
        if (_water != null && _water.Mode == WaterZone.PoolMode.Swim && !(hasWallJump && !isGrounded && _wallContactTimer > 0f))
        {
            ApplySwimStroke(ref currentVelocity);
        }
        // 0b) stuck to a conveyor wall: jump off it (needs no power)
        else if (_beltClinging && !isGrounded)
        {
            ApplyWallJump(ref currentVelocity, _wallBeltNormal);
            EndBeltCling();
        }
        // 1) normal jump: on the ground, or just left it (coyote time)
        else if (!_jumpConsumed && _coyoteTimer > 0f)
        {
            ApplyJump(ref currentVelocity);
            Sfx.Play(SfxType.Jump);
            Vfx.Play(VfxType.Jump, FeetPosition, _kinematicMotor.TransientRotation);

            _jumpConsumed = true;
            _coyoteTimer = 0f;
        }
        // 2) wall jump: in the air, touching a wall
        else if (hasWallJump && !isGrounded && _wallContactTimer > 0f)
        {
            ApplyWallJump(ref currentVelocity, _wallNormal);
            _glideReady = true;   // a press in the air is a new press: holding it can glide
        }
        // 2b) a wall is just ahead and we will reach it before the press runs out: keep the press, it will be a
        //     WALL jump on arrival (the double jump is not wasted). See WallJumpLookAhead.
        else if (!isGrounded && WallJumpComing(currentVelocity))
        {
            return;
        }
        // 3) double jump: in the air, and the double jump is not used yet
        //    (an Air recharge orb adds extra jumps on top: double jump -> triple jump)
        else if (hasDoubleJump && (!_doubleJumpConsumed || _extraAirJumps > 0) && _coyoteTimer <= 0f)
        {
            ApplyJump(ref currentVelocity);
            _glideReady = true;   // a press in the air is a new press: holding it can glide
            Sfx.Play(SfxType.DoubleJump);
            Vfx.PlayTinted(VfxType.DoubleJump, FeetPosition, _kinematicMotor.TransientRotation, PowerUpType.Air);
            RaiseMove(PowerUpType.Air, MorphDoubleJumpTime);

            // the normal double jump is spent first, then the extra ones from the orb
            if (!_doubleJumpConsumed)
            {
                _doubleJumpConsumed = true;
            }
            else
            {
                _extraAirJumps--;
                RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Used);
            }

            // the double jump unlocks a fresh glide: keep holding and the sail opens once we fall (see GlideNeedsDoubleJump)
            _glideUnlocked = true;
            _glideSpent = false;
            _glideOpenTime = 0f;
            _glideCloseTimer = 0f;
        }
    }

    // ------------------------------------------------------------------
    // DASH HOLD ZONE (the barrel): the ball hovers in the zone, Jump throws it along the arrows
    // ------------------------------------------------------------------
    // Called by the zone when the ball enters it
    public void EnterHold(DashZone zone)
    {
        if (zone == null || zone == _holdLastZone) return;
        if (CurrentState != CharacterState.Default && CurrentState != CharacterState.Dashing) return;

        _holdZone = zone;
        _holdRequested = true;
    }

    // Called by the zone when the ball leaves it: it can catch us again after that
    public void ExitHoldZone(DashZone zone)
    {
        if (_holdLastZone == zone)
            _holdLastZone = null;
    }

    private void HandleHoldRequest()
    {
        if (!_holdRequested) return;
        _holdRequested = false;

        if (_holdZone == null) return;
        if (CurrentState != CharacterState.Default && CurrentState != CharacterState.Dashing) return;

        // caught in the middle of a dash or a boost: finish it cleanly first
        if (CurrentState == CharacterState.Dashing)
            TransitionToState(CharacterState.Default);

        TransitionToState(CharacterState.Held);
        Sfx.Play(SfxType.DashHoldCatch);
    }

    private void HandleHold(float deltaTime)
    {
        if (CurrentState != CharacterState.Held) return;

        // the zone is gone (switched off): just let go
        if (_holdZone == null || !_holdZone.isActiveAndEnabled)
        {
            _holdZone = null;
            TransitionToState(CharacterState.Default);
            return;
        }

        _holdTimer += deltaTime;

        // hover in the middle of the zone (it follows the zone when the zone moves)
        Vector3 bob = _kinematicMotor.CharacterUp * (Mathf.Sin(_holdTimer * 6f) * 0.08f);
        Vector3 pivotToCenter = BallCenter - _kinematicMotor.TransientPosition;
        _kinematicMotor.SetPosition(_holdZone.transform.position + bob - pivotToCenter);
        _kinematicMotor.BaseVelocity = Vector3.zero;

        bool timeUp = _holdZone.HoldMaxTime > 0f && _holdTimer >= _holdZone.HoldMaxTime;

        if (_jumpBufferTimer > 0f || timeUp)
            ReleaseHold();
    }

    // Throws the ball along the zone's arrows (same as a boost, so the dash is given back and the speed carries on)
    private void ReleaseHold()
    {
        DashZone zone = _holdZone;

        _holdZone = null;
        _holdLastZone = zone;
        _jumpBufferTimer = 0f;

        TransitionToState(CharacterState.Default);
        BoostLaunch(zone.Direction, zone.HoldLaunchSpeed, zone.HoldLaunchTime, zone.HoldExitSpeed);
        HandleBoostRequest();
        Sfx.Play(SfxType.DashBoost);
    }

    // ------------------------------------------------------------------
    // ELECTRIC CABLE: the ball zips through a cable. Left / right turns it around, Jump leaves it.
    // ------------------------------------------------------------------
    // The path and all the numbers are on the ElectricCable. The motor's collisions are off during the ride,
    // so the cable can pass through walls. Triggers (hazards, collectibles, checkpoints) still work.

    // how far from the start node the ball is (read by ElectricCable for the light)
    public float CableDistance => _cableDistance;

    // Called by a node when the ball touches it
    public void EnterCable(ElectricCable cable, bool fromStart)
    {
        if (cable == null || _cableRequested || !CanEnterCable) return;

        _cable = cable;
        _cableDirection = fromStart ? 1f : -1f;
        _cableDistance = fromStart ? 0f : cable.Length;
        _cableRequested = true;
    }

    private bool CanEnterCable => CurrentState == CharacterState.Default
                                  || CurrentState == CharacterState.Dashing
                                  || CurrentState == CharacterState.GroundPound;

    private void HandleCableRequest()
    {
        if (!_cableRequested) return;
        _cableRequested = false;

        if (_cable != null && CanEnterCable)
            TransitionToState(CharacterState.Cable);
    }

    private void CableMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        // the cable was switched off or destroyed: just let go
        if (_cable == null || !_cable.isActiveAndEnabled)
        {
            TransitionToState(CharacterState.Default);
            currentVelocity = Vector3.zero;
            return;
        }

        // JUMP: leaves the cable, except inside a wall (the press waits as long as a normal buffered jump)
        if (_jumpBufferTimer > 0f && !IsInsideSolid())
        {
            LeaveCable(true, ref currentVelocity);
            return;
        }

        // the ball reached the end in the last step: it pops out
        if (_cableAtEnd)
        {
            LeaveCable(false, ref currentVelocity);
            return;
        }

        _cable.Sample(_cableDistance, out _, out Vector3 tangent);

        // TURN AROUND: only a NEW push against the travel counts. Holding a direction never turns the ball around,
        // or a U-turn in the cable would trap it.
        Vector3 push = ReadCablePush(out bool isNew);

        if (isNew && Vector3.Dot(push, tangent * _cableDirection) < -0.5f)
        {
            _cableDirection = -_cableDirection;
            Vfx.PlayTinted(VfxType.DashStart, BallCenter, Quaternion.identity, PowerUpType.None);
        }

        _cableDistance += _cableDirection * _cable.Speed * deltaTime;

        if (_cableDistance <= 0f || _cableDistance >= _cable.Length)
        {
            _cableDistance = Mathf.Clamp(_cableDistance, 0f, _cable.Length);
            _cableAtEnd = true;
        }

        _cable.Sample(_cableDistance, out Vector3 target, out _);

        // the velocity that puts the middle of the ball exactly there at the end of this step
        // (a velocity, not a teleport, so the motor keeps the movement smooth between two steps)
        Vector3 move = target - BallCenter;
        if (IsSideScroller) move.z = 0f;
        currentVelocity = move / deltaTime;
    }

    private void LeaveCable(bool jumped, ref Vector3 currentVelocity)
    {
        ElectricCable cable = _cable;
        Vector3 up = _kinematicMotor.CharacterUp;

        cable.Sample(_cableDistance, out _, out Vector3 tangent);
        Vector3 travel = tangent * _cableDirection;

        TransitionToState(CharacterState.Default);
        _kinematicMotor.ForceUnground();

        if (jumped)
        {
            // a full jump + part of the cable's speed
            Vector3 side = Vector3.ProjectOnPlane(travel, up) * Mathf.Min(cable.Speed, cable.JumpKeepSpeed);
            currentVelocity = side + up * (JumpStrength * cable.JumpScale);

            // that speed is allowed for a moment (same system as a gust lane or a tilted pad; landing ends it)
            _windKeepSpeed = side.magnitude;
            _windKeepTimer = cable.JumpKeepTime;

            _jumpBufferTimer = 0f;
            _jumpConsumed = true;
            _coyoteTimer = 0f;
            Sfx.Play(SfxType.Jump);
        }
        else
        {
            // a soft pop: slow, with a small hop if the cable ends flat
            float flat = 1f - Mathf.Abs(Vector3.Dot(travel, up));
            currentVelocity = travel * cable.EndSpeed + up * (cable.EndHop * flat);

            // a jump pressed a hair too late still works (coyote time)
            _jumpConsumed = false;
            _coyoteTimer = CoyoteTime;
        }

        _jumpedThisFrame = true;
        Sfx.Play(SfxType.CableExit);
        Vfx.PlayTinted(VfxType.DashStart, BallCenter, Quaternion.identity, PowerUpType.None);
    }

    // Which way does the player push (left, right, up, down)? isNew = it was not pushed that way a moment ago
    private Vector3 ReadCablePush(out bool isNew)
    {
        Vector2 stick = MoveAction.action.ReadValue<Vector2>();
        Vector2 push = Vector2.zero;

        if (Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y)) > 0.5f)
        {
            push = Mathf.Abs(stick.x) >= Mathf.Abs(stick.y)
                ? new Vector2(Mathf.Sign(stick.x), 0f)
                : new Vector2(0f, Mathf.Sign(stick.y));
        }

        isNew = push != Vector2.zero && push != _cablePush;
        _cablePush = push;

        // 3D (the Hub): the direction follows the camera, like the normal movement
        return IsSideScroller ? (Vector3)push : _moveInput.normalized;
    }

    // Is the ball inside a wall? (a bit smaller than the ball, so touching a floor or a wall doesn't count)
    private bool IsInsideSolid()
    {
        return _kinematicMotor.CharacterCollisionsOverlap(
            _kinematicMotor.TransientPosition, _kinematicMotor.TransientRotation, _cableOverlaps, -0.15f) > 0;
    }

    // ------------------------------------------------------------------
    // TELEPORT PORTAL: the ball goes into a TeleportPortal and comes out of its Exit
    // ------------------------------------------------------------------
    // All the settings are on the TeleportPortal. A teleport is not a landing: no power is given back.

    // Called by the portal when the ball touches it
    public void EnterTeleport(TeleportPortal portal)
    {
        if (portal == null || _teleportEntry != null || !CanTeleport) return;
        _teleportEntry = portal;
    }

    // (not in a barrel, not in a cable, not dead or finished)
    private bool CanTeleport => CurrentState == CharacterState.Default
                                || CurrentState == CharacterState.Dashing
                                || CurrentState == CharacterState.GroundPound;

    private void HandleTeleportRequest()
    {
        if (_teleportEntry == null) return;

        TeleportPortal entry = _teleportEntry;
        _teleportEntry = null;

        TeleportPortal exit = entry.Exit;
        if (!CanTeleport || exit == null || !exit.isActiveAndEnabled) return;

        // 1) move the MIDDLE of the ball to the exit
        Vector3 from = BallCenter;
        Vector3 to = exit.ArrivalPoint(entry, from);
        if (IsSideScroller) to.z = from.z;   // 2.5D: always stay on the play plane

        _kinematicMotor.SetPosition(_kinematicMotor.TransientPosition + (to - from));

        // 2) the walls and slopes of the old place are gone (no wall jump in the empty air)
        if (_climbing) EndClimb();
        EndBeltCling();
        _wallContactTimer = 0f;
        _wallTouchTimer = 0f;
        _wallStickTimer = 0f;
        _slopeContactTimer = 0f;
        _lastSlamGround = null;

        // 3) the speed: kept as it is, or turned along the arrow of the exit
        if (exit.ComesOut == TeleportPortal.ExitMotion.AlongArrow)
            RedirectOutOfPortal(exit);

        // 4) camera, effects, sound
        entry.OnTeleported(this, from, to);
    }

    private void RedirectOutOfPortal(TeleportPortal exit)
    {
        Vector3 direction = exit.Direction;
        if (IsSideScroller) direction.z = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

        Vector3 up = _kinematicMotor.CharacterUp;
        bool goesUp = Vector3.Dot(direction, up) > 0.1f;

        // a dash (or a boost) just turns: same speed, same time left
        if (CurrentState == CharacterState.Dashing)
        {
            _dashDirection = direction;
            _dashVelocity = direction * _dashVelocity.magnitude;
            if (_boostActive) _boostDirection = direction;
            if (goesUp) _kinematicMotor.ForceUnground();
            return;
        }

        float speed = Mathf.Clamp(_kinematicMotor.BaseVelocity.magnitude, exit.MinExitSpeed, Mathf.Max(exit.MinExitSpeed, exit.MaxExitSpeed));

        // a ground pound ends here (its speed was read just above)
        if (CurrentState == CharacterState.GroundPound)
            TransitionToState(CharacterState.Default);

        Vector3 velocity = direction * speed;
        _kinematicMotor.BaseVelocity = velocity;
        _boostMomentumTimer = 0f;

        // a sideways speed above the air limit is kept for a moment (same system as a tilted bounce pad)
        _windKeepSpeed = Vector3.ProjectOnPlane(velocity, up).magnitude;
        _windKeepTimer = exit.KeepSpeedTime;

        if (goesUp)
        {
            // like a bounce pad: always the same height, and no free ground jump in the air
            _kinematicMotor.ForceUnground();
            _isBouncing = true;
            _jumpConsumed = true;
            _coyoteTimer = 0f;
        }
    }

    // ------------------------------------------------------------------
    // CONVEYOR WALL CLING
    // ------------------------------------------------------------------
    // Push into an Up / Down conveyor panel while in the air and the ball sticks to it and is carried.
    // It lasts until you JUMP (wall jump push, no power needed), push AWAY from the wall (if the belt allows it),
    // land, or the wall ends (an Up belt then hops you over the top edge, see ConveyorPanel.LedgeHop).
    private void StartBeltCling()
    {
        if (_beltClinging) return;

        _beltClinging = true;
        _coyoteTimer = 0f;
        _glideLatched = false;
        Vfx.SetLoop(VfxType.GlideStream, false);
    }

    private void EndBeltCling()
    {
        if (!_beltClinging) return;

        _beltClinging = false;
        _wallBeltTimer = 0f;
        Vfx.SetLoop(VfxType.WallSlide, false);
    }

    private void UpdateBeltCling(ref Vector3 currentVelocity)
    {
        if (!_beltClinging) return;

        // the panel is gone (switched off, destroyed)
        if (_wallBelt == null || !_wallBelt.isActiveAndEnabled)
        {
            EndBeltCling();
            return;
        }

        Vector3 up = _kinematicMotor.CharacterUp;

        // landing ends it
        if (_kinematicMotor.GroundingStatus.IsStableOnGround)
        {
            EndBeltCling();
            return;
        }

        // pushing AWAY from the wall lets go (can be turned off on the panel)
        if (_wallBelt.PushAwayLetsGo && Vector3.Dot(_moveInput, _wallBeltNormal) > 0.1f)
        {
            EndBeltCling();
            return;
        }

        // the wall stopped touching us = we reached its end
        if (_wallBeltTimer <= 0f)
        {
            // going up and out of wall: hop over the edge, like the slope climb does
            if (_wallBelt.LedgeHop > 0f && Vector3.Dot(_wallBelt.Velocity, up) > 0.01f)
            {
                float upSpeed = Mathf.Max(Vector3.Dot(currentVelocity, up), _wallBelt.LedgeHop);
                currentVelocity = (up * upSpeed) + (-_wallBeltNormal * _wallBelt.LedgeHop);
            }

            EndBeltCling();
        }
    }

    // ------------------------------------------------------------------
    // SLOPE CLIMB
    // ------------------------------------------------------------------
    // Called for every wall hit. Starts the climb, or keeps it alive while we touch the wall.
    private void HandleClimbHit(Vector3 hitNormal)
    {
        if (!SlopeClimb) return;

        Vector3 up = _kinematicMotor.CharacterUp;

        // only a vertical wall counts (the 45 degree slope itself is stable ground, so it is not a wall)
        if (Mathf.Abs(Vector3.Dot(hitNormal, up)) >= 0.1f) return;

        if (_climbing)
        {
            _climbContactTimer = ClimbContactGrace;
            return;
        }

        if (_climbCooldownTimer > 0f) return;
        if (ClimbNeedsBoost && _boostMomentumTimer <= 0f) return;
        if (ClimbNeedsSlope && _slopeContactTimer <= 0f) return;

        Vector3 wallNormal = Vector3.ProjectOnPlane(hitNormal, up).normalized;
        float speed = _preMoveVelocity.magnitude;

        if (speed < ClimbMinSpeed) return;

        // we must run INTO the wall (not along it), and the player must still push towards it
        if (Vector3.Dot(_preMoveVelocity.normalized, -wallNormal) < 0.5f) return;
        if (Vector3.Dot(_moveInput, -wallNormal) <= 0.1f) return;

        _climbing = true;
        _climbWallNormal = wallNormal;
        _climbSpeed = Mathf.Min(speed * ClimbSpeedConversion, ClimbMaxSpeed);
        _climbTimeLeft = ClimbMaxTime;
        _climbContactTimer = ClimbContactGrace;

        // the boost is used up by the climb, and no free ground jump in the air afterwards
        _boostMomentumTimer = 0f;
        _coyoteTimer = 0f;
    }

    // Is this slope allowed to start a climb? (ClimbSlope component, see ClimbOnlyFromClimbSlopes)
    private bool SlopeAllowsClimb(Collider slope)
    {
        if (!ClimbOnlyFromClimbSlopes) return true;
        if (slope == null) return false;

        // only look for the component again when we stand on a different slope
        if (slope != _lastSlopeCollider)
        {
            _lastSlopeCollider = slope;
            _lastClimbSlope = slope.GetComponentInParent<ClimbSlope>();
        }

        return _lastClimbSlope != null && _lastClimbSlope.isActiveAndEnabled && _lastClimbSlope.AllowClimb;
    }

    // Velocity while climbing: straight up the wall, fading out.
    private void ClimbMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        Vector3 up = _kinematicMotor.CharacterUp;

        _climbTimeLeft -= deltaTime;
        _climbContactTimer -= deltaTime;
        _climbSpeed = Mathf.MoveTowards(_climbSpeed, 0f, ClimbDeceleration * deltaTime);

        // JUMP: kick off the wall (needs no power, same push as the wall jump)
        if (_jumpBufferTimer > 0f)
        {
            Sfx.Play(SfxType.WallJump);
            Vfx.PlayTinted(VfxType.WallJump, BallCenter - _climbWallNormal * 0.5f, Quaternion.identity, PowerUpType.None);

            _kinematicMotor.ForceUnground();
            currentVelocity = (_climbWallNormal * WallJumpHorizontalSpeed) + (up * WallJumpVerticalSpeed);
            _wallJumpLockTimer = WallJumpControlLockTime;
            _lastWallJumpNormal = _climbWallNormal;
            _jumpedThisFrame = true;
            _jumpBufferTimer = 0f;
            EndClimb();
            return;
        }

        // the wall is gone = we reached the top: hop over the edge
        if (_climbContactTimer <= 0f)
        {
            currentVelocity = (up * Mathf.Max(_climbSpeed, ClimbLedgeHop)) + (-_climbWallNormal * ClimbLedgeHop);
            EndClimb();
            return;
        }

        // out of time, out of speed, or the player stopped pushing: let go (gravity takes over)
        bool pushing = Vector3.Dot(_moveInput, -_climbWallNormal) > 0.1f;

        if (_climbTimeLeft <= 0f || _climbSpeed < 0.5f || !pushing)
        {
            currentVelocity = up * _climbSpeed;
            EndClimb();
            return;
        }

        _kinematicMotor.ForceUnground();
        currentVelocity = (up * _climbSpeed) + (-_climbWallNormal * ClimbWallPress);
        Vfx.SetLoop(VfxType.WallSlide, true, PowerUpType.Water);
    }

    private void EndClimb()
    {
        _climbing = false;
        _climbCooldownTimer = ClimbCooldown;
        Vfx.SetLoop(VfxType.WallSlide, false);
    }

    // the actual jump push, used by both jumps
    private void ApplyJump(ref Vector3 currentVelocity)
    {
        // tell the motor not to snap back to the ground (required to leave the ground)
        _kinematicMotor.ForceUnground();

        // remove the old vertical velocity and add a fresh jump, so the jump always has the same height
        currentVelocity += (_kinematicMotor.CharacterUp * JumpStrength)
- Vector3.Project(currentVelocity, _kinematicMotor.CharacterUp);

        // Float pool: a smaller jump speed (the weak gravity still makes it float up higher than outside)
        if (_water != null && _water.Mode == WaterZone.PoolMode.Float)
            currentVelocity += _kinematicMotor.CharacterUp * (JumpStrength * (_water.JumpScale - 1f));

        _jumpedThisFrame = true;

        // the buffered press is used up
        _jumpBufferTimer = 0f;
    }

    // WALL REACH: in the air, look a little to the left and right for a wall.
    // OnMovementHit only fires while we push INTO a wall, so without this a jump pressed while gliding
    // next to a wall (or with the stick released) missed the wall and became a double jump.
    private void ProbeWallReach()
    {
        if (!hasWallJump || WallJumpReach <= 0f) return;
        if (CurrentState != CharacterState.Default || _climbing || _beltClinging) return;
        if (_kinematicMotor.GroundingStatus.IsStableOnGround) return;

        Vector3 up = _kinematicMotor.CharacterUp;

        if (IsSideScroller)
        {
            Vector3 right = Vector3.ProjectOnPlane(Vector3.right, up).normalized;
            if (right.sqrMagnitude < 0.01f) return;

            // the side the player pushes toward is checked first
            Vector3 first = Vector3.Dot(_moveInput, right) < 0f ? -right : right;
            if (!ProbeWallDirection(first, up))
                ProbeWallDirection(-first, up);
        }
        else if (_moveInput.sqrMagnitude > 0.01f)
        {
            // 3D mode: only the direction the stick points to
            ProbeWallDirection(_moveInput.normalized, up);
        }
    }

    private bool ProbeWallDirection(Vector3 direction, Vector3 up)
    {
        int hitCount = _kinematicMotor.CharacterCollisionsSweep(
            _kinematicMotor.TransientPosition, _kinematicMotor.TransientRotation,
            direction, WallJumpReach, out RaycastHit hit, _wallProbeHits);

        if (hitCount <= 0) return false;

        // same wall test as OnMovementHit: the surface must be vertical
        if (Mathf.Abs(Vector3.Dot(hit.normal, up)) >= 0.1f) return false;

        Vector3 normal = Vector3.ProjectOnPlane(hit.normal, up).normalized;

        // right after a wall jump, the wall we kicked off does not count (no double kick off the same wall)
        if (_wallJumpLockTimer > 0f && Vector3.Dot(normal, _lastWallJumpNormal) > 0.5f) return false;

        _wallNormal = normal;
        _wallContactTimer = Mathf.Max(_wallContactTimer, WallContactGraceTime);
        return true;
    }

    // True if we fly toward a wall and will touch it (within Wall Jump Reach) before the buffered press runs out.
    private bool WallJumpComing(Vector3 velocity)
    {
        if (!hasWallJump || WallJumpLookAhead <= 0f) return false;

        Vector3 up = _kinematicMotor.CharacterUp;
        Vector3 flat = Vector3.ProjectOnPlane(velocity, up);
        float speed = flat.magnitude;
        if (speed < 1f) return false;

        // how far we travel before the press expires (never more than the look-ahead time)
        float time = Mathf.Min(_jumpBufferTimer, WallJumpLookAhead);
        float distance = speed * time + WallJumpReach;
        if (time <= 0f) return false;

        Vector3 direction = flat / speed;

        int hitCount = _kinematicMotor.CharacterCollisionsSweep(
            _kinematicMotor.TransientPosition, _kinematicMotor.TransientRotation,
            direction, distance, out RaycastHit hit, _wallProbeHits);

        if (hitCount <= 0) return false;
        if (Mathf.Abs(Vector3.Dot(hit.normal, up)) >= 0.1f) return false;   // not a vertical wall

        // the wall we just kicked off does not count
        Vector3 normal = Vector3.ProjectOnPlane(hit.normal, up).normalized;
        if (_wallJumpLockTimer > 0f && Vector3.Dot(normal, _lastWallJumpNormal) > 0.5f) return false;

        return true;
    }

    // the wall jump: we REPLACE the velocity (away from the wall + up)
    // (wallNormal points away from the wall, towards the player)
    private void ApplyWallJump(ref Vector3 currentVelocity, Vector3 wallNormal)
    {
        Sfx.Play(SfxType.WallJump);
        // a base skill: gold spark, and the ball keeps its base skin (no element morph)
        Vfx.PlayTinted(VfxType.WallJump, BallCenter - wallNormal * 0.5f, Quaternion.identity, PowerUpType.None);

        _kinematicMotor.ForceUnground();

        currentVelocity = (wallNormal * WallJumpHorizontalSpeed)
            + (_kinematicMotor.CharacterUp * WallJumpVerticalSpeed);

        // lock the air control for a very short time
        _wallJumpLockTimer = WallJumpControlLockTime;

        // we left the wall
        _wallContactTimer = 0f;
        _wallTouchTimer = 0f;
        _wallStickTimer = 0f;
        _lastWallJumpNormal = wallNormal;

        _jumpedThisFrame = true;
        _jumpBufferTimer = 0f;
    }

    // ------------------------------------------------------------------
    // DASH (same pattern as the Charging state in the walkthrough)
    // ------------------------------------------------------------------
    private void HandleDashInput()
    {
        if (_dashRequested && hasDash && (!_dashUsed || _dashCharges > 0)
            && _dashCooldownTimer <= 0f
            && CurrentState == CharacterState.Default)
        {
            TransitionToState(CharacterState.Dashing);
        }

        // the request is used (or ignored), reset it
        _dashRequested = false;
    }

    // ------------------------------------------------------------------
    // BOOST (the dash ring)
    // ------------------------------------------------------------------
    // Called by DashZone (Boost mode) when the ball enters it.
    //   direction = where to go (world space), speed = units per second during the boost,
    //   time = seconds of the boost, exitSpeed = the speed you keep when it ends.
    // It works like a dash (no gravity, constant speed), needs no power, and gives the dash back.
    public void BoostLaunch(Vector3 direction, float speed, float time, float exitSpeed)
    {
        if (direction.sqrMagnitude < 0.0001f) return;

        _boostDirection = direction.normalized;
        _boostSpeed = speed;
        _boostTime = Mathf.Max(time, 0.05f);
        _boostExitSpeed = exitSpeed;
        _boostRequested = true;
    }

    // ------------------------------------------------------------------
    // DASH ZONE: LANE and CHARGE
    // ------------------------------------------------------------------
    // Lane: while the ball is inside the zone, every dash goes along the zone's direction (the dash still needs the Fire power).
    public void EnterLane(DashZone zone, Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        _laneZone = zone;
        _laneDirection = direction.normalized;
    }

    // Only the zone that set the lane can end it (two touching zones do not cancel each other)
    public void ExitLane(DashZone zone)
    {
        if (_laneZone == zone)
            _laneZone = null;
    }

    // Charge: gives extra dashes (on top of the normal one) until the ball lands or dies. Needs the Fire power to be used.
    // (The Charge zone mode was removed; kept for old calls. The Fire recharge orb no longer uses it.)
    public void AddDashCharge(int count)
    {
        if (!hasDash) return;   // only the Fire power can use extra dashes
        bool had = _dashCharges > 0;
        _dashCharges = Mathf.Max(_dashCharges, Mathf.Max(count, 0));
        if (!had && _dashCharges > 0)
            RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Gained);
    }

    // Super Dash: the NEXT dash goes "multiplier" times further (2 = double). Needs the Fire power.
    public void AddSuperDash(float multiplier)
    {
        if (!hasDash) return;
        _superDashMultiplier = Mathf.Max(_superDashMultiplier, multiplier);
    }

    // How many "loaded" dashes the ball holds (extra dashes + a super dash). Read by the HUD corner dot.
    public int DashCharges
    {
        get { return _dashCharges + (_superDashMultiplier > 1f ? 1 : 0); }
    }

    // ------------------------------------------------------------------
    // RECHARGE ORB (called by RechargeOrb)
    // ------------------------------------------------------------------
    // Two cases:
    //   - the power is USED UP (greyed in the HUD): the orb only REFILLS it (the HUD lights again, the dot goes
    //     straight into the ball, nothing is held)
    //   - the power is still READY: the orb gives ONE EXTRA use on top, held until it is spent or the ball lands
    //     (the HUD shows its corner dot, a small dot circles the ball):
    //       Fire  = one extra dash
    //       Air   = one extra jump in the air (double jump becomes a triple jump)
    //       Water = one extra gravity flip (flip, then flip back in mid air)
    // Returns true if the orb was used. False = the ball doesn't have that power, can't use it (dead, finished),
    // already holds that extra, or stands on the ground with the power ready (the extra would be lost at once).
    // The orb then stays where it is, so it is never wasted.
    public bool GiveRecharge(PowerUpType power)
    {
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished) return false;
        if (!HasAbilityOf(power)) return false;

        bool grounded = _kinematicMotor.GroundingStatus.IsStableOnGround;

        switch (power)
        {
            case PowerUpType.Fire:
                if (!hasDash) return false;

                if (_dashUsed)
                {
                    // REFILL: the dash is back right away
                    _dashUsed = false;
                    _dashRefillPending = false;
                    _dashLeftGround = false;
                    _dashCooldownTimer = 0f;
                    RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Refilled);
                    return true;
                }

                if (_dashCharges > 0 || grounded) return false;

                // EXTRA
                _dashCharges = 1;
                _dashCooldownTimer = 0f;
                RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Gained);
                return true;

            case PowerUpType.Air:
                if (!hasDoubleJump) return false;

                if (_doubleJumpConsumed)
                {
                    // REFILL: the double jump (and the glide) are back
                    _doubleJumpConsumed = false;
                    GiveGlideBack();
                    RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Refilled);
                    return true;
                }

                if (_extraAirJumps > 0 || grounded) return false;

                // EXTRA (the glide comes back too)
                _extraAirJumps = 1;
                GiveGlideBack();
                RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Gained);
                return true;

            case PowerUpType.Water:
                if (!hasGravityFlip) return false;

                if (_flipUsed)
                {
                    // REFILL: the flip is back right away
                    _flipUsed = false;
                    _flipCooldownTimer = 0f;
                    RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Refilled);
                    return true;
                }

                if (_extraFlips > 0 || grounded) return false;

                // EXTRA
                _extraFlips = 1;
                _flipCooldownTimer = 0f;
                RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Gained);
                return true;
        }

        return false;
    }

    private void GiveGlideBack()
    {
        // (the unlock is kept: taking an orb mid-glide must not close the sail. The next double jump unlocks anyway.)
        _glideSpent = false;
        _glideOpenTime = 0f;
        _glideCloseTimer = 0f;
    }

    // ------------------------------------------------------------------
    // AFTERSHOCK (called by BouncePad when you slam an Orb_Earth with "Gives Aftershock" ticked)
    // ------------------------------------------------------------------
    // For "seconds", the NEXT ground pound that lands on normal stable ground launches the ball like the pad did
    // ("strength"). Landing does not remove it; the timer does. A new Orb_Earth just restarts the timer.
    public void GiveAftershock(float strength, float seconds)
    {
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished) return;
        if (!hasGroundPound || seconds <= 0f || strength <= 0f) return;

        _aftershockStrength = strength;
        _aftershockDuration = seconds;
        _aftershockTimer = seconds;
        RaiseHeldOrb(PowerUpType.Earth, HeldOrbChange.Gained);
    }

    // Read by BallVisuals (Earth skin + pulse) and the HUD (corner dot)
    public bool HasAftershock => _aftershockTimer > 0f;

    // 1 = just given, 0 = about to be lost (the pulse speeds up as it drops)
    public float AftershockLeft01 => _aftershockDuration > 0f ? Mathf.Clamp01(_aftershockTimer / _aftershockDuration) : 0f;

    // Seconds left before the Earth charge is lost
    public float AftershockTimeLeft => Mathf.Max(_aftershockTimer, 0f);

    // ------------------------------------------------------------------
    // HELD ORBS: the little dot that circles the ball (HeldOrbDots listens to this)
    // ------------------------------------------------------------------
    public event System.Action<PowerUpType, HeldOrbChange> HeldOrbChanged;

    private void RaiseHeldOrb(PowerUpType power, HeldOrbChange change)
    {
        if (HeldOrbChanged != null)
            HeldOrbChanged(power, change);
    }

    // true while the ball holds an extra of this element (the dot should be circling)
    public bool HoldsOrb(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return _dashCharges > 0;
            case PowerUpType.Air: return _extraAirJumps > 0;
            case PowerUpType.Water: return _extraFlips > 0;
            case PowerUpType.Earth: return _aftershockTimer > 0f;
            case PowerUpType.Aether: return AetherCharges > 0;
        }
        return false;
    }

    // AETHER (Temporal Reflux): how many rewinds the ball holds. Only AetherRewind changes it;
    // it is here so the orbiting dot works like the other ones.
    public int AetherCharges { get; private set; }

    public void SetAetherCharges(int charges)
    {
        int before = AetherCharges;
        AetherCharges = Mathf.Max(charges, 0);

        if (AetherCharges > before) RaiseHeldOrb(PowerUpType.Aether, HeldOrbChange.Gained);
        else if (AetherCharges == 0 && before > 0) RaiseHeldOrb(PowerUpType.Aether, HeldOrbChange.Cleared);   // the game is frozen: no flight into the ball
    }

    // Air and Water extras end on a landing (and Fire on the normal landing check): the dots ghost out
    private void LoseAirExtras()
    {
        if (_extraAirJumps > 0)
        {
            _extraAirJumps = 0;
            RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Lost);
        }

        if (_extraFlips > 0)
        {
            _extraFlips = 0;
            RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Lost);
        }
    }

    // Death and respawn: everything held disappears without a ghost
    private void ClearHeldOrbs()
    {
        _dashCharges = 0;
        _superDashMultiplier = 1f;
        _extraAirJumps = 0;
        _extraFlips = 0;
        _aftershockTimer = 0f;

        RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Cleared);
        RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Cleared);
        RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Cleared);
        RaiseHeldOrb(PowerUpType.Earth, HeldOrbChange.Cleared);
    }

    // ------------------------------------------------------------------
    // READ BY THE HUD (NeonPowerCross): which powers we have, and which are ready
    // ------------------------------------------------------------------
    public bool HasDashPower => hasDash;
    public bool HasDoubleJumpPower => hasDoubleJump;
    public bool HasGroundPoundPower => hasGroundPound;
    public bool HasFlipPower => hasGravityFlip;
    public bool HasWallJumpPower => hasWallJump;

    public bool DashReady => hasDash && (!_dashUsed || _dashCharges > 0);
    public bool AirJumpReady => hasDoubleJump && (!_doubleJumpConsumed || _extraAirJumps > 0);
    public bool FlipReady => hasGravityFlip && (!_flipUsed || _extraFlips > 0);

    // extra uses from a recharge orb (for the dash, see DashCharges)
    public bool HasExtraAirJump => _extraAirJumps > 0;
    public bool HasExtraFlip => _extraFlips > 0;

    // True while a Lane zone forces the dash direction
    public bool InLane
    {
        get { return _laneZone != null; }
    }

    private void HandleBoostRequest()
    {
        if (!_boostRequested) return;
        _boostRequested = false;

        if (CurrentState != CharacterState.Default && CurrentState != CharacterState.Dashing) return;

        // a boost during a dash: finish the first one cleanly, then start the new one
        if (CurrentState == CharacterState.Dashing)
            TransitionToState(CharacterState.Default);

        _boostActive = true;
        TransitionToState(CharacterState.Dashing);
    }

    // True while the player holds DOWN (with JUMP it starts a drop through a one-way platform)
    public bool IsHoldingDown
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Elemento.TrailerTools.TrailerReplayManager.IsReplaying)
            {
                float replayY = Elemento.TrailerTools.TrailerReplayManager.MoveInput.y;
                return _gravityFlipped ? replayY > 0.7f : replayY < -0.7f;
            }
#endif
            if (MoveAction == null) return false;

            float y = MoveAction.action.ReadValue<Vector2>().y;
            return _gravityFlipped ? y > 0.7f : y < -0.7f;
        }
    }

    // If the ground under us is a one-way platform that allows it, start the drop. Returns true if the drop started.
    private bool TryStartDropThrough()
    {
        Collider ground = _kinematicMotor.GroundingStatus.GroundCollider;

        if (ground == null || !ground.TryGetComponent(out OneWayPlatform oneWay) || !oneWay.AllowDropThrough)
            return false;

        _dropThroughTimer = DropThroughTime;

        // leave the ground, and use up the jump press (no free jump in the air)
        _kinematicMotor.ForceUnground();
        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        return true;
    }

    // The place of the feet = the lowest point of the ball's capsule (NOT the pivot: the capsule sits about 0.5 above the pivot)
    public Vector3 FeetWorldPosition
    {
        get { return _kinematicMotor.TransientPosition + _kinematicMotor.CharacterTransformToCapsuleBottom; }
    }

    // ------------------------------------------------------------------
    // GROUND POUND
    // ------------------------------------------------------------------
    private void HandleGroundPoundInput()
    {
        // only possible in the air
        if (_groundPoundRequested && hasGroundPound
            && CurrentState == CharacterState.Default
            && !_kinematicMotor.GroundingStatus.IsStableOnGround)
        {
            TransitionToState(CharacterState.GroundPound);
        }

        _groundPoundRequested = false;
    }

    // The small bounce after a ground pound landing
    private void HandleBounce(ref Vector3 currentVelocity)
    {
        if (!_bounceRequested) return;
        _bounceRequested = false;

        // a jump pressed right at the landing wins: a full jump instead of the small bounce
        if (_jumpedThisFrame) return;

        // required to leave the ground (same as a normal jump)
        _kinematicMotor.ForceUnground();

        // replace the vertical velocity so the bounce always has the same height
        currentVelocity += (_kinematicMotor.CharacterUp * GroundPoundBounceStrength)
- Vector3.Project(currentVelocity, _kinematicMotor.CharacterUp);

        _isBouncing = true;

        // the bounce counts as our jump: no free extra jump in the air
        _jumpConsumed = true;
        _coyoteTimer = 0f;

        // so AfterCharacterUpdate doesn't see us "on the ground" this frame
        _jumpedThisFrame = true;
    }

    // ------------------------------------------------------------------
    // BOUNCE PAD (called by BouncePad)
    // ------------------------------------------------------------------
    // The pad calls this when we touch it. A ground pound landing gives the BIG launch.
    // Returns true if the pad launched us (the pad can play its effect).
    // True if the last pad launch came from a ground pound (a BouncePad uses it to pick the big effect)
    public bool LastPadLaunchWasGroundPound { get; private set; }

    public bool LaunchFromPad(float strength, float groundPoundStrength)
    {
        return LaunchFromPad(strength, groundPoundStrength, Vector3.zero, 0f);
    }

    // direction: the pad's up when it is rotated (zero = straight up for the ball, the old launch)
    // sideKeepTime: a diagonal launch keeps its sideways speed this long, even above the air speed limit
    public bool LaunchFromPad(float strength, float groundPoundStrength, Vector3 direction, float sideKeepTime)
    {
        if (CurrentState != CharacterState.Default && CurrentState != CharacterState.GroundPound) return false;

        bool slamming = CurrentState == CharacterState.GroundPound && _groundPoundWindupRemaining <= 0f;

        // still in the windup of the ground pound: the pad ignores us
        if (CurrentState == CharacterState.GroundPound && !slamming) return false;

        if (slamming)
        {
            // we hit the pad while slamming: shockwave + back to the default state
            GroundPoundImpact();
            TransitionToState(CharacterState.Default);
        }
        else if (_recentSlamTimer > 0f)
        {
            // the landing was processed a moment before the pad noticed us: it still counts as a slam
            slamming = true;
        }

        LastPadLaunchWasGroundPound = slamming;
        _padLaunchSpeed = slamming ? groundPoundStrength : strength;
        _padLaunchDirection = direction;
        _padLaunchKeepTime = sideKeepTime;
        _padLaunchResetsPowers = false;   // the pad asks for it right after (see ResetPowersOnPadLaunch)
        _recentSlamTimer = 0f;
        return true;
    }

    // Like LaunchFromPad, but ONLY a ground pound counts: a normal landing does nothing and
    // returns false (used by the Earth hover pad, which you stand on until you slam it).
    public bool LaunchFromPadSlamOnly(float groundPoundStrength)
    {
        return LaunchFromPadSlamOnly(groundPoundStrength, Vector3.zero, 0f);
    }

    public bool LaunchFromPadSlamOnly(float groundPoundStrength, Vector3 direction, float sideKeepTime)
    {
        bool inSlam = CurrentState == CharacterState.GroundPound && _groundPoundWindupRemaining <= 0f;
        bool justSlammed = CurrentState == CharacterState.Default && _recentSlamTimer > 0f;

        if (!inSlam && !justSlammed) return false;

        return LaunchFromPad(0f, groundPoundStrength, direction, sideKeepTime);
    }

    // Called by BouncePad (its "Cuts Dash" tick) when a dash hits the pad: the dash ends now, so the pad can launch us.
    // A BOOST (dash ring, Dash Hold barrel) is never cut: its path belongs to the level.
    public void CutDashForPad()
    {
        if (CurrentState != CharacterState.Dashing || _boostActive) return;

        TransitionToState(CharacterState.Default);
    }

    // Called by BouncePad right after a successful launch (its "Resets Powers" tick): the waiting launch
    // will count as a real landing. Other users of LaunchFromPad (MemoryLeak) do not call it.
    public void ResetPowersOnPadLaunch()
    {
        _padLaunchResetsPowers = true;
    }

    // What touching the ground does to the powers, for a pad that throws us before we ever "stand" on it.
    // ONE of each comes back. Extras held from the Fire / Air / Water orbs are lost, like on any landing.
    // (The Earth charge is not touched: it survives landings.)
    private void ResetPowersLikeLanding()
    {
        // dash: ready at once, the rest of the cooldown is skipped (the bounce is too short to wait for it)
        _dashUsed = false;
        _dashRefillPending = false;
        _dashLeftGround = false;
        _dashCooldownTimer = 0f;

        if (_dashCharges > 0)
        {
            _dashCharges = 0;
            RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Lost);
        }
        _superDashMultiplier = 1f;

        // double jump and gravity flip
        _doubleJumpConsumed = false;
        _flipUsed = false;
        _flipCooldownTimer = 0f;
        LoseAirExtras();

        // glide: closed and given back (same as GroundMovement)
        _glideReady = false;
        _glideLatched = false;
        _glideSpent = false;
        _glideUnlocked = false;
        _glideOpenTime = 0f;
        _glideCloseTimer = 0f;
    }

    private void HandlePadLaunch(ref Vector3 currentVelocity)
    {
        if (_padLaunchSpeed <= 0f) return;

        float speed = _padLaunchSpeed;
        _padLaunchSpeed = 0f;

        Vector3 up = _kinematicMotor.CharacterUp;
        Vector3 direction = _padLaunchDirection;
        _padLaunchDirection = Vector3.zero;

        // 2.5D: the launch stays on the play plane (no push toward or away from the camera)
        direction.z = 0f;

        _kinematicMotor.ForceUnground();

        if (direction.sqrMagnitude < 0.0001f)
        {
            // STRAIGHT: replace the vertical velocity, so the launch always has the same height
            currentVelocity += (up * speed) - Vector3.Project(currentVelocity, up);
        }
        else
        {
            // DIAGONAL (rotated pad): the whole velocity becomes the pad's direction x strength,
            // so every launch from this pad follows the same arc
            currentVelocity = direction.normalized * speed;

            // the sideways part would be cut by the air speed limit at once: keep it for a moment
            // (same system as leaving a gust lane; landing ends it)
            float sideSpeed = Vector3.ProjectOnPlane(currentVelocity, up).magnitude;
            if (sideSpeed > 0.1f && _padLaunchKeepTime > 0f)
            {
                _windKeepSpeed = sideSpeed;
                _windKeepTimer = _padLaunchKeepTime;
            }
        }

        // like the small bounce: no jump cut, and no free ground jump in the air
        // (the double jump of Air is still available)
        _isBouncing = true;
        _jumpConsumed = true;
        _doubleJumpConsumed = false;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _wallContactTimer = 0f;
        _wallTouchTimer = 0f;

        // the pad counts as ground: dash, double jump, glide and flip are back
        if (_padLaunchResetsPowers)
            ResetPowersLikeLanding();
        _padLaunchResetsPowers = false;

        _jumpedThisFrame = true;
    }

    // These two are created ONCE and reused on every landing, so the shockwave makes no garbage
    private readonly Collider[] _impactHits = new Collider[32];
    private readonly List<DestructibleObject> _impactTargets = new List<DestructibleObject>(16);

    // The shockwave when we land: breaks every destructible object around the feet
    private void GroundPoundImpact()
    {
        Sfx.Play(SfxType.GroundPoundImpact);
        _airTime = 0f;   // the impact has its own sound: no extra landing sound
        Vfx.PlayTinted(VfxType.GroundPoundImpact, FeetPosition, _kinematicMotor.TransientRotation, PowerUpType.Earth);

        // NonAlloc = fills our existing array instead of creating a new one
        int count = Physics.OverlapSphereNonAlloc(transform.position, GroundPoundRadius,
            _impactHits, DestructibleLayers, QueryTriggerInteraction.Ignore);

        // an object can have several colliders, but it must only be hit once
        _impactTargets.Clear();

        for (int i = 0; i < count; i++)
        {
            DestructibleObject destructible = _impactHits[i].GetComponentInParent<DestructibleObject>();

            if (destructible != null && !_impactTargets.Contains(destructible))
            {
                _impactTargets.Add(destructible);
                destructible.TakeHit(HitSource.GroundPound, -_kinematicMotor.CharacterUp);
            }
        }
    }

    // ------------------------------------------------------------------
    // GRAVITY FLIP (Vapor power)
    // ------------------------------------------------------------------
    private void HandleFlipInput()
    {
        if (_flipRequested && hasGravityFlip && (!_flipUsed || _extraFlips > 0)
            && _flipCooldownTimer <= 0f
            && CurrentState == CharacterState.Default)
        {
            FlipGravity();
        }

        // the request is used (or ignored), reset it
        _flipRequested = false;
    }

    // Turns the character upside down. Everything in this script uses CharacterUp, so once the
    // character is rotated, jumping, landing, wall jumping... all work on the ceiling too.
    // spendOwn = false for a flip made by a pad (it never costs our own flip or the Water orb's extra flip)
    private void FlipGravity(bool spendOwn = true)
    {
        // the first flip of a trip is free; a second one costs the extra flip from a Water orb
        if (spendOwn && _flipUsed && _extraFlips > 0)
        {
            _extraFlips--;
            RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Used);
        }

        Quaternion oldRotation = _kinematicMotor.TransientRotation;

        // 1) rotate 180 degrees around the FORWARD axis (so the character keeps facing the same way).
        //    2.5D: around the world's X axis instead, so the character's X still points right after the flip
        //    (the camera offsets stay on the screen plane, see UpdateRotation)
        Vector3 flipAxis = IsSideScroller ? Vector3.right : _kinematicMotor.CharacterForward;
        Quaternion newRotation = Quaternion.AngleAxis(180f, flipAxis) * oldRotation;

        // 2) the pivot is at the feet but the capsule is above it, so turning would move the capsule.
        //    We move the pivot to keep the capsule exactly where it was.
        Vector3 capsuleCenter = _capsule.center;
        Vector3 newPosition = _kinematicMotor.TransientPosition
                              + (oldRotation * capsuleCenter) - (newRotation * capsuleCenter);

        _kinematicMotor.SetRotation(newRotation);
        _kinematicMotor.SetPosition(newPosition);

        _gravityFlipped = !_gravityFlipped;
        _flippedByPad = false;

        // 3) give a push towards the new floor (keeps the sideways speed, replaces the vertical speed)
        Vector3 newUp = newRotation * Vector3.up;
        Vector3 sideways = Vector3.ProjectOnPlane(_kinematicMotor.BaseVelocity, newUp);
        _kinematicMotor.BaseVelocity = sideways - newUp * FlipLaunchSpeed;

        // 4) we are in the air now: no snapping back to the old floor, no free jump
        _kinematicMotor.ForceUnground();
        _coyoteTimer = 0f;
        _isBouncing = false;
        _wallContactTimer = 0f;
        _wallTouchTimer = 0f;
        _wallStickTimer = 0f;

        _flipUsed = true;
        _flipCooldownTimer = FlipCooldown;
        _flipBufferTimer = 0f;
        _justFlipped = true;

        Sfx.Play(SfxType.GravityFlip);
        Vfx.PlayTinted(VfxType.GravityFlip, BallCenter, Quaternion.identity, PowerUpType.Water);
        RaiseMove(PowerUpType.Water, MorphFlipTime);
    }

    // ------------------------------------------------------------------
    // STATE MACHINE
    // ------------------------------------------------------------------
    private void TransitionToState(CharacterState newState)
    {
        CharacterState oldState = CurrentState;

        OnStateExit(oldState, newState);
        CurrentState = newState;
        OnStateEnter(newState, oldState);

        // a new state starts clean
        _beltVelocity = Vector3.zero;
        _jumpedThisFrame = false;
        _climbing = false;
        EndBeltCling();
    }

    private void OnStateEnter(CharacterState state, CharacterState fromState)
    {
        switch (state)
        {
            case CharacterState.Held:
                {
                    _holdTimer = 0f;
                    _kinematicMotor.ForceUnground();
                    _kinematicMotor.BaseVelocity = Vector3.zero;
                    _jumpBufferTimer = 0f;
                    _dashRequested = false;
                    Vfx.SetLoop(VfxType.DashTrail, false);
                    Sfx.Play(SfxType.ChargeGain);
                    break;
                }

            case CharacterState.Cable:
                {
                    _cableAtEnd = false;
                    _jumpBufferTimer = 0f;     // the jump that brought us here must not throw us out
                    ReadCablePush(out _);      // the direction already held is not a new push

                    // through walls, no ground
                    _kinematicMotor.ForceUnground();
                    _kinematicMotor.SetMovementCollisionsSolvingActivation(false);
                    _kinematicMotor.SetGroundSolvingActivation(false);

                    // the speed kept from a boost, a gust or a belt ends here
                    _boostMomentumTimer = 0f;
                    _windKeepTimer = 0f;
                    _beltKeepTimer = 0f;
                    _isBouncing = false;
                    _wallContactTimer = 0f;
                    _wallTouchTimer = 0f;
                    _glideLatched = false;

                    // like the dash ring: the air moves come back
                    if (_cable.RefillsAirMoves)
                    {
                        _dashUsed = false;
                        _dashCooldownTimer = 0f;
                        _doubleJumpConsumed = false;
                        _flipUsed = false;
                        GiveGlideBack();
                    }

                    Vfx.SetLoop(VfxType.RunTrail, false);
                    Vfx.SetLoop(VfxType.GlideStream, false);
                    Vfx.SetLoop(VfxType.WallSlide, false);
                    Vfx.SetLoop(VfxType.DashTrail, true, PowerUpType.None);
                    Vfx.PlayTinted(VfxType.DashStart, BallCenter, Quaternion.identity, PowerUpType.None);
                    Sfx.Play(SfxType.CableEnter);

                    _cable.BeginRide(this, _cableDirection > 0f);
                    break;
                }

            case CharacterState.Dashing:
                {
                    if (_boostActive)
                    {
                        // a boost: the ring decides the direction and the speed, and the dash is given back
                        _dashDirection = _boostDirection;
                        _dashVelocity = _boostDirection * _boostSpeed;
                        _dashTimeRemaining = _boostTime;
                        _dashUsed = false;
                        _kinematicMotor.ForceUnground();
                    }
                    else
                    {
                        // dash where the player pushes, or where the character faces if no input
                        _dashDirection = _moveInput.sqrMagnitude > 0.01f
                            ? _moveInput.normalized
                            : (IsSideScroller ? _facing : _kinematicMotor.CharacterForward);

                        // inside a Lane zone the direction is the lane's, whatever the input
                        if (_laneZone != null)
                            _dashDirection = _laneDirection;

                        // the normal dash was already used: this one costs a charge
                        if (_dashUsed && _dashCharges > 0)
                        {
                            _dashCharges--;
                            RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Used);
                        }

                        // cache the dash velocity (like the charging velocity)
                        _dashSpeedNow = _water != null ? DashSpeed * _water.DashScale : DashSpeed;
                        _dashVelocity = _dashDirection * _dashSpeedNow;
                        _dashTimeRemaining = DashDuration;
                        _dashExtraTime = 0f;
                        _dashBlocksBroken = 0;

                        // a new dash needs a new landing to come back
                        _dashRefillPending = false;
                        _dashLeftGround = false;

                        // a super dash: the speed stays the same, it just lasts longer (so it goes further), once
                        if (_superDashMultiplier > 1f)
                        {
                            _dashTimeRemaining = DashDuration * _superDashMultiplier;
                            _superDashMultiplier = 1f;
                        }

                        _dashUsed = true;
                    }

                    Sfx.Play(SfxType.Dash);
                    Vfx.PlayTinted(VfxType.DashStart, BallCenter, Quaternion.identity, PowerUpType.Fire);
                    Vfx.SetLoop(VfxType.DashTrail, true, PowerUpType.Fire);
                    Vfx.SetLoop(VfxType.RunTrail, false);

                    // the air loops stop while dashing (AirMovement does not run during a dash)
                    Vfx.SetLoop(VfxType.GlideStream, false);
                    Vfx.SetLoop(VfxType.WallSlide, false);
                    break;
                }

            case CharacterState.GroundPound:
                {
                    _groundPoundWindupRemaining = GroundPoundWindup;
                    _slamSpeed = _water != null ? GroundPoundSpeed * _water.GroundPoundScale : GroundPoundSpeed;
                    _lastSlamGround = null;
                    Sfx.Play(SfxType.GroundPoundStart);
                    Vfx.PlayTinted(VfxType.GroundPoundStart, BallCenter, Quaternion.identity, PowerUpType.Earth);

                    // the air loops stop during the slam
                    Vfx.SetLoop(VfxType.GlideStream, false);
                    Vfx.SetLoop(VfxType.WallSlide, false);

                    // forget the wall, we are not sliding anymore
                    _wallContactTimer = 0f;
                    _wallTouchTimer = 0f;
                    break;
                }

            case CharacterState.Dead:
                {
                    // turn the capsule off so nothing can touch us again while dead
                    // (same idea as the NoClip state of the walkthrough)
                    _kinematicMotor.SetCapsuleCollisionsActivation(false);
                    _kinematicMotor.BaseVelocity = Vector3.zero;
                    break;
                }
        }
    }

    private void OnStateExit(CharacterState state, CharacterState toState)
    {
        switch (state)
        {
            case CharacterState.Dashing:
                {
                    if (_boostActive)
                    {
                        // a boost keeps its speed, and the speed limit stays raised for a moment
                        _kinematicMotor.BaseVelocity = _dashDirection * _boostExitSpeed;
                        _boostCap = _boostExitSpeed;
                        _boostMomentumTimer = BoostMomentumTime;
                        _boostActive = false;
                    }
                    else
                    {
                        // keep a little momentum instead of stopping dead
                        float exitSpeed = MaxGroundSpeed;

                        // BLOCK MOMENTUM: a dash that broke blocks keeps part of its speed (the boost momentum
                        // system holds the speed limit up for a moment, as long as you keep pushing)
                        if (_dashBlocksBroken > 0 && DashKeepSpeedFraction > 0f)
                        {
                            float kept = Mathf.Clamp(_dashSpeedNow * DashKeepSpeedFraction, MaxGroundSpeed, Mathf.Max(MaxGroundSpeed, BoostMaxSpeed));

                            if (kept > MaxGroundSpeed)
                            {
                                exitSpeed = kept;
                                _boostCap = kept;
                                _boostMomentumTimer = BoostMomentumTime;
                            }
                        }

                        _kinematicMotor.BaseVelocity = _dashDirection * exitSpeed;
                        _dashBlocksBroken = 0;
                    }

                    _dashCooldownTimer = DashCooldown;
                    Vfx.SetLoop(VfxType.DashTrail, false);
                    break;
                }

            case CharacterState.Cable:
                {
                    _kinematicMotor.SetMovementCollisionsSolvingActivation(true);
                    _kinematicMotor.SetGroundSolvingActivation(true);
                    Vfx.SetLoop(VfxType.DashTrail, false);

                    if (_cable != null)
                        _cable.EndRide(_cableAtEnd, _cableDistance);

                    _cable = null;
                    break;
                }

            case CharacterState.GroundPound:
                {
                    // remove the fast downward velocity so we don't keep it after landing
                    _kinematicMotor.BaseVelocity = Vector3.zero;
                    break;
                }

            case CharacterState.Dead:
                {
                    // the capsule is back on
                    _kinematicMotor.SetCapsuleCollisionsActivation(true);
                    break;
                }
        }
    }

    // ------------------------------------------------------------------
    // DEATH AND RESPAWN (called by RespawnManager)
    // ------------------------------------------------------------------
    // The character stops and can't be touched anymore (BallVisuals hides the ball)
    // quiet = no death sound and no burst (the void of the hub, see HubVoidFade). All the rest is the same.
    public void Die(bool quiet = false)
    {
        if (CurrentState == CharacterState.Dead) return;

        TransitionToState(CharacterState.Dead);
        ClearHeldOrbs();
        if (!quiet) Sfx.Play(SfxType.Death);
        Vfx.StopLoops();
        if (!quiet) Vfx.PlayTinted(VfxType.Death, BallCenter, Quaternion.identity, CurrentPower);
    }

    // The level is complete (called by LevelManager): the character stops and ignores the controls.
    public void Finish()
    {
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished) return;

        TransitionToState(CharacterState.Finished);
        Sfx.Play(SfxType.LevelFinish);
    }

    // ------------------------------------------------------------------
    // EXIT ANIMATION (called by LevelExitSequence after Finish)
    // ------------------------------------------------------------------
    // true while a script moves the ball (the motor must not push it around)
    private bool _scriptedMotion;

    // where the middle of the ball is right now (world position)
    public Vector3 BallCenterPosition => BallCenter;

    // Starts the scripted move: the ball passes through everything and no longer feels gravity
    public void BeginScriptedExit()
    {
        _scriptedMotion = true;
        _kinematicMotor.SetCapsuleCollisionsActivation(false);
        _kinematicMotor.BaseVelocity = Vector3.zero;
    }

    // Puts the MIDDLE of the ball at a world position (SetPosition is the right way to move a KCC character by script)
    public void MoveBallCenterTo(Vector3 center)
    {
        if (!_scriptedMotion) return;

        Vector3 pivotToCenter = BallCenter - _kinematicMotor.TransientPosition;
        _kinematicMotor.SetPosition(center - pivotToCenter);
    }

    // Puts the character back at the last checkpoint (or the level start), ready to run, in ONE call.
    // No scene reload: that is what keeps the retry instant (pillar 2).
    // quiet = no respawn sound and no burst (see Die).
    public void Respawn(Vector3 position, Quaternion rotation, PowerUpType power, bool quiet = false)
    {
        // 1) teleport. SetPosition is the right way to teleport a KCC character
        //    (the walkthrough says so too: never move the transform directly).
        Vector3 positionBefore = transform.position;

        _kinematicMotor.SetPosition(position);
        _kinematicMotor.SetRotation(rotation);

        // tell Cinemachine we teleported, so the camera jumps with us instead of gliding across the level
        if (PlayerCamera != null)
            PlayerCamera.OnTargetObjectWarped(transform, position - positionBefore);

        // 2) 3) 4) a clean ball: default state, no movement, nothing remembered
        ForgetEverything();

        // 5) the power we had when we reached the checkpoint
        SetPower(power);

        if (quiet) return;
        Sfx.Play(SfxType.Respawn);
        Vfx.PlayTinted(VfxType.Respawn, BallCenter, Quaternion.identity, power);
    }

    // Used by Respawn and by the Aether rewind
    private void ForgetEverything()
    {
        // 2) back to the default state (this also turns the capsule back on)
        _scriptedMotion = false;
        _kinematicMotor.SetCapsuleCollisionsActivation(true);
        TransitionToState(CharacterState.Default);

        // 3) stop all movement
        _kinematicMotor.BaseVelocity = Vector3.zero;

        // 4) forget everything that was happening, so the new try starts clean
        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _jumpConsumed = false;
        _doubleJumpConsumed = false;
        ClearHeldOrbs();
        _jumpedThisFrame = false;
        _facing = Vector3.right;

        _wallContactTimer = 0f;
        _wallTouchTimer = 0f;
        _wallStickTimer = 0f;
        _wallJumpLockTimer = 0f;

        _dashRequested = false;
        _dashUsed = false;
        _dashRefillPending = false;
        _dashLeftGround = false;
        _dashCooldownTimer = 0f;
        _dashVelocity = Vector3.zero;
        _dashSpeedNow = 0f;
        _dashExtraTime = 0f;
        _dashBlocksBroken = 0;
        _slamSpeed = GroundPoundSpeed;

        _boostRequested = false;
        _boostActive = false;
        _boostMomentumTimer = 0f;
        _windKeepTimer = 0f;
        _windKeepSpeed = 0f;
        _beltVelocity = Vector3.zero;
        _beltKeepTimer = 0f;
        _beltKeepSpeed = 0f;
        _wallBelt = null;
        _wallBeltTimer = 0f;
        _beltClinging = false;
        _water = null;
        _leftWater = null;
        _padGravityRequested = false;
        _flippedByPad = false;
        _lastGroundCollider = null;
        _currentIce = null;
        _currentBelt = null;
        _climbing = false;
        _climbCooldownTimer = 0f;
        _slopeContactTimer = 0f;
        _lastSlopeCollider = null;
        _lastClimbSlope = null;
        _holdZone = null;
        _holdLastZone = null;
        _holdRequested = false;
        _cable = null;
        _cableRequested = false;
        _teleportEntry = null;
        _laneZone = null;
        _dropThroughTimer = 0f;

        _groundPoundRequested = false;
        _groundPoundWindupRemaining = 0f;
        _bounceRequested = false;
        _isBouncing = false;

        _glideReady = false;
        _glideLatched = false;
        _glideSpent = false;
        _glideUnlocked = false;
        _glideOpenTime = 0f;
        _glideCloseTimer = 0f;
        IsGliding = false;
        _heardUpdraft = null;
        _heardGust = null;

        _padLaunchSpeed = 0f;
        _padLaunchDirection = Vector3.zero;
        _padLaunchResetsPowers = false;
        _recentSlamTimer = 0f;
        _airTime = 0f;

        // gravity is back to normal (the rotation was already reset by SetRotation above)
        _gravityFlipped = false;
        _flipRequested = false;
        _flipUsed = false;
        _justFlipped = false;
        _flipCooldownTimer = 0f;
        _flipBufferTimer = 0f;
    }

    // ------------------------------------------------------------------
    // AETHER REWIND (called by AetherRewind only): a few seconds of memory, and going back to one moment of it
    // ------------------------------------------------------------------
    // One moment of the ball. Only the ball goes back: the gate power (CurrentPower) and the level stay as they are now.
    public struct RewindState
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        public Vector3 Facing;
        public bool Grounded;

        public bool GravityFlipped, FlippedByPad, FlipUsed;
        public bool JumpConsumed, DoubleJumpConsumed, Bouncing;
        public bool DashUsed, DashLeftGround;
        public bool GlideReady, GlideSpent, GlideUnlocked;
        public float GlideOpenTime, CoyoteTime;

        public int DashCharges, ExtraAirJumps, ExtraFlips;
        public float SuperDash, Aftershock, AftershockDuration, AftershockStrength;
    }

    private bool _ignoreJumpPress;   // the A that confirmed the rewind, until it is let go

    public void CaptureRewind(ref RewindState s)
    {
        s.Position = _kinematicMotor.TransientPosition;
        s.Rotation = _kinematicMotor.TransientRotation;
        s.Velocity = _kinematicMotor.BaseVelocity;
        s.Facing = _facing;
        s.Grounded = _kinematicMotor.GroundingStatus.IsStableOnGround;

        s.GravityFlipped = _gravityFlipped;
        s.FlippedByPad = _flippedByPad;
        s.FlipUsed = _flipUsed;

        s.JumpConsumed = _jumpConsumed;
        s.DoubleJumpConsumed = _doubleJumpConsumed;
        s.Bouncing = _isBouncing;

        s.DashUsed = _dashUsed && !_dashRefillPending;
        s.DashLeftGround = _dashLeftGround;

        s.GlideReady = _glideReady;
        s.GlideSpent = _glideSpent;
        s.GlideUnlocked = _glideUnlocked;
        s.GlideOpenTime = _glideOpenTime;
        s.CoyoteTime = _coyoteTimer;

        s.DashCharges = _dashCharges;
        s.ExtraAirJumps = _extraAirJumps;
        s.ExtraFlips = _extraFlips;
        s.SuperDash = _superDashMultiplier;
        s.Aftershock = _aftershockTimer;
        s.AftershockDuration = _aftershockDuration;
        s.AftershockStrength = _aftershockStrength;
    }

    // true = the ball is out of the physics: nothing moves it but ShowRewind
    public void HoldForRewind(bool hold)
    {
        if (hold) Vfx.StopLoops();
        _kinematicMotor.enabled = !hold;
    }

    // Shows the ball at this place while the player chooses. The camera comes along.
    public void ShowRewind(Vector3 position, Quaternion rotation)
    {
        Transform follow = PlayerCamera != null ? PlayerCamera.Follow : null;
        Vector3 before = follow != null ? follow.position : Vector3.zero;

        _kinematicMotor.SetPositionAndRotation(position, rotation);

        if (follow != null)
            PlayerCamera.OnTargetObjectWarped(follow, follow.position - before);
    }

    // The ball lives again from this moment, with the speed it had
    public void RestoreRewind(in RewindState s)
    {
        ShowRewind(s.Position, s.Rotation);
        HoldForRewind(false);
        ForgetEverything();

        _gravityFlipped = s.GravityFlipped;
        _flippedByPad = s.FlippedByPad;
        _flipUsed = s.FlipUsed;
        _facing = s.Facing;

        _jumpConsumed = s.JumpConsumed;
        _doubleJumpConsumed = s.DoubleJumpConsumed;
        _isBouncing = s.Bouncing;
        _coyoteTimer = s.CoyoteTime;

        _dashUsed = s.DashUsed;
        _dashLeftGround = s.DashLeftGround;

        _glideReady = s.GlideReady;
        _glideSpent = s.GlideSpent;
        _glideUnlocked = s.GlideUnlocked;
        _glideOpenTime = s.GlideOpenTime;

        // the extras the ball held (HeldOrbDots sees them by itself)
        _dashCharges = s.DashCharges;
        _extraAirJumps = s.ExtraAirJumps;
        _extraFlips = s.ExtraFlips;
        _superDashMultiplier = s.SuperDash;
        _aftershockTimer = s.Aftershock;
        _aftershockDuration = s.AftershockDuration;
        _aftershockStrength = s.AftershockStrength;

        // in the air: the motor must not glue the ball to a floor that is very near
        if (!s.Grounded) _kinematicMotor.ForceUnground();

        _kinematicMotor.BaseVelocity = s.Velocity;
        _ignoreJumpPress = true;
    }

    // ------------------------------------------------------------------
    // POWERS
    // ------------------------------------------------------------------
    // Two sources of powers:
    //   1) OWNED powers = earned from a boss, kept forever (saved), or ticked here for testing.
    //   2) The GATE power = the last element gate crossed that you did NOT own. It lasts until the end
    //      of the level (or until you die back to a checkpoint that was before the gate).
    //
    // Choose the base look you start the level with here (None = the gold Base Spark, Aether = the dark tutorial ball).
    public PowerUpType StartingPower = PowerUpType.None;

    [Header("Owned powers")]
    // Read the powers earned from the bosses (saved on this computer under "Unlocked_Powers")
    public bool UseSavedPowers = true;

    // CHEAT: tick the powers you want to own right now, without any boss
    public PowerMask CheatOwnedPowers = PowerMask.None;

    // CHEAT: the base electricity = WALL JUMP, without playing the tutorial. (Normally the Gold Halo ceremony saves it.)
    // Not an element power, so it is never blocked by the level's Allowed Powers.
    public bool CheatElectricity = false;

    [Header("Morph time (how long the ball wears the skin of a short move)")]
    public float MorphDoubleJumpTime = 0.30f;
    public float MorphFlipTime = 0.35f;

    // The look of the ball (its "base skin") AND the gate power. BallVisuals and the checkpoint read this.
    public PowerUpType CurrentPower { get; private set; } = PowerUpType.None;

    // A short move happened (double jump, flip): BallVisuals morphs the ball for "seconds".
    // Long moves (dash, ground pound, glide) are read by BallVisuals from the state, so they are not sent here.
    public event System.Action<PowerUpType, float> MoveStarted;

    private void RaiseMove(PowerUpType element, float seconds)
    {
        if (MoveStarted != null)
            MoveStarted(element, seconds);
    }

    // The level's loadout (set by LevelLoadout). No LevelLoadout in the scene = every power allowed.
    private int _allowedMask = int.MaxValue;
    private bool _freeMode;
    private bool _unlockAll;
    private bool _awakeDone;

    public void SetLoadout(PowerMask allowed, bool freeMode, bool unlockAll)
    {
        _allowedMask = (int)allowed;
        _freeMode = freeMode;
        _unlockAll = unlockAll;

        // if the character is already running, the abilities are recomputed right away
        if (_awakeDone)
            SetPower(CurrentPower);
    }

    // Recomputes what the ball can do RIGHT NOW from the powers it owns (used by the Inspector buttons while you play,
    // so ticking a power in the Inspector works at once, without a restart or a new gate).
    public void RefreshPowers()
    {
        if (_awakeDone)
            SetPower(CurrentPower);
    }

#if UNITY_EDITOR
    // Ticking "Use Saved Powers" or a cheat power in the Inspector during Play mode counts at once
    private void OnValidate()
    {
        if (Application.isPlaying)
            RefreshPowers();
    }
#endif

    // true if this power is earned (boss, or the cheat ticks, or unlock-all) AND the level allows it.
    // Free mode ignores the level's list: everything you earned works.
    public bool OwnsPower(PowerUpType power)
    {
        int bit = PowerMaskUtil.Bit(power);
        if (bit == 0) return false;

        int unlocked = (int)CheatOwnedPowers;

        if (UseSavedPowers)
            unlocked |= PowerSave.Mask;

        if (_unlockAll)
            unlocked = int.MaxValue;

        if (!_freeMode)
            unlocked &= _allowedMask;

        return (unlocked & bit) != 0;
    }

    // The base electricity (WALL JUMP): earned once at the end of the tutorial (saved), or cheated in the Inspector.
    // It is a base skill, so the level's loadout and Free mode never block it.
    public bool OwnsElectricity()
    {
        if (_unlockAll || CheatElectricity) return true;

        return UseSavedPowers && ElectricitySave.Has();
    }

    // The wall jump LENT for this run by an ElementGate with "Grants Wall Jump" ticked (the tutorial's base gate).
    // Nothing is saved here. The gate itself puts it back to the checkpoint's value after a respawn.
    public bool HasRunElectricity { get; private set; }

    public void SetRunElectricity(bool on)
    {
        HasRunElectricity = on;
        hasWallJump = OwnsElectricity() || on;
    }

    // the ability exists if we own it, or if the gate gave it to us
    private bool HasAbilityOf(PowerUpType power)
    {
        return CurrentPower == power || OwnsPower(power);
    }

    // Called by ElementGate (a new power), by Respawn (the checkpoint skin) and at the start.
    public void SetPower(PowerUpType newPower)
    {
        CurrentPower = newPower;

        // Each element gives its own powers:
        //   Fire = dash | Air = double jump + glide | Earth = ground pound | Water = vapor (gravity flip)
        //   Base electricity (end of the tutorial) = wall jump, for every ball whatever its element
        hasDash = HasAbilityOf(PowerUpType.Fire);
        if (!hasDash)
        {
            // losing the power cancels the extra dashes
            if (_dashCharges > 0)
                RaiseHeldOrb(PowerUpType.Fire, HeldOrbChange.Lost);
            _dashCharges = 0;
            _superDashMultiplier = 1f;
        }
        hasDoubleJump = HasAbilityOf(PowerUpType.Air);
        hasGlide = hasDoubleJump;
        if (!hasDoubleJump && _extraAirJumps > 0)
        {
            _extraAirJumps = 0;   // losing the power cancels the extra air jumps
            RaiseHeldOrb(PowerUpType.Air, HeldOrbChange.Lost);
        }

        hasGroundPound = HasAbilityOf(PowerUpType.Earth);
        if (!hasGroundPound && _aftershockTimer > 0f)
        {
            _aftershockTimer = 0f;   // losing the power cancels the Earth charge
            RaiseHeldOrb(PowerUpType.Earth, HeldOrbChange.Lost);
        }
        hasWallJump = OwnsElectricity() || HasRunElectricity;
        hasGravityFlip = HasAbilityOf(PowerUpType.Water);
        if (!hasGravityFlip && _extraFlips > 0)
        {
            _extraFlips = 0;      // losing the power cancels the extra flips
            RaiseHeldOrb(PowerUpType.Water, HeldOrbChange.Lost);
        }

        // Aether and None have no ability yet. When Aether gets one, add a line here.

        // losing the Vapor power while upside down: put the character back on the floor
        // (not if a Vapor pad put us there)
        if (_gravityFlipped && !hasGravityFlip && !_flippedByPad)
            FlipGravity();

        // the ambient particles follow the BASE skin
        Vfx.SetPower(newPower);
    }

    // ------------------------------------------------------------------
    // MOTOR CALLBACKS
    // ------------------------------------------------------------------
    public bool IsColliderValidForCollisions(Collider coll)
    {
        // a cache block set to explode on touch / dash / slam blows up BEFORE we hit it, so we fly straight through
        if (coll.TryGetComponent(out CacheBlock cache)
            && cache.LetPlayerThrough(CurrentState == CharacterState.Dashing, IsSlamming))
            return false;

        // a one-way platform only exists for us when we are above it (and not dropping through)
        if (coll.TryGetComponent(out OneWayPlatform oneWay))
            return oneWay.IsSolidFor(FeetWorldPosition, _dropThroughTimer > 0f);

        return true;
    }

    public void OnDiscreteCollisionDetected(Collider hitCollider)
    {
    }

    public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
    {
    }

    // Called when the character hits something while moving.
    // (This is where the walkthrough detects walls for the wall jump.)
    public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
    {
        switch (CurrentState)
        {
            case CharacterState.Default:
                {
                    // slope climb: a fast run into a vertical wall (works on the ground too)
                    HandleClimbHit(hitNormal);

                    // a wall = in the air, not a stable surface, and the surface is vertical
                    // (its normal is almost perpendicular to "up")
                    bool isWall = !_kinematicMotor.GroundingStatus.IsStableOnGround
                                  && !hitStabilityReport.IsStable
                                  && Mathf.Abs(Vector3.Dot(hitNormal, _kinematicMotor.CharacterUp)) < 0.1f;

                    // a conveyor wall works with or without the wall jump
                    if (isWall)
                    {
                        ConveyorPanel belt = hitCollider.GetComponentInParent<ConveyorPanel>();

                        if (belt != null && Mathf.Abs(Vector3.Dot(belt.Velocity, _kinematicMotor.CharacterUp)) > 0.01f)
                        {
                            _wallBelt = belt;
                            _wallBeltNormal = Vector3.ProjectOnPlane(hitNormal, _kinematicMotor.CharacterUp).normalized;
                            _wallBeltTimer = WallContactGraceTime;

                            // pushing into the belt wall = we stick to it (an already stuck ball just stays stuck)
                            if (Vector3.Dot(_moveInput, -_wallBeltNormal) > 0.1f)
                                StartBeltCling();
                        }
                    }

                    if (hasWallJump && isWall)
                    {
                        // a NEW wall touch: start the stick time
                        if (_wallTouchTimer <= 0f)
                            _wallStickTimer = WallStickTime;

                        _wallNormal = Vector3.ProjectOnPlane(hitNormal, _kinematicMotor.CharacterUp).normalized;
                        _wallContactTimer = WallContactGraceTime;
                        _wallTouchTimer = WallContactGraceTime;
                    }
                    break;
                }

            case CharacterState.Dashing:
                {
                    // the dash breaks destructible objects
                    DestructibleObject destructible = hitCollider.GetComponentInParent<DestructibleObject>();

                    if (destructible != null)
                    {
                        bool wasBroken = destructible.IsBroken;
                        destructible.TakeHit(HitSource.Dash, _dashDirection);

                        // BLOCK MOMENTUM (old system, only when Dash Chain Overshoot is 0): a block that broke
                        // because of us makes the dash faster and longer. With CHAIN FOLLOW on, OnBlockBroken does it.
                        // (not for a boost: a boost's speed and time belong to its ring)
                        if (DashChainOvershoot <= 0f && !_boostActive && !wasBroken && destructible.IsBroken)
                        {
                            _dashBlocksBroken++;

                            _dashSpeedNow = Mathf.Min(DashMaxSpeed, _dashSpeedNow + DashBreakSpeedBonus);
                            _dashVelocity = _dashDirection * _dashSpeedNow;

                            float extra = Mathf.Min(DashBreakTimeBonus, DashMaxExtraTime - _dashExtraTime);
                            if (extra > 0f)
                            {
                                _dashExtraTime += extra;
                                _dashTimeRemaining += extra;
                            }
                        }
                    }
                    break;
                }
        }
    }

    // CHAIN FOLLOW (Dash Chain Overshoot > 0): called by EVERY block that breaks.
    // A block broken by a dash (touched by the ball, or by the chain reaction in front of it) stretches the dash
    // so it ends when the ball is "Dash Chain Overshoot" units past that block. The last block of the row decides
    // where you arrive, so a long row no longer throws you far beyond its end.
    private void OnBlockBroken(DestructibleObject block, HitSource source, Bounds bounds)
    {
        if (DashChainOvershoot <= 0f) return;
        if (source != HitSource.Dash || CurrentState != CharacterState.Dashing || _boostActive) return;
        if (_kinematicMotor == null || _capsule == null) return;

        Vector3 dir = _dashDirection;

        // how far ahead (along the dash) the far side of this block is, from the middle of the ball
        Vector3 e = bounds.extents;
        float halfAlong = Mathf.Abs(e.x * dir.x) + Mathf.Abs(e.y * dir.y) + Mathf.Abs(e.z * dir.z);
        float farEdge = Vector3.Dot(bounds.center - BallCenter, dir) + halfAlong;

        // a block behind us (a chain from another hit): not ours
        if (farEdge <= 0f) return;

        // it counts for the speed kept at the end (Dash Keep Speed Fraction) and for the small speed bonus
        _dashBlocksBroken++;
        _dashSpeedNow = Mathf.Min(DashMaxSpeed, _dashSpeedNow + DashBreakSpeedBonus);
        _dashVelocity = dir * _dashSpeedNow;

        // time still needed to be past the block + the overshoot (never shortens the dash)
        float needed = (farEdge + DashChainOvershoot) / Mathf.Max(_dashSpeedNow, 0.01f);
        float add = Mathf.Min(needed - _dashTimeRemaining, DashMaxExtraTime - _dashExtraTime);

        if (add > 0f)
        {
            _dashExtraTime += add;
            _dashTimeRemaining += add;
        }
    }

    // Called right after the motor checked the ground (the walkthrough uses it to detect landing)
    public void PostGroundingUpdate(float deltaTime)
    {
        // we were slamming down and now we touch stable ground = IMPACT
        if (CurrentState == CharacterState.GroundPound
            && _groundPoundWindupRemaining <= 0f
            && _kinematicMotor.GroundingStatus.IsStableOnGround)
        {
            // the block we landed on (so we can see if the shockwave broke it)
            Collider groundCollider = _kinematicMotor.GroundingStatus.GroundCollider;

            // this block was already handled (PostGroundingUpdate can run twice in one motor step)
            if (groundCollider != null && groundCollider == _lastSlamGround) return;

            GroundPoundImpact();

            // MARIO SLAM: if the block under us broke, the slam does NOT stop: we fall through
            // and hit the next one (a stack of breakable blocks is destroyed in one go)
            DestructibleObject groundBlock = groundCollider != null ? groundCollider.GetComponentInParent<DestructibleObject>() : null;

            if (groundBlock != null && groundBlock.IsBroken)
            {
                // BLOCK MOMENTUM: every block we fall through makes the slam faster
                _slamSpeed = Mathf.Min(GroundPoundMaxSpeed, _slamSpeed + GroundPoundBreakSpeedBonus);

                CameraShake.Play(ShakeMoment.PoundThroughBlock);
                _lastSlamGround = groundCollider;
                _kinematicMotor.ForceUnground();
                return;
            }

            _lastSlamGround = null;
            TransitionToState(CharacterState.Default);

            // Landing gives the jumps back (the Default case of AfterCharacterUpdate
            // didn't run during the ground pound). This lets a jump pressed at the landing work.
            _jumpConsumed = false;
            _doubleJumpConsumed = false;
            LoseAirExtras();
            _coyoteTimer = CoyoteTime;

            // AFTERSHOCK: a held Earth charge turns this landing into a pad launch
            // (not on a bounce pad: the pad gives its own launch, and the charge is kept)
            if (_aftershockTimer > 0f && !BouncePad.IsPadCollider(groundCollider))
            {
                _aftershockTimer = 0f;
                RaiseHeldOrb(PowerUpType.Earth, HeldOrbChange.Used);

                _padLaunchSpeed = _aftershockStrength;
                _padLaunchDirection = Vector3.zero;   // straight up for the ball (also right when gravity is flipped)
                _padLaunchKeepTime = 0f;
                _recentSlamTimer = 0f;                // a pad must not launch us a second time
                Sfx.Play(SfxType.PadLaunch);
                CameraShake.Play(ShakeMoment.EarthChargeLaunch);
                return;
            }

            CameraShake.Play(ShakeMoment.PoundLanding);

            // and the bounce starts in the next UpdateVelocity
            _bounceRequested = true;

            // remember the slam for a moment (a bounce pad may notice us a few milliseconds later)
            _recentSlamTimer = 0.2f;
        }
    }

    public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, Vector3 atCharacterPosition, Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport)
    {
    }

}
