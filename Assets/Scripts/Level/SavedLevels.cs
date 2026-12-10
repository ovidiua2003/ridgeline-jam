using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>Favourite level codes, stored as JSON in the player's data folder.</summary>
    public static class SavedLevels
    {
        [Serializable]
        public class Entry
        {
            public string code;
            public string title;
            public string savedAt;
        }

        [Serializable]
        class Store { public List<Entry> entries = new List<Entry>(); }

        static Store store;
        static string FilePath => Path.Combine(Application.persistentDataPath, "saved_levels.json");

        static Store Data
        {
            get
            {
                if (store != null) return store;
                store = new Store();
                try
                {
                    if (File.Exists(FilePath)) store = JsonUtility.FromJson<Store>(File.ReadAllText(FilePath)) ?? new Store();
                }
                catch (Exception e) { Debug.LogWarning("[Ridgeline] Could not read saved levels: " + e.Message); }
                return store;
            }
        }

        public static IReadOnlyList<Entry> All => Data.entries;

        public static bool Contains(LevelId id) => Data.entries.Exists(e => e.code == id.Code);

        public static void Add(LevelId id)
        {
            if (id.isTestTrack || Contains(id)) return;
            Data.entries.Insert(0, new Entry { code = id.Code, title = id.Title, savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") });
            Write();
        }

        public static void Remove(string code)
        {
            Data.entries.RemoveAll(e => e.code == code);
            Write();
        }

        /// <summary>Returns true if the level is saved after the toggle.</summary>
        public static bool Toggle(LevelId id)
        {
            if (Contains(id)) { Remove(id.Code); return false; }
            Add(id);
            return true;
        }

        static void Write()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); WebBridge.SyncFiles(); }
            catch (Exception e) { Debug.LogWarning("[Ridgeline] Could not save levels: " + e.Message); }
        }
    }
}
