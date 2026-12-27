using UnityEngine;

// ONE script for every launch pad: the yellow BOUNCE PAD and the EARTH hover pad (Orb_Earth).
//
// Pick the "Mode" in the Inspector:
//   - Spring   : ANY touch launches the ball (LaunchStrength). A ground pound gives the big launch
//                (GroundPoundLaunchStrength). This is the old BouncePad.
//   - SlamOnly : the pad is a platform you can stand on. ONLY a ground pound launches you
//                (GroundPoundLaunchStrength). This is the old EarthHoverPad.
//
// "Break On Slam" (works in both modes): a ground pound shatters the pad (colliders and meshes are
// hidden), it comes back after ReturnDelay seconds, and a death always puts it back.
//
// "Gives Aftershock" (Orb_Earth): slamming the pad ALSO gives the ball an Earth charge for "Aftershock Time"
// seconds. The ball pulses in its Earth skin with a small Earth dot circling it; its next ground pound on normal
// ground launches it like this pad did. It survives landing, but the timer runs out (the dot ghosts out).
//
// "Resets Powers": every launch counts as a landing, so the ball can dash (and double jump, glide, flip) ONCE again
// after each bounce. Untick it on a pad where the player must arrive with a spent dash.
//
// "Cuts Dash" (Spring only): a dash that hits the pad stops there and the ball bounces right away.
// A boost (dash ring, Dash Hold barrel) is not cut, but if it ends on the pad the ball still bounces.
//
// DIAGONAL LAUNCH: tick "Launch Along Pad Up" and ROTATE the pad (Z rotation, e.g. 30 or -45):
// the ball is thrown along the pad's green arrow (its up), not straight up. The cyan gizmo shows the arc.
//
// Height of a straight-up launch = strength x strength / (2 x 70): 26 is about 4.8 units, 40 about 11.4.
// (A normal full jump is about 3.15 units.)
//
// SETUP:
//   - this script goes on the object that has the TRIGGER collider ("Is Trigger" checked), on the TOP
//     side of the pad (Unity sends the trigger events to that object)
//   - the solid collider the ball stands on stays a normal collider
//   - Break Root: the object hidden when the pad breaks (empty = this object and its children).
//     On the yellow BouncePad prefab the script is on the LaunchTrigger child, so drag the BouncePad root here.
public class BouncePad : MonoBehaviour, IResettable
{
    public enum PadMode { Spring, SlamOnly }

    [Header("Behaviour")]
    [Tooltip("Spring = any touch launches (ground pound = bigger). SlamOnly = only a ground pound launches, otherwise it's a platform.")]
    public PadMode Mode = PadMode.Spring;

    [Tooltip("Normal launch (Spring mode only). 26 = about 4.8 units high.")]
    public float LaunchStrength = 26f;

    [Tooltip("Launch after a ground pound onto the pad (both modes). 40 = about 11.4 units high.")]
    public float GroundPoundLaunchStrength = 40f;

    [Tooltip("ON: a launch counts as touching the ground: dash, double jump, glide and gravity flip are ready again, once each. "
             + "Extras held from Fire / Air / Water orbs are lost, like on a landing. OFF: only the double jump comes back.")]
    public bool ResetsPowers = true;

    [Tooltip("Spring mode only. ON: a dash that hits the pad stops and the ball bounces right away. "
             + "OFF: the dash goes on, and the ball bounces only if the dash ends on the pad.")]
    public bool CutsDash = true;

    [Header("Direction")]
    [Tooltip("ON: the ball is launched along the pad's up arrow, so a rotated pad throws it diagonally. OFF: always straight up, whatever the rotation.")]
    public bool LaunchAlongPadUp = true;

    [Tooltip("Diagonal launch only: seconds during which the sideways speed is NOT cut by the air speed limit (like leaving a gust lane). Landing ends it.")]
    public float SideSpeedKeepTime = 0.6f;

    [Header("Break (ground pound shatters the pad)")]
    [Tooltip("ON: a ground pound breaks the pad (it launches you, then disappears). Orb_Earth uses this.")]
    public bool BreakOnSlam = false;

    [Tooltip("Seconds before a broken pad comes back. 0 or less = gone until the player respawns.")]
    public float ReturnDelay = 2f;

    [Tooltip("What gets hidden when the pad breaks. Empty = this object and its children.")]
    public Transform BreakRoot;

    [Header("Aftershock (Orb_Earth: the ball carries the launch)")]
    [Tooltip("ON: a ground pound on this pad also gives the ball an Earth charge: its next ground pound on normal ground "
             + "launches it with this pad's Ground Pound Launch Strength. Tick it on Orb_Earth.")]
    public bool GivesAftershock = false;

