using System;
using System.Linq;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>A dungeon runs again and again by itself. "Stop after" ends it after some runs. The rules are in CombatManager.Runs.</summary>
    public partial class MainScreenController
    {
        private static readonly int[] RunChoices = { 1, 3, 10 };

        private DungeonDefinition DungeonOf(WorkGoal goal) =>
            database.Dungeons.FirstOrDefault(d => d != null && WorkGoals.DungeonId(d.Id) == goal.id);

        private static string Runs(long count) => count == 1 ? "1 run" : $"{count:N0} runs";

        /// <summary>For the button in the bottom bar.</summary>
        private static string RunsText(WorkGoal goal) => $"Run {goal.done + 1:N0} of {goal.amount:N0}";

        private string RunsDoneText(WorkGoal goal) => $"{Runs(goal.done)} of {ItemCatalog.DungeonInText(DungeonOf(goal)?.DisplayName) ?? "the dungeon"} done";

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
            var goals = currentSession.WorkGoals;
            panel.Add(Words($"{work.Name}: it runs again and again by itself, even while you are away. Every run has its own chest.", "stop-panel__about"));
            panel.Add(Words(now == null ? "Now it goes on until you do something else." : $"Now it stops after {Runs(now.amount)}. This is run {now.done + 1:N0}.", "stop-panel__now"));

            panel.Add(Words("How many runs, with this one", "stop-panel__section"));
            var choices = Div("stop-panel__row");
            foreach (int runs in RunChoices)
                choices.Add(StopChoice(Runs(runs), now != null && now.amount == runs, () => ChooseRuns(work, () => goals.SetAmount(work.Id, work.SkillId, runs))));
            panel.Add(choices);

            string never = combat.WhyNoOtherRun(work.Dungeon);
            panel.Add(Words(never.Length > 0 ? $"{never} So it ends after this one."
                : $"The runs go on when your potions {(CombatManager.UsesAmmo(work.SkillId) ? $"or {combat.AmmoWord(work.SkillId)} " : "")}run out. They only end early if you lose.", "stop-panel__note"));
            if (combat.SurvivalText is { Length: > 0 } warning) panel.Add(Words(warning, "stop-panel__note"));

            if (now == null) return;
            var off = new Button(() => { goals.Clear(work.Id); CloseStopAfter(); }) { text = "Go on without an end", name = "stop-after-off" };
            off.AddToClassList("button");
            off.AddToClassList("stop-panel__off");
            panel.Add(off);
        }

        // The runs can end while the window is open. A choice kept then would stop them by surprise the next time.
        private bool ChooseRuns(Work work, Func<bool> set)
        {
            if (combat.GoalId == work.Id) return set();
            ShowNotice("This run is over.");
            return true;
        }
    }
}
