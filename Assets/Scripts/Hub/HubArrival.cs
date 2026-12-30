using System;
using KinematicCharacterController;
using UnityEngine;

// Coming back from a level: puts the ball beside that world's portal and can reopen its level list.
// ONE per hub scene. Coming from anywhere else (tutorial, pressing Play) uses the normal spawn.
// Its Returns list is also the list of the worlds you can travel to, in order (LevelSelectTerminal, HubTravel).
[DefaultExecutionOrder(-50)]   // runs before the RespawnManager saves the spawn position
public class HubArrival : MonoBehaviour
{
    [Serializable]
    public class Return
    {
        public WorldData World;
        public Transform Point;
    }

    public static HubArrival Instance { get; private set; }

    public CC_ELEMENTO Player;
    public Transform SpawnPoint;          // the same object the RespawnManager uses
    public Return[] Returns;
    public bool ReopenLevelSelect = true;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // the place of this world in Returns, -1 = not a world to travel to (or its point is missing)
    public int IndexOf(WorldData world)
    {
        if (world == null || Returns == null) return -1;

        for (int i = 0; i < Returns.Length; i++)
            if (Returns[i] != null && Returns[i].World == world && Returns[i].Point != null) return i;

        return -1;
    }

    // Is there a floor at the point of this world? Fire's point stands on a bridge that only exists once its lock is open:
    // without this, an old save could travel into the void and fall for ever.
    public bool CanLand(WorldData world)
    {
        int index = IndexOf(world);
        return index >= 0 && Physics.Raycast(Returns[index].Point.position + Vector3.up, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
    }

    // Moves the ball to the point of this world, with the soft fade of the hub. arrived: called when the ball starts to come back there.
    public void Travel(WorldData world, Action arrived = null)
    {
        int index = IndexOf(world);
        if (index < 0 || Player == null) return;

        Transform point = Returns[index].Point;
        if (HubVoidFade.Instance != null && HubVoidFade.Instance.TravelTo(point, world.Color, arrived)) return;

        // no fade in this scene (or it is switched off): simply placed
        HubTravel.Place(Player, point);
        if (Player.PlayerCamera != null)
            Player.PlayerCamera.PreviousStateIsValid = false;
        arrived?.Invoke();
    }

    private void Start()
    {
        // the title is on screen (SAVE & RETURN TO MENU, or another save file): the normal spawn, like from Boot.
        // The level list would freeze the time behind it, and PRESS START would never come.
        if (TitleScreen.Current != null) return;

        string last = HubMemory.LastScene;
        if (string.IsNullOrEmpty(last) || Player == null || SpawnPoint == null || Returns == null) return;

        foreach (Return entry in Returns)
        {
            if (entry.World == null || entry.Point == null) continue;

            for (int i = 0; i < entry.World.LevelCount; i++)
            {
                if (entry.World.SceneName(i) != last) continue;

                Arrive(entry, i);
                return;
            }
        }
    }

    private void Arrive(Return entry, int level)
    {
        // an old save may have no trace of a world whose first level was never finished
        HubTravel.MarkReached(entry.World);

        SpawnPoint.SetPositionAndRotation(entry.Point.position, entry.Point.rotation);

        if (Player.TryGetComponent(out KinematicCharacterMotor motor))
            motor.SetPositionAndRotation(entry.Point.position, entry.Point.rotation);

        // the camera jumps there instead of flying across the hub
        if (Player.PlayerCamera != null)
            Player.PlayerCamera.PreviousStateIsValid = false;

        if (ReopenLevelSelect && LevelSelectTerminal.Instance != null)
        {
            // a finished level highlights the next one
            bool finished = SaveFile.HasKey("BestTime_" + entry.World.SceneName(level));
            int row = finished ? Mathf.Min(level + 1, entry.World.LevelCount - 1) : level;
            LevelSelectTerminal.Instance.OpenAt(entry.World, Player, row);
        }
    }
}
