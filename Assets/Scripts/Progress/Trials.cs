using UnityEngine;
using Kind = TrialCatalog.TrialKind;
using Trial = TrialCatalog.Trial;

// Which trials are won, and how far the others are. Everything is read from the progress of the save file being played.
//
// KEYS: "Trial_<Id>"     1 = won, its card was not shown yet. 2 = won and shown
//       "Trials_Started" missing = this file never met the trials. 1 = what an old save had already earned waits for ONE card. 2 = normal
//
// It reads many keys: call Check at a few moments (TrialCard does it), never every frame.
public static class Trials
{
    private const string WonKey = "Trial_";
    private const string StartedKey = "Trials_Started";

    // set by the TrialCard of the scene
    public static TrialCatalog Catalog { get; set; }

    // goes up at each win: the card and the page know they must read again
    public static int Version { get; private set; }

    public struct Progress
    {
        public int Value;
        public int Target;
    }

    // One round of reading: the totals of the game are only added up once
    public class Reading
    {
        private readonly TrialCatalog _catalog;
        private LevelProgress.Totals _game;
        private bool _hasGame;

        public Reading(TrialCatalog catalog) { _catalog = catalog; }

        private LevelProgress.Totals Game
        {
            get
            {
                if (!_hasGame) _game = LevelProgress.GameTotals(_catalog.Worlds);
                _hasGame = true;
                return _game;
            }
        }

        public Progress Of(Trial trial)
        {
            Progress p = new Progress { Target = trial.Target };
            int all = 1;   // Target 0 = this many

            switch (trial.Kind)
            {
                case Kind.Tutorial: p.Value = One(SaveFile.IsTutorialDone(SaveFile.Current)); break;
                case Kind.Power: p.Value = One(PowerSave.Has(trial.Power)); break;
                case Kind.RaceAtom: p.Value = One(trial.Race != null && trial.Race.HasBest); break;   // the race is won (it gives no atom any more)
                case Kind.CleanLevel: p.Value = One(trial.World != null && TrialRun.IsClean(trial.World.SceneName(trial.Level - 1))); break;
                case Kind.CleanChain: p.Value = TrialRun.Chain; break;
                case Kind.Deaths: p.Value = TrialRun.Deaths; break;
                case Kind.Chips: p.Value = Game.Chips; all = Game.ChipsMax; break;
                case Kind.Diamonds: p.Value = Game.Diamonds; all = Game.DiamondsMax; break;
                case Kind.WorldChips: p.Value = WorldChips(trial.World, out all); break;
                case Kind.PerfectLevel: p.Value = PerfectLevels(out all); break;
                case Kind.CleanLevels: p.Value = CleanLevels(out all); break;
                case Kind.Skins: p.Value = Skins(out all); break;
            }

            if (p.Target <= 0) p.Target = Mathf.Max(1, all);
            return p;
        }

        private static int One(bool yes) => yes ? 1 : 0;

        private static int WorldChips(WorldData world, out int all)
        {
            all = 0;
            if (world == null) return 0;
            LevelProgress.Totals totals = LevelProgress.ReadWorld(world, new LevelProgress.Level[world.LevelCount]);
            all = totals.ChipsMax;
            return totals.Chips;
        }

        private int PerfectLevels(out int all)
        {
            all = 0;
            int count = 0;
            foreach (WorldData world in _catalog.Worlds)
            {
                if (world == null) continue;
                for (int i = 0; i < world.LevelCount; i++)
                {
                    if (!world.TryGetAtom(i, out _)) continue;
                    LevelProgress.Level level = LevelProgress.Read(world, i);
                    if (!level.Installed) continue;
                    all++;
                    if (level.AtomFound && level.Chips >= LevelProgress.ChipsPerLevel && level.Diamonds >= Diamond.PerLevel) count++;
                }
            }
            return count;
        }

