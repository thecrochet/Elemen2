using UnityEngine;

// One end of the cut cable: touched once, it stays "on" while you are in the hub.
// Needs a Collider with "Is Trigger" checked.
[RequireComponent(typeof(Collider))]
public class HubContact : MonoBehaviour
{
    // Optional: switched on when touched (a glowing cube, sparks...)
    public GameObject LitVisual;

    public bool IsTouched { get; private set; }

    private void Awake()
    {
        if (LitVisual != null)
            LitVisual.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsTouched || !other.TryGetComponent(out CC_ELEMENTO _)) return;

        IsTouched = true;

        if (LitVisual != null)
            LitVisual.SetActive(true);
    }
}
