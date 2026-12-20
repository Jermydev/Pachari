using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Items
{
    /// <summary>A tab the player made: a name, the item on it, and which kinds of items live there.</summary>
    [Serializable]
    public sealed class BankTab
    {
        public int id;
        public string name;
        /// <summary>The item whose picture stands on the tab; empty for the first one in it.</summary>
        public string icon;
        /// <summary>Set: a kind that runs out goes back to its normal tab. Unset: its place is kept for the next ones.</summary>
        public bool forgets;
        public List<string> items = new();
        public BankTab Copy() => new() { id = id, name = name, icon = icon, forgets = forgets, items = new List<string>(items) };
    }

    /// <summary>
    /// The player's own bank tabs. They only say where a kind of item is shown: the bank itself knows nothing of them, so
    /// nothing can get lost. A kind is in one own tab at most; everything else stays in the automatic tabs.
    /// </summary>
    public sealed class BankTabs
    {
        public const int Most = 10, LongestName = 16;

        private readonly List<BankTab> tabs = new();
        private readonly Dictionary<string, BankTab> places = new(StringComparer.Ordinal);
        private readonly Inventory inventory;

        public event Action Changed;
        public IReadOnlyList<BankTab> All => tabs;
        public bool IsFull => tabs.Count >= Most;

        public BankTabs(Inventory inventory)
        {
            this.inventory = inventory;
            inventory.Changed += (itemId, count) => { if (count == 0 && TabOf(itemId) is { forgets: true }) Move(itemId, null); };
        }

        /// <summary>The own tab this kind of item is in, or null.</summary>
        public BankTab TabOf(string itemId) => itemId != null && places.TryGetValue(itemId, out var tab) ? tab : null;
        public BankTab Find(int id) => tabs.Find(t => t.id == id);

        /// <summary>A new tab at the end; null when there are ten already.</summary>
        public BankTab Add(string name)
        {
            if (IsFull) return null;
            var tab = new BankTab { id = NextId, name = Clean(name) ?? FreeName() };
            tabs.Add(tab);
            Changed?.Invoke();
            return tab;
        }

        private int NextId => tabs.Count == 0 ? 1 : tabs.Max(t => t.id) + 1;

        private static string Clean(string name)
        {
            name = string.Join(" ", (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return name.Length == 0 ? null : name.Length > LongestName ? name.Substring(0, LongestName).TrimEnd() : name;
        }

        private string FreeName()
        {
            for (int n = 1; ; n++) if (tabs.All(t => t.name != "My tab " + n)) return "My tab " + n;
        }

        /// <summary>An empty name changes nothing.</summary>
        public void Rename(BankTab tab, string name)
        {
            if (tab == null || Clean(name) is not { } clean || clean == tab.name) return;
            tab.name = clean;
            Changed?.Invoke();
        }

        public void SetIcon(BankTab tab, string itemId)
        {
            if (tab == null || tab.icon == itemId) return;
            tab.icon = itemId;
            Changed?.Invoke();
        }

        public void SetForgets(BankTab tab, bool forgets)
        {
            if (tab == null || tab.forgets == forgets) return;
            tab.forgets = forgets;
            if (forgets) foreach (string gone in tab.items.Where(i => inventory.Count(i) == 0).ToList()) Place(gone, null);
            Changed?.Invoke();
        }

        /// <summary>Puts a kind of item in this tab; null sends it back to its automatic tab.</summary>
        public void Move(string itemId, BankTab tab)
        {
            if (Place(itemId, tab)) Changed?.Invoke();
        }

        public void MoveAll(IEnumerable<string> itemIds, BankTab tab)
        {
            bool any = false;
            foreach (string id in itemIds.ToList()) any |= Place(id, tab);
            if (any) Changed?.Invoke();
        }

        private bool Place(string itemId, BankTab tab)
        {
            var from = TabOf(itemId);
            if (string.IsNullOrEmpty(itemId) || from == tab || tab != null && !tabs.Contains(tab)) return false;
            from?.items.Remove(itemId);
            if (from != null && from.icon == itemId) from.icon = null;
            if (tab == null) places.Remove(itemId);
            else { tab.items.Add(itemId); places[itemId] = tab; }
            return true;
        }

        /// <summary>One place to the left (-1) or right (+1).</summary>
        public bool Shift(BankTab tab, int step)
        {
            int at = tabs.IndexOf(tab), to = at + step;
            if (at < 0 || to < 0 || to >= tabs.Count) return false;
            tabs.RemoveAt(at);
            tabs.Insert(to, tab);
            Changed?.Invoke();
            return true;
        }

        /// <summary>The tab goes, its items are in their automatic tabs again.</summary>
        public void Remove(BankTab tab)
        {
            if (!tabs.Remove(tab)) return;
            foreach (string id in tab.items) places.Remove(id);
            Changed?.Invoke();
        }

        public List<BankTab> Save() => tabs.Select(t => t.Copy()).ToList();

        /// <param name="saved">The tabs of a save; null in older ones.</param>
        /// <param name="nameNow">What an item from an older save is called now; null drops it.</param>
        public void Restore(List<BankTab> saved, Func<string, string> nameNow = null)
        {
            tabs.Clear();
            places.Clear();
            if (saved == null) return;
            foreach (var entry in saved)
            {
                if (entry == null || tabs.Count >= Most) continue;
                var tab = new BankTab { id = entry.id > 0 && Find(entry.id) == null ? entry.id : NextId, icon = entry.icon, forgets = entry.forgets };
                tab.name = Clean(entry.name) ?? FreeName();
                foreach (string old in entry.items ?? new List<string>())
                {
                    string id = nameNow != null ? nameNow(old) : old;
                    if (string.IsNullOrEmpty(id) || places.ContainsKey(id)) continue;
                    tab.items.Add(id);
                    places[id] = tab;
                }
                tabs.Add(tab);
            }
        }
    }
}
