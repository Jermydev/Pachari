using System;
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
    /// <summary>Buying back: the same gold that was paid, never a copy, never a profit.</summary>
    public class SoldLatelyTests
    {
        private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database() { var d = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); d.ClearIndex(); return d; }

        [Test] public void PartsTogetherCostWhatWasPaid() => Cases.Run(this);
        private void PartsTogetherCostWhatWasPaid([Values(1, 7, 100, 333)] int amount, [Values(0, 5, 100, 1001)] int gold)
        {
            for (int part = 1; part <= amount; part += 3)
            {
                var sold = new SoldLately();
                sold.Record("ore", amount, gold, Now);
                long paid = 0, got = 0;
                while (sold.All.Count > 0)
                {
                    var sale = sold.All[0];
                    long take = Math.Min(part, sale.amount), price = SoldLately.PriceOf(sale, take);
                    Assert.That(price, Is.InRange(0, sale.gold));
                    sold.Take(sale, take);
                    paid += price;
                    got += take;
                }
                Assert.AreEqual((amount, (long)gold), ((int)got, paid));
            }
        }

        [Test]
        public void TheLastTwentyAreKeptAndAutomaticSalesShareALine()
        {
            var sold = new SoldLately();
            sold.Record("first", 1, 1, Now);
            for (int i = 0; i < 500; i++) sold.Record("fish", 2, 3, Now, auto: true);
            Assert.AreEqual(2, sold.All.Count);
            Assert.AreEqual((1000L, 1500L), (sold.All[0].amount, sold.All[0].gold));
            sold.Record("fish", 2, 3, Now);
            Assert.AreEqual(3, sold.All.Count, "a sale by hand stands on its own");
            for (int i = 0; i < 30; i++) sold.Record("item" + i, 1, 1, Now);
            Assert.AreEqual(SoldLately.Most, sold.All.Count);
            Assert.AreEqual("item29", sold.All[0].itemId);
        }

        [Test]
        public void BuyingBackGivesItemsAndGoldBackExactly()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Back", DateTime.UtcNow, database);
            session.Inventory.Add("pine_logs", 100);
            long gold = session.Gold, earned = session.Stats.Get(GameStats.GoldEarned);
            Assert.IsTrue(session.SellItem("pine_logs", 100, database));
            var sale = session.SoldLately.All.Single();
            Assert.AreEqual(session.Gold - gold, sale.gold);
            Assert.IsTrue(session.BuyBack(sale, 30));
            Assert.AreEqual(70, sale.amount);
            Assert.IsTrue(session.BuyBack(sale, 1000), "more than there is: the rest");
            Assert.AreEqual((100L, gold), ((long)session.Inventory.Count("pine_logs"), session.Gold));
            Assert.AreEqual(earned, session.Stats.Get(GameStats.GoldEarned), "a circle of selling and buying back earns nothing");
            Assert.IsEmpty(session.SoldLately.All);
            Assert.IsFalse(session.BuyBack(sale, 1), "a sale is gone once it is bought back");
            Assert.AreEqual(100, session.Inventory.Count("pine_logs"));
        }

        [Test]
        public void NotEnoughGoldOrAFullBankChangesNothing()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Back", DateTime.UtcNow, database);
            session.Inventory.Add("pine_logs", 100);
            session.SellItem("pine_logs", 100, database);
            var sale = session.SoldLately.All[0];
            long had = session.Gold;
            session.TakeGold(had);
            Assert.IsFalse(session.BuyBack(sale, 100));
            session.GiveGold(had);
            foreach (var item in database.AllItems) { if (session.Inventory.IsFull) break; if (item.Id != "pine_logs") session.Inventory.AddSilently(item.Id, 1); }
            Assert.IsFalse(session.HasRoomFor("pine_logs"));
            Assert.IsFalse(session.BuyBack(sale, 100));
            Assert.AreEqual((100L, had, 0L), (sale.amount, session.Gold, (long)session.Inventory.Count("pine_logs")));
        }

        [Test]
        public void SoldOnArrivalCanBeBoughtBackAndStays()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Back", DateTime.UtcNow, database);
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            session.Inventory.Add("pine_logs", 5);
            session.Inventory.Add("pine_logs", 5);
            Assert.AreEqual(0, session.Inventory.Count("pine_logs"));
            var sale = session.SoldLately.All.Single();
            Assert.IsTrue(sale.auto);
            Assert.AreEqual(10, sale.amount);
            Assert.IsTrue(session.BuyBack(sale, 10));
            Assert.AreEqual(10, session.Inventory.Count("pine_logs"), "it is not sold again at once");
        }

        [Test]
        public void SalesAreSavedAndOldSavesHaveNone()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Back", DateTime.UtcNow, database);
            session.Inventory.Add("pine_logs", 9);
            session.SellItem("pine_logs", 4, database);
            string Text(GameSession s) => JsonUtility.ToJson(new SaveData { soldLately = s.ToSaveData(DateTime.UtcNow).soldLately });
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(4, loaded.SoldLately.All.Single().amount);
            Assert.AreEqual(Text(session), Text(loaded));
            Assert.IsEmpty(GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":12}"), database).SoldLately.All);
        }
    }
}
