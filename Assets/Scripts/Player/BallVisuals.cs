using KinematicCharacterController;
using UnityEngine;
using UnityEngine.Serialization;

// Makes the sphere LOOK like it rolls, shows the BASE SKIN, and MORPHS into an element's skin while a move lasts.
//
// The physics are still done by the Kinematic Character Motor (a capsule that slides).
// This script only rotates and colors the VISUAL sphere, so it never touches the collision.
//
// The two looks:
//   BASE SKIN    = the gold Base Spark or the equipped shop skin, the dark Aether, or the element of the last NEW gate.
//   ELEMENT SKIN = worn while a move lasts (dash, ground pound, glide, double jump, wall jump, gravity flip).
//                  "Style" chooses how: Full Swap (the ball changes completely) or Shell (a sphere over the base).
//   EARTH CHARGE = after slamming an Orb_Earth the ball wears the Earth skin and PULSES (it's unstable) until the
//                  charge is used or lost. The pulse speeds up as the time runs out.
// (The small dots that circle the ball while it holds an orb are drawn by HeldOrbDots.)
//
// Put it on the same object as CC_ELEMENTO.
public class BallVisuals : MonoBehaviour
{
    // ------------------------------------------------------------------
    // REFERENCES
    // ------------------------------------------------------------------
    public CC_ELEMENTO Player;

    // The sphere mesh. It must be a CHILD of the character and have NO collider on it.
    public Transform BallMesh;
    public Renderer BallRenderer;

    // ------------------------------------------------------------------
    // ROLLING SETTINGS
    // ------------------------------------------------------------------
    // Radius of the sphere mesh (a Unity sphere with scale 1 has a radius of 0.5)
    public float BallRadius = 0.5f;

    // 1 = the texture exactly follows the ground. Higher = spins faster (cartoon feel)
    public float RollSpeedMultiplier = 1f;

    [Tooltip("ON: a platform that carries the ball does not make it roll, only the ball's own movement does. OFF: the ball rolls with any movement (the old look).")]
    public bool IgnorePlatformMovement = true;

    // ------------------------------------------------------------------
    // MATERIALS (one per power)
    // ------------------------------------------------------------------
    public Material NoPowerMaterial;
    // (FormerlySerializedAs keeps the materials you already assigned in the Inspector)
    [FormerlySerializedAs("DashMaterial")] public Material FireMaterial;
    [FormerlySerializedAs("DoubleJumpMaterial")] public Material AirMaterial;
    [FormerlySerializedAs("GroundPoundMaterial")] public Material EarthMaterial;
    [FormerlySerializedAs("WallJumpMaterial")] public Material WaterMaterial;
    public Material AetherMaterial;

    [Header("Shop skins")]
    // The SkinCatalog asset. The skin bought and equipped in the hub shop replaces the stock ball
    // (No Power Material). Element and Aether looks never change. Leave empty = no shop skins.
    public SkinCatalog Skins;

    // ------------------------------------------------------------------
    // MORPH (the element skin during a move)
    // ------------------------------------------------------------------
    public enum MorphStyle
    {
        FullSwap,   // the ball itself changes into the element skin (only one skin visible)
        Shell       // the old look: a see-through element sphere grows over the base skin
    }

    [Header("Morph")]
    public MorphStyle Style = MorphStyle.FullSwap;

    // Only used by the Shell style: a sphere child of the Ball Mesh (no collider).
    public Renderer MorphShell;

    // Size of the shell compared to the ball (1.03 = 3 percent bigger, so it never flickers with the ball)
    public float ShellScale = 1.03f;

    // Shell style: seconds to grow in, and to shrink out.
    // Full Swap style: Morph In Time is not used, Morph Out Time = how long the skin stays after the move ends.
    public float MorphInTime = 0.10f;
    public float MorphOutTime = 0.28f;

    [Header("Switch flash (a small pop of the ball)")]
    // 0.15 = the ball swells 15 percent for a split second when the skin switches. 0 = no pop.
    public float PopAmount = 0.15f;
    public float PopTime = 0.12f;

    // ------------------------------------------------------------------
    // EARTH CHARGE PULSE: the ball pulses while it holds the Earth charge (from slamming an Orb_Earth)
    // ------------------------------------------------------------------
    [Header("Earth charge pulse")]
    [Tooltip("How much the ball grows and shrinks (0.12 = 12 percent). 0 = no pulse.")]
    public float PulseAmount = 0.12f;

    [Tooltip("Pulses per second when the charge is fresh (about 2 = calm, 4 = urgent)")]
    public float PulseSpeed = 3f;

