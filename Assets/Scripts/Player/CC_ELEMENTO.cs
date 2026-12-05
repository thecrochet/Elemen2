using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using KinematicCharacterController;

public enum CharacterState
{
    Default,
    Dashing,
    GroundPound,
    Dead,
    Finished
}

[RequireComponent(typeof(KinematicCharacterMotor))]
public class CC_ELEMENTO : MonoBehaviour, ICharacterController
{
    [Header("Inputs & Camera")]
    public InputActionReference MoveAction;
    public InputActionReference JumpAction;
    public InputActionReference DashAction;
    public InputActionReference GroundPoundAction;
    public InputActionReference RunAction;
    public InputActionReference GravityFlipAction;
    public InputActionReference GlideAction;
    public CinemachineCamera PlayerCamera;
    public bool IsSideScroller = true;

    [Header("Movement")]
    public float MaxGroundSpeed = 11f;
    public float MaxAirSpeed = 11f;
    public float GroundAcceleration = 120f;
    public float GroundDeceleration = 150f;
    public float AirAcceleration = 80f;
    public float RotationRate = 25f;
    public Vector3 Gravity = new Vector3(0f, -70f, 0f);

    [Header("Run")]
    public bool UseRun = true;
    public float RunSpeed = 16f;
    public float RunAcceleration = 45f;

    [Header("Jump")]
    public float JumpStrength = 21f;
    public float FallGravityMultiplier = 1.4f;
    public float JumpCutMultiplier = 2.5f;
    public float MaxFallSpeed = 28f;
    public float CoyoteTime = 0.1f;
    public float JumpBufferTime = 0.1f;

    [Header("Wall Jump (Water)")]
    public float WallStickTime = 0.25f;
    public float WallSlideSpeed = 4f;
    public float WallJumpHorizontalSpeed = 12f;
    public float WallJumpVerticalSpeed = 20f;
    public float WallJumpControlLockTime = 0.15f;
    public float WallContactGraceTime = 0.1f;

    [Header("Dash (Fire)")]
    public float DashSpeed = 28f;
    public float DashDuration = 0.15f;
    public float DashCooldown = 0.25f;
    public float DashBreakSpeedBonus = 3f;
    public float DashBreakTimeBonus = 0.045f;
    public float DashMaxExtraTime = 0.6f;
    public float DashMaxSpeed = 40f;

    [Header("Ground Pound (Earth)")]
    public float GroundPoundWindup = 0.12f;
    public float GroundPoundSpeed = 40f;
    public float GroundPoundRadius = 2.5f;
    public float GroundPoundBounceStrength = 12f;
    public float GroundPoundBreakSpeedBonus = 3f;
    public float GroundPoundMaxSpeed = 60f;
    public LayerMask DestructibleLayers = ~0;

    [Header("Glide (Air)")]
    public float GlideFallSpeed = 3f;
    public float GlideBrake = 160f;
    public bool GlideNeedsNewPress = true;

    [Header("Gravity Flip (Water)")]
    public float FlipLaunchSpeed = 10f;
    public float FlipCooldown = 0.15f;

    [Header("Starting Power & Effects")]
    public PowerUpType StartingPower = PowerUpType.None;
    public float EffectFeetHeight = 0.15f;
    [Range(0.5f, 1f)] public float RunTrailSpeedFraction = 0.85f;

    [HideInInspector] public CharacterState CurrentState = CharacterState.Default;
    public PowerUpType CurrentPower { get; private set; } = PowerUpType.None;
    public bool IsGliding { get; private set; }
    public bool IsGravityFlipped => _gravityFlipped;
    public bool LastPadLaunchWasGroundPound { get; private set; }

    public Vector3 BallCenterPosition => _motor.TransientPosition + _motor.TransientRotation * _capsule.center;
    private Vector3 FeetPosition => _motor.TransientPosition + _motor.TransientRotation * Vector3.up * EffectFeetHeight;
    private Vector3 CurrentGravity => _gravityFlipped ? -Gravity : Gravity;

    // Ability flags
    private bool _hasDash;
    private bool _hasDoubleJump;
    private bool _hasGlide;
    private bool _hasGroundPound;
    private bool _hasWallJump;
    private bool _hasGravityFlip;

