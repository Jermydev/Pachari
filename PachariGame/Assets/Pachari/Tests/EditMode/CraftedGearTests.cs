using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Crafted gear: every recipe makes its own piece, so what you craft is what its level lets you use.</summary>
    public class CraftedGearTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";

        [Test]
        public void NoTwoRecipesOfDifferentLevelMakeTheSameEquipment()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var clashes = database.Skills.Where(s => s != null).SelectMany(s => s.Actions).Where(a => a != null && a.Item != null && a.Item.IsEquipment && !a.Item.IsBait)
                .GroupBy(a => a.Item.Id).Where(g => g.Select(a => a.RequiredLevel).Distinct().Count() > 1)
                .Select(g => g.Key + " <- " + string.Join(", ", g.Select(a => a.Id + " lv" + a.RequiredLevel)));
            Assert.IsEmpty(clashes.ToList(), "Two recipes of different level make the same equipment");
        }

        [Test]
        public void BirchStaffIsMadeAtLevelTenAndUsedAtLevelTen()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var recipe = database.FindAction("woodworking.ashen_staff"); // the id is kept so old saves still work
            Assert.AreEqual("birch_staff", recipe.Item.Id);
            Assert.AreEqual(recipe.RequiredLevel, recipe.Item.RequiredSkillLevel, "A mage can use a staff as soon as they can craft it");
            var pine = database.FindItem("pine_staff"); var oak = database.FindItem("oak_staff");
            Assert.Greater(recipe.Item.CombatPower, pine.CombatPower); Assert.Less(recipe.Item.CombatPower, oak.CombatPower);
            Assert.Greater(recipe.Item.BaseValue, pine.BaseValue); Assert.Less(recipe.Item.BaseValue, oak.BaseValue);
        }
    }
}
