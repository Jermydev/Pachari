using System;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The camp screen's goals for today: a card each with the camp's progress and the player's own
    /// part, the XP bonus while it runs, and when the next goals come.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class CampGoalCard
        {
            public VisualElement Root, Fill;
            public Image Icon;
            public Label Name, Total, Own;
        }

        private readonly CampGoalCard[] campGoalCards = new CampGoalCard[CampGoals.Count];
        private Label campGoalsBonus, campGoalsReset;
        private CampGoals boundGoals;
        private bool campGoalsDirty;
        private float campGoalsTimer;

        private void SetupCampGoals(VisualElement root)
        {
            campGoalsBonus = root.Q<Label>("camp-goals-bonus");
            campGoalsReset = root.Q<Label>("camp-goals-reset");
            var list = root.Q("camp-goals-list");
            if (list == null) return;
            for (int i = 0; i < campGoalCards.Length; i++)
            {
                var card = campGoalCards[i] = new CampGoalCard
                {
                    Root = Box("camp-goal"), Fill = Box("camp-goal__fill"),
                    Icon = new Image { scaleMode = ScaleMode.ScaleToFit },
                    Name = Text("camp-goal__name"), Total = Text("camp-goal__total"), Own = Text("camp-goal__own"),
                };
                card.Root.EnableInClassList("camp-goal--last", i == campGoalCards.Length - 1);
                card.Icon.AddToClassList("camp-goal__icon");
                var body = Box("camp-goal__body");
                var line = Box("camp-goal__line");
                var track = Box("camp-goal__track");
                line.Add(card.Name);
                line.Add(card.Total);
                track.Add(card.Fill);
                body.Add(line);
                body.Add(track);
                body.Add(card.Own);
                card.Root.Add(card.Icon);
                card.Root.Add(body);
                list.Add(card.Root);
            }

            static VisualElement Box(string style) { var box = new VisualElement(); box.AddToClassList(style); return box; }
            static Label Text(string style) { var label = new Label(); label.AddToClassList(style); return label; }
        }

        private void BindCampGoals(GameSession session)
        {
            boundGoals = session.Goals;
            boundGoals.Changed += OnCampGoalsChanged;
            boundGoals.Rewarded += OnCampGoalRewarded;
            RefreshCampGoals();
        }

        private void UnbindCampGoals()
        {
            if (boundGoals == null) return;
            boundGoals.Changed -= OnCampGoalsChanged;
            boundGoals.Rewarded -= OnCampGoalRewarded;
            boundGoals = null;
        }

        private void OnCampGoalsChanged() => campGoalsDirty = true;

        private void OnCampGoalRewarded(CampGoal goal)
        {
            float seconds = boundGoals.LastReward.seconds;
            string time = seconds >= 3600 ? "an hour" : $"{seconds / 60:0} minutes";
            string message = $"Camp task finished: {SkillName(goal.SkillId)}. +{CampGoals.BonusXpPercent}% XP for {time}";
            ShowNotice(message, listed: false);
            notifications.AddEvent(message, DateTime.Now);
            QueueForecastRefresh();
        }

        private void TickCampGoals(float deltaSeconds)
        {
            campGoalsTimer -= deltaSeconds;
            if (!campGoalsDirty && campGoalsTimer > 0f) return;
            if (camp == null || !camp.Visible) return;
            RefreshCampGoals();
        }

        private void RefreshCampGoals()
        {
            campGoalsDirty = false;
            campGoalsTimer = 1f;
            if (boundGoals == null || campGoalCards[0] == null) return;
            bool alone = !boundGoals.InCamp;
            ShortenCampTasks();
            bool isShort = AreCampTasksShort && GameSettings.TextPercent > 100;
            for (int i = 0; i < campGoalCards.Length; i++)
            {
                var card = campGoalCards[i];
                var goal = boundGoals.Goals[i];
                int total = alone ? boundGoals.DoneAlone(i) : boundGoals.Total(i), target = alone ? boundGoals.TargetAlone(i) : boundGoals.Target(i), own = boundGoals.Own(i);
                bool rewarded = alone ? boundGoals.IsRewardedAlone(i) : boundGoals.IsRewarded(i), reached = alone ? rewarded : boundGoals.IsReached(i), ownDone = own >= goal.OwnPart;
                card.Icon.image = database?.Get(goal.SkillId)?.Icon;
                card.Name.text = goal.Describe(target);
                if (reached && card.Total.text.Length > 0 && card.Total.text != "Done") lively?.Glow(card.Fill.parent); // only at the moment it is reached
                card.Total.text = reached ? "Done" : $"{Math.Min(total, target):N0} / {target:N0}";
                card.Fill.style.width = Length.Percent(reached ? 100f : 100f * Mathf.Clamp01((float)total / target));
                card.Own.text = rewarded ? "Reward earned"
                    : alone ? ""
                    : ownDone ? $"Your part is done ({own:N0})"
                    : $"Your part: {own:N0} / {goal.OwnPart:N0}" + (reached ? " to get the reward" : "");
                SetDisplay(card.Own, card.Own.text.Length > 0 && !isShort);
                card.Root.tooltip = isShort ? $"{card.Name.text}\n{card.Total.text}\n{card.Own.text}" : null;
                card.Own.EnableInClassList("camp-goal__own--done", rewarded || ownDone);
                card.Root.EnableInClassList("camp-goal--done", rewarded);
            }

            bool bonus = boundGoals.BonusSecondsLeft > 0f;
            campGoalsBonus.text = bonus
                ? $"+{CampGoals.BonusXpPercent}% gathering and crafting XP (not Farming) for {FormatDuration(TimeSpan.FromSeconds(boundGoals.BonusSecondsLeft))}"
                : !alone ? $"Each one: +{CampGoals.BonusXpPercent}% gathering and crafting XP (not Farming) for an hour"
                : $"Each one: +{CampGoals.BonusXpPercent}% gathering and crafting XP (not Farming) for {CampGoals.BonusSecondsAlone / 60:0} minutes. With friends here they are bigger and give an hour.";
            if (!phoneLayout)
            {
                // Short below the tasks; what exactly it counts for stands on its hover card.
                campGoalsBonus.tooltip = campGoalsBonus.text;
                campGoalsBonus.text = bonus ? $"+{CampGoals.BonusXpPercent}% XP for {FormatDuration(TimeSpan.FromSeconds(boundGoals.BonusSecondsLeft))}"
                    : $"Each gives +{CampGoals.BonusXpPercent}% XP for {(alone ? $"{CampGoals.BonusSecondsAlone / 60:0} minutes" : "an hour")}.";
            }
            else campGoalsBonus.tooltip = "";
            if (campGoalsBonus.parent is { } head && head.parent is { } goals && goals.IndexOf(head) == 0 == !phoneLayout)
            {
                head.RemoveFromHierarchy();
                goals.Insert(phoneLayout ? 0 : goals.childCount, head);
            }
            campGoalsBonus.EnableInClassList("camp-goals__bonus--on", bonus);
            campGoalsReset.text = $"New tasks in {FormatDuration(CampGoalCalendar.UntilNext(DateTime.UtcNow))}";
        }
    }
}
