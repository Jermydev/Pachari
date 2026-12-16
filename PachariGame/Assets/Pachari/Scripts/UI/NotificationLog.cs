using System;
using System.Collections.Generic;

namespace Pachari.UI
{
    /// <summary>
    /// The pop-ups shown since the profile was opened, newest first. Each kind is listed once: more
    /// of the same item adds to its line, the same message again counts up, and the line moves back
    /// to the top with the new time.
    /// </summary>
    public sealed class NotificationLog
    {
        public const int MaxEntries = 50;

        public sealed class Entry
        {
            internal string Key;
            /// <summary>The message, or the item's name.</summary>
            public string Text { get; internal set; }
            /// <summary>The item gained, null for a message.</summary>
            public string ItemId { get; internal set; }
            /// <summary>How many of the item were gained in all.</summary>
            public long Amount { get; internal set; }
            /// <summary>How many times it popped up.</summary>
            public int Times { get; internal set; }
            /// <summary>A special event, such as the merchant or a skill surge: shown in gold.</summary>
            public bool IsEvent { get; internal set; }
            public DateTime When { get; internal set; }
        }

        private readonly List<Entry> entries = new();

        /// <summary>Newest first.</summary>
        public IReadOnlyList<Entry> Entries => entries;
        public event Action Changed;

        public void AddItem(string itemId, string itemName, long amount, DateTime now)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return;
            var entry = Bump("item:" + itemId, now);
            entry.ItemId = itemId;
            entry.Text = itemName;
            entry.Amount += amount;
            Changed?.Invoke();
        }

        public void AddMessage(string message, DateTime now)
        {
            if (string.IsNullOrEmpty(message)) return;
            Bump("message:" + message, now).Text = message;
            Changed?.Invoke();
        }

        /// <summary>A special event: the merchant arriving, a skill surge starting.</summary>
        public void AddEvent(string message, DateTime now)
        {
            if (string.IsNullOrEmpty(message)) return;
            var entry = Bump("event:" + message, now);
            entry.Text = message;
            entry.IsEvent = true;
            Changed?.Invoke();
        }

        /// <summary>Takes one line off the list. It comes back if the same thing pops up again, counting from zero.</summary>
        public void Remove(Entry entry)
        {
            if (entries.Remove(entry)) Changed?.Invoke();
        }

        public void Clear()
        {
            entries.Clear();
            Changed?.Invoke();
        }

        private Entry Bump(string key, DateTime now)
        {
            int index = entries.FindIndex(e => e.Key == key);
            var entry = index >= 0 ? entries[index] : new Entry { Key = key };
            if (index >= 0) entries.RemoveAt(index);
            else if (entries.Count >= MaxEntries) entries.RemoveAt(entries.Count - 1);
            entries.Insert(0, entry);
            entry.Times++;
            entry.When = now;
            return entry;
        }
    }
}
