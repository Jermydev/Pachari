using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The goals badge in the top bar, and the list that drops down from it: up to three pinned goals with their progress and
    /// the time left at the current speed. Goals are pinned from their own pages (skill, quest, bounty, town, shop, bank).
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement goalPanel, goalRows, goalBadgeFill;
        private Label goalEmpty;
        private bool IsGoalsOpen => goalPanel != null && goalPanel.style.display == DisplayStyle.Flex && !IsFadingOut(goalPanel);
        private Button goalFold, forecastPin;
        private string goalRowsKey = "";
        private readonly List<(Label title, Label eta, VisualElement fill, VisualElement row)> goalRowViews = new();

        private void SetUpGoalBox(VisualElement root)
        {
            var right = root.Q("header")?.Q(className: "header__right");
            if (right == null) return;
            goalFold?.RemoveFromHierarchy();
            goalPanel?.RemoveFromHierarchy();
            goalFold = new Button(() => SetGoalsOpen(!IsGoalsOpen)) { name = "goal-fold" };
            foreach (string style in new[] { "button", "header-new-button", "goal-badge" }) goalFold.AddToClassList(style);
            AddNavMotion(goalFold, AddHeaderPicture(goalFold, "header-picture--goals"), allowed: () => !phoneLayout);
            // How far the first goal is, as a thin line along the bottom of the badge.
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("goal-badge__track");
            goalBadgeFill = new VisualElement { pickingMode = PickingMode.Ignore };
            goalBadgeFill.AddToClassList("goal-badge__fill");
            track.Add(goalBadgeFill);
            goalFold.Add(track);
            right.Insert(0, goalFold);

            goalPanel = new VisualElement { name = "goal-box" };
            goalPanel.AddToClassList("goal-panel");
            goalPanel.style.display = DisplayStyle.None;
            var title = new Label("GOALS");
            title.AddToClassList("goal-panel__title");
            goalEmpty = new Label("Nothing pinned yet. Press Pin goal on a quest, an item or an upgrade and it shows here. You can pin three.");
            goalEmpty.AddToClassList("goal-panel__empty");
            goalRows = new VisualElement();
            goalRows.AddToClassList("goal-box__rows");
            goalPanel.Add(title);
            goalPanel.Add(goalRows);
            goalPanel.Add(goalEmpty);
            mainScreen.Add(goalPanel);
            goalFold.schedule.Execute(RefreshGoalBox).Every(1000);

            // The level goal is pinned from the skill's own forecast, beside the time to goal.
            if (forecastEta?.parent != null)
            {
                forecastPin?.RemoveFromHierarchy();
                forecastPin = new Button(PinForecastGoal) { tooltip = "Show this goal under Goals in the top bar" };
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
            goalRowsKey = null; // the × of each row takes a goal off this profile, also when the next one has the same goals
        }

        private void SetGoalsOpen(bool open)
        {
            if (goalPanel == null) return;
            if (open) { PlaceUnder(goalPanel, goalFold); goalPanel.BringToFront(); }
            FadeMenu(goalPanel, open, on => SetDisplay(goalPanel, on));
            if (open) RefreshWhatNext();
            RefreshGoalBox();
        }

        private void RefreshGoalBox()
        {
            if (goalFold == null) return;
            var pins = currentSession?.Pins;
            if (pins == null) { SetDisplay(goalPanel, false); return; }
            int done = 0;
            float first = 0f;
            for (int i = 0; i < pins.Goals.Count; i++)
            {
                var status = pins.StatusOf(pins.Goals[i]);
                if (status.Done) done++;
                if (i == 0) first = Mathf.Clamp01(status.Fraction);
            }
            goalFold.text = pins.Goals.Count > 0 ? $"{pins.Goals.Count}" : "";
            goalFold.tooltip = pins.Goals.Count == 0 ? "Goals\nNothing pinned yet" : $"Goals\n{pins.Goals.Count} pinned" + (done > 0 ? $", {done} reached" : "");
            goalFold.EnableInClassList("goal-badge--done", done > 0);
            goalFold.EnableInClassList("goal-badge--empty", pins.Goals.Count == 0);
            SetMovingFill(goalBadgeFill, first);
            if (!IsGoalsOpen) return;
            string questKey = pins.Goals.Count < GoalTracker.MaxGoals ? NextQuestKey() : ""; // three goals fill the box
            SetDisplay(goalEmpty, pins.Goals.Count == 0);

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
            var button = new Button { tooltip = "Show this goal under Goals in the top bar" };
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
