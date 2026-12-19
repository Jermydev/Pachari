using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Items
{
    /// <summary>
    /// The two marks a player can put on a bank item. Locked: no sell button, trade or donation can
    /// take it, and automatic selling skips it (a recipe the player starts may still use it).
    /// Sell automatically: whenever more of it arrives it turns into gold at once. An item is never
    /// both: locking wins, so a lock can be trusted.
    /// </summary>
    public sealed class ItemMarks
    {
        private readonly HashSet<string> locked = new(StringComparer.Ordinal);
        private readonly HashSet<string> autoSell = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> soldAmounts = new(StringComparer.Ordinal);

        public event Action Changed;
        /// <summary>Raised when something arrives and is turned into gold: (itemId, amount, gold).</summary>
        public event Action<string, long, long> Sold;

        public long SoldGold { get; private set; }

        public bool IsLocked(string itemId) => itemId != null && locked.Contains(itemId);
        public bool IsAutoSell(string itemId) => itemId != null && autoSell.Contains(itemId);
        public IEnumerable<string> LockedIds => locked;
        public IEnumerable<string> AutoSellIds => autoSell;

        public void SetLocked(string itemId, bool on)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            bool changed = on ? locked.Add(itemId) : locked.Remove(itemId);
            if (on) changed |= autoSell.Remove(itemId);
            if (changed) Changed?.Invoke();
        }

        /// <summary>False (nothing changes) when the item is locked.</summary>
        public bool SetAutoSell(string itemId, bool on)
        {
            if (string.IsNullOrEmpty(itemId) || (on && locked.Contains(itemId))) return false;
            if (on ? autoSell.Add(itemId) : autoSell.Remove(itemId)) Changed?.Invoke();
            return true;
        }

        /// <summary>Loads saved marks. Unknown or repeated ids are harmless.</summary>
        public void Restore(IEnumerable<string> lockedIds, IEnumerable<string> autoSellIds)
        {
            locked.Clear();
            autoSell.Clear();
            if (lockedIds != null) foreach (var id in lockedIds) if (!string.IsNullOrEmpty(id)) locked.Add(id);
            if (autoSellIds != null) foreach (var id in autoSellIds) if (!string.IsNullOrEmpty(id) && !locked.Contains(id)) autoSell.Add(id);
        }

        public void RecordSale(string itemId, long amount, long gold)
        {
            soldAmounts.TryGetValue(itemId, out var have);
            soldAmounts[itemId] = have + amount;
            SoldGold += gold;
            Sold?.Invoke(itemId, amount, gold);
        }

        /// <summary>What was sold automatically since the last call, and clears the tally.</summary>
        public (List<KeyValuePair<string, long>> items, long gold) TakeSales()
        {
            var result = (soldAmounts.ToList(), SoldGold);
            soldAmounts.Clear();
            SoldGold = 0;
            return result;
        }
    }
}
