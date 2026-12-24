using UnityEngine;
using UnityEngine.Events;

// One end of the cut cable. Activated, it stays "on" while you are in the hub...
// ...or only for "Charge Seconds" when that is above 0 (the Fire conductors): standing on it keeps it full,
// leaving it starts the countdown. HubLock opens when ALL its contacts are on at the same moment.
// Needs a Collider with "Is Trigger" checked.
[RequireComponent(typeof(Collider))]
public class HubContact : MonoBehaviour
{
    // How the ball has to activate it (append only, never reorder)
    public enum ContactMode
    {
        Touch,        // just touch it
        GroundPound,  // slam on it
        Dash          // dash through it
    }

    public ContactMode Mode = ContactMode.Touch;

    // Optional: switched on when activated (a glowing cube, sparks...)
    public GameObject LitVisual;

    [Header("Timed charge")]
    [Tooltip("Seconds the contact stays on after the ball leaves it. 0 = it stays on for ever.")]
    [Min(0f)] public float ChargeSeconds = 0f;
    public UnityEvent Charged;       // it just turned on
    public UnityEvent Discharged;    // the charge ran out (never called when Charge Seconds is 0)

    public bool IsTouched { get; private set; }

    // 1 = full, 0 = empty
    public float Charge => !IsTouched ? 0f : ChargeSeconds <= 0f || _held ? 1f : Mathf.Clamp01(_left / ChargeSeconds);

    private float _left;
    private bool _held;      // the lock is open: on for ever
    private bool _playsSound;

    private void Awake()
    {
        // a HubConductor on the same object plays its own two sounds (chosen in its Inspector)
        _playsSound = GetComponent<HubConductor>() == null;

        if (LitVisual != null)
            LitVisual.SetActive(false);
    }

    private void Update()
    {
        if (!IsTouched || _held || ChargeSeconds <= 0f) return;

        _left -= Time.deltaTime;
        if (_left > 0f) return;

        IsTouched = false;
        if (LitVisual != null)
            LitVisual.SetActive(false);

        if (_playsSound) Sfx.PlayAt(SfxType.HubContactExpire, transform.position);
        Discharged?.Invoke();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    // Stay too: a slam or a dash can start while the ball is already inside the trigger
    private void OnTriggerStay(Collider other)
    {
        TryActivate(other);
    }

    private void TryActivate(Collider other)
    {
        // already on for good. A timed contact goes on: it fills up again.
        if (IsTouched && (_held || ChargeSeconds <= 0f)) return;

        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        if (Mode == ContactMode.Dash && player.CurrentState != CharacterState.Dashing) return;

        if (Mode == ContactMode.GroundPound && !IsGroundPounding(player)) return;

        _left = ChargeSeconds;

        // here and not in TurnOn: a hub that is already open lights its contacts silently
        if (!IsTouched && _playsSound) Sfx.PlayAt(SfxType.HubContactActivate, transform.position);
        TurnOn();
    }

    private void TurnOn()
    {
        if (IsTouched) return;

        IsTouched = true;

        if (LitVisual != null)
            LitVisual.SetActive(true);

        Charged?.Invoke();
    }

    // HubLock calls it when it is open: a timed contact then stays on for ever
    public void Hold()
    {
        if (ChargeSeconds <= 0f) return;

        _held = true;
        TurnOn();
    }

    private static bool IsGroundPounding(CC_ELEMENTO player)
    {
        // still falling in the slam
        if (player.IsSlamming) return true;

        // The slam often lands before the trigger notices the ball. The player remembers "I just slammed"
        // for a moment; the Earth hover pad asks it this way. Strength 0 = no launch.
        return player.CurrentState == CharacterState.Default && player.LaunchFromPadSlamOnly(0f);
    }
}
