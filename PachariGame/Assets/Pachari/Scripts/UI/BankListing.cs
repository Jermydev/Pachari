using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.UI
{
    /// <summary>How the bank grid is ordered. Newest: the item that got its slot last stands first.</summary>
    public enum BankSortMode { Newest, Name, Value, StackValue, Type }

    /// <summary>One bank row as the sorter sees it: no Unity objects, so it can be tested.</summary>
    public readonly struct BankEntry
    {
        public readonly string Id, Name, TypeName;
        public readonly long Count;
        /// <summary>The gold for one. Of arrows ten are a price, so it can be less than a coin.</summary>
        public readonly double Value;
        /// <summary>Position of the item's skill in the skill list; items with no skill come last.</summary>
        public readonly int TypeOrder;

        public BankEntry(string id, string name, long count, double value, int typeOrder, string typeName)
        {
            Id = id; Name = name; Count = count; Value = value; TypeOrder = typeOrder; TypeName = typeName;
        }

        public double StackValue => Count * Value;
    }

    /// <summary>One "sell this many" choice for the bank's item panel.</summary>
    public readonly struct SellChoice
    {
        public readonly string Label;
        public readonly long Amount;
        public SellChoice(string label, long amount) { Label = label; Amount = amount; }
    }

    /// <summary>Sorting, searching and the sell amounts of the bank. Never touches the stored order.</summary>
    public static class BankListing
    {
        public static readonly string[] SortNames = { "Newest first", "Name", "Value", "Stack value", "Type" };

        /// <summary>Entries matching the search text (any part of the name, ignoring case), in the chosen order. They come in as the bank keeps them: oldest first.</summary>
        public static List<BankEntry> Arrange(IEnumerable<BankEntry> entries, BankSortMode mode, string search)
        {
            string needle = (search ?? "").Trim();
            var list = needle.Length == 0 ? new List<BankEntry>(entries)
                : entries.Where(e => (e.Name ?? e.Id).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            list.Reverse();
            // Each sort is stable (OrderBy keeps the incoming order for ties), so equal items stay newest-first.
            switch (mode)
            {
                case BankSortMode.Name: return list.OrderBy(e => e.Name ?? e.Id, StringComparer.OrdinalIgnoreCase).ToList();
                case BankSortMode.Value: return list.OrderByDescending(e => e.Value).ToList();
                case BankSortMode.StackValue: return list.OrderByDescending(e => e.StackValue).ToList();
                case BankSortMode.Type:
                    return list.OrderBy(e => e.TypeOrder).ThenBy(e => e.Name ?? e.Id, StringComparer.OrdinalIgnoreCase).ToList();
                default: return list;
            }
        }

        /// <summary>
        /// The amounts offered for a stack of <paramref name="owned"/>: 1, 10, 100, half, all but 1 and all.
        /// An amount that would be the same as another, or that is not smaller than the stack, is left out
        /// (except All, which is always offered).
        /// </summary>
        public static List<SellChoice> SellChoices(long owned)
        {
            var result = new List<SellChoice>();
            if (owned < 1) return result;
            var seen = new HashSet<long>();
            void Offer(string label, long amount)
            {
                if (amount < 1 || amount >= owned || !seen.Add(amount)) return;
                result.Add(new SellChoice(label, amount));
            }
            Offer("1", 1);
            Offer("10", 10);
            Offer("100", 100);
            Offer("Half", owned / 2);
            Offer("All but 1", owned - 1);
            result.Add(new SellChoice("All", owned));
            return result;
        }

        /// <summary>Gold for selling an amount, which stops at the largest number instead of wrapping around.</summary>
        public static long GoldFor(long amount, long unitValue) =>
            amount <= 0 || unitValue <= 0 ? 0 : amount > long.MaxValue / unitValue ? long.MaxValue : amount * unitValue;

        /// <summary>
        /// Reads a typed amount: digits only (commas and spaces are ignored), at least 1, at most what is owned.
        /// Returns 0 when there is nothing usable to sell.
        /// </summary>
        public static long ParseAmount(string text, long owned)
        {
            if (owned < 1 || string.IsNullOrWhiteSpace(text)) return 0;
            var digits = new string(text.Where(char.IsDigit).ToArray());
            if (digits.Length == 0) return 0;
            if (!long.TryParse(digits, out var n)) n = owned;
            return Math.Min(Math.Max(n, 0), owned);
        }
    }
}
