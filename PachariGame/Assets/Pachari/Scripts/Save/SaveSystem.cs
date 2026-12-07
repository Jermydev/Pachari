using System;
using System.IO;
using UnityEngine;

namespace Pachari.Save
{
    /// <summary>
    /// Three save slots, one JSON file each. Writes go to a temp file first and the previous
    /// save is kept as a .bak, so a crash mid-save never loses a profile.
    /// </summary>
    public class SaveSystem
    {
        public const int SlotCount = 3;

        private readonly string directory;

        public SaveSystem(string directory)
        {
            this.directory = directory;
        }

        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "saves");

        public string PathFor(int slot)
        {
            if (slot < 0 || slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory, $"slot{slot + 1}.json");
        }

        public bool HasSave(int slot) => File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak");

        public void Save(int slot, SaveData data)
        {
            Directory.CreateDirectory(directory);
            string path = PathFor(slot);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }

        /// <summary>Loads a slot, falling back to its backup if the main file is unreadable. Null if empty or both are broken.</summary>
        public SaveData Load(int slot)
        {
            string path = PathFor(slot);
            return TryRead(path) ?? TryRead(path + ".bak");
        }

        public void Delete(int slot)
        {
            string path = PathFor(slot);
            foreach (var file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file))
                    File.Delete(file);
        }

        private static SaveData TryRead(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                if (data == null || data.version <= 0 || string.IsNullOrEmpty(data.profileName)) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read save file {file}: {e.Message}");
                return null;
            }
        }
    }
}
