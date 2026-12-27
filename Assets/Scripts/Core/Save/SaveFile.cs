using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// The 3 save files of the game. ALL the progress goes through here: times, chips, diamonds, atoms, notes, powers,
// hub doors, power cards, skins. It has the same functions as PlayerPrefs, so the keys did not change:
//
//   SaveFile.SetInt("Stars_W1_L01", 3);   // writes in the file being played
//   SaveFile.Save();                      // written on the disk at the end of this frame
//   SaveFile.GetInt("Stars_W1_L01", 0);
//
// The OPTIONS (volumes, sticks, vibration, timer, flashes) stay in PlayerPrefs: they are shared by the 3 files.
//
// WHERE IT IS
//   PC build : <persistentDataPath>/Saves/file1.sav + file1.bak (the backup)
//   Editor   : the same place in Saves_Editor, so testing in Unity never touches the saves of a build
//   Web      : in the storage of the browser (localStorage, SaveStorage.jslib), also with a backup. NOT in PlayerPrefs:
//              Unity ties PlayerPrefs to the address of the build, so each new upload on itch.io would lose the saves.
//              If the browser refuses localStorage, PlayerPrefs is used.
//
// THE BACKUP: each time a file is written, the version just before becomes the backup. A damaged file is noticed
// (its control number is wrong): the backup is loaded and the damaged file is kept aside, as file1.damaged.
//
// To read ANOTHER file without playing it (the file list of the title):
//   using (SaveFile.LookAt(2)) { int notes = NoteLibrary.RecoveredCount(); }
public static class SaveFile
{
    public const int Count = 3;

    private const string Header = "EKA87-SAVE 1 ";
    private const string CurrentKey = "SaveFile_Current";       // the last file played
    private const string OldCopiedKey = "SaveFile_OldCopied";   // PlayerPrefs: the old single save was copied into file 1

    // ------------------------------------------------------------------
    // WHAT IS WRITTEN
    // ------------------------------------------------------------------
    [Serializable] private class IntEntry { public string k; public int v; }
    [Serializable] private class FloatEntry { public string k; public float v; }
    [Serializable] private class TextEntry { public string k; public string v; }

    [Serializable]
    private class Content
    {
        public List<IntEntry> ints = new List<IntEntry>();
        public List<FloatEntry> floats = new List<FloatEntry>();
        public List<TextEntry> texts = new List<TextEntry>();
    }

    // one file, in memory
    private class Data
    {
        public readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
        public readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
        public bool Dirty;      // changed since the last write
        public bool Restored;   // damaged, the backup was used (during this session)
        public bool Lost;       // damaged, and no good backup: it starts empty (during this session)

        public int KeyCount => Ints.Count + Floats.Count + Texts.Count;
    }

    private static readonly Data[] s_Files = new Data[Count + 1];   // 1 to 3, null = not read yet
    private static int s_Current;      // 0 = not known yet
    private static int s_Look;         // the file LookAt is reading (0 = none)
    private static bool s_Asked;       // Save() was called in this frame
    private static bool s_ErrorShown;

    // Goes up when the file being played is no longer the one the loaded scene was built with (another file, erased, replaced)
    public static int Stamp { get; private set; }

