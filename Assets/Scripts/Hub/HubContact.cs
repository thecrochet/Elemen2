using UnityEngine;

// One end of the cut cable: activated once, it stays "on" while you are in the hub.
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

    public bool IsTouched { get; private set; }

    private void Awake()
    {
        if (LitVisual != null)
            LitVisual.SetActive(false);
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
        if (IsTouched || !other.TryGetComponent(out CC_ELEMENTO player)) return;

        if (Mode == ContactMode.Dash && player.CurrentState != CharacterState.Dashing) return;

        if (Mode == ContactMode.GroundPound && !IsGroundPounding(player)) return;

        IsTouched = true;

        if (LitVisual != null)
            LitVisual.SetActive(true);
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
