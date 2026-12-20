using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The "Best XP" mark on one card of a gathering page.</summary>
    public partial class MainScreenController
    {
        private Label bestXpMark;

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
    }
}
