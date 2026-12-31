using UnityEngine;

// A doorway in the hub: roll into it and the level select of its world opens.
// The object needs a Collider with "Is Trigger" checked.
// To open it again, roll out and back in.
[RequireComponent(typeof(Collider))]
public class HubPortal : MonoBehaviour
{
    public WorldData World;

    [Tooltip("The look of this portal (a child). It ignites when the portal is switched on during play (its lock opens). Optional.")]
    public HubPortalVisual Visual;

    // switched on in the first moments of the scene = the world was already open: no ignite
    private const float LoadGrace = 0.25f;

    private StarGate _gate;

    private void Awake()
    {
        TryGetComponent(out _gate);
    }

    private void OnEnable()
    {
        // The ONE place that starts the ignite. HubLock switches this portal on when it opens.
        if (Visual != null && Application.isPlaying && Time.timeSinceLevelLoad > LoadGrace)
            Visual.Ignite();
    }

    private void OnTriggerEnter(Collider other)
    {
        // Unity still calls this on a disabled component (StarGate disables the portal while it is locked)
        if (!enabled) return;

        // a secret portal: StarGate opens its own window, never the list or the end card of the web demo
        if (_gate != null && _gate.UsesWindow) return;

        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        // arriving from another world: the list stays closed until the player rolls in by himself
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.IsTravelling) return;

        // web demo: a world that is not in this build shows the end card, not an empty level list
        if (DemoEndCard.TakesPortal(World, player)) return;

        if (LevelSelectTerminal.Instance != null)
        {
            // rolling in once = this world is reached for good (HubTravel). The secret door is not a world to travel to.
            if (HubArrival.Instance != null && HubArrival.Instance.IndexOf(World) >= 0) HubTravel.MarkReached(World);
            LevelSelectTerminal.Instance.Open(World, player);
        }
        else
            Debug.LogWarning("HubPortal: no LevelSelectTerminal in the scene.", this);
    }

    // draws the trigger in the Scene view, so you can see where it is
    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = World != null ? World.Color : Color.white;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}