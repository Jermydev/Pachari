using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>"Plant all" with the best crop and the seeds it buys, and the news of a plot that opened.</summary>
    public class FarmingChangeTests
    {
        private SkillDatabase database;
        private GameSession session;
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Farm", T0, database);
            session.Skills.SetXp("farming", XpTable.XpForLevel(36));
        }

        private PassiveFarming Farm => session.Farming;

        [Test]
        public void PlantAllTakesTheBestCropAndBuysItsSeeds()
        {
            session.GiveGold(100000);
            session.Inventory.Add("carrot_seed", 20);
            var result = session.PlantAllPlots(i => i == 1 ? "carrot" : null, T0);
            Assert.AreEqual(5, result.Planted);
            Assert.AreEqual("carrot", Farm.GetPlot(1).cropId, "picked by hand");
            foreach (int i in new[] { 0, 2, 3, 4 }) Assert.AreEqual("corn", Farm.GetPlot(i).cropId);
            Assert.AreEqual((20L, 15L), (result.SeedsBought, session.Inventory.Count("carrot_seed")), "a pack for each plot of corn, and 5 of the 20 carrot seeds");
            Assert.AreEqual(0, session.Inventory.Count("corn_seed"));
        }

        [Test]
        public void PlantAllWithoutGoldTakesTheBestCropThereAreSeedsFor()
        {
            session.TakeGold(session.Gold);
            session.Inventory.Add("carrot_seed", 10);
            session.Inventory.Add("corn_seed", 7);
            var result = session.PlantAllPlots(null, T0);
            Assert.AreEqual(5, result.Planted);
            CollectionAssert.AreEqual(new[] { "corn", "carrot", "carrot", "potato", "wheat" }, Enumerable.Range(0, 5).Select(i => Farm.GetPlot(i).cropId));
            Assert.AreEqual((0L, 2L), (result.GoldSpent, session.Inventory.Count("corn_seed")));
        }

        [Test]
        public void ANewPlotIsToldOnceAlsoAfterASave()
        {
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Farm.TakeNewPlots());
            Assert.IsEmpty(Farm.TakeNewPlots());
            session.Skills.SetXp("farming", XpTable.XpForLevel(50));
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0))), database);
            CollectionAssert.AreEqual(new[] { 5 }, loaded.Farming.TakeNewPlots());
        }

        [Test]
        public void AnOldSaveNamesItsEmptyPlotsOnce()
        {
            string old = JsonUtility.ToJson(session.ToSaveData(T0)).Replace("farmPlotsTold", "unknown");
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(old), database).Farming.TakeNewPlots());
        }

        [Test]
        public void SeedsThatAreThereAreUsedBeforeAnyAreBought()
        {
            session.GiveGold(100000);
            session.Inventory.Set("corn_seed", 8);
            long gold = session.Gold, pack = session.ShopPrice(session.SeedOffer(Farm.GetCrop("corn")).GoldCost);
            var result = session.Plant(new[] { 0, 1 }, null, T0);
            Assert.AreEqual((2, 5L, pack), (result.Planted, result.SeedsBought, result.GoldSpent));
            Assert.AreEqual((gold - pack, 3L), (session.Gold, session.Inventory.Count("corn_seed")));
        }

        [Test]
        public void ACropPickedByHandIsBoughtTooAndNothingElseIsPlantedInstead()
        {
            session.TakeGold(session.Gold);
            session.GiveGold(40); // one pack of carrot seeds
            session.Inventory.Set("carrot_seed", 0);
            var result = session.Plant(new[] { 0, 1 }, _ => "carrot", T0);
            Assert.AreEqual((1, "Carrot Seeds"), (result.Planted, result.ShortOf));
            Assert.AreEqual("carrot", Farm.GetPlot(0).cropId);
            Assert.IsTrue(string.IsNullOrEmpty(Farm.GetPlot(1).cropId));
        }

        // ---- No dead end ----

        [Test]
        public void WithoutGoldAndSeedsTheWheatIsFree()
        {
            session.TakeGold(session.Gold);
            foreach (var crop in Farm.Crops) session.Inventory.Set(crop.SeedItem.Id, 0);
            session.Inventory.Set("wheat_seed", 3);
            var result = session.PlantAllPlots(null, T0);
            Assert.AreEqual((5, true, 0L, 0L), (result.Planted, result.Gift, result.GoldSpent, session.Gold));
            Assert.IsTrue(Enumerable.Range(0, 5).All(i => Farm.GetPlot(i).cropId == "wheat"));
            Assert.AreEqual(3, session.Inventory.Count("wheat_seed"), "a gift takes nothing");
            StringAssert.EndsWith("so the wheat was free", FarmingNotices.PlantAll(result));
        }

        [Test]
        public void NothingIsFreeForWhoCanPay()
        {
            foreach (var crop in Farm.Crops) session.Inventory.Set(crop.SeedItem.Id, 0);
            session.GiveGold(1000);
            long gold = session.Gold;
            var result = session.Plant(new[] { 0 }, _ => "wheat", T0);
            Assert.AreEqual((1, false), (result.Planted, result.Gift));
            Assert.Less(session.Gold, gold);
        }

        /// <summary>At the start two crops are as easy to grow. The one with more XP is planted, unless a quest waits for the other.</summary>
        [Test]
        public void AQuestThatWaitsForWheatGetsIt()
        {
            var fresh = GameSession.CreateNew(0, "New", T0, database);
            Assert.AreEqual("potato", fresh.BestCrop.Id);
            fresh.Quests.Restore(fresh.Quests.Definitions.TakeWhile(q => q.Id != "quest.farming.first-harvest").Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true })
                .Append(new QuestProgressEntry { id = "quest.farming.first-harvest", accepted = true }), 0);
            Assert.AreEqual("wheat", fresh.BestCrop.Id);
            fresh.Inventory.Add("wheat", 60);
            Assert.AreEqual("potato", fresh.BestCrop.Id, "there is enough of it now");
        }

        // ---- A bank without room ----

        private void FillTheBank()
        {
            for (int i = 0; !session.Inventory.IsFull; i++) session.Inventory.Set("filler" + i, 1);
        }

        [Test]
        public void WithAFullBankBoughtSeedsGoStraightIntoTheGround()
        {
            session.GiveGold(100000);
            FillTheBank();
            long gold = session.Gold;
            var result = session.PlantAllPlots(null, T0);
            Assert.AreEqual((5, 25L), (result.Planted, result.SeedsBought));
            Assert.IsTrue(Enumerable.Range(0, 5).All(i => Farm.GetPlot(i).cropId == "corn"));
            Assert.AreEqual((gold - result.GoldSpent, 0L), (session.Gold, session.Inventory.Count("corn_seed")));
            Assert.IsTrue(session.Inventory.IsFull);
        }

        // ---- What the notice says ----

        [Test]
        public void PlantAllSaysThatTheGoldIsMissing()
        {
            session.TakeGold(session.Gold);
            foreach (var crop in Farm.Crops) session.Inventory.Set(crop.SeedItem.Id, 0);
            session.Inventory.Set("carrot_seed", 10);
            session.Inventory.Set("corn_seed", 5);
            Assert.AreEqual("Planted all 3 free plots: 1 Corn, 2 Carrot. You have too little gold for Corn Seeds", FarmingNotices.PlantAll(session.Plant(new[] { 0, 1, 2 }, null, T0)));
            Assert.AreEqual("Nothing was planted. You have too little gold for Corn Seeds", FarmingNotices.PlantAll(session.Plant(new[] { 3 }, _ => "corn", T0)));
        }

        [Test]
        public void PlantAllWithTheBestCropGivesNoReason()
        {
            session.GiveGold(100000);
            var result = session.PlantAllPlots(null, T0);
            Assert.AreEqual($"Planted Corn on all 5 free plots. 25 seeds bought for {result.GoldSpent:N0} gold", FarmingNotices.PlantAll(result));
            Assert.AreEqual("Every open plot is planted already", FarmingNotices.PlantAll(session.PlantAllPlots(null, T0)));
        }
    }
}
