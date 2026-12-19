using System;
using System.Collections.Generic;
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
        public const string Actions = "actions";
        public const string GoldEarned = "gold.earned";
        public const string Harvests = "farming.harvests";
        public const string BountiesDone = "bounties.done";
        public const string BountyDays = "bounties.days";
        public const string CampGoalsDone = "camp.goals";
        public const string CampMinutes = "camp.minutes";
        // Counters other features add to (raids, trading). Zero until they do.
        public const string RaidsJoined = "raids.joined";
        public const string RaidsWon = "raids.won";
        public const string TradesDone = "trades.done";
        public const string TownUpgrades = "town.upgrades";
        /// <summary>Finished actions in one skill, for example "actions.mining".</summary>
        public static string ActionsIn(string skillId) => Actions + "." + skillId;

        private readonly Dictionary<string, long> counters = new(StringComparer.Ordinal);

        /// <summary>Raised with the counter's name and its new total.</summary>
        public event Action<string, long> Changed;

        public long Get(string id) => id != null && counters.TryGetValue(id, out long value) ? value : 0;

        /// <summary>Adds to a counter. Zero or less changes nothing, so a counter never goes down.</summary>
        public void Add(string id, long amount)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return;
            long now = long.MaxValue - Get(id) < amount ? long.MaxValue : Get(id) + amount;
            counters[id] = now;
            Changed?.Invoke(id, now);
        }

        /// <summary>Raises a counter to at least this value (a best score, not a sum).</summary>
        public void RaiseTo(string id, long value)
        {
            if (value > Get(id)) Add(id, value - Get(id));
        }

        public void Save(SaveData data)
        {
            data.gameStats = new List<ItemCountEntry>();
            foreach (var pair in counters) data.gameStats.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
        }

        public void Restore(SaveData data)
        {
            counters.Clear();
            if (data?.gameStats == null) return;
            foreach (var entry in data.gameStats)
                if (!string.IsNullOrEmpty(entry.id) && entry.count > 0) counters[entry.id] = entry.count;
        }
    }
}
