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
    /// The dungeon is cleared and nothing runs any more: a card above "Choose a fight" with the boss, what it left, and the
    /// ways to run it again. It is part of the page, so it hides nothing, and it stays until the player goes on. On any other
    /// page only a small note says it, and the card waits here.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class ClearedDungeon
        {
            public DungeonDefinition Dungeon;
            public string Style;
            public bool FirstTime;
            /// <summary>How the runs ended, when there were several.</summary>
            public string Runs;
        }

        private ClearedDungeon dungeonDone;
        private VisualElement dungeonDoneCard;

        private void OnDungeonCleared(string dungeonId)
        {
            // Together the party's own page shows the result.
            if (combat.ActiveDungeonId != dungeonId) return;
            var dungeon = database.Dungeons.FirstOrDefault(d => d != null && d.Id == dungeonId);
            if (RareMomentWords.LastBoss(dungeon) is not { } boss) return;
            bool first = combat.DefeatedCount(dungeonId) == 1, last = !combat.AnotherRunFollows(dungeon);
            if (last) dungeonDone = new ClearedDungeon { Dungeon = dungeon, Style = combat.ActiveSkillId, FirstTime = first };
            if (last && !phoneLayout && stopGoals.For(WorkGoals.DungeonId(dungeonId)) != null) return; // the end of the runs is told in a moment (TellRunsOver)
            switch (RareMomentWords.TellClear(first, last, IsFightPage || phoneLayout))
            {
                case ClearTelling.Moment: case ClearTelling.Card when phoneLayout: TellBossFell(dungeon); break;
                case ClearTelling.Card: SoundEffects.PlayCue(Cue.QuestDone); break;
                case ClearTelling.Note:
                    SoundEffects.PlayCue(Cue.QuestDone);
                    ShowGoldNote(boss.Icon, first ? "Dungeon cleared for the first time" : "Dungeon cleared", $"{boss.DisplayName} is beaten", ShowFightingPage);
                    break;
            }
        }

        /// <summary>The runs the player asked for are over, or no other one could start.</summary>
        private void TellRunsOver(string text, string title, string done)
        {
            if (dungeonDone == null) return;
            dungeonDone.Runs = text;
            if (!IsFightPage) ShowGoldNote(RareMomentWords.LastBoss(dungeonDone.Dungeon).Icon, title, done, ShowFightingPage);
        }

        private void ForgetDungeonDone()
        {
            dungeonDone = null;
            dungeonDoneCard?.RemoveFromHierarchy();
            dungeonDoneCard = null;
        }

        // Called with the bottom bar, four times a second.
        private void TickDungeonDone()
        {
            if (dungeonDone == null) return;
            if (phoneLayout || combat.IsActive || combat.IsDead || runner?.Current != null || currentSession.Raids.IsFighting || currentSession.Tower.IsRunning) { ForgetDungeonDone(); return; }
            bool here = IsFightPage && combatPanel?.ChoicePage != null;
            if (here && dungeonDoneCard == null) DrawDungeonDone(combatPanel.ChoicePage);
            else if (!here && dungeonDoneCard != null) ForgetDungeonDone(); // seen, and the player went on
        }

        private void DrawDungeonDone(VisualElement page)
        {
            var dungeon = dungeonDone.Dungeon;
            string style = dungeonDone.Style; // the card is forgotten as soon as a run begins
            var boss = RareMomentWords.LastBoss(dungeon);
            dungeonDoneCard = Div("dungeon-done");
            dungeonDoneCard.name = "dungeon-done";
            var stage = Div("dungeon-done__stage");
            var glow = Div("dungeon-done__glow");
            glow.style.backgroundImage = CombatPanel.Glow();
            stage.Add(glow);
            stage.Add(ContractImage(boss.Picture, "dungeon-done__picture"));
            dungeonDoneCard.Add(stage);

            var words = Div("dungeon-done__words");
            words.Add(Words(dungeonDone.FirstTime ? "CLEARED FOR THE FIRST TIME" : "DUNGEON CLEARED", "rare-moment__above"));
            words.Add(Words($"{boss.DisplayName} is beaten", "dungeon-done__title"));
            if (dungeonDone.Runs != null) words.Add(Words(dungeonDone.Runs, "dungeon-done__text"));
            else if (dungeon.Chest != null)
            {
                var gift = Div("dungeon-done__gift");
                gift.Add(ContractImage(ItemImage(dungeon.Chest), "dungeon-done__chest"));
                gift.Add(Words(RareMomentWords.ChestLine(dungeon.Chest, combat.PendingLoot.Any(l => l.item == dungeon.Chest)), "dungeon-done__text"));
                words.Add(gift);
            }
            if (combat.Haul is { } haul && haul.dungeonId == dungeon.Id)
            {
                words.Add(Words($"{(haul.runs == 1 ? "This run" : $"These {haul.runs:N0} runs")} brought {RareMomentWords.HaulText(haul.gold, style, haul.styleXp, haul.defenceXp, dungeon.Chest, haul.chests)}.", "dungeon-done__text"));
                if (!string.IsNullOrEmpty(haul.map)) words.Add(Words($"You found the map of {ItemCatalog.DungeonInText(haul.map)}!", "dungeon-done__map"));
                if (ChestButton(dungeon.Chest, haul.chests, null) is { } chests) words.Add(chests);
            }
            dungeonDoneCard.Add(words);

            // Going in once is the player's own choice, as with "Enter the dungeon". More runs only when none can be lost.
            var more = new List<Button>();
            var again = Div("dungeon-done__again");
            again.Add(Words($"Run {ItemCatalog.DungeonInText(dungeon.DisplayName)} again", "dungeon-done__caption"));
            var row = Div("dungeon-done__row");
            row.Add(Run("Once", () => { }, null));
            foreach (int times in RunsAgainChoices) more.Add(Run($"{times} times", () => stopGoals.SetAmount(WorkGoals.DungeonId(dungeon.Id), style, times), CombatManager.TryingOutText));
            foreach (var button in more) row.Add(button);
            again.Add(row);
            more.Add(Run("Until the potions run low", () => stopGoals.SetRunsUntilPotionsLow(WorkGoals.DungeonId(dungeon.Id), style), CombatManager.TryingOutText));
            again.Add(more[^1]);
            dungeonDoneCard.Add(again);
            void AllowMore()
            {
                string why = combat.WhyNoOtherRun(dungeon);
                foreach (var button in more) Allow(button, why.Length == 0 ? null : why);
            }
            if (IsKnownOr("again", () => combat.KnowsRun(dungeon), AllowMore)) AllowMore();

            var close = new Button(ForgetDungeonDone) { text = "×", name = "dungeon-done-close" };
            close.AddToClassList("event-card__close");
            close.AddToClassList("dungeon-done__close");
            dungeonDoneCard.Add(close);
            combatPanel.ShowDungeon(dungeon.Id); // the list below shows the same one, also when the game was started during the runs
            page.Insert(0, dungeonDoneCard);
            if (!GameSettings.ScreenEffects) return;
            dungeonDoneCard.AddToClassList("pop-in");
            var card = dungeonDoneCard;
            card.schedule.Execute(() => card.AddToClassList("pop-in--in")).StartingIn(30);

            Button Run(string text, Action goal, string whyNot)
            {
                var button = new Button(() =>
                {
                    if (!combat.StartDungeon(dungeon, style)) { ShowNotice(combat.LastMessage); return; }
                    TakeStrongPotions();
                    goal();
                    ForgetDungeonDone();
                }) { text = text };
                button.AddToClassList("button");
                button.AddToClassList("dungeon-done__button");
                Allow(button, whyNot);
                return button;
            }
        }
    }
}
