using System;
using System.Collections.Generic;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// How far each town building has been rebuilt, for one profile. A new profile starts every
    /// building at its <see cref="TownCatalog.Building.StartLevel"/>: the inn at level 1, the rest
    /// destroyed (level 0). Ids that are not in <see cref="TownCatalog"/> are ignored.
    /// </summary>
    public class TownState
    {
        private readonly Dictionary<string, int> levels = new();
        // What has been given toward each building's next level: building id, then need number, then amount.
        private readonly Dictionary<string, Dictionary<int, long>> given = new();
        // How much of that came from guests in the player's camp.
        private readonly Dictionary<string, Dictionary<int, long>> byGuests = new();
        // Gifts for a good that the next level doesn't ask for in this game, but in the one that wrote the save (GameSession.IsFromLater).
        private readonly List<TownDonationEntry> later = new();
        // The host's levels while in their camp (only the buildings that help skills), else empty.
        private readonly Dictionary<string, int> shared = new();

        /// <summary>Raised with the building's id and its new level whenever a level changes.</summary>
        public event Action<string, int> LevelChanged;

        /// <summary>Raised when something given toward a level changes (including a level being reached).</summary>
        public event Action<string> ProgressChanged;

        /// <summary>Raised when the host's levels start or stop counting.</summary>
        public event Action SharedChanged;

        public TownState()
        {
            foreach (var building in TownCatalog.Buildings) levels[building.Id] = building.StartLevel;
        }

        /// <summary>The building's level; 0 for an unknown id.</summary>
        public int GetLevel(string id) => id != null && levels.TryGetValue(id, out int level) ? level : 0;

        /// <summary>
        /// Sets a building's level, clamped to 0..<see cref="TownCatalog.MaxLevel"/>.
        /// True if the level changed; false for an unknown id or the same level.
        /// </summary>
        public bool SetLevel(string id, int level)
        {
            if (id == null || !levels.TryGetValue(id, out int current)) return false;
            level = Math.Max(0, Math.Min(TownCatalog.MaxLevel, level));
            if (level == current) return false;
            levels[id] = level;
            given.Remove(id); // what was given belonged to the next level of the old one
            byGuests.Remove(id);
            later.RemoveAll(g => g.building == id);
            LevelChanged?.Invoke(id, level);
            return true;
        }

        /// <summary>Puts a building back to the level a new profile starts with.</summary>
        public bool ResetLevel(string id)
        {
            var building = TownCatalog.Find(id);
            return building != null && SetLevel(id, building.StartLevel);
        }

        /// <summary>Puts every building back to the level a new profile starts with.</summary>
        public void ResetAll()
        {
            foreach (var building in TownCatalog.Buildings) SetLevel(building.Id, building.StartLevel);
        }

        /// <summary>Every building's level added up.</summary>
        public int TotalLevels
        {
            get
            {
                int total = 0;
                foreach (int level in levels.Values) total += level;
                return total;
            }
        }

        public int MaxTotalLevels => TownCatalog.Buildings.Count * TownCatalog.MaxLevel;

        /// <summary>Every building and its level, in catalog order, for saving.</summary>
        public IEnumerable<TownBuildingEntry> All
        {
            get
            {
                foreach (var building in TownCatalog.Buildings)
                    yield return new TownBuildingEntry { id = building.Id, level = levels[building.Id] };
            }
        }

        /// <summary>
        /// Loads saved levels. Buildings missing from the save (an older save, or one added since)
        /// keep their start level; unknown ids are skipped. Raises no events.
        /// </summary>
        public void Restore(IEnumerable<TownBuildingEntry> entries)
        {
            if (entries == null) return;
            foreach (var entry in entries)
                if (entry.id != null && levels.ContainsKey(entry.id))
                    levels[entry.id] = Math.Max(0, Math.Min(TownCatalog.MaxLevel, entry.level));
        }

        // ---- Raising a building: what has been given toward its next level ----

        /// <summary>What the next level of this building asks for; empty at the top or for an unknown id.</summary>
        public IReadOnlyList<TownNeed> NextNeeds(string id) => TownNeeds.For(id, GetLevel(id) + 1);

        /// <summary>How much of one need has been given (never more than the need asks for).</summary>
        public long Given(string id, int need) =>
            id != null && given.TryGetValue(id, out var row) && row.TryGetValue(need, out long amount) ? amount : 0;

        public long Remaining(string id, int need)
        {
            var needs = NextNeeds(id);
            return need >= 0 && need < needs.Count ? Math.Max(0, needs[need].Count - Given(id, need)) : 0;
        }

        /// <summary>
        /// Counts a gift toward a need, up to what it still asks for, and returns how much was taken.
        /// The caller removes that much from the bank. When every need is full the building goes up a level.
        /// </summary>
        public long Give(string id, int need, long amount)
        {
            long take = Math.Min(Math.Max(0, amount), Remaining(id, need));
            if (take <= 0) return 0;
            if (!given.TryGetValue(id, out var row)) given[id] = row = new Dictionary<int, long>();
            row[need] = Given(id, need) + take;
            ProgressChanged?.Invoke(id);
            if (AllGiven(id)) SetLevel(id, GetLevel(id) + 1);
            return take;
        }

        // ---- What guests in the player's camp give ----

        /// <summary>The town is the host's own work: this much of every good comes from them, and all of the gold.</summary>
        public const int HostPercent = 25;

        /// <summary>The most that guests together may give of a need.</summary>
        public static long MostFromGuests(TownNeed need) => need.IsGold ? 0 : need.Count - (need.Count * HostPercent + 99) / 100;

        /// <summary>How much of what was given came from guests.</summary>
        public long GivenByGuests(string id, int need) =>
            id != null && byGuests.TryGetValue(id, out var row) && row.TryGetValue(need, out long amount) ? amount : 0;

        /// <summary>How much guests may still give of a need.</summary>
        public long RoomForGuests(string id, int need)
        {
            var needs = NextNeeds(id);
            return need >= 0 && need < needs.Count ? Math.Max(0, Math.Min(Remaining(id, need), MostFromGuests(needs[need]) - GivenByGuests(id, need))) : 0;
        }

        /// <summary>Counts a guest's gift, up to what guests may give, and returns how much was taken.</summary>
        public long GiveFromGuest(string id, int need, long amount)
        {
            long take = Math.Min(Math.Max(0, amount), RoomForGuests(id, need));
            if (take <= 0) return 0;
            if (!byGuests.TryGetValue(id, out var row)) byGuests[id] = row = new Dictionary<int, long>();
            row[need] = GivenByGuests(id, need) + take;
            return Give(id, need, take);
        }

        private bool AllGiven(string id)
        {
            int count = NextNeeds(id).Count;
            for (int i = 0; i < count; i++) if (Remaining(id, i) > 0) return false;
            return count > 0;
        }

        /// <summary>Everything given so far, for saving.</summary>
        public IEnumerable<TownDonationEntry> Donations
        {
            get
            {
                foreach (var building in TownCatalog.Buildings)
                    if (given.TryGetValue(building.Id, out var row))
                    {
                        var needs = NextNeeds(building.Id);
                        foreach (var pair in row)
                            if (pair.Value > 0 && pair.Key < needs.Count)
                                yield return new TownDonationEntry { building = building.Id, need = pair.Key, amount = pair.Value, of = needs[pair.Key].Count, goods = needs.Count - 1, guests = GivenByGuests(building.Id, pair.Key) };
                    }
                foreach (var gift in later) yield return gift; // behind the others: they say how many goods were asked for
            }
        }

        /// <summary>
        /// Loads saved gifts, ignoring anything that no longer matches a need. Call after <see cref="Restore"/>. Returns the
        /// Hobgoblin sigils that were given when a building still asked for more of them: they go back to the player.
        /// When a need asks for something else than it did, the gift counts for the same part of it: half of the old is half of the new.
        /// </summary>
        public long RestoreDonations(IEnumerable<TownDonationEntry> entries)
        {
            long sigilsBack = 0;
            GiftsConverted = false;
            later.Clear();
            if (entries == null) return 0;
            var goodsThen = new Dictionary<string, int>(); // how many goods the level of a building asked for when they were given
            foreach (var entry in entries)
            {
                if (entry.building == null || !levels.ContainsKey(entry.building)) continue;
                var needs = NextNeeds(entry.building);
                if (entry.need < 0 || entry.need >= needs.Count)
                {
                    if (entry.need > 0 && entry.amount > 0 && needs.Count > 0) later.Add(entry);
                    continue;
                }
                if (!given.TryGetValue(entry.building, out var row)) given[entry.building] = row = new Dictionary<int, long>();
                var need = needs[entry.need];
                bool sigils = need.ItemId == TownNeeds.Sigil;
                int level = GetLevel(entry.building) + 1;
                var before = TownNeeds.GoodsBefore(entry.building, level);
                goodsThen[entry.building] = entry.goods > 0 ? entry.goods : entry.of > 0 ? TownNeeds.GoodsCountThen(entry.building, level) : before.Count;
                long asked = entry.of > 0 ? entry.of : entry.need == 0 ? TownNeeds.GoldBefore(level) : entry.need <= before.Count ? before[entry.need - 1] : need.Count;
                row[entry.need] = sigils ? Math.Max(0, Math.Min(need.Count, entry.amount)) : SamePart(entry.amount, asked, need.Count);
                if (entry.need > 0 && entry.amount > 0 && asked != need.Count) GiftsConverted = true;
                if (sigils) sigilsBack += Math.Max(0, Math.Min(TownNeeds.SigilsBefore, entry.amount) - need.Count);
                long guests = Math.Min(Math.Min(row[entry.need], MostFromGuests(need)), SamePart(entry.guests, asked, need.Count));
                if (guests <= 0) continue;
                if (!byGuests.TryGetValue(entry.building, out var guestRow)) byGuests[entry.building] = guestRow = new Dictionary<int, long>();
                guestRow[entry.need] = guests;
            }
            foreach (var (id, goods) in goodsThen) CreditNewGoods(id, goods);
            // Only the sigils were missing, and there are enough of them now: nothing else would ever finish this level.
            foreach (var building in TownCatalog.Buildings)
                if (given.ContainsKey(building.Id) && AllGiven(building.Id))
                {
                    levels[building.Id]++;
                    given.Remove(building.Id);
                    byGuests.Remove(building.Id);
                    later.RemoveAll(g => g.building == building.Id);
                }
            return sigilsBack;
        }

        /// <summary>The last loading found goods given for a need that asks for something else now.</summary>
        public bool GiftsConverted { get; private set; }

        // Rounded up, so nobody has less than they gave.
        private static long SamePart(long amount, long asked, long asks)
        {
            if (amount <= 0) return 0;
            return amount >= asked ? asks : asked == asks ? amount : (long)Math.Ceiling(amount * (double)asks / asked);
        }

        // A level that asks for one good more than it did: that one counts as given as far as the others were.
        private void CreditNewGoods(string id, int goodsBefore)
        {
            var needs = NextNeeds(id);
            var row = given[id];
            if (goodsBefore >= needs.Count - 1) return;
            double part = 0;
            for (int i = 1; i <= goodsBefore; i++)
            {
                part += Given(id, i) / (double)needs[i].Count / goodsBefore;
                if (Given(id, i) > 0) GiftsConverted = true;
            }
            for (int i = goodsBefore + 1; i < needs.Count; i++)
                if (part > 0) row[i] = Math.Min(needs[i].Count, (long)Math.Ceiling(needs[i].Count * part - 1e-6));
        }

        // ---- The host's town, while in their camp ----

        /// <summary>
        /// The level a skill bonus is worked out from: the player's own, or the host's if better while in the host's camp.
        /// </summary>
        public int EffectiveLevel(string id) => Math.Max(GetLevel(id), shared.TryGetValue(id ?? "", out int level) ? level : 0);

        public bool HasShared => shared.Count > 0;

        /// <summary>The host's level of a building the player is borrowing, or 0.</summary>
        public int SharedLevel(string id) => shared.TryGetValue(id ?? "", out int level) ? level : 0;

        /// <summary>Starts or changes the host's levels (null or empty ends them). Only buildings that help skills are kept.</summary>
        public void SetShared(IReadOnlyDictionary<string, int> hostLevels)
        {
            var next = new Dictionary<string, int>();
            if (hostLevels != null)
                foreach (var pair in hostLevels)
                    if (TownBonuses.IsShared(pair.Key) && pair.Value > 0)
                        next[pair.Key] = Math.Min(TownCatalog.MaxLevel, pair.Value);
            bool same = next.Count == shared.Count;
            if (same) foreach (var pair in next) if (!shared.TryGetValue(pair.Key, out int old) || old != pair.Value) same = false;
            if (same) return;
            shared.Clear();
            foreach (var pair in next) shared[pair.Key] = pair.Value;
            SharedChanged?.Invoke();
        }
    }
}
