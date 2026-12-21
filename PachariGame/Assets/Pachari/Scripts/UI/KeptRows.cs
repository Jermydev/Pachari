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

        private readonly Dictionary<string, (string shape, VisualElement root, Action fill)> kept = new();

        /// <summary>Shows exactly these rows, in this order. Whatever else lies in the list goes.</summary>
        public void Show(VisualElement list, IReadOnlyList<Row> rows)
        {
            var stays = new HashSet<VisualElement>();
            foreach (var row in rows)
                if (kept.TryGetValue(row.Id, out var old) && old.shape == row.Shape && list.IndexOf(old.root) >= 0) stays.Add(old.root);
            foreach (var child in list.Children().Where(c => !stays.Contains(c)).ToList()) child.RemoveFromHierarchy();
            foreach (string id in kept.Where(k => !stays.Contains(k.Value.root)).Select(k => k.Key).ToList()) kept.Remove(id);

            for (int i = 0; i < rows.Count; i++)
            {
                if (!kept.TryGetValue(rows[i].Id, out var now))
                {
                    var (root, fill) = rows[i].Make();
                    kept[rows[i].Id] = now = (rows[i].Shape, root, fill);
                }
                now.fill?.Invoke();
                if (i >= list.childCount || list[i] != now.root) list.Insert(i, now.root);
            }
        }
    }
}
