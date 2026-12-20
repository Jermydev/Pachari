using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Items
{
    /// <summary>One sale: how many of what, for how much gold, and when (seconds since 1970, UTC).</summary>
    [Serializable]
    public sealed class Sale
    {
        public string itemId;
        public long amount, gold, when;
        /// <summary>Sold on arrival because the item is marked "sell automatically".</summary>
        public bool auto;
        public Sale Copy() => new() { itemId = itemId, amount = amount, gold = gold, when = when, auto = auto };
    }

    /// <summary>
    /// The last sales, newest first. Each can be bought back, whole or in parts, for exactly the gold it brought: all parts
    /// together cost what was paid, so nobody gains or loses by it.
    /// </summary>
    public sealed class SoldLately
    {
        public const int Most = 20;
        private readonly List<Sale> sales = new();
        public event Action Changed;
        public IReadOnlyList<Sale> All => sales;

        /// <summary>Automatic sales of the same item grow into one line, or a day of fishing would push everything else out.</summary>
        public void Record(string itemId, long amount, long gold, DateTime nowUtc, bool auto = false)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0 || gold < 0) return;
            var sale = auto ? sales.Find(s => s.auto && s.itemId == itemId) : null;
            if (sale != null && (long.MaxValue - sale.amount < amount || long.MaxValue - sale.gold < gold)) sale = null;
            if (sale != null) sales.Remove(sale);
            else sale = new Sale { itemId = itemId, auto = auto };
            sale.amount += amount;
            sale.gold += gold;
            sale.when = new DateTimeOffset(nowUtc).ToUnixTimeSeconds();
            sales.Insert(0, sale);
            if (sales.Count > Most) sales.RemoveRange(Most, sales.Count - Most);
            Changed?.Invoke();
        }

        /// <summary>What this many of it cost: their share of the gold, rounded up. The last ones cost what is left.</summary>
        public static long PriceOf(Sale sale, long amount)
        {
            if (sale == null || amount <= 0) return 0;
            if (amount >= sale.amount) return sale.gold;
            return Math.Min(sale.gold, (long)Math.Ceiling((decimal)sale.gold * amount / sale.amount));
        }

        /// <summary>Takes them off the list, after they were paid for. A sale that is bought back whole is gone.</summary>
        public void Take(Sale sale, long amount)
        {
            if (!sales.Contains(sale) || amount <= 0) return;
            long price = PriceOf(sale, amount);
            if (amount >= sale.amount) sales.Remove(sale);
            else { sale.gold -= price; sale.amount -= amount; }
            Changed?.Invoke();
        }

        public List<Sale> Save() => sales.Select(s => s.Copy()).ToList();

        /// <param name="saved">The sales of a save; null in older ones.</param>
        /// <param name="nameNow">What an item from an older save is called now; null drops it.</param>
        public void Restore(List<Sale> saved, Func<string, string> nameNow = null)
        {
            sales.Clear();
            if (saved == null) return;
            foreach (var sale in saved)
            {
                if (sale == null || sale.amount <= 0 || sale.gold < 0 || sales.Count >= Most) continue;
                var copy = sale.Copy();
                if (nameNow != null) copy.itemId = nameNow(sale.itemId);
                if (!string.IsNullOrEmpty(copy.itemId)) sales.Add(copy);
            }
        }
    }
}
