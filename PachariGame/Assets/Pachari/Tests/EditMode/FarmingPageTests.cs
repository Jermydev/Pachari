using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The farming page: plant all, the best crop, buying its seeds through the shop, how a crop looks as it grows, and the goal line.</summary>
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
            session.Inventory.Add("wheat_seed", 20);
            var result = session.Farming.PlantAll(_ => "wheat", T0);
            Assert.AreEqual(session.Farming.PlotCount, result.Free);
            Assert.AreEqual(result.Free, result.Planted);
            Assert.AreEqual(0, session.Farming.FreePlotCount);
            Assert.IsNull(result.ShortOf);
        }

        [Test]
        public void PlantAllWithTooFewSeedsPlantsWhatThereIsAndNamesTheMissingSeeds()
        {
            session.Inventory.TryRemove("wheat_seed", session.Inventory.Count("wheat_seed"));
            session.Inventory.Add("wheat_seed", 4);
            var result = session.Farming.PlantAll(_ => "wheat", T0);
            Assert.AreEqual(6, result.Free);
            Assert.AreEqual(4, result.Planted);
            Assert.AreEqual("Wheat Seeds", result.ShortOf);
            Assert.AreEqual(2, session.Farming.FreePlotCount);
            Assert.AreEqual(0, session.Inventory.Count("wheat_seed"));
        }

        [Test]
        public void PlantAllLeavesPlantedPlotsAloneAndUsesTheCropChosenForEachPlot()
        {
            session.Inventory.Add("wheat_seed", 20);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            var result = session.Farming.PlantAll(i => i == 1 ? "wheat" : null, T0);
            Assert.AreEqual(5, result.Free);
            Assert.AreEqual(1, result.Planted);
            Assert.AreEqual(4, session.Farming.FreePlotCount);
        }

        [Test]
        public void TheBestCropIsTheHighestOneOpenToTheLevel()
        {
            var farming = session.Farming;
            Assert.AreEqual("wheat", farming.BestCropFor(1).Id);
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

        [Test] public void SeedPacksCoverTheEmptyPlotsWithAtLeastOnePack() => Cases.Run(this);
        [Case(6, 0, 5, 2)]
        [Case(6, 10, 5, 1)]
        [Case(1, 0, 5, 1)]
        [Case(6, 6, 5, 1)]
        [Case(1000, 0, 5, 99)]
        private void SeedPacksCoverTheEmptyPlotsWithAtLeastOnePack(long wanted, long owned, int perPack, int expected) =>
            Assert.AreEqual(expected, PassiveFarming.PacksToCover(wanted, owned, perPack));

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
        public void ASlowGoalNamesWhatAFullFieldWouldDoInsteadOfOver100Years()
        {
            // One wheat plot: 125 XP an hour for 3 million XP; a full field of the best crop does 40 times as much.
            string text = ForecastGoal.FarmingEta(3_000_000, 125, 5000, "Moonbloom", 6, 99, out string detail);
            StringAssert.DoesNotContain("over 100 years", text);
            StringAssert.Contains("full field", text);
            StringAssert.Contains("Moonbloom", detail);
            StringAssert.Contains("years", detail);
        }

        [Test]
        public void AGoalThatIsCloseStaysAPlainEstimate()
        {
            string text = ForecastGoal.FarmingEta(10_000, 1000, 5000, "Moonbloom", 6, 20, out string detail);
            Assert.AreEqual("~10h 0m to level 20", text);
            Assert.IsNull(detail);
            // A field that is already the best one has nothing better to offer.
            text = ForecastGoal.FarmingEta(3_000_000, 5000, 5000, "Moonbloom", 6, 99, out detail);
            StringAssert.Contains("to level 99", text);
            Assert.IsNull(detail);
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
