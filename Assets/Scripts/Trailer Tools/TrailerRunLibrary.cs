#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Elemento.TrailerTools
{
    // The keys of the run recorder. Change them in Elemento > Trailer Batch Recorder > Keys.
    // F3 = debug overlay, F5 / F6 = Player Lab, F7 / F8 / F9 = Marketing Cam: do not use those.
    public static class TrailerKeys
    {
        public const Key DefaultDiamonds = Key.F2;
        public const Key DefaultFast = Key.F4;
        public const Key DefaultClip = Key.F11;
        public const Key DefaultStop = Key.F12;

        public static Key Diamonds = DefaultDiamonds;
        public static Key Fast = DefaultFast;
        public static Key Clip = DefaultClip;
        public static Key Stop = DefaultStop;

        private const string Prefix = "Elemento.TrailerTools.Key.";

        public static void Load()
        {
#if UNITY_EDITOR
            Diamonds = (Key)UnityEditor.EditorPrefs.GetInt(Prefix + "Diamonds", (int)DefaultDiamonds);
            Fast = (Key)UnityEditor.EditorPrefs.GetInt(Prefix + "Fast", (int)DefaultFast);
            Clip = (Key)UnityEditor.EditorPrefs.GetInt(Prefix + "Clip", (int)DefaultClip);
            Stop = (Key)UnityEditor.EditorPrefs.GetInt(Prefix + "Stop", (int)DefaultStop);
#endif
        }

        public static void Save()
        {
#if UNITY_EDITOR
            UnityEditor.EditorPrefs.SetInt(Prefix + "Diamonds", (int)Diamonds);
            UnityEditor.EditorPrefs.SetInt(Prefix + "Fast", (int)Fast);
            UnityEditor.EditorPrefs.SetInt(Prefix + "Clip", (int)Clip);
            UnityEditor.EditorPrefs.SetInt(Prefix + "Stop", (int)Stop);
#endif
        }

        public static void ResetToDefaults()
        {
            Diamonds = DefaultDiamonds;
            Fast = DefaultFast;
            Clip = DefaultClip;
            Stop = DefaultStop;
            Save();
        }

        // null = no problem
        public static string FindConflict()
        {
            Key[] mine = { Diamonds, Fast, Clip, Stop };

            for (int i = 0; i < mine.Length; i++)
            {
                switch (mine[i])
                {
                    case Key.F3: return "F3 is the debug overlay.";
                    case Key.F5:
                    case Key.F6: return mine[i] + " is used by the Player Lab.";
                    case Key.F7:
                    case Key.F8:
                    case Key.F9: return mine[i] + " is used by the Marketing Cam.";
                }

                for (int k = i + 1; k < mine.Length; k++)
                {
                    if (mine[i] != Key.None && mine[i] == mine[k])
                        return mine[i] + " is used twice.";
                }
            }

            return null;
        }
    }

    // The short description of one replay file (reading the whole file takes long, so this is remembered)
    [Serializable]
    public class RunInfo
    {
        public string file;
        public long size;
        public long writeTicks;

        public float duration;          // length of the replay
        public float clock;             // seconds the level clock really ran (time orbs NOT counted)
        public float levelTime;         // the official time (time orbs counted). 0 = unknown (older file)
        public int stars = -1;          // chips. -1 = unknown
        public int diamonds = -1;       // -1 = unknown (older file)
        public int diamondsTotal = 3;
        public bool hasPlayer = true;
        public float clipStart;
        public float clipDuration;

        public float BestKnownTime => levelTime > 0f ? levelTime : clock;
    }

    public enum RunMatch
    {
        NotChecked = 0,
        Ok = 1,
        Outdated = 2
    }

    // What we saw the last time this file was replayed on this computer
    [Serializable]
    public class RunStatus
    {
        public string file;
        public long size;
        public RunMatch match;
        public string note = "";
        public float driftSeconds;
        public float levelTime;
        public int stars = -1;
        public int diamonds = -1;
    }

    public struct RunLogLine
    {
        public string date;
        public string level;
        public string type;
        public string time;
        public string clock;
        public string chips;
        public string diamonds;
        public string kept;
        public string note;
    }

    // Everything about the replay FILES: where they are, which run is the best, the run log, what still matches.
    public static class TrailerRunLibrary
    {
        private const string FolderName = "TrailerReplays";
        private const string LogPrefix = "run_log_";
        private const string LogHeader = "date,level,type,time,clock_without_orbs,chips,diamonds,kept,note";

        [Serializable]
        private class IndexFile
        {
            public List<RunInfo> infos = new List<RunInfo>();
            public List<RunStatus> statuses = new List<RunStatus>();
        }

        private static IndexFile s_Index;
        private static bool s_IndexDirty;

        // ------------------------------------------------------------------
        // FOLDERS
        // ------------------------------------------------------------------
        // NEXT TO the Assets folder, never inside: files in Assets/StreamingAssets go in every build.
        public static string Folder => Path.Combine(ProjectRoot, FolderName);

        // where the first version of the tool saved the runs
        public static string OldFolder => Path.Combine(Application.streamingAssetsPath, FolderName);

        private static string ProjectRoot
        {
            get
            {
                DirectoryInfo parent = Directory.GetParent(Application.dataPath);
                return parent != null ? parent.FullName : Application.dataPath;
            }
        }

        // UserSettings is already ignored by Git: this file is only for this computer
        private static string IndexPath => Path.Combine(ProjectRoot, "UserSettings", "TrailerRunIndex.json");

        // ------------------------------------------------------------------
        // INFO OF ONE FILE
        // ------------------------------------------------------------------
        // null = the file does not exist or is broken
        public static RunInfo GetInfo(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

            LoadIndex();

            FileInfo disk = new FileInfo(path);
            string name = disk.Name;
            int index = s_Index.infos.FindIndex(i => string.Equals(i.file, name, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                RunInfo known = s_Index.infos[index];
                if (known.size == disk.Length && known.writeTicks == disk.LastWriteTimeUtc.Ticks)
                    return known;
            }

            if (!TrailerReplayManager.TryLoadReplayFromFile(path, out ReplayFileData data)) return null;

            RunInfo info = Describe(data);
            info.file = name;
            info.size = disk.Length;
            info.writeTicks = disk.LastWriteTimeUtc.Ticks;

            if (index >= 0)
                s_Index.infos[index] = info;
            else
                s_Index.infos.Add(info);

            s_IndexDirty = true;
            return info;
        }

        public static RunInfo Describe(ReplayFileData data)
        {
            float step = Mathf.Max(0.0001f, data.fixedDeltaTime);
            float duration = data.durationSeconds > 0f
                ? data.durationSeconds
                : (data.frames != null ? data.frames.Length * step : 0f);

            return new RunInfo
            {
                duration = duration,
                clock = data.clockSeconds > 0f ? data.clockSeconds : CountClock(data.frames, step),
                levelTime = data.hasResult ? data.levelTime : 0f,
                stars = data.hasResult ? data.stars : -1,
                diamonds = data.hasResult ? data.diamonds : -1,
                diamondsTotal = data.hasResult ? data.diamondsTotal : 3,
                hasPlayer = data.HasPlayer,
                clipStart = Mathf.Max(0f, data.ClipStartTime),
                clipDuration = data.ClipDuration > 0f ? data.ClipDuration : duration
            };
        }

        public static float CountClock(ReplayFrame[] frames, float fixedDeltaTime)
        {
            if (frames == null) return 0f;

            int count = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i].clockRunning) count++;
            }

            return count * fixedDeltaTime;
        }

        // ------------------------------------------------------------------
        // STATUS (does the run still match the level?)
        // ------------------------------------------------------------------
        // null = never replayed here, or the file changed since
        public static RunStatus GetStatus(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

            LoadIndex();

            FileInfo disk = new FileInfo(path);
            return s_Index.statuses.Find(s =>
                string.Equals(s.file, disk.Name, StringComparison.OrdinalIgnoreCase) && s.size == disk.Length);
        }

        public static void SetStatus(string path, RunStatus status)
        {
            if (string.IsNullOrEmpty(path) || status == null || !File.Exists(path)) return;

            FileInfo disk = new FileInfo(path);
            status.file = disk.Name;
            status.size = disk.Length;

            RemoveStatus(path);
            s_Index.statuses.Add(status);
            s_IndexDirty = true;
            SaveIndex();
        }

        public static void RemoveStatus(string path)
        {
            LoadIndex();
            string name = Path.GetFileName(path);

            if (s_Index.statuses.RemoveAll(s => string.Equals(s.file, name, StringComparison.OrdinalIgnoreCase)) > 0)
                s_IndexDirty = true;
        }

        public static void SaveIndex()
        {
            if (!s_IndexDirty || s_Index == null || !Application.isEditor) return;

            s_IndexDirty = false;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(IndexPath));
                File.WriteAllText(IndexPath, JsonUtility.ToJson(s_Index, false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TrailerTools] Could not save the run index: " + ex.Message);
            }
        }

        private static void LoadIndex()
        {
            if (s_Index != null) return;

            if (Application.isEditor && File.Exists(IndexPath))
            {
                try
                {
                    s_Index = JsonUtility.FromJson<IndexFile>(File.ReadAllText(IndexPath));
                }
                catch (Exception)
                {
                    s_Index = null;   // a broken index is simply made again
                }
            }

            if (s_Index == null)
                s_Index = new IndexFile();
        }

        // ------------------------------------------------------------------
        // WHICH RUN IS BETTER
        // ------------------------------------------------------------------
        // Diamonds run (slot 1): more diamonds first, then the faster time.
        // Fast run (slot 2): only the time.
        // A run that no longer matches the level always loses.
        public static bool IsBetter(int slot, RunInfo candidate, RunInfo old, RunStatus oldStatus, out string reason)
        {
            if (old == null)
            {
                reason = "first run";
                return true;
            }

            if (oldStatus != null && oldStatus.match == RunMatch.Outdated)
            {
                reason = "the old run no longer matched the level";
                return true;
            }

            if (slot == 1)
            {
                int oldDiamonds = old.diamonds >= 0 ? old.diamonds : (oldStatus != null ? oldStatus.diamonds : -1);

                if (oldDiamonds >= 0 && candidate.diamonds != oldDiamonds)
                {
                    bool more = candidate.diamonds > oldDiamonds;
                    reason = string.Format(CultureInfo.InvariantCulture, "{0} diamonds vs {1}", candidate.diamonds, oldDiamonds);
                    return more;
                }

                // an older file that never said how many diamonds it has: a complete run replaces it
                if (oldDiamonds < 0)
                {
                    bool complete = candidate.diamonds >= candidate.diamondsTotal;
                    reason = complete ? "all diamonds (the old run did not say)" : "not all diamonds";
                    return complete;
                }
            }

            // compare the same kind of time on both sides
            float oldOfficial = old.levelTime > 0f ? old.levelTime : (oldStatus != null ? oldStatus.levelTime : 0f);
            bool official = candidate.levelTime > 0f && oldOfficial > 0f;
            float a = official ? candidate.levelTime : candidate.clock;
            float b = official ? oldOfficial : old.clock;

            reason = string.Format(CultureInfo.InvariantCulture, "{0:F2}s vs {1:F2}s", a, b);
            return a < b;
        }

        // ------------------------------------------------------------------
        // CHIP TIMES
        // ------------------------------------------------------------------
        // The rule of STAR_TIMES.md: 3 chips = fast x 1.15, 2 chips = fast x 1.6 (both rounded up to 0.5 s),
        // 1 chip = 2 chips x 2. "fastClock" is the time WITHOUT orbs, so 3 chips never need a time orb.
        public static void SuggestStarTimes(float fastClock, out float three, out float two, out float one)
        {
            three = RoundUpHalf(fastClock * 1.15f);
            two = RoundUpHalf(fastClock * 1.6f);
            one = two * 2f;
        }

        private static float RoundUpHalf(float seconds)
        {
            return Mathf.Ceil(seconds * 2f - 0.001f) * 0.5f;
        }

        // ------------------------------------------------------------------
        // RUN LOG (one line per finished run, opens in Excel)
        // ------------------------------------------------------------------
        // One file per person, so two people never get a Git conflict in it
        public static string MyLogPath
        {
            get
            {
                string who = TrailerReplayManager.SanitizeClipSuffix(Environment.UserName);
                return Path.Combine(Folder, LogPrefix + (string.IsNullOrEmpty(who) ? "me" : who) + ".csv");
            }
        }

        public static void AppendLog(string level, int slot, RunInfo run, bool kept, string note)
        {
            try
            {
                Directory.CreateDirectory(Folder);

                StringBuilder line = new StringBuilder();
                if (!File.Exists(MyLogPath)) line.AppendLine(LogHeader);

                line.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',');
                line.Append(level).Append(',');
                line.Append(slot == 1 ? "diamonds" : "fast").Append(',');
                line.Append(run.BestKnownTime.ToString("F2", CultureInfo.InvariantCulture)).Append(',');
                line.Append(run.clock.ToString("F2", CultureInfo.InvariantCulture)).Append(',');
                line.Append(run.stars >= 0 ? run.stars.ToString(CultureInfo.InvariantCulture) : "?").Append(',');
                line.Append(run.diamonds.ToString(CultureInfo.InvariantCulture)).Append(" of ")
                    .Append(run.diamondsTotal.ToString(CultureInfo.InvariantCulture)).Append(',');
                line.Append(kept ? "yes" : "no").Append(',');
                line.AppendLine((note ?? string.Empty).Replace(',', ' '));

                File.AppendAllText(MyLogPath, line.ToString());
            }
            catch (Exception ex)
            {
                // for example the file is open in Excel: the run itself must still be saved
                Debug.LogWarning("[TrailerTools] The run log could not be written: " + ex.Message);
            }
        }

        // Newest first, everybody's log together
        public static List<RunLogLine> ReadLog(int maxLines)
        {
            List<RunLogLine> lines = new List<RunLogLine>();
            if (!Directory.Exists(Folder)) return lines;

            foreach (string file in Directory.GetFiles(Folder, LogPrefix + "*.csv"))
            {
                string[] rows;
                try
                {
                    rows = File.ReadAllLines(file);
                }
                catch (IOException)
                {
                    continue;
                }

                for (int i = 1; i < rows.Length; i++)
                {
                    string[] cells = rows[i].Split(',');
                    if (cells.Length < 9) continue;

                    lines.Add(new RunLogLine
                    {
                        date = cells[0],
                        level = cells[1],
                        type = cells[2],
                        time = cells[3],
                        clock = cells[4],
                        chips = cells[5],
                        diamonds = cells[6],
                        kept = cells[7],
                        note = cells[8]
                    });
                }
            }

            lines.Sort((a, b) => string.CompareOrdinal(b.date, a.date));

            if (lines.Count > maxLines)
                lines.RemoveRange(maxLines, lines.Count - maxLines);

            return lines;
        }
    }
}
#endif
