using System;
using System.Linq;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>In a dungeon "Stop after" is "Run again": some times, or until the potions run low. The rules are in CombatManager.Runs.</summary>
    public partial class MainScreenController
    {
        private static readonly int[] RunsAgainChoices = { 3, 10 };

        private DungeonDefinition DungeonOf(WorkGoal goal) =>
            database.Dungeons.FirstOrDefault(d => d != null && WorkGoals.DungeonId(d.Id) == goal.id);

        private static string Runs(long count) => count == 1 ? "1 run" : $"{count:N0} runs";

        /// <summary>For the button in the bottom bar.</summary>
        private static string RunsText(WorkGoal goal) => goal.untilPotionsLow ? "Till potions low" : $"Run {goal.done + 1:N0} of {goal.amount:N0}";

        private string RunsDoneText(WorkGoal goal) => $"{Runs(goal.done)} of {DungeonOf(goal)?.DisplayName ?? "the dungeon"} done";

        /// <summary>The kind in the slot is drunk first: one that is too weak makes room for a stronger one from the bank, and the player is told.</summary>
        private void TakeStrongPotions()
        {
            var dungeon = combat.LastFight.dungeon;
            if (dungeon == null || IsKnownOr("slot", () => combat.LastFight.dungeon != dungeon || combat.KnowsRun(dungeon), TakeStrongPotions)) PutStrongPotionsIn();
        }

        private void PutStrongPotionsIn()
        {
            string before = database.FindItem(currentSession.Equipment.GetItemId("combat", Pachari.Items.EquipmentSlot.Potion))?.DisplayName;
            if (combat.PutStrongPotionIn() is { } now) ShowNotice($"Your {now.DisplayName}s are in the potion slot now. {before}s are too weak there.");
        }

        private void FillRunsWindow(VisualElement panel, Work work, WorkGoal now)
        {
            panel.Q<Label>(className: "records-title").text = "Run again";
            var goals = currentSession.WorkGoals;
            var need = combat.NeedOf(work.Dungeon);
            panel.Add(Words($"{work.Name}: run it again by itself, also while you are away. Every run has its own chest.", "stop-panel__about"));
            panel.Add(Words(now == null ? "Now it ends after this run." : now.untilPotionsLow ? $"Now it goes on until your potions run low. This is run {now.done + 1:N0}."
                : $"Now it ends after {Runs(now.amount)}. This is run {now.done + 1:N0}.", "stop-panel__now"));

            panel.Add(Words("After this run, do it again", "stop-panel__section"));
            var choices = Div("stop-panel__row");
            foreach (int times in RunsAgainChoices)
                choices.Add(StopChoice($"{times} times", now != null && !now.untilPotionsLow && now.amount == times + 1, () => ChooseRuns(work, () => goals.SetRunsAgain(work.Id, work.SkillId, times))));
            var potions = StopChoice("Until the potions run low", now?.untilPotionsLow == true, () => ChooseRuns(work, () => goals.SetRunsUntilPotionsLow(work.Id, work.SkillId)));
            potions.AddToClassList("stop-panel__choice--wide");
            choices.Add(potions);
            panel.Add(choices);

            // The choices are there at once; how safe the runs are may have to be tried out first.
            var window = stopAfterWindow;
            bool known = IsKnownOr("runs", () => stopAfterWindow != window || combat.KnowsRun(work.Dungeon), () => { if (stopAfterWindow == window) ShowStopAfter(work); });
            panel.Add(Words(known ? PotionNote(work.Dungeon, need) : CombatManager.TryingOutText, "stop-panel__note"));
            if (known && need.CanFinish && need.CanFall && need.Potions < int.MaxValue && combat.WhyNoOtherRun(work.Dungeon).Length == 0)
                panel.Add(Words(combat.WhatToBring(work.Dungeon, combat.ActiveSkillId).text, "stop-panel__note"));

            if (now == null) return;
            var off = new Button(() => { goals.Clear(work.Id); CloseStopAfter(); }) { text = "Only this run", name = "stop-after-off" };
            off.AddToClassList("button");
            off.AddToClassList("stop-panel__off");
            panel.Add(off);
        }

        // The run can end while the window is open. A choice kept then would start runs by surprise the next time.
        private bool ChooseRuns(Work work, Func<bool> set)
        {
            if (combat.GoalId != work.Id) { ShowNotice("This run is over."); return true; }
            TakeStrongPotions();
            return set();
        }

        private string PotionNote(DungeonDefinition dungeon, RunNeed need)
        {
            if (need.CanFinish && need.Potions == 0) return "You need no potions here, so they never run low.";
            string why = combat.WhyNoOtherRun(dungeon);
            if (!need.CanFinish || need.Potions == int.MaxValue) return $"{why} So it ends after this one.";
            long held = combat.PotionsFor(dungeon);
            return $"With bad luck a run takes {need.Potions:N0} potions. You have {(held > combat.PotionsHeld ? $"enough for {held:N0}, your other kinds counted" : $"{held:N0}")}. "
                + (why.Length > 0 ? "So it ends after this one." : $"No run starts by itself when you have fewer than {need.Potions:N0}.");
        }
    }
}
