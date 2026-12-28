using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Pachari.Save
{
    /// <summary>Two saves of one slot that went separate ways, so the player has to pick (see SaveSystem.FindClash).</summary>
    public sealed class SaveClash
    {
        /// <summary>The save in the slot now, usually the one Steam brought from another PC. Null if the slot was emptied there.</summary>
        public SaveData InSlot;
        /// <summary>The other one, usually what this PC saved last.</summary>
        public SaveData Other;
        /// <summary>The profile was deleted on another PC while this one still has it.</summary>
        public bool DeletedElsewhere => InSlot == null;
    }

    /// <summary>
    /// Three save slots, one JSON file each. Writes go to a temp file first and the previous
    /// save is kept as a .bak, so a crash mid-save never loses a profile.
    ///
    /// Steam Cloud copies the slot files between the player's PCs while the game is closed, and can bring
    /// one that does not know about the last thing played here. So each save counts how often every PC has
    /// written it (SaveData.writtenBy), and the folder "thispc", which Steam must not copy, keeps what this
    /// PC saved last. If the slot's file does not include that, nothing is overwritten: the player picks.
    ///
    /// A save from a newer version of the game is never opened or written over (see NeedsNewerGame).
    /// </summary>
    public class SaveSystem
    {
        public const int SlotCount = 3;

        private readonly string directory;
        private readonly string local;
        private string deviceId;
        // How each slot's file looked when this game last read or wrote it, to notice somebody else changing it.
        private readonly (DateTime time, long length)?[] seen = new (DateTime, long)?[SlotCount];

        public SaveSystem(string directory)
        {
            this.directory = directory;
            local = Path.Combine(directory, "thispc");
            for (int slot = 0; slot < SlotCount; slot++) FinishMove(slot);
        }

        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "saves");

        public string PathFor(int slot)
        {
            if (slot < 0 || slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory, $"slot{slot + 1}.json");
        }

        // Not named .json, so a Steam Cloud rule for *.json leaves them alone even if it also looks in folders.
        /// <summary>What this PC saved last.</summary>
        public string CopyPathFor(int slot) => Path.Combine(local, $"slot{slot + 1}.copy");
        /// <summary>A save that turned up in the slot while this PC was playing it.</summary>
        public string FoundPathFor(int slot) => Path.Combine(local, $"slot{slot + 1}.found");
        /// <summary>The save the player did not pick last time, kept in case they regret it.</summary>
        public string NotPickedPathFor(int slot) => Path.Combine(local, $"slot{slot + 1}.notpicked");

        // The autosave's files are written by another thread, so a slow disk never holds up a frame. One save at a time:
        // everything here that touches the files waits for it first.
        private Task writing = Task.CompletedTask;

        /// <summary>Waits until the save that is being written is on the disk, or has failed (whoever asked for it looks at that).</summary>
        private void Finish()
        {
            if (!writing.IsCompleted) ((IAsyncResult)writing).AsyncWaitHandle.WaitOne();
        }

        public bool HasSave(int slot)
        {
            Finish();
            return File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak");
        }

        public void Save(int slot, SaveData data)
        {
            Finish();
            Prepare(slot, data)();
        }

        /// <summary>The same, but another thread writes the files. The task fails like Save would throw.</summary>
        public Task SaveInBackground(int slot, SaveData data)
        {
            Finish();
            return writing = Task.Run(Prepare(slot, data));
        }

        // Turns the save into text here and now, because the game goes on changing what is in it. What is left only needs files.
        private Action Prepare(int slot, SaveData data)
        {
            string path = PathFor(slot);
            var before = new SaveData { profileId = data.profileId, lastSavedUtcTicks = data.lastSavedUtcTicks, writtenBy = new List<SaveWriterEntry>(data.writtenBy ?? new List<SaveWriterEntry>()) };
            CountWrite(data);
            string json = JsonUtility.ToJson(data, true);
            return () => Write(slot, path, json, before);
        }

        /// <param name="ours">Who wrote the save before this time, to compare with a file somebody else put there.</param>
        private void Write(int slot, string path, string json, SaveData ours)
        {
            Directory.CreateDirectory(directory);
            var look = LookOf(path);
            // A newer game's save arrived while this one was being played: it stays, and what was played here is kept beside
            // it on this PC. After the update the player picks between the two. If it can't be read now, the save fails and is tried again.
            if (look != null && look != seen[slot] && VersionOf(File.ReadAllText(path)) > SaveData.CurrentVersion)
            {
                Directory.CreateDirectory(local);
                WriteWhole(CopyPathFor(slot), json, null, true);
                return;
            }
            KeepStrangersSave(slot, ours);
            WriteWhole(path, json, path + ".bak", true);
            seen[slot] = LookOf(path);
            try
            {
                Directory.CreateDirectory(local);
                WriteWhole(CopyPathFor(slot), json, null, false);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not keep this PC's copy of slot {slot + 1}: {e.Message}"); // the save itself is fine
            }
        }

        /// <summary>
        /// Loads a slot. A damaged file falls back to the newest good one on this PC: the copy or the backup.
        /// Null if empty or all are broken, or if it takes a newer version of the game.
        /// </summary>
        public SaveData Load(int slot)
        {
            Finish();
            return Load(slot, new Reader());
        }

        private SaveData Load(int slot, Reader files)
        {
            if (NeedsNewerGame(slot, files)) return null;
            string path = PathFor(slot);
            var look = LookOf(path);
            var data = files.TryRead(path);
            if (data != null) { seen[slot] = look; return data; }
            return Newest(files.TryRead(CopyPathFor(slot)), files.TryRead(path + ".bak"));
        }

        /// <summary>Everything the title screen shows of a slot at once. Asking one by one reads the same files again for every question.</summary>
        public (bool needsNewerGame, SaveClash clash, SaveData data) Look(int slot)
        {
            Finish();
            var files = new Reader();
            if (NeedsNewerGame(slot, files)) return (true, null, null);
            return (false, FindClash(slot, files), Load(slot, files));
        }

        /// <summary>
        /// This slot has a save from a newer version of the game: in the slot itself, or kept on this PC with something in it that
        /// the slot does not have. This game would lose the parts it does not know, so it must leave all of the slot's files alone.
        /// </summary>
        public bool NeedsNewerGame(int slot)
        {
            Finish();
            return NeedsNewerGame(slot, new Reader());
        }

        private bool NeedsNewerGame(int slot, Reader files)
        {
            string path = PathFor(slot);
            if (files.IsNewer(path, out _)) return true;
            var inSlot = files.TryRead(path);
            foreach (string file in new[] { CopyPathFor(slot), FoundPathFor(slot) })
                if (files.IsNewer(file, out var newer) && (inSlot == null || newer == null || !Includes(inSlot, newer))) return true;
            return inSlot == null && files.IsNewer(path + ".bak", out _);
        }

        public void Delete(int slot) => Delete(slot, true);

        private void Delete(int slot, bool notPickedToo)
        {
            Finish();
            string path = PathFor(slot);
            // The slot file goes last: if this is cut short, the profile is still there instead of looking half deleted.
            foreach (var file in new[] { notPickedToo ? NotPickedPathFor(slot) : null, FoundPathFor(slot), CopyPathFor(slot), path + ".tmp", path + ".bak", path })
                if (File.Exists(file))
                    File.Delete(file);
            seen[slot] = null;
        }

        // Saves from two PCs --------------------------------------------------------------------

        /// <summary>Two saves of this slot that each have something the other has not; null when all is well.</summary>
        public SaveClash FindClash(int slot)
        {
            Finish();
            return FindClash(slot, new Reader());
        }

        private SaveClash FindClash(int slot, Reader files)
        {
            if (NeedsNewerGame(slot, files)) return null;
            string path = PathFor(slot);
            var copy = files.TryRead(CopyPathFor(slot));
            var found = files.TryRead(FoundPathFor(slot));
            if (copy == null && found == null) return null;
            // A damaged file is not somebody else's save: Load repairs it without asking. A missing one was deleted elsewhere.
            var inSlot = File.Exists(path) ? Load(slot, files) : null;
            foreach (var other in new[] { found, copy })
                if (other != null && (inSlot == null || !Includes(inSlot, other)))
                    return new SaveClash { InSlot = inSlot, Other = other };
            return null;
        }

        /// <summary>
        /// The player picked. The chosen save goes in the slot and counts as following both, so no PC asks about them
        /// again. The other one is set aside on this PC.
        /// </summary>
        public void Settle(int slot, bool takeOther)
        {
            var clash = FindClash(slot);
            if (clash == null) return;
            var keep = takeOther ? clash.Other : clash.InSlot;
            var drop = takeOther ? clash.InSlot : clash.Other;
            var copy = TryRead(CopyPathFor(slot));
            // Three saves at once: this PC's own may be neither of the two on show. Looked at now, because saving the pick counts one up.
            bool third = keep != null && copy != null && !Includes(keep, copy) && (drop == null || !Includes(drop, copy));
            Directory.CreateDirectory(local);
            if (drop != null) WriteWhole(NotPickedPathFor(slot), JsonUtility.ToJson(drop, true), null, false);
            if (keep == null) { Delete(slot, false); return; } // deleted elsewhere, and here too now that it is set aside
            if (drop != null)
                foreach (var entry in drop.writtenBy) SetCount(keep, entry.pc, Math.Max(entry.count, CountOf(keep, entry.pc)));
            seen[slot] = LookOf(PathFor(slot));
            Save(slot, keep); // when this fails, both saves still lie where they were and the player is asked again
            if (!third) { File.Delete(FoundPathFor(slot)); return; }
            // The third one is asked about next. With one write of this PC more, the pick could look as if it went on from it.
            if (Includes(keep, copy)) SetCount(copy, DeviceId, CountOf(keep, DeviceId) + 1);
            WriteWhole(FoundPathFor(slot), JsonUtility.ToJson(copy, true), null, false);
        }

        /// <summary>Whether a save was last written by this PC.</summary>
        public bool IsFromHere(SaveData data) => data != null && !string.IsNullOrEmpty(data.lastPc) && data.lastPc == DeviceId;

        /// <summary>True if the newer save goes on from the older one (or is the same), so nothing is lost by dropping the older.</summary>
        public static bool Includes(SaveData newer, SaveData older)
        {
            if (!string.IsNullOrEmpty(newer.profileId) && !string.IsNullOrEmpty(older.profileId) && newer.profileId != older.profileId) return false;
            if (older.writtenBy == null || older.writtenBy.Count == 0) // from a version of the game that did not count
                return newer.lastSavedUtcTicks == older.lastSavedUtcTicks;
            foreach (var entry in older.writtenBy)
                if (CountOf(newer, entry.pc) < entry.count) return false;
            foreach (var entry in newer.writtenBy)
                if (CountOf(older, entry.pc) < entry.count) return true;
            return newer.lastSavedUtcTicks == older.lastSavedUtcTicks;
        }

        private static long CountOf(SaveData data, string pc)
        {
            if (data.writtenBy != null)
                foreach (var entry in data.writtenBy) if (entry.pc == pc) return entry.count;
            return 0;
        }

        private static void SetCount(SaveData data, string pc, long count)
        {
            data.writtenBy ??= new List<SaveWriterEntry>();
            int at = data.writtenBy.FindIndex(e => e.pc == pc);
            var entry = new SaveWriterEntry { pc = pc, count = count };
            if (at < 0) data.writtenBy.Add(entry); else data.writtenBy[at] = entry;
        }

        private void CountWrite(SaveData data)
        {
            SetCount(data, DeviceId, CountOf(data, DeviceId) + 1);
            data.lastPc = DeviceId;
        }

        /// <summary>A random name for this PC, made once. It says nothing about the PC or the player.</summary>
        private string DeviceId
        {
            get
            {
                if (!string.IsNullOrEmpty(deviceId)) return deviceId;
                string file = Path.Combine(local, "pc.txt");
                try
                {
                    if (File.Exists(file)) deviceId = File.ReadAllText(file).Trim();
                    if (!string.IsNullOrEmpty(deviceId)) return deviceId;
                    deviceId = Guid.NewGuid().ToString("N").Substring(0, 12);
                    Directory.CreateDirectory(local);
                    File.WriteAllText(file, deviceId);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    if (string.IsNullOrEmpty(deviceId)) deviceId = Guid.NewGuid().ToString("N").Substring(0, 12);
                }
                return deviceId;
            }
        }

        /// <summary>The slot's file changed since this game last touched it: unless it only holds what we have, keep it for the player.</summary>
        private void KeepStrangersSave(int slot, SaveData ours)
        {
            string path = PathFor(slot);
            var look = LookOf(path);
            if (look == null || look == seen[slot]) return;
            var stranger = TryRead(path);
            if (stranger == null || Includes(ours, stranger)) return;
            Directory.CreateDirectory(local);
            File.Copy(path, FoundPathFor(slot), true);
        }

        // Files ---------------------------------------------------------------------------------

        private static (DateTime, long)? LookOf(string path)
        {
            var info = new FileInfo(path);
            return info.Exists ? (info.LastWriteTimeUtc, info.Length) : null;
        }

        private static SaveData Newest(SaveData a, SaveData b) =>
            a == null ? b : b == null ? a : b.lastSavedUtcTicks > a.lastSavedUtcTicks ? b : a;

        /// <summary>
        /// The file is either the old one or the new one, never half of it: the text goes to a temp file, which then takes
        /// the place of the real one in one step. Steam or a virus scanner may be reading the file right then, so it tries again.
        /// </summary>
        private static void WriteWhole(string path, string text, string backup, bool toDisk)
        {
            string temp = path + ".tmp";
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(toDisk); // really on the disk before it replaces the old save: a power cut must not leave an empty file
            }
            for (int tries = 1; ; tries++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(temp, path, backup);
                    else File.Move(temp, path);
                    return;
                }
                catch (Exception e) when (tries < 6 && e is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(15);
                }
            }
        }

        /// <summary>
        /// The game ended between the two steps that put a save in its place: the old one is the backup already, and the new one lies beside it, whole.
        /// The last step is done now. Otherwise the slot would look like a profile that was deleted on another PC.
        /// </summary>
        private void FinishMove(int slot)
        {
            string path = PathFor(slot), temp = path + ".tmp";
            try
            {
                if (File.Exists(path) || !File.Exists(temp) || TryRead(path + ".bak") is not { } last || TryRead(temp) == null) return;
                // A backup older than what this PC saved last: the slot still had its save when the game ended, and it was deleted since.
                if (TryRead(CopyPathFor(slot)) is { } copy && !Includes(last, copy)) return;
                File.Move(temp, path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.LogWarning($"Could not finish a save that was cut short: {e.Message}"); }
        }

        // The version comes first in the file. It is read on its own, so it is known even if a newer game writes the rest differently.
        private static readonly Regex VersionPattern = new("\"version\"\\s*:\\s*(\\d{1,9})", RegexOptions.CultureInvariant);

        private static int VersionOf(string json) => VersionPattern.Match(json) is { Success: true } found ? int.Parse(found.Groups[1].Value) : 0;

        private static SaveData TryRead(string file) => new Reader().TryRead(file);

        /// <summary>Reads each file once for one look at a slot. What it hands out may be the same object twice.</summary>
        private sealed class Reader
        {
            private sealed class Opened { public int Version; public SaveData Data; public string Problem; }
            private readonly Dictionary<string, Opened> opened = new();

            // Null for a missing file, or one that cannot be opened right now.
            private Opened Open(string file)
            {
                if (opened.TryGetValue(file, out var known)) return known;
                Opened found = null;
                try
                {
                    if (File.Exists(file))
                    {
                        string json = File.ReadAllText(file);
                        found = new Opened { Version = VersionOf(json) };
                        try { found.Data = JsonUtility.FromJson<SaveData>(json); } catch (ArgumentException e) { found.Problem = e.Message; }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.LogWarning($"Could not read save file {file}: {e.Message}"); }
                return opened[file] = found;
            }

            /// <summary>The file is from a newer game. Its data holds only what this game knows of it, for comparing; null if unreadable.</summary>
            public bool IsNewer(string file, out SaveData data)
            {
                var found = Open(file);
                bool newer = found != null && found.Version > SaveData.CurrentVersion;
                data = newer ? found.Data : null;
                return newer;
            }

            /// <summary>A save this game can use; null for a missing, damaged or newer one.</summary>
            public SaveData TryRead(string file)
            {
                var found = Open(file);
                if (found == null || found.Version > SaveData.CurrentVersion) return null;
                if (found.Problem != null) Debug.LogWarning($"Could not read save file {file}: {found.Problem}");
                found.Problem = null; // said once
                var data = found.Data;
                if (data == null || data.version <= 0 || string.IsNullOrEmpty(data.profileName)) return null;
                data.writtenBy ??= new List<SaveWriterEntry>();
                return data;
            }
        }
    }
}
