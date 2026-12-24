using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Small faults a reader found on the pages: a click that did something else than it said, and things of the profile before.</summary>
    public class PageFaultTests : PageTests
    {
        private static void Click(VisualElement element)
        {
            using var click = NavigationSubmitEvent.GetPooled();
            click.target = element;
            element.SendEvent(click);
        }

        private SkillAction Looked => (SkillAction)Get("selectedCraftingRecipe");
        private void Look(SkillAction recipe) =>
            Call("OpenRecipe", new SearchEntry { Group = SearchGroup.Recipes, Id = recipe.Id, Name = recipe.DisplayName, Extra = recipe.Skill.Id });

        [Test]
        public void ALinkOpensItsRecipeWhileAnotherOneIsMade()
        {
            var session = Play(99, true);
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting))
            {
                var recipes = skill.Actions.Where(a => a != null).ToList();
                Assert.IsTrue(session.Runner.TryStart(recipes[0]), recipes[0].Id);
                foreach (var recipe in new[] { recipes[1], recipes[recipes.Count / 2], recipes[^1] })
                {
                    Look(recipe);
                    Assert.AreEqual(recipe.Id, Looked.Id);
                }
                Call("Select", skill);
                Assert.AreEqual(recipes[0].Id, Looked.Id, "opened in the usual way the page shows what is made");
            }
        }

        [Test]
        public void ANewLevelLeavesThePlayerAtTheRecipeTheyLookAt()
        {
            var session = Play(10, true);
            var skill = database.Get("smithing");
            var open = skill.Actions.Where(a => a != null && a.IsUnlocked(session.Skills)).ToList();
            Call("Select", skill);
            Assert.IsTrue(session.Runner.TryStart(open[0]));
            Call("SelectCraftingRecipe", open[^1]);
            int next = skill.Actions.Where(a => a != null && a.RequiredLevel > 10).Min(a => a.RequiredLevel);
            session.Skills.AddXp("smithing", XpTable.XpForLevel(next) - session.Skills.GetXp("smithing"));
            Assert.AreEqual(next, session.Skills.GetLevel("smithing"));
            Assert.AreEqual(open[^1].Id, Looked.Id);
        }

        [Test]
        public void TheSwitchForButtonSoundsSaysWhatItIs()
        {
            bool before = SoundEffects.UiMuted;
            try
            {
                SoundEffects.UiMuted = false;
                Call("OnPachariLocaleChanged"); // writes every word of the settings again
                var button = root.Q<Button>("ui-button");
                string on = button.text;
                void Press() { using var click = ClickEvent.GetPooled(); click.target = button; button.SendEvent(click); }
                Press();
                Assert.IsTrue(SoundEffects.UiMuted);
                Assert.AreNotEqual(on, button.text);
                Assert.IsTrue(button.ClassListContains("sound-panel__toggle--off"));
                Press();
                Assert.AreEqual(on, button.text);
                Assert.IsFalse(button.ClassListContains("sound-panel__toggle--off"));
            }
            finally { SoundEffects.UiMuted = before; }
        }
    }
}
