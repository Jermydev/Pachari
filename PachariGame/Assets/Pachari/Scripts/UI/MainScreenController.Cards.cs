using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The "Best XP" mark on one card of a gathering page, and the line at the top that folds low cards away and shows them again.</summary>
    public partial class MainScreenController
    {
        private Label bestXpMark;
        private SkillAction openedCard; // opened on purpose, from the search or a link: it shows even when it is a low one
        private readonly HashSet<SkillAction> foldedCards = new();

        private void SetupCardMarks(VisualElement root)
        {
            bestXpMark?.RemoveFromHierarchy();
            bestXpMark = Words("★ Best XP", "best-xp");
            bestXpMark.pickingMode = PickingMode.Position; // for its own line of help; a click still reaches the card
            // While the mouse is on the mark its own help shows, not the big box of the card's item.
            void Own() { if (bestXpMark.parent != null) HideTooltipFor(bestXpMark.parent); }
            bestXpMark.RegisterCallback<PointerEnterEvent>(_ => Own());
            bestXpMark.RegisterCallback<MouseEnterEvent>(_ => Own());
            bestXpMark.RegisterCallback<PointerMoveEvent>(evt => evt.StopPropagation());
            bestXpMark.RegisterCallback<MouseMoveEvent>(evt => evt.StopPropagation());
            root.schedule.Execute(PlaceBestXp).Every(1000);
        }

        /// <summary>Puts the mark on the card that gives the most XP now. Gear, bonuses, levels and surges all move it.</summary>
        private void PlaceBestXp()
        {
            if (bestXpMark == null) return;
            var best = currentSession != null && IsShown(skillDetailHost) ? BestXp.For(currentSession, selected) : null;
            VisualElement place = null;
            if (best != null)
                place = best.CatchesFromTool ? fishingWaterTiles.FirstOrDefault(w => w.Shallows == best || w.Deep == best)?.Tile
                    : cards.TryGetValue(best, out var card) ? card.Root : null;
            if (place == null) { bestXpMark.RemoveFromHierarchy(); return; }
            string text = best.CatchesFromTool ? best.IsDeepSpot ? "★ Best XP: deep" : "★ Best XP: shallow" : "★ Best XP";
            if (bestXpMark.text != text) bestXpMark.text = text;
            string help = $"Gives you the most {selected.DisplayName} XP per hour now: {BestXp.PerHour(currentSession, best):N0}";
            if (bestXpMark.tooltip != help) bestXpMark.tooltip = help;
            if (bestXpMark.parent != place) place.Add(bestXpMark);
        }

        // ---- Low cards ----

        /// <summary>Works out which of the cards about to be shown are folded away. Call it before they are made.</summary>
        private int FoldLowCards(IEnumerable<SkillAction> shown)
        {
            foldedCards.Clear();
            if (currentSession == null) return 0;
            var low = currentSession.LowCards.Among(shown, requestLink?.Open().Select(o => o.request.item), openedCard);
            if (currentSession.LowCards.AreHidden(selected.Id)) foldedCards.UnionWith(low);
            return low.Count;
        }

        /// <summary>The line above the cards: a quiet button to fold the low ones, or how many are folded and a way back.</summary>
        private void AddLowCardsLine(int low)
        {
            if (low <= 0) return;
            string skillId = selected.Id, what = (IsCraftingSkill(selected) ? "recipe" : "card") + (low == 1 ? "" : "s");
            bool hidden = currentSession.LowCards.AreHidden(skillId);
            var line = Div("low-cards");
            var button = new Button(() =>
            {
                currentSession.LowCards.SetHidden(skillId, !hidden);
                openedCard = null;
                BuildActionCards();
                PlaceBestXp();
                // The keyboard and the controller stay on this button, and after folding it is still in view.
                var again = actionList.Q<Button>("low-cards-button");
                again?.Focus();
                if (again != null && pad?.Active == true) pad.Go(again);
                if (!hidden) again?.schedule.Execute(() => again.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(again)).StartingIn(60);
            })
            {
                name = "low-cards-button",
                text = hidden ? $"{low} low {what} hidden  ·  Show" : $"Hide {low} low {what}",
                tooltip = hidden ? "Shows them again" : $"Folds away what is {LowCards.LevelsBelow} levels or more below yours. You can show it again here.",
            };
            button.AddToClassList("low-cards__button");
            line.Add(button);
            actionList.Insert(0, line); // first, where it is seen: a level-60 miner should not have to scroll to the end to find it
        }
    }
}
