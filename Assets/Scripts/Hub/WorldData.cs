using UnityEngine;

// One asset per world: everything the level select screen shows for it.
// Create it with: right-click in the Project window > Create > Elemento > World Data.
[CreateAssetMenu(fileName = "World_New", menuName = "Elemento/World Data")]
public class WorldData : ScriptableObject
{
    [Header("Screen text")]
    public string AlertLine = "SYSTEM ALERT // 001";
    public string Title = "OVERHEAT";
    public string Subtitle = "THERMAL PROTECTION FAILURE";
    public string StatusLine = "PROCESS STATUS: CRITICAL";
    public string Folder = "C:\\FIRE";
    public Color Color = new Color(1f, 0.45f, 0.25f);

    [Header("Levels")]
    [Min(1)] public int LevelCount = 20;

    // scene name = prefix + two digits: W1_L01, W1_L02...
    public string ScenePrefix = "W1_L";

    // optional: names shown on screen, in order. Empty or missing = LEVEL
    public string[] LevelNames;

    public string SceneName(int index)
    {
        return ScenePrefix + (index + 1).ToString("00");
    }

    public string DisplayName(int index)
    {
        bool hasName = LevelNames != null && index < LevelNames.Length && !string.IsNullOrEmpty(LevelNames[index]);
        string levelName = hasName ? LevelNames[index] : "LEVEL";
        return (index + 1).ToString("00") + "_" + levelName.ToUpperInvariant().Replace(' ', '_');
    }
}
