using System;
using System.Collections.Generic;

namespace Pachari.Items
{
    /// <summary>Item counts keyed by item id. Plain C# so it can be saved and checked on the server later.</summary>
    [Serializable]
    public class Inventory
    {
        private readonly Dictionary<string, long> counts = new();

        /// <summary>Raised after a count changes: (itemId, newCount).</summary>
        public event Action<string, long> Changed;

        public long Count(string itemId) =>
            counts.TryGetValue(itemId, out var n) ? n : 0;

        /// <summary>Every item held, for saving.</summary>
        public IEnumerable<KeyValuePair<string, long>> All => counts;

        /// <summary>Sets a count directly, as when loading a save.</summary>
        public void Set(string itemId, long count)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            count = Math.Max(0, count);
            if (count == 0) counts.Remove(itemId);
            else counts[itemId] = count;
            Changed?.Invoke(itemId, count);
        }

        public void Add(string itemId, long amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(itemId)) return;
            long n = Count(itemId) + amount;
            counts[itemId] = n;
            Changed?.Invoke(itemId, n);
        }

        /// <summary>Removes items if there are enough. Returns false and changes nothing otherwise.</summary>
        public bool TryRemove(string itemId, long amount)
        {
            if (amount <= 0) return true;
            long have = Count(itemId);
            if (have < amount) return false;
            long n = have - amount;
            if (n == 0) counts.Remove(itemId);
            else counts[itemId] = n;
            Changed?.Invoke(itemId, n);
            return true;
        }
    }
}
