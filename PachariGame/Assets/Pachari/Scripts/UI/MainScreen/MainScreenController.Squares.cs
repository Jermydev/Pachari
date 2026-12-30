using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The small cards. On a computer every recipe is a box of its own that says all about it: its picture and name, the level it requires, XP and time,
    /// what it is made of with how much of that is there, and in the corner how many are in the bank. The panel beside them shows the chosen one large.
    /// What is gathered and hunted has no box, it stands on the ground of its page (GatherCard).
    /// With "Show everything" and on the phone the cards are as large as their words.
    /// </summary>
    public partial class MainScreenController
    {
        private const string SquaresClass = "actions--squares", SmallCard = "action-card--small", RecipeBox = "action-card--recipe";
        private const float RecipeWidth = 336f, PieceWidth = 262f, SquareGap = 12f, RecipeHeight = 116f, PieceHeight = 136f;
        private const int MostInARow = 4;

        private bool AllCardsLarge => phoneLayout || GameSettings.ShowEverything;
        private bool HasSquares => !AllCardsLarge && (IsGatherPage(selected) || IsCraftingSkill(selected) && !actionList.ClassListContains("armor-recipes"));
        private bool HasRecipes => HasSquares && !HasGatherCard;
        private static bool IsSmall(VisualElement card) => card.ClassListContains(SmallCard);

        // For the cards that were just made.
        private void MarkSquares()
        {
            foreach (var child in actionList.Children())
            {
                if (!child.ClassListContains("action-card")) continue;
                child.EnableInClassList(SmallCard, HasGatherCard);
                child.EnableInClassList(RecipeBox, HasRecipes);
            }
        }

        /// <summary>How many boxes stand in a row, and how wide each is with the gap after it. Larger letters need larger boxes. The four pieces of a set stand beside each other.</summary>
        private static (int columns, float step) RecipeColumns(float width, bool sets)
        {
            int columns = Mathf.Clamp(Mathf.FloorToInt(width / ((sets ? PieceWidth : RecipeWidth) * (1f + LettersLarger * .6f) + SquareGap)), 1, MostInARow);
            if (sets && columns == 3) columns = 2;
            return (columns, Mathf.Floor(width / columns - 1.5f)); // whole pixels: without a little room the last box of a row could wrap
        }

        // 0 with the usual letters, 0.4 at 140%.
        private static float LettersLarger => GameSettings.TextPercent / 100f - 1f;

        private void LayOutSquares(VisualElement container, float width)
        {
            if (HasGatherCard) { LayOutRidges(container, width); return; }
            if (container.style.height != StyleKeyword.Null) container.style.height = StyleKeyword.Null; // a ridge says its own
            bool sets = container.Q(className: SetHead) != null;
            var (_, step) = RecipeColumns(width, sets);
            float height = Mathf.Ceil((sets ? PieceHeight : RecipeHeight) * (1f + LettersLarger * .8f));
            LayOutArmorSets(container, width, step, height);
            foreach (var child in container.Children())
                if (child.ClassListContains("action-card")) SetSize(child, step - SquareGap, height);
        }

        private static void SetSize(VisualElement card, float width, float height)
        {
            if (card.style.width != width) card.style.width = width;
            if (card.style.height != height) card.style.height = height;
        }

        /// <summary>The corner of a square: the chest of the bank and the number. In full it stands on the item card.</summary>
        private VisualElement BankCorner(out Label count)
        {
            var corner = Div("action-card__corner");
            corner.pickingMode = PickingMode.Ignore;
            corner.Add(BankSymbol());
            corner.Add(count = Words("", "action-card__corner-count"));
            return corner;
        }

        private void RefreshSquare(ActionCard card, bool unlocked, bool missing)
        {
            string name = IsSmall(card.Root) && !unlocked ? $"Level {card.Action.RequiredLevel}" : card.FullName;
            if (card.Name.text != name) card.Name.text = name;
            card.Root.EnableInClassList("action-card--missing", unlocked && missing);
            if (card.CornerCount == null) return;
            string count = unlocked && card.Action.Item != null ? BankView.ShortCount(inventory.Count(card.Action.Item.Id)) : "";
            if (card.CornerCount.text != count) card.CornerCount.text = count;
            ElementDisplay.SetDisplay(card.CornerCount.parent, count.Length > 0);
        }

        /// <summary>What a square leaves out, for its item card.</summary>
        private IEnumerable<(string name, string value)> SquareNotes(VisualElement anchor)
        {
            if (!IsSmall(anchor) && !anchor.ClassListContains(RecipeBox) || runner == null) yield break;
            foreach (var (action, card) in cards)
            {
                if (card.Root != anchor) continue;
                bool unlocked = action.IsUnlocked(playerSkills);
                yield return unlocked ? ("Level", action.RequiredLevel.ToString()) : ("Requires", $"{action.Skill.DisplayName} level {action.RequiredLevel}");
                if (unlocked && !runner.HasTool(action)) yield return ("Needs", ToolNeeded(action));
                yield return ("XP", $"{runner.ExperienceFor(action):N0}");
                yield return ("Time", TimeText(action, runner.DurationFor(action)));
                if (action.Quantity > 1) yield return ("Makes", action.Quantity.ToString());
                if (action.Item != null && action.Item.HasSkillBuff) yield return ("Meal bonus", BuffText(action.Item));
                string uses = string.Join(", ", action.Ingredients.Where(i => i.item != null && !i.burns).Select(i => $"{i.quantity} × {i.DisplayName} (you have {database.Count(inventory, i):N0})"));
                if (uses.Length > 0) yield return ("Uses", uses);
                string burns = string.Join(", ", action.Ingredients.Where(i => i.item != null && i.burns).Select(i => $"{i.quantity} {i.DisplayName} (you have {database.Count(inventory, i):N0})"));
                if (burns.Length > 0) yield return ("Burns", burns);
                string gives = string.Join(", ", action.Byproducts.Where(d => d.item != null).Select(d => $"{Math.Max(1, d.quantity)} × {d.item.DisplayName}"));
                if (gives.Length > 0) yield return ("Also gives", gives);
                string finds = string.Join(", ", action.ChanceDrops.Where(d => d.item != null).Select(d => $"{d.chancePercent:0.#}% {FindAmount(d.Minimum, d.Maximum)}{d.item.DisplayName}"));
                if (finds.Length > 0) yield return ("Sometimes finds", finds);
            }
        }

        // "2–4 ", or nothing when it is always one.
        private static string FindAmount(int least, int most) => least != most ? $"{least}–{most} " : least == 1 ? "" : $"{least} ";
    }
}
