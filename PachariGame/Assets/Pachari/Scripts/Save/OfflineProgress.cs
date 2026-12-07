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
        /// <summary>The action stopped because the bank had no slot for its item.</summary>
        public bool BankFull => StopReason == OfflineStopReason.BankFull;
        public SkillAction Action;
        public int Completions;
        public long XpGained;
        public long ItemsGained;
        public int LevelBefore;
        public int LevelAfter;
        public long SecondaryXpGained;
        /// <summary>Everything the action put in the bank: its item and any byproducts.</summary>
        public readonly List<(ItemDefinition item, long quantity)> Produced = new();
        /// <summary>Ingredients it used up.</summary>
        public readonly List<(ItemDefinition item, long quantity)> Used = new();
        /// <summary>Farming harvests collected from the plots while away (item id, amount).</summary>
        public readonly List<(string itemId, long quantity)> Harvests = new();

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

        public static OfflineReport Apply(ActionRunner runner, PlayerSkills skills, Inventory inventory,
            DateTime lastSavedUtc, DateTime nowUtc)
        {
            var away = nowUtc - lastSavedUtc;
            // A clock moved backwards gives nothing rather than a negative time.
            if (away < TimeSpan.Zero) away = TimeSpan.Zero;
            var applied = away > MaxOfflineTime ? MaxOfflineTime : away;

            var report = new OfflineReport
            {
                TimeAway = away,
                TimeApplied = applied,
                WasCapped = away > MaxOfflineTime,
                Action = runner.Current,
            };
            if (runner.Current == null) return report;

            var action = runner.Current;
            string skillId = action.Skill.Id;
            string secondaryId = action.SecondaryXpSkill != null ? action.SecondaryXpSkill.Id : null;
            long xpBefore = skills.GetXp(skillId);
            long secondaryBefore = secondaryId != null ? skills.GetXp(secondaryId) : 0;
            report.LevelBefore = XpTable.LevelForXp(xpBefore);

            // Bank counts before, for what was made and used.
            var outputs = new List<ItemDefinition>();
            if (action.Item != null) outputs.Add(action.Item);
            foreach (var drop in action.Byproducts)
                if (drop.item != null && !outputs.Contains(drop.item)) outputs.Add(drop.item);
            var inputs = new List<ItemDefinition>();
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null && !inputs.Contains(ingredient.item)) inputs.Add(ingredient.item);
            var before = new Dictionary<ItemDefinition, long>();
            foreach (var item in outputs) before[item] = inventory.Count(item.Id);
            foreach (var item in inputs) before[item] = inventory.Count(item.Id);

            double duration = runner.CurrentDuration;
            double elapsedBefore = runner.Elapsed;
            var reason = OfflineStopReason.StillRunning;
            void OnMaterials(SkillAction _) => reason = OfflineStopReason.OutOfMaterials;
            void OnBank(SkillAction _) => reason = OfflineStopReason.BankFull;
            void OnTool(SkillAction _) => reason = OfflineStopReason.ToolMissing;
            runner.MaterialsMissing += OnMaterials;
            runner.BankFull += OnBank;
            runner.ToolMissing += OnTool;
            try { report.Completions = runner.Tick(applied.TotalSeconds); }
            finally
            {
                runner.MaterialsMissing -= OnMaterials;
                runner.BankFull -= OnBank;
                runner.ToolMissing -= OnTool;
            }
            report.StopReason = reason;

            // A stopped action ran only for the completions it made (less the progress it already had).
            report.TimeActive = reason == OfflineStopReason.StillRunning
                ? applied
                : TimeSpan.FromSeconds(Math.Min(applied.TotalSeconds, Math.Max(0, report.Completions * duration - elapsedBefore)));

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
            return report;
        }
    }
}
