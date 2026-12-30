using UnityEngine;

// One asset per world: everything the level select screen shows for it.
// Create it with: right-click in the Project window > Create > Elemento > World Data.
[CreateAssetMenu(fileName = "World_New", menuName = "Elemento/World Data")]
public class WorldData : ScriptableObject
{
    // a level that hides an Atom, and which story note that atom gives back
    [System.Serializable]
    public struct AtomEntry
    {
        [Tooltip("Level number, 1 = the first level of the world.")]
        [Min(1)] public int Level;
        [Tooltip("The Note Number typed on the Atom of that level (1 to 30).")]
        [Range(1, 30)] public int NoteNumber;
    }

    [Header("Screen text")]
    public string AlertLine = "SYSTEM ALERT // 001";
    [Tooltip("The name of the WORLD only: level list, Sectors, race card, trials. The place and the boss have their own fields.")]
    public string Title = "MELTDOWN";
    [Tooltip("The name of the place: big on the card shown when the world opens in the hub, and on a lost note of the Archive. Empty = Title.")]
    public string PlaceName = "";
    public string Subtitle = "THERMAL PROTECTION FAILURE";
    [Tooltip("The middle line of the card shown when this world opens in the hub (between Title and Subtitle).")]
    public string UnlockLine = "SYSTEM ACTIVATED";
    public string StatusLine = "PROCESS STATUS: CRITICAL";
    public string Folder = "C:\\HEATSINK";
    public Color Color = new Color(1f, 0.45f, 0.25f);

    [Header("Boss (alert card, trials)")]
    [Tooltip("Empty = the alert card keeps the title typed on it.")]
    public string BossName = "";
    [Tooltip("The line under the boss name on the alert card. Empty = the text typed on the card.")]
    public string BossLine1 = "";
    [Tooltip("The blinking line of the alert card. Empty = the text typed on the card.")]
    public string BossLine2 = "";

    [Header("Levels")]
    [Min(1)] public int LevelCount = 20;

    // scene name = prefix + two digits: W1_L01, W1_L02...
    public string ScenePrefix = "W1_L";

    // optional: names shown on screen, in order. Empty or missing = only the number
    public string[] LevelNames;

    [Tooltip("The levels that hide an Atom. Filled by Elemento > Level > Refresh Atom List (it opens the scenes to read them).")]
    public AtomEntry[] Atoms;

    public string SceneName(int index)
    {
        return ScenePrefix + (index + 1).ToString("00");
    }

    // "14_NAME", or only "15" when the level has no name yet
    public string DisplayName(int index)
    {
        string number = (index + 1).ToString("00");
        bool hasName = LevelNames != null && index < LevelNames.Length && !string.IsNullOrEmpty(LevelNames[index]);
        return hasName ? number + "_" + LevelNames[index].ToUpperInvariant().Replace(' ', '_') : number;
    }

    // index: 0 = first level. note: the Note Number of its atom.
    public bool TryGetAtom(int index, out int note)
    {
        note = 0;
        if (Atoms == null) return false;

        for (int i = 0; i < Atoms.Length; i++)
        {
            if (Atoms[i].Level != index + 1) continue;
            note = Atoms[i].NoteNumber;
            return true;
        }

        return false;
    }
}
