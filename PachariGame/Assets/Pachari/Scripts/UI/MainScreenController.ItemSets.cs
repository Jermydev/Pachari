using System;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Item sets in the Items tab of the records, and the one line when sets are finished.</summary>
    public partial class MainScreenController
    {
        private void BindItemSets(GameSession session)
        {
            session.ItemSets.Finished += OnItemSetsFinished;
            session.ItemSets.CaughtUp += OnItemSetsCaughtUp;
        }

        private void UnbindItemSets()
        {
            currentSession.ItemSets.Finished -= OnItemSetsFinished;
            currentSession.ItemSets.CaughtUp -= OnItemSetsCaughtUp;
        }

        // Sets finished together share one message, so a big find never floods the screen.
        private void OnItemSetsFinished(System.Collections.Generic.IReadOnlyList<ItemSet> sets, long gold)
        {
            string name = sets.Count == 1 ? $"Set finished: {sets[0].Name}" : $"{sets.Count} item sets finished";
            string title = sets.Count == 1 && sets[0].Title != null ? $" Title: {sets[0].Title}." : "";
            notifications.AddEvent($"{name} (+{gold:N0} gold)", DateTime.Now);
            ShowContentToast(null, name, $"+{gold:N0} gold.{title}", () => ShowRecords("sets"));
        }

        // One line for what an older save had already, instead of a message for each.
        private void OnItemSetsCaughtUp(int count, long gold)
        {
            string line = $"{count} item set{(count == 1 ? "" : "s")} you had already finished {(count == 1 ? "was" : "were")} added (+{gold:N0} gold).";
            notifications.AddEvent(line, DateTime.Now);
            ShowNotice(line, false);
        }

        private static string SetNote(ItemSets sets, ItemSet set) =>
            $"Level {set.Level}   /   Reward {set.GoldReward:N0} gold" + (set.Title != null ? $"   /   Title: {set.Title}" : "");

        private void DrawSetsPage(ScrollView list, VisualElement controls, Action<string, int, int> progress)
        {
            var sets = currentSession.ItemSets;
            progress("Item sets finished", sets.DoneCount, sets.All.Count);
            RecordButton(controls, "All items", () => ShowRecords("items"));
            var ordered = sets.All.OrderByDescending(s => sets.IsDone(s.Id)).ThenBy(s => s.Level).ToList();
            RecordBrowser(controls, list, ordered, s => s.Name, s => sets.IsDone(s.Id), "Finished", s =>
            {
                int found = sets.FoundIn(s);
                var icon = database.FindItem(s.ItemIds[0])?.Icon;
                RecordRow(list, s.Name, SetNote(sets, s), sets.IsDone(s.Id) ? "Finished" : $"{found} / {s.ItemIds.Count}   >",
                    icon, !sets.IsDone(s.Id) && found == 0, () => ShowRecords("set", s.Id));
            });
        }

        private void DrawSetPage(ItemSet set, ScrollView list, VisualElement controls, Label heading, Label count, VisualElement fill)
        {
            var sets = currentSession.ItemSets;
            int found = sets.FoundIn(set);
            heading.text = set.Name;
            count.text = $"{found} / {set.ItemIds.Count} found" + (sets.IsDone(set.Id) ? "   /   Finished" : "");
            fill.style.width = Length.Percent(100f * found / Mathf.Max(1, set.ItemIds.Count));
            RecordButton(controls, "Back to sets", () => ShowRecords("sets"));
            RecordRow(list, "Reward", set.Title != null ? $"Title: {set.Title}" : "Paid once when the set is finished.",
                $"{set.GoldReward:N0} gold", null, !sets.IsDone(set.Id));
            foreach (var item in set.ItemIds.Select(id => database.FindItem(id)).Where(i => i != null)
                         .OrderByDescending(i => sets.Has(i.Id)).ThenBy(i => i.DisplayName))
            {
                bool has = sets.Has(item.Id);
                RecordRow(list, item.DisplayName, item.Rarity, has ? "Found" : "Not found", item.Icon, !has);
            }
        }
    }
}
