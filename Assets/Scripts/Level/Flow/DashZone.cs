using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A zone of scrolling chevron arrows (>>>). Made for the fire world. Only two behaviours are left:
//
//   Boost = the DASH RING. The moment the ball enters, it is thrown along the arrows at Boost Speed for Boost Time,
//           like a dash (no gravity, it needs no power), and the dash is given back. When the boost ends the ball KEEPS
//           Exit Speed for a moment (as long as the player keeps pushing the same way).
//   Hold  = the BARREL. The ball is caught, hovers in the middle of the zone and waits. DASH throws it along the arrows
//           (Hold Launch Speed for Hold Launch Time, then it keeps Hold Exit Speed). After Hold Max Time it is thrown by itself.
//           The dash is given back. The zone can sit on a moving platform or right in front of another one.
//   Hint  = only the look (chevrons, no effect on the ball). Still used by level 1-6.
//
// REMOVED MODES: Lane, Charge and SuperDash are gone. Their numbers (2, 3, 4) stay reserved in the list below
// because Unity saves the mode as a number. An old prefab still set to one of them does nothing and shows a warning.
//
// STRUCTURE (the menus GameObject > Elemento > Interactables > Dash Zone / Dash Boost / Dash Hold build it):
//   DashZone        this script + a Box Collider [trigger]
//    +- Arrows     a Quad with the Elemento/DashZone material (the picture only)
//
// The arrows point along the RED arrow (+X) of the DashZone object: rotate it around Z to aim it (0 = right, 180 = left, 90 = up).
// Resize with the Size field, never by scaling the root.
[DisallowMultipleComponent]
public class DashZone : MonoBehaviour
{
    // ENUM NUMBERS ARE SAVED IN THE PREFABS: never reorder, never renumber.
    public enum ZoneMode
    {
        Hint = 0,
        Boost = 1,
        Lane = 2,        // removed, number reserved
        Charge = 3,      // removed, number reserved
        SuperDash = 4,   // removed, number reserved
        Hold = 5
    }

    public ZoneMode Mode = ZoneMode.Hint;

    // Width (along the arrows) and height of the zone, in world units
    public Vector2 Size = new Vector2(6f, 3f);

    [Header("Boost mode only")]
    // Units per second while the boost lasts (a normal dash is 28)
    public float BoostSpeed = 26f;

    // How long the boost lasts, in seconds. Distance = speed x time (26 x 0.25 = 6.5 units)
    public float BoostTime = 0.25f;

    // The speed you keep when the boost ends (the walking speed is 11)
    public float ExitSpeed = 18f;

    [Header("Hold mode only")]
    // Units per second while the ball flies out of the zone
    public float HoldLaunchSpeed = 26f;

    // How long the throw lasts, in seconds
    public float HoldLaunchTime = 0.25f;

    // The speed you keep after the throw (as long as you keep pushing the same way)
    public float HoldExitSpeed = 18f;

    // After this many seconds the zone throws the ball by itself (0 = waits for ever)
    public float HoldMaxTime = 4f;

    // OFF (default) = only the DASH button throws the ball. ON = Jump throws it too (the old way).
    [Tooltip("OFF = only the Dash button throws the ball out of the barrel. ON = the Jump button throws it too (old behaviour).")]
    public bool JumpAlsoThrows = false;

    // Plays when the ball is boosted or caught (optional, Play On Awake off, Looping off)
    public ParticleSystem BoostEffect;

    // The picture (a child Quad). Filled by the menu.
    public Transform Arrows;

    // True while the player is inside the zone
    public bool PlayerInside { get; private set; }

    // Where the arrows point, in world space
    public Vector3 Direction
    {
        get { return transform.right; }
    }

    private bool IsRemovedMode
    {
        get { return Mode == ZoneMode.Lane || Mode == ZoneMode.Charge || Mode == ZoneMode.SuperDash; }
    }

    private void Awake()
    {
        Apply();

        if (IsRemovedMode)
            Debug.LogWarning("DashZone '" + name + "': mode " + Mode + " was removed. Set it to Boost, Hold or Hint (or delete the object).", this);
    }

    private void OnValidate()
    {
        Apply();
    }

