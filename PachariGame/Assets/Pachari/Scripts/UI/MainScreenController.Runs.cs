using System;
using System.Linq;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>"Stop after" in a dungeon: run it again some times, or until the potions run low. The rules are in CombatManager.Runs.</summary>
    public partial class MainScreenController
    {
        private static readonly int[] RunsAgainChoices = { 3, 10 };

        private DungeonDefinition DungeonOf(WorkGoal goal) =>
            database.Dungeons.FirstOrDefault(d => d != null && WorkGoals.DungeonId(d.Id) == goal.id);

        private static string Runs(long count) => count == 1 ? "1 run" : $"{count:N0} runs";

        /// <summary>For the button in the bottom bar.</summary>
        private static string RunsText(WorkGoal goal) => goal.untilPotionsLow ? "Potions low" : $"Run {goal.done + 1:N0} of {goal.amount:N0}";

        private string RunsDoneText(WorkGoal goal) => $"{Runs(goal.done)} of {DungeonOf(goal)?.DisplayName ?? "the dungeon"} done";

        private void FillRunsWindow(VisualElement panel, Work work, WorkGoal now)
        {
            var goals = currentSession.WorkGoals;
            var need = combat.NeedOf(work.Dungeon);
            panel.Add(Words($"{work.Name}: run it again by itself, also while you are away. Every run has its own chest.", "stop-panel__about"));
            panel.Add(Words(now == null ? "Now it ends after this run." : now.untilPotionsLow ? $"Now it goes on until your potions run low. This is run {now.done + 1:N0}."
                : $"Now it ends after {Runs(now.amount)}. This is run {now.done + 1:N0}.", "stop-panel__now"));

            panel.Add(Words("After this run, do it again", "stop-panel__section"));
            var choices = Div("stop-panel__row");
            foreach (int times in RunsAgainChoices)
                choices.Add(StopChoice($"{times} times", now != null && !now.untilPotionsLow && now.amount == times + 1, () => goals.SetRunsAgain(work.Id, work.SkillId, times)));
            var potions = StopChoice("Until the potions run low", now?.untilPotionsLow == true, () => goals.SetRunsUntilPotionsLow(work.Id, work.SkillId));
            potions.AddToClassList("stop-panel__choice--wide");
            choices.Add(potions);
            panel.Add(choices);

            panel.Add(Words(PotionNote(work.Dungeon, need), "stop-panel__note"));
            if (need.CanFinish && need.CanFall && need.Potions < int.MaxValue)
                panel.Add(Words("Careful: with bad luck you can fall here even with potions left. Better armor or a stronger potion helps.", "stop-panel__note"));

            if (now == null) return;
            var off = new Button(() => { goals.Clear(work.Id); CloseStopAfter(); }) { text = "Only this run", name = "stop-after-off" };
            off.AddToClassList("button");
            off.AddToClassList("stop-panel__off");
            panel.Add(off);
        }

        private string PotionNote(DungeonDefinition dungeon, RunNeed need)
        {
            if (need.CanFinish && need.Potions == 0) return "You need no potions here, so they never run low.";
            string why = combat.WhyNoOtherRun(dungeon);
            if (!need.CanFinish || need.Potions == int.MaxValue) return $"{why} So it ends after this one.";
            return $"With bad luck a run takes {need.Potions:N0} potions. You have {combat.PotionsHeld:N0}. "
                + (why.Length > 0 ? "So it ends after this one." : $"No run starts by itself when you have fewer than {need.Potions:N0}.");
        }

        /// <summary>The welcome window's sentence about a dungeon: the runs that were made, and why they ended.</summary>
        private static string RunsSummary(OfflineReport report, string ran)
        {
            var fight = report.Fight;
            string runs = fight.Runs == 0 ? "" : $"You cleared {fight.Location} {(fight.Runs == 1 ? "once" : $"{fight.Runs:N0} times")} in {ran}. ";
            return runs + fight.Stop switch
            {
                CombatAwayStop.Defeated => $"You were defeated by {fight.EnemyName}{(fight.Runs == 0 ? $" after {ran}" : " in the next run")}. Nothing was lost.",
                CombatAwayStop.BankFull => $"Your bank filled up{(fight.Runs == 0 ? $" after {ran}" : "")}. Make room, then open Combat to carry on.",
                CombatAwayStop.DungeonCleared => "Press Stop after in the fight to run it more often.",
                CombatAwayStop.GoalReached => "Those were all the runs you asked for.",
                CombatAwayStop.PotionsLow => fight.Goal.why,
                CombatAwayStop.Stopped => $"The fight stopped{(fight.Runs == 0 ? $" after {ran}" : "")}. Check your weapon in Combat.",
                _ => report.WasCapped ? $"That was the full {OfflineProgress.MaxOfflineHours:0} hours, and you are still at it."
                    : fight.Runs == 0 ? $"You fought in {fight.Location} the whole time and are still at it." : "You are still at it."
            };
        }
    }
}
