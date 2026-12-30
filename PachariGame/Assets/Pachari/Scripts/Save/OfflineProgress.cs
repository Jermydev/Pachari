using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Save
{
    /// <summary>Why the running action stopped while the player was away.</summary>
    public enum OfflineStopReason
    {
        /// <summary>No action was running when the game closed.</summary>
        NothingRunning,
        /// <summary>It ran for all the time that counts, and is still running.</summary>
        StillRunning,
        /// <summary>An ingredient ran out (<see cref="OfflineReport.MissingItem"/>).</summary>
        OutOfMaterials,
        /// <summary>The bank had no free slot for something it makes.</summary>
        BankFull,
        /// <summary>The tool it needs (a fishing rod) wasn't equipped.</summary>
        ToolMissing,
        /// <summary>It made what the player asked for (<see cref="OfflineReport.Goal"/>).</summary>
        GoalReached,
    }

    /// <summary>Why the fight that carried on while the player was away stopped.</summary>
    public enum CombatAwayStop
    {
        /// <summary>It lasted all the time that counts, and the fight carries on.</summary>
        StillFighting,
        /// <summary>The player fell. Nothing was lost; the fight can be started again.</summary>
        Defeated,
        /// <summary>Loot was waiting and the bank had no free slot.</summary>
        BankFull,
        /// <summary>The last wave fell and the chest was handed over, and the player had not asked for another run.</summary>
        DungeonCleared,
        /// <summary>Something else ended it, such as the weapon no longer being equipped.</summary>
        Stopped,
        /// <summary>The player's "stop after" goal was reached. For a dungeon: all the runs were made.</summary>
        GoalReached,
        /// <summary>No other run of the dungeon began, because it could never have ended (<see cref="WorkGoal.why"/>).</summary>
        TooWeakToWin,
    }

    /// <summary>What an area or dungeon fight did while the player was away.</summary>
    public class CombatAwayReport
    {
        public string Style, Location, EnemyName;
        public bool IsDungeon;
        /// <summary>How many times the dungeon was cleared.</summary>
        public int Runs;
        /// <summary>The chest at its end; null for an area.</summary>
        public ItemDefinition Chest;
        public long ChestsFound => Loot.Find(l => l.item == Chest).quantity;
        public int Kills;
        /// <summary>The dungeons whose maps were found.</summary>
        public readonly List<string> Maps = new();
        /// <summary>How many of them were golden.</summary>
        public int Golden;
        /// <summary>The least health the player had left when an enemy fell, and what is full health. 0 when no enemy fell.</summary>
        public int ClosestHealth, MaximumHealth;
        public long StyleXp, DefenceXp, Gold;
        public int StyleLevelBefore, StyleLevelAfter;
        public double SecondsFought;
        public CombatAwayStop Stop;
        /// <summary>The fall came from a crushing blow: the armour was far too weak.</summary>
        public bool Crushed;
        /// <summary>The "stop after" goal that ended it. For a dungeon its "why" says what stopped the runs early, if anything did.</summary>
        public WorkGoal Goal;
        /// <summary>The arrows, bolts or runes that were used up, by kind, in the order they were begun.</summary>
        public readonly List<(ItemDefinition item, long quantity)> AmmoUsed = new();
        /// <summary>The seconds after which the last one was gone and the player shot makeshift ones; null when that did not happen.</summary>
        public double? AmmoOutAfter;
        internal void CountAmmo(ItemDefinition item, long count) => AddTo(AmmoUsed, item, count);
        /// <summary>The health potions that were drunk, by kind, in the order they were begun.</summary>
        public readonly List<(ItemDefinition item, long quantity)> PotionsUsed = new();
        /// <summary>The kind in the potion slot when the time away began; null without one.</summary>
        public ItemDefinition WornPotion;
        public readonly List<(ItemDefinition item, long quantity)> Loot = new();

        /// <summary>The kind in the slot ran out, and the fight went on with others.</summary>
        public bool DrankOthers => PotionsUsed.Exists(p => p.item != WornPotion);

        public void AddPotions(ItemDefinition item, long quantity) => AddTo(PotionsUsed, item, quantity);
        public void AddLoot(ItemDefinition item, long quantity) => AddTo(Loot, item, quantity);

        private static void AddTo(List<(ItemDefinition item, long quantity)> list, ItemDefinition item, long quantity)
        {
            if (item == null || quantity <= 0) return;
            for (int i = 0; i < list.Count; i++)
                if (list[i].item == item) { list[i] = (item, list[i].quantity + quantity); return; }
            list.Add((item, quantity));
        }
    }

    /// <summary>A fight that did not go on after an update: which one, and why ("your armor is too old for it now").</summary>
    public class StoppedFight
    {
        public string Style, Name, Why;
    }

    /// <summary>What happened while the player was away, for the welcome-back summary.</summary>
    public class OfflineReport
    {
        /// <summary>Wall-clock time since the last save.</summary>
        public TimeSpan TimeAway;
        /// <summary>Time that counts, at most <see cref="OfflineProgress.MaxOfflineTime"/>.</summary>
        public TimeSpan TimeApplied;
        /// <summary>How long the action actually ran before it stopped (or all of TimeApplied).</summary>
        public TimeSpan TimeActive;
        public bool WasCapped;
        public OfflineStopReason StopReason = OfflineStopReason.NothingRunning;
        /// <summary>The ingredient that ran out, when StopReason is OutOfMaterials.</summary>
        public ItemDefinition MissingItem;
        /// <summary>The "stop after" goal that was reached, when StopReason is GoalReached.</summary>
        public WorkGoal Goal;
        /// <summary>The action stopped because the bank had no slot for its item.</summary>
        public bool BankFull => StopReason == OfflineStopReason.BankFull;
        public SkillAction Action;
        /// <summary>The fight that was running, when an update made it too hard and it was stopped before any time was paid.</summary>
        public StoppedFight StoppedFight;
        /// <summary>The area or dungeon fight that carried on while away, if one was running.</summary>
        public CombatAwayReport Fight;
        public int Completions;
        public long XpGained;
        public long ItemsGained;
        public int LevelBefore;
        public int LevelAfter;
        public long SecondaryXpGained;
        /// <summary>How many plots are ripe now and wait for the player.</summary>
        public int RipePlots;
        /// <summary>What the crops taught while away. Only in the first time away after the update to save version 35: before it they were harvested by themselves.</summary>
        public long FarmingXpGained;
        /// <summary>Gold that gear and Mastery made of the goods: of the work, and of the harvests.</summary>
        public long WorkGold, HarvestGold;
        /// <summary>Everything the action put in the bank: its item and any byproducts.</summary>
        public readonly List<(ItemDefinition item, long quantity)> Produced = new();
        /// <summary>Ingredients it used up.</summary>
        public readonly List<(ItemDefinition item, long quantity)> Used = new();
        /// <summary>Farming harvests that came in by themselves while away (item id, amount); see FarmingXpGained.</summary>
        public readonly List<(string itemId, long quantity)> Harvests = new();
        /// <summary>The cauldrons that are ready: what is in them, how many, and whether they finished while the player was away.</summary>
        public readonly List<(ItemDefinition item, int potions, bool now)> CauldronsReady = new();
        /// <summary>Things that came in while away and were sold at once because the player marked them "sell automatically".</summary>
        public readonly List<(string itemId, long quantity)> AutoSold = new();
        public long AutoSoldGold;

        /// <summary>Companions found while away (their ids), and the daily bounties finished or paid at a new day.</summary>
        public readonly List<string> PetsFound = new();
        /// <summary>What Garrick said about contracts that were finished.</summary>
        public readonly List<string> ContractsFinished = new();
        /// <summary>What to say about companions that grew.</summary>
        public readonly List<string> PetsGrown = new();
        /// <summary>Ids of the story pages that turned up.</summary>
        public readonly List<string> StoryPages = new();
        /// <summary>Pieces of treasure maps that turned up.</summary>
        public int MapPieces;
        public readonly List<string> BountiesFinished = new();
        public int BountiesPaid;
        public long BountyGoldPaid;
        public bool BountyItemsWait;
        /// <summary>Skills that reached level 99 while away (their ids).</summary>
        public readonly List<string> MaxedSkills = new();
        /// <summary>Level goals reached while away ("mining.25"), and the skills with a new mastery choice.</summary>
        public readonly List<string> GoalsReached = new(), ChoicesOpened = new();

        public void AddHarvest(string itemId, long quantity)
        {
            for (int i = 0; i < Harvests.Count; i++)
                if (Harvests[i].itemId == itemId) { Harvests[i] = (itemId, Harvests[i].quantity + quantity); return; }
            Harvests.Add((itemId, quantity));
        }
    }

    /// <summary>
    /// Applies time spent away to the action that was running when the game closed,
    /// capped at <see cref="MaxOfflineHours"/>.
    /// </summary>
    public static class OfflineProgress
    {
        public const double MaxOfflineHours = 48;
        public static readonly TimeSpan MaxOfflineTime = TimeSpan.FromHours(MaxOfflineHours);

        /// <summary>
        /// The midnights within this time: how many seconds in, and the day that begins. First to last, the player's own
        /// (<see cref="DateTimeKind.Local"/>) and those of the camp, whose day is the same for everybody (<see cref="DateTimeKind.Utc"/>).
        /// </summary>
        private static List<(double at, DateTime day)> Midnights(DateTime fromUtc, double seconds)
        {
            var found = new List<(double at, DateTime day)>();
            void Add(DateTime firstDay)
            {
                for (var day = firstDay; ; day = day.AddDays(1))
                {
                    double at = (day.ToUniversalTime() - fromUtc).TotalSeconds;
                    if (at >= seconds) return;
                    if (at > 0) found.Add((at, day));
                }
            }
            Add(DateTime.SpecifyKind(fromUtc.ToLocalTime().Date.AddDays(1), DateTimeKind.Local));
            Add(DateTime.SpecifyKind(fromUtc.ToUniversalTime().Date.AddDays(1), DateTimeKind.Utc));
            found.Sort((a, b) => a.at.CompareTo(b.at));
            return found;
        }

        /// <param name="newDay">Called at each midnight on the way, for what goes by the day: with a local time for the player's own, with a UTC time for the camp's.</param>
        public static OfflineReport Apply(ActionRunner runner, PlayerSkills skills, Inventory inventory,
            DateTime lastSavedUtc, DateTime nowUtc, Pachari.Game.CombatManager combat = null, Action<DateTime> newDay = null)
        {
            var count = new OfflineCount(runner, skills, inventory, lastSavedUtc, nowUtc, combat, newDay);
            count.Count(nowUtc, null);
            return count.Report;
        }

        /// <summary>
        /// The same a piece at a time. Only a fight takes long enough to be cut in pieces; everything else is counted at the end in one go.
        /// </summary>
        internal sealed class OfflineCount
        {
            private readonly ActionRunner runner;
            private readonly PlayerSkills skills;
            private readonly Inventory inventory;
            private readonly DateTime lastSavedUtc, beganUtc;
            private readonly Action<DateTime> newDay;
            private readonly Pachari.Game.CombatManager.AwayFight fight;
            private readonly TimeSpan paid;
            // What happens on the way: the midnights, and what runs out.
            private readonly List<(double at, Action then)> stops = new();
            private double midnightsUntil;

            public OfflineReport Report { get; }
            /// <summary>How much of it is counted, from 0 to 1.</summary>
            public float Part => fight == null || Report.TimeApplied <= TimeSpan.Zero ? 0 : (float)Math.Min(1, fight.Fought / Report.TimeApplied.TotalSeconds);

            public OfflineCount(ActionRunner runner, PlayerSkills skills, Inventory inventory,
                DateTime lastSavedUtc, DateTime nowUtc, Pachari.Game.CombatManager combat, Action<DateTime> newDay)
            {
                (this.runner, this.skills, this.inventory, this.lastSavedUtc, this.newDay) = (runner, skills, inventory, lastSavedUtc, newDay);
                beganUtc = nowUtc;
                var away = Away(nowUtc);
                paid = away > MaxOfflineTime ? MaxOfflineTime : away;
                Report = new OfflineReport { TimeAway = away, TimeApplied = paid, WasCapped = away > MaxOfflineTime, Action = runner.Current };
                if (paid > TimeSpan.Zero) fight = combat?.BeginAway();
            }

            /// <summary>Something that happens so many seconds in: everything is counted up to there first. Told before the count begins; not called when the work ends earlier.</summary>
            public void StopAt(double seconds, Action then) => AddStop(seconds, then);

            private void AddStop(double at, Action then)
            {
                int place = stops.FindIndex(s => s.at > at);
                stops.Insert(place < 0 ? stops.Count : place, (at, then));
            }

            // A clock moved backwards gives nothing rather than a negative time.
            private TimeSpan Away(DateTime nowUtc) => nowUtc > lastSavedUtc ? nowUtc - lastSavedUtc : TimeSpan.Zero;

            /// <summary>Counts on. False when the time for this piece was up first.</summary>
            /// <param name="nowUtc">The time now: what went by since the count began is counted as well, also above the most that is paid.</param>
            /// <param name="isTimeUp">Null counts everything in one go.</param>
            public bool Count(DateTime nowUtc, Func<bool> isTimeUp)
            {
                if (nowUtc > beganUtc)
                {
                    Report.TimeAway = Away(nowUtc);
                    Report.TimeApplied = paid + (nowUtc - beganUtc);
                }
                double seconds = Report.TimeApplied.TotalSeconds;
                if (newDay != null && (seconds > midnightsUntil || midnightsUntil == 0))
                {
                    // Those that are found already keep their places.
                    foreach (var midnight in Midnights(lastSavedUtc, seconds))
                        if (midnight.at >= midnightsUntil) AddStop(midnight.at, () => newDay(midnight.day));
                    midnightsUntil = seconds;
                }
                if (fight != null && !fight.Count(seconds, stops, isTimeUp)) return false;
                Report.Fight = fight?.Report;
                Work();
                return true;
            }

            private void Work()
            {
                var report = Report;
                var applied = report.TimeApplied;
                // A running fight is played out by the real combat rules; an action and a fight never run together.
                if (runner.Current == null) return;

                var action = runner.Current;
                string skillId = action.Skill.Id;
                string secondaryId = action.SecondaryXpSkill != null ? action.SecondaryXpSkill.Id : null;
                long xpBefore = skills.GetXp(skillId);
                long secondaryBefore = secondaryId != null ? skills.GetXp(secondaryId) : 0;
                report.LevelBefore = XpTable.LevelForXp(xpBefore);

                // Bank counts before, for what was made and used.
                // Its item, byproducts and, for a fishing cast, everything the rod can catch.
                var outputs = new List<ItemDefinition>(runner.OutputsOf(action));
                foreach (var extra in runner.ExtrasOf(action)) if (!outputs.Contains(extra)) outputs.Add(extra);
                var inputs = new List<ItemDefinition>();
                foreach (var ingredient in action.Ingredients)
                    if (ingredient.item != null && !inputs.Contains(ingredient.item)) inputs.Add(ingredient.item);
                var before = new Dictionary<ItemDefinition, long>();
                foreach (var item in outputs) before[item] = inventory.Count(item.Id);
                foreach (var item in inputs) before[item] = inventory.Count(item.Id);

                double spent = -runner.Elapsed; // what the rounds took, less the progress it already had
                var reason = OfflineStopReason.StillRunning;
                void OnMaterials(SkillAction _) => reason = OfflineStopReason.OutOfMaterials;
                void OnBank(SkillAction _) => reason = OfflineStopReason.BankFull;
                void OnTool(SkillAction _) => reason = OfflineStopReason.ToolMissing;
                void OnGoal(WorkGoal goal) { reason = OfflineStopReason.GoalReached; report.Goal = goal; }
                if (runner.Goals != null) runner.Goals.Reached += OnGoal;
                runner.MaterialsMissing += OnMaterials;
                runner.BankFull += OnBank;
                runner.ToolMissing += OnTool;
                try
                {
                    double worked = 0;
                    void WorkUntil(double at)
                    {
                        double duration = runner.CurrentDuration;
                        int done = runner.Tick(at - worked);
                        report.Completions += done;
                        spent += done * duration;
                        worked = at;
                    }
                    foreach (var (at, then) in stops)
                    {
                        if (at >= applied.TotalSeconds) break;
                        WorkUntil(at);
                        // What a new day hands out is not something the action made or saved.
                        var had = new Dictionary<ItemDefinition, long>();
                        foreach (var item in before.Keys) had[item] = inventory.Count(item.Id);
                        then();
                        foreach (var item in had.Keys) before[item] += inventory.Count(item.Id) - had[item];
                    }
                    WorkUntil(applied.TotalSeconds);
                }
                finally
                {
                    runner.MaterialsMissing -= OnMaterials;
                    runner.BankFull -= OnBank;
                    runner.ToolMissing -= OnTool;
                    if (runner.Goals != null) runner.Goals.Reached -= OnGoal;
                }
                report.StopReason = reason;

                // A stopped action ran only for the completions it made (less the progress it already had).
                report.TimeActive = reason == OfflineStopReason.StillRunning
                    ? applied
                    : TimeSpan.FromSeconds(Math.Min(applied.TotalSeconds, Math.Max(0, spent)));

                if (reason == OfflineStopReason.OutOfMaterials)
                    foreach (var ingredient in action.Ingredients)
                        if (ingredient.item != null && inventory.Count(ingredient.item.Id) < Math.Max(1, ingredient.quantity))
                        { report.MissingItem = ingredient.item; break; }

                foreach (var item in outputs)
                {
                    long gained = inventory.Count(item.Id) - before[item];
                    if (gained > 0) report.Produced.Add((item, gained));
                }
                foreach (var item in inputs)
                {
                    long used = before[item] - inventory.Count(item.Id);
                    if (used > 0) report.Used.Add((item, used));
                }

                report.XpGained = skills.GetXp(skillId) - xpBefore;
                report.SecondaryXpGained = secondaryId != null ? skills.GetXp(secondaryId) - secondaryBefore : 0;
                report.ItemsGained = action.Item != null ? inventory.Count(action.Item.Id) - before[action.Item] : 0;
                report.LevelAfter = skills.GetLevel(skillId);
            }
        }
    }
}
