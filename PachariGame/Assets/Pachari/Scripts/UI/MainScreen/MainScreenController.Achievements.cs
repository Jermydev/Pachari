using System;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Achievements tab of the Quest Board: filters, a progress bar for each goal, and a toast when one is earned.</summary>
    public partial class MainScreenController
    {
        private string achievementFilter = "All";

        private void BindAchievements(GameSession session)
        {
            session.Achievements.Unlocked += OnAchievementUnlocked;
            session.Achievements.CaughtUp += OnAchievementsCaughtUp;
            session.Achievements.Changed += OnContentChanged;
        }

        private void UnbindAchievements()
        {
            currentSession.Achievements.Unlocked -= OnAchievementUnlocked;
            currentSession.Achievements.CaughtUp -= OnAchievementsCaughtUp;
            currentSession.Achievements.Changed -= OnContentChanged;
        }

        /// <summary>Its painted sign; the few without one have a picture the game has already.</summary>
        internal static Texture2D PictureOf(Achievement achievement) => Signs.Of(achievement) ?? achievement.Id switch
        {
            "stories" => JournalPicture("story_page"),
            "map_1" => JournalPicture("treasure"),
            _ => null,
        };

        private void OnAchievementUnlocked(Achievement achievement)
        {
            notifications.AddEvent($"Achievement: {achievement.Name} (+{achievement.GoldReward:N0} gold)", DateTime.Now);
            ShowContentToast(PictureOf(achievement), $"Achievement: {achievement.Name}", $"{achievement.Text} +{achievement.GoldReward:N0} gold.", () => OpenBoardTab(BoardTab.Achievements));
        }

        // One line for everything an older save already earned, instead of a toast for each.
        private void OnAchievementsCaughtUp(int count, long gold)
        {
            string line = $"{count} achievement{(count == 1 ? "" : "s")} you had already earned {(count == 1 ? "was" : "were")} added (+{gold:N0} gold).";
            notifications.AddEvent(line, DateTime.Now);
            ShowNotice(line, false);
        }

        private void DrawAchievements()
        {
            var board = currentSession.Achievements;
            questActBanner.text = "ACHIEVEMENTS";
            questCountLabel.text = $"{board.EarnedCount} of {AchievementCatalog.ShownTo(board).Count} earned";
            questBoardStatus.text = phoneLayout ? "Goals from the whole game. Each pays gold once, by itself. They also count while you are away." : "Each pays its gold once, by itself, also while you are away.";

            var filters = Div("achievement-filters");
            foreach (string name in new[] { "All", "Earned", "To do" }.Concat(AchievementCatalog.Categories))
            {
                string filter = name;
                var chip = new Button(() => { achievementFilter = filter; questsDirty = true; }) { text = name };
                chip.AddToClassList("quest-tab");
                if (filter == achievementFilter) chip.AddToClassList("quest-tab--selected");
                filters.Add(chip);
            }
            if (phoneLayout) questList.Add(filters);
            else
            {
                achievementChoice.Clear();
                foreach (var one in filters.Children().ToList()) achievementChoice.Add(one);
            }

            var grid = Div("achievement-grid");
            foreach (var achievement in AchievementCatalog.ShownTo(board).OrderBy(a => board.IsEarned(a.Id) ? 1 : 0))
            {
                bool earned = board.IsEarned(achievement.Id);
                if (achievementFilter == "Earned" && !earned) continue;
                if (achievementFilter == "To do" && earned) continue;
                if (AchievementCatalog.Categories.Contains(achievementFilter) && achievement.Category != achievementFilter) continue;

                if (!phoneLayout) { grid.Add(AchievementRow(achievement)); continue; }
                var card = Div("quest-card", "achievement-card");
                if (earned) card.AddToClassList("quest-card--complete");
                card.Add(Signs.Picture(PictureOf(achievement), "achievement-card__sign"));
                var body = Div("quest-card__body");
                body.Add(Words(achievement.Category.ToUpperInvariant(), "quest-card__eyebrow"));
                body.Add(Words(achievement.NameFor(currentSession), "quest-card__title", "achievement-card__name"));
                body.Add(Words(achievement.Text, "quest-card__description", "achievement-card__text"));
                long progress = Achievements.ProgressOf(achievement, currentSession);
                if (earned) body.Add(Words("Earned", "quest-card__progress", "quest-card__progress--complete"));
                else if (achievement.GoalFor(currentSession) > 1)
                {
                    body.Add(Words($"{progress:N0} of {achievement.GoalFor(currentSession):N0}", "quest-card__progress"));
                    var bar = Div("quest-card__bar");
                    var fill = Div("quest-card__bar-fill");
                    fill.style.width = Length.Percent(100f * Mathf.Clamp01(progress / (float)achievement.GoalFor(currentSession)));
                    bar.Add(fill);
                    body.Add(bar);
                }
                else body.Add(Words("Not done yet", "quest-card__progress"));
                body.Add(Words($"REWARD   {achievement.GoldReward:N0} gold", "quest-card__rewards"));
                card.Add(body);
                grid.Add(card);
            }
            questList.Add(grid);
        }
    }
}
