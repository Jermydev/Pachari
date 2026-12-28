using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The farming page: plant all, the best crop, buying its seeds through the shop, how a crop looks as it grows, and the way to a level.</summary>
    public class FarmingPageTests
    {
        private SkillDatabase database;
        private GameSession session;
        private static readonly DateTime T0 = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Farm", T0, database);
            session.Skills.SetXp("farming", XpTable.XpForLevel(60)); // all six plots open
        }

        [Test]
        public void PlantAllPlantsEveryFreePlotWhenThereAreSeeds()
        {
            session.Inventory.Set("wheat_seed", 30);
            var result = session.PlantAllPlots(_ => "wheat", T0);
            Assert.AreEqual((session.Farming.PlotCount, session.Farming.PlotCount), (result.Free, result.Planted));
            Assert.AreEqual((0, 0L), (session.Farming.FreePlotCount, session.Inventory.Count("wheat_seed")));
            Assert.IsNull(result.ShortOf);
        }

        [Test]
        public void PlantAllLeavesPlantedPlotsAloneAndUsesTheCropChosenForEachPlot()
        {
            session.GiveGold(100000);
            session.Inventory.Set("wheat_seed", 20);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            var result = session.PlantAllPlots(i => i == 1 ? "wheat" : null, T0);
            Assert.AreEqual((5, 5), (result.Free, result.Planted));
            CollectionAssert.AreEqual(new[] { "wheat", "wheat", "silverbeet", "silverbeet", "silverbeet", "silverbeet" }, session.Farming.AllPlots.Select(p => p.cropId));
        }

        [Test]
        public void TheBestCropIsTheHighestOneOpenToTheLevel()
        {
            var farming = session.Farming;
            Assert.AreEqual("potato", farming.BestCropFor(1).Id, "as easy to grow as wheat, with more XP");
            foreach (int level in new[] { 20, 60, 95, 99 })
            {
                var best = farming.BestCropFor(level);
                Assert.LessOrEqual(best.RequiredLevel, level);
                Assert.IsTrue(farming.Crops.Where(c => c.RequiredLevel <= level).All(c => c.RequiredLevel <= best.RequiredLevel), $"level {level}");
            }
            Assert.Greater(farming.BestCropFor(95).RequiredLevel, farming.BestCropFor(60).RequiredLevel);
        }

        [Test]
        public void SeedsBoughtThroughTheShopAreTheShopsOwnPrice()
        {
            session.Skills.SetXp("farming", XpTable.XpForLevel(95));
            var crop = session.Farming.BestCropFor(95);
            var offer = ShopCatalog.FindOffer(crop.SeedItem.Id, database);
            Assert.IsNotNull(offer, "the best crop's seeds are sold");
            session.GiveGold(100000);
            long gold = session.Gold, seeds = session.Inventory.Count(crop.SeedItem.Id);
            Assert.IsTrue(session.BuyShopOffer(crop.SeedItem.Id, 2, database));
            Assert.AreEqual(seeds + offer.UnitsPerPurchase * 2, session.Inventory.Count(crop.SeedItem.Id));
            Assert.AreEqual(gold - 2L * session.ShopPrice(offer.GoldCost), session.Gold);
        }

        [Test]
        public void ACropGrowsThroughThreeStagesFromOneIcon()
        {
            Assert.AreEqual(0, PassiveFarming.GrowthStage(0f));
            Assert.AreEqual(0, PassiveFarming.GrowthStage(0.32f));
            Assert.AreEqual(1, PassiveFarming.GrowthStage(0.5f));
            Assert.AreEqual(2, PassiveFarming.GrowthStage(0.7f));
            Assert.AreEqual(2, PassiveFarming.GrowthStage(0.99f));
        }

        [Test]
        public void TheWayToALevelIsCountedInFullHarvests()
        {
            var farming = session.Farming;
            session.Skills.SetXp("farming", XpTable.XpForLevel(98));
            var crop = farming.BestCropFor(98);
            double each = crop.Xp * 6.0, left = XpTable.XpForLevel(99) - XpTable.XpForLevel(98);
            Assert.AreEqual((int)Math.Ceiling(left / each), farming.HarvestsTo(99, 0));
            Assert.AreEqual((int)Math.Ceiling(left / each / 1.5), farming.HarvestsTo(99, 50));
            Assert.AreEqual(0, farming.HarvestsTo(50, 0));
            session.Skills.SetXp("farming", 0);
            Assert.That(farming.HarvestsTo(99, 0), Is.InRange(120, 220), "better crops and new plots on the way are counted");
            Assert.AreEqual("~150 full harvests to level 99", ForecastGoal.HarvestsText(150, 99));
            Assert.AreEqual("1 full harvest to level 5", ForecastGoal.HarvestsText(1, 5));
        }

        [Test] public void LongWaitsAreToldInYears() => Cases.Run(this);
        [Case(30.0, "30s")]
        [Case(3 * 3600.0, "3h 0m")]
        [Case(40 * 86400.0, "40d 0h")]
        [Case(2.5 * 365 * 86400.0, "2.5 years")]
        [Case(30 * 365 * 86400.0, "30 years")]
        [Case(150 * 365 * 86400.0, "over 100 years")]
        private void LongWaitsAreToldInYears(double seconds, string expected) => Assert.AreEqual(expected, ForecastGoal.Duration(seconds));
    }
}