    [Tooltip("Pulses per second at the very end of the charge (the pulse speeds up toward this)")]
    public float PulseSpeedEnd = 9f;

    [Tooltip("ON: the ball wears the Earth skin while it holds the charge (it goes back right after the bounce).")]
    public bool EarthSkinWhileCharged = true;

    // ------------------------------------------------------------------
    // GLIDE LOOK
    // ------------------------------------------------------------------
    [Header("Glide")]
    // The generated sail (GlideSail on an empty child of the character). It unfolds while gliding and
    // takes the colour of the skin the ball wears. Built by GameObject > Elemento > Player > Glide Sail.
    public GlideSail Sail;

    // OLD: a simple object (the dome) shown while gliding. Leave empty once the Sail is used.
    public GameObject ParachuteVisual;

    // ------------------------------------------------------------------
    // PRIVATE VARIABLES
    // ------------------------------------------------------------------
    private Vector3 _lastPosition;
    private Quaternion _rollRotation;
    private KinematicCharacterMotor _motor;
    private Rigidbody _ridden;              // the moving platform that carries the ball (null = none)
    private Vector3 _lastRiddenPosition;
    private PowerUpType _shownPower;
    private bool _wasDead;
    private Vector3 _baseScale;
    private Vector3 _basePosition;

    // morph
    private Transform _shellTransform;
    private PowerUpType _shellElement = PowerUpType.None;   // None = no shell material chosen yet
    private float _shellAmount;                             // 0 = hidden, 1 = fully shown
    private PowerUpType _pulseElement = PowerUpType.None;   // a short move (double jump, wall jump, flip)
    private float _pulseTimer;
    private float _popTimer;
    private float _pulsePhase;   // added up each frame, so a pulse that speeds up never jumps

    // full swap
    private PowerUpType _swapElement = PowerUpType.None;    // None = wearing the base skin
    private float _swapHold;

    // void of the hub (see FADE at the end of the file). Levels never use it.
    private static readonly int DissolveId = Shader.PropertyToID("_BallDissolve");
    private static readonly int DissolvePlaceId = Shader.PropertyToID("_BallDissolvePlace");
    private static readonly int DissolveEdgeId = Shader.PropertyToID("_BallDissolveEdge");

    private bool _fading;
    private bool _fadeShrinks;      // this skin cannot dissolve: it shrinks instead
    private bool _fadeReforming;
    private float _fadeAmount;      // 0 = whole, 1 = gone
    private Vector3 _fadeOffset;    // the drawn ball sinks, the character does not move
    private float _fadeStartSize;   // the pop or the pulse it had when the fade started
    private float _fadeTime;

    // Shader globals survive "Enter Play Mode without domain reload": always start with a whole ball
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDissolve()
    {
        Shader.SetGlobalFloat(DissolveId, 0f);
    }

    private void OnEnable()
    {
        if (Player != null)
            Player.MoveStarted += OnMoveStarted;
    }

    private void OnDisable()
    {
        if (Player != null)
            Player.MoveStarted -= OnMoveStarted;

        EndFade();
    }

    private void Start()
    {
        _motor = Player.GetComponent<KinematicCharacterMotor>();
        _lastPosition = transform.position;
        _rollRotation = BallMesh.rotation;
        _baseScale = BallMesh.localScale;
        _basePosition = BallMesh.localPosition;

        if (MorphShell != null)
        {
            _shellTransform = MorphShell.transform;
            MorphShell.enabled = false;
        }

        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
    }

    // Called by the shop when another skin is equipped, so the ball changes right away
    public void RefreshSkin()
    {
        _swapElement = PowerUpType.None;
        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
        StartPop();
    }

    // a short move wants the morph for a moment
    private void OnMoveStarted(PowerUpType element, float seconds)
    {
        _pulseElement = element;
        _pulseTimer = seconds;
    }

    // LateUpdate runs after the motor moved the character, so we use the final position
    private void LateUpdate()
    {
        if (_fading)
        {
            UpdateFade();
            return;
        }

        // dead = the ball is hidden (the respawn is instant, so there is nothing to wait for)
        if (Player.CurrentState == CharacterState.Dead)
        {
            if (BallRenderer.enabled)
                BallRenderer.enabled = false;

            HideShellNow();

            if (ParachuteVisual != null && ParachuteVisual.activeSelf)
                ParachuteVisual.SetActive(false);

            if (Sail != null)
                Sail.HideNow();

            _wasDead = true;
            return;
        }

        // we just respawned: show the ball again, and the teleport must not count as rolling
        if (_wasDead)
        {
            _wasDead = false;
            BallRenderer.enabled = true;
            ComeBack();
            return;
        }

        UpdateRolling();

        if (Style == MorphStyle.FullSwap)
        {
            UpdateFullSwap();
        }
        else
        {
            UpdateMaterial();
            UpdateMorph();
        }
        UpdateParachute();
        UpdateScale();
    }

