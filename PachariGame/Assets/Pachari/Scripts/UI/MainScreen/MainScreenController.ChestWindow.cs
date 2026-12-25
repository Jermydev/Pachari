using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Opening a chest from a dungeon or the sea: the chest shakes, it begins to glow, and what was in it comes out as cards in the
    /// colour of their rarity. It keeps its own picture: the open one with the shovel belongs to
    /// a treasure that was dug up (the journal). Geodes and hollow logs are opened by the dozen, so they keep their one line in the bank.
    /// </summary>
    public partial class MainScreenController
    {
        private const int LidOpensMs = 650, CardEveryMs = 140;

        private VisualElement chestStage;
        private bool openingChest; // what is in it shows as cards, not as pop-ups that tell it before the lid is open
        private bool IsChestWindowOpen => IsFightWindowOpen && chestStage?.panel != null;

        private ChestOpening OpenFromBank(string itemId, int most)
        {
            if (currentSession == null) return null;
            ChestOpening opening;
            openingChest = GearFinds.WorkFindOf(itemId) == null;
            try { opening = currentSession.Open(itemId, most); }
            finally { openingChest = false; }
            if (opening != null && GearFinds.WorkFindOf(itemId) == null) ShowChestOpening(opening);
            return opening;
        }

        private void ShowChestOpening(ChestOpening opening)
        {
            var chest = opening.Opened;
            foreach (var piece in opening.Gear) currentSession.FindWasShown(piece);
            notifications.AddEvent(opening.Summary(), System.DateTime.Now);

            var panel = OpenFightWindow("chest-window", opening.Count > 1 ? $"{opening.Count:N0} × {chest.DisplayName}" : chest.DisplayName, "bank");
            panel.AddToClassList("chest-window");
            var row = Div("treasure", "chest-window__row");
            panel.Add(row);
            chestStage = Div("chest-window__stage");
            row.Add(chestStage);
            var glow = Div("chest-window__glow");
            glow.style.backgroundImage = CombatPanel.Glow();
            chestStage.Add(glow);
            var picture = ContractImage(ItemImage(chest), "chest-window__closed");
            chestStage.Add(picture);

            var side = Div("treasure__side");
            row.Add(side);
            var title = Words("The lid creaks...", "journal__title");
            side.Add(title);
            var cards = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            cards.AddToClassList("chest-window__cards");
            side.Add(cards);
            foreach (var (item, count) in opening.BestFirst()) cards.Add(ChestCard(item, count));
            var buttons = Div("chest-window__buttons");
            side.Add(buttons);
            if (currentSession.CanOpen(chest.Id))
            {
                var again = new Button(() => { if (OpenFromBank(chest.Id, 1) is { } next) bank.TellOpened(next); }) { name = "chest-again", text = $"Open another ({inventory.Count(chest.Id):N0} left)" };
                again.AddToClassList("button");
                buttons.Add(again);
            }
            var good = new Button(CloseFightWindow) { name = "chest-good", text = "Good" };
            good.AddToClassList("button");
            good.AddToClassList("button--primary");
            buttons.Add(good);

            void Open()
            {
                picture.RemoveFromClassList("chest-window__closed");
                picture.AddToClassList("chest-window__open");
                chestStage.AddToClassList("chest-window__stage--open");
                title.text = "You found";
                bool special = opening.Gear.Count > 0 || opening.Finds.Any(f => WelcomeSummary.RankOf(f.item) >= 2);
                SoundEffects.PlayCue(special ? Cue.RareDrop : Cue.Claim);
                int at = 0;
                foreach (var card in cards.Children()) PopIn(card, CardEveryMs * at++);
            }

            if (!GameSettings.ScreenEffects) { Open(); return; }
            foreach (var card in cards.Children()) card.AddToClassList("pop-in");
            var stage = chestStage;
            for (int i = 0; i < 6; i++)
            {
                bool left = i % 2 == 0;
                stage.schedule.Execute(() => { stage.EnableInClassList("chest-window__stage--left", left); stage.EnableInClassList("chest-window__stage--right", !left); }).StartingIn(60 + i * 90);
            }
            stage.schedule.Execute(() =>
            {
                stage.RemoveFromClassList("chest-window__stage--left");
                stage.RemoveFromClassList("chest-window__stage--right");
                Open();
            }).StartingIn(LidOpensMs);
        }

        private VisualElement ChestCard(ItemDefinition item, long count)
        {
            var card = Div("treasure__find", "chest-card");
            if (GearLook.ClassOf((GearRarity)WelcomeSummary.RankOf(item)) is { } colour) card.AddToClassList(colour);
            var picture = ContractImage(ItemImage(item), "treasure__find-picture");
            GearPicture.Show(picture, ItemImage(item));
            card.Add(picture);
            var words = Div("chest-card__words");
            var name = Words(count > 1 ? $"{count:N0} × {item.DisplayName}" : item.DisplayName, "treasure__find-name");
            GearLook.MarkName(name, item);
            words.Add(name);
            string note = item.GearRarity != GearRarity.None ? $"{item.Rarity}. {GearLook.Effects(item)}" : item.Rarity;
            if (!string.IsNullOrEmpty(note)) words.Add(Words(note, "chest-card__note"));
            card.Add(words);
            RegisterItemTooltip(card, item);
            return card;
        }

        /// <summary>Something comes up out of nothing: small and see-through first, then a little jump to its size.</summary>
        private static void PopIn(VisualElement element, long afterMs)
        {
            if (element == null || !GameSettings.ScreenEffects) return;
            element.AddToClassList("pop-in");
            element.schedule.Execute(() => element.AddToClassList("pop-in--in")).StartingIn(40 + afterMs);
        }
    }
}
