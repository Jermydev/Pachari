using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Opening a chest from a dungeon or the sea. On a computer it stands there from the front, its lid swings open, and what was in it comes out toward the
    /// player (<see cref="ChestOpeningView"/>). On a phone the chest shakes, it begins to glow, and what was in it comes out as cards in the
    /// colour of their rarity; it keeps its own picture: the open one with the shovel belongs to
    /// a treasure that was dug up (the journal). Geodes and hollow logs open like a chest on a computer; on a phone they keep their one line in the bank.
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
            bool shows = GearFinds.WorkFindOf(itemId) == null || !phoneLayout && ChestPictures.HasOwn(itemId);
            openingChest = shows;
            try { opening = currentSession.Open(itemId, most); }
            finally { openingChest = false; }
            if (opening != null && shows) ShowChestOpening(opening);
            return opening;
        }

        private void ShowChestOpening(ChestOpening opening)
        {
            var chest = opening.Opened;
            foreach (var piece in opening.Gear) currentSession.FindWasShown(piece);
            notifications.AddEvent(opening.Summary(), System.DateTime.Now);
            if (!phoneLayout) { PlayChestOpening(opening); return; }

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

        /// <summary>The chest that opens, and over it the window "You got this" with a line for each find. "Open another" does the same again, only quicker.</summary>
        private void PlayChestOpening(ChestOpening opening)
        {
            var chest = opening.Opened;
            bool again = IsChestWindowOpen && chestStage is ChestOpeningView;
            if (!again)
            {
                // No window yet: the chest stands on the dark ground before the page. A click beside everything closes it.
                OpenFightWindow("chest-window", "", "bank").RemoveFromHierarchy();
                fightWindow.AddToClassList("chest-shade");
                var made = new ChestOpeningView();
                made.RegisterCallback<ClickEvent>(e =>
                {
                    // A button says itself what it does: the click on "Open another" comes here after the next chest has begun, and would end it at once.
                    if (e.target is Button) return;
                    if (made.IsPlaying) made.Finish();
                    else if (e.target == made && made.Rested > .6f) CloseFightWindow();
                });
                chestStage = made;
                fightWindow.Add(made);
            }
            var view = (ChestOpeningView)chestStage;
            var pictures = ChestPictures.Of(chest);

            var window = Div("chest-got");
            window.Add(Words("You got this", "chest-got__title"));
            var from = Div("chest-got__from");
            // While its kind has no picture that opens, its own one stands beside its name.
            if (!pictures.IsOwn) from.Add(ContractImage(ItemImage(chest), "chest-got__chest"));
            from.Add(Words((opening.Count > 1 ? $"{opening.Count:N0} × " : "") + chest.DisplayName + (opening.Gold > 0 ? $"  ·  {opening.Gold:N0} gold" : ""), "chest-got__name"));
            window.Add(from);
            var finds = opening.BestFirst();
            window.EnableInClassList("chest-got--many", finds.Count > 3);
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("chest-got__finds");
            window.Add(list);
            var lines = finds.Select(f => ChestLine(list, f.item, f.count)).ToList();
            var buttons = Div("chest-got__buttons");
            window.Add(buttons);
            Button Add(string name, string text, System.Action pressed)
            {
                // The first press while it still plays only shows everything.
                var button = new Button(() => { if (view.IsPlaying) view.Finish(); else pressed(); }) { name = name, text = text };
                button.AddToClassList("button");
                buttons.Add(button);
                return button;
            }
            Button more = currentSession.CanOpen(chest.Id)
                ? Add("chest-again", $"Open another ({inventory.Count(chest.Id):N0} left)", () => { if (OpenFromBank(chest.Id, 1) is { } next) bank.TellOpened(next); }) : null;
            Add("chest-good", "Good", CloseFightWindow).AddToClassList("button--primary");

            bool special = opening.Gear.Count > 0 || lines.Any(l => l.Rank >= 2);
            view.LidOpens = special ? null : () => SoundEffects.PlayCue(Cue.Claim);
            view.BestIsSeen = special ? () => SoundEffects.PlayCue(Cue.RareDrop) : null;
            bool hadMore = again && fightWindow.panel?.focusController?.focusedElement is Button { name: "chest-again" };
            view.Show(pictures, window, buttons, lines, again);
            if (!GameSettings.ScreenEffects) SoundEffects.PlayCue(special ? Cue.RareDrop : Cue.Claim);
            // Whoever opens one after the other stays on that button.
            if (!hadMore || more == null) return;
            more.Focus();
            if (pad?.Active == true) pad.Go(more);
        }

        private ChestOpeningView.Line ChestLine(VisualElement list, ItemDefinition item, long count)
        {
            int rank = WelcomeSummary.RankOf(item);
            var line = Div("chest-got__find");
            if (GearLook.ClassOf((GearRarity)rank) is { } colour) line.AddToClassList(colour);
            var slot = Div("chest-got__slot");
            var picture = ContractImage(ItemImage(item), "chest-got__picture");
            GearPicture.Show(picture, ItemImage(item));
            slot.Add(picture);
            line.Add(slot);
            var words = Div("chest-got__words");
            var name = Words(count > 1 ? $"{count:N0} × {item.DisplayName}" : item.DisplayName, "chest-got__item");
            GearLook.MarkName(name, item);
            words.Add(name);
            string note = item.GearRarity != GearRarity.None ? $"{item.Rarity}. {GearLook.Effects(item)}" : item.Rarity;
            if (!string.IsNullOrEmpty(note)) words.Add(Words(note, "chest-got__note"));
            line.Add(words);
            RegisterItemTooltip(line, item);
            list.Add(line);
            return new ChestOpeningView.Line { Picture = ItemImage(item), Rank = rank, Slot = slot, Words = words };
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