    // Input & movement state
    private Vector3 _moveInput;
    private Vector3 _lookInput;
    private bool _isRunning;
    private float _facingSign = 1f;

    // Jump & wall jump
    private float _jumpBufferTimer;
    private float _coyoteTimer;
    private bool _jumpConsumed;
    private bool _doubleJumpConsumed;
    private bool _jumpedThisFrame;
    private Vector3 _wallNormal;
    private float _wallContactTimer;
    private float _wallStickTimer;
    private float _wallJumpLockTimer;

    // Dash
    private bool _dashRequested;
    private bool _dashUsed;
    private Vector3 _dashDirection;
    private float _dashTimeRemaining;
    private float _dashSpeedNow;
    private float _dashExtraTime;
    private float _dashCooldownTimer;

    // Ground pound
    private bool _groundPoundRequested;
    private float _groundPoundWindupRemaining;
    private float _slamSpeed;
    private bool _bounceRequested;
    private bool _isBouncing;
    private float _recentSlamTimer;
    private Collider _lastSlamGround;

    // Glide & Gravity Flip
    private bool _glideReady;
    private bool _glideLatched;
    private float _glideSpeedCap;
    private bool _flipRequested;
    private bool _gravityFlipped;
    private bool _flipUsed;
    private bool _justFlipped;
    private float _flipCooldownTimer;

    // External interactions
    private float _padLaunchSpeed;
    private Collider _lastGroundCollider;
    private IceSurface _currentIce;
    private float _airTime;
    private bool _scriptedMotion;

    private KinematicCharacterMotor _motor;
    private CapsuleCollider _capsule;

    private void Awake()
    {
        _motor = GetComponent<KinematicCharacterMotor>();
        _motor.CharacterController = this;
        _capsule = GetComponent<CapsuleCollider>();
    }

    private void Start()
    {
        SetPower(StartingPower);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;

        if (JumpAction != null && JumpAction.action.WasPressedThisFrame())
            _jumpBufferTimer = JumpBufferTime;
        else
            _jumpBufferTimer -= Time.deltaTime;

        if (DashAction != null && DashAction.action.WasPressedThisFrame())
            _dashRequested = true;

        if (GroundPoundAction != null && GroundPoundAction.action.WasPressedThisFrame())
            _groundPoundRequested = true;

        if (GravityFlipAction != null && GravityFlipAction.action.WasPressedThisFrame())
            _flipRequested = true;
    }

    public void BeforeCharacterUpdate(float deltaTime)
    {
        ReadInputs();
        HandleDashInput();
        HandleGroundPoundInput();
        HandleFlipInput();
    }

