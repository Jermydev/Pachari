using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The shop has one tab per skill with its gear and upgrades; what belongs to no skill has its own tab.</summary>
    public class ShopTabTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [Test]
        public void EveryOfferAndEveryUpgradeIsOnExactlyOneTab()
        {
            var tabs = ShopTabs.All(database);
            Assert.AreEqual(tabs.Count, tabs.Select(t => t.Key).Distinct().Count(), "tab keys are unique");
            foreach (var offer in ShopCatalog.GetOffers(database).Where(o => o?.Item != null))
                Assert.AreEqual(1, tabs.Sum(t => t.Offers.Count(o => o.Item == offer.Item && o.SkillId == offer.SkillId)), $"offer {offer.Item.Id} in {offer.Category}");
            foreach (var upgrade in ToolUpgrades.All(database))
                Assert.AreEqual(1, tabs.Count(t => t.Upgrades.Any(u => u.Id == upgrade.Id)), upgrade.Id);
        }

        [Test]
        public void ASkillsGearSeedsAndUpgradesAreOnItsOwnTab()
        {
            foreach (var tab in ShopTabs.All(database).Where(t => t.IsSkill))
            {
                foreach (var offer in tab.Gear.Concat(tab.Seeds)) Assert.AreEqual(tab.Key, offer.SkillId, offer.Item.Id);
                foreach (var upgrade in tab.Upgrades) Assert.AreEqual(tab.Key, upgrade.SkillId, upgrade.Id);
                Assert.IsTrue(tab.Gear.All(o => !o.IsSeed) && tab.Seeds.All(o => o.IsSeed));
            }
            Assert.IsTrue(ShopTabs.Find(database, "woodcutting").Gear.Any(), "woodcutting gear");
            Assert.IsTrue(ShopTabs.Find(database, "woodcutting").Upgrades.Any(u => u.Id.StartsWith("tools.woodcutting.")), "the axe upgrades");
            CollectionAssert.AreEquivalent(new[] { "melee", "ranged", "magic" },
                ShopTabs.All(database).Where(t => t.Skill is { Group: SkillGroup.Combat } && t.Gear.Count > 0).Select(t => t.Key).ToArray(), "combat gear is on Melee, Ranged and Magic");
            Assert.IsTrue(ShopTabs.Find(database, "farming").Seeds.Count > 0 && ShopTabs.Find(database, "farming").Gear.All(o => !o.IsSeed));
            Assert.AreEqual(0, ShopTabs.Find(database, "defence").Gear.Count, "defence has upgrades only");
        }

        [Test]
        public void TabsFollowTheSkillGroupsAndTheOnesWithoutASkillComeLast()
        {
            var tabs = ShopTabs.All(database);
            var skills = tabs.Where(t => t.IsSkill).ToList();
            CollectionAssert.AreEqual(skills.Select(t => (int)t.Skill.Group).OrderBy(g => g).ToArray(), skills.Select(t => (int)t.Skill.Group).ToArray());
            Assert.AreEqual(skills.Count, tabs.Take(skills.Count).Count(t => t.IsSkill), "skill tabs come first");
            CollectionAssert.AreEqual(new[] { ShopTabs.EverythingKey, ShopTabs.PotionsKey, ShopTabs.BankSpaceKey, ShopTabs.OutfitsKey },
                tabs.Skip(skills.Count).Select(t => t.Key).ToArray());
            Assert.IsTrue(ShopTabs.Find(database, ShopTabs.PotionsKey).Potions.Count > 0);
        }

        [Test]
        public void EveryLinkIntoTheShopLandsOnAnExistingTab()
        {
            var session = GameSession.CreateNew(0, "Shop", DateTime.UtcNow, database);
            var search = new EverythingSearch(session, database);
            foreach (var entry in search.All.Where(e => e.Group == SearchGroup.Shop))
            {
                string key = entry.Extra == "upgrade" ? ShopTabs.KeyFor(ToolUpgrades.Find(database, entry.Id)) : entry.Extra;
                var tab = ShopTabs.Find(database, key);
                Assert.IsNotNull(tab, $"{entry.Name} links to '{entry.Extra}'");
                if (entry.Extra == "upgrade") Assert.IsTrue(tab.Upgrades.Any(u => u.Id == entry.Id), entry.Name);
                else if (tab.Kind is ShopTabKind.Skill or ShopTabKind.Potions) Assert.IsTrue(tab.Offers.Any(o => o.Item.Id == entry.Id), entry.Name);
            }
            foreach (var use in GoldUses.For(session, database).Where(u => u.Link != null && u.Link.Group == SearchGroup.Shop))
                Assert.IsNotNull(ShopTabs.Find(database, use.Link.Extra), use.Title);
            Assert.IsNotNull(ShopTabs.Find(database, ShopCatalog.PotionsCategory), "the potion link");
        }
    }
}
