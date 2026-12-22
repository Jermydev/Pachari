using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    public class HealthPotionTests
    {
        private const string HealthPotions = "Health Potions";

        private static SkillDefinition LoadAlchemy()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase missing: run Pachari/Create Default Skills");
            database.ClearIndex();
            var alchemy = database.Get("alchemy");
            Assert.IsNotNull(alchemy, "Alchemy skill missing");
            return alchemy;
        }

        [Test]
        public void BatchBrewingUsesThreeHerbsForTwoPotions()
        {
            var recipes = LoadAlchemy().Actions.Where(a => a.Category == "Batch Brewing").OrderBy(a => a.RequiredLevel).ToList();
            CollectionAssert.AreEqual(new[] { 30, 40, 50, 61, 71, 82, 95 }, recipes.Select(a => a.RequiredLevel).ToArray());
            foreach (var recipe in recipes)
            {
                Assert.AreEqual(2, recipe.Quantity);
                Assert.Greater(recipe.Item.HealingAmount, 0);
                Assert.AreEqual(3, recipe.Ingredients.Where(i => !Pachari.Game.GameSession.IsBrewSupply(i.item.Id)).Sum(i => i.quantity));
                Assert.IsTrue(recipe.Ingredients.All(i => i.item != null));
            }
        }

        [Test]
        public void HealthPotionsHaveTheirOwnCategoryAndGrowWithAlchemy()
        {
            var potions = LoadAlchemy().Actions.Where(a => a != null && a.Category == HealthPotions)
                .OrderBy(a => a.RequiredLevel).ToList();
            Assert.AreEqual(1, potions[0].RequiredLevel, "the smallest potion can be brewed at level 1");
            StringAssert.StartsWith("Tiny", potions[0].Item.DisplayName);
            for (int i = 1; i < potions.Count; i++)
            {
                var (lower, higher) = (potions[i - 1], potions[i]);
                Assert.Greater(higher.RequiredLevel, lower.RequiredLevel, higher.DisplayName);
                Assert.Greater(higher.Item.HealingAmount, lower.Item.HealingAmount, $"{higher.Item.DisplayName} heals more");
                Assert.Greater(higher.Item.BaseValue, lower.Item.BaseValue, $"{higher.Item.DisplayName} is worth more");
                Assert.GreaterOrEqual(higher.Xp, lower.Xp, $"{higher.DisplayName} gives at least as much XP");
            }
            foreach (var potion in potions)
            {
                Assert.Greater(potion.Item.HealingAmount, 0, potion.Item.DisplayName);
                Assert.IsNotEmpty(potion.Ingredients, $"{potion.DisplayName} needs herbs");
                foreach (var ingredient in potion.Ingredients) Assert.IsNotNull(ingredient.item, potion.DisplayName);
                Assert.IsNotNull(potion.Item.Icon, $"{potion.Item.DisplayName} has an icon");
                Assert.AreEqual(128, potion.Item.Icon.width, $"{potion.Item.DisplayName} icon size");
            }

            var actions = LoadAlchemy().Actions.Where(a => a != null).ToList();
            Assert.That(actions.Count(a => a.Category == HealthPotions), Is.GreaterThanOrEqualTo(8), "a ladder of health potions");
            Assert.That(actions.Any(a => a.Category != HealthPotions), "the other potions sit in a separate category");
            foreach (var action in actions.Where(a => a.Category == HealthPotions))
                StringAssert.EndsWith("health_potion", action.Item.Id, $"{action.DisplayName} is filed under Health Potions");
        }
    }
}
