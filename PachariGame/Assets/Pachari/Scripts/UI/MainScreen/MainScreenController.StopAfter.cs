using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// "Stop after": the button on the large card, beside Make, or in the bottom bar for work without such a card; its small window, and
    /// the card that says the goal is reached. The counting is in WorkGoals.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly long[] StopAmounts = { 10, 100, 1000 };

        private Button stopAfterButton, craftingStopAfter;
        private Label stopAfterCaption, stopAfterState, stopAfterWords;
        private VisualElement stopAfterWindow, goalDoneCard;
        private WorkGoals stopGoals;
        private bool IsStopAfterOpen => stopAfterWindow != null;

        private void SetupStopAfter()
        {
            stopAfterButton?.RemoveFromHierarchy();
            stopAfterWords?.RemoveFromHierarchy();
            craftingStopAfter?.RemoveFromHierarchy();
            if (resourceChangeBar != null)
            {
                stopAfterButton = new Button(() => { if (RunningWork() is { } work) ShowStopAfter(work); })
                    { name = "stop-after" };
                stopAfterButton.AddToClassList("button");
                stopAfterButton.AddToClassList("stop-after");
                Signs.PutOn(stopAfterButton, Signs.Of("menu_stop_after"));
                stopAfterButton.Add(stopAfterCaption = Words("", "stop-after__caption"));
                stopAfterState = Words("", "stop-after__state");
                stopAfterButton.Add(stopAfterState);
                resourceChangeBar.Add(stopAfterButton);
                resourceChangeBar.Add(stopAfterWords = Words("", "stop-after__words"));
                stopAfterWords.name = "stop-after-words";
            }
            if (craftingCreateButton != null)
            {
                craftingStopAfter = new Button(() => { if (selectedCraftingRecipe != null) ShowStopAfter(WorkOf(selectedCraftingRecipe)); })
                    { name = "crafting-stop-after", tooltip = "Make a certain amount, then stop by itself" };
                craftingStopAfter.AddToClassList("button");
                craftingStopAfter.AddToClassList("crafting-stop-after");
                Signs.PutOn(craftingStopAfter, Signs.Of("menu_stop_after"));
                craftingCreateButton.parent.Insert(craftingCreateButton.parent.IndexOf(craftingCreateButton), craftingStopAfter);
            }
        }

        private void BindStopAfter(GameSession session)
        {
            UnbindStopAfter();
            stopGoals = session.WorkGoals;
            stopGoals.Changed += RefreshStopAfter;
            stopGoals.Reached += OnGoalReached;
        }

        private void UnbindStopAfter()
        {
            if (stopGoals != null) { stopGoals.Changed -= RefreshStopAfter; stopGoals.Reached -= OnGoalReached; }
            stopGoals = null;
            CloseStopAfter();
            CloseGoalDone();
            ForgetDungeonDone();
        }

        /// <summary>What a goal is for: the id it is kept under, the skill it trains, and the words for it.</summary>
        private sealed class Work
        {
            public string Id, SkillId, Name, Unit;
            public SkillAction Action;
            /// <summary>Set for a dungeon: then it is about its runs (MainScreenController.Runs.cs).</summary>
            public DungeonDefinition Dungeon;
        }

        private Work WorkOf(SkillAction action) => new()
        {
            Id = action.Id, SkillId = action.Skill.Id, Action = action,
            Name = action.Item != null ? action.Item.DisplayName : action.DisplayName,
            Unit = action.CatchesFromTool ? "fish caught" : action.Item != null ? "made" : "done",
        };

        private Work RunningWork()
        {
            if (runner?.Current != null) return WorkOf(runner.Current);
            if (combat == null || !combat.CanHaveGoal) return null;
            string id = combat.GoalId;
            if (combat.ActiveDungeon is { } dungeon) return new Work { Id = id, SkillId = combat.ActiveSkillId, Name = dungeon.DisplayName, Dungeon = dungeon };
            return new Work { Id = id, SkillId = combat.ActiveSkillId, Name = combat.CurrentEnemy.DisplayName, Unit = "beaten" };
        }

        // The large card of the gathering pages and the panel of the crafting pages have the button, so the bar only says the goal in words.
        // Fishing, the cauldrons and fights have no such card. Neither has a gathering page while everything is shown.
        private bool HasStopAfterOnPage(SkillDefinition skill) => IsGatherPage(skill) ? !AllCardsLarge : IsCraftingSkill(skill) && skill.Id != "alchemy";

        // Called with the bottom bar, four times a second.
        private void RefreshStopAfter()
        {
            if (stopAfterButton == null || currentSession == null) return;
            TickDungeonDone();
            if (goalDoneCard != null && goalDonePage != PageKey()) CloseGoalDone(); // seen, and the player went on
            string id = runner?.Current != null ? runner.Current.Id : combat?.GoalId;
            bool can = id != null && !phoneLayout && !currentSession.Raids.IsFighting && !currentSession.Tower.IsRunning;
            bool onPage = HasStopAfterOnPage(runner?.Current?.Skill);
            var goal = id != null ? currentSession.WorkGoals.For(id) : null;
            SetDisplay(stopAfterButton, can && !onPage);
            SetDisplay(stopAfterWords, can && onPage && goal != null);
            string words = goal == null ? "" : goal.IsLevel ? $"Stops at level {goal.level}" : $"Stops after {goal.amount:N0} ({goal.done:N0} so far)";
            if (stopAfterWords.text != words) stopAfterWords.text = words;
            bool runs = runner?.Current == null && combat?.ActiveDungeon != null;
            string caption = runs ? "RUN AGAIN" : "STOP AFTER", state = GoalText(goal) ?? "Off";
            if (stopAfterCaption.text != caption)
            {
                stopAfterCaption.text = caption;
                stopAfterButton.tooltip = runs ? $"Run this dungeon again and again: a few times, or {WorkGoal.UntilFallName}" : "The work ends by itself after an amount or at a level, even while you are away";
            }
            if (stopAfterState.text != state) stopAfterState.text = state;
            stopAfterButton.EnableInClassList("stop-after--on", goal != null);
            RefreshGatherStopAfter();
            RefreshCraftingStopAfter();
        }

        private void RefreshCraftingStopAfter()
        {
            if (craftingStopAfter == null || currentSession == null) return;
            var recipe = selectedCraftingRecipe;
            SetDisplay(craftingStopAfter, recipe != null && recipe.IsUnlocked(playerSkills));
            if (recipe == null) return;
            var goal = currentSession.WorkGoals.For(recipe.Id);
            string text = StopAfterText(goal);
            if (craftingStopAfter.text != text) craftingStopAfter.text = text;
        }

        // "Stop after: off", on the button beside Make and on the large card.
        private static string StopAfterText(WorkGoal goal) => goal == null ? "Stop after: off" : goal.IsLevel ? $"Stop at level {goal.level}" : goal.done == 0 ? $"Stop after: {goal.amount:N0}" : $"Stop after: {goal.done:N0} of {goal.amount:N0}";

        private static string GoalText(WorkGoal goal) =>
            goal == null ? null : goal.IsRuns ? RunsText(goal) : goal.IsLevel ? $"Level {goal.level}" : $"{goal.done:N0} of {goal.amount:N0}";

        // ---- The window ----

        private void CloseStopAfter()
        {
            stopAfterWindow?.RemoveFromHierarchy();
            stopAfterWindow = null;
        }

        private void ShowStopAfter(Work work)
        {
            if (uiRoot == null || work == null) return;
            CloseStopAfter();
            HideEquipmentTooltip();
            var shade = stopAfterWindow = RecordElement(uiRoot, new VisualElement { name = "stop-after-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseStopAfter(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("stop-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Stop after", "title");
            RecordButton(header, "Close", CloseStopAfter).name = "stop-after-close";

            var goals = currentSession.WorkGoals;
            var now = goals.For(work.Id);
            if (work.Dungeon != null) { FillRunsWindow(panel, work, now); return; }
            panel.Add(Words($"{work.Name}: the work ends by itself, even while you are away.", "stop-panel__about"));
            panel.Add(Words(now == null ? "Now it goes on without an end." : now.IsLevel ? $"Now it stops at level {now.level}." : $"Now it stops after {now.amount:N0}. {now.done:N0} {work.Unit} so far.", "stop-panel__now"));

            panel.Add(Words(work.Action == null ? "How many to beat" : work.Action.CatchesFromTool ? "How many fish to catch" : work.Action.Skill.Group == SkillGroup.Crafting ? "How many to make" : "How many to gather", "stop-panel__section"));
            if (work.Action != null && work.Action.Ingredients.Count > 0)
            {
                long rounds = runner.CompletionsPossible(work.Action, out string ends);
                long can = work.Action.Item != null && rounds < long.MaxValue ? runner.OutputQuantityFor(work.Action, (int)Math.Min(int.MaxValue / 200, rounds * work.Action.Quantity)) : rounds;
                panel.Add(Words(rounds <= 0 ? "You have no materials for it now." : $"You can make about {can:N0} with what is in your bank. Then you run out of {ends}.", "stop-panel__note"));
            }
            if (work.Action != null && work.Action.CatchesFromTool) panel.Add(Words("Junk does not count.", "stop-panel__note"));
            var amounts = Div("stop-panel__row");
            foreach (long amount in StopAmounts) amounts.Add(Choice(amount.ToString("N0"), now != null && !now.IsLevel && now.amount == amount, () => goals.SetAmount(work.Id, work.SkillId, amount)));
            amounts.Add(Typed("stop-after-amount", "Other amount", text => goals.SetAmount(work.Id, work.SkillId, TypedAmount.Read(text))));
            panel.Add(amounts);

            int level = playerSkills.GetLevel(work.SkillId);
            panel.Add(Words($"Or at {WithArticle(database.Get(work.SkillId)?.DisplayName)} level (you are {level})", "stop-panel__section"));
            var levels = Div("stop-panel__row");
            foreach (int next in new[] { level + 1, (level / 10 + 1) * 10, (level / 10 + 2) * 10 }.Where(l => l > level && l <= XpTable.MaxLevel).Distinct())
                levels.Add(Choice(next.ToString(), now != null && now.level == next, () => goals.SetLevel(work.Id, work.SkillId, next)));
            if (level >= XpTable.MaxLevel) levels.Add(Words("You are at the top level.", "stop-panel__note"));
            else levels.Add(Typed("stop-after-level", "Other level", text => TypedAmount.Read(text) is <= XpTable.MaxLevel and var typed && goals.SetLevel(work.Id, work.SkillId, (int)typed)));
            panel.Add(levels);

            if (now != null)
            {
                var off = new Button(() => { goals.Clear(work.Id); CloseStopAfter(); }) { text = "Go on without an end", name = "stop-after-off" };
                off.AddToClassList("button");
                off.AddToClassList("stop-panel__off");
                panel.Add(off);
            }

            Button Choice(string text, bool chosen, Func<bool> set) => StopChoice(text, chosen, set);

            VisualElement Typed(string name, string hint, Func<string, bool> set)
            {
                var box = Div("stop-panel__typed");
                var field = new TextField { name = name, maxLength = 12, tooltip = hint };
                field.textEdition.placeholder = hint;
                field.AddToClassList("stop-panel__field");
                void Use() { if (set(field.value)) CloseStopAfter(); else field.AddToClassList("stop-panel__field--wrong"); }
                field.RegisterValueChangedCallback(_ => field.RemoveFromClassList("stop-panel__field--wrong"));
                field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { e.StopPropagation(); Use(); } }, TrickleDown.TrickleDown);
                var ok = new Button(Use) { text = "Set", name = name + "-set" };
                ok.AddToClassList("button");
                ok.AddToClassList("stop-panel__set");
                box.Add(field);
                box.Add(ok);
                return box;
            }
        }

        private Button StopChoice(string text, bool chosen, Func<bool> set)
        {
            var button = new Button(() => { if (set()) CloseStopAfter(); }) { text = text };
            button.AddToClassList("button");
            button.AddToClassList("stop-panel__choice");
            button.EnableInClassList("stop-panel__choice--on", chosen);
            return button;
        }

        // ---- Reached ----

        /// <summary>"200 Pine Logs are done" and "Mining reached level 40", for the card, the bar and the welcome window.</summary>
        private string GoalDoneText(WorkGoal goal)
        {
            if (goal.IsRuns) return RunsDoneText(goal);
            string skill = database.Get(goal.skill)?.DisplayName ?? goal.skill;
            if (goal.IsLevel) return $"{skill} reached level {goal.level}";
            if (goal.id.StartsWith("fight:", StringComparison.Ordinal))
                return $"{goal.done:N0} × {EnemyName(goal.id.Substring(6))} beaten";
            var action = database.FindAction(goal.id);
            return action == null ? "Your goal is reached" : action.CatchesFromTool ? $"{goal.done:N0} fish caught" : $"{goal.done:N0} × {(action.Item != null ? action.Item.DisplayName : action.DisplayName)} {(action.Skill.Group == SkillGroup.Crafting ? "made" : "gathered")}";
        }

        private string EnemyName(string id) =>
            database.CombatAreas.Where(a => a != null).SelectMany(a => a.Enemies).FirstOrDefault(e => e != null && e.Id == id)?.DisplayName ?? "enemies";

        private void OnGoalReached(WorkGoal goal)
        {
            string done = GoalDoneText(goal);
            SoundEffects.PlayCue(Cue.Goal);
            nowWhy = done;
            string title = goal.why == null ? "Goal reached" : "The dungeon runs are over", then = goal.why ?? "The work stopped.";
            notifications.AddMessage($"{title}: {done}. {then}", DateTime.Now);
            if (goal.IsRuns && !phoneLayout) TellRunsOver(goal.why == null ? $"{done}." : $"{done}. {then}", title, done);
            else ShowGoalDone(goal, title, $"{done}. {then}");
            DeskSay(Desk.DeskNews.WorkStopped, goal.why == null ? $"{done}." : $"{done}. {then}", title: title);
        }

        private void CloseGoalDone()
        {
            goalDoneCard?.RemoveFromHierarchy();
            goalDoneCard = null;
        }

        private string goalDonePage;
        private string PageKey() => (HelpPageNow() ?? "") + selected?.Id;

        // Stays until it is closed, another page opens or other work starts: the player may come back to it much later.
        private void ShowGoalDone(WorkGoal goal, string title, string text)
        {
            CloseGoalDone();
            if (mainScreen == null) return;
            goalDonePage = PageKey();
            goalDoneCard = new VisualElement { name = "goal-done" };
            goalDoneCard.AddToClassList("goal-done");
            goalDoneCard.EnableInClassList("goal-done--fight", combat != null && (goal.IsRuns || goal.id.StartsWith("fight:", StringComparison.Ordinal))); // above "Choose a fight"
            goalDoneCard.Add(Words(title, "goal-done__title"));
            goalDoneCard.Add(Words(text, "goal-done__text"));
            var next = NextSteps.For(currentSession, database).FirstOrDefault();
            if (next != null) goalDoneCard.Add(Words($"Next idea: {next.Title}.", "goal-done__next"));
            var buttons = Div("goal-done__buttons");
            if (next != null) buttons.Add(Small("Show me", () => { CloseGoalDone(); OpenFound(next.Link); }));
            if (goal.why == null) buttons.Add(Small("Same again", () => { CloseGoalDone(); StartAgain(goal); })); // not into a run that never ends
            buttons.Add(Small("Close", CloseGoalDone));
            goalDoneCard.Add(buttons);
            mainScreen.Add(goalDoneCard);

            static Button Small(string text, Action click)
            {
                var button = new Button(click) { text = text };
                button.AddToClassList("button");
                button.AddToClassList("goal-done__button");
                return button;
            }
        }

        // The same work with the same amount; after a level it simply goes on.
        private void StartAgain(WorkGoal goal)
        {
            if (goal.IsRuns)
            {
                if (!combat.StartDungeon(DungeonOf(goal), goal.skill)) { ShowNotice(combat.LastMessage); return; }
            }
            else if (goal.id.StartsWith("fight:", StringComparison.Ordinal))
            {
                if (WorkGoals.FightId(combat.LastFight.enemy?.Id) != goal.id) return;
                if (!combat.FightAgain()) { ShowNotice(combat.LastMessage); return; }
            }
            else
            {
                var action = database.FindAction(goal.id);
                if (action == null) return;
                if (!runner.HasMaterials(action)) { ShowNotice($"You need more materials for {action.DisplayName}."); return; }
                if (!runner.TryStart(action)) { ShowNotice($"{action.DisplayName} cannot start now. Look at its page."); return; }
            }
            if (!goal.IsLevel) currentSession.WorkGoals.SetAmount(goal.id, goal.skill, goal.amount);
        }
    }
}
