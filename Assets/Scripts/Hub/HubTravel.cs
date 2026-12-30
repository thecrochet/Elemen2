using UnityEngine;

// The fast travel of the hub: which worlds the player has REACHED, and how the ball is put at a world's point.
// A world is reached when the ball has rolled into its level portal once (an open lock is not enough).
// Saved per file under "HubReached_" + the scene prefix of the world ("HubReached_W1_L"): titles and asset names can change, the prefix does not.
// An old save has no such key: a world with a finished level counts as reached.
//
// It reads the save file: call it when a screen opens, never every frame.
public static class HubTravel
{
    private const string KeyPrefix = "HubReached_";

    public static bool IsReached(WorldData world)
    {
        if (world == null) return false;
        if (SaveFile.GetInt(KeyPrefix + world.ScenePrefix) == 1) return true;

        // a level is finished once it has a best time (same rule as LevelProgress)
        for (int i = 0; i < world.LevelCount; i++)
            if (SaveFile.HasKey("BestTime_" + world.SceneName(i))) return true;

        return false;
    }

    public static void MarkReached(WorldData world)
    {
        if (world == null) return;

        string key = KeyPrefix + world.ScenePrefix;
        if (SaveFile.GetInt(key) == 1) return;

        SaveFile.SetInt(key, 1);
        SaveFile.Save();
    }

    public static int ReachedCount(HubArrival.Return[] worlds)
    {
        int count = 0;
        if (worlds == null) return count;

        for (int i = 0; i < worlds.Length; i++)
            if (worlds[i] != null && IsReached(worlds[i].World)) count++;

        return count;
    }

    // Puts the ball at this point now: upright, standing still, with the power it wears. Not a death: no sound, no new attempt.
    // (RespawnManager's own returns count an attempt and put every object back, so the ball is moved directly.)
    public static void Place(CC_ELEMENTO player, Transform point)
    {
        if (player == null || point == null) return;

        // what was done so far is kept, like at a checkpoint, and a later fall comes back HERE
        RespawnManager respawn = RespawnManager.Instance;
        if (respawn != null)
        {
            respawn.CommitAll();
            respawn.SetReturnPoint(point.position, point.rotation);
        }

        player.Respawn(point.position, point.rotation, player.CurrentPower, true);

        // it may have left a gravity shaft upside down
        GravityShaft.Reapply(player);
    }
}
