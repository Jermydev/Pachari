using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A recipe opens when its materials can be had: no other skill is more than a few levels behind.</summary>
    public class RecipeStageTests
    {
        private const int MostLevelsAhead = 5;

        /// <summary>Recipes that may ask for something of a much later level, with the reason. Empty now.</summary>
        private static readonly Dictionary<string, string> Wanted = new();

        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        /// <summary>The lowest level at which gathering or making gives each item for sure, and the skill. Lucky finds do not count.</summary>
        private static Dictionary<ItemDefinition, (int level, SkillDefinition skill)> Sources(SkillDatabase database)
        {
            var sources = new Dictionary<ItemDefinition, (int level, SkillDefinition skill)>();
            void Note(ItemDefinition item, int level, SkillDefinition skill)
            {
                if (item != null && (!sources.TryGetValue(item, out var known) || level < known.level)) sources[item] = (level, skill);
            }
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    if (!action.CatchesFromTool) Note(action.Item, action.RequiredLevel, skill);
                    foreach (var extra in action.Byproducts) Note(extra.item, action.RequiredLevel, skill);
                    foreach (var fish in action.RodTables.SelectMany(t => t.catches)) Note(fish.item, action.RequiredLevel, skill);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) Note(crop.ProduceItem, crop.RequiredLevel, skill);
            }
            return sources;
        }

        [Test]
        public void NoRecipeOpensLongBeforeWhatItNeedsFromAnotherSkill()
        {
            var database = Database;
            var sources = Sources(database);
            var early = new List<string>();
            var used = new HashSet<string>();
            foreach (var skill in database.Skills.Where(s => s != null && s.Group == SkillGroup.Crafting))
                foreach (var action in skill.Actions.Where(a => a != null))
                    foreach (var need in action.Ingredients.Where(i => i.item != null && !i.IsAnyFish))
                    {
                        if (!sources.TryGetValue(need.item, out var source) || source.skill == skill || source.level <= action.RequiredLevel + MostLevelsAhead) continue;
                        used.Add(action.Id);
                        if (!Wanted.ContainsKey(action.Id)) early.Add($"{action.Id} opens at {action.RequiredLevel} and needs {need.item.DisplayName}: {source.skill.DisplayName} {source.level}");
                    }
            Assert.IsEmpty(early, string.Join("\n", early));
            CollectionAssert.IsSubsetOf(Wanted.Keys, used, "an exception that is not needed any more");
        }

        [Test]
        public void TheMoonpetalElixirIsMadeOfHerbsOfItsStage()
        {
            var database = Database;
            var recipe = database.FindAction("alchemy.moonbrew");
            CollectionAssert.AreEquivalent(new[] { ("chamomile", 2), ("thyme", 1), ("water_bucket", 1), ("small_empty_bottle", 1) }, recipe.Ingredients.Select(i => (i.item.Id, i.quantity)));
            Assert.AreEqual("moonpetal_elixir", recipe.Item.Id);
        }
    }
}
