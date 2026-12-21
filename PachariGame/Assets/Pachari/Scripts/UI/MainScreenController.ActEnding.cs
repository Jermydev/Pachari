using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window for the end of an act: the boss that fell, and how the story goes on. After the last act it is the end of the whole
    /// story, with the Lantern. By the rules of the companion's window: never over another window, a raid or the tower, and it
    /// waits, also until the next start (see QuestJournal.ActNews).
    /// After act 1 the companion's window comes too, one after the other.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly Color EndingColour = new(1f, .84f, .43f);
        private VisualElement actEnding;

        private const int LongEnding = 420; // letters that need a wide window

        private bool IsActEndingOpen => actEnding != null;

        private void SetupActEnding(VisualElement root) => root.schedule.Execute(ShowActEnding).Every(500);

        private void ShowActEnding()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { ActNews: > 0 } quests || IsPetGiftOpen || MustPetGiftWait) return;
            if (quests.ActNews == 1 && !currentSession.Companions.FreeGiven) return; // it comes in a moment
            var quest = quests.Definitions.First(q => q.ActNumber == quests.ActNews && q.IsActFinal);
            bool last = quests.Definitions.All(q => q.ActNumber <= quest.ActNumber);
            HideEquipmentTooltip();
            hoverBox?.Hide();
            actEnding = Div("modal", "skill-party");
            actEnding.name = "act-ending";
            var fireworks = new Fireworks();
            actEnding.Add(fireworks);
            var column = Div("skill-party__column");
            var card = Div("modal__panel", "skill-party__card", "skill-party__card--in", "pet-gift__card");
            card.Add(Words(last ? "THE END OF THE STORY" : $"ACT {quest.ActNumber} FINISHED", "pet-gift__eyebrow"));
            card.Add(Words(quest.ActTitle, "modal__title", "pet-gift__title"));
            var stage = Div("act-ending__stage");
            var glow = Div("act-ending__glow");
            glow.style.backgroundImage = CombatPanel.Glow();
            stage.Add(glow);
            stage.Add(ContractImage(PictureOfActEnd(quest), "act-ending__picture"));
            card.Add(stage);
            string words = quests.EndingOf(quest).Replace($"{quest.ActTitle} complete! ", "");
            card.EnableInClassList("act-ending__card--long", words.Length > LongEnding);
            var speaker = StoryFaces.OfEnding(quest.ActNumber);
            card.Add(StoryWords(words, speaker, "pet-gift__text"));
            if (last) card.Add(LanternLine());
            else if (quests.Definitions.FirstOrDefault(q => q.ActNumber == quest.ActNumber + 1) is { } next)
            {
                var opens = StoryFaces.OfOpening(next.ActNumber);
                card.Add(StoryWords($"Act {next.ActNumber}, {next.ActTitle}. {next.ActOpening}", opens == speaker ? null : opens, "act-ending__next")); // one face is enough for both texts
            }
            var close = new Button(CloseActEnding) { text = last ? "Wonderful!" : "On to the next act", name = "act-ending-close" };
            foreach (string style in new[] { "button", "button--primary", "skill-party__button", "pet-gift__button" }) close.AddToClassList(style);
            card.Add(close);
            column.Add(card);
            actEnding.Add(column);
            uiRoot.Add(actEnding);
            actEnding.BringToFront();
            close.Focus(); // Enter and the controller's button close it too
            if (quest.IsBigEnding && GameSettings.ScreenEffects) fireworks.Begin(EndingColour, quest.ActNumber);
            SoundEffects.PlayCue(Cue.Legendary);
        }

        // The boss of the last quest. Act 9 ends on a floor of the tower instead.
        private Texture2D PictureOfActEnd(QuestDefinition quest)
        {
            string boss = quest.TargetEnemyId;
            return database.Dungeons.SelectMany(d => d.Waves).FirstOrDefault(w => w.Enemy != null && w.Enemy.Id == boss)?.Enemy.Icon ?? JournalPicture("journal");
        }

        private VisualElement LanternLine()
        {
            var line = Div("act-ending__gift");
            var lantern = database.FindItem(LastAct.LanternId);
            line.Add(ContractImage(ItemImage(lantern), "act-ending__lantern"));
            line.Add(Words($"The {lantern.DisplayName} is in your bank. You have finished every quest, and all of Pachari stays open to you.", "act-ending__gift-text"));
            return line;
        }

        private void CloseActEnding()
        {
            if (actEnding == null) return;
            currentSession?.Quests.ActSeen();
            RemoveActEnding();
        }

        // Another profile, or none: the news stays unread.
        private void RemoveActEnding()
        {
            actEnding?.RemoveFromHierarchy();
            actEnding = null;
        }
    }
}