    private void ReadInputs()
    {
        Vector2 rawMove = MoveAction != null ? MoveAction.action.ReadValue<Vector2>() : Vector2.zero;

        if (IsSideScroller)
        {
            _moveInput = new Vector3(rawMove.x, 0f, 0f);
            if (rawMove.x > 0.05f) _facingSign = 1f;
            else if (rawMove.x < -0.05f) _facingSign = -1f;
        }
        else
        {
            _moveInput = Vector3.ClampMagnitude(new Vector3(rawMove.x, 0f, rawMove.y), 1f);
            if (PlayerCamera != null)
            {
                Vector3 camForward = Vector3.ProjectOnPlane(PlayerCamera.transform.forward, _motor.CharacterUp).normalized;
                if (camForward.sqrMagnitude > 0.001f)
                    _moveInput = Quaternion.LookRotation(camForward, _motor.CharacterUp) * _moveInput;
            }
        }

        _lookInput = _moveInput;
        _isRunning = UseRun && RunAction != null && RunAction.action.IsPressed();
    }

    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        if (_gravityFlipped)
        {
            Vector3 forward = _facingSign >= 0f ? Vector3.right : Vector3.left;
            currentRotation = Quaternion.LookRotation(forward, -Vector3.up);
            return;
        }

        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished || _lookInput == Vector3.zero)
            return;

        Vector3 targetForward = Vector3.Slerp(_motor.CharacterForward, _lookInput, deltaTime * RotationRate);
        currentRotation = Quaternion.LookRotation(targetForward, _motor.CharacterUp);
    }

    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        IsGliding = false;

        if (IsSideScroller)
            currentVelocity.z = 0f;

        switch (CurrentState)
        {
            case CharacterState.Default:
                if (_motor.GroundingStatus.IsStableOnGround)
                    GroundMovement(ref currentVelocity, deltaTime);
                else
                    AirMovement(ref currentVelocity, deltaTime);

                HandleJumping(ref currentVelocity);
                HandleBounce(ref currentVelocity);
                HandlePadLaunch(ref currentVelocity);
                break;

            case CharacterState.Dashing:
                currentVelocity = _dashDirection * _dashSpeedNow;
                break;

            case CharacterState.GroundPound:
                currentVelocity = _groundPoundWindupRemaining > 0f
                    ? Vector3.zero
                    : -_motor.CharacterUp * _slamSpeed;
                break;

            case CharacterState.Dead:
                currentVelocity = Vector3.zero;
                break;

            case CharacterState.Finished:
                if (_scriptedMotion)
                {
                    currentVelocity = Vector3.zero;
                    break;
                }

                Vector3 up = _motor.CharacterUp;
                Vector3 vertical = Vector3.Project(currentVelocity, up);
                Vector3 horizontal = Vector3.MoveTowards(currentVelocity - vertical, Vector3.zero, GroundDeceleration * deltaTime);
                vertical = _motor.GroundingStatus.IsStableOnGround ? Vector3.zero : vertical + CurrentGravity * deltaTime;
                currentVelocity = horizontal + vertical;
                break;
        }
    }

    public void AfterCharacterUpdate(float deltaTime)
    {
        if (IsSideScroller && Mathf.Abs(_motor.TransientPosition.z) > 0.001f)
        {
            Vector3 pos = _motor.TransientPosition;
            pos.z = 0f;
            _motor.SetPosition(pos);
        }

        _dashCooldownTimer -= deltaTime;
        _wallJumpLockTimer -= deltaTime;
        _wallContactTimer -= deltaTime;
        _flipCooldownTimer -= deltaTime;
        _recentSlamTimer -= deltaTime;

        if (_motor.GroundingStatus.IsStableOnGround)
        {
            if (_airTime > 0.15f && CurrentState == CharacterState.Default)
            {
                Sfx.Play(SfxType.Land);
                Vfx.Play(VfxType.Land, FeetPosition, _motor.TransientRotation);
            }
            _airTime = 0f;
        }
        else
        {
            _airTime += deltaTime;
        }

        if (_wallContactTimer > 0f)
            _wallStickTimer -= deltaTime;

        if (CurrentState == CharacterState.Default)
        {
            if (_motor.GroundingStatus.IsStableOnGround && !_jumpedThisFrame && !_justFlipped)
            {
                _jumpConsumed = false;
                _doubleJumpConsumed = false;
                _coyoteTimer = CoyoteTime;
                _isBouncing = false;
                _flipUsed = false;

                if (_dashCooldownTimer <= 0f)
                    _dashUsed = false;
            }
            else
            {
                _coyoteTimer -= deltaTime;
            }
        }
        else if (CurrentState == CharacterState.Dashing)
        {
            _dashTimeRemaining -= deltaTime;
            if (_dashTimeRemaining <= 0f)
            {
                CurrentState = CharacterState.Default;
                Vfx.SetLoop(VfxType.DashTrail, false);
            }
        }
        else if (CurrentState == CharacterState.GroundPound)
        {
            if (_groundPoundWindupRemaining > 0f)
                _groundPoundWindupRemaining -= deltaTime;
        }

        _justFlipped = false;
    }

    private void UpdateGroundSurface()
    {
        Collider ground = _motor.GroundingStatus.GroundCollider;
        if (ground == _lastGroundCollider) return;

        _lastGroundCollider = ground;
        _currentIce = ground != null ? ground.GetComponentInParent<IceSurface>() : null;
    }

    private void GroundMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        float maxSpeed = _isRunning ? RunSpeed : MaxGroundSpeed;
        float pushAccel = _isRunning ? RunAcceleration : GroundAcceleration;
        float stopAccel = GroundDeceleration;

        UpdateGroundSurface();
        if (_currentIce != null)
        {
            pushAccel = Mathf.Min(pushAccel, _currentIce.Acceleration);
            stopAccel = Mathf.Min(stopAccel, _currentIce.Deceleration);
        }

        float accel = _moveInput.sqrMagnitude > 0.01f ? pushAccel : stopAccel;
        currentVelocity = Vector3.MoveTowards(currentVelocity, _moveInput * maxSpeed, accel * deltaTime);

        _glideReady = false;
        _glideLatched = false;
        Vfx.SetLoop(VfxType.GlideStream, false);
        Vfx.SetLoop(VfxType.WallSlide, false);

        bool trailOn = _isRunning && currentVelocity.magnitude >= RunSpeed * RunTrailSpeedFraction;
        Vfx.SetLoop(VfxType.RunTrail, trailOn);
    }

    private void AirMovement(ref Vector3 currentVelocity, float deltaTime)
    {
        Vfx.SetLoop(VfxType.RunTrail, false);

        Vector3 up = _motor.CharacterUp;
        Vector3 vertical = Vector3.Project(currentVelocity, up);
        Vector3 horizontal = currentVelocity - vertical;

        if (_moveInput.sqrMagnitude > 0.01f && _wallJumpLockTimer <= 0f)
        {
            float airMaxSpeed = _glideLatched ? _glideSpeedCap : (_isRunning ? RunSpeed : MaxAirSpeed);
            horizontal = Vector3.MoveTowards(horizontal, _moveInput * airMaxSpeed, AirAcceleration * deltaTime);
        }

        bool falling = Vector3.Dot(vertical, up) < 0f;
        bool jumpHeld = JumpAction != null && JumpAction.action.IsPressed();

        float gravityMultiplier = 1f;
        if (falling)
        {
            gravityMultiplier = FallGravityMultiplier;
            _isBouncing = false;
        }
        else if (!jumpHeld && !_isBouncing)
        {
            gravityMultiplier = JumpCutMultiplier;
        }

        vertical += CurrentGravity * gravityMultiplier * deltaTime;

        // Glide (Air power)
        if (_hasGlide)
        {
            bool ownButton = GlideAction != null;
            bool glideHeld = ownButton ? GlideAction.action.IsPressed() : jumpHeld;

            if (!jumpHeld)
                _glideReady = true;

            float fallSpeed = -Vector3.Dot(vertical, up);
            if (glideHeld && fallSpeed > 0f && (ownButton || _glideReady || !GlideNeedsNewPress))
            {
                IsGliding = true;
                if (!_glideLatched)
                {
                    _glideLatched = true;
                    _glideSpeedCap = _isRunning ? RunSpeed : MaxAirSpeed;
                    Sfx.Play(SfxType.GlideOpen);
                    Vfx.PlayTinted(VfxType.GlideOpen, BallCenterPosition, Quaternion.identity, CurrentPower);
                    Vfx.SetLoop(VfxType.GlideStream, true);
                }

                if (fallSpeed > GlideFallSpeed)
                    vertical = -up * Mathf.MoveTowards(fallSpeed, GlideFallSpeed, GlideBrake * deltaTime);
            }
            else
            {
                _glideLatched = false;
                Vfx.SetLoop(VfxType.GlideStream, false);
            }
        }

        // Wall slide (Water power)
        bool pushingIntoWall = Vector3.Dot(_moveInput, -_wallNormal) > 0.1f;
        bool onWall = _hasWallJump && _wallContactTimer > 0f && pushingIntoWall;
        Vfx.SetLoop(VfxType.WallSlide, onWall && Vector3.Dot(vertical, up) < 0f);

        if (onWall && Vector3.Dot(vertical, up) < 0f)
        {
            float maxWallFall = _wallStickTimer > 0f ? 0f : WallSlideSpeed;
            if (Vector3.Dot(vertical, up) < -maxWallFall)
                vertical = -up * maxWallFall;
        }

        if (Vector3.Dot(vertical, up) < -MaxFallSpeed)
            vertical = -up * MaxFallSpeed;

        currentVelocity = horizontal + vertical;
    }

    private void HandleJumping(ref Vector3 currentVelocity)
    {
        _jumpedThisFrame = false;
        if (_jumpBufferTimer <= 0f) return;

        bool isGrounded = _motor.GroundingStatus.IsStableOnGround;

        if (!_jumpConsumed && _coyoteTimer > 0f)
        {
            ApplyJump(ref currentVelocity);
            Sfx.Play(SfxType.Jump);
            Vfx.Play(VfxType.Jump, FeetPosition, _motor.TransientRotation);
            _jumpConsumed = true;
            _coyoteTimer = 0f;
        }
        else if (_hasWallJump && !isGrounded && _wallContactTimer > 0f)
        {
            _motor.ForceUnground();
            currentVelocity = (_wallNormal * WallJumpHorizontalSpeed) + (_motor.CharacterUp * WallJumpVerticalSpeed);
            _wallJumpLockTimer = WallJumpControlLockTime;
            _wallContactTimer = 0f;
            _jumpedThisFrame = true;
            _jumpBufferTimer = 0f;
            Sfx.Play(SfxType.WallJump);
            Vfx.PlayTinted(VfxType.WallJump, BallCenterPosition - _wallNormal * 0.5f, Quaternion.identity, CurrentPower);
        }
        else if (_hasDoubleJump && !_doubleJumpConsumed && _coyoteTimer <= 0f)
        {
            ApplyJump(ref currentVelocity);
            Sfx.Play(SfxType.DoubleJump);
            Vfx.PlayTinted(VfxType.DoubleJump, FeetPosition, _motor.TransientRotation, CurrentPower);
            _doubleJumpConsumed = true;
        }
    }

    private void ApplyJump(ref Vector3 currentVelocity)
    {
        _motor.ForceUnground();
        currentVelocity += (_motor.CharacterUp * JumpStrength) - Vector3.Project(currentVelocity, _motor.CharacterUp);
        _jumpedThisFrame = true;
        _jumpBufferTimer = 0f;
    }

    private void HandleDashInput()
    {
        if (!_dashRequested) return;
        _dashRequested = false;

        if (!_hasDash || CurrentState != CharacterState.Default || _dashUsed || _dashCooldownTimer > 0f)
            return;

        _dashDirection = _moveInput.sqrMagnitude > 0.01f
            ? _moveInput.normalized
            : new Vector3(_facingSign, 0f, 0f);

        _dashSpeedNow = DashSpeed;
        _dashExtraTime = 0f;
        _dashTimeRemaining = DashDuration;
        _dashCooldownTimer = DashCooldown;
        _dashUsed = true;
        CurrentState = CharacterState.Dashing;

        _motor.ForceUnground();
        Sfx.Play(SfxType.Dash);
        Vfx.PlayTinted(VfxType.DashStart, BallCenterPosition, Quaternion.LookRotation(_dashDirection), CurrentPower);
        Vfx.SetLoop(VfxType.DashTrail, true);
    }

    private void HandleGroundPoundInput()
    {
        if (!_groundPoundRequested) return;
        _groundPoundRequested = false;

        if (!_hasGroundPound || CurrentState != CharacterState.Default || _motor.GroundingStatus.IsStableOnGround)
            return;

        _groundPoundWindupRemaining = GroundPoundWindup;
        _slamSpeed = GroundPoundSpeed;
        CurrentState = CharacterState.GroundPound;
        Sfx.Play(SfxType.GroundPoundStart);
    }

    private void HandleFlipInput()
    {
        if (!_flipRequested) return;
        _flipRequested = false;

        if (!_hasGravityFlip || _flipUsed || _flipCooldownTimer > 0f) return;
        if (CurrentState != CharacterState.Default) return;

        _gravityFlipped = !_gravityFlipped;
        _flipUsed = true;
        _justFlipped = true;
        _flipCooldownTimer = FlipCooldown;

        _motor.ForceUnground();
        _motor.BaseVelocity = new Vector3(_motor.BaseVelocity.x, (_gravityFlipped ? 1f : -1f) * FlipLaunchSpeed, 0f);
        Sfx.Play(SfxType.GravityFlip);
        Vfx.PlayTinted(VfxType.GravityFlip, BallCenterPosition, Quaternion.identity, CurrentPower);
    }

    private void HandleBounce(ref Vector3 currentVelocity)
    {
        if (!_bounceRequested) return;
        _bounceRequested = false;
        if (_jumpedThisFrame) return;

        _motor.ForceUnground();
        currentVelocity += (_motor.CharacterUp * GroundPoundBounceStrength) - Vector3.Project(currentVelocity, _motor.CharacterUp);
        _isBouncing = true;
        _jumpConsumed = true;
        _coyoteTimer = 0f;
        _jumpedThisFrame = true;
    }

    private void HandlePadLaunch(ref Vector3 currentVelocity)
    {
        if (_padLaunchSpeed <= 0f) return;

        float speed = _padLaunchSpeed;
        _padLaunchSpeed = 0f;

        _motor.ForceUnground();
        currentVelocity += (_motor.CharacterUp * speed) - Vector3.Project(currentVelocity, _motor.CharacterUp);
        _isBouncing = true;
        _jumpConsumed = true;
        _doubleJumpConsumed = false;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _wallContactTimer = 0f;
        _jumpedThisFrame = true;
    }

    // ------------------------------------------------------------------
    // PUBLIC GAMEPLAY API
    // ------------------------------------------------------------------
    public void SetPower(PowerUpType power)
    {
        CurrentPower = power;
        _hasDash = power == PowerUpType.Fire;
        _hasDoubleJump = power == PowerUpType.Air;
        _hasGlide = power == PowerUpType.Air;
        _hasGroundPound = power == PowerUpType.Earth;
        _hasWallJump = power == PowerUpType.Water;
        _hasGravityFlip = power == PowerUpType.Water;

        if (!_hasGravityFlip && _gravityFlipped)
            _gravityFlipped = false;

        Vfx.SetAmbient(power);
    }

    public bool HasAbilityOf(PowerUpType power) => CurrentPower == power;

    public bool LaunchFromPad(float strength, float groundPoundStrength)
    {
        if (CurrentState != CharacterState.Default && CurrentState != CharacterState.GroundPound)
            return false;

        bool slamming = CurrentState == CharacterState.GroundPound && _groundPoundWindupRemaining <= 0f;
        if (CurrentState == CharacterState.GroundPound && !slamming)
            return false;

        if (slamming)
        {
            GroundPoundImpact();
            CurrentState = CharacterState.Default;
        }
        else if (_recentSlamTimer > 0f)
        {
            slamming = true;
        }

        LastPadLaunchWasGroundPound = slamming;
        _padLaunchSpeed = slamming ? groundPoundStrength : strength;
        _recentSlamTimer = 0f;
        return true;
    }

    public void Die()
    {
        if (CurrentState == CharacterState.Dead || CurrentState == CharacterState.Finished) return;

        CurrentState = CharacterState.Dead;
        _gravityFlipped = false;
        Vfx.StopAllLoops();
        Sfx.Play(SfxType.Death);
        Vfx.Play(VfxType.Death, BallCenterPosition, Quaternion.identity);
    }

    public void Respawn(Vector3 spawnPosition, PowerUpType power)
    {
        CurrentState = CharacterState.Default;
        _scriptedMotion = false;
        _gravityFlipped = false;
        _dashUsed = false;
        _doubleJumpConsumed = false;
        _jumpConsumed = false;
        _flipUsed = false;
        _padLaunchSpeed = 0f;
        _bounceRequested = false;

        SetPower(power);
        _motor.SetPositionAndRotation(spawnPosition, Quaternion.identity);
        _motor.BaseVelocity = Vector3.zero;
        Vfx.Play(VfxType.Respawn, BallCenterPosition, Quaternion.identity);
    }

    public void FinishLevel()
    {
        CurrentState = CharacterState.Finished;
        Vfx.StopAllLoops();
    }

    public void BeginScriptedExit()
    {
        CurrentState = CharacterState.Finished;
        _scriptedMotion = true;
        _motor.BaseVelocity = Vector3.zero;
    }

    public void MoveBallCenterTo(Vector3 worldCenter)
    {
        Vector3 pivotToCenter = BallCenterPosition - _motor.TransientPosition;
        _motor.SetPosition(worldCenter - pivotToCenter);
    }

    // ------------------------------------------------------------------
    // KCC COLLISION CALLBACKS
    // ------------------------------------------------------------------
    public void PostGroundingUpdate(float deltaTime)
    {
        if (_motor.GroundingStatus.IsStableOnGround)
        {
            _doubleJumpConsumed = false;

            if (CurrentState == CharacterState.GroundPound)
            {
                GroundPoundImpact();
                if (_lastSlamGround != null && _lastSlamGround.GetComponentInParent<DestructibleObject>()?.IsBroken == true)
                {
                    _lastSlamGround = null;
                    _motor.ForceUnground();
                    return;
                }

                CurrentState = CharacterState.Default;
                _bounceRequested = true;
                _recentSlamTimer = 0.15f;
            }
        }
    }

    private void GroundPoundImpact()
    {
        Sfx.Play(SfxType.GroundPoundImpact);
        Vfx.PlayTinted(VfxType.GroundPoundImpact, FeetPosition, _motor.TransientRotation, PowerUpType.Earth);

        Collider[] hits = Physics.OverlapSphere(FeetPosition, GroundPoundRadius, DestructibleLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            DestructibleObject destructible = hits[i].GetComponentInParent<DestructibleObject>();
            if (destructible != null && !destructible.IsBroken)
            {
                destructible.TakeHit(HitSource.GroundPound, -_motor.CharacterUp);
                if (destructible.IsBroken)
                    _slamSpeed = Mathf.Min(_slamSpeed + GroundPoundBreakSpeedBonus, GroundPoundMaxSpeed);
            }
        }
    }

    public bool IsColliderValidForCollisions(Collider coll)
    {
        if (coll.isTrigger) return false;
        if (_lastSlamGround != null && coll == _lastSlamGround) return false;
        return true;
    }

    public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
    {
        if (CurrentState == CharacterState.GroundPound && _groundPoundWindupRemaining <= 0f)
        {
            DestructibleObject destructible = hitCollider.GetComponentInParent<DestructibleObject>();
            if (destructible != null)
            {
                destructible.TakeHit(HitSource.GroundPound, -_motor.CharacterUp);
                if (destructible.IsBroken)
                {
                    _lastSlamGround = hitCollider;
                    _slamSpeed = Mathf.Min(_slamSpeed + GroundPoundBreakSpeedBonus, GroundPoundMaxSpeed);
                }
            }
        }
    }

    public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
    {
        if (CurrentState == CharacterState.Dashing)
        {
            DestructibleObject destructible = hitCollider.GetComponentInParent<DestructibleObject>();
            if (destructible != null)
            {
                destructible.TakeHit(HitSource.Dash, _dashDirection);
                if (destructible.IsBroken)
                {
                    _dashSpeedNow = Mathf.Min(_dashSpeedNow + DashBreakSpeedBonus, DashMaxSpeed);
                    float added = Mathf.Min(DashBreakTimeBonus, DashMaxExtraTime - _dashExtraTime);
                    _dashExtraTime += added;
                    _dashTimeRemaining += added;
                    return;
                }
            }

            if (Vector3.Dot(hitNormal, -_dashDirection) > 0.5f)
            {
                CurrentState = CharacterState.Default;
                Vfx.SetLoop(VfxType.DashTrail, false);
            }
        }

        // Wall contact detection for Water wall jump
        if (Mathf.Abs(Vector3.Dot(hitNormal, _motor.CharacterUp)) < 0.25f)
        {
            _wallNormal = Vector3.ProjectOnPlane(hitNormal, _motor.CharacterUp).normalized;
            if (_wallContactTimer <= 0f)
                _wallStickTimer = WallStickTime;
            _wallContactTimer = WallContactGraceTime;
        }

        // Ceiling bump
        if (Vector3.Dot(hitNormal, -_motor.CharacterUp) > 0.5f && Vector3.Dot(_motor.BaseVelocity, _motor.CharacterUp) > 0f)
        {
            _motor.BaseVelocity -= Vector3.Project(_motor.BaseVelocity, _motor.CharacterUp);
        }
    }

    public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, Vector3 atCharacterPosition, Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport) { }
    public void OnDiscreteCollisionDetected(Collider hitCollider) { }
}