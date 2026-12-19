using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    public class ItemCatalogTests
    {
        private static SkillDatabase LoadDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase missing: run Pachari/Create Default Skills");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void SkillTabsIncludeOutputsAndEquipmentHasACompleteIndex()
        {
            var db = LoadDatabase();
            var tabs = ItemCatalog.Build(db);
            CollectionAssert.AreEquivalent(db.AllItems.Where(i => i.IsEquipment),
                tabs.Single(c => c.Key == ItemCatalog.EquipmentKey).Items);
            foreach (var skill in db.Skills.Where(sk => !ItemCatalog.CombatSkillIds.Contains(sk.Id)))
            {
                var items = tabs.Single(c => c.Key == skill.Id).Items.ToList();
                Assert.IsTrue(items.All(i => skill.Actions.Any(a => a.Item == i ||
                    a.Byproducts.Any(b => b.item == i) || a.ChanceDrops.Any(d => d.item == i) ||
                    a.RodTables.Any(t => t.catches.Any(c => c.item == i))) || skill.Crops.Any(c => c.ProduceItem == i)));
                Assert.AreEqual(items.Count, items.Distinct().Count());
                foreach (var action in skill.Actions)
                {
                    var drops = action.ChanceDrops.Where(d => d.chancePercent > 0).Select(d => d.item)
                        .Concat(action.RodTables.SelectMany(t => t.catches).Select(c => c.item));
                    foreach (var item in drops.Where(i => i != null)) Assert.Contains(item, items);
                }
            }
        }

        [Test]
        public void EveryItemAppearsInTheCatalogue()
        {
            var database = LoadDatabase();
            var shown = new HashSet<ItemDefinition>(ItemCatalog.Build(database).SelectMany(c => c.Items));
            foreach (var item in database.AllItems)
                Assert.IsTrue(shown.Contains(item), $"{item.DisplayName} is missing from the item catalogue");
            var drops = database.CombatAreas.SelectMany(a => a.Enemies).SelectMany(e => e.Drops)
                .Concat(database.Dungeons.SelectMany(d => d.ChestDrops)).Where(d => d?.Item != null).Select(d => d.Item);
            foreach (var item in drops)
                Assert.IsTrue(shown.Contains(item), $"{item.DisplayName} (a combat drop) is missing from the item catalogue");
        }

        [Test]
        public void CatalogueHasCombatAndShopTabsButNoSeparateCombatSkills()
        {
            var categories = ItemCatalog.Build(LoadDatabase());
            var keys = categories.Select(c => c.Key).ToList();
            Assert.Contains(ItemCatalog.CombatKey, keys);
            Assert.Contains(ItemCatalog.ShopKey, keys);
            foreach (var id in ItemCatalog.CombatSkillIds) CollectionAssert.DoesNotContain(keys, id);
            var shop = categories.First(c => c.Key == ItemCatalog.ShopKey);
            Assert.AreEqual(ShopCatalog.GetOffers(LoadDatabase()).Count, shop.Count, "every shop offer is listed");
        }

        [Test]
        public void EveryItemHasADescriptionAndStats()
        {
            var database = LoadDatabase();
            foreach (var item in ItemCatalog.Build(database).SelectMany(c => c.Items).Distinct())
            {
                Assert.IsNotEmpty(ItemCatalog.Describe(item, database), item.DisplayName);
                Assert.IsNotEmpty(ItemCatalog.Stats(item), item.DisplayName);
            }
        }

        [Test]
        public void ProvenanceShowsSkillProductionRecipeUsesAndAllRequestedSections()
        {
            var database = LoadDatabase();
            var recipe = database.Skills.Where(skill => skill != null).SelectMany(skill => skill.Actions)
                .FirstOrDefault(action => action?.Item != null && action.Ingredients.Any(ingredient => ingredient.item != null));
            Assert.IsNotNull(recipe, "Test data should contain at least one recipe with an item input and output.");

            var outputSections = ItemCatalog.GetProvenance(recipe.Item, database);
            CollectionAssert.AreEqual(new[] { "Skill origin", "Combat drops", "Produced by skills", "Permanent upgrades", "Crafted from this" },
                outputSections.Take(5).Select(section => section.Title).ToArray());
            StringAssert.Contains(recipe.Skill.DisplayName, outputSections.Single(section => section.Title == "Produced by skills").Lines[0]);

            var ingredient = recipe.Ingredients.First(value => value.item != null).item;
            StringAssert.Contains(recipe.Item.DisplayName,
                string.Join("\n", ItemCatalog.GetProvenance(ingredient, database).Single(section => section.Title == "Crafted from this").Lines));

            var combatDrop = database.CombatAreas.SelectMany(area => area.Enemies).Where(enemy => enemy != null)
                .SelectMany(enemy => enemy.Drops.Where(drop => drop?.Item != null).Select(drop => (enemy, drop)))
                .FirstOrDefault();
            Assert.IsNotNull(combatDrop.drop, "Test data should include a regular combat drop.");
            StringAssert.Contains(combatDrop.enemy.DisplayName,
                string.Join("\n", ItemCatalog.GetProvenance(combatDrop.drop.Item, database).Single(section => section.Title == "Combat drops").Lines));
            StringAssert.Contains("Skill mastery bonuses unlock at level milestones",
                ItemCatalog.GetProvenance(ingredient, database).Single(section => section.Title == "Permanent upgrades").Lines[0]);
        }
    }
}