    [Tooltip("Seconds the Earth charge lasts. Landing does not remove it, only this timer (or using it).")]
    public float AftershockTime = 3f;

    [Header("Bob (optional)")]
    [Tooltip("A CHILD mesh (no collider) that floats up and down. Empty = no bob.")]
    public Transform Visual;
    public float BobHeight = 0.12f;
    public float BobSpeed = 0.6f;

    [Header("Effects (Play On Awake OFF, Looping OFF)")]
    [Tooltip("Played at each normal launch.")]
    public ParticleSystem LaunchEffect;

    [Tooltip("Played instead after a ground pound launch (empty = the normal one). On Orb_Earth this is the break burst.")]
    public ParticleSystem GroundPoundLaunchEffect;

    [Tooltip("Debris played when the pad breaks (FX_Crumble).")]
    public ParticleSystem DebrisEffect;

    [Tooltip("A small flash played when a broken pad comes back.")]
    public ParticleSystem ReturnEffect;

    [Header("Debug")]
    [Tooltip("Writes in the Console what the ball is doing when it touches the pad (to find why a slam doesn't work).")]
    public bool LogContacts = false;

    // same value as the character's gravity, only used to draw the gizmo arc
    private const float GizmoGravity = 70f;

    private bool _gone;
    private bool _waitingToLaunch;   // Spring: the ball touched us but could not be launched yet (boost, uncut dash)
    private float _timer;
    private float _phase;
    private Vector3 _visualStart;

    // found ONCE, so nothing is searched or created while playing
    private Collider[] _colliders;
    private Renderer[] _renderers;

    // every collider of every pad in the scene, so the ball knows a slam landed on a pad (the pad then gives
    // its own launch, and the Earth charge is not spent)
    private static readonly System.Collections.Generic.HashSet<Collider> PadColliders = new System.Collections.Generic.HashSet<Collider>();

    public static bool IsPadCollider(Collider collider)
    {
        if (collider == null) return false;
        if (PadColliders.Contains(collider)) return true;
        return collider.GetComponentInParent<BouncePad>() != null;
    }

    private void Start()
    {
        Transform root = BreakRoot != null ? BreakRoot : transform;

        // every collider of the pad: the solid one, the trigger, and any collider on a child
        _colliders = root.GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < _colliders.Length; i++)
            PadColliders.Add(_colliders[i]);

