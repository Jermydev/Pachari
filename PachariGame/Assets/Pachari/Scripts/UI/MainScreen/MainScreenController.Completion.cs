using System.Collections.Generic;
using Pachari.Localization;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The total level badge's drop-down: every skill with its level and how much of the XP to
    /// level 99 it has earned, to one decimal.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class CompletionRow
        {
            public SkillDefinition Skill;
            public Label Level, Percent, Xp;
            public VisualElement Fill;
        }

        private VisualElement completionPanel;
        private ScrollView completionList;
        private Label completionRank, completionPercent, completionSummary;
        private readonly List<CompletionRow> completionRows = new List<CompletionRow>();
        private bool completionRowsBuilt;

        private bool IsCompletionOpen => completionPanel != null && completionPanel.ClassListContains("completion-panel--open") && !IsFadingOut(completionPanel);

        private void SetUpCompletionPanel(VisualElement root)
        {
            completionPanel = root.Q("completion-panel");
            completionList = root.Q<ScrollView>("completion-list");
            completionRank = root.Q<Label>("completion-rank");
            completionPercent = root.Q<Label>("completion-percent");
            completionSummary = root.Q<Label>("completion-summary");
            completionPanel?.BringToFront();
            totalLevelBadge?.RegisterCallback<ClickEvent>(_ => ShowRecords("skills"));
        }

        private void SetCompletionOpen(bool open)
        {
            if (completionPanel == null) return;
            FadeMenu(completionPanel, open, on => completionPanel.EnableInClassList("completion-panel--open", on));
            totalLevelBadge?.EnableInClassList("total-badge--open", open);
            if (!open) return;
            PlaceUnder(completionPanel, totalLevelBadge);
            SetSoundPanelOpen(false);
            SetDebugSkillsOpen(false);
            RefreshCompletionPanel();
        }

        /// <summary>XP towards 99 as a percent, rounded down to one decimal so it reads 100.0% only at 99.</summary>
        internal static float XpPercent(long xp)
        {
            long max = XpTable.MaxXp;
            if (max <= 0 || xp >= max) return 100f;
            return Mathf.Floor(Mathf.Clamp01(xp / (float)max) * 1000f) / 10f;
        }

        private void BuildCompletionRows()
        {
            completionList.Clear();
            completionRows.Clear();
            foreach (SkillGroup group in System.Enum.GetValues(typeof(SkillGroup)))
            {
                bool any = false;
                foreach (var skill in database.Skills)
                {
                    if (skill == null || skill.Group != group) continue;
                    if (!any)
                    {
                        var title = new Label(group.ToString().ToUpperInvariant());
                        title.AddToClassList("completion-panel__group");
                        completionList.Add(title);
                        any = true;
                    }
                    completionList.Add(CreateCompletionRow(skill));
                }
            }
            completionRowsBuilt = true;
        }

        private VisualElement CreateCompletionRow(SkillDefinition skill)
        {
            var row = new VisualElement();
            row.AddToClassList("completion-row");
            row.tooltip = skill.DisplayName;
            row.Add(CreateBadge(skill));

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("completion-row__body");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("completion-row__top");
            var name = new Label(skill.DisplayName) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("completion-row__name");
            var level = new Label { pickingMode = PickingMode.Ignore };
            level.AddToClassList("completion-row__level");
            var percent = new Label { pickingMode = PickingMode.Ignore };
            percent.AddToClassList("completion-row__percent");
            top.Add(name);
            top.Add(level);
            top.Add(percent);

            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("bar");
            bar.AddToClassList("completion-row__bar");
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("bar__fill");
            fill.AddToClassList(GroupClass(skill.Group));
            bar.Add(fill);

            var xp = new Label { pickingMode = PickingMode.Ignore };
            xp.AddToClassList("completion-row__xp");

            body.Add(top);
            body.Add(bar);
            body.Add(xp);
            row.Add(body);

            // Clicking a skill opens it, like the skill list does.
            row.RegisterCallback<ClickEvent>(_ =>
            {
                SetCompletionOpen(false);
                Select(skill);
            });

            completionRows.Add(new CompletionRow { Skill = skill, Level = level, Percent = percent, Xp = xp, Fill = fill });
            return row;
        }

        private void RefreshCompletionPanel()
        {
            if (!IsCompletionOpen || database == null || playerSkills == null) return;
            if (!completionRowsBuilt) BuildCompletionRows();

            int skills = database.Skills.Count;
            int max = skills * XpTable.MaxLevel;
            int total = playerSkills.TotalLevel(database.Skills);
            float percent = CompletionPercent(total, skills, max);
            int tier = RankTier(percent);
            var rank = TotalLevelRanks[tier];
            completionRank.text = PachariLocalization.Get($"rank.{rank.id}", rank.name).ToUpperInvariant();
            completionPercent.text = $"{percent:0.0}% complete";

            long xpSum = 0;
            int maxed = 0;
            foreach (var row in completionRows)
            {
                long xp = playerSkills.GetXp(row.Skill.Id);
                int level = playerSkills.GetLevel(row.Skill.Id);
                float xpPercent = XpPercent(xp);
                xpSum += System.Math.Min(xp, XpTable.MaxXp);
                if (level >= XpTable.MaxLevel) maxed++;
                row.Level.text = $"Lv {level}";
                // The XP curve is steep (level 40 is well under 0.1% of 99): don't call earned XP 0.0%.
                row.Percent.text = xpPercent < 0.1f && xp > 0 ? "<0.1%" : $"{xpPercent:0.0}%";
                row.Xp.text = $"{xp:N0} / {XpTable.MaxXp:N0} XP";
                row.Fill.style.width = Length.Percent(xpPercent);
                row.Percent.EnableInClassList("completion-row__percent--maxed", level >= XpTable.MaxLevel);
            }
            float overallXp = skills > 0 ? XpPercent(xpSum / skills) : 0f;
            string next = tier < TotalLevelRanks.Length - 1
                ? $"Next rank: {TotalLevelRanks[tier + 1].name} at {TotalLevelRanks[tier + 1].from:0.0}%"
                : "Every skill is at 99";
            completionSummary.text = $"{next}\nTotal level {total:N0} / {max:N0}  ·  {maxed} of {skills} skills at 99  ·  {overallXp:0.0}% of all XP";
        }
    }
}
