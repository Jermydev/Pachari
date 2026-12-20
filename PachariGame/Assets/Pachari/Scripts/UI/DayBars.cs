using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A bar for each day, the last one is today. One measure and one color; the number of the day under the mouse stands
    /// at the top right, and the best day's when there is none.
    /// </summary>
    public sealed class DayBars : VisualElement
    {
        private readonly Label reading;
        private readonly string rest;

        public DayBars(string title, IReadOnlyList<long> values, DateTime today, Func<long, string> say)
        {
            AddToClassList("day-bars");
            long most = Math.Max(1, values.Max());
            int best = values.Max() > 0 ? values.ToList().IndexOf(values.Max()) : -1;
            string Day(int at) => at == values.Count - 1 ? "Today" : at == values.Count - 2 ? "Yesterday" : today.AddDays(at - values.Count + 1).ToString("MMM d", CultureInfo.InvariantCulture);
            rest = best < 0 ? "" : $"Best: {Day(best)}, {say(values[best])}";

            var head = Box("day-bars__head");
            head.Add(Text(title, "day-bars__title"));
            head.Add(reading = Text(rest, "day-bars__reading"));
            Add(head);

            var plot = Box("day-bars__plot");
            for (int i = 0; i < values.Count; i++)
            {
                int at = i;
                // The whole height answers the mouse, however small the bar is.
                var column = new VisualElement();
                column.AddToClassList("day-bars__day");
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("day-bars__bar");
                bar.EnableInClassList("day-bars__bar--none", values[i] <= 0);
                bar.EnableInClassList("day-bars__bar--today", i == values.Count - 1);
                bar.style.height = Length.Percent(values[i] <= 0 ? 0 : Mathf.Max(3f, 100f * values[i] / most));
                column.Add(bar);
                column.RegisterCallback<PointerEnterEvent>(_ => { reading.text = $"{Day(at)}: {(values[at] > 0 ? say(values[at]) : "nothing")}"; column.AddToClassList("day-bars__day--on"); });
                column.RegisterCallback<PointerLeaveEvent>(_ => { reading.text = rest; column.RemoveFromClassList("day-bars__day--on"); });
                plot.Add(column);
            }
            Add(plot);

            var days = Box("day-bars__days");
            foreach (int at in new[] { 0, values.Count / 2, values.Count - 1 }) days.Add(Text(Day(at), "day-bars__date"));
            Add(days);
        }

        private static VisualElement Box(string name)
        {
            var box = new VisualElement();
            box.AddToClassList(name);
            return box;
        }

        private static Label Text(string text, string name)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(name);
            return label;
        }
    }

    /// <summary>A small line over the same days, without numbers: they stand next to it.</summary>
    public sealed class DayLine : VisualElement
    {
        private readonly IReadOnlyList<long> values;

        public DayLine(IReadOnlyList<long> values)
        {
            this.values = values;
            pickingMode = PickingMode.Ignore;
            AddToClassList("day-line");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            if (area.width < 4 || values.Count < 2) return;
            float most = Mathf.Max(1, values.Max());
            Vector2 At(int i) => new(area.x + 2 + (area.width - 4) * i / (values.Count - 1), area.yMax - 2 - (area.height - 6) * values[i] / most);
            var pen = context.painter2D;
            pen.lineWidth = 2;
            pen.lineJoin = LineJoin.Round;
            pen.strokeColor = resolvedStyle.color;
            pen.BeginPath();
            pen.MoveTo(At(0));
            for (int i = 1; i < values.Count; i++) pen.LineTo(At(i));
            pen.Stroke();
            pen.fillColor = resolvedStyle.color;
            pen.BeginPath();
            pen.Arc(At(values.Count - 1), 3, 0, 360);
            pen.Fill();
        }
    }
}
