using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// Running totals for one profile, kept by name: kills, gold earned, raids won and so on. Anything
    /// can add to a counter and anything can read one, so achievements need no knowledge of the code
    /// that counts (raids, trading and the town only call <see cref="Add"/> with the names below).
    /// Counters are saved with the profile and only ever go up.
    /// </summary>
    public sealed class GameStats
    {
        // Counters the game keeps itself.
        public const string Kills = "kills";
        public const string BossKills = "bosses";
        public const string Deaths = "deaths";
        public const string Golden = "golden";
        public const string Contracts = "contracts";
        public const string Treasures = "treasures";
        public const string Actions = "actions";
        public const string GoldEarned = "gold.earned";
        public const string Harvests = "farming.harvests";
        public const string BountiesDone = "bounties.done";
        public const string BountyDays = "bounties.days";
        public const string CampGoalsDone = "camp.goals";
        public const string CampMinutes = "camp.minutes";
        /// <summary>1 as soon as every place at the fire was taken once, by this player and others who were really there.</summary>
        public const string FullCamps = "camp.full";
        public const string PotionsBrewed = "potions.brewed";
        /// <summary>Fillings taken out of a cauldron.</summary>
        public const string CauldronsEmptied = "cauldrons.emptied";
        /// <summary>Heavy blows withstood, and the ones of them that were answered with a hit.</summary>
        public const string Withstood = "blows.withstood";
        public const string StruckBack = "blows.struckback";
        // Counters other features add to (raids, trading). Zero until they do.
        public const string RaidsJoined = "raids.joined";
        public const string RaidsWon = "raids.won";
        public const string TradesDone = "trades.done";
        public const string TownUpgrades = "town.upgrades";
        /// <summary>Finished actions in one skill, for example "actions.mining".</summary>
        public static string ActionsIn(string skillId) => Actions + "." + skillId;
        /// <summary>Bottles of one kind of brew drunk, for example "brews.drunk.miners_brew".</summary>
        public static string DrunkOf(string itemId) => "brews.drunk." + itemId;

        private readonly Dictionary<string, long> counters = new(StringComparer.Ordinal);
        // Counters that another part of the game already keeps (the records page). Only what it does not know,
        // such as work from before it existed, is in counters for these.
        private readonly Dictionary<string, Func<long>> followed = new(StringComparer.Ordinal);

        /// <summary>Raised with the counter's name and its new total (not for followed counters moving by themselves).</summary>
        public event Action<string, long> Changed;

        public long Get(string id)
        {
            if (id == null) return 0;
            long own = counters.TryGetValue(id, out long value) ? value : 0;
            return followed.TryGetValue(id, out var live) ? Sum(own, live()) : own;
        }

        /// <summary>Reads this counter from where the game already counts it, so nothing is counted twice.</summary>
        internal void Follow(string id, Func<long> live) => followed[id] = live;

        private static long Sum(long a, long b) => long.MaxValue - a < b ? long.MaxValue : a + b;

        /// <summary>Adds to a counter. Zero or less changes nothing, so a counter never goes down.</summary>
        public void Add(string id, long amount)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return;
            counters[id] = Sum(counters.TryGetValue(id, out long own) ? own : 0, amount);
            Changed?.Invoke(id, Get(id));
        }

        /// <summary>Something counted was undone (a sale bought back). Never below zero.</summary>
        public void TakeBack(string id, long amount)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0 || !counters.TryGetValue(id, out long own) || own <= 0) return;
            counters[id] = Math.Max(0, own - amount);
            Changed?.Invoke(id, Get(id));
        }

        /// <summary>Raises a counter to at least this value (a best score, not a sum).</summary>
        public void RaiseTo(string id, long value)
        {
            if (value > Get(id)) Add(id, value - Get(id));
        }

        public void Save(SaveData data)
        {
            data.gameStats = new List<ItemCountEntry>();
            foreach (string id in counters.Keys.Union(followed.Keys))
                if (Get(id) is var total && total > 0) data.gameStats.Add(new ItemCountEntry { id = id, count = total });
        }

        /// <summary>Loads the saved totals. Call it after the records page is loaded: a followed counter keeps only what is missing there.</summary>
        public void Restore(SaveData data)
        {
            counters.Clear();
            if (data?.gameStats == null) return;
            foreach (var entry in data.gameStats)
            {
                if (string.IsNullOrEmpty(entry.id)) continue;
                long missing = entry.count - (followed.TryGetValue(entry.id, out var live) ? live() : 0);
                if (missing > 0) counters[entry.id] = missing;
            }
        }
    }
}