        private int CleanLevels(out int all)
        {
            all = Game.Levels;
            int count = 0;
            foreach (WorldData world in _catalog.Worlds)
            {
                if (world == null) continue;
                for (int i = 0; i < world.LevelCount; i++)
                    if (TrialRun.IsClean(world.SceneName(i))) count++;
            }
            return count;
        }

        private int Skins(out int all)
        {
            all = _catalog.Skins != null ? _catalog.Skins.Count : 0;
            int count = 0;
            for (int i = 0; i < all; i++)
                if (_catalog.Skins.IsOwned(i)) count++;
            return count;
        }
    }

    public static bool IsWon(Trial trial) => SaveFile.GetInt(WonKey + trial.Id, 0) > 0;

    // Looks at every trial that is not won yet. Nothing is written in an empty file: it must stay empty in the title.
    public static void Check()
    {
        if (Catalog == null || TrialRun.IsReplay || !SaveFile.HasProgress(SaveFile.Current)) return;

        Reading reading = new Reading(Catalog);
        int won = 0;
        foreach (Trial trial in Catalog.Trials)
        {
            if (IsWon(trial)) continue;
            Progress p = reading.Of(trial);
            if (p.Value < p.Target) continue;
            Win(trial);
            won++;
        }

        bool first = !SaveFile.HasKey(StartedKey);
        if (first) SaveFile.SetInt(StartedKey, won > 0 ? 1 : 2);
        if (first || won > 0) SaveFile.Save();
    }

    // At a death: only the trials that count them, the retry must stay instant
    public static void CheckDeaths()
    {
        if (Catalog == null || TrialRun.IsReplay) return;

        int deaths = TrialRun.Deaths;
        foreach (Trial trial in Catalog.Trials)
        {
            if (trial.Kind != Kind.Deaths || deaths < Mathf.Max(1, trial.Target) || IsWon(trial)) continue;
            Win(trial);
            SaveFile.Save();
        }
    }

    // At a clean finish: the chain is not in the save file, so its win is written at once. The caller saves.
    internal static void WinChains(int chain)
    {
        if (Catalog == null) return;

        foreach (Trial trial in Catalog.Trials)
            if (trial.Kind == Kind.CleanChain && chain >= Mathf.Max(1, trial.Target) && !IsWon(trial)) Win(trial);
    }

    private static void Win(Trial trial)
    {
        SaveFile.SetInt(WonKey + trial.Id, 1);
        Version++;
    }

    // ------------------------------------------------------------------
    // THE CARDS STILL TO SHOW
    // ------------------------------------------------------------------
    // null = nothing. together > 1 = ONE card for that many trials (what an old save had already earned)
    public static Trial NextToShow(out int together)
    {
        together = 0;
        if (Catalog == null) return null;

        Trial next = null;
        foreach (Trial trial in Catalog.Trials)
        {
            if (SaveFile.GetInt(WonKey + trial.Id, 0) != 1) continue;
            next ??= trial;
            together++;
        }
        if (SaveFile.GetInt(StartedKey, 2) != 1) together = Mathf.Min(together, 1);
        return next;
    }

    public static void MarkShown(Trial shown, bool together)
    {
        foreach (Trial trial in Catalog.Trials)
            if ((together || trial == shown) && SaveFile.GetInt(WonKey + trial.Id, 0) == 1) SaveFile.SetInt(WonKey + trial.Id, 2);

        SaveFile.SetInt(StartedKey, 2);
        SaveFile.Save();
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // TESTING (the context menus of TrialsPanel)
    // ------------------------------------------------------------------
    internal static void TestWin(Trial trial)
    {
        if (IsWon(trial)) return;
        Win(trial);
        SaveFile.Save();
    }

    // What the progress of the file already earns comes back at the next check, with one card, like an old save
    internal static void TestForgetAll()
    {
        foreach (Trial trial in Catalog.Trials) SaveFile.DeleteKey(WonKey + trial.Id);
        SaveFile.DeleteKey(StartedKey);
        TrialRun.Forget(Catalog.Worlds);
        SaveFile.Save();
        Version++;
    }
#endif
}
