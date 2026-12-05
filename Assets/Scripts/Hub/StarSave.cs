using System.Collections.Generic;
using UnityEngine;

// Reads the stars the player has earned. It does NOT write them: LevelManager already saves
// each level's stars under the key "Stars_<scene name>" (0 to 3).
//
// One total for the whole game: every level of every world counts toward the same number.
//
//   int total = StarSave.GetTotal(listOfSceneNames);   // the hub total
//   int one   = StarSave.Get("W1_L03_OneWay");         // one level
//
// Not for use inside Update: it reads PlayerPrefs once per scene name. Call it when the hub
// loads, or when a door needs to refresh.
public static class StarSave
{
    // The save key LevelManager uses (same pattern as "BestTime_<scene>")
    public static string Key(string sceneName)
    {
        return "Stars_" + sceneName;
    }

    // Stars earned in one level (0 if never finished)
    public static int Get(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return 0;

        return Mathf.Clamp(PlayerPrefs.GetInt(Key(sceneName), 0), 0, 3);
    }

    // Sum of the stars of every scene in the list
    public static int GetTotal(IList<string> sceneNames)
    {
        if (sceneNames == null) return 0;

        int total = 0;

        for (int i = 0; i < sceneNames.Count; i++)
            total += Get(sceneNames[i]);

        return total;
    }
}
