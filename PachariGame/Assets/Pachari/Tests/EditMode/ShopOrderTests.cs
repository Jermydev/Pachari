using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>What the player can buy now stands first on every shop tab.</summary>
    public class ShopOrderTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Shop order", DateTime.UtcNow, database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private ShopTab Tab(string key) => ShopTabs.Find(database, key);

        private void CheckEveryTab(string who)
        {
            foreach (var tab in ShopTabs.All(database))
            {
                var parts = ShopOrder.Parts(session, database, tab);
                int rows = tab.Gear.Count + tab.Seeds.Count + tab.Upgrades.Count;
                Assert.AreEqual(rows > 0, parts.Count > 0, $"{who}, {tab.Name}: nothing is lost");
                var ranks = ShopOrder.Upgrades(session, tab.Upgrades).Select(u => ShopOrder.RankOf(session, u)).ToList();
                CollectionAssert.IsOrdered(ranks, $"{who}, {tab.Name}: upgrades");
                foreach (var offers in new[] { tab.Gear, tab.Seeds, tab.Potions })
                {
                    var sorted = ShopOrder.Offers(session, database, offers);
                    CollectionAssert.AreEquivalent(offers, sorted, $"{who}, {tab.Name}");
                    CollectionAssert.IsOrdered(sorted.Select(o => ShopOrder.RankOf(session, database, o)).ToList(), $"{who}, {tab.Name}: offers");
                }
                if (!ShopOrder.HasSomethingNow(session, database, tab)) continue;
                bool first = parts[0] switch
                {
                    ShopPartKind.Gear => tab.Gear.Any(o => ShopOrder.RankOf(session, database, o) == ShopRank.Now),
                    ShopPartKind.Seeds => tab.Seeds.Any(o => ShopOrder.RankOf(session, database, o) == ShopRank.Now),
                    ShopPartKind.Upgrades => tab.Upgrades.Any(u => !u.IsBankSpace && ShopOrder.RankOf(session, u) == ShopRank.Now),
                    _ => tab.Upgrades.Any(u => u.IsBankSpace && ShopOrder.RankOf(session, u) == ShopRank.Now),
                };
                Assert.IsTrue(first, $"{who}, {tab.Name}: the first part has something to buy");
            }
        }

        [Test]
        public void WhatCanBeBoughtNowIsFirstOnEveryTabForANewAndForARichPlayer()
        {
            session.AddTestGold(100);
            CheckEveryTab("new player");
            foreach (var skill in database.Skills) Level(skill.Id, 45);
            session.AddTestGold(60_000);
            session.BuyToolUpgrade("tools.woodcutting.1");
            CheckEveryTab("level 45");
        }

        [Test]
        public void BankSpaceForLaterDoesNotOpenATab()
        {
            session.AddTestGold(5_000);
            var parts = ShopOrder.Parts(session, database, Tab("woodcutting"));
            Assert.AreEqual(ShopPartKind.BankSpace, parts.Last());
            Assert.AreEqual(1, ShopOrder.Upgrades(session, Tab("woodcutting").Upgrades)[0].RequiredLevel, "the nearest upgrade is on top");
            Level("woodcutting", 20);
            session.AddTestGold(7_500 - session.Gold);
            Assert.AreEqual(ShopRank.Now, ShopOrder.RankOf(session, Tab("woodcutting").Upgrades.First(u => u.IsBankSpace)), "it can be bought at level 20");
        }

        [Test]
        public void ThingsBoughtGoToTheEnd()
        {
            session.AddTestGold(100_000);
            var first = ShopOrder.Upgrades(session, Tab("mining").Upgrades)[0];
            Assert.IsTrue(session.BuyToolUpgrade(first.Id));
            Assert.AreEqual(first, ShopOrder.Upgrades(session, Tab("mining").Upgrades).Last());
        }

        [Test]
        public void TheBestCropAFarmerCanPlantIsTheFirstSeed()
        {
            session.AddTestGold(1_000_000);
            var seeds = Tab("farming").Seeds;
            foreach (int level in new[] { 1, 40, 95 })
            {
                Level("farming", level);
                int best = seeds.Select(o => ShopOrder.LevelOf(database, o)).Where(l => l <= level).Max();
                Assert.AreEqual(best, ShopOrder.LevelOf(database, ShopOrder.Offers(session, database, seeds)[0]), $"level {level}");
            }
        }

        [Test]
        public void TheShopOpensOnTheSkillYouComeFromOrWhereSomethingCanBeBought()
        {
            Assert.AreEqual("fishing", ShopOrder.FirstTab(session, database, "fishing"));
            session.AddTestGold(5_001);
            var tab = Tab(ShopOrder.FirstTab(session, database, null));
            Assert.IsTrue(ShopOrder.HasSomethingNow(session, database, tab), tab.Name);
        }
    }
}