    private void ComeBack()
    {
        _lastPosition = transform.position;
        _ridden = null;

        // the checkpoint skin comes back (no pop: it is not a "switch")
        _pulseTimer = 0f;
        _popTimer = 0f;
        _swapElement = PowerUpType.None;
        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
    }

    // ------------------------------------------------------------------
    // SCALE: charge heartbeat + the small pop of a switch (only the visual sphere, never the collision)
    // ------------------------------------------------------------------
    private void UpdateScale()
    {
        float factor = 1f;

        // a heartbeat while the ball holds the Earth charge, faster and faster as the time runs out
        if (PulseAmount > 0f && Player.HasAftershock)
        {
            float left = Player.AftershockLeft01;               // 1 = fresh, 0 = about to be lost
            float speed = Mathf.Lerp(PulseSpeedEnd, PulseSpeed, left * left);
            _pulsePhase += speed * Time.deltaTime;

            // 0..1, like a heartbeat
            float wave = Mathf.Abs(Mathf.Sin(_pulsePhase * Mathf.PI));
            factor += PulseAmount * wave;
        }
        else
        {
            _pulsePhase = 0f;
        }

        // the switch flash: starts big, shrinks back fast
        if (_popTimer > 0f)
        {
            _popTimer -= Time.deltaTime;
            float k = Mathf.Clamp01(_popTimer / Mathf.Max(PopTime, 0.01f));
            factor += PopAmount * k * k;
        }

        Vector3 scale = _baseScale * factor;
        if (BallMesh.localScale != scale)
        {
            BallMesh.localScale = scale;

            // 2.5D levels: the ball grows UP from the floor, not from its middle, so a pop never pushes it into the floor
            if (Player.IsSideScroller)
                BallMesh.localPosition = _basePosition + Vector3.up * (BallRadius * (factor - 1f));
        }
    }

    // A small pop of the ball, also played by HeldOrbDots when a dot goes into the ball
    public void Pop()
    {
        StartPop();
    }

    private void StartPop()
    {
        if (PopAmount > 0f)
            _popTimer = PopTime;
    }

    // the glide look: open the sail (and/or show the old parachute) only while the character glides
    private void UpdateParachute()
    {
        bool gliding = Player.IsGliding;

        if (Sail != null)
        {
            // the sail follows the skin you SEE: the shell when the Shell style shows one, otherwise the ball
            Material skin = (MorphShell != null && MorphShell.enabled) ? MorphShell.sharedMaterial : BallRenderer.sharedMaterial;
            Sail.SetSkin(skin);
            Sail.SetOpen(gliding);
        }

        if (ParachuteVisual != null && ParachuteVisual.activeSelf != gliding)
            ParachuteVisual.SetActive(gliding);
    }

    // ------------------------------------------------------------------
    // ROLLING
    // ------------------------------------------------------------------
    private void UpdateRolling()
    {
        // how far did we move since last frame?
        Vector3 moved = transform.position - _lastPosition;
        _lastPosition = transform.position;

        // how much of that was only the platform carrying us? (read every frame, so it never goes out of date)
        Vector3 carried = PlatformMovement();

        // a teleport (respawn) is not a roll
        if (moved.magnitude > 5f) return;

        // standing still on a moving platform = no roll. Running on it = rolls at the speed of the run.
        if (IgnorePlatformMovement)
            moved -= carried;

        // only the movement along the ground makes the ball roll (jumping up/down doesn't)
        // the character's own up (it is upside down while the gravity is flipped, so the ball rolls the right way)
        Vector3 up = transform.up;
        Vector3 flatMove = Vector3.ProjectOnPlane(moved, up);
        float distance = flatMove.magnitude;

        if (distance > 0.0001f)
        {
            // A ball turns by (distance / radius) radians. That is exactly why it looks like it
            // rolls without slipping.
            float angle = (distance / BallRadius) * Mathf.Rad2Deg * RollSpeedMultiplier;

            // The ball turns around the axis that is perpendicular to the move direction and up.
            // Moving right (+X) gives the axis -Z, so the top of the ball goes forward.
            Vector3 rollAxis = Vector3.Cross(up, flatMove.normalized);

            // add this small turn on top of the rotation we already have (world space)
            _rollRotation = Quaternion.AngleAxis(angle, rollAxis) * _rollRotation;
        }

        // We set the WORLD rotation so the character's own turning (UpdateRotation) doesn't spin the ball
        BallMesh.rotation = _rollRotation;
    }

