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
            welcomeTitle.text = $"Welcome back, {session.ProfileName}";
            welcomeBody.text = StopSummary(report);
            welcomeBody.EnableInClassList("welcome__stop--warn",
                report.StopReason != OfflineStopReason.StillRunning && report.StopReason != OfflineStopReason.NothingRunning);

            // The summary lives in a box under the stop line, rebuilt each time.
            var details = welcomeBody.parent.Q("welcome-details");
            if (details == null)
            {
                details = new VisualElement { name = "welcome-details" };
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
            var active = WelcomeStat(report.Action != null ? report.Action.Skill.DisplayName.ToUpperInvariant() : "ACTIVE",
                report.Action != null ? FormatDuration(report.TimeActive) : "—");
            active.AddToClassList("welcome__stat--last");
            timesRow.Add(active);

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
            if (report.WasCapped)
                details.Add(WelcomeLine($"Only the first {OfflineProgress.MaxOfflineHours:0} hours away count.", "welcome__note"));
            welcomeModal.style.display = DisplayStyle.Flex;
        }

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
                default:
                    return report.WasCapped
                        ? $"{verb} ran for the full {OfflineProgress.MaxOfflineHours:0} hours and is still going."
                        : $"{verb} ran the whole time and is still going.";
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
