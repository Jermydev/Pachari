using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Pachari.Game;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

namespace Pachari.Save
{
    /// <summary>
    /// The game's maker was called "DefaultCompany" until December 2026. Unity keeps saves and settings under that name, so
    /// with the new name the game would start empty. The first start copies both from the old place to the new one.
    ///
    /// The old place is only ever read. The saves go to a folder with another name first, are read back and compared, and
    /// then take their place in one step: cut off in the middle, the next start does it again. A new place that has saves
    /// is left alone.
    /// </summary>
    public static class OldHome
    {
        private const string OldMaker = "DefaultCompany";
        /// <summary>Set once the settings are here, so one that is missing later on is not brought back.</summary>
        public const string SettingsDoneKey = "pachari.moved-home";
        private const string Ours = "pachari."; // the settings of the game itself; the others are Unity's own

        /// <summary>Why the old saves are not here yet; null when all is well. The title screen shows it instead of empty slots.</summary>
        public static string Problem { get; private set; }

        public static string OldSaves => OldSavesFor(Application.persistentDataPath);
        internal static string OldSavesFor(string dataPath)
        {
            string home = Path.GetFullPath(dataPath); // .../maker/game
            return Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(home)), OldMaker, Path.GetFileName(home), "saves");
        }

        // The first thing that runs, before anything asks for a save or a setting.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void AtStart()
        {
            Desk.SecondStart.EndIfRunning(); // first of all: this is the earliest that a file of the player is touched
            Move();
        }

        /// <summary>Brings over what is not here yet. Safe to call again.</summary>
        public static void Move()
        {
            Problem = null;
            // On a phone the folder goes by the app's own name.
            if (Application.isMobilePlatform || Application.companyName == OldMaker) return;
            try
            {
                if (BringSaves(OldSaves, SaveSystem.DefaultDirectory)) Debug.Log($"Copied the saves from {OldSaves}");
            }
            catch (Exception e) // of any kind: without the card the player would see empty slots
            {
                Problem = e.Message;
                Debug.LogError($"Could not copy the saves from the old folder: {e}");
            }
            try { BringSettings(); }
            catch (Exception e) { Debug.LogError($"Could not copy the old settings: {e}"); } // the game starts with its usual ones
        }

        /// <summary>The player would rather play without the old saves, which stay where they are.</summary>
        public static void LeaveThem() => Problem = null;

        // Saves ---------------------------------------------------------------------------------

        /// <summary>Copies all of the old folder. False if there is nothing to do. Throws if it did not work; then nothing has changed.</summary>
        internal static bool BringSaves(string from, string to)
        {
            if (HasFiles(to) || !HasFiles(from)) return false;
            string home = Path.GetDirectoryName(to), moving = to + ".moving";
            Directory.CreateDirectory(home);
            using var turn = WaitForTurn(Path.Combine(home, "moving.lock"));
            if (HasFiles(to)) return false; // another start of the game did it just now

            if (Directory.Exists(moving)) Directory.Delete(moving, true); // half a copy, from a start that was cut off
            foreach (string file in Files(from))
            {
                string copy = Path.Combine(moving, Path.GetRelativePath(from, file));
                byte[] bytes = Read(file);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                using (var stream = new FileStream(copy, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                File.SetLastWriteTimeUtc(copy, File.GetLastWriteTimeUtc(file));
                if (!Read(copy).AsSpan().SequenceEqual(bytes)) throw new IOException($"The copy of {file} is not the same.");
            }
            RemoveEmpty(to);
            for (int tries = 1; ; tries++)
            {
                try { Directory.Move(moving, to); return true; }
                catch (Exception e) when (tries < 10 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(50); } // a virus scanner looks at them
            }
        }

        // A .tmp is a save that was never finished: the real one lies beside it.
        private static IEnumerable<string> Files(string folder) =>
            Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));

        private static bool HasFiles(string folder) => Directory.Exists(folder) && Files(folder).Any();

        private static byte[] Read(string file)
        {
            // An old version of the game may still be running: never in its way.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var all = new MemoryStream();
            stream.CopyTo(all);
            return all.ToArray();
        }

        private static void RemoveEmpty(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string inside in Directory.GetDirectories(folder)) RemoveEmpty(inside);
            Directory.Delete(folder); // only works on an empty one
        }

        // The game started twice in the same moment: one copies, the other waits.
        private static FileStream WaitForTurn(string file)
        {
            for (int tries = 1; ; tries++)
            {
                try { return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (IOException) when (tries < 50) { Thread.Sleep(100); }
                catch (UnauthorizedAccessException) when (tries < 5) { Thread.Sleep(100); } // just being deleted, or nothing may be written here at all
            }
        }

        // Settings ------------------------------------------------------------------------------

        private static void BringSettings()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (PlayerPrefs.HasKey(SettingsDoneKey)) return;
            var brought = new Dictionary<string, object>();
            foreach (var (name, value) in ReadSettings(OldMaker))
            {
                if (PlayerPrefs.HasKey(name)) continue; // chosen here already, or copied by a start that was cut off
                if (value is int whole) PlayerPrefs.SetInt(name, whole);
                else if (value is float part) PlayerPrefs.SetFloat(name, part);
                else PlayerPrefs.SetString(name, (string)value);
                brought[name] = value;
            }
            PlayerPrefs.Save();
            var here = ReadSettings(Application.companyName);
            if (brought.Any(b => !here.TryGetValue(b.Key, out var kept) || !kept.Equals(b.Value)))
            {
                Debug.LogWarning("The settings from before did not all arrive. The next start tries again.");
                return;
            }
            PlayerPrefs.SetInt(SettingsDoneKey, 1);
            PlayerPrefs.Save();
            if (brought.Count == 0) return;
            Debug.Log($"Copied {brought.Count} settings");
            windowWanted = !Application.isEditor && GameSettings.HasDisplayChoice;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static bool windowWanted;

        // Unity keeps the size of its window by itself, under names of its own, so after the move it comes from the game's settings
        // once. Only now: before the first scene there is no window yet that could change.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BringWindow()
        {
            if (windowWanted) GameSettings.ApplyDisplayMode();
            windowWanted = false;
        }

        // PlayerPrefs only knows its own place, so the old one is read as Unity wrote it: straight from the registry.
        private static Dictionary<string, object> ReadSettings(string maker)
        {
            var found = new Dictionary<string, object>();
            string path = (Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\") + maker + "\\" + Application.productName;
            if (RegOpenKeyEx(new IntPtr(unchecked((int)0x80000001)), path, 0, 0x20019, out var key) != 0) return found; // current user, read only
            try
            {
                var name = new StringBuilder(16384);
                var data = new byte[65536];
                for (uint i = 0; ; i++)
                {
                    uint nameLength = (uint)name.Capacity, size = (uint)data.Length;
                    int result = RegEnumValue(key, i, name, ref nameLength, IntPtr.Zero, out uint type, data, ref size);
                    if (result == 234) continue; // longer than any setting of ours
                    if (result != 0) break;
                    if (Decode(name.ToString(), type, data, (int)size) is { } setting) found[setting.name] = setting.value;
                }
            }
            finally { RegCloseKey(key); }
            return found;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegOpenKeyExW")] private static extern int RegOpenKeyEx(IntPtr root, string path, uint options, uint access, out IntPtr key);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegEnumValueW")] private static extern int RegEnumValue(IntPtr key, uint index, StringBuilder name, ref uint nameLength, IntPtr reserved, out uint type, byte[] data, ref uint size);
        [DllImport("advapi32.dll")] private static extern int RegCloseKey(IntPtr key);
#endif

        /// <summary>
        /// One value as Unity writes it: the name with "_h" and a number behind it; a whole number in 4 bytes, one with a
        /// fraction in 8 (both called "dword"), a text as bytes with a zero at the end. Null for what is not the game's.
        /// </summary>
        internal static (string name, object value)? Decode(string name, uint type, byte[] data, int size)
        {
            int end = name.LastIndexOf("_h", StringComparison.Ordinal);
            if (end <= 0 || !name.StartsWith(Ours, StringComparison.Ordinal)) return null;
            name = name.Substring(0, end);
            if (name == SettingsDoneKey) return null;
            if (type == 4 && size == 4) return (name, BitConverter.ToInt32(data, 0));
            if (type == 4 && size == 8) return (name, (float)BitConverter.ToDouble(data, 0));
            if (type == 3) return (name, Encoding.UTF8.GetString(data, 0, size).TrimEnd('\0'));
            return null;
        }
    }
}
