#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Elemento.TrailerTools
{
    // Protects YOUR save while a run is REPLAYED.
    // A replay really finishes the level, so without this it would write a best time, chips, diamonds, notes
    // and boss powers in your save.
    //   Begin()   = photo of the save
    //   Restore() = everything back exactly as it was
    // The photo is stored in PlayerPrefs, so it survives entering Play Mode and even an Editor crash
    // (the batch window puts the save back the next time it can).
    public static class TrailerSaveGuard
    {
        private const string PhotoKey = "TrailerTools_SavePhoto";

        [Serializable]
        private class Entry
        {
            public string key;
            public bool isFloat;
            public bool existed;
            public int intValue;
            public float floatValue;
        }

        [Serializable]
        private class Photo
        {
            public string scene;
            public int powerMask;
            public bool electricity;
            public List<Entry> entries = new List<Entry>();
        }

        private static readonly PowerUpType[] Elements =
        {
            PowerUpType.Fire, PowerUpType.Air, PowerUpType.Earth, PowerUpType.Water, PowerUpType.Aether
        };

        public static bool IsActive => PlayerPrefs.HasKey(PhotoKey);

        // skipPowerCards = the "NEW POWER" cards count as already seen during the replay.
        // (A card waits for a real button press, so it would block a full run forever.)
        public static void Begin(string sceneName, bool skipPowerCards)
        {
            // a photo is still there: give the save back first, never photograph a replay's result
            if (IsActive)
                Restore();

            Photo photo = new Photo
            {
                scene = sceneName,
                powerMask = PowerSave.Mask,
                electricity = ElectricitySave.Has()
            };

            foreach (string key in LevelRecordKeys(sceneName))
                Add(photo, key, key.StartsWith("BestTime_", StringComparison.Ordinal));

            for (int note = 1; note <= NoteLibrary.NoteCount; note++)
                Add(photo, "Note_" + note.ToString(CultureInfo.InvariantCulture), false);

            foreach (PowerUpType element in Enum.GetValues(typeof(PowerUpType)))
                Add(photo, "PowerCard_" + element, false);

            Write(photo);

            if (skipPowerCards)
            {
                foreach (PowerUpType element in Enum.GetValues(typeof(PowerUpType)))
                    PowerCardSave.MarkSeen(element);
            }
        }

        // Called once the level is loaded: the hub doors this scene can open
        public static void AddSceneKeys()
        {
            if (!IsActive) return;

            Photo photo = Read();
            if (photo == null) return;

            foreach (PowerUnlockCeremony ceremony in UnityEngine.Object.FindObjectsByType<PowerUnlockCeremony>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!string.IsNullOrEmpty(ceremony.HubLockToOpen))
                    Add(photo, "HubOpen_" + ceremony.HubLockToOpen, false);
            }

            foreach (HubLock hubLock in UnityEngine.Object.FindObjectsByType<HubLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!string.IsNullOrEmpty(hubLock.Id))
                    Add(photo, "HubOpen_" + hubLock.Id, false);
            }

            Write(photo);
        }

        public static void Restore()
        {
            if (!IsActive) return;

            Photo photo = Read();

            if (photo != null)
            {
                foreach (Entry entry in photo.entries)
                {
                    if (!entry.existed)
                        PlayerPrefs.DeleteKey(entry.key);
                    else if (entry.isFloat)
                        PlayerPrefs.SetFloat(entry.key, entry.floatValue);
                    else
                        PlayerPrefs.SetInt(entry.key, entry.intValue);
                }

                // through PowerSave, because it also keeps a copy of the mask in memory
                foreach (PowerUpType element in Elements)
                    PowerSave.Set(element, (photo.powerMask & PowerMaskUtil.Bit(element)) != 0);

                ElectricitySave.Set(photo.electricity);
            }

            PlayerPrefs.DeleteKey(PhotoKey);
            PlayerPrefs.Save();
        }

        // Best time, chips, diamonds and atoms of one level
        public static List<string> LevelRecordKeys(string sceneName)
        {
            List<string> keys = new List<string> { "BestTime_" + sceneName, "Stars_" + sceneName };

            for (int id = 0; id < 10; id++)
            {
                keys.Add(string.Format(CultureInfo.InvariantCulture, "Diamond_{0}_{1}", sceneName, id));
                keys.Add(string.Format(CultureInfo.InvariantCulture, "Atom_{0}_{1}", sceneName, id));
            }

            return keys;
        }

        private static void Add(Photo photo, string key, bool isFloat)
        {
            for (int i = 0; i < photo.entries.Count; i++)
            {
                if (photo.entries[i].key == key) return;
            }

            bool existed = PlayerPrefs.HasKey(key);

            photo.entries.Add(new Entry
            {
                key = key,
                isFloat = isFloat,
                existed = existed,
                intValue = existed && !isFloat ? PlayerPrefs.GetInt(key, 0) : 0,
                floatValue = existed && isFloat ? PlayerPrefs.GetFloat(key, 0f) : 0f
            });
        }

        private static Photo Read()
        {
            return JsonUtility.FromJson<Photo>(PlayerPrefs.GetString(PhotoKey, string.Empty));
        }

        private static void Write(Photo photo)
        {
            PlayerPrefs.SetString(PhotoKey, JsonUtility.ToJson(photo));
            PlayerPrefs.Save();
        }
    }
}
#endif
