using System;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Progress page of the You window: XP, gold and time for each of the last 30 days, and a small line per skill.</summary>
    public partial class MainScreenController
    {
        private const int ChartDays = 30;

        private void DrawProgressPage(ScrollView list, Label heading, Label count, VisualElement bar)
        {
            var now = DateTime.Now;
            var log = currentSession.Progress;
            log.Look(now);
            var days = log.Last(ChartDays, now);
            bar.style.display = DisplayStyle.None;
            heading.text = $"The last {ChartDays} days";
            count.text = $"Played {RecordTime(currentSession.Statistics.PlaytimeSeconds)} in all";
            if (days.Count(d => d != null) <= 1)
                list.Add(Words(days[^1] == null ? "Nothing here yet. Start some work, and your first bar begins to grow." : "This is your first bar. Every day you play adds one more.", "progress-page__first"));

            list.Add(new DayBars("XP per day", days.Select(d => d?.TotalXp ?? 0).ToList(), now.Date, v => $"{v:N0} XP"));
            list.Add(new DayBars("Gold earned per day", days.Select(d => d?.gold ?? 0).ToList(), now.Date, v => $"{v:N0} gold"));
            list.Add(new DayBars("Time played per day", days.Select(d => d?.seconds ?? 0).ToList(), now.Date, v => v < 60 ? "less than a minute" : v < 3600 ? $"{v / 60} min" : $"{v / 3600} h {v % 3600 / 60:00} min"));

            RecordLabel(list, "XP in each skill, these 30 days", "section");
            var grid = Div("progress-skills");
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                var values = days.Select(d => log.XpOf(d, skill.Id)).ToList();
                var card = Div("progress-skill");
                var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("progress-skill__icon");
                card.Add(icon);
                var body = Div("progress-skill__body");
                body.Add(Words(skill.DisplayName, "progress-skill__name"));
                body.Add(Words(values.Sum() > 0 ? $"{values.Sum():N0} XP" : "No XP yet", "progress-skill__xp"));
                card.Add(body);
                if (values.Sum() > 0) card.Add(new DayLine(values));
                grid.Add(card);
            }
            list.Add(grid);
        }
    }
}
