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
    }
}
