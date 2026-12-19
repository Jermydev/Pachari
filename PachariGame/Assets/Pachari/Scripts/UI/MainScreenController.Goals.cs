using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The goal box in the header: up to three pinned goals with their progress and the time left at the current speed,
    /// and a button to fold it away. Goals are pinned from their own pages (skill, quest, bounty, town, shop, bank).
    /// </summary>
    public partial class MainScreenController
    {
        private const string GoalFoldKey = "pachari.goalbox.folded";
        private VisualElement goalBox, goalRows;
        private Button goalFold, forecastPin;
        private string goalRowsKey = "";
        private readonly List<(Label title, Label eta, VisualElement fill, VisualElement row)> goalRowViews = new();

        private void SetUpGoalBox(VisualElement root)
        {
            var right = root.Q("header")?.Q(className: "header__right");
            if (right == null) return;
            goalBox?.RemoveFromHierarchy();
            goalBox = new VisualElement { name = "goal-box" };
            goalBox.AddToClassList("goal-box");
            goalFold = new Button(() => SetGoalFolded(PlayerPrefs.GetInt(GoalFoldKey, 0) == 0)) { name = "goal-fold" };
            goalFold.AddToClassList("goal-box__fold");
            goalRows = new VisualElement();
            goalRows.AddToClassList("goal-box__rows");
            goalBox.Add(goalFold);
            goalBox.Add(goalRows);
            right.Insert(0, goalBox);
            goalBox.schedule.Execute(RefreshGoalBox).Every(1000);

            // The level goal is pinned from the skill's own forecast, beside the time to goal.
            if (forecastEta?.parent != null)
            {
                forecastPin?.RemoveFromHierarchy();
                forecastPin = new Button(PinForecastGoal) { tooltip = "Show this goal in the box at the top" };
                forecastPin.AddToClassList("button");
                forecastPin.AddToClassList("goal-pin");
                forecastEta.parent.Add(forecastPin);
            }
        }

        private void BindGoals(GameSession session)
        {
            session.Pins.Changed += RefreshGoalBox;
            session.Pins.Changed += RefreshGoldShopIfNeeded; // its pin buttons
            RefreshGoalBox();
        }

        private void UnbindGoals()
        {
            currentSession.Pins.Changed -= RefreshGoalBox;
            currentSession.Pins.Changed -= RefreshGoldShopIfNeeded;
        }

        private void SetGoalFolded(bool folded)
        {
            PlayerPrefs.SetInt(GoalFoldKey, folded ? 1 : 0);
            RefreshGoalBox();
        }

        private void RefreshGoalBox()
        {
            if (goalBox == null) return;
            var pins = currentSession?.Pins;
            bool shown = pins != null;
            goalBox.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            bool folded = PlayerPrefs.GetInt(GoalFoldKey, 0) == 1;
            string questKey = pins.Goals.Count < GoalTracker.MaxGoals ? NextQuestKey() : ""; // three goals fill the box
            bool empty = pins.Goals.Count == 0 && questKey.Length == 0;
            goalFold.text = folded || empty ? $"Goals ({pins.Goals.Count})" : "Hide";
            goalFold.tooltip = pins.Goals.Count == 0 ? "Pin up to three goals from a skill, quest, bounty, town building, shop upgrade, bank item, bank space or the Endless Tower." : folded ? "Show the goals" : "Fold the goals away";
            goalBox.EnableInClassList("goal-box--small", folded || empty); // just the button, so the header keeps its room
            goalRows.style.display = folded || empty ? DisplayStyle.None : DisplayStyle.Flex;
            if (folded) return;

            string key = string.Join(",", pins.Goals.Select(g => g.Key)) + questKey;
            if (key != goalRowsKey)
            {
                goalRowsKey = key;
                goalRows.Clear();
                goalRowViews.Clear();
                foreach (var goal in pins.Goals.ToList())
                {
                    // One line a goal: the progress is the shading behind the words.
                    var row = new VisualElement();
                    row.AddToClassList("goal-box__row");
                    var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                    fill.AddToClassList("goal-box__fill");
                    var title = new Label { pickingMode = PickingMode.Ignore };
                    title.AddToClassList("goal-box__title");
                    var eta = new Label { pickingMode = PickingMode.Ignore };
                    eta.AddToClassList("goal-box__eta");
                    var drop = new Button(() => pins.Unpin(goal)) { text = "×", tooltip = "Take this goal off" };
                    drop.AddToClassList("goal-box__drop");
                    drop.AddToClassList(UiFeel.TakesAway);
                    row.Add(fill);
                    row.Add(title);
                    row.Add(eta);
                    row.Add(drop);
                    goalRows.Add(row);
                    goalRowViews.Add((title, eta, fill, row));
                }
                if (questKey.Length > 0 && NextQuestRow() is { } questRowView) goalRows.Add(questRowView);
            }
            for (int i = 0; i < goalRowViews.Count && i < pins.Goals.Count; i++)
            {
                var status = pins.StatusOf(pins.Goals[i]);
                var view = goalRowViews[i];
                view.title.text = status.Title;
                view.eta.text = status.Eta.Replace("About ", "~"); // as short as the time in the bottom bar
                view.fill.style.width = Length.Percent(100f * Mathf.Clamp01(status.Fraction));
                view.fill.EnableInClassList("goal-box__fill--done", status.Done);
                view.row.tooltip = $"{status.Title}\n{status.Detail}\n{(status.Eta == "Paused" ? "Paused: nothing you do now moves this along." : status.Eta)}";
            }
        }

        /// <summary>A small button for a page's own goal: pins it, or takes it off.</summary>
        private Button GoalPinButton(GoalKind kind, string id, int target)
        {
            var button = new Button { tooltip = "Show this goal in the box at the top" };
            button.AddToClassList("button");
            button.AddToClassList("goal-pin");
            void Show() => button.text = currentSession.Pins.IsPinned(kind, id, target) ? "Unpin goal" : "Pin goal";
            button.clicked += () =>
            {
                TogglePin(kind, id, target);
                Show();
            };
            Show();
            return button;
        }

        private void TogglePin(GoalKind kind, string id, int target)
        {
            if (currentSession == null) return;
            bool wasPinned = currentSession.Pins.IsPinned(kind, id);
            currentSession.Pins.Toggle(kind, id, target);
            if (!wasPinned && !currentSession.Pins.IsPinned(kind, id)) ShowNotice("Three goals are pinned already. Take one off first.", false);
        }

        private void PinForecastGoal()
        {
            if (selected == null || !forecastGoalBySkill.TryGetValue(selected.Id, out int level)) return;
            TogglePin(GoalKind.Level, selected.Id, level);
            RefreshLevelPin(level);
        }

        private void RefreshLevelPin(int goalLevel)
        {
            if (forecastPin == null || selected == null || currentSession == null) return;
            bool maxed = playerSkills.GetLevel(selected.Id) >= Pachari.Skills.XpTable.MaxLevel;
            forecastPin.style.display = maxed ? DisplayStyle.None : DisplayStyle.Flex;
            forecastPin.text = currentSession.Pins.IsPinned(GoalKind.Level, selected.Id, goalLevel) ? "Unpin goal" : "Pin goal";
        }


        private Button rebuildPin;

        private void PinRebuildGoal()
        {
            var building = TownCatalog.Find(town?.SelectedId);
            if (building == null || rebuildSession == null) return;
            int next = rebuildSession.Town.GetLevel(building.Id) + 1;
            if (next <= TownCatalog.MaxLevel) TogglePin(GoalKind.Town, building.Id, next);
            RefreshRebuildPin(next - 1);
        }

        private void RefreshRebuildPin(int level)
        {
            var building = TownCatalog.Find(town?.SelectedId);
            if (rebuildPin == null || building == null || currentSession == null) return;
            rebuildPin.style.display = level >= TownCatalog.MaxLevel ? DisplayStyle.None : DisplayStyle.Flex;
            rebuildPin.text = currentSession.Pins.IsPinned(GoalKind.Town, building.Id, level + 1) ? "Unpin goal" : "Pin goal";
        }

    }
}
