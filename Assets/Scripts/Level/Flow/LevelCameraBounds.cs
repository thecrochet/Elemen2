using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The edges of the level for the camera. The camera never shows anything outside this box.
//
// HOW TO USE
//   1) Menu: Hierarchy > Elemento > Flow > Level Camera Bounds.
//   2) Move and SCALE the object (Scale tool) so the orange box covers everything the player may see.
//      Its Z only matters for the depth of the play plane: keep the box centered on the player's Z.
//   3) Done. The Camera Bounds Clamp on the player's camera finds it by itself.
//
// RULES
//   - One per level is the normal case.
//   - If you place several (rooms), the camera uses the one the player is inside.
//     Going from one room to the next makes the camera jump to the new room.
//   - If the box is smaller than what the camera sees, the camera stays centered on the box.
//   - No collider: nothing can bump into it, and triggers are not affected.
public class LevelCameraBounds : MonoBehaviour
{
    // every bounds box that is active in the loaded scenes
    private static readonly List<LevelCameraBounds> _all = new List<LevelCameraBounds>(4);

    // the box in world space (position = center, scale = size)
    public Bounds WorldBounds => new Bounds(transform.position, Abs(transform.lossyScale));

    private void OnEnable()
    {
        if (!_all.Contains(this))
            _all.Add(this);
    }

    private void OnDisable()
    {
        _all.Remove(this);
    }

    // The box that contains this point (only X and Y are checked), or the first one if none does.
    public static LevelCameraBounds Find(Vector3 point)
    {
        if (_all.Count == 0) return null;

        for (int i = 0; i < _all.Count; i++)
        {
            Bounds b = _all[i].WorldBounds;
            if (point.x >= b.min.x && point.x <= b.max.x && point.y >= b.min.y && point.y <= b.max.y)
                return _all[i];
        }

        return _all[0];
    }

    private static Vector3 Abs(Vector3 v)
    {
        return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }

#if UNITY_EDITOR
    // the orange box in the Scene view
    private void OnDrawGizmos()
    {
        Bounds b = WorldBounds;
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.05f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 1f);
        Gizmos.DrawWireCube(b.center, b.size);
    }

    [MenuItem("GameObject/Elemento/Flow/Level Camera Bounds", false, 16)]
    private static void CreateLevelCameraBounds(MenuCommand command)
    {
        GameObject go = new GameObject("LevelCameraBounds");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Level Camera Bounds");

        // a starting size you then scale to fit the level
        go.transform.localScale = new Vector3(100f, 40f, 10f);
        go.AddComponent<LevelCameraBounds>();
        Selection.activeGameObject = go;
    }
#endif
}
