using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Level goals and mastery choices on the screens: "Next goal" on every skill page, the four goals and the choices in the
    /// Mastery window, the message for a goal just reached and the lines in the welcome window.
    /// </summary>
    public partial class MainScreenController
    {
        private Button nextGoalButton, combatGoalsButton;
        private Label nextGoalCaption, nextGoalText;
        private VisualElement masteryMark;
        private string nextGoalKey = "";
        private GameSession goalsSession;
        private readonly HashSet<string> knownOpenChoices = new(StringComparer.Ordinal);
        private string askedChange; // the paid change that was clicked once

        private void SetupLevelGoals(VisualElement root)
        {
            // The screen can be set up again on the same root.
            foreach (string old in new[] { "next-goal", "combat-goals-button" }) root.Q(old)?.RemoveFromHierarchy();
            root.Q(className: "gear-bonus-pair")?.RemoveFromHierarchy(); // SetupGear made a new first button already
            masteryMark?.RemoveFromHierarchy();
            nextGoalButton = new Button(ShowSkillMastery) { name = "next-goal" };
            nextGoalButton.AddToClassList("next-goal");
            nextGoalButton.Add(nextGoalCaption = Words("", "next-goal__caption"));
            nextGoalButton.Add(nextGoalText = Words("", "next-goal__text"));
            if (equipmentToggle?.parent is { } heading) heading.Insert(heading.IndexOf(equipmentToggle), nextGoalButton);
            if (skillMasteryButton != null)
            {
                masteryMark = Div("better-mark", "mastery-mark");
                masteryMark.pickingMode = PickingMode.Ignore;
                skillMasteryButton.Add(masteryMark);
                SetDisplay(masteryMark, false);
            }
            if (root.Q("combat-equipment-slots")?.parent is { } combatGear && combatGear.Q("gear-bonus-button") is { } bonuses)
            {
                combatGoalsButton = new Button(ShowSkillMastery) { text = "Level goals", name = "combat-goals-button", tooltip = "What this skill gives you at levels 25, 50, 75 and 99" };
                combatGoalsButton.AddToClassList("button");
                combatGoalsButton.AddToClassList("gear-bonus-button");
                // Side by side, so the panel gets no taller.
                var pair = Div("gear-bonus-pair");
                bonuses.parent.Insert(bonuses.parent.IndexOf(bonuses), pair);
                pair.Add(bonuses);
                pair.Add(combatGoalsButton);
            }
            nextGoalButton.schedule.Execute(() => RefreshNextGoal()).Every(1000);
        }

        private void BindLevelGoals(GameSession session)
        {
            UnbindLevelGoals();
            goalsSession = session;
            session.LevelGoals.Reached += OnLevelGoalReached;
            session.Choices.Changed += OnMasteryChoiceChanged;
            foreach (var choice in MasteryChoiceCatalog.All) if (session.Choices.IsOpen(choice)) knownOpenChoices.Add(choice.Id);
            RefreshNextGoal(true);
        }

        private void UnbindLevelGoals()
        {
            knownOpenChoices.Clear();
            askedChange = null;
            if (goalsSession == null) return;
            goalsSession.LevelGoals.Reached -= OnLevelGoalReached;
            goalsSession.Choices.Changed -= OnMasteryChoiceChanged;
            goalsSession = null;
        }

        // ---- "Next goal" on the skill page ----

        private void RefreshNextGoal(bool force = false)
        {
            if (nextGoalButton == null || currentSession == null || selected == null) return;
            int level = currentSession.Skills.GetLevel(selected.Id);
            bool choose = currentSession.Choices.HasOpen(selected.Id);
            string key = $"{selected.Id} {level} {currentSession.LevelGoals.ReachedCount} {choose}";
            if (!force && key == nextGoalKey) return;
            nextGoalKey = key;
            SetDisplay(masteryMark, choose);
            if (skillMasteryButton != null)
                skillMasteryButton.tooltip = choose ? "A bonus waits for you to choose" : "Rewards you keep for reaching certain levels";
            // The fishing waters fill the middle of the heading, so there it sits under the description.
            bool narrow = selected.Id == "fishing";
            if (skillDetail?.Q(className: "detail__identity") is { } identity && equipmentToggle?.parent is { } heading && narrow != (nextGoalButton.parent == identity))
            {
                if (narrow) identity.Add(nextGoalButton); else heading.Insert(heading.IndexOf(equipmentToggle), nextGoalButton);
            }
            else if (narrow) nextGoalButton.BringToFront(); // the rod and bait buttons are made anew: it stays below them
            nextGoalButton.EnableInClassList("next-goal--under", narrow);
            var next = currentSession.LevelGoals.NextFor(selected.Id);
            SetDisplay(nextGoalButton, next != null);
            if (next == null) return;
            nextGoalCaption.text = $"NEXT GOAL: LEVEL {next.Level}";
            nextGoalText.text = next.RewardText(currentSession.Titles.Catalog);
            nextGoalButton.tooltip = $"{LevelsToGo(next.Level - level)} Click to see every goal.";
        }

        private static string LevelsToGo(int levels) => levels <= 0 ? "Yours with the next bit of XP." : levels == 1 ? "1 level to go." : $"{levels} levels to go.";

        // ---- Something was reached ----

        private void OnLevelGoalReached(LevelGoal goal)
        {
            if (database?.Get(goal.SkillId) is not { } skill) return;
            string reward = goal.RewardText(currentSession.Titles.Catalog, database);
            string wear = goal.TitleId != null ? " " + WearTitleHint : "";
            notifications.AddEvent($"Level goal, {skill.DisplayName} {goal.Level}: {reward}.{wear}", DateTime.Now);
            RefreshNextGoal(true);
            RefreshSkillMasteryIfOpen();
            speedBonusesDirty = true;
            if (goal.Level >= XpTable.MaxLevel) return; // the party tells it
            SoundEffects.PlayCue(Cue.Goal);
            ShowContentToast(skill.Icon, $"Level goal: {skill.DisplayName} {goal.Level}", goal.TitleId != null ? $"{reward}.\n{WearTitleHint}" : reward, () => OpenMasteryOf(skill));
        }

        /// <summary>Called when a step of Mastery was earned: some of them come with a choice.</summary>
        private void TellAboutOpenChoices()
        {
            if (currentSession == null) return;
            foreach (var choice in MasteryChoiceCatalog.All)
            {
                if (!currentSession.Choices.IsOpen(choice) || !knownOpenChoices.Add(choice.Id) || database?.Get(choice.SkillId) is not { } skill) continue;
                string text = $"{choice.First.Name} or {choice.Second.Name}";
                notifications.AddEvent($"{skill.DisplayName} Mastery: choose {text}", DateTime.Now);
                ShowContentToast(skill.Icon, $"{skill.DisplayName} Mastery: choose a bonus", text, () => OpenMasteryOf(skill));
            }
            RefreshNextGoal(true);
        }

        private void OnMasteryChoiceChanged()
        {
            speedBonusesDirty = true;
            RefreshNextGoal(true);
            RefreshSkillMasteryIfOpen();
            QueueForecastRefresh();
        }

        private void OpenMasteryOf(SkillDefinition skill)
        {
            if (skill == null) return;
            if (selected != skill || !IsShown(skillDetailHost)) Select(skill);
            ShowSkillMastery();
        }

        // ---- The Mastery window ----

        private void AddLevelGoals(VisualElement list)
        {
            list.Add(Words("LEVEL GOALS", "mastery-heading"));
            var row = Div("level-goals");
            int level = currentSession.Skills.GetLevel(selected.Id);
            var next = currentSession.LevelGoals.NextFor(selected.Id);
            foreach (var goal in LevelGoalCatalog.ForSkill(selected.Id))
            {
                bool reached = currentSession.LevelGoals.IsReached(goal);
                var tile = Div("level-goal");
                tile.EnableInClassList("level-goal--reached", reached);
                tile.EnableInClassList("level-goal--next", goal == next);
                tile.Add(Words($"Level {goal.Level}", "level-goal__level"));
                if (currentSession.Titles.Catalog.Find(goal.TitleId) is { } title)
                {
                    tile.Add(Badge(title, database));
                    tile.Add(Words($"Title: {title.Name}", "level-goal__special"));
                    tile.tooltip = goal.Level == XpTable.MaxLevel ? $"Also a party for you. {WearTitleHint}" : WearTitleHint;
                }
                else if (Wardrobe.Find(goal.LookId) is { } dye)
                {
                    var swatch = Div("level-goal__swatch");
                    swatch.style.backgroundColor = LookArt.Tint(dye);
                    tile.Add(swatch);
                    tile.Add(Words($"Dye: {dye.Name}", "level-goal__special"));
                    tile.tooltip = "You put it on in the Shop, under Outfits.";
                }
                else
                {
                    var icon = new Image { image = selected.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("level-goal__icon");
                    tile.Add(icon);
                }
                tile.Add(Words(goal.BonusText, "level-goal__bonus"));
                if (goal.RecipeId != null)
                    tile.Add(reached && database.FindAction(goal.RecipeId)?.Item is { } made ? ItemChip.Of(made, $"Secret recipe: {made.DisplayName}", "level-goal__bonus") : Words("A secret recipe", "level-goal__bonus"));
                tile.Add(Words(reached ? "YOURS" : goal == next ? LevelsToGo(goal.Level - level) : "", "level-goal__state"));
                row.Add(tile);
            }
            list.Add(row);
        }

        /// <summary>The two bonuses of a step, side by side; null for a step without a choice.</summary>
        private VisualElement ChoiceOf(SkillMasteryMilestone milestone)
        {
            if (MasteryChoiceCatalog.Find(milestone.SkillId, milestone.Tier) is not { } choice) return null;
            bool earned = currentSession.Choices.IsEarned(choice);
            int pick = currentSession.Choices.PickOf(choice);
            var box = Div("mastery-choice");
            box.Add(Words(!earned ? "And one of these two, you choose:" : pick == 0 ? "Choose one of these two:" : "You chose:", "mastery-choice__caption"));
            var pair = Div("mastery-choice__pair");
            for (int i = 1; i <= 2; i++)
            {
                int which = i;
                var option = choice.Option(i);
                string asked = choice.Id + which;
                var button = new Button(() => PickMastery(choice, which)) { name = $"choice-{choice.Tier}-{i}" };
                button.AddToClassList("mastery-option");
                button.EnableInClassList("mastery-option--picked", pick == i);
                button.EnableInClassList("mastery-option--open", earned && pick == 0);
                button.Add(Words(option.Name, "mastery-option__name"));
                button.Add(Words(option.Text(choice.SkillId), "mastery-option__text"));
                if (pick != 0 && pick != i)
                    button.Add(Words(askedChange == asked ? $"Click again to pay {choice.ChangeCost:N0} gold" : $"Change for {choice.ChangeCost:N0} gold", "mastery-option__cost"));
                button.SetEnabled(earned);
                pair.Add(button);
            }
            box.Add(pair);
            return box;
        }

        private void PickMastery(MasteryChoice choice, int pick)
        {
            if (currentSession == null || currentSession.Choices.PickOf(choice) == pick) return;
            int cost = currentSession.Choices.CostOf(choice, pick);
            if (cost > 0 && currentSession.Gold < cost)
            {
                ShowNotice($"Changing costs {cost:N0} gold. You have {currentSession.Gold:N0}.", false);
                return;
            }
            string asked = choice.Id + pick;
            if (cost > 0 && askedChange != asked)
            {
                askedChange = asked;
                RefreshAndFocus(choice, pick);
                return;
            }
            askedChange = null;
            if (!currentSession.Choices.Choose(choice, pick)) return;
            SoundEffects.PlayCue(Cue.Claim);
            RefreshAndFocus(choice, pick);
        }

        // The list is built anew, so the keyboard and the controller are put back on the button they pressed.
        private void RefreshAndFocus(MasteryChoice choice, int pick)
        {
            RefreshSkillMasteryIfOpen();
            if (skillMasteryList?.Q<Button>($"choice-{choice.Tier}-{pick}") is not { } button) return;
            button.Focus();
            if (pad?.Active == true) pad.Go(button);
        }

        // ---- The welcome window ----

        private void AddGoalsReached(VisualElement details, OfflineReport report)
        {
            void Line(SkillDefinition skill, string text)
            {
                var line = Div("welcome-maxed", "welcome-goal");
                var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("welcome-maxed__icon");
                line.Add(icon);
                line.Add(Words(text, "welcome-maxed__text"));
                details.Add(line);
            }
            foreach (string id in report.GoalsReached)
                if (LevelGoalCatalog.Find(id) is { } goal && goal.Level < XpTable.MaxLevel && database?.Get(goal.SkillId) is { } skill)
                    Line(skill, $"Level goal, {skill.DisplayName} {goal.Level}: {goal.RewardText(currentSession.Titles.Catalog, database)}");
            foreach (string id in report.ChoicesOpened.Distinct())
                if (database?.Get(id) is { } skill)
                    Line(skill, $"Choose {WithArticle(skill.DisplayName)} Mastery bonus: one waits for you. Press Mastery on its page.");
        }
    }
}
