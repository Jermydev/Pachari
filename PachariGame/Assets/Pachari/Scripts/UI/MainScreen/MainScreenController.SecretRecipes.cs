using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The secret recipes tab of the journal, and the news when one is found.</summary>
    public partial class MainScreenController
    {
        private void OnSecretRecipe(SkillAction action)
        {
            // The message of its level goal has named it already.
            if (SecretRecipes.Find(action.Id)?.Source != SecretSource.Level) TellAboutSecretRecipe(action);
            if (selected == action.Skill && IsCraftingSkill(selected)) BuildCraftingRecipeList();
            OnJournalChanged();
        }

        private void TellAboutSecretRecipe(SkillAction action)
        {
            notifications.AddEvent($"Secret recipe found: {action.Item.DisplayName}", DateTime.Now);
            if (diggingTreasure) return; // the chest window says it
            ShowContentToast(action.Item.Icon, "You found a secret recipe", $"{action.Item.DisplayName}, {action.Skill.DisplayName} level {action.RequiredLevel}", () => ShowJournal(JournalTab.Recipes));
            SoundEffects.PlayCue(Cue.Page);
        }

        private void DrawRecipesTab()
        {
            var secrets = currentSession.Secrets;
            journalBody.Add(Words($"{secrets.KnownCount} of {SecretRecipes.All.Count} found. A recipe you have found is in its skill, under Secret.", "journal__text"));
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "secret-recipes" };
            scroll.AddToClassList("secrets");
            journalBody.Add(scroll);
            var grid = Div("secrets__grid");
            scroll.Add(grid);
            foreach (var recipe in SecretRecipes.All)
            {
                var action = database.FindAction(recipe.Id);
                if (action?.Item == null) continue;
                bool known = secrets.Knows(recipe.Id);
                var card = new Button(() =>
                {
                    if (!known) return;
                    CloseFightWindow();
                    OpenRecipe(new SearchEntry { Group = SearchGroup.Recipes, Id = action.Id, Name = action.DisplayName, Extra = action.Skill.Id });
                }) { name = recipe.Id };
                card.AddToClassList("records-row");
                card.AddToClassList("secrets__card");
                card.EnableInClassList("secrets__card--hidden", !known);
                card.Add(known ? ContractImage(action.Item.Icon, "secrets__picture") : UnknownPicture("secrets__picture"));
                var words = Div("secrets__words");
                words.Add(known ? Words(action.Item.DisplayName, "secrets__name") : Words(Finds.Unknown, "secrets__name", "unknown-name"));
                words.Add(Words(known ? $"{(phoneLayout ? "" : "Requires ")}{action.Skill.DisplayName} level {action.RequiredLevel}" : recipe.Hint, "secrets__text"));
                card.Add(words);
                if (known) RegisterItemTooltip(card, action.Item);
                grid.Add(card);
            }
        }
    }
}
