using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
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
            Assert.AreEqual(45, leatherworking.Actions.Count(a => !a.MakesSpecialGear), "44 armour pieces and the Sunstone Pendant");
            Assert.AreEqual(99, leatherworking.Actions.Max(a => a.RequiredLevel));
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
            int[] tiers = { firstLevel, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };
            // The Frontier's Sunflare Arrows are a set piece with their own recipe.
            var ammo = database.Get("woodworking").Actions
                .Where(a => a.Category == category && a.Item.Id != "sunflare_arrows").OrderBy(a => a.RequiredLevel).ToList();
            var heads = database.Get("smithing").Actions.Where(a => a.Item.Id.EndsWith(headSuffix)).OrderBy(a => a.RequiredLevel).ToList();
            CollectionAssert.AreEqual(tiers, ammo.Select(a => a.RequiredLevel).ToArray());
            CollectionAssert.AreEqual(headSuffix.EndsWith("arrowheads")
                ? new[] { 1, 6, 21, 28, 36, 43, 58, 66, 81, 91, 96 }
                : new[] { 4, 8, 23, 30, 38, 45, 60, 68, 83, 93, 98 }, heads.Select(a => a.RequiredLevel).ToArray());
            var trees = database.Get("woodcutting").Actions;
            var sourceTrees = new System.Collections.Generic.List<string>();
            for (int i = 0; i < ammo.Count; i++)
            {
                string name = ammo[i].DisplayName;
                Assert.AreEqual(headSuffix.EndsWith("arrowheads") ? "Arrowheads" : "Bolt Heads", heads[i].Category, heads[i].DisplayName);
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
        public void ArmourUnlocksAsElevenCompleteSetsWithAvailableMaterials(string skill)
        {
            var database = Database();
            var defence = database.Get(skill).Actions.Where(a => a.Item.EquipmentSkillId == "defence").ToList();
            // Shields go in Defence's tool slot and sit beside the armour sets, not in them.
            var shields = defence.Where(a => a.Item.EquipmentSlot == EquipmentSlot.Tool).ToList();
            var forged = shields.Where(a => a.Category != "Relics").ToList();
            if (skill == "smithing") Assert.AreEqual(2, shields.Count - forged.Count);
            foreach (var shield in forged)
            {
                Assert.AreEqual("Shields", shield.Category, shield.Id);
                Assert.LessOrEqual(shield.Item.RequiredSkillLevel, shield.RequiredLevel, shield.Id + ": wearable once it can be made");
                Assert.IsNotNull(shield.Item.Icon, shield.Id);
                Assert.IsNotEmpty(shield.Ingredients, shield.Id);
                foreach (var need in shield.Ingredients)
                    Assert.LessOrEqual(database.FindSourceAction(need.item.Id)?.RequiredLevel ?? int.MaxValue, shield.RequiredLevel, shield.Id + " needs " + need.item.Id);
            }
            if (skill == "smithing") Assert.AreEqual(10, forged.Count);
            var sets = defence.Except(shields).GroupBy(a => a.Item.RequiredSkillLevel).OrderBy(g => g.Key).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 }, sets.Select(g => g.Key));
            int lastGuard = 0;
            foreach (var set in sets)
            {
                CollectionAssert.AreEquivalent(new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots },
                    set.Select(a => a.Item.EquipmentSlot), $"Level {set.Key}");
                if (skill == "smithing")
                    CollectionAssert.AreEqual(new[] { EquipmentSlot.Boots, EquipmentSlot.Helmet, EquipmentSlot.Legs, EquipmentSlot.Chest },
                        set.OrderBy(a => a.RequiredLevel).Select(a => a.Item.EquipmentSlot).ToArray());
                if (skill == "leatherworking")
                    Assert.AreEqual(4, set.Select(a => a.RequiredLevel).Distinct().Count(), "Four separate leather unlocks");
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
                        Assert.LessOrEqual(source.RequiredLevel, recipe.RequiredLevel, recipe.Id + " needs " + need.item.Id);
                    }
                }
            }
        }

        [Test]
        public void WorldheartIsMinedSmeltedAndForgedIntoTheBestArmour()
        {
            var database = Database();
            var mine = database.FindSourceAction("worldheart_ore");
            Assert.AreEqual("mining", mine.Skill.Id);
            Assert.AreEqual(95, mine.RequiredLevel);
            foreach (var item in database.AllItems.Where(i => i.Id.StartsWith("worldheart_")))
            {
                int expected = item.Id switch {
                    "worldheart_helmet" or "worldheart_arrowheads" => 96,
                    "worldheart_leggings" or "worldheart_sword" or "worldheart_greatsword" => 97,
                    "worldheart_bolt_heads" or "worldheart_shield" => 98,
                    "worldheart_chestplate" => 99, _ => 95 };
                Assert.AreEqual(expected, database.FindSourceAction(item.Id).RequiredLevel, item.Id);
                if (item.IsEquipment) Assert.AreEqual(95, item.RequiredSkillLevel, item.Id);
            }
            foreach (string piece in new[] { "helmet", "chestplate", "leggings", "boots" })
            {
                var armour = database.FindItem("worldheart_" + piece);
                Assert.AreEqual("worldheart_bar", database.FindSourceAction(armour.Id).Ingredients.Single().item.Id);
                Assert.Greater(armour.CombatGuard, database.FindItem("aetherite_" + piece).CombatGuard);
                Assert.AreEqual(ShownNames.Metal, SmithingArmourSet.ForPiece(armour.Id).Name);
            }
            CollectionAssert.IsEmpty(database.AllItems.Where(i => i.Id.Contains("starforged")).Select(i => i.Id));
            foreach (string id in new[] { "worldheart_sword", "worldheart_arrowheads", "worldheart_bolt_heads",
                         "starwood_bow", "starwood_crossbow", "starwood_spear", "starwood_staff" })
                Assert.IsTrue(database.FindSourceAction(id).Ingredients.Any(i => i.item.Id == "worldheart_bar"), id);
            foreach (var weapon in database.AllItems.Where(i => i.IsEquipment && i.Id.StartsWith("starwood_")))
            {
                Assert.AreEqual(95, weapon.RequiredSkillLevel, weapon.Id);
                Assert.AreEqual(95, database.FindSourceAction(weapon.Id).RequiredLevel, weapon.Id);
            }
        }

        [Test]
        public void StarforgedGearInOldSavesBecomesWorldheart()
        {
            var database = Database();
            var now = System.DateTime.UtcNow;
            var save = GameSession.CreateNew(-1, "Star", now, database).ToSaveData(now);
            save.skills.Add(new SkillXpEntry { id = "melee", xp = XpTable.XpForLevel(99) });
            save.skills.Add(new SkillXpEntry { id = "smithing", xp = XpTable.XpForLevel(99) });
            save.items.Add(new ItemCountEntry { id = "starforged_sword", count = 2 });
            save.items.Add(new ItemCountEntry { id = "starforged_arrows", count = 50 });
            save.items.Add(new ItemCountEntry { id = "starforged_bar", count = 9 });
            save.pendingCombatLoot.Add(new ItemCountEntry { id = "starforged_bar", count = 3 });
            save.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "starforged_sword" });
            save.currentActionId = "smithing.starforged_bar";
            var restored = GameSession.FromSave(-1, save, database);
            Assert.AreEqual("worldheart_sword", restored.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(2, restored.Inventory.Count("worldheart_sword"));
            Assert.AreEqual(50, restored.Inventory.Count("worldheart_arrows"));
            Assert.AreEqual(9, restored.Inventory.Count("worldheart_bar"));
            Assert.AreEqual(3, restored.ToSaveData(now).pendingCombatLoot.Single(e => e.id == "worldheart_bar").count);
            Assert.AreEqual(save.gold, restored.Gold);
        }

        [Test]
        public void SecondaryHidesSupplyLightArmour()
        {
            var database = Database();
            var armour = database.Get("leatherworking").Actions.Where(a => a.Category == "Armor");
            Assert.AreEqual(25, armour.SelectMany(a => a.Ingredients).Select(i => i.item.Id).Distinct().Count());
            Assert.Less(database.FindItem("bear_leather_body").CombatGuard, database.FindItem("obsidian_chestplate").CombatGuard);
        }

        [TestCase("gold_helmet")]
        [TestCase("rabbit_leather_body")]
        [TestCase("defence_chest_kit")]
        public void RetiredArmourIsSoldFromTheBankAndWhenWorn(string id)
        {
            var database = Database();
            Assert.IsNull(database.FindItem(id));
            Assert.Greater(RetiredItems.ValueOf(id), 0);
            var now = System.DateTime.UtcNow;
            var save = GameSession.CreateNew(-1, "Armour", now, database).ToSaveData(now);
            save.items.Add(new ItemCountEntry { id = id, count = 2 });
            save.equipment.Add(new EquipmentEntry { skillId = "defence", slot = EquipmentSlot.Chest, itemId = id });
            var restored = GameSession.FromSave(-1, save, database);
            Assert.AreEqual(3 * RetiredItems.ValueOf(id), restored.Gold);
            Assert.AreEqual(0, restored.Inventory.Count(id));
            Assert.IsFalse(restored.Equipment.All.Any(e => e.itemId == id));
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
