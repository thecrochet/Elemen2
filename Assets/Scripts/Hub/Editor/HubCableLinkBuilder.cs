#if false   // SWITCHED OFF (step R1): replaced by HubRing. Nothing uses this file any more, it can be deleted.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// EDITOR ONLY. Elemento > Hub > Build Fire Cable: places the fast travel cable of the Fire world in HUB.unity. ASKS FIRST.
// It never touches a cable that exists: move its points or change its values by hand, or delete the object to build it again.
// Elemento > Hub > Check Cable Routes: lists what the cables of the scene go through (changes nothing).
public static class HubCableLinkBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Level/Interactables/ElectricCable.prefab";
    private const string RacePath = "Assets/Data/Hub/Race_Fire.asset";
    private const string FolderName = "World_Fire";
    private const string LinkName = "CableLink_Fire";
    private const float PortalHeight = 0.7f;   // at 1, a late jump still opened the card (tested)

    // the middle of the node, above the floor of the vortex. A full jump brings the middle of the ball to 3.65.
    private const float NodeAbove = 4f;

    // the lobby end: the Fire side of the CPU cube, before the bridge
    private static readonly Vector3 LobbyNode = new Vector3(-12.5f, 2.6f, 12.5f);

    [MenuItem("Elemento/Hub/Build Fire Cable")]
    private static void BuildFire()
    {
        HubRaceData race = AssetDatabase.LoadAssetAtPath<HubRaceData>(RacePath);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject folder = GameObject.Find(FolderName);
        HubRacePortal portal = null;
        foreach (HubRacePortal item in Object.FindObjectsByType<HubRacePortal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (race != null && item.Data == race) portal = item;

        if (race == null || prefab == null || folder == null || portal == null)
        {
            Stop("Open HUB.unity first. Needed: " + RacePath + ", " + PrefabPath + ", the folder " + FolderName + " and its race portal.");
            return;
        }

        if (folder.transform.Find(LinkName) != null)
        {
            Stop(LinkName + " already exists in " + FolderName + ". Nothing was changed.\n\nDelete it first to build it again.");
            return;
        }

        Vector3 node = race.StartPoint + Vector3.up * NodeAbove;
        bool ok = EditorUtility.DisplayDialog("Build Fire Cable",
            "In HUB.unity, folder " + FolderName + ":\n\n" +
            "- CREATE " + LinkName + " (HubCableLink), lit by " + race.name + "\n" +
            "   - Cable: an instance of ElectricCable.prefab, from " + node + " above the vortex to " + LobbyNode + " in the lobby\n" +
            "   - DeadWire: the grey wire\n" +
            "   - Return_World, Return_Lobby: where a later fall comes back\n\n" +
            "- CHANGE " + portal.name + ": Height " + portal.Height + " becomes " + PortalHeight + ", so a jump to the node does not open the race card\n\n" +
            "No prefab, material or other object is changed. The scene is NOT saved: look at it, then save.",
            "Build", "Cancel");
        if (!ok) return;

        Undo.SetCurrentGroupName("Build Fire Cable");
        GameObject root = new GameObject(LinkName);
        Undo.RegisterCreatedObjectUndo(root, "Build Fire Cable");
        root.transform.SetParent(folder.transform, false);
        root.transform.position = node;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        go.name = "Cable";
        go.transform.localPosition = Vector3.zero;

        // both ends are flat or soft in the direction of the travel: the ball leaves that way
        Vector3 way = Vector3.ProjectOnPlane(LobbyNode - node, Vector3.up).normalized;
        ElectricCable cable = go.GetComponent<ElectricCable>();
        cable.Points = new[]
        {
            Vector3.zero,
            way * 10f,
            way * 26f + Vector3.up * 11.5f,
            LobbyNode - way * 17f + Vector3.up * 17f - node,
            LobbyNode - node,
        };
        cable.CornerRadius = 8f;
        cable.RideTime = 3.5f;
        cable.EaseLength = 15f;
        cable.LockedRide = true;
        cable.EndSpeed = 14f;
        cable.EndControlLock = 0.45f;
        cable.ReenterDelay = 1f;
        cable.FaceCamera = true;
        cable.Build();

        GameObject wire = new GameObject("DeadWire");
        wire.transform.SetParent(root.transform, false);
        LineRenderer dead = wire.AddComponent<LineRenderer>();
        dead.sharedMaterial = go.GetComponent<LineRenderer>().sharedMaterial;
        dead.numCornerVertices = 2;
        dead.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dead.receiveShadows = false;
        cable.CopyPathTo(dead);
        dead.enabled = false;   // the link shows it in Play mode

        HubCableLink link = root.AddComponent<HubCableLink>();
        link.Race = race;
        link.Lock = portal.Lock;
        link.Cable = cable;
        link.DeadWire = dead;
        link.StartReturn = Point("Return_World", root.transform, race.StartPoint - way * 6f + Vector3.up * 0.1f, -way);
        link.EndReturn = Point("Return_Lobby", root.transform, new Vector3(LobbyNode.x, 0.1f, LobbyNode.z) + way * 1.5f, way);

        Undo.RecordObject(portal, "Build Fire Cable");
        portal.Height = PortalHeight;
        PrefabUtility.RecordPrefabInstancePropertyModifications(portal);
        PrefabUtility.RecordPrefabInstancePropertyModifications(cable);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Build Fire Cable: done, " + cable.Length.ToString("0") + " units, " + cable.CruiseSpeed.ToString("0") + " units per second.\n" + Check(link), root);
    }

    [MenuItem("Elemento/Hub/Check Cable Routes")]
    private static void CheckAll()
    {
        HubCableLink[] links = Object.FindObjectsByType<HubCableLink>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (links.Length == 0) Debug.Log("Check Cable Routes: no HubCableLink in this scene.");
        foreach (HubCableLink link in links) Debug.Log(Check(link), link);
    }

    // Every solid and every trigger closer than 1.5 units to the cable, and the floor under the two nodes
    public static string Check(HubCableLink link)
    {
        StringBuilder text = new StringBuilder(link.name + ": ");
        HashSet<Collider> seen = new HashSet<Collider>();
        Physics.SyncTransforms();

        for (float at = 0f; at <= link.Cable.Length; at += 0.5f)
        {
            link.Cable.Sample(at, out Vector3 place, out _);
            foreach (Collider item in Physics.OverlapSphere(place, 1.5f, ~0, QueryTriggerInteraction.Collide))
                if (!item.transform.IsChildOf(link.transform) && seen.Add(item))
                    text.Append("\n- ").Append(item.isTrigger ? "trigger " : "solid ").Append(item.name).Append(" at ").Append(at.ToString("0")).Append(" units");
        }

        if (seen.Count == 0) text.Append("nothing on the route.");
        Floor(text, "start", link.Cable.StartNode.transform.position);
        Floor(text, "end", link.Cable.EndNode.transform.position);
        return text.ToString();
    }

    private static void Floor(StringBuilder text, string end, Vector3 node)
    {
        bool found = Physics.Raycast(node, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore);
        text.Append("\n- floor under the ").Append(end).Append(": ").Append(found ? hit.collider.name + ", " + hit.distance.ToString("0.0") + " below" : "NONE");
    }

    private static Transform Point(string name, Transform parent, Vector3 place, Vector3 facing)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.SetPositionAndRotation(place, Quaternion.LookRotation(facing));
        return point;
    }

    private static void Stop(string message)
    {
        EditorUtility.DisplayDialog("Build Fire Cable", message, "OK");
    }
}
#endif

#endif
