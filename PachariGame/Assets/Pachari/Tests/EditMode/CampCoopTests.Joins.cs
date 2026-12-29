using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Where the feature groups meet: counters kept in one place, raids, trades and the town feeding them, and the lock.</summary>
    public partial class CampCoopTests
    {
        private static GameSession Fresh() => GameSession.CreateNew(0, "Joins", DateTime.UtcNow, Database()).WithoutPetLuck();
        private static GameSession Reopen(GameSession session) => GameSession.FromSave(0, Copy(session), Database());
        private static SaveData Copy(GameSession session) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));

        [Test]
        public void ActionsAreCountedInOnePlaceAndReadInBoth()
        {
            var session = Fresh();
            Assert.IsTrue(session.Runner.TryStart(Database().Get("woodcutting").Actions.First(a => a.RequiredLevel <= 1)));
            session.Runner.Tick(30);
            long done = session.Statistics.ForSkill("woodcutting").ActionsCompleted;
            Assert.Greater(done, 0);
            Assert.AreEqual(done, session.Stats.Get(GameStats.Actions));
            Assert.AreEqual(done, session.Stats.Get(GameStats.ActionsIn("woodcutting")));
            // Saving and opening again, also twice, adds nothing.
            session.Runner.Stop();
            var again = Reopen(Reopen(session));
            Assert.AreEqual(done, again.Stats.Get(GameStats.Actions));
            Assert.AreEqual(done, again.Stats.Get(GameStats.ActionsIn("woodcutting")));
        }

        [Test]
        public void SavedCountersNeverGoDownWhenTheRecordsKnowLess()
        {
            var data = Copy(Fresh());
            data.statistics.skills.Add(new SkillStatisticsData { skillId = "mining", actionsCompleted = 40 });
            data.statistics.skills.Add(new SkillStatisticsData { skillId = "melee", actionsCompleted = 7 });
            data.gameStats.Clear();
            data.gameStats.Add(new ItemCountEntry { id = GameStats.Actions, count = 1000 });
            data.gameStats.Add(new ItemCountEntry { id = GameStats.ActionsIn("mining"), count = 25 });
            data.gameStats.Add(new ItemCountEntry { id = GameStats.Kills, count = 500 });
            var session = GameSession.FromSave(0, data, Database());
            Assert.AreEqual(1000, session.Stats.Get(GameStats.Actions));
            Assert.AreEqual(40, session.Stats.Get(GameStats.ActionsIn("mining")), "the records know more");
            Assert.AreEqual(500, session.Stats.Get(GameStats.Kills));
            // New work comes on top.
            Assert.IsTrue(session.Runner.TryStart(Database().Get("mining").Actions.First(a => a.RequiredLevel <= 1)));
            session.Runner.Tick(60);
            long fresh = session.Statistics.ForSkill("mining").ActionsCompleted - 40;
            Assert.Greater(fresh, 0);
            session.Runner.Stop();
            foreach (var s in new[] { session, Reopen(session) })
            {
                Assert.AreEqual(1000 + fresh, s.Stats.Get(GameStats.Actions));
                Assert.AreEqual(500, s.Stats.Get(GameStats.Kills));
            }
        }

        [Test]
        public void EveryHarvestCountsForThePet()
        {
            var session = Fresh();
            var start = DateTime.UtcNow;
            double hours = session.Farming.GetCrop("wheat").GrowthHours;
            double Chance(int rounds) => Companions.ChanceFor(session.Skills.GetLevel("farming"),
                rounds * hours * 3600.0 * Companions.FarmingWorkMultiplier / Math.Max(1, session.Farming.UnlockedPlotCount));
            double dice = (Chance(1) + Chance(20)) / 2;
            session.Companions = new Companions(session.Skills, () => dice);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", start));
            session.Farming.HarvestAll(start.AddHours(hours * 1.01));
            Assert.AreEqual(0, session.Companions.FoundCount, "one round is not enough for this roll");
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", start));
            session.Farming.HarvestAll(start.AddHours(hours * 20.01));
            Assert.AreEqual(1, session.Companions.FoundCount, "20 times as long on the plot is");
        }

        [Test]
        public void TownLevelsAreCountedAlsoTheOnesFromBefore()
        {
            var session = Fresh();
            Assert.AreEqual(0, session.Stats.Get(GameStats.TownUpgrades));
            session.Town.SetLevel("library", 2);
            Assert.AreEqual(2, session.Stats.Get(GameStats.TownUpgrades));
            session.Town.SetLevel("library", 1); // only the test buttons can do this
            session.Town.SetLevel("library", 2);
            Assert.AreEqual(2, session.Stats.Get(GameStats.TownUpgrades));
            var data = Copy(session);
            data.gameStats.Clear(); // a town from before the counter
            var old = GameSession.FromSave(0, data, Database());
            Assert.AreEqual(2, old.Stats.Get(GameStats.TownUpgrades));
            Assert.AreEqual(2, Reopen(old).Stats.Get(GameStats.TownUpgrades));
            old.Achievements.Check();
            Assert.IsTrue(old.Achievements.IsEarned("town_1"));
        }

        [Test]
        public void ALockedItemIsNotDonatedOrGivenAsSupplies()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 1, host, guest);
            var boss = RaidCatalog.Find(guest.Raids.Board.boss);
            string supply = boss.Supplies[0].ItemId;
            guest.Session.Inventory.Add(supply, 5);
            long had = guest.Has(supply);
            guest.Session.Inventory.Marks.SetLocked(supply, true);
            Assert.IsFalse(guest.Raids.Give(boss, supply, 5));
            StringAssert.Contains("locked", guest.Told.Last());
            Assert.AreEqual(had, guest.Has(supply));

            TownConditionTests.Opened(guest.Session);
            var needs = guest.Session.Town.NextNeeds("blacksmith");
            int need = needs.ToList().FindIndex(n => !n.IsGold);
            string goods = needs[need].ItemId;
            guest.Session.Inventory.Add(goods, 5);
            had = guest.Has(goods);
            guest.Session.Inventory.Marks.SetLocked(goods, true);
            Assert.AreEqual(0, guest.Session.DonateToTown("blacksmith", need, 5));
            Assert.AreEqual(had, guest.Has(goods));
            guest.Session.Inventory.Marks.SetLocked(goods, false);
            Assert.AreEqual(5, guest.Session.DonateToTown("blacksmith", need, 5));
        }

        [Test]
        public void ARaidIsCountedOnceForEachFight()
        {
            var (net, host, guest) = StartedRaid(45);
            Assert.AreEqual(1, guest.Session.Stats.Get(GameStats.RaidsJoined));
            Pass(net, 900, host, guest);
            Assert.AreEqual(1, guest.Session.Stats.Get(GameStats.RaidsJoined));
            Assert.AreEqual(1, guest.Session.Stats.Get(GameStats.RaidsWon));
            Assert.AreEqual(1, host.Session.Stats.Get(GameStats.RaidsWon));
        }

        [Test]
        public void ATradeIsCountedForBothAndWhatArrivesIsFound()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            a.Session.Inventory.AddSilently(Quartz, 3);
            CollectionAssert.DoesNotContain(b.Session.Statistics.FoundItemIds, Quartz);
            StartTrade(net, a, b);
            Assert.IsTrue(a.Sync.SetItem(Quartz, 3));
            net.Deliver();
            Assert.AreEqual(0, b.Session.Stats.Get(GameStats.TradesDone));
            Both(net, a, b);
            foreach (var trader in new[] { a, b }) Assert.AreEqual(1, trader.Session.Stats.Get(GameStats.TradesDone));
            CollectionAssert.Contains(b.Session.Statistics.FoundItemIds, Quartz);
            // A trade that is called off counts for nobody.
            StartTrade(net, a, b);
            a.Sync.Cancel();
            net.Deliver();
            Assert.AreEqual(1, a.Session.Stats.Get(GameStats.TradesDone));
        }

        [Test]
        public void FairTradePaysOnceForACharacterHoweverOftenTwoFriendsTrade()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            foreach (var trader in new[] { a, b }) trader.Session.Achievements.Check();
            long before = a.Session.Gold + b.Session.Gold;
            for (int trade = 0; trade < 3; trade++)
            {
                StartTrade(net, a, b);
                Assert.IsTrue(a.Sync.SetGold(1));
                net.Deliver();
                Both(net, a, b);
                net.Deliver();
                foreach (var trader in new[] { a, b }) { trader.Session.Achievements.Check(); trader.Session.Achievements.Check(); }
            }
            Assert.AreEqual(3, a.Session.Stats.Get(GameStats.TradesDone));
            long reward = AchievementCatalog.Find("trade_1").GoldReward;
            Assert.AreEqual(before + 2 * reward, a.Session.Gold + b.Session.Gold, "one reward for each of the two");

            // Closed and opened again: it is still earned.
            var again = GameSession.FromSave(0, a.Session.ToSaveData(DateTime.UtcNow), Database());
            long gold = again.Gold;
            again.Achievements.Check();
            Assert.IsTrue(again.Achievements.IsEarned("trade_1"));
            Assert.AreEqual(gold, again.Gold);
        }

        [Test]
        public void SmallYieldBonusesAddUpAlsoWhenTheGoodsAreSoldOnArrival()
        {
            GameSession Brewer(bool sells)
            {
                var session = Fresh();
                session.Town.SetLevel("apothecary", 5);
                var brew = Brew();
                session.Skills.SetXp("alchemy", XpTable.XpForLevel(brew.RequiredLevel));
                foreach (var part in brew.Ingredients) session.Inventory.Add(part.item.Id, 200L * Math.Max(1, part.quantity));
                if (sells) Assert.IsTrue(session.Inventory.Marks.SetAutoSell(brew.Item.Id, true));
                Assert.AreEqual(200, session.Runner.CompletionsPossible(brew, out _), "the bonus does not change how long it will last");
                Assert.IsTrue(session.Runner.TryStart(brew));
                for (int i = 0; i < 100000 && session.Runner.Current != null; i++) session.Runner.Tick(brew.Duration); // one or two at a time, as in play
                return session;
            }
            SkillAction Brew() => Database().Get("alchemy").Actions.Where(a => a.Item != null && a.Item.BaseValue > 0 && a.Item.HealingAmount == 0 && a.Ingredients.Count > 0 && a.Ingredients.All(i => i.item != null && i.fishTier == 0))
                .OrderBy(a => a.RequiredLevel).First();
            var potion = Brew();
            var kept = Brewer(false);
            int percent = TownBonuses.YieldPercent(kept.Town, "alchemy");
            Assert.Greater(percent, 0);
            long made = kept.Inventory.Count(potion.Item.Id);
            Assert.AreEqual(200 * potion.Quantity * (100 + percent) / 100, made, "whole potions out of the small shares");
            Assert.AreEqual(200, kept.Statistics.ForSkill("alchemy").ActionsCompleted);

            var sold = Brewer(true);
            Assert.AreEqual(0, sold.Inventory.Count(potion.Item.Id));
            Assert.AreEqual(made * potion.Item.BaseValue, sold.Gold, "the same potions, all sold");
            Assert.AreEqual(200, sold.Statistics.ForSkill("alchemy").ActionsCompleted);
            CollectionAssert.Contains(sold.Statistics.ForSkill("alchemy").FoundItemIds, potion.Item.Id);
        }

        [Test]
        public void ATradeSettledAfterARestartIsCountedOnce()
        {
            var session = Fresh();
            session.Inventory.AddSilently(Bar, 10);
            Assert.IsTrue(session.Trade.SetItem(Bar, 10));
            session.Trade.SetPending("t1", "9", "0|" + Quartz + "*2");
            var back = Reopen(session);
            Assert.AreEqual(0, back.Stats.Get(GameStats.TradesDone));
            back.Trade.ResolvePending(true);
            back.Trade.ResolvePending(true);
            Assert.AreEqual(1, back.Stats.Get(GameStats.TradesDone));
            Assert.AreEqual(2, back.Inventory.Count(Quartz));
            CollectionAssert.Contains(back.Statistics.FoundItemIds, Quartz);
        }

        [Test]
        public void GoldMovingThroughATradeIsNotEarned()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            long earnedA = a.Session.Stats.Get(GameStats.GoldEarned), earnedB = b.Session.Stats.Get(GameStats.GoldEarned);
            StartTrade(net, a, b);
            for (int i = 0; i < 5; i++) { a.Sync.SetGold(5000); a.Sync.SetGold(0); }
            a.Sync.SetGold(1000);
            net.Deliver();
            Both(net, a, b);
            Assert.AreEqual(9000, a.Session.Gold);
            Assert.AreEqual(11000, b.Session.Gold);
            Assert.AreEqual(earnedA, a.Session.Stats.Get(GameStats.GoldEarned));
            Assert.AreEqual(earnedB, b.Session.Stats.Get(GameStats.GoldEarned));
        }

        [Test]
        public void ThingsFromATradeAreNeverSoldByThemselves()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            b.Session.Inventory.Marks.SetAutoSell(Bar, true);
            StartTrade(net, a, b);
            Assert.IsTrue(a.Sync.SetItem(Bar, 10));
            net.Deliver();
            Both(net, a, b);
            Assert.AreEqual(110, b.Session.Inventory.Count(Bar));
        }
    }
}
