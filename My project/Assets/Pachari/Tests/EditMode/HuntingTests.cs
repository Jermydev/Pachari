using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Hunting's multi-item drops, Leatherworking's armour and the feathered arrows.</summary>
    public class HuntingTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly string[] Birds = { "chicken", "duck", "turkey", "goose", "hawk", "owl", "eagle", "griffin", "phoenix", "thunderbird" };

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void BothSkillsExistWithActionsUpToTheTopTiers()
        {
            var database = Database();
            var hunting = database.Get("hunting");
            var leatherworking = database.Get("leatherworking");
            Assert.IsNotNull(hunting, "Hunting missing: run Pachari/Create Default Skills");
            Assert.IsNotNull(leatherworking, "Leatherworking missing: run Pachari/Create Default Skills");
            Assert.AreEqual(SkillGroup.Gathering, hunting.Group);
            Assert.AreEqual(SkillGroup.Crafting, leatherworking.Group);
            Assert.AreEqual(25, hunting.Actions.Count);
            Assert.AreEqual(95, hunting.Actions.Max(a => a.RequiredLevel));
            Assert.AreEqual(106, leatherworking.Actions.Count, "100 armour pieces and 6 twines");
            Assert.AreEqual(98, leatherworking.Actions.Max(a => a.RequiredLevel));
            Assert.AreEqual(99, XpTable.MaxLevel, "both skills cap at 99 like every other skill");
        }

        [Test]
        public void EveryHuntGivesItsOwnLeatherAndMeatAndBirdsGiveFeathers()
        {
            var hunting = Database().Get("hunting");
            var leathers = hunting.Actions.Select(a => a.Item.Id).ToList();
            CollectionAssert.AllItemsAreUnique(leathers);
            foreach (var hunt in hunting.Actions)
            {
                string animal = hunt.Id.Substring("hunting.".Length);
                Assert.AreEqual($"{animal}_leather", hunt.Item.Id, hunt.DisplayName);
                Assert.IsTrue(hunt.Byproducts.Any(d => d.item != null && d.item.Id.StartsWith("raw_")), $"{hunt.DisplayName} drops no meat");
                bool feather = hunt.Byproducts.Any(d => d.item != null && d.item.Id == $"{animal}_feather" && d.quantity > 0);
                Assert.AreEqual(Birds.Contains(animal), feather, $"{hunt.DisplayName}: feathers only from birds");
            }
            var meats = hunting.Actions.Select(a => a.Byproducts.First(d => d.item.Id.StartsWith("raw_")).item.Id).ToList();
            CollectionAssert.AllItemsAreUnique(meats);
        }

        [Test]
        public void DropsAreKnownToTheDatabaseAndHaveIcons()
        {
            var database = Database();
            foreach (var hunt in database.Get("hunting").Actions)
                foreach (var drop in hunt.Byproducts)
                {
                    Assert.AreEqual(drop.item, database.FindItem(drop.item.Id), drop.item.Id);
                    Assert.AreEqual(hunt, database.FindSourceAction(drop.item.Id), drop.item.Id);
                    Assert.IsNotNull(drop.item.Icon, $"{drop.item.DisplayName} has no icon");
                }
        }

        [Test]
        public void ArrowsUseBetterFeathersAsTheyGetBetter()
        {
            var woodworking = Database().Get("woodworking");
            var arrows = woodworking.Actions.Where(a => a.Category == "Arrows").OrderBy(a => a.RequiredLevel).ToList();
            Assert.AreEqual(15, arrows.Count);
            int lastBird = -1;
            foreach (var arrow in arrows)
            {
                var feather = arrow.Ingredients.Select(i => i.item).FirstOrDefault(i => i != null && i.Id.EndsWith("_feather"));
                Assert.IsNotNull(feather, $"{arrow.DisplayName} uses no feather");
                int bird = System.Array.IndexOf(Birds, feather.Id.Replace("_feather", ""));
                Assert.GreaterOrEqual(bird, lastBird, $"{arrow.DisplayName} uses a worse feather than the arrow before it");
                lastBird = bird;
            }
            Assert.AreEqual("thunderbird_feather", arrows.Last().Ingredients.Last().item.Id);
            Assert.AreEqual(Birds.Length - 1, lastBird);
        }

        [Test]
        public void EveryLeatherMakesLighterArmourThanSmithedArmour()
        {
            var database = Database();
            var leatherworking = database.Get("leatherworking");
            foreach (var leather in database.Get("hunting").Actions.Select(a => a.Item))
            {
                var made = leatherworking.Actions.Where(a => a.Ingredients.Any(i => i.item == leather)).ToList();
                Assert.AreEqual(4, made.Count, $"{leather.DisplayName} should make a hood, body, chaps and boots");
                foreach (var piece in made)
                {
                    Assert.IsTrue(piece.Item.Fits("defence", piece.Item.EquipmentSlot), piece.DisplayName);
                    Assert.Greater(piece.Item.CombatGuard, 0, piece.DisplayName);
                    Assert.LessOrEqual(piece.Item.RequiredSkillLevel, 99, piece.DisplayName);
                }
            }
            // Bear leather (body at level 53) guards less than silver plate (level 50).
            var silverChest = database.FindItem("silver_chestplate");
            var bearBody = database.FindItem("bear_leather_body");
            Assert.IsNotNull(silverChest); Assert.IsNotNull(bearBody);
            Assert.Less(bearBody.CombatGuard, silverChest.CombatGuard, "leather is light armour");
        }

        [Test]
        public void ByproductsAreAddedWithTheItemAndNeedTheirOwnBankSlots()
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            skill.EditorInit("hunting", "Hunting", SkillGroup.Gathering, "");
            var leather = Item("chicken_leather"); var meat = Item("raw_chicken"); var feather = Item("chicken_feather");
            var hunt = ScriptableObject.CreateInstance<SkillAction>();
            hunt.EditorInit("hunting.chicken", "Hunt Chicken", skill, 1, 3f, 5, leather);
            hunt.EditorSetByproducts(new[] { new RecipeIngredient(meat, 1), new RecipeIngredient(feather, 3) });
            try
            {
                var inventory = new Inventory(3);
                var runner = new ActionRunner(new PlayerSkills(), inventory);
                Assert.IsTrue(runner.TryStart(hunt));
                runner.Tick(6.01);
                Assert.AreEqual(2, inventory.Count("chicken_leather"));
                Assert.AreEqual(2, inventory.Count("raw_chicken"));
                Assert.AreEqual(6, inventory.Count("chicken_feather"));

                // Two free slots are not enough for three new items.
                var small = new Inventory(3);
                small.Add("stone", 1);
                Assert.IsFalse(new ActionRunner(new PlayerSkills(), small).TryStart(hunt));
            }
            finally
            {
                Object.DestroyImmediate(hunt); Object.DestroyImmediate(skill);
                Object.DestroyImmediate(leather); Object.DestroyImmediate(meat); Object.DestroyImmediate(feather);
            }
        }

        private static ItemDefinition Item(string id)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.EditorInit(id, id, 1);
            return item;
        }
    }
}
