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
    /// <summary>A better crop after the next harvest, "plant all" with the best crop, and the news of a plot that opened.</summary>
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
        private double Hours(string crop) => Farm.GetCrop(crop).GrowthHours;

        private void Grow(params string[] crops)
        {
            for (int i = 0; i < crops.Length; i++)
            {
                session.Inventory.Add(Farm.GetCrop(crops[i]).SeedItem.Id, 1);
                Assert.IsTrue(Farm.TryPlant(i, crops[i], T0));
            }
        }

        [Test]
        public void AnOldCropIsNamedAsFarBehindAndTheBestOneIsNot()
        {
            Grow("carrot", "corn");
            Assert.AreEqual("corn", Farm.BetterCropFor(0).Id);
            Assert.AreEqual(5.8, PassiveFarming.XpTimes(Farm.GetCrop("corn"), Farm.GetCrop("carrot")), .1, "1,620 XP an hour instead of 280");
            Assert.IsNull(Farm.BetterCropFor(1));
            Assert.IsNull(Farm.BetterCropFor(2), "nothing grows there");
            CollectionAssert.AreEqual(new[] { 0 }, Farm.PlotsBehind());
        }

        [Test]
        public void TheNextCropComesAfterTheHarvestAlsoWhileAway()
        {
            Grow("carrot");
            session.Inventory.Add("corn_seed", 1);
            Assert.IsTrue(Farm.SetNextCrop(0, "corn"));
            Assert.AreEqual("carrot", Farm.GetPlot(0).cropId, "the old crop is not lost");
            Farm.Tick(T0.AddHours(Hours("carrot") + Hours("corn") * 2 + .01));
            Assert.AreEqual(5, session.Inventory.Count("carrot"), "one harvest of the old crop");
            Assert.AreEqual(12, session.Inventory.Count("corn"), "two of the new one");
            Assert.AreEqual("corn", Farm.GetPlot(0).cropId);
            Assert.IsNull(Farm.NextCrop(0));
            Assert.AreEqual(1, session.Inventory.Count("carrot_seed"), "the seed of the old crop came back");
        }

        [Test]
        public void WithoutASeedTheOldCropGoesOnAndTheWishStays()
        {
            Grow("carrot");
            Farm.SetNextCrop(0, "corn");
            Farm.Tick(T0.AddHours(Hours("carrot") + .01));
            Assert.AreEqual("carrot", Farm.GetPlot(0).cropId);
            Assert.AreEqual("corn", Farm.NextCrop(0).Id);
            session.Inventory.Add("corn_seed", 1);
            Farm.Tick(T0.AddHours(Hours("carrot") * 2 + .01));
            Assert.AreEqual("corn", Farm.GetPlot(0).cropId);
        }

        [Test]
        public void ThePlayerCanKeepTheOldCropAfterAll()
        {
            Grow("carrot");
            session.Inventory.Add("corn_seed", 1);
            Farm.SetNextCrop(0, "corn");
            Assert.IsTrue(Farm.SetNextCrop(0, null));
            Farm.Tick(T0.AddHours(Hours("carrot") + .01));
            Assert.AreEqual("carrot", Farm.GetPlot(0).cropId);
            Assert.IsFalse(Farm.SetNextCrop(0, "pumpkin"), "level 50");
            Assert.IsFalse(Farm.SetNextCrop(3, "corn"), "an empty plot has no harvest to wait for");
        }

        [Test]
        public void ChangingAllPlotsBuysTheSeedsThatAreMissing()
        {
            Grow("carrot", "carrot", "wheat");
            session.GiveGold(100000);
            long gold = session.Gold;
            var result = session.ChangeAfterHarvest(Farm.PlotsBehind());
            Assert.AreEqual(3, result.Planted);
            Assert.Greater(result.SeedsBought, 0);
            Assert.AreEqual(gold - result.GoldSpent, session.Gold);
            Assert.GreaterOrEqual(session.Inventory.Count("corn_seed"), 3);
            Assert.IsEmpty(Farm.PlotsBehind());
            Farm.Tick(T0.AddHours(Hours("carrot") + .01));
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => Farm.GetPlot(i).cropId == "corn"));
        }

        [Test]
        public void WithoutGoldNothingIsPromised()
        {
            Grow("carrot");
            session.TakeGold(session.Gold);
            var result = session.ChangeAfterHarvest(Farm.PlotsBehind());
            Assert.AreEqual(0, result.Planted);
            Assert.IsNotNull(result.ShortOf);
            Assert.IsNull(Farm.NextCrop(0));
        }

        [Test]
        public void PlantAllTakesTheBestCropAndBuysItsSeeds()
        {
            session.GiveGold(100000);
            session.Inventory.Add("carrot_seed", 20);
            var result = session.PlantAllPlots(i => i == 1 ? "carrot" : null, T0);
            Assert.AreEqual(5, result.Planted);
            Assert.AreEqual("carrot", Farm.GetPlot(1).cropId, "picked by hand");
            foreach (int i in new[] { 0, 2, 3, 4 }) Assert.AreEqual("corn", Farm.GetPlot(i).cropId);
            Assert.GreaterOrEqual(result.SeedsBought, 4);
        }

        [Test]
        public void PlantAllWithoutGoldTakesTheBestCropThereAreSeedsFor()
        {
            session.TakeGold(session.Gold);
            session.Inventory.Add("carrot_seed", 2);
            session.Inventory.Add("corn_seed", 1);
            var result = session.PlantAllPlots(null, T0);
            Assert.AreEqual(5, result.Planted);
            CollectionAssert.AreEqual(new[] { "corn", "carrot", "carrot" }, Enumerable.Range(0, 3).Select(i => Farm.GetPlot(i).cropId));
            Assert.AreEqual(0, result.GoldSpent);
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
        public void TheWishSurvivesASaveAndOldSavesHaveNone()
        {
            Grow("carrot", "carrot");
            session.Inventory.Add("corn_seed", 1);
            Farm.SetNextCrop(0, "corn");
            string json = JsonUtility.ToJson(session.ToSaveData(T0));
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), database);
            Assert.AreEqual("corn", loaded.Farming.NextCrop(0).Id);
            Assert.IsNull(loaded.Farming.NextCrop(1));
            string old = json.Replace("nextCropId", "unknownField").Replace("farmPlotsTold", "unknownToo");
            var older = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(old), database);
            Assert.AreEqual("carrot", older.Farming.GetPlot(0).cropId);
            Assert.IsNull(older.Farming.NextCrop(0));
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, older.Farming.TakeNewPlots(), "an old save: the empty plots are named once");
        }
    }
}
