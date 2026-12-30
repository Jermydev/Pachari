using System;
using System.Collections.Generic;

namespace Pachari.Items
{
    /// <summary>
    /// The player's bank: item counts keyed by item id. Each different item takes one slot, and a
    /// slot holds any amount of that item. Slots keep the order items were first gained.
    /// Plain C# so it can be saved and checked on the server later.
    /// </summary>
    [Serializable]
    public class Inventory
    {
        public const int DefaultCapacity = 120;

        private readonly Dictionary<string, long> counts = new();
        private readonly List<string> order = new();

        public Inventory(int capacity = DefaultCapacity)
        {
            Capacity = Math.Max(1, capacity);
        }

        /// <summary>Most different items the bank can hold.</summary>
        public int Capacity { get; private set; }

        /// <summary>Raised when the bank gets more slots.</summary>
        public event Action CapacityChanged;

        /// <summary>Makes room for more kinds of items. A bank never gets smaller.</summary>
        public void AddSlots(int slots)
        {
            if (slots <= 0) return;
            Capacity += slots;
            CapacityChanged?.Invoke();
        }

        public int UsedSlots => order.Count;
        public bool IsFull => UsedSlots >= Capacity;

        /// <summary>Item ids in slot order.</summary>
        public IReadOnlyList<string> Slots => order;

        /// <summary>Raised after a count changes: (itemId, newCount).</summary>
        public event Action<string, long> Changed;

        /// <summary>Goes up with every change, for answers about the bank that are kept elsewhere.</summary>
        internal int Version { get; private set; }

        private void Tell(string itemId, long count)
        {
            Version++;
            Changed?.Invoke(itemId, count);
        }

        /// <summary>Raised only when items are added: (itemId, amountAdded, newCount).</summary>
        public event Action<string, long, long> ItemAdded;

        public long Count(string itemId) =>
            itemId != null && counts.TryGetValue(itemId, out var n) ? n : 0;

        /// <summary>Locks and "sell automatically" marks, kept with the bank so every part of the game sees them.</summary>
        public ItemMarks Marks { get; } = new();

        /// <summary>True if the player locked this item: nothing may sell, trade or donate it.</summary>
        public bool IsLocked(string itemId) => Marks.IsLocked(itemId);

        /// <summary>Set by the session: true when new arrivals of this item would be turned into gold.</summary>
        public Func<string, bool> SellsOnArrival { get; set; }

        /// <summary>Set by the session: sells as much of an arrival as nobody needs, at once, and says how many that were. The rest is banked.</summary>
        public Func<string, long, long> ArrivalHandler { get; set; }

        /// <summary>True if the item already has a slot or there is a free slot for it (or it will be sold on arrival).</summary>
        public bool CanAdd(string itemId) =>
            !string.IsNullOrEmpty(itemId) && (counts.ContainsKey(itemId) || !IsFull || SellsOnArrival?.Invoke(itemId) == true);

        /// <summary>True if getting this item would take a new slot.</summary>
        public bool NeedsNewSlot(string itemId) =>
            !string.IsNullOrEmpty(itemId) && !counts.ContainsKey(itemId) && SellsOnArrival?.Invoke(itemId) != true;

        /// <summary>True if this many new kinds of items fit. None always do, even in a bank that holds more kinds than it has slots (an old save).</summary>
        public bool HasSlotsFor(int newKinds) => newKinds <= 0 || UsedSlots + newKinds <= Capacity;

        /// <summary>Every item held, in slot order, for saving.</summary>
        public IEnumerable<KeyValuePair<string, long>> All
        {
            get
            {
                foreach (var id in order)
                    yield return new KeyValuePair<string, long>(id, counts[id]);
            }
        }

        /// <summary>Adds items. Returns false and changes nothing if the bank has no slot for a new item.</summary>
        public bool Add(string itemId, long amount) => AddCore(itemId, amount, true);

        /// <summary>
        /// Returns an already-owned item to the bank without raising ItemAdded. Use for transfers
        /// such as unequipping gear so the obtained-item toast is reserved for genuine gains.
        /// </summary>
        public bool AddSilently(string itemId, long amount) => AddCore(itemId, amount, false);

        /// <summary>Undoes a TryRemove whose other half did not work out. It ignores the slot limit, so nothing can get lost on the way.</summary>
        internal void PutBack(string itemId, long amount) => Set(itemId, Count(itemId) + amount);

        private bool AddCore(string itemId, long amount, bool notifyAsNew)
        {
            if (amount <= 0 || string.IsNullOrEmpty(itemId)) return false;
            // Items marked "sell automatically" turn into gold on arrival. Transfers (AddSilently) are not new arrivals.
            if (notifyAsNew && ArrivalHandler != null && (amount -= ArrivalHandler(itemId, amount)) <= 0) return true;
            if (!CanAdd(itemId)) return false;
            if (!counts.ContainsKey(itemId)) order.Add(itemId);
            long n = Count(itemId) + amount;
            counts[itemId] = n;
            Tell(itemId, n);
            if (notifyAsNew) ItemAdded?.Invoke(itemId, amount, n);
            return true;
        }

        /// <summary>Sets a count directly, as when loading a save. Ignores the slot limit so no saved items are lost.</summary>
        public void Set(string itemId, long count)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            count = Math.Max(0, count);
            if (count == 0)
            {
                if (counts.Remove(itemId)) order.Remove(itemId);
            }
            else
            {
                if (!counts.ContainsKey(itemId)) order.Add(itemId);
                counts[itemId] = count;
            }
            Tell(itemId, count);
        }

        /// <summary>The same bank once more, to try something out in it. Nobody hears of what happens there.</summary>
        internal Inventory Copy()
        {
            var copy = new Inventory(Capacity) { SellsOnArrival = SellsOnArrival };
            foreach (var id in order)
            {
                copy.order.Add(id);
                copy.counts[id] = counts[id];
            }
            return copy;
        }

        /// <summary>Removes items if there are enough. Returns false and changes nothing otherwise. Frees the slot at zero.</summary>
        public bool TryRemove(string itemId, long amount)
        {
            if (amount <= 0) return true;
            long have = Count(itemId);
            if (have < amount) return false;
            long n = have - amount;
            if (n == 0)
            {
                counts.Remove(itemId);
                order.Remove(itemId);
            }
            else counts[itemId] = n;
            Tell(itemId, n);
            return true;
        }
    }
}