    // How far the platform under the ball moved since the last frame (zero when there is none).
    // Works for everything that carries the ball with a PhysicsMover (moving platforms, elevators, ship platforms).
    private Vector3 PlatformMovement()
    {
        Rigidbody body = _motor != null ? _motor.AttachedRigidbody : null;

        if (body == null)
        {
            _ridden = null;
            return Vector3.zero;
        }

        Vector3 position = body.transform.position;

        // we just landed on it: start measuring from here
        Vector3 movement = body == _ridden ? position - _lastRiddenPosition : Vector3.zero;

        _ridden = body;
        _lastRiddenPosition = position;
        return movement;
    }

    // ------------------------------------------------------------------
    // BASE SKIN (changes only when a NEW gate is crossed, or at a respawn)
    // ------------------------------------------------------------------
    private void UpdateMaterial()
    {
        // only change the material when the power changed
        if (Player.CurrentPower == _shownPower) return;

        _shownPower = Player.CurrentPower;
        ApplyMaterial(_shownPower);
        StartPop();
    }

    private void ApplyMaterial(PowerUpType power)
    {
        Material material = GetMaterial(power);

        if (material != null)
            BallRenderer.sharedMaterial = material;   // we never edit it, so no copy is needed
    }

    private Material GetMaterial(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.Fire: return FireMaterial;
            case PowerUpType.Air: return AirMaterial;
            case PowerUpType.Earth: return EarthMaterial;
            case PowerUpType.Water: return WaterMaterial;
            case PowerUpType.Aether: return AetherMaterial;
            default:
                Material skin = Skins != null ? Skins.EquippedMaterial : null;
                return skin != null ? skin : NoPowerMaterial;
        }
    }

    // ------------------------------------------------------------------
    // FULL SWAP: the ball wears ONE skin at a time (base skin, or the element of the move)
    // ------------------------------------------------------------------
    private void UpdateFullSwap()
    {
        // the style may have just been changed in the Inspector during Play
        if (_shellAmount > 0f)
            HideShellNow();

        PowerUpType move = CurrentMoveElement();

        if (move == Player.CurrentPower)
        {
            _swapElement = PowerUpType.None;   // the base skin already is this element
        }
        else if (move != PowerUpType.None)
        {
            _swapElement = move;
            _swapHold = MorphOutTime;
        }
        else if (_swapElement != PowerUpType.None)
        {
            // the move is over: keep the skin a moment, so even a short dash can be seen
            _swapHold -= Time.deltaTime;
            if (_swapHold <= 0f)
                _swapElement = PowerUpType.None;
        }

        PowerUpType wanted = _swapElement != PowerUpType.None ? _swapElement : Player.CurrentPower;
        if (wanted == _shownPower) return;

        _shownPower = wanted;
        ApplyMaterial(wanted);
        StartPop();   // the pop hides the cut between the two skins
    }

    // ------------------------------------------------------------------
    // MORPH
    // ------------------------------------------------------------------
    // Which element is the ball using RIGHT NOW? None = just the base skin.
    private PowerUpType CurrentMoveElement()
    {
        // the long moves are read from the character, so the skin lasts exactly as long as the move
        if (Player.CurrentState == CharacterState.Dashing) return PowerUpType.Fire;
        if (Player.CurrentState == CharacterState.GroundPound) return PowerUpType.Earth;
        if (Player.IsGliding) return PowerUpType.Air;

        // the short moves last a fixed time
        if (_pulseTimer > 0f)
        {
            _pulseTimer -= Time.deltaTime;
            return _pulseElement;
        }

        // holding the Earth charge: the ball stays in its Earth skin until it's used or lost
        if (EarthSkinWhileCharged && Player.HasAftershock) return PowerUpType.Earth;

        return PowerUpType.None;
    }

    private void UpdateMorph()
    {
        if (_shellTransform == null) return;

        PowerUpType wanted = CurrentMoveElement();

        // the ball already wears this element as its base skin: nothing to show
        if (wanted == Player.CurrentPower)
            wanted = PowerUpType.None;

        if (wanted != PowerUpType.None)
        {
            // a new element takes the shell (if another one was showing, it is swapped on the spot)
            if (wanted != _shellElement)
            {
                Material material = GetMaterial(wanted);
                if (material == null) return;

                bool wasHidden = _shellAmount <= 0f;

                MorphShell.sharedMaterial = material;
                _shellElement = wanted;

                // the flash cue only when the shell appears (not when it just changes color)
                if (wasHidden)
                    StartPop();
            }

            _shellAmount = Mathf.MoveTowards(_shellAmount, 1f, Time.deltaTime / Mathf.Max(MorphInTime, 0.01f));
        }
        else
        {
            _shellAmount = Mathf.MoveTowards(_shellAmount, 0f, Time.deltaTime / Mathf.Max(MorphOutTime, 0.01f));
        }

        if (_shellAmount <= 0f)
        {
            if (MorphShell.enabled)
                MorphShell.enabled = false;
            _shellElement = PowerUpType.None;
            return;
        }

        if (!MorphShell.enabled)
            MorphShell.enabled = true;

        // it grows from the core (smooth start and end)
        float eased = _shellAmount * _shellAmount * (3f - 2f * _shellAmount);
        _shellTransform.localScale = Vector3.one * (ShellScale * eased);
    }

    private void HideShellNow()
    {
        _shellAmount = 0f;
        _shellElement = PowerUpType.None;
        _pulseTimer = 0f;

        if (MorphShell != null && MorphShell.enabled)
            MorphShell.enabled = false;
    }

    // ------------------------------------------------------------------
    // FADE (only HubVoidFade calls these): the ball stays visible while the character is dead, and dissolves.
    // Everything is on the drawn sphere: the character and its collision never move.
    // ------------------------------------------------------------------
    // the middle of the drawn ball (world), with the sinking
    public Vector3 DrawnCenter => BallMesh.position;

    // shrinks = this skin cannot take the dissolve, it shrinks softly instead. edge = 0 with Flashes OFF.
    public void BeginFade(bool shrinks, float edge)
    {
        _fading = true;
        _fadeShrinks = shrinks;
        _fadeReforming = false;
        _fadeAmount = 0f;
        _fadeOffset = Vector3.zero;
        _fadeTime = 0f;
        _fadeStartSize = BallMesh.localScale.x / Mathf.Max(_baseScale.x, 0.0001f);
        Shader.SetGlobalFloat(DissolveEdgeId, edge);
        HideShellNow();
    }

    public void SetFade(float amount, Vector3 worldOffset)
    {
        _fadeAmount = Mathf.Clamp01(amount);
        _fadeOffset = worldOffset;
    }

    // the character is back at its return point: its own skin again, and now the cells close
    public void FadeComeBack(bool shrinks)
    {
        _fadeShrinks = shrinks;
        _fadeReforming = true;
        _fadeStartSize = 1f;
        ComeBack();
    }

    // the skin the ball wears now, and the one it comes back with
    public Material WornMaterial => BallRenderer.sharedMaterial;
    public Material ReturnMaterial => GetMaterial(Player.CurrentPower);

    // the ball is whole again, exactly as before the fade. Safe to call at any time.
    public void EndFade()
    {
        if (!_fading) return;
        _fading = false;
        _wasDead = false;

        Shader.SetGlobalFloat(DissolveId, 0f);

        if (BallMesh != null)
        {
            BallMesh.localPosition = _basePosition;
            BallMesh.localScale = _baseScale;
        }

        // still dead = the normal rules hide the ball until the respawn
        if (BallRenderer != null) BallRenderer.enabled = true;
        _lastPosition = transform.position;
    }

    private void UpdateFade()
    {
        _fadeTime += Time.deltaTime;

        // after the return the player can already roll while the last cells close
        if (Player.CurrentState != CharacterState.Dead) UpdateRolling();
        else _lastPosition = transform.position;

        // the sail folds by itself
        if (Sail != null) Sail.SetOpen(false);
        if (ParachuteVisual != null && ParachuteVisual.activeSelf) ParachuteVisual.SetActive(false);

        // a pulse or a pop ends softly
        float size = Mathf.Lerp(_fadeStartSize, 1f, Mathf.Clamp01(_fadeTime / 0.15f));
        if (_fadeShrinks) size *= Mathf.SmoothStep(0f, 1f, 1f - _fadeAmount);

        BallMesh.localScale = _baseScale * size;
        BallMesh.localPosition = _basePosition;
        BallMesh.position += _fadeOffset;

        bool visible = _fadeAmount < 1f;
        if (BallRenderer.enabled != visible) BallRenderer.enabled = visible;

        // from the bottom up, both ways: the bottom goes first, and it comes back first
        float side = transform.up.y >= 0f ? 1f : -1f;
        if (_fadeReforming) side = -side;

        Vector3 center = BallMesh.position;
        Shader.SetGlobalVector(DissolvePlaceId, new Vector4(center.x, center.y, center.z, side));
        Shader.SetGlobalFloat(DissolveId, _fadeShrinks ? 0f : _fadeAmount);
    }
}