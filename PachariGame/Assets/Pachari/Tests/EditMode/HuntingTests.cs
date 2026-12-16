using System.Linq;
using NUnit.Framework;
using Pachari.Game;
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
            Assert.AreEqual(47, leatherworking.Actions.Count, "40 armour pieces, 6 twines and the Sunstone Pendant");
            Assert.AreEqual(90, leatherworking.Actions.Max(a => a.RequiredLevel));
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

        [TestCase("Arrows", "_arrowheads", 1)]
        [TestCase("Bolts", "_bolt_heads", 5)]
        public void ArrowsAndBoltsAreMadeFromSticksHeadsAndFeathers(string category, string headSuffix, int firstLevel)
        {
            var database = Database();
            int[] tiers = { firstLevel, 10, 20, 30, 40, 50, 60, 70, 80, 90, 99 };
            // The Frontier's Sunflare Arrows are a set piece with their own recipe.
            var ammo = database.Get("woodworking").Actions
                .Where(a => a.Category == category && a.Item.Id != "sunflare_arrows").OrderBy(a => a.RequiredLevel).ToList();
            var heads = database.Get("smithing").Actions.Where(a => a.Item.Id.EndsWith(headSuffix)).OrderBy(a => a.RequiredLevel).ToList();
            CollectionAssert.AreEqual(tiers, ammo.Select(a => a.RequiredLevel).ToArray());
            CollectionAssert.AreEqual(tiers, heads.Select(a => a.RequiredLevel).ToArray());
            var trees = database.Get("woodcutting").Actions;
            var sourceTrees = new System.Collections.Generic.List<string>();
            for (int i = 0; i < ammo.Count; i++)
            {
                string name = ammo[i].DisplayName;
                Assert.AreEqual("Smelting", heads[i].Category, heads[i].DisplayName);
                Assert.IsNotNull(heads[i].Item.Icon, heads[i].DisplayName);
                Assert.AreEqual(3, ammo[i].Ingredients.Count, name);
                Assert.IsTrue(ammo[i].Ingredients.Any(p => p.item.Id.EndsWith("_feather")), $"{name} uses no feather");
                Assert.IsTrue(ammo[i].Ingredients.Any(p => p.item == heads[i].Item && p.quantity == heads[i].Quantity), $"{name}: one cast makes one batch");
                var stick = ammo[i].Ingredients.Single(p => p.item.Id.EndsWith("_sticks")).item;
                var tree = trees.Single(t => t.ChanceDrops.Any(d => d.item == stick));
                Assert.LessOrEqual(tree.RequiredLevel, ammo[i].RequiredLevel, $"{name}: {stick.Id} drops too late");
                sourceTrees.Add(tree.Id);
            }
            // Eleven tiers, eleven trees.
            CollectionAssert.AreEquivalent(trees.Select(t => t.Id), sourceTrees);
        }

        [Test]
        public void EveryStickMakesAnArrowAndNoneMakesABow()
        {
            var database = Database();
            var woodworking = database.Get("woodworking").Actions;
            var dropped = database.Get("woodcutting").Actions.SelectMany(t => t.ChanceDrops).Select(d => d.item.Id).Where(id => id.EndsWith("_sticks"));
            // Sunflare Arrows included: one kind of stick each.
            var used = woodworking.Where(a => a.Category == "Arrows").Select(a => a.Ingredients.Single(p => p.item.Id.EndsWith("_sticks")).item.Id);
            CollectionAssert.AreEquivalent(dropped.ToList(), used.ToList());
            Assert.IsFalse(woodworking.Any(a => a.Category is "Bows" or "Crossbows" && a.Ingredients.Any(p => p.item.Id.EndsWith("_sticks"))));
        }

        [Test]
        public void ArrowsUseBetterFeathersAsTheyGetBetter()
        {
            var woodworking = Database().Get("woodworking");
            var arrows = woodworking.Actions.Where(a => a.Category == "Arrows").OrderBy(a => a.RequiredLevel).ToList();
            Assert.AreEqual(12, arrows.Count);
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

        [TestCase("smithing")]
        [TestCase("leatherworking")]
        public void ArmourUnlocksAsTenCompleteSetsWithAvailableMaterials(string skill)
        {
            var database = Database();
            var defence = database.Get(skill).Actions.Where(a => a.Item.EquipmentSkillId == "defence").ToList();
            // Shields go in Defence's tool slot and sit beside the armour sets, not in them.
            var shields = defence.Where(a => a.Item.EquipmentSlot == EquipmentSlot.Tool).ToList();
            foreach (var shield in shields)
            {
                Assert.AreEqual("Shields", shield.Category, shield.Id);
                Assert.LessOrEqual(shield.Item.RequiredSkillLevel, shield.RequiredLevel, shield.Id + ": wearable once it can be made");
                Assert.IsNotNull(shield.Item.Icon, shield.Id);
                Assert.IsNotEmpty(shield.Ingredients, shield.Id);
                foreach (var need in shield.Ingredients)
                    Assert.LessOrEqual(database.FindSourceAction(need.item.Id)?.RequiredLevel ?? int.MaxValue, shield.RequiredLevel, shield.Id + " needs " + need.item.Id);
            }
            var sets = defence.Except(shields).GroupBy(a => a.RequiredLevel).OrderBy(g => g.Key).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90 }, sets.Select(g => g.Key));
            int lastGuard = 0;
            foreach (var set in sets)
            {
                CollectionAssert.AreEquivalent(new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots },
                    set.Select(a => a.Item.EquipmentSlot), $"Level {set.Key}");
                int guard = set.Sum(a => a.Item.CombatGuard);
                Assert.Greater(guard, lastGuard, $"Level {set.Key}");
                lastGuard = guard;
                foreach (var recipe in set)
                {
                    Assert.AreEqual("Armor", recipe.Category, recipe.Id);
                    Assert.AreEqual(set.Key, recipe.Item.RequiredSkillLevel, recipe.Id);
                    Assert.IsNotNull(recipe.Item.Icon, recipe.Id);
                    Assert.IsNotEmpty(recipe.Ingredients, recipe.Id);
                    foreach (var need in recipe.Ingredients)
                    {
                        var source = database.FindSourceAction(need.item.Id);
                        Assert.IsNotNull(source, need.item.Id);
                        Assert.LessOrEqual(source.RequiredLevel, set.Key, recipe.Id + " needs " + need.item.Id);
                    }
                }
            }
        }

        [Test]
        public void SecondaryHidesSupplyLightArmour()
        {
            var database = Database();
            var armour = database.Get("leatherworking").Actions.Where(a => a.Category == "Armor");
            Assert.AreEqual(24, armour.SelectMany(a => a.Ingredients).Select(i => i.item.Id).Distinct().Count());
            Assert.Less(database.FindItem("bear_leather_body").CombatGuard, database.FindItem("obsidian_chestplate").CombatGuard);
        }

        [TestCase("gold_helmet")]
        [TestCase("rabbit_leather_body")]
        public void RetiredRecipesKeepTheirBankItems(string id)
        {
            var database = Database();
            Assert.IsNull(database.FindSourceAction(id));
            Assert.AreEqual("defence", database.FindItem(id).EquipmentSkillId);
            var now = System.DateTime.UtcNow;
            var session = GameSession.CreateNew(-1, "Armour", now, database);
            session.Inventory.Set(id, 1);
            var restored = GameSession.FromSave(-1, session.ToSaveData(now), database);
            Assert.AreEqual(1, restored.Inventory.Count(id));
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
