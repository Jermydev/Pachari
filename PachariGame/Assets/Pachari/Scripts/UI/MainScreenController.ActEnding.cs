using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window for the texts of an act. At its end: the boss that fell, how the act ended and how the next one begins; after the last act
    /// it is the end of the whole story, with the Lantern. By the rules of the companion's window: never over another window, a raid or the
    /// tower, and it waits, also until the next start (see QuestJournal.ActNews). After act 1 the companion's window comes too, one after the other.
    /// The Quest Board opens the same window to read how the act of now began, and for a night at the fire (MainScreenController.FireNight).
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly Color EndingColour = new(1f, .84f, .43f);
        private const float ActLine = 90f, ActScreen = 330f; // how far an arrow and a Page key move the text

        private VisualElement actEnding;
        private bool actIsNews; // it tells of an ending that has not been seen yet

        private bool IsActEndingOpen => actEnding != null;

        private void SetupActEnding(VisualElement root) => root.schedule.Execute(ShowActEnding).Every(500);

        private void ShowActEnding()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { ActNews: > 0 } quests || IsPetGiftOpen || MustPetGiftWait) return;
            if (quests.ActNews == 1 && !currentSession.Companions.FreeGiven) return; // it comes in a moment
            var quest = quests.Definitions.First(q => q.ActNumber == quests.ActNews && q.IsActFinal);
            bool last = quests.Definitions.All(q => q.ActNumber <= quest.ActNumber);
            var texts = OpenActWindow(last ? "THE END OF THE STORY" : $"ACT {quest.ActNumber} FINISHED", quest.ActTitle, PictureOfActEnd(quest), last ? "Wonderful!" : "On to the next act");
            actIsNews = true;
            texts.Add(EndingWords(quest, "act-ending__text"));
            if (last) texts.Add(LanternLine());
            else if (quests.Definitions.FirstOrDefault(q => q.ActNumber == quest.ActNumber + 1) is { } next)
            {
                texts.Add(Words($"Act {next.ActNumber}: {next.ActTitle}", "act-ending__next"));
                texts.Add(StoryWords(next.ActOpening, StoryFaces.OfOpening(next.ActNumber), "act-ending__text"));
            }
            if (quest.IsBigEnding && GameSettings.ScreenEffects) actEnding.Q<Fireworks>().Begin(EndingColour, quest.ActNumber);
            SoundEffects.PlayCue(Cue.Legendary);
        }

        /// <summary>From the Quest Board: how the act of now began, and how it ended when the story is over.</summary>
        private void ReadAct()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { } quests) return;
            var act = quests.Definitions.Where(q => q.ActNumber == quests.CurrentActNumber).ToList();
            var texts = OpenActWindow($"ACT {act[0].ActNumber}", act[0].ActTitle, null, "Close");
            texts.Add(StoryWords(act[0].ActOpening, StoryFaces.OfOpening(act[0].ActNumber), "act-ending__text"));
            if (!quests.IsActFinished(act[0].ActNumber)) return;
            texts.Add(Words("How it ended", "act-ending__next"));
            texts.Add(EndingWords(act[^1], "act-ending__text"));
        }

        private VisualElement EndingWords(QuestDefinition quest, string style) =>
            StoryWords(currentSession.Quests.EndingOf(quest).Replace($"{quest.ActTitle} complete! ", ""), StoryFaces.OfEnding(quest.ActNumber), style);

        /// <summary>The empty window: its title above, its button below, and between them the place for the texts, which scrolls when they are longer than the screen.</summary>
        private ScrollView OpenActWindow(string above, string title, Texture2D picture, string button)
        {
            HideEquipmentTooltip();
            hoverBox?.Hide();
            actIsNews = false;
            actEnding = Div("modal", "skill-party");
            actEnding.name = "act-ending";
            actEnding.Add(new Fireworks());
            var column = Div("skill-party__column");
            var card = Div("modal__panel", "skill-party__card", "skill-party__card--in", "pet-gift__card", "act-ending__card");
            card.EnableInClassList("act-ending__card--read", picture == null);
            card.Add(Words(above, "pet-gift__eyebrow"));
            card.Add(Words(title, "modal__title", "pet-gift__title"));
            var body = Div("act-ending__body");
            if (picture != null)
            {
                var stage = Div("act-ending__stage");
                var glow = Div("act-ending__glow");
                glow.style.backgroundImage = CombatPanel.Glow();
                stage.Add(glow);
                stage.Add(ContractImage(picture, "act-ending__picture"));
                body.Add(stage);
            }
            var texts = new ScrollView(ScrollViewMode.Vertical) { name = "act-ending-texts" };
            texts.AddToClassList("act-ending__texts");
            body.Add(texts);
            card.Add(body);
            var close = new Button(CloseActEnding) { text = button, name = "act-ending-close" };
            foreach (string style in new[] { "button", "button--primary", "skill-party__button", "pet-gift__button" }) close.AddToClassList(style);
            card.Add(close);
            column.Add(card);
            actEnding.Add(column);
            uiRoot.Add(actEnding);
            actEnding.BringToFront();
            close.Focus(); // Enter and the controller's button close it too
            ScrollWithKeys(actEnding, texts);
            return texts;
        }

        // The button is the only thing to choose here, so the arrows are free to move the text. A controller does it with its right stick.
        private static void ScrollWithKeys(VisualElement window, ScrollView texts) => window.RegisterCallback<KeyDownEvent>(e =>
        {
            float by = e.keyCode switch { KeyCode.DownArrow => ActLine, KeyCode.UpArrow => -ActLine, KeyCode.PageDown => ActScreen, KeyCode.PageUp => -ActScreen, _ => 0f };
            if (by == 0f) return;
            texts.scrollOffset += new Vector2(0, by);
            Swallow(e);
        }, TrickleDown.TrickleDown);

        // The boss of the last quest. Act 9 ends on a floor of the tower instead.
        private Texture2D PictureOfActEnd(QuestDefinition quest)
        {
            // The queen has a painting of her own for this moment: the Hollow comes out of her, and one eye is still hers.
            if (quest.Id == "quest.act3.eclipse_queen" && Resources.Load<Texture2D>("Pachari/Faces/portrait_veyra_monster") is { } hollow) return hollow;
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
            var night = fireShown;
            bool wasNews = actIsNews;
            if (wasNews) currentSession?.Quests.ActSeen();
            if (night != null) currentSession?.Fire.Saw(night);
            RemoveActEnding();
            if (night != null) { RefreshFireSign(); RefreshQuestNavigation(); }
            if (!wasNews) questActRead?.Focus();
        }

        // Another profile, or none: the news stays unread.
        private void RemoveActEnding()
        {
            actEnding?.RemoveFromHierarchy();
            actEnding = null;
            fireShown = null;
        }
    }
}
