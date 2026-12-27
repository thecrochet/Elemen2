using System;
using KinematicCharacterController;
using UnityEngine;

// Coming back from a level: puts the ball beside that world's portal and can reopen its level list.
// ONE per hub scene. Coming from anywhere else (tutorial, pressing Play) uses the normal spawn.
[DefaultExecutionOrder(-50)]   // runs before the RespawnManager saves the spawn position
public class HubArrival : MonoBehaviour
{
    [Serializable]
    public class Return
    {
        public WorldData World;
        public Transform Point;
    }

    public CC_ELEMENTO Player;
    public Transform SpawnPoint;          // the same object the RespawnManager uses
    public Return[] Returns;
    public bool ReopenLevelSelect = true;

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
