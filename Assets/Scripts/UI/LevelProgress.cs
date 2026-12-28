using UnityEngine;

// ONE place that reads the progress of a level, a world or the whole game (read only, no new save keys):
//   Chips     = LevelManager.GetSavedStars   ("Stars_<scene>")
//   Diamonds  = Diamond.CountCollected       ("Diamond_<scene>_<id>")
//   Best time = "BestTime_<scene>"           (a level with a best time is finished)
//   Atom      = WorldData.Atoms (which level has one) + NoteLibrary.IsRecovered (found or not)
//
// It reads the save file, so call it when a screen opens or changes world, never every frame.
public static class LevelProgress
{
    public struct Level
    {
        public int Chips;          // 0 to 3
        public int Diamonds;       // 0 to Diamond.PerLevel
        public float BestTime;     // -1 = never finished
        public bool Finished;
        public bool Installed;     // the scene is in the Build Settings
        public bool HasAtom;
        public int Note;           // the note number of its atom (0 = no atom)
        public bool AtomFound;
    }

    public struct Totals
    {
        public int Chips, ChipsMax;
        public int Diamonds, DiamondsMax;
        public int Atoms, AtomsMax;
        public int Levels;         // the levels that count (installed ones)
        public int Finished;       // how many of them are finished

        // everything there is to do in the levels: finish them, chips, diamonds, atoms (0 to 100, 100 only when all is done)
        public int Percent
        {
            get
            {
                int done = Finished + Chips + Diamonds + Atoms;
                int all = Levels + ChipsMax + DiamondsMax + AtomsMax;
                return all == 0 || done == 0 ? 0 : Mathf.Clamp(done * 100 / all, 1, 100);
            }
        }
    }

    public const int ChipsPerLevel = 3;

    // fresh: pretend nothing was ever played (Testing only, the save is not touched)
    public static Level Read(WorldData world, int index, bool fresh = false)
    {
        Level level = new Level { BestTime = -1f };
        if (world == null) return level;

        string scene = world.SceneName(index);
        level.Installed = Application.CanStreamedLevelBeLoaded(scene);
        level.HasAtom = world.TryGetAtom(index, out level.Note);

        if (fresh) return level;

        level.Chips = LevelManager.GetSavedStars(scene);
        level.Diamonds = Diamond.CountCollected(scene);
        level.BestTime = SaveFile.GetFloat("BestTime_" + scene, -1f);   // same key as LevelManager
        level.Finished = SaveFile.HasKey("BestTime_" + scene);
        level.AtomFound = level.HasAtom && NoteLibrary.IsRecovered(level.Note);
        return level;
    }

    // into: at least world.LevelCount long. Only installed levels count in the totals
    // (same rule as the SECTORS page, "Count Only Built Levels").
    public static Totals ReadWorld(WorldData world, Level[] into, bool fresh = false)
    {
        Totals totals = new Totals();
        if (world == null || into == null) return totals;

        int count = Mathf.Min(world.LevelCount, into.Length);
        for (int i = 0; i < count; i++)
        {
            into[i] = Read(world, i, fresh);
            Add(ref totals, into[i]);
        }

        return totals;
    }

    // the whole game: every world added up (installed levels only), and the diamonds of the hub
    public static Totals GameTotals(WorldData[] worlds)
    {
        Totals totals = new Totals();
        if (worlds == null) return totals;

        foreach (WorldData world in worlds)
        {
            if (world == null) continue;
            for (int i = 0; i < world.LevelCount; i++)
                Add(ref totals, Read(world, i));
        }

        totals.Diamonds += Diamond.CountCollected(Diamond.HubScene);
        totals.DiamondsMax += Diamond.HubPlaced;

        return totals;
    }

    private static void Add(ref Totals totals, Level level)
    {
        if (!level.Installed) return;

        totals.Levels++;
        if (level.Finished) totals.Finished++;
        totals.Chips += level.Chips;
        totals.ChipsMax += ChipsPerLevel;
        totals.Diamonds += level.Diamonds;
        totals.DiamondsMax += Diamond.PerLevel;

        if (!level.HasAtom) return;
        totals.AtomsMax++;
        if (level.AtomFound) totals.Atoms++;
    }

    // same style as the HUD and the cabinet menu (cut to hundredths); below 0 = never finished
    public static string FormatTime(float time)
    {
        if (time < 0f) return "-:--.--";

        int centis = (int)(time * 100f + 0.001f);
        return (centis / 6000) + ":" + (centis / 100 % 60).ToString("00") + "." + (centis % 100).ToString("00");
    }
}
