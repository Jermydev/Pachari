using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// "Get more Coal": the gathering begins at once, and as long as it runs the page of that skill has a button back to the
    /// recipe it is for.
    /// </summary>
    public partial class MainScreenController
    {
        private Button backToRecipe;
        private (SkillAction work, SkillAction recipe) gatheredFor;

        /// <summary>Starts gathering what a recipe lacks, when only one place gives it. False when there is a choice to make, or the work can not start.</summary>
        private bool GatherFor(ItemDefinition item, SkillAction recipe)
        {
            if (ItemRoutes.OnlyWork(currentSession, database, item) is not { } work || !runner.TryStart(work)) return false;
            gatheredFor = (work, recipe);
            OpenFound(NextSteps.RecipeLink(work));
            ShowNotice($"You gather {item.DisplayName} now. The button at the top goes back to {recipe.DisplayName}");
            return true;
        }

        private void RefreshBackToRecipe()
        {
            if (backToRecipe?.panel == null) // also after the screen was built anew
            {
                if (equipmentToggle?.parent is not { } bar) return;
                backToRecipe = new Button(() => { if (gatheredFor.recipe is { } recipe) OpenFound(NextSteps.RecipeLink(recipe)); }) { name = "back-to-recipe" };
                backToRecipe.AddToClassList("button");
                backToRecipe.AddToClassList("button--primary");
                backToRecipe.AddToClassList("equipment-toggle");
                bar.Insert(bar.IndexOf(equipmentToggle), backToRecipe);
            }
            // Other work, or another player's profile: the recipe is not what this is for any more.
            if (gatheredFor.work != null && runner?.Current != gatheredFor.work) gatheredFor = default;
            bool shown = gatheredFor.work != null && selected == gatheredFor.work.Skill;
            SetDisplay(backToRecipe, shown);
            if (shown) backToRecipe.text = $"Back to {(gatheredFor.recipe.Item != null ? gatheredFor.recipe.Item.DisplayName : gatheredFor.recipe.DisplayName)}";
        }
    }
}
