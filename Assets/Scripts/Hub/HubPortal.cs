using UnityEngine;

// A doorway in the hub: roll into it and the level select of its world opens.
// The object needs a Collider with "Is Trigger" checked.
// To open it again, roll out and back in.
[RequireComponent(typeof(Collider))]
public class HubPortal : MonoBehaviour
{
    public WorldData World;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        if (LevelSelectTerminal.Instance != null)
            LevelSelectTerminal.Instance.Open(World, player);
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
