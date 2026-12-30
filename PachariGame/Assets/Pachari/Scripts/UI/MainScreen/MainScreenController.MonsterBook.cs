using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The page for one enemy in the Monsters tab of the records: picture, home, weakness, kill steps, drops and what people tell about it.</summary>
    public partial class MainScreenController
    {
        private static string KillsText(long n) => $"Beaten {n:N0} time{(n == 1 ? "" : "s")}";

        private string StepsText(CombatEnemyDefinition enemy, long kills) =>
            $"{KillsText(kills)}  ·  step {currentSession.Book.StepsDone(enemy, kills)} of 4";

        private void DrawMonsterPage(CombatEnemyDefinition enemy, ScrollView list, VisualElement controls, Label heading, Label count,
            VisualElement fill)
        {
            var book = currentSession.Book;
            long kills = book.Kills(enemy.Id);
            int done = book.StepsDone(enemy, kills);
            int next = book.NextStep(enemy, kills);
            heading.text = $"{enemy.DisplayName}  ·  Level {enemy.Level}" + (enemy.IsBoss ? "  ·  Boss" : "");
            count.text = next > 0 ? $"{KillsText(kills)}  ·  next step at {next:N0}" : $"{KillsText(kills)}  ·  all steps done";
            int previous = done > 0 ? book.StepsFor(enemy)[done - 1] : 0;
            fill.style.width = Length.Percent(next > 0 ? 100f * (kills - previous) / Mathf.Max(1, next - previous) : 100f);
            RecordButton(controls, "Back to monsters", () => ShowRecords("monsters"));

            var picture = RecordElement(list, new VisualElement(), "monster-picture");
            if (enemy.Picture is { } large && large != null)
                RecordElement(picture, new Image { image = large, scaleMode = ScaleMode.ScaleToFit }, "monster-image");
            // What it becomes in the fight is told only to those who have seen it to the end.
            var form = kills > 0 ? SecondForms.Of(enemy.Id) : null;
            if (form != null) RecordElement(picture, new Image { image = form.Picture, scaleMode = ScaleMode.ScaleToFit, tooltip = form.Name }, "monster-image");
            var places = book.PlacesOf(enemy.Id);
            RecordRow(list, "Lives in", "", places.Count == 0 ? "Unknown" : string.Join(", ", places.Select(p => p.Name)));
            var spot = enemy.Spot;
            if (spot.Element is { } element) RecordRow(list, "Element", $"{DamageWords.Name(DamageTypes.WhatBeats(element))} beats it.", DamageWords.Name(element), Signs.Of(element));
            RecordRow(list, "Weak to", spot.CanBeMissed ? spot.Why : "Hits of this kind do more damage.", MonsterBook.WeaknessText(enemy));
            if (spot.CanBeMissed)
            {
                RecordRow(list, "Resists", spot.WhyWrong, MonsterBook.ResistsText(enemy));
                RecordRow(list, "Dodges", DamageWords.WhatKindsDo, $"{spot.Dodge}% of hits");
            }

            AddGoldenRow(list, enemy);
            if (!StoryNames.IsHidden(enemy.Id) && BossMoves.Of(enemy.Id) is { Count: > 0 } moves)
            {
                BookSection(list, "Its moves");
                foreach (var move in moves) RecordRow(list, move.Name, move.Text, "", Signs.Of(move));
            }
            if (form != null)
            {
                BookSection(list, $"{form.Name}, below half health");
                foreach (var move in form.Moves) RecordRow(list, move.Name, move.Text, "", Signs.Of(move));
            }

            BookSection(list, "Steps");
            var steps = book.StepsFor(enemy);
            for (int i = 0; i < steps.Length; i++)
                RecordRow(list, $"Step {i + 1}", $"Defeat it {steps[i]:N0} time{(steps[i] == 1 ? "" : "s")}",
                    i < done ? "Done" : $"{kills:N0} of {steps[i]:N0}", null, i >= done);

            BookSection(list, "Finishing a place");
            foreach (var place in places)
                RecordRow(list, place.Name, $"All {place.Enemies.Count} enemies here with all four steps: +{MonsterBook.PlaceGoldPercent}% gold from them.",
                    book.IsFinished(place) ? "Finished" : $"{book.FinishedEnemies(place)} of {place.Enemies.Count}", null, !book.IsFinished(place));

            BookSection(list, "Drops");
            var found = new HashSet<string>(currentSession.Statistics.FoundItemIds);
            int hidden = 0;
            foreach (var drop in enemy.Drops)
            {
                if (drop?.Item == null) continue;
                if (!found.Contains(drop.Item.Id)) { hidden++; continue; }
                string amount = drop.MaximumQuantity > 1 ? $"{drop.MinimumQuantity} to {drop.MaximumQuantity}  ·  " : "";
                RecordItem(list, drop.Item, amount + string.Format("{0}% chance", drop.ChancePercent), "Found");
            }
            if (hidden > 0) RecordLabel(list, hidden == 1 ? "1 more drop is still unknown." : $"{hidden} more drops are still unknown.", "empty");
            else if (enemy.Drops.Count == 0) RecordLabel(list, "This enemy drops nothing.", "empty");

            if (kills == 0) return; // people tell about it to those who have beaten it
            string told = MonsterTexts.Of(enemy.Id, currentSession.Quests);
            if (told.Length == 0) return;
            BookSection(list, "Told at the fire");
            RecordLabel(list, told, "told");
        }

        private static void BookSection(ScrollView list, string title) => RecordLabel(list, title, "section");
    }
}
