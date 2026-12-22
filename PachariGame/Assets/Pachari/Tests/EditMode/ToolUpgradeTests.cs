using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Tool upgrades (permanent bonuses bought in the shop) and the health potions sold there.</summary>
    public class ToolUpgradeTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private SkillDatabase database;

        [SetUp] public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);

        private static readonly string[] LootToSpend =
        {
            "goblin_token", "bandit_token", "hobgoblin_crest", "hobgoblin_sigil", "cave_troll_hide", "marsh_wolf_pelt", "slime_core",
            "crystal_shard", "dungeon_coins", "stormglass_shard", "void_essence", "quartz", "uncut_jade", "uncut_amethyst", "uncut_topaz", "comet_koi",
        };

        [Test]
        public void EveryGatheringAndCraftingSkillHasFourToolRanksAtTheRightLevelsAndPrices()
        {
            var skills = database.Skills.Where(s => s.Group != SkillGroup.Combat && s.Id != Cauldrons.SkillId).ToList(); // Alchemy has cauldrons instead: CauldronTests
            Assert.AreEqual(11, skills.Count);
            foreach (var skill in skills)
            {
                var ranks = ToolsOf(skill.Id);
                Assert.AreEqual(new[] { 30, 50, 70, 90 }, ranks.Select(r => r.RequiredLevel).ToArray(), skill.Id);
                var most = new[] { (40_000L, 4.0), (250_000L, 10.0), (1_200_000L, 20.0), (3_000_000L, 25.0) };
                for (int i = 0; i < ranks.Count; i++)
                {
                    Assert.LessOrEqual(ranks[i].GoldCost, most[i].Item1, ranks[i].Id);
                    double hours = ranks[i].GoldCost / SkillUpgradeCatalog.EarningsPerHour(skill.Id, ranks[i].RequiredLevel);
                    Assert.LessOrEqual(hours, most[i].Item2 * 1.05, $"{ranks[i].Id}: hours of the skill's own work");
                    if (i > 0) Assert.Greater(ranks[i].GoldCost, ranks[i - 1].GoldCost * 1.2, ranks[i].Id);
                }
                foreach (var rank in ranks)
                {
                    Assert.AreEqual(new[] { (UpgradeKind.Xp, 4), (UpgradeKind.Speed, 2), (UpgradeKind.Yield, 1) }, rank.Effects);
                    bool late = rank.RequiredLevel >= 70;
                    Assert.AreEqual(late ? 3 : 2, rank.Materials.Count, $"{rank.Id}: two kinds of loot, and late something crafted");
                    foreach (var cost in rank.Materials)
                    {
                        Assert.IsNotNull(database.FindItem(cost.ItemId), $"{rank.Id} needs {cost.ItemId}");
                        if (!LootToSpend.Contains(cost.ItemId)) continue; // the crafted ones: GoodsUseTests
                        Assert.That(cost.Count, cost.ItemId == "comet_koi" ? Is.EqualTo(5) : cost.ItemId == "hobgoblin_sigil" ? Is.EqualTo(1) : Is.InRange(10, 60), $"{rank.Id} {cost.ItemId}");
                    }
                }
            }
            Assert.IsEmpty(ToolsOf("melee"), "combat skills have no tool ranks");
        }

        private System.Collections.Generic.List<ToolUpgrade> ToolsOf(string skillId) =>
            ToolUpgrades.ForSkill(database, skillId).Where(u => u.Id.StartsWith("tools.")).ToList();

        [Test]
        public void TheUpgradesGiveAPurposeToEveryListedMonsterMaterialAndGem()
        {
            var crafted = database.Skills.Where(s => s.Group == SkillGroup.Crafting).SelectMany(s => s.Actions).Where(a => a?.Item != null).Select(a => a.Item.Id).ToHashSet();
            var used = ToolUpgrades.All(database).SelectMany(u => u.Materials).Select(c => c.ItemId).Where(id => !crafted.Contains(id) && id != "coal").ToHashSet(); // coal is for the fire under the cauldrons
            foreach (string id in LootToSpend) CollectionAssert.Contains(used, id, $"{id} should be used by an upgrade");
            // Beside crafted goods nothing outside that list, and none of them is an ingredient anywhere (they would stop being sell-only).
            CollectionAssert.IsSubsetOf(used, LootToSpend);
            var ingredients = database.Skills.SelectMany(s => s.Actions).Where(a => a != null).SelectMany(a => a.Ingredients).Select(i => i.item.Id).ToHashSet();
            foreach (string id in used.Where(id => id != "quartz" && !id.StartsWith("uncut_"))) Assert.IsFalse(ingredients.Contains(id), $"{id} is a recipe ingredient");
        }

        private GameSession Rich(string skillId, int level, long gold)
        {
            var session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).WithoutPetLuck();
            session.Skills.SetXp(skillId, XpTable.XpForLevel(level));
            session.AddTestGold(gold);
            foreach (var cost in ToolUpgrades.All(database).SelectMany(u => u.Materials)) session.Inventory.Set(cost.ItemId, 5000);
            return session;
        }

        [Test]
        public void BuyingTakesGoldAndMaterialsAndAddsTheBonusForever()
        {
            var session = Rich("mining", 30, 100_000);
            var first = ToolsOf("mining")[0];
            long before = session.Gold;
            int xp0 = session.ExtraXpBonusPercent("mining"), speed0 = session.ExtraActionSpeedBonusPercent("mining"), yield0 = session.ExtraYieldBonusPercent("mining");
            Assert.IsTrue(session.BuyToolUpgrade(first.Id));
            Assert.AreEqual(before - 40_000, session.Gold);
            foreach (var cost in first.Materials) Assert.AreEqual(5000 - cost.Count, session.Inventory.Count(cost.ItemId));
            Assert.AreEqual(xp0 + 4, session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(speed0 + 2, session.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(yield0 + 1, session.ExtraYieldBonusPercent("mining"));
            Assert.AreEqual(session.Tools.XpBonusFor("woodcutting"), 0, "only that skill");
            CollectionAssert.Contains(session.SpeedBonusSources("mining"), "tool upgrades");
            Assert.IsFalse(session.BuyToolUpgrade(first.Id), "a rank can't be bought twice");

            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(xp0 + 4, loaded.ExtraXpBonusPercent("mining"), "kept through a save");
            Assert.AreEqual(1, loaded.Tools.RankOf("mining"));
        }

        [Test]
        public void ARankNeedsItsLevelGoldMaterialsAndThePreviousRank()
        {
            var ranks = ToolsOf("smithing");
            var tooLow = Rich("smithing", 29, 10_000_000);
            Assert.IsFalse(tooLow.BuyToolUpgrade(ranks[0].Id));
            CollectionAssert.Contains(tooLow.Tools.WhatIsMissing(ranks[0], 29, tooLow.Gold, tooLow.Inventory, database), "Smithing level 30");

            var poor = Rich("smithing", 99, ranks[0].GoldCost - 1);
            Assert.IsFalse(poor.BuyToolUpgrade(ranks[0].Id));
            Assert.AreEqual(ranks[0].GoldCost - 1, poor.Gold, "a failed purchase changes nothing");
            CollectionAssert.Contains(poor.Tools.WhatIsMissing(ranks[0], 99, poor.Gold, poor.Inventory, database), "1 more gold");

            var noLoot = Rich("smithing", 99, 10_000_000);
            var first = ranks[0].Materials[0];
            noLoot.Inventory.Set(first.ItemId, first.Count - 1);
            Assert.IsFalse(noLoot.BuyToolUpgrade(ranks[0].Id));
            StringAssert.StartsWith("1 more ", noLoot.Tools.WhatIsMissing(ranks[0], 99, noLoot.Gold, noLoot.Inventory, database).Single());

            var skipper = Rich("smithing", 99, 10_000_000);
            Assert.IsFalse(skipper.BuyToolUpgrade(ranks[1].Id), "rank 2 needs rank 1 first");
            Assert.IsTrue(skipper.BuyToolUpgrade(ranks[0].Id));
            Assert.IsTrue(skipper.BuyToolUpgrade(ranks[1].Id));
            Assert.AreEqual(8, skipper.Tools.XpBonusFor("smithing"));
            Assert.AreEqual("up.smithing.speed.1", skipper.Tools.NextFor(database, "smithing").Id, "the first one not owned, tools or not");
        }

        [Test]
        public void OldSavesWithoutUpgradesLoadWithNone()
        {
            var data = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.toolUpgradeIds = null; // a save from before the field existed
            data.toolUpgradeIds = new System.Collections.Generic.List<string> { "tools.mining.9" }; // and an id this build doesn't know
            var loaded = GameSession.FromSave(0, data, database);
            Assert.AreEqual(0, loaded.Tools.RankOf("mining"));
        }

        [Test]
        public void TheShopSellsFourHealthPotionsAtTwoAndAHalfTimesTheirValue()
        {
            var offers = ShopCatalog.GetOffers(database).Where(o => o.Category == ShopCatalog.PotionsCategory).ToList();
            CollectionAssert.AreEqual(new[] { "tiny_health_potion", "small_health_potion", "medium_health_potion", "large_health_potion" },
                offers.Select(o => o.Item.Id).ToArray());
            foreach (var offer in offers)
                Assert.That(offer.GoldCost / (double)offer.UnitsPerPurchase, Is.EqualTo(offer.Item.BaseValue * 2.5).Within(0.6), offer.Item.Id);
            var session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).WithoutPetLuck();
            session.AddTestGold(1000);
            Assert.IsTrue(session.BuyShopOffer("small_health_potion", 1, database));
            Assert.AreEqual(ShopCatalog.PotionPackSize, session.Inventory.Count("small_health_potion"));
        }
    }
}
