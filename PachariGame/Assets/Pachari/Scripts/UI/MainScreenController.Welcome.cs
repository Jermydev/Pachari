using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The welcome-back summary: time away, time the action ran, why it stopped, what it made.</summary>
    public partial class MainScreenController
    {
        private void ShowWelcome(GameSession session, OfflineReport report)
        {
            CloseHelp(); // first things first: the help comes back when it is asked for
            session.RareFindsWereShown();
            welcomeTitle.text = $"Welcome back, {session.ProfileName}";
            welcomeBody.text = report.Fight != null ? FightSummary(report) : StopSummary(report);
            welcomeBody.EnableInClassList("welcome__stop--warn", report.Fight != null ? report.Fight.Stop != CombatAwayStop.StillFighting && report.Fight.Stop != CombatAwayStop.GoalReached :
                report.StopReason != OfflineStopReason.StillRunning && report.StopReason != OfflineStopReason.NothingRunning && report.StopReason != OfflineStopReason.GoalReached);

            // The summary lives in a box under the stop line, rebuilt each time.
            var details = welcomeBody.parent.Q("welcome-details");
            if (details == null)
            {
                details = new ScrollView(ScrollViewMode.Vertical) { name = "welcome-details" }; // news, finds and lists can be taller than the screen
                details.AddToClassList("welcome__details");
                welcomeBody.parent.Insert(welcomeBody.parent.IndexOf(welcomeBody) + 1, details);
                // Away / active sit above the stop line.
                var times = new VisualElement { name = "welcome-times" };
                times.AddToClassList("welcome__times");
                welcomeBody.parent.Insert(welcomeBody.parent.IndexOf(welcomeBody), times);
            }
            details.Clear();
            var timesRow = welcomeBody.parent.Q("welcome-times");
            timesRow.Clear();
            timesRow.Add(WelcomeStat("AWAY", FormatDuration(report.TimeAway)));
            bool worked = report.Action != null || report.Fight != null;
            var active = WelcomeStat(report.Action != null ? report.Action.Skill.DisplayName.ToUpperInvariant() : report.Fight != null ? "FIGHTING" : "ACTIVE",
                report.Action != null ? FormatDuration(report.TimeActive) : report.Fight != null ? FormatDuration(TimeSpan.FromSeconds(report.Fight.SecondsFought)) : "—");
            active.AddToClassList("welcome__stat--last");
            if (worked) timesRow.Add(active); // "Active: nothing" is no news

            // What an update changed must not go unnoticed, so it comes first.
            if (session.LoadNotes.Count > 0)
            {
                details.Add(WelcomeLine("NEW SINCE LAST TIME", "welcome__heading"));
                foreach (string note in session.LoadNotes) details.Add(WelcomeLine(note, "welcome__note"));
            }
            AddMaxedSkills(details, report);
            AddGoalsReached(details, report);
            details = AddWelcomeSummary(details, report);
            if (report.Action != null)
            {
                var action = WelcomeLine($"{report.Action.DisplayName}  ·  {report.Completions:N0} done", "welcome__action");
                details.Add(action);
                if (report.Produced.Count > 0)
                {
                    details.Add(WelcomeLine("MADE", "welcome__heading"));
                    foreach (var (item, quantity) in report.Produced) details.Add(WelcomeItem(item, $"+{quantity:N0}", false));
                }
                if (report.Used.Count > 0)
                {
                    details.Add(WelcomeLine("USED", "welcome__heading"));
                    foreach (var (item, quantity) in report.Used) details.Add(WelcomeItem(item, $"−{quantity:N0}", true));
                }
                if (report.XpGained > 0 || report.SecondaryXpGained > 0)
                {
                    details.Add(WelcomeLine("XP", "welcome__heading"));
                    string skill = report.Action.Skill.DisplayName;
                    string xp = $"+{report.XpGained:N0} {skill} XP";
                    if (report.LevelAfter > report.LevelBefore) xp += $"   ·   level {report.LevelBefore} → {report.LevelAfter}!";
                    details.Add(WelcomeLine(xp, "welcome__xp"));
                    if (report.SecondaryXpGained > 0 && report.Action.SecondaryXpSkill != null)
                        details.Add(WelcomeLine($"+{report.SecondaryXpGained:N0} {report.Action.SecondaryXpSkill.DisplayName} XP", "welcome__xp"));
                }
            }
            if (report.Fight != null) AddFightDetails(details, report.Fight);
            if (report.Harvests.Count > 0)
            {
                details.Add(WelcomeLine("FARM HARVESTS", "welcome__heading"));
                foreach (var (itemId, quantity) in report.Harvests)
                {
                    var item = database?.FindItem(itemId);
                    details.Add(item != null ? WelcomeItem(item, $"+{quantity:N0}", false)
                        : WelcomeLine($"+{quantity:N0} {itemId}", "welcome__xp"));
                }
            }
            if (report.AutoSold.Count > 0)
            {
                details.Add(WelcomeLine("SOLD AUTOMATICALLY", "welcome__heading"));
                foreach (var (itemId, quantity) in report.AutoSold)
                {
                    var item = database?.FindItem(itemId);
                    details.Add(item != null ? WelcomeItem(item, $"{quantity:N0} sold", false)
                        : WelcomeLine($"{quantity:N0} {itemId} sold", "welcome__xp"));
                }
                details.Add(WelcomeLine($"+{report.AutoSoldGold:N0} gold", "welcome__xp"));
            }
            if (report.PetsFound.Count > 0)
            {
                details.Add(WelcomeLine("NEW COMPANIONS", "welcome__heading"));
                foreach (string id in report.PetsFound)
                {
                    var pet = CompanionCatalog.Find(id);
                    if (pet != null) details.Add(WelcomeLine($"{pet.Name} the {pet.Kind} joined you", "welcome__xp"));
                }
            }
            foreach (string grew in report.PetsGrown) details.Add(WelcomeLine(grew, "welcome__xp"));
            if (report.BountiesFinished.Count > 0 || report.BountiesPaid > 0)
            {
                details.Add(WelcomeLine("DAILY BOUNTIES", "welcome__heading"));
                foreach (string job in report.BountiesFinished) details.Add(WelcomeLine($"Done: {job}", "welcome__xp"));
                if (report.BountiesPaid > 0)
                    details.Add(WelcomeLine($"{report.BountiesPaid} finished bount{(report.BountiesPaid == 1 ? "y" : "ies")} from before today paid {report.BountyGoldPaid:N0} gold", "welcome__xp"));
                if (report.BountyItemsWait) details.Add(WelcomeLine("Your bank is full, so a reward item waits until there is room", "welcome__note"));
            }
            if (report.ContractsFinished.Count > 0)
            {
                details.Add(WelcomeLine("CONTRACT", "welcome__heading"));
                foreach (string done in report.ContractsFinished) details.Add(WelcomeLine(done, "welcome__xp"));
                details.Add(WelcomeLine("Garrick Thorn has new ones for you in the town.", "welcome__note"));
            }
            if (report.WasCapped)
                details.Add(WelcomeLine($"Only the first {OfflineProgress.MaxOfflineHours:0} hours away count.", "welcome__note"));
            FinishWelcome(report);
            welcomeModal.style.display = DisplayStyle.Flex;
        }

        /// <summary>A short break with nothing running has nothing to tell: no window to click away.</summary>
        private static bool IsWorthTelling(OfflineReport report) =>
            report.TimeAway >= TimeSpan.FromMinutes(1) && (report.Action != null || report.Fight != null || report.Harvests.Count > 0
                || report.BountiesPaid > 0 || report.BountiesFinished.Count > 0 || report.TimeAway >= TimeSpan.FromMinutes(30));

        /// <summary>One sentence on how long the action ran and why it stopped.</summary>
        private string StopSummary(OfflineReport report)
        {
            if (report.Action == null)
                return report.Harvests.Count > 0
                    ? "No action was running, but your crops kept growing."
                    : "No action was running, so nothing was gathered.";
            string verb = report.Action.DisplayName;
            string ran = FormatDuration(report.TimeActive);
            switch (report.StopReason)
            {
                case OfflineStopReason.OutOfMaterials:
                    string missing = report.MissingItem != null ? report.MissingItem.DisplayName : "materials";
                    return report.Completions == 0
                        ? $"{verb} didn't start: you're out of {missing}."
                        : $"{verb} ran for {ran} before running out of {missing}.";
                case OfflineStopReason.BankFull:
                    return report.Completions == 0
                        ? $"{verb} didn't start: your bank was full."
                        : $"{verb} ran for {ran} before your bank filled up.";
                case OfflineStopReason.ToolMissing:
                    return $"{verb} didn't start: it needs {ToolNeeded(report.Action)}.";
                case OfflineStopReason.GoalReached:
                    return $"Goal reached: {GoalDoneText(report.Goal)}. The work stopped there after {ran}.";
                default:
                    return report.WasCapped
                        ? $"{verb} ran for the full {OfflineProgress.MaxOfflineHours:0} hours and is still going."
                        : $"{verb} ran the whole time and is still going.";
            }
        }

        /// <summary>One sentence on the fight that carried on while away and why it ended.</summary>
        private string FightSummary(OfflineReport report)
        {
            var fight = report.Fight;
            string ran = FormatDuration(TimeSpan.FromSeconds(fight.SecondsFought));
            switch (fight.Stop)
            {
                case CombatAwayStop.Defeated:
                    return $"You were defeated by {fight.EnemyName} after {ran}. Nothing was lost. Open Combat to fight on.";
                case CombatAwayStop.BankFull:
                    return $"Your bank filled up after {ran}. Make room, then open Combat to carry on.";
                case CombatAwayStop.DungeonCleared:
                    return $"{fight.Location} was cleared after {ran}. Dungeons are not repeated while you are away.";
                case CombatAwayStop.GoalReached:
                    return $"Goal reached: {GoalDoneText(fight.Goal)}. The fight stopped there after {ran}.";
                case CombatAwayStop.Stopped:
                    return $"The fight stopped after {ran}. Check your weapon in Combat.";
                default:
                    return report.WasCapped
                        ? $"You fought for the full {OfflineProgress.MaxOfflineHours:0} hours and are still at it."
                        : "You fought the whole time and are still at it.";
            }
        }

        private void AddFightDetails(VisualElement details, CombatAwayReport fight)
        {
            string style = CombatManager.StyleName(fight.Style);
            details.Add(WelcomeLine($"{fight.Location}  ·  {fight.Kills:N0} defeated", "welcome__action"));
            if (fight.Golden > 0) details.Add(WelcomeLine(fight.Golden == 1 ? "★ One of them was golden!" : $"★ {fight.Golden:N0} of them were golden!", "golden-count"));
            if (fight.StyleXp > 0 || fight.DefenceXp > 0 || fight.Gold > 0)
            {
                details.Add(WelcomeLine("REWARDS", "welcome__heading"));
                string xp = $"+{fight.StyleXp:N0} {style} XP";
                if (fight.StyleLevelAfter > fight.StyleLevelBefore) xp += $"   ·   level {fight.StyleLevelBefore} → {fight.StyleLevelAfter}!";
                if (fight.StyleXp > 0) details.Add(WelcomeLine(xp, "welcome__xp"));
                if (fight.DefenceXp > 0) details.Add(WelcomeLine($"+{fight.DefenceXp:N0} Defence XP", "welcome__xp"));
                if (fight.Gold > 0) details.Add(WelcomeLine($"+{fight.Gold:N0} gold", "welcome__xp"));
            }
            if (fight.Loot.Count > 0)
            {
                details.Add(WelcomeLine("LOOT", "welcome__heading"));
                foreach (var (item, quantity) in fight.Loot) details.Add(WelcomeItem(item, $"+{quantity:N0}", false));
            }
            bool potions = fight.PotionsUsed.item != null && fight.PotionsUsed.quantity > 0;
            bool ammo = fight.AmmoUsed.item != null && fight.AmmoUsed.quantity > 0;
            if (potions || ammo)
            {
                details.Add(WelcomeLine("USED", "welcome__heading"));
                if (potions) details.Add(WelcomeItem(fight.PotionsUsed.item, $"−{fight.PotionsUsed.quantity:N0}", true));
                if (ammo) details.Add(WelcomeItem(fight.AmmoUsed.item, $"−{fight.AmmoUsed.quantity:N0}", true));
            }
        }

        private static VisualElement WelcomeStat(string label, string value)
        {
            var stat = new VisualElement();
            stat.AddToClassList("welcome__stat");
            var top = new Label(label);
            top.AddToClassList("welcome__stat-label");
            var bottom = new Label(value);
            bottom.AddToClassList("welcome__stat-value");
            stat.Add(top);
            stat.Add(bottom);
            return stat;
        }

        private static Label WelcomeLine(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private VisualElement WelcomeItem(ItemDefinition item, string amount, bool used)
        {
            var row = new VisualElement();
            row.AddToClassList("welcome__item");
            var icon = new VisualElement();
            icon.AddToClassList("welcome__item-icon");
            if (item.Icon != null) icon.style.backgroundImage = new StyleBackground(item.Icon);
            var name = new Label(item.DisplayName);
            name.AddToClassList("welcome__item-name");
            GearLook.MarkName(name, item);
            var count = new Label(amount);
            count.AddToClassList(used ? "welcome__item-count--used" : "welcome__item-count");
            row.Add(icon);
            row.Add(name);
            row.Add(count);
            RegisterItemTooltip(row, item);
            return row;
        }

        private static string FormatDuration(TimeSpan t)
        {
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes}m";
            if (t.TotalMinutes >= 1) return $"{(int)t.TotalMinutes}m";
            return t.TotalSeconds >= 1 ? $"{(int)t.TotalSeconds}s" : "0m";
        }
    }
}