    // Puts the collider and the picture at the size you chose
    public void Apply()
    {
        Size = new Vector2(Mathf.Max(0.5f, Size.x), Mathf.Max(0.5f, Size.y));

        if (TryGetComponent(out BoxCollider box))
        {
            box.isTrigger = true;
            box.size = new Vector3(Size.x, Size.y, 2f);
            box.center = Vector3.zero;
        }

        if (Arrows != null)
        {
            Arrows.localPosition = Vector3.zero;
            Arrows.localRotation = Quaternion.identity;
            Arrows.localScale = new Vector3(Size.x, Size.y, 1f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        PlayerInside = true;

        if (Mode == ZoneMode.Hold)
        {
            player.EnterHold(this);
            PlayEffect(other.bounds.center);
        }
        else if (Mode == ZoneMode.Boost)
        {
            player.BoostLaunch(Direction, BoostSpeed, BoostTime, ExitSpeed);
            Sfx.Play(SfxType.DashBoost);
            PlayEffect(other.bounds.center);
        }
    }

    private void PlayEffect(Vector3 position)
    {
        if (BoostEffect == null) return;
        BoostEffect.transform.position = position;
        BoostEffect.Play(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;

        PlayerInside = false;

        if (Mode == ZoneMode.Hold)
            player.ExitHoldZone(this);
    }

    // after a respawn the ball is somewhere else
    private void OnDisable()
    {
        PlayerInside = false;
    }

#if UNITY_EDITOR
    [ContextMenu("Point Right")] private void PointRight() { transform.localRotation = Quaternion.Euler(0, 0, 0); }
    [ContextMenu("Point Up")] private void PointUp() { transform.localRotation = Quaternion.Euler(0, 0, 90); }
    [ContextMenu("Point Left")] private void PointLeft() { transform.localRotation = Quaternion.Euler(0, 0, 180); }
    [ContextMenu("Point Down")] private void PointDown() { transform.localRotation = Quaternion.Euler(0, 0, 270); }

    // The barrel: a small zone (2 x 2) in Hold mode
    [MenuItem("GameObject/Elemento/Interactables/Dash Hold", false, 32)]
    private static void CreateDashHold(MenuCommand command)
    {
        CreateDashZone(command);
        DashZone zone = Selection.activeGameObject.GetComponent<DashZone>();
        zone.gameObject.name = "DashHold";
        zone.Mode = ZoneMode.Hold;
        zone.Size = new Vector2(2f, 2f);
        zone.Apply();
    }

    // The dash ring: a smaller zone (3 x 3) in Boost mode
    [MenuItem("GameObject/Elemento/Interactables/Dash Boost", false, 31)]
    private static void CreateDashBoost(MenuCommand command)
    {
        CreateDashZone(command);
        DashZone zone = Selection.activeGameObject.GetComponent<DashZone>();
        zone.gameObject.name = "DashBoost";
        zone.Mode = ZoneMode.Boost;
        zone.Size = new Vector2(3f, 3f);
        zone.Apply();
    }

    [MenuItem("GameObject/Elemento/Interactables/Dash Zone", false, 30)]
    private static void CreateDashZone(MenuCommand command)
    {
        GameObject go = new GameObject("DashZone");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Dash Zone");

        go.AddComponent<BoxCollider>();
        DashZone zone = go.AddComponent<DashZone>();

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Arrows";
        DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(go.transform, false);

        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Material material = ElementoMaterials.Find("M_DashZone_Fire", "Elemento/DashZone");

        if (material != null)
            renderer.sharedMaterial = material;

        zone.Arrows = quad.transform;
        zone.Apply();
        Selection.activeGameObject = go;
    }

    // Scene view (select the zone): the arrow direction, and what the zone does
    private void OnDrawGizmosSelected()
    {
        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Color color = Mode == ZoneMode.Boost ? new Color(1f, 0.6f, 0.1f, 0.9f) : new Color(1f, 0.9f, 0.3f, 0.8f);
        Gizmos.color = color;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(Size.x, Size.y, 0.2f));

        // the arrow along the zone (local +X)
        float half = Size.x * 0.4f;
        Gizmos.DrawLine(new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f));
        Gizmos.DrawLine(new Vector3(half, 0f, 0f), new Vector3(half - 0.4f, 0.3f, 0f));
        Gizmos.DrawLine(new Vector3(half, 0f, 0f), new Vector3(half - 0.4f, -0.3f, 0f));

        Gizmos.matrix = old;

        string text = Mode.ToString();

        if (Mode == ZoneMode.Boost)
        {
            float distance = BoostSpeed * BoostTime;
            Vector3 end = transform.position + Direction * distance;

            Gizmos.DrawLine(transform.position, end);
            Gizmos.DrawWireSphere(end, 0.25f);
            text += ": " + distance.ToString("0.0") + " u at " + BoostSpeed.ToString("0") + " u/s, exit " + ExitSpeed.ToString("0") + " u/s";
        }
        else if (Mode == ZoneMode.Hold)
        {
            text += ": " + (JumpAlsoThrows ? "Dash or Jump" : "Dash") + " throws it, " + HoldLaunchSpeed.ToString("0") + " u/s x " + HoldLaunchTime.ToString("0.00") + " s (auto after " + HoldMaxTime.ToString("0") + " s)";
        }
        else if (IsRemovedMode)
        {
            text += " (REMOVED, does nothing)";
        }

        Handles.Label(transform.position + Vector3.up * (Size.y * 0.5f + 0.4f), text);
    }
#endif
}