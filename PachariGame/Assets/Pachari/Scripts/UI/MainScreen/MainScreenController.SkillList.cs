using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The list of skills on the left: its rows, the box that explains a row, and the rank of the whole profile.</summary>
    public partial class MainScreenController
    {
        private readonly Dictionary<string, SkillRow> rows = new();
        private Image skillHoverIcon;
        private SkillDefinition hoveredSkill;
        private sealed class SkillRow
        {
            public SkillDefinition Skill;
            public VisualElement Root;
            public Label Name, Level;
            public VisualElement BarFill;
            public Label Percent;
            public VisualElement CampTags;
            /// <summary>The green dot on the picture: something finished waits here.</summary>
            public VisualElement Ready;
        }

        private void BuildSkillList()
        {
            skillList.Clear();
            rows.Clear();
            if (database == null)
            {
                Debug.LogWarning("MainScreenController has no SkillDatabase assigned.", this);
                return;
            }

            // Camp, Town, Bank, Quests, Journal, Shop, Party and the peddler sit in the header beside the title, leaving the left
            // bar to the skills. (Without the header slot they go back to the top of the list.)
            if (headerNav != null)
            {
                headerNav.Clear();
                combatRow = null;
                if (!phoneLayout) headerNav.Add(CreateCombatRow());
                headerNav.Add(CreateCampRow());
                headerNav.Add(CreateTownRow());
                headerNav.Add(CreateBankRow());
                headerNav.Add(CreateQuestRow());
                headerNav.Add(CreateJournalRow());
                headerNav.Add(CreateShopRow());
                headerNav.Add(CreatePartyRow());
                headerNav.Add(CreatePeddlerRow());
            }
            else
            {
                var nav = new VisualElement();
                nav.AddToClassList("nav-pair");
                nav.Add(CreateCampRow());
                nav.Add(CreateTownRow());
                skillList.Add(nav);
                var services = new VisualElement();
                services.AddToClassList("nav-pair");
                services.Add(CreateBankRow());
                services.Add(CreateQuestRow());
                services.Add(CreateJournalRow());
                services.Add(CreateShopRow());
                services.Add(CreatePartyRow());
                services.Add(CreatePeddlerRow());
                skillList.Add(services);
                if (!phoneLayout) skillList.Add(CreateCombatRow());
            }

            skillList.Add(CreateSkillListHead());
            foreach (SkillGroup group in System.Enum.GetValues(typeof(SkillGroup)))
            {
                if (group == SkillGroup.Combat && !phoneLayout) { BuildClassStrip(); continue; } // on the Combat page
                bool any = false;
                foreach (var skill in database.Skills)
                {
                    if (skill == null || skill.Group != group) continue;
                    if (!any)
                    {
                        // The arrow button lies on the line of the first title, so a title must let the pointer through.
                        var title = new Label(group.ToString().ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
                        title.AddToClassList("group-title");
                        skillList.Add(title);
                        any = true;
                    }
                    skillList.Add(CreateRow(skill));
                }
            }
            if (whatNextBox != null) skillList.Add(whatNextBox);
            ApplySkillListCollapsed();
        }

        // Desktop: the arrow at the top of the skill list folds it down to each skill's icon, level
        // and percent to the next level, giving the skill screen more room. Remembered between runs.
        private Button skillListToggle;

        private VisualElement CreateSkillListHead()
        {
            var head = new VisualElement();
            head.AddToClassList("skill-list__head");
            var title = new Label("SKILLS") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("skill-list__title");
            head.Add(title);
            skillListToggle = new Button(() =>
            {
                GameSettings.SkillListCollapsed = !GameSettings.SkillListCollapsed;
                ApplySkillListCollapsed();
            });
            skillListToggle.AddToClassList("button");
            skillListToggle.AddToClassList("skill-list__toggle");
            // A chevron drawn from two borders of a turned square, so it needs no font glyph.
            var chevron = new VisualElement { pickingMode = PickingMode.Ignore };
            chevron.AddToClassList("skill-list__chevron");
            skillListToggle.Add(chevron);
            head.Add(skillListToggle);
            return head;
        }

        private void ApplySkillListCollapsed()
        {
            if (skillList == null) return;
            bool collapsed = GameSettings.SkillListCollapsed && !phoneLayout;
            skillList.EnableInClassList("skill-list--collapsed", collapsed);
            RefreshWhatNext();
            if (skillListToggle != null)
                skillListToggle.tooltip = collapsed ? "Show skill names" : "Collapse to icons and levels";
        }

        private VisualElement CreateRow(SkillDefinition skill)
        {
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.RegisterCallback<PointerEnterEvent>(_ => ShowSkillHoverTooltip(skill, row));
            row.RegisterCallback<PointerLeaveEvent>(_ => LeaveSkillRow(skill));
            LoadWhenPointedAt(row, () => skill);

            row.AddToClassList("skill-row--" + skill.Group.ToString().ToLowerInvariant());
            var badge = CreateBadge(skill);
            var ready = new VisualElement { pickingMode = PickingMode.Ignore };
            ready.AddToClassList("ready-dot");
            ready.style.display = DisplayStyle.None;
            badge.Add(ready);
            row.Add(badge);

            var text = new VisualElement();
            text.AddToClassList("skill-row__text");
            var top = new VisualElement();
            top.AddToClassList("skill-row__top");
            var name = new Label(skill.DisplayName);
            name.AddToClassList("skill-row__name");
            var level = new Label();
            level.AddToClassList("skill-row__level");
            top.Add(name);
            top.Add(level);

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);
            // The XP bar with the percentage to the next level at its end.
            var barRow = new VisualElement();
            barRow.AddToClassList("skill-row__bar-row");
            var percent = new Label();
            percent.AddToClassList("skill-row__percent");
            barRow.Add(bar);
            barRow.Add(percent);

            text.Add(top);
            text.Add(barRow);
            var campTags = new VisualElement { pickingMode = PickingMode.Ignore };
            campTags.AddToClassList("skill-row__camp");
            campTags.style.display = DisplayStyle.None;
            text.Add(campTags);
            row.Add(text);

            row.RegisterCallback<ClickEvent>(_ => { Select(skill); HideSkillHoverTooltip(skill); }); // the box would lie over the first card

            rows[skill.Id] = new SkillRow { Skill = skill, Root = row, Name = name, Level = level, BarFill = fill, Percent = percent, CampTags = campTags, Ready = ready };
            RefreshRow(skill);
            RefreshCampTags(rows[skill.Id]);
            return row;
        }

        private static VisualElement CreateBadge(SkillDefinition skill)
        {
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(GroupClass(skill.Group));
            if (skill.Icon != null)
            {
                // Pixel-art icon on a dark tile edged in the group colour, drawn at exactly 1x.
                badge.AddToClassList("badge--icon");
                var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("badge__icon");
                badge.Add(icon);
                return badge;
            }
            var letter = new Label(Initial(skill));
            letter.AddToClassList("badge__letter");
            badge.Add(letter);
            return badge;
        }

        private void RefreshRow(SkillDefinition skill)
        {
            if (skill == null || playerSkills == null || !rows.TryGetValue(skill.Id, out var row) || row == null ||
                row.Level == null || row.BarFill == null || row.Percent == null) return;
            long xp = playerSkills.GetXp(skill.Id);
            int level = XpTable.LevelForXp(xp);
            bool maxed = level >= XpTable.MaxLevel;
            float progress = XpTable.ProgressInLevel(xp);
            row.Level.text = level.ToString();
            row.Level.tooltip = $"Level {level} of {XpTable.MaxLevel}";
            row.Level.EnableInClassList("skill-row__level--max", maxed);
            row.BarFill.style.width = Length.Percent(progress * 100f);
            // Rounded down, so it never reads 100% before the level is reached.
            row.Percent.text = maxed ? "MAX" : $"{Mathf.Min(99, Mathf.FloorToInt(progress * 100f))}%";
            row.Percent.tooltip = maxed ? "Max level" : $"{XpTable.XpToNextLevel(xp):N0} XP to level {level + 1}";
            row.Percent.EnableInClassList("skill-row__percent--max", maxed);
            SetReadyDot(row);
            if (hoveredSkill != null && hoveredSkill.Id == skill.Id)
                UpdateSkillHoverTooltip(skill, row.Root);
        }

        /// <summary>What is finished in a skill and waits for the player, or nothing. Not for what could only be started.</summary>
        private string ReadyText(string skillId)
        {
            int count = currentSession == null ? 0 : skillId == Cauldrons.SkillId ? currentSession.Cauldrons.ReadyCount : skillId == "farming" ? currentSession.Farming.RipePlots : 0;
            if (count == 0) return "";
            if (skillId == "farming") return count == 1 ? "1 crop is ripe" : $"{count} crops are ripe";
            return count == 1 ? "1 cauldron is ready" : $"{count} cauldrons are ready";
        }

        private void SetReadyDot(SkillRow row)
        {
            if (row.Ready != null) SetDisplay(row.Ready, ReadyText(row.Skill.Id).Length > 0);
        }

        private void RefreshReadyDot(string skillId)
        {
            if (!rows.TryGetValue(skillId, out var row)) return;
            SetReadyDot(row);
            if (hoveredSkill == row.Skill) UpdateSkillHoverTooltip(row.Skill, row.Root);
        }

        private void ShowSkillHoverTooltip(SkillDefinition skill, VisualElement rowRoot)
        {
            if (skill == null || rowRoot == null || skillHoverTooltip == null || playerSkills == null) return;
            skillLeaveTimer?.Pause();
            hoveredSkill = skill;
            UpdateSkillHoverTooltip(skill, rowRoot);
            SetDisplay(skillHoverTooltip, true);
            skillHoverTooltip.BringToFront();
        }

        // The small gap to the next row does not close the box: it would blink on the way down the list.
        private IVisualElementScheduledItem skillLeaveTimer;
        private void LeaveSkillRow(SkillDefinition skill)
        {
            skillLeaveTimer?.Pause();
            skillLeaveTimer = skillHoverTooltip?.schedule.Execute(() => HideSkillHoverTooltip(skill));
            skillLeaveTimer?.ExecuteLater(ItemHover.GraceMs);
        }

        private void HideSkillHoverTooltip(SkillDefinition skill)
        {
            if (skill == null || hoveredSkill == null || hoveredSkill.Id != skill.Id) return;
            hoveredSkill = null;
            SetDisplay(skillHoverTooltip, false);
        }

        private void UpdateSkillHoverTooltip(SkillDefinition skill, VisualElement rowRoot)
        {
            if (skill == null || rowRoot == null || uiRoot == null || skillHoverTooltip == null || playerSkills == null) return;

            long xp = playerSkills.GetXp(skill.Id);
            int level = XpTable.LevelForXp(xp);
            bool maxed = level >= XpTable.MaxLevel;

            if (skillHoverIcon != null) skillHoverIcon.image = skill.Icon;
            if (skillHoverName != null) skillHoverName.text = skill.DisplayName;
            if (skillHoverLevel != null) skillHoverLevel.text = maxed ? $"LEVEL {level}   ·   MAX" : $"LEVEL {level} / {XpTable.MaxLevel}    ·    {Mathf.FloorToInt(XpTable.ProgressInLevel(xp) * 100f)}% TO NEXT";
            if (skillHoverXp != null)
                skillHoverXp.text = maxed ? $"{xp:N0} total XP" : $"{xp:N0} / {XpTable.XpForLevel(level + 1):N0} XP";
            if (skillHoverRemaining != null)
                skillHoverRemaining.text = maxed ? "All skill levels mastered" : $"{XpTable.XpToNextLevel(xp):N0} XP left to level {level + 1}";
            if (skillHoverReady != null)
            {
                skillHoverReady.text = ReadyText(skill.Id);
                SetDisplay(skillHoverReady, skillHoverReady.text.Length > 0);
            }
            string campLine = CampLineFor(skill);
            if (skillHoverCamp != null) skillHoverCamp.text = campLine;
            SetDisplay(skillHoverCamp, campLine.Length > 0);
            if (skillHoverProgressFill != null)
                skillHoverProgressFill.style.width = Length.Percent(maxed ? 100f : XpTable.ProgressInLevel(xp) * 100f);

            Rect rootBounds = uiRoot.worldBound;
            Rect rowBounds = rowRoot.worldBound;
            float tooltipWidth = Mathf.Clamp(rootBounds.width - 16f, 1f, 352f);
            skillHoverTooltip.style.width = tooltipWidth;
            float tooltipHeight = float.IsNaN(skillHoverTooltip.resolvedStyle.height) ? 170f : Mathf.Max(154f, skillHoverTooltip.resolvedStyle.height);
            float left = rowBounds.xMax - rootBounds.xMin + 10f;
            if (left + tooltipWidth > rootBounds.width - 8f)
                left = rowBounds.xMin - rootBounds.xMin - tooltipWidth - 10f;
            float top = rowBounds.yMin - rootBounds.yMin;
            if (rowRoot.ClassListContains("class-button") && !rowRoot.ClassListContains("class-button--defence")) (left, top) = (rowBounds.xMin - rootBounds.xMin, rowBounds.yMax - rootBounds.yMin + 6f); // under a class
            skillHoverTooltip.style.left = Mathf.Clamp(left, 8f + CardsBegin, Mathf.Max(8f + CardsBegin, rootBounds.width - tooltipWidth - 8f));
            skillHoverTooltip.style.top = Mathf.Clamp(top, 8f, Mathf.Max(8f, rootBounds.height - tooltipHeight - 8f));
        }

        // Rank titles by game completion: 0% is a new profile (every skill at 1), 100% is every
        // skill at 99. Each rank runs from its own percent up to just before the next one's.
        private static readonly (float from, string id, string name)[] TotalLevelRanks =
        {
            (0f, "novice", "Novice"), (5f, "apprentice", "Apprentice"), (15f, "journeyman", "Journeyman"),
            (25f, "adept", "Adept"), (40f, "expert", "Expert"), (55f, "veteran", "Veteran"),
            (70f, "master", "Master"), (85f, "grandmaster", "Grandmaster"), (100f, "legend", "Legend"),
        };

        /// <summary>Completion to one decimal, rounded down so 99.96% never shows as 100.0%.</summary>
        internal static float CompletionPercent(int total, int skills, int max)
        {
            if (max <= skills) return 100f;
            float exact = Mathf.Clamp01((total - skills) / (float)(max - skills)) * 100f;
            return total >= max ? 100f : Mathf.Floor(exact * 10f + 0.0001f) / 10f;
        }

        private void RefreshTotal()
        {
            // The language can finish loading before a profile is open: nothing to total yet.
            if (database == null || playerSkills == null || totalLevelPercent == null) return;
            UpdateRelic();
            RefreshHeader();
            int skills = database.Skills.Count;
            int max = skills * XpTable.MaxLevel;
            int total = playerSkills.TotalLevel(database.Skills);

            float percent = CompletionPercent(total, skills, max);
            int tier = RankTier(percent);
            var rank = TotalLevelRanks[tier];

            // The badge shows the journal and the percent; the rank and total level are on hover.
            totalLevelPercent.text = $"{percent:0.0}%";
            if (totalLevelBadge != null)
            {
                string range = tier < TotalLevelRanks.Length - 1
                    ? $"{rank.name}: {rank.from:0.0}% to {TotalLevelRanks[tier + 1].from - 0.1f:0.0}%. Next: {TotalLevelRanks[tier + 1].name} at {TotalLevelRanks[tier + 1].from:0.0}%."
                    : "Legend: every skill is at 99.";
                totalLevelBadge.tooltip = $"Skills {percent:0.0}% complete (total level {total:N0} of {max:N0}).\n{range}";
            }
        }

        /// <summary>Which rank (Novice ... Legend) a completion percent has earned.</summary>
        private static int RankTier(float percent)
        {
            int tier = 0;
            while (tier < TotalLevelRanks.Length - 1 && percent >= TotalLevelRanks[tier + 1].from) tier++;
            return tier;
        }
    }
}
