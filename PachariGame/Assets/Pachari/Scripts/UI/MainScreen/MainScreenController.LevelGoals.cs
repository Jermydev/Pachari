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
    /// Mastery on the screens: "Next reward" on every skill page, choosing a bonus, the message for a level goal just reached and the lines in the welcome window.
    /// </summary>
    public partial class MainScreenController
    {
        private Button nextGoalButton, combatGoalsButton;
        private Label nextGoalCaption, nextGoalText;
        private Label masteryMark;
        private string nextGoalKey = "";
        private GameSession goalsSession;
        private readonly HashSet<string> knownOpenChoices = new(StringComparer.Ordinal);
        private string askedChange; // the paid change that was clicked once

        private void SetupLevelGoals(VisualElement root)
        {
            // The screen can be set up again on the same root.
            foreach (string old in new[] { "next-goal", "combat-goals-button" }) root.Q(old)?.RemoveFromHierarchy();
            combatGoalsButton?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            masteryMark?.RemoveFromHierarchy();
            nextGoalButton = new Button(ShowSkillMastery) { name = "next-goal" };
            nextGoalButton.AddToClassList("next-goal");
            nextGoalButton.Add(nextGoalCaption = Words("", "next-goal__caption"));
            nextGoalButton.Add(nextGoalText = Words("", "next-goal__text"));
            if (equipmentToggle?.parent is { } heading) heading.Insert(heading.IndexOf(equipmentToggle), nextGoalButton);
            if (skillMasteryButton != null)
            {
                masteryMark = Words("", "mastery-mark");
                masteryMark.pickingMode = PickingMode.Ignore;
                skillMasteryButton.Add(masteryMark);
                SetDisplay(masteryMark, false);
            }
            if (root.Q("combat-gear-pair") is { } pair)
            {
                combatGoalsButton = new Button(ShowSkillMastery) { text = "Mastery", name = "combat-goals-button", tooltip = "Rewards you keep for reaching certain levels" };
                combatGoalsButton.AddToClassList("button");
                combatGoalsButton.AddToClassList("gear-bonus-button");
                // Beside the stance while a fight is chosen, beside "More" in a fight.
                pair.Insert(pair.Q("combat-stance") != null ? 1 : 0, combatGoalsButton);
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

        // ---- "Next reward" on the skill page ----

        private void RefreshNextGoal(bool force = false)
        {
            if (nextGoalButton == null || currentSession == null || selected == null) return;
            int level = currentSession.Skills.GetLevel(selected.Id);
            int choose = currentSession.Choices.OpenCountOf(selected.Id);
            string key = $"{selected.Id} {level} {currentSession.LevelGoals.ReachedCount} {choose}";
            if (!force && key == nextGoalKey) return;
            nextGoalKey = key;
            SetDisplay(masteryMark, choose > 0);
            if (masteryMark != null) masteryMark.text = choose.ToString();
            if (skillMasteryButton != null)
                skillMasteryButton.tooltip = choose == 1 ? "A bonus waits for you to choose" : choose > 1 ? $"{choose} bonuses wait for you to choose" : "Rewards you keep for reaching certain levels";
            // The fishing waters fill the middle of the heading, so there it sits under the description.
            bool narrow = selected.Id == "fishing";
            if (skillDetail?.Q(className: "detail__identity") is { } identity && equipmentToggle?.parent is { } heading && narrow != (nextGoalButton.parent == identity))
            {
                if (narrow) identity.Add(nextGoalButton); else heading.Insert(heading.IndexOf(equipmentToggle), nextGoalButton);
            }
            else if (narrow) nextGoalButton.BringToFront(); // the rod and bait buttons are made anew: it stays below them
            nextGoalButton.EnableInClassList("next-goal--under", narrow);
            var next = MasteryRoad.NextFor(currentSession, database, selected.Id);
            // On the pages where the painting is the ground (gathering), Mastery says it when one points at it.
            bool quiet = skillDetailHost != null && skillDetailHost.ClassListContains("skill-detail-host--place");
            if (quiet && next != null && skillMasteryButton != null)
                skillMasteryButton.tooltip += $"\nNext at level {next.Level}: {next.RewardText(currentSession.Titles.Catalog)}";
            SetDisplay(nextGoalButton, next != null && !quiet);
            if (next == null) return;
            nextGoalCaption.text = $"NEXT REWARD: LEVEL {next.Level}";
            nextGoalText.text = next.RewardText(currentSession.Titles.Catalog);
            nextGoalButton.tooltip = $"{LevelsToGo(next.Level - level)} Click to see every reward.";
        }

        private static string LevelsToGo(int levels) => levels <= 0 ? "Yours with the next bit of XP." : levels == 1 ? "1 level to go." : $"{levels} levels to go.";

        // ---- Something was reached ----

        private void OnLevelGoalReached(LevelGoal goal)
        {
            if (database?.Get(goal.SkillId) is not { } skill) return;
            string reward = goal.RewardText(currentSession.Titles.Catalog, database);
            string wear = goal.TitleId != null ? " " + WearTitleHint : "";
            notifications.AddEvent($"{skill.DisplayName} Mastery, level {goal.Level}: {reward}.{wear}", DateTime.Now);
            RefreshNextGoal(true);
            RefreshSkillMasteryIfOpen();
            speedBonusesDirty = true;
            if (goal.Level >= XpTable.MaxLevel) return; // the party tells it
            SoundEffects.PlayCue(Cue.Goal);
            ShowContentToast(skill.Icon, $"{skill.DisplayName} Mastery: level {goal.Level}", goal.TitleId != null ? $"{reward}.\n{WearTitleHint}" : reward, () => OpenMasteryOf(skill));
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
            if ((selected != skill && !(skill.Id == "defence" && IsClassStripShown)) || !IsShown(skillDetailHost)) Select(skill);
            ShowMasteryOf(skill);
        }

        // ---- Choosing in the Mastery window (MainScreenController.MasteryRoad) ----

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
                RefreshMasteryAt($"choice-{choice.Tier}-{pick}");
                return;
            }
            askedChange = null;
            if (!currentSession.Choices.Choose(choice, pick)) return;
            SoundEffects.PlayCue(Cue.Claim);
            RefreshMasteryAt($"choice-{choice.Tier}-{pick}");
        }

        private void RefreshMasteryAt(string name)
        {
            RefreshSkillMasteryIfOpen();
            FocusInMastery(name);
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
                    Line(skill, $"{skill.DisplayName} Mastery, level {goal.Level}: {goal.RewardText(currentSession.Titles.Catalog, database)}");
            foreach (string id in report.ChoicesOpened.Distinct())
                if (database?.Get(id) is { } skill)
                    Line(skill, $"Choose {WithArticle(skill.DisplayName)} Mastery bonus: one waits for you. Press Mastery on its page.");
        }
    }
}
