using UnityEngine;

// The shop kiosk in the hub: roll into it and the skin shop opens (roll out and back in to reopen).
// The object needs a Collider with "Is Trigger" checked.
[RequireComponent(typeof(Collider))]
public class ShopPortal : MonoBehaviour
{
    public ShopTerminal Shop;

    [Header("Display ball (optional)")]
    // a small floating ball that shows the skin you are wearing
    public Renderer DisplayBall;
    public float SpinSpeed = 40f;

    private void Start()
    {
        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        if (DisplayBall == null || Shop == null || Shop.Catalog == null || Shop.Catalog.Count == 0) return;

        Material material = Shop.Catalog.Skins[Shop.Catalog.EquippedIndex].Material;
        if (material != null)
            DisplayBall.sharedMaterial = material;
    }

    private void Update()
    {
        if (DisplayBall != null)
            DisplayBall.transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        if (Shop != null)
            Shop.Open(this, player);
        else
            Debug.LogWarning("ShopPortal: no ShopTerminal linked.", this);
    }

    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