    // Unity can keep static values between Play sessions: start fresh
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ForgetMemory();
    }

    private static void ForgetMemory()
    {
        for (int i = 0; i < s_Files.Length; i++) s_Files[i] = null;
        s_Current = 0;
        s_Look = 0;
        s_Asked = false;
        s_ErrorShown = false;
        Stamp = 0;
    }

    // ------------------------------------------------------------------
    // THE FILES
    // ------------------------------------------------------------------

    // The file being played: 1, 2 or 3 (the last one used)
    public static int Current
    {
        get
        {
            if (s_Current == 0) s_Current = Mathf.Clamp(ReadCurrent(), 1, Count);
            return s_Current;
        }
    }

    // Play another file. The scene on screen still shows the old one: load a scene after this.
    public static void Use(int file)
    {
        if (!IsValid(file) || file == Current) return;

        SaveNow();   // the file we leave
        s_Current = file;
        Stamp++;
        StoreCurrent(file);
    }

    // Something was saved in it (a started tutorial counts)
    public static bool HasProgress(int file)
    {
        return IsValid(file) && Get(file).KeyCount > 0;
    }

    // The hub can be opened: the tutorial gave the wall jump (or an older save has a power or a finished level)
    public static bool IsTutorialDone(int file)
    {
        if (!IsValid(file)) return false;

        Data data = Get(file);
        if (data.Ints.TryGetValue("Unlocked_Electricity", out int electricity) && electricity == 1) return true;
        if (data.Ints.TryGetValue("Unlocked_Powers", out int powers) && powers != 0) return true;

        foreach (string key in data.Floats.Keys)
            if (key.StartsWith("BestTime_", StringComparison.Ordinal)) return true;

        return false;
    }

    public static bool AnyTutorialDone()
    {
        for (int file = 1; file <= Count; file++)
            if (IsTutorialDone(file)) return true;

        return false;
    }

    // This file was damaged and its backup was loaded instead (true until the game is closed)
    public static bool WasRestored(int file)
    {
        return IsValid(file) && Get(file).Restored;
    }

    // This file was damaged and so was its backup: it is empty now (true until the game is closed)
    public static bool WasLost(int file)
    {
        return IsValid(file) && Get(file).Lost;
    }

    // The target is replaced, its backup too
    public static bool Copy(int from, int to)
    {
        if (!IsValid(from) || !IsValid(to) || from == to || !HasProgress(from)) return false;

        Data source = Get(from);
        Data copy = new Data { Dirty = true };
        foreach (KeyValuePair<string, int> pair in source.Ints) copy.Ints[pair.Key] = pair.Value;
        foreach (KeyValuePair<string, float> pair in source.Floats) copy.Floats[pair.Key] = pair.Value;
        foreach (KeyValuePair<string, string> pair in source.Texts) copy.Texts[pair.Key] = pair.Value;

        DeleteStored(to);
        s_Files[to] = copy;
        if (to == Current) Stamp++;
        Write(to);
        return true;
    }

    // The file AND its backup. The options are kept.
    public static void Erase(int file)
    {
        if (!IsValid(file)) return;

        DeleteStored(file);
        s_Files[file] = new Data();
        if (file == Current) Stamp++;
        PlayerPrefs.Save();
    }

    // Until the end of the "using", every script reads this file instead of the one being played (reading only)
    public static Look LookAt(int file)
    {
        int before = s_Look;
        s_Look = IsValid(file) ? file : 0;
        return new Look(before);
    }

    public readonly struct Look : IDisposable
    {
        private readonly int _before;
        public Look(int before) { _before = before; }
        public void Dispose() { s_Look = _before; }
    }

    private static bool IsValid(int file) => file >= 1 && file <= Count;

    // ------------------------------------------------------------------
    // READ AND WRITE VALUES (same functions as PlayerPrefs)
    // ------------------------------------------------------------------
    private static Data Reading => Get(s_Look != 0 ? s_Look : Current);

    public static int GetInt(string key, int defaultValue = 0)
    {
        return Reading.Ints.TryGetValue(key, out int value) ? value : defaultValue;
    }

    public static float GetFloat(string key, float defaultValue = 0f)
    {
        return Reading.Floats.TryGetValue(key, out float value) ? value : defaultValue;
    }

    public static string GetString(string key, string defaultValue = "")
    {
        return Reading.Texts.TryGetValue(key, out string value) ? value : defaultValue;
    }

    public static bool HasKey(string key)
    {
        Data data = Reading;
        return data.Ints.ContainsKey(key) || data.Floats.ContainsKey(key) || data.Texts.ContainsKey(key);
    }

    public static void SetInt(string key, int value)
    {
        if (!CanWrite(key)) return;
        Data data = Get(Current);
        if (data.Ints.TryGetValue(key, out int old) && old == value) return;

        data.Floats.Remove(key);   // like PlayerPrefs: one key holds one value
        data.Texts.Remove(key);
        data.Ints[key] = value;
        data.Dirty = true;
    }

    public static void SetFloat(string key, float value)
    {
        if (!CanWrite(key)) return;
        Data data = Get(Current);
        if (data.Floats.TryGetValue(key, out float old) && old == value) return;

        data.Ints.Remove(key);
        data.Texts.Remove(key);
        data.Floats[key] = value;
        data.Dirty = true;
    }

    public static void SetString(string key, string value)
    {
        if (!CanWrite(key)) return;
        value = value ?? "";
        Data data = Get(Current);
        if (data.Texts.TryGetValue(key, out string old) && old == value) return;

        data.Ints.Remove(key);
        data.Floats.Remove(key);
        data.Texts[key] = value;
        data.Dirty = true;
    }

    public static void DeleteKey(string key)
    {
        if (!CanWrite(key)) return;
        Data data = Get(Current);
        bool removed = data.Ints.Remove(key);
        removed |= data.Floats.Remove(key);
        removed |= data.Texts.Remove(key);
        if (removed) data.Dirty = true;
    }

    private static bool CanWrite(string key)
    {
        if (s_Look == 0) return true;
        Debug.LogWarning("SaveFile: '" + key + "' was not saved, LookAt only reads.");
        return false;
    }

    // Written at the end of this frame: a level finish saves up to 6 things at once, this makes it one write.
    public static void Save()
    {
        if (Application.isPlaying && SaveFileRunner.IsAlive) s_Asked = true;
        else SaveNow();   // Editor tools, outside Play mode
    }

    // Written now, options included. Before quitting the game.
    public static void SaveNow()
    {
        s_Asked = false;
        if (Get(Current).Dirty) Write(Current);
        PlayerPrefs.Save();
    }

    // Called by SaveFileRunner at the end of each frame
    public static void WriteIfAsked()
    {
        if (!s_Asked) return;

        s_Asked = false;
        if (Get(Current).Dirty) Write(Current);
    }

    // ------------------------------------------------------------------
    // LOAD
    // ------------------------------------------------------------------
    private static Data Get(int file)
    {
        return s_Files[file] ?? (s_Files[file] = Load(file));
    }

    private static Data Load(int file)
    {
        string main = ReadStored(MainName(file));
        if (TryRead(main, out Data data)) return data;

        // no good main file: the backup
        if (TryRead(ReadStored(BackupName(file)), out data))
        {
            Debug.LogWarning("SaveFile: file " + file + (main == null ? " is missing" : " is damaged") + ", its backup is loaded.");
            if (main != null) WriteStored(DamagedName(file), main);
            WriteStored(MainName(file), ToText(data));   // the backup itself stays as it is
            data.Restored = true;
            return data;
        }

        if (main != null)
        {
            Debug.LogError("SaveFile: file " + file + " and its backup are both damaged. The file is empty now, the damaged one is kept.");
            WriteStored(DamagedName(file), main);
            DeleteStored(file);
        }

        data = new Data { Lost = main != null };

        // the first time only: the single save from before the 3 files
        if (file == 1 && PlayerPrefs.GetInt(OldCopiedKey, 0) == 0)
        {
            PlayerPrefs.SetInt(OldCopiedKey, 1);
            if (main == null)
            {
                OldSave.CopyInto(data.Ints, data.Floats, data.Texts);
                if (data.KeyCount > 0) WriteStored(MainName(file), ToText(data));
            }
            PlayerPrefs.Save();
        }

        return data;
    }

    private static bool TryRead(string text, out Data data)
    {
        data = null;
        if (string.IsNullOrEmpty(text) || !text.StartsWith(Header, StringComparison.Ordinal)) return false;

        int end = text.IndexOf('\n');
        if (end < 0) return false;

        string json = text.Substring(end + 1);
        if (text.Substring(Header.Length, end - Header.Length).Trim() != ControlNumber(json)) return false;

        try
        {
            Content content = JsonUtility.FromJson<Content>(json);
            if (content == null) return false;

            Data read = new Data();
            foreach (IntEntry entry in content.ints) read.Ints[entry.k] = entry.v;
            foreach (FloatEntry entry in content.floats) read.Floats[entry.k] = entry.v;
            foreach (TextEntry entry in content.texts) read.Texts[entry.k] = entry.v;
            data = read;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ToText(Data data)
    {
        Content content = new Content();
        foreach (KeyValuePair<string, int> pair in data.Ints) content.ints.Add(new IntEntry { k = pair.Key, v = pair.Value });
        foreach (KeyValuePair<string, float> pair in data.Floats) content.floats.Add(new FloatEntry { k = pair.Key, v = pair.Value });
        foreach (KeyValuePair<string, string> pair in data.Texts) content.texts.Add(new TextEntry { k = pair.Key, v = pair.Value });

        string json = JsonUtility.ToJson(content);
        return Header + ControlNumber(json) + "\n" + json;
    }

    // One wrong letter in the file changes this number (FNV-1a). It finds damage, it does not stop cheating.
    private static string ControlNumber(string text)
    {
        uint hash = 2166136261;
        unchecked
        {
            for (int i = 0; i < text.Length; i++) hash = (hash ^ text[i]) * 16777619;
        }
        return hash.ToString("x8");
    }

    // ------------------------------------------------------------------
    // WRITE
    // ------------------------------------------------------------------
    private static void Write(int file)
    {
        Data data = Get(file);
        if (WriteWithBackup(file, ToText(data))) data.Dirty = false;
    }

    private static string MainName(int file) => "file" + file + ".sav";
    private static string BackupName(int file) => "file" + file + ".bak";
    private static string DamagedName(int file) => "file" + file + ".damaged";

    private static void ShowError(Exception error)
    {
        if (s_ErrorShown) return;   // once, not at every save
        s_ErrorShown = true;
        Debug.LogError("SaveFile: the game could not be saved. " + error.Message);
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    // ---- web: the browser storage ----
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string SaveStorageGet(string key);   // null = nothing
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int SaveStorageSet(string key, string value);   // 0 = refused
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SaveStorageDelete(string key);

    // every game of itch.io shares the same storage: the name must be ours only. Never change it.
    private static string WebKey(string name) => "EKA87_SaveFile_" + name;

    private static int ReadCurrent() => int.TryParse(ReadStored("current"), out int file) ? file : 1;

    private static void StoreCurrent(int file)
    {
        WriteStored("current", file.ToString());
    }

    private static string ReadStored(string name)
    {
        string key = WebKey(name);
        string text = SaveStorageGet(key);
        if (!string.IsNullOrEmpty(text)) return text;
        return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
    }

    private static bool WriteStored(string name, string text)
    {
        string key = WebKey(name);

        if (SaveStorageSet(key, text) == 1)
        {
            PlayerPrefs.DeleteKey(key);
            return true;
        }

        // refused (private window, storage blocked or full)
        try
        {
            SaveStorageDelete(key);   // an older version there would be read first
            PlayerPrefs.SetString(key, text);
            PlayerPrefs.Save();
            return true;
        }
        catch (Exception error)
        {
            ShowError(error);
            return false;
        }
    }

    // what is stored now is good (it was checked when loaded, or written by us): it becomes the backup
    private static bool WriteWithBackup(int file, string text)
    {
        string before = ReadStored(MainName(file));
        if (before != null) WriteStored(BackupName(file), before);
        return WriteStored(MainName(file), text);
    }

    private static void DeleteStored(int file)
    {
        foreach (string name in new[] { BackupName(file), MainName(file) })
        {
            SaveStorageDelete(WebKey(name));
            PlayerPrefs.DeleteKey(WebKey(name));
        }
    }
#else
    // ---- PC and Editor: real files ----
    public static string Folder => Path.Combine(Application.persistentDataPath, Application.isEditor ? "Saves_Editor" : "Saves");

    private static int ReadCurrent() => PlayerPrefs.GetInt(CurrentKey, 1);

    private static void StoreCurrent(int file)
    {
        PlayerPrefs.SetInt(CurrentKey, file);
        PlayerPrefs.Save();
    }

    private static string PathOf(string name) => Path.Combine(Folder, name);

    private static string ReadStored(string name)
    {
        try
        {
            string path = PathOf(name);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception error)
        {
            ShowError(error);
            return null;
        }
    }

    private static bool WriteStored(string name, string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = PathOf(name);
            WriteOnDisk(path + ".new", text);
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".new", path);
            return true;
        }
        catch (Exception error)
        {
            ShowError(error);
            return false;
        }
    }

    // The new version is written beside the file first, then they swap: closing the game in the middle never leaves half a file.
    private static bool WriteWithBackup(int file, string text)
    {
        string path = PathOf(MainName(file));
        string backup = PathOf(BackupName(file));
        string fresh = path + ".new";

        try
        {
            Directory.CreateDirectory(Folder);
            WriteOnDisk(fresh, text);

            if (File.Exists(path))
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(path, backup);   // from here to the next line the backup is the good one, Load knows it
            }

            File.Move(fresh, path);
            return true;
        }
        catch (Exception error)
        {
            ShowError(error);
            return false;
        }
    }

    // really on the disk, not only in the memory of Windows
    private static void WriteOnDisk(string path, string text)
    {
        byte[] bytes = new UTF8Encoding(false).GetBytes(text);
        using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    private static void DeleteStored(int file)
    {
        try
        {
            File.Delete(PathOf(BackupName(file)));   // the backup first: a leftover backup would bring the file back
            File.Delete(PathOf(MainName(file)));
        }
        catch (DirectoryNotFoundException) { }       // nothing was ever saved
        catch (Exception error)
        {
            ShowError(error);
        }
    }
#endif

#if UNITY_EDITOR
    // For the test menu (SaveFileMenu)
    public static string EditorPath(int file, bool backup) => PathOf(backup ? BackupName(file) : MainName(file));
    public static void EditorForgetMemory() => ForgetMemory();
#endif
}
