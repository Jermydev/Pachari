using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A list that is filled again and again while the player reads it and clicks in it. A row that still has the same shape stays
    /// the element it was and only gets its new numbers, so a click, the place of the list and a button under the finger are never lost.
    /// </summary>
    internal sealed class KeptRows
    {
        internal readonly struct Row
        {
            /// <summary>What the row is about.</summary>
            public readonly string Id;
            /// <summary>All that gives the row another shape. While it stays the same, the row stays too.</summary>
            public readonly string Shape;
            /// <summary>Builds the row, and hands back what writes the numbers into it.</summary>
            public readonly Func<(VisualElement root, Action fill)> Make;
            public Row(string id, string shape, Func<(VisualElement, Action)> make) { Id = id; Shape = shape; Make = make; }
        }

        /// <summary>For a long list: more rows than fit on any screen.</summary>
        public const int FirstScreen = 24;
        private const int APicture = 24;

        private readonly Dictionary<string, (string shape, VisualElement root, Action fill)> kept = new();
        private IVisualElementScheduledItem rest;

        /// <summary>Shows exactly these rows, in this order. Whatever else lies in the list goes.</summary>
        /// <param name="atOnce">
        /// So many new rows are made now, and the others over the next pictures. A window with three hundred rows then opens as fast as one with twenty,
        /// and has them all a fifth of a second later.
        /// </param>
        public void Show(VisualElement list, IReadOnlyList<Row> rows, int atOnce = int.MaxValue)
        {
            rest?.Pause();
            var stays = new HashSet<VisualElement>();
            foreach (var row in rows)
                if (kept.TryGetValue(row.Id, out var old) && old.shape == row.Shape && list.IndexOf(old.root) >= 0) stays.Add(old.root);
            foreach (var child in list.Children().Where(c => !stays.Contains(c)).ToList()) child.RemoveFromHierarchy();
            foreach (string id in kept.Where(k => !stays.Contains(k.Value.root)).Select(k => k.Key).ToList()) kept.Remove(id);

            int next = Fill(list, rows, 0, atOnce);
            if (next == rows.Count) return;
            for (int i = next; i < rows.Count; i++) if (kept.TryGetValue(rows[i].Id, out var old)) old.fill?.Invoke(); // it is seen already
            var room = new VisualElement { pickingMode = PickingMode.Ignore };
            list.Add(room);
            room.RegisterCallback<GeometryChangedEvent>(_ => LeaveRoom(list, room, rows.Count));
            rest = list.schedule.Execute(() =>
            {
                next = Fill(list, rows, next, APicture);
                if (next < rows.Count) return;
                room.RemoveFromHierarchy();
                rest.Pause();
            }).StartingIn(30).Every(1); // not in the picture that opens the list
        }

        // Makes at most so many rows, and hands back where it stopped.
        private int Fill(VisualElement list, IReadOnlyList<Row> rows, int from, int most)
        {
            for (int i = from; i < rows.Count; i++)
            {
                if (!kept.TryGetValue(rows[i].Id, out var now))
                {
                    if (most-- == 0) return i;
                    var (root, fill) = rows[i].Make();
                    kept[rows[i].Id] = now = (rows[i].Shape, root, fill);
                }
                now.fill?.Invoke();
                if (i >= list.childCount || list[i] != now.root) list.Insert(i, now.root);
            }
            return rows.Count;
        }

        // As high as the rows that are still to come will be, so that the bar at the side does not jump.
        private static void LeaveRoom(VisualElement list, VisualElement room, int all)
        {
            int there = list.IndexOf(room);
            if (there <= 0) return;
            float height = room.layout.y / there * (all - there);
            if (float.IsNaN(height) || Math.Abs(height - room.layout.height) < 2f) return;
            room.style.height = height;
        }
    }
}
