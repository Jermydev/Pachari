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
    /// The runs of a dungeon are over, because the player let them stop there or another one would never end: a card above "Choose a fight" with
    /// the boss, what the runs brought, and the way back in. It is part of the page, so it hides nothing, and it stays until the player goes on. On any other
    /// page only a small note says it, and the card waits here.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class ClearedDungeon
        {
            public DungeonDefinition Dungeon;
            public string Style;
            public bool FirstTime;
            /// <summary>How the runs ended.</summary>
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
            if (last && !phoneLayout) return; // the end of the runs is told in a moment (TellRunsOver)
            switch (RareMomentWords.TellClear(first, last, IsFightPage || phoneLayout))
            {
                case ClearTelling.Moment: case ClearTelling.Card: TellBossFell(dungeon); break;
                case ClearTelling.Note:
                    SoundEffects.PlayCue(Cue.QuestDone);
                    ShowGoldNote(boss.Icon, first ? "Dungeon cleared for the first time" : "Dungeon cleared", $"{boss.DisplayName} is beaten", ShowFightingPage);
                    break;
            }
        }

        /// <summary>The runs the player asked for are over, or another one would never end.</summary>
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
            if (combat.Haul is { } haul && haul.dungeonId == dungeon.Id)
            {
                words.Add(Words($"{(haul.runs == 1 ? "This run" : $"These {haul.runs:N0} runs")} brought {RareMomentWords.HaulText(haul.gold, style, haul.styleXp, haul.defenceXp, dungeon.Chest, haul.chests)}.", "dungeon-done__text"));
                if (!string.IsNullOrEmpty(haul.map)) words.Add(Words($"You found the map of {ItemCatalog.DungeonInText(haul.map)}!", "dungeon-done__map"));
                if (ChestButton(dungeon.Chest, haul.chests, null) is { } chests) words.Add(chests);
            }
            dungeonDoneCard.Add(words);

            var again = Div("dungeon-done__again");
            again.Add(Words("It goes on until you do something else.", "dungeon-done__caption"));
            var enter = new Button(() =>
            {
                if (!combat.StartDungeon(dungeon, style)) { ShowNotice(combat.LastMessage); return; }
                TakeStrongPotions();
                ForgetDungeonDone();
            }) { text = "Go in again", name = "dungeon-done-again" };
            enter.AddToClassList("button");
            enter.AddToClassList("dungeon-done__button");
            again.Add(enter);
            dungeonDoneCard.Add(again);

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
        }
    }
}
