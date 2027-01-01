using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

// DebugRespawnPoint: an INVISIBLE test teleport. Drop up to 3 in a level, press a key, the ball jumps there.
//
//   Slot 1 = key 8     Slot 2 = key 9     Slot 3 = key 0      (top number row, changeable in the Inspector)
//
// - Nothing shows in the Game view. In the Scene view you see a coloured ball the size of the player
//   with "DEBUG 8" (or 9 / 0) written above it, so you know exactly where the ball will land.
// - It uses the same CC_ELEMENTO.Respawn() as a real death respawn: speed stops, the camera jumps with
//   the ball (no glide across the level), dash / jumps are refilled, and you KEEP your current power.
// - It does NOT move your checkpoint. If you die, you go back to the real checkpoint: just press the key again.
// - It only works in the Editor and in Development Builds, like PlayerLab and DebugOverlay.
//   In a real build it does nothing, so forgetting one in a level is harmless.
//
// Where to place it: put the GameObject's position ON THE FLOOR (like the level SpawnPoint),
// the ball sits on top of it. The blue arrow (Z) is not used: facing is set by the rotation, like a SpawnPoint.
public class DebugRespawnPoint : MonoBehaviour
{
    [Tooltip("Which of the 3 debug slots this point uses. Changing it also changes the key below to the default (8, 9 or 0).")]
    [Range(1, 3)] public int Slot = 1;

    [Tooltip("Key that sends the ball here. Default: Slot 1 = Digit8, Slot 2 = Digit9, Slot 3 = Digit0.")]
    public Key HotKey = Key.Digit8;

    [Tooltip("The player. Empty = the first CC_ELEMENTO found in the scene.")]
    public CC_ELEMENTO Player;

    [Tooltip("Untick to switch this point off without deleting it.")]
    public bool Active = true;

    [Tooltip("Colour of the ball drawn in the Scene view (never visible in the Game view).")]
    public Color GizmoColor = new Color(1f, 0.2f, 0.9f, 1f);

    // the ball of the Player prefab: radius 0.5, middle 0.505 above the pivot (CapsuleYOffset)
    private const float BallRadius = 0.5f;
    private const float BallYOffset = 0.505f;

    // used to detect a Slot change in the Inspector, so the key follows it
    [SerializeField, HideInInspector] private int _lastSlot = 1;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Start()
    {
        if (Player == null)
            Player = FindFirstObjectByType<CC_ELEMENTO>();

        // warn if two points share the same key (only the first one found would feel "right")
        DebugRespawnPoint[] all = FindObjectsByType<DebugRespawnPoint>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != this && all[i].Active && all[i].HotKey == HotKey)
                Debug.LogWarning("DebugRespawnPoint: '" + name + "' and '" + all[i].name + "' both use " + HotKey + ".", this);
        }
        if (all.Length > 3)
            Debug.LogWarning("DebugRespawnPoint: there are " + all.Length + " debug points in this scene, the plan is 3 maximum.", this);
    }

    private void Update()
    {
        if (!Active || Player == null) return;

        // menu open (time frozen): don't teleport behind it
        if (Time.timeScale == 0f) return;

        Keyboard k = Keyboard.current;
        if (k == null || HotKey == Key.None) return;

        if (k[HotKey].wasPressedThisFrame)
        {
            LevelManager.DebugCheated = true;   // this run is not ranked any more
            Player.Respawn(transform.position, transform.rotation, Player.CurrentPower);
        }
    }
#endif

    // ------------------------------------------------------------------
    // SCENE VIEW ONLY: the ghost ball and its label
    // ------------------------------------------------------------------
#if UNITY_EDITOR
    private void OnValidate()
    {
        // Slot changed in the Inspector: give it the default key of that slot
        if (Slot != _lastSlot)
        {
            HotKey = DefaultKey(Slot);
            _lastSlot = Slot;
        }
    }

    private void Reset()
    {
        // new component: pick the first free slot in the scene
        DebugRespawnPoint[] all = FindObjectsByType<DebugRespawnPoint>(FindObjectsSortMode.None);
        bool[] used = new bool[4];
        for (int i = 0; i < all.Length; i++)
            if (all[i] != this) used[Mathf.Clamp(all[i].Slot, 1, 3)] = true;

        Slot = 1;
        for (int s = 1; s <= 3; s++)
            if (!used[s]) { Slot = s; break; }

        _lastSlot = Slot;
        HotKey = DefaultKey(Slot);
        GizmoColor = Slot == 1 ? new Color(1f, 0.2f, 0.9f, 1f)
                   : Slot == 2 ? new Color(0.2f, 1f, 0.9f, 1f)
                   : new Color(1f, 0.85f, 0.2f, 1f);
    }

    private static Key DefaultKey(int slot)
    {
        if (slot == 2) return Key.Digit9;
        if (slot == 3) return Key.Digit0;
        return Key.Digit8;
    }

    private void OnDrawGizmos()
    {
        Vector3 center = transform.position + transform.up * BallYOffset;
        Color c = Active ? GizmoColor : Color.gray;

        Gizmos.color = new Color(c.r, c.g, c.b, 0.25f);
        Gizmos.DrawSphere(center, BallRadius);
        Gizmos.color = c;
        Gizmos.DrawWireSphere(center, BallRadius);

        // facing arrow (where "right" is for the player after the teleport)
        Gizmos.DrawLine(center, center + transform.right * 0.9f);

        string label = "DEBUG " + KeyLabel(HotKey) + (Active ? "" : " (off)");
        GUIStyle style = new GUIStyle(EditorStyles.boldLabel);
        style.normal.textColor = c;
        Handles.Label(center + transform.up * 0.9f, label, style);
    }

    private static string KeyLabel(Key key)
    {
        string s = key.ToString();
        return s.StartsWith("Digit") ? s.Substring(5) : s;
    }
#endif
}
