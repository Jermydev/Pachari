using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>The Armor tab of Smithing, Leatherworking and Weaving: every set in a row of its own, its name first and then its pieces as squares.</summary>
    public partial class MainScreenController
    {
        private const string SetHead = "armor-set-head";

        private sealed class ArmorSet
        {
            public string Name, About;
            public List<SkillAction> Pieces;
        }

        private readonly Dictionary<string, string> lastArmor = new(StringComparer.Ordinal); // skill id -> the piece looked at last

        private VisualElement ArmorSetHead(ArmorSet set)
        {
            var head = Div(SetHead);
            head.tooltip = set.About;
            head.EnableInClassList("armor-set-head--locked", !set.Pieces[0].IsUnlocked(playerSkills));
            head.Add(Words(set.Name, "armor-set-head__name"));
            head.Add(Words($"Level {set.Pieces[0].RequiredLevel}", "armor-set-head__level"));
            return head;
        }

        // The piece looked at last, or the first one of the best set the player can make.
        private SkillAction ArmorToShow(List<ArmorSet> sets)
        {
            var open = sets.Where(s => !foldedCards.Contains(s.Pieces[0])).ToList();
            if (lastArmor.TryGetValue(selected.Id, out string last) && open.SelectMany(s => s.Pieces).FirstOrDefault(p => p.Id == last) is { } piece) return piece;
            return (open.LastOrDefault(s => s.Pieces[0].IsUnlocked(playerSkills)) ?? open[0]).Pieces[0];
        }

        // The sets of the first levels stand at the top, so the page goes to the one that is chosen.
        private void ShowChosenArmor() => OnceLaidOut(actionList, () =>
        {
            if (skillDetail is ScrollView scroll && selectedCraftingRecipe != null && cards.TryGetValue(selectedCraftingRecipe, out var card) && card.Root.panel != null && HasSquares)
                scroll.ScrollTo(card.Root);
        }, 60);

        /// <summary>One set in each row. Where a row has no room for the name as well, the name stands above the pieces.</summary>
        private static void LayOutArmorSets(VisualElement container, float width, float step, float height)
        {
            VisualElement head = null, last = null;
            int pieces = 0, columns = Mathf.RoundToInt(Mathf.Floor(width / step));
            foreach (var child in container.Children())
            {
                if (child.ClassListContains(SetHead)) { EndSet(); (head, pieces) = (child, 0); }
                else if (head != null && child.ClassListContains("action-card")) { SetGap(child, SquareGap); last = child; pieces++; }
            }
            EndSet();

            void EndSet()
            {
                if (head == null || last == null) return;
                bool above = pieces + 1 > columns;
                head.EnableInClassList("armor-set-head--line", above);
                if (above)
                {
                    head.style.width = Mathf.Floor(columns * step - SquareGap);
                    head.style.height = StyleKeyword.Null;
                }
                else SetSize(head, step - SquareGap, height);
                // The free places at the end of the row belong to the last piece, so the next set begins a new one.
                int free = above ? (columns - pieces % columns) % columns : columns - pieces - 1;
                SetGap(last, SquareGap + free * step);
            }

            static void SetGap(VisualElement card, float gap)
            {
                if (card.style.marginRight != gap) card.style.marginRight = gap;
            }
        }
    }
}
