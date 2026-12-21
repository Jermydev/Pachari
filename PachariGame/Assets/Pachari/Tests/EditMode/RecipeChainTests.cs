using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A recipe that is open can be made: whatever it needs from its own skill can be made there by then.</summary>
    public class RecipeChainTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void NoRecipeNeedsSomethingItsOwnSkillMakesOnlyLater()
        {
            foreach (var skill in Database.Skills.Where(s => s != null))
            {
                var made = skill.Actions.Where(a => a?.Item != null).GroupBy(a => a.Item).ToDictionary(g => g.Key, g => g.Min(a => a.RequiredLevel));
                var late = skill.Actions.Where(a => a != null).SelectMany(a => a.Ingredients
                    .Where(i => i.item != null && made.TryGetValue(i.item, out int level) && level > a.RequiredLevel)
                    .Select(i => $"{a.Id} is level {a.RequiredLevel} and needs {i.item.DisplayName}, level {made[i.item]}"));
                Assert.IsEmpty(late, string.Join("\n", late));
            }
        }

        [TestCase("cooking.forgefire_pie", "cooked_bass")]
        [TestCase("cooking.fletchers_pasty", "cooked_salmon")]
        [TestCase("cooking.moonpetal_roast", "cooked_pike")]
        [TestCase("cooking.wayfarers_stew", "cooked_tuna")]
        public void AHeartyMealTakesTheBestFishOfItsLevelAndCostsAboutWhatItDid(string recipe, string fishId)
        {
            var database = Database;
            var action = database.FindAction(recipe);
            var fish = action.Ingredients.Single(i => i.item.Id.StartsWith("cooked_"));
            Assert.AreEqual(fishId, fish.item.Id);
            var next = database.Get("cooking").Actions.Where(a => a?.Item != null && a.Item.Id.StartsWith("cooked_") && a.RequiredLevel > action.RequiredLevel).OrderBy(a => a.RequiredLevel).First().Item;
            Assert.That((double)fish.item.BaseValue * fish.quantity / next.BaseValue, Is.InRange(.8, 1.4), "two of the smaller fish are worth about as much as the one it took before");
        }
    }
}
