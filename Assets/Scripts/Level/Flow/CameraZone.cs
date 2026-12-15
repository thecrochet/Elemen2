using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// A box in the level that changes how the camera frames the action while the player is inside it:
// zoom out for a big jump section, zoom in for a tight precision room, look higher for a tall climb...
//
// HOW TO USE
//   1) Menu: Hierarchy > Elemento > Camera Zone (it creates a box with the trigger already ticked).
//   2) Scale the box to cover the area. The blue wire box in the Scene view shows it.
//   3) Set the Camera Distance and/or the Target Offset you want inside it.
//   4) Done. There is nothing to connect: the zone finds the player's camera by itself.
//
// WHAT IT CHANGES (on your Cinemachine Position Composer)
//   - Camera Distance: how far the camera is (bigger = you see more).
//   - Target Offset:   moves the framing (for example Y 3 = the player sits lower on the screen).
//
// RULES
//   - Leaving the zone gives back the normal framing, smoothly (Blend Time).
//   - If two zones overlap, the one you entered LAST wins. When you leave it, the other one takes over.
//   - At the level start and after every death, the camera looks at where the ball IS and jumps straight to
//     that zone's framing (no blend, the retry stays instant). If the ball is inside two zones at that moment,
//     the higher Priority wins; same Priority = the smaller box wins.
//   - The player's controls are not affected: only the camera moves.
[RequireComponent(typeof(BoxCollider))]
public class CameraZone : MonoBehaviour, IResettable
{
    // every zone of the scene (the blender looks through it at a respawn)
    public static readonly List<CameraZone> All = new List<CameraZone>(16);

    [Header("Camera Distance")]
    // tick to change the distance inside this zone
    public bool ChangeDistance = true;

    // the distance inside the zone (your normal one is on the Position Composer, for example 32)
    public float CameraDistance = 40f;

    [Header("Target Offset")]
    // tick to change the framing offset inside this zone
    public bool ChangeOffset = false;

    // the offset inside the zone (your normal one is on the Position Composer, for example 0, 1, 0)
    public Vector3 TargetOffset = new Vector3(0f, 1f, 0f);

    [Header("Blend")]
    // seconds the camera takes to reach these values (smaller = snappier)
    [Min(0.05f)] public float BlendTime = 0.8f;

    [Header("Overlap")]
    [Tooltip("Only used at the level start and after a respawn, when the ball is inside two zones at once: the higher number wins. Same number = the smaller box wins.")]
    public int Priority = 0;

    private BoxCollider _box;

    // the respawn / level start snap happens once per frame, whatever the number of zones
    private static int _lastSnapFrame = -1;
    private static CC_ELEMENTO _player;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    // Is this world point inside the box? (works with a rotated or scaled zone)
    public bool Contains(Vector3 worldPoint)
    {
        if (_box == null) _box = GetComponent<BoxCollider>();
        if (_box == null) return false;

        Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
        Vector3 half = _box.size * 0.5f;

        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    // the size of the box in the world (to choose the most precise zone at a respawn)
    public float Volume
    {
        get
        {
            if (_box == null) _box = GetComponent<BoxCollider>();
            if (_box == null) return 0f;

            Vector3 s = Vector3.Scale(_box.size, transform.lossyScale);
            return Mathf.Abs(s.x * s.y * s.z);
        }
    }

    // ------------------------------------------------------------------
    // PLAYER ENTERS / LEAVES
    // ------------------------------------------------------------------
    private void OnTriggerEnter(Collider other)
    {
        // only the player (TryGetComponent doesn't create garbage)
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (player.PlayerCamera == null) return;

        CameraZoneBlender.Get(player.PlayerCamera)?.Enter(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.TryGetComponent(out CC_ELEMENTO player)) return;
        if (player.PlayerCamera == null) return;

        CameraZoneBlender.Get(player.PlayerCamera)?.Exit(this, other.bounds.center);
    }

    // ------------------------------------------------------------------
    // LEVEL START + RESPAWN
    // ------------------------------------------------------------------
    private void Start()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Register(this);

        // level start (also after a "Restart level" from the pause menu): frame the zone the ball starts in
        SnapCameraToPlayer();
    }

    private void OnDestroy()
    {
        if (RespawnManager.Instance != null)
            RespawnManager.Instance.Unregister(this);
    }

    // nothing to save: a zone never changes
    public void CommitState()
    {
    }

    // after a death (the RespawnManager calls this right AFTER the ball was put back at the checkpoint)
    public void ResetObject()
    {
        SnapCameraToPlayer();
    }

    // Looks where the ball is and puts the camera on the right framing at once. Once per frame for all zones.
    private static void SnapCameraToPlayer()
    {
        if (_lastSnapFrame == Time.frameCount) return;
        _lastSnapFrame = Time.frameCount;

        if (_player == null)
            _player = FindFirstObjectByType<CC_ELEMENTO>();
        if (_player == null || _player.PlayerCamera == null) return;

        CameraZoneBlender blender = CameraZoneBlender.Get(_player.PlayerCamera);
        if (blender == null) return;

        // the middle of the ball (the pivot is at its feet). Uses the transform, so it also works before the player's Start.
        Vector3 ballCenter = _player.transform.position + _player.transform.up * 0.5f;
        blender.SnapTo(ballCenter);
    }

    // when you add the component: the box must be a trigger
    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

#if UNITY_EDITOR
    // the wire box in the Scene view
    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.15f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
        Gizmos.DrawWireCube(box.center, box.size);
    }

    [MenuItem("GameObject/Elemento/Flow/Camera Zone", false, 15)]
    private static void CreateCameraZone(MenuCommand command)
    {
        GameObject go = new GameObject("CameraZone");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Camera Zone");

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(20f, 12f, 10f);

        go.AddComponent<CameraZone>();
        Selection.activeGameObject = go;
    }
#endif
}