        System.Collections.Generic.List<Renderer> found = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            // the particles must still play when the mesh is hidden
            if (!(r is ParticleSystemRenderer))
                found.Add(r);
        }
        _renderers = found.ToArray();

        if (Visual != null)
            _visualStart = Visual.localPosition;

        // each pad bobs out of step with its neighbours
        _phase = (transform.position.x * 0.37f + transform.position.y * 0.53f) * 6.2831f;

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);
    }

    private void OnDestroy()
    {
        if (_colliders != null)
        {
            for (int i = 0; i < _colliders.Length; i++)
                PadColliders.Remove(_colliders[i]);
        }

        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (LogContacts && other.TryGetComponent(out CC_ELEMENTO p))
            Debug.Log("BouncePad '" + name + "' (" + Mode + "): the ball touched the trigger. State = " + p.CurrentState + ", Power = " + p.CurrentPower
                      + (p.CurrentPower != PowerUpType.Earth ? "  <-- needs EARTH to ground pound" : ""), this);

        TryLaunch(other, true);
    }

    // Stay: if the ball is already inside the trigger when it slams, Enter would not fire again
    // (only a slam is checked here, so a Spring pad never launches twice from one touch)
    private void OnTriggerStay(Collider other)
    {
        TryLaunch(other, _waitingToLaunch);
    }

    private void OnTriggerExit(Collider other)
    {
        if (_waitingToLaunch && other.TryGetComponent(out CC_ELEMENTO _))
            _waitingToLaunch = false;
    }

    private void TryLaunch(Collider other, bool firstTouch)
    {
        if (_gone) return;
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        Vector3 direction = LaunchDirection();
        bool launched;

        if (Mode == PadMode.Spring && firstTouch)
        {
            if (CutsDash)
                player.CutDashForPad();

            launched = player.LaunchFromPad(LaunchStrength, GroundPoundLaunchStrength, direction, SideSpeedKeepTime);

            // not possible right now: try again while the ball stays on the pad (see OnTriggerStay)
            _waitingToLaunch = !launched;
        }
        else
            launched = player.LaunchFromPadSlamOnly(GroundPoundLaunchStrength, direction, SideSpeedKeepTime);

        if (!launched) return;

        if (ResetsPowers)
            player.ResetPowersOnPadLaunch();

        bool slam = player.LastPadLaunchWasGroundPound;

        Sfx.PlayAt(SfxType.PadLaunch, transform.position);

        // Orb_Earth has its own shake, the other pads shake only for a big launch (see CameraShake)
        if (slam && GivesAftershock)
            CameraShake.Play(ShakeMoment.EarthOrbSlam);
        else
            CameraShake.PadLaunched(slam || Mode == PadMode.SlamOnly ? GroundPoundLaunchStrength : LaunchStrength);

        // the big effect for a ground pound launch, the normal one otherwise
        ParticleSystem effect = LaunchEffect;
        if (slam && GroundPoundLaunchEffect != null)
            effect = GroundPoundLaunchEffect;

        // Play(true) also plays the child layers (rings, sparks)
        if (effect != null)
            effect.Play(true);

        if (slam && GivesAftershock)
            player.GiveAftershock(GroundPoundLaunchStrength, AftershockTime);

        if (slam && BreakOnSlam)
            Break();
    }

    // zero = "straight up for the ball" (the old behaviour, also right when gravity is flipped)
    private Vector3 LaunchDirection()
    {
        if (!LaunchAlongPadUp) return Vector3.zero;

        Vector3 up = transform.up;

        // a pad that is not rotated keeps the exact old launch
        if (Vector3.Angle(up, Vector3.up) < 1f) return Vector3.zero;

        return up;
    }

    private void Break()
    {
        _gone = true;
        _waitingToLaunch = false;
        _timer = ReturnDelay;
        SetPadActive(false);

        if (Visual != null)
            Visual.localPosition = _visualStart;

        Sfx.PlayAt(SfxType.CrumbleFall, transform.position);

        if (DebrisEffect != null) DebrisEffect.Play(true);
    }

    private void Update()
    {
        if (!_gone)
        {
            // the mesh floats (the solid collider never moves)
            if (Visual != null && BobHeight > 0f)
            {
                float y = Mathf.Sin(Time.time * BobSpeed * 6.2831f + _phase) * BobHeight;
                Visual.localPosition = _visualStart + new Vector3(0f, y, 0f);
            }
            return;
        }

        // it comes back by itself, unless ReturnDelay is 0 or less
        if (ReturnDelay > 0f)
        {
            _timer -= Time.deltaTime;

            if (_timer <= 0f)
            {
                Restore();

                if (ReturnEffect != null)
                    ReturnEffect.Play(true);
            }
        }
    }

    private void Restore()
    {
        _gone = false;
        SetPadActive(true);

        if (Visual != null)
            Visual.localPosition = _visualStart;
    }

    private void SetPadActive(bool active)
    {
        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = active;

        for (int i = 0; i < _renderers.Length; i++)
            _renderers[i].enabled = active;
    }

    // SAVE: nothing to save. A broken pad is never kept after a death or a checkpoint.
    public void CommitState()
    {
    }

    // LOAD: after a death the pad is always back
    public void ResetObject()
    {
        _waitingToLaunch = false;
        if (_colliders == null) return;   // not started yet
        if (_gone) Restore();
    }

    // The launch: yellow = ground pound arc, cyan = normal arc (Spring only).
    // Air control and the heavier fall are ignored, so it's a guide, not an exact path.
    private void OnDrawGizmos()
    {
        Vector3 dir = LaunchAlongPadUp ? transform.up : Vector3.up;
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.up;
        dir.Normalize();

        Vector3 start = transform.position + transform.up * 0.5f;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        DrawArc(start, dir * GroundPoundLaunchStrength);

        if (Mode == PadMode.Spring)
        {
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
            DrawArc(start, dir * LaunchStrength);
        }
    }

    private static void DrawArc(Vector3 start, Vector3 velocity)
    {
        if (velocity.y <= 0f)
        {
            Gizmos.DrawLine(start, start + velocity.normalized * 3f);
            return;
        }

        // up to the top of the arc, then the same height back down
        float total = 2f * velocity.y / GizmoGravity;
        const int steps = 24;
        Vector3 previous = start;
        Vector3 top = start;

        for (int i = 1; i <= steps; i++)
        {
            float t = total * i / steps;
            Vector3 p = start + velocity * t + 0.5f * GizmoGravity * t * t * Vector3.down;
            Gizmos.DrawLine(previous, p);
            previous = p;
            if (p.y > top.y) top = p;
        }

        Gizmos.DrawWireCube(top, new Vector3(1.2f, 0.1f, 0.1f));
    }
}