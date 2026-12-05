using System;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Save
{
    /// <summary>What happened while the player was away, for the welcome-back popup.</summary>
    public class OfflineReport
    {
        public TimeSpan TimeAway;
        public TimeSpan TimeApplied;
        public bool WasCapped;
        /// <summary>The action stopped because the bank had no slot for its item.</summary>
        public bool BankFull;
        public SkillAction Action;
        public int Completions;
        public long XpGained;
        public long ItemsGained;
        public int LevelBefore;
        public int LevelAfter;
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
            long xpBefore = skills.GetXp(skillId);
            long itemsBefore = action.Item != null ? inventory.Count(action.Item.Id) : 0;
            report.LevelBefore = XpTable.LevelForXp(xpBefore);

            report.BankFull = !runner.HasRoomFor(action);
            report.Completions = runner.Tick(applied.TotalSeconds);

            report.XpGained = skills.GetXp(skillId) - xpBefore;
            report.ItemsGained = action.Item != null ? inventory.Count(action.Item.Id) - itemsBefore : 0;
            report.LevelAfter = skills.GetLevel(skillId);
            return report;
        }
    }
}
