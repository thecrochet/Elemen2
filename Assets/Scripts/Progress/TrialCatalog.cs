using System;
using UnityEngine;

// The list of the TRIALS (the achievements). One asset for the whole game: Assets/Data/TrialCatalog.
// To add one of a kind that exists: add a line HERE, in the Inspector. No code.
//
// Never change an Id once players have the game: the save file remembers it.
[CreateAssetMenu(menuName = "Elemento/Trial Catalog", fileName = "TrialCatalog")]
public class TrialCatalog : ScriptableObject
{
    // saved in the asset as numbers: only add at the END, never reorder
    public enum TrialKind
    {
        Tutorial,       // the tutorial is finished
        Power,          // Power is owned forever
        Chips,          // Target chips, in the whole game
        WorldChips,     // Target chips of World
        Diamonds,       // Target diamonds found (hub included), not the ones left to spend
        PerfectLevel,   // Target levels with all their chips, all their diamonds and their atom (only levels that have one)
        RaceAtom,       // the atom of Race is won
        Skins,          // Target skins owned (the base one counts)
        CleanLevels,    // Target different levels finished without dying
        CleanChain,     // Target levels that follow each other, without dying, from one to the next with NEXT LEVEL
        CleanLevel,     // the level Level of World finished without dying
        Deaths          // die Target times in levels
    }

    [Serializable]
    public class Trial
    {
        [Tooltip("Unique, never change it: it is saved under Trial_<Id>.")]
        public string Id = "new_trial";
        public string Name = "NEW TRIAL";
        [Tooltip("{0} = the number to reach, {1} = the world name, {2} = its boss name (World, or the world of Race).")]
        [TextArea(1, 2)] public string Text = "";
        public TrialKind Kind;
        [Tooltip("The number to reach. 0 = everything there is (all the chips of the world, all the diamonds...).")]
        [Min(0)] public int Target = 1;

        [Header("Only for the kinds that need it")]
        [Tooltip("World Chips, Clean Level. Also any kind whose Text uses {1} or {2}.")]
        public WorldData World;
        [Tooltip("Clean Level: 1 = the first level of the world.")]
        [Min(1)] public int Level = 1;
        [Tooltip("Race Atom.")]
        public HubRaceData Race;
        [Tooltip("Power.")]
        public PowerUpType Power = PowerUpType.None;
    }

    [Tooltip("The worlds that count (levels that are not in the build are skipped).")]
    public WorldData[] Worlds = new WorldData[0];
    public SkinCatalog Skins;

    [Tooltip("In the order of the page.")]
    public Trial[] Trials = new Trial[0];

    public int Count => Trials != null ? Trials.Length : 0;

#if UNITY_EDITOR
    private void OnValidate()
    {
        for (int i = 0; i < Count; i++)
        {
            if (string.IsNullOrEmpty(Trials[i].Id)) Debug.LogWarning("TrialCatalog: trial " + i + " has no Id.", this);
            for (int k = i + 1; k < Count; k++)
                if (Trials[i].Id == Trials[k].Id) Debug.LogWarning("TrialCatalog: the Id '" + Trials[i].Id + "' is used twice.", this);
        }
    }
#endif
}
