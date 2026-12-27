using UnityEngine;
using TMPro;

// The skin shop in the hub: roll onto the gold chip and the shop menu opens (roll out and back in to reopen).
// The object needs a Collider with "Is Trigger" checked.
// It also keeps the shop alive: the ball you are wearing, the orbits around it, and the two info screens.
[RequireComponent(typeof(Collider))]
public class ShopPortal : MonoBehaviour
{
    public ShopTerminal Shop;

    [Header("Display ball (optional)")]
    [Tooltip("The floating ball that shows the skin you are wearing.")]
    public Renderer DisplayBall;
    public float SpinSpeed = 40f;

    [Header("Orbits around the ball (optional)")]
    public Transform[] Orbits;
    [Tooltip("Degrees per second. Every second orbit turns the other way.")]
    public float OrbitSpeed = 30f;

    [Header("Info screens (optional)")]
    [Tooltip("The element tile: the big letters.")]
    public TMP_Text SymbolScreen;
    [Tooltip("The element tile: the atomic number.")]
    public TMP_Text NumberScreen;
    [Tooltip("The element tile: the name and the description.")]
    public TMP_Text SkinScreen;
    [Tooltip("The screen about your money.")]
    public TMP_Text BankScreen;

    [Tooltip("{0} = name, {1} = description.")]
    [TextArea(2, 6)] public string TileFormat =
        "<size=170%><color=#FFFFFF>{0}</color></size>\n{1}\n<color=#FF9BEE>ACTIVE</color>";

    [Tooltip("{0} = money you have, {1} = skins owned, {2} = how many skins exist, {3} = cheapest skin you do not own, {4} = its price, {5} = the money's name.")]
    [TextArea(2, 6)] public string MoneyFormat =
        "<size=150%>YOUR BANK</size>\n{5} {0}\nSAMPLES {1} / {2}\nNEXT: {3}\n<color=#FF6BE6>COST: {4}</color>";

    [Tooltip("Same as Money Format, once every skin is owned.")]
    [TextArea(2, 6)] public string MoneyCompleteFormat =
        "<size=150%>YOUR BANK</size>\n{5} {0}\nSAMPLES {1} / {2}\n<color=#FF6BE6>COLLECTION COMPLETE</color>";

    [Tooltip("The screens are written again each time the ball comes this close (units), so new diamonds are counted.")]
    [Min(1f)] public float RefreshDistance = 25f;

    [Header("While the shop is open")]
    [Tooltip("Moves the big ball, the orbits and the beam of the open shop (made by the builder).")]
    public ShopStage Stage;

    private Transform _player;
    private bool _near;

    private void Start()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
        if (player != null) _player = player.transform;

        RefreshDisplay();
    }

    // the ball and the screens (called by the shop after each purchase or change of skin)
    public void RefreshDisplay()
    {
        if (Shop == null || Shop.Catalog == null || Shop.Catalog.Count == 0) return;

        SkinCatalog catalog = Shop.Catalog;
        int worn = catalog.EquippedIndex;
        SkinCatalog.Skin skin = catalog.Skins[worn];

        // while the shop is open the ball shows the skin you are looking at: ShopStage dresses it
        bool showroom = Stage != null && Stage.IsOpen;
        if (!showroom && DisplayBall != null && skin.Material != null)
            DisplayBall.sharedMaterial = skin.Material;

        if (SkinScreen != null)
            SkinScreen.text = string.Format(TileFormat, skin.Name, skin.Description);
        if (SymbolScreen != null) SymbolScreen.text = skin.ShownSymbol;
        if (NumberScreen != null) NumberScreen.text = skin.ShownNumber;

        if (BankScreen == null) return;

        int owned = 0;
        int total = 0;
        int next = -1;
        for (int i = 0; i < catalog.Count; i++)
        {
            // secret skins count only once they are found: the total never gives them away
            bool mine = catalog.IsOwned(i);
            if (!mine && catalog.Skins[i].Source != SkinCatalog.SkinSource.Shop) continue;

            total++;
            if (mine) owned++;
            else if (next < 0 || catalog.Skins[i].Price < catalog.Skins[next].Price) next = i;
        }

        BankScreen.text = string.Format(next < 0 ? MoneyCompleteFormat : MoneyFormat,
            ShopSave.Balance(catalog.Currency), owned, total,
            next < 0 ? "" : catalog.Skins[next].Name,
            next < 0 ? 0 : catalog.Skins[next].Price,
            catalog.Currency.ToString().ToUpperInvariant());
    }

    private void Update()
    {
        if (Stage != null && Stage.IsOpen) return;   // the stage turns the ball and the orbits

        if (DisplayBall != null)
            DisplayBall.transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);

        if (Orbits != null)
        {
            for (int i = 0; i < Orbits.Length; i++)
                if (Orbits[i] != null)
                    Orbits[i].Rotate(0f, (i % 2 == 0 ? OrbitSpeed : -OrbitSpeed) * Time.deltaTime, 0f, Space.Self);
        }

        if (_player == null) return;

        bool near = (_player.position - transform.position).sqrMagnitude < RefreshDistance * RefreshDistance;
        if (near && !_near) RefreshDisplay();
        _near = near;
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
