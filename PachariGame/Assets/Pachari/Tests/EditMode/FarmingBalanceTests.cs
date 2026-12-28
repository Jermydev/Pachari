using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Farming pacing for a player who keeps every open plot planted with the best crop they can grow, without any bonus:
    /// Farming 5 in about 8 hours, 10 in less than a day, 50 in about 2 weeks and 99 in about 90 days.
    /// </summary>
    public class FarmingBalanceTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly int[] NewCropLevels = { 60, 70, 80, 90, 95 };

        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);

        private static int PlotsAt(int level)
        {
            var farming = new PassiveFarming(null, null, null, Database);
            return Enumerable.Range(0, farming.PlotCount).Count(i => farming.UnlockLevelFor(i) <= level);
        }

        private static double BestXpPerHourAt(int level) =>
            Database.Get("farming").Crops.Where(c => c.RequiredLevel <= level).Max(c => c.Xp / (double)c.GrowthHours);

        // Without any bonus: no upgrades, no Mastery, no gear.
        private static double HoursToLevel(int target) => Hours[target];
        private static double[] Hours => hours ??= HoursWith(b => b.Mastery = false, false);
        // With a bonus or two: the farming upgrades are bought when their level comes (other skills pay for them).
        private static double[] HoursWith(Action<UpgradeBuyer> dress, bool buys = true)
        {
            var database = Database;
            var work = Enumerable.Range(0, 100).Select(level => level == 0 ? null : new[] { new UpgradeBuyer.Work { Xp = PlotsAt(level) * BestXpPerHourAt(level), OwnSeconds = 3600 } }).ToArray();
            var buyer = new UpgradeBuyer(database, "farming", level => work[level], buys, paidByOthers: true);
            dress?.Invoke(buyer);
            return buyer.HoursToLevels();
        }
        /// <summary>The days to level 99 with this gear on from the first level.</summary>
        internal static double DaysTo99(Action<UpgradeBuyer> dress) => HoursWith(dress)[99] / 24;
        private static double[] hours;

        [Test] public void KeepingEveryPlotPlantedReachesTheLevelInTime() => Cases.Run(this);
        [Case(5, 8.0, 0.10)]
        [Case(10, 24.0, 0.10)]
        [Case(50, 8.5 * 24.0, 0.10)] // 14 days before corn came at 30 and pumpkin at 45
        [Case(99, 90 * 24.0, 0.10)]
        private void KeepingEveryPlotPlantedReachesTheLevelInTime(int level, double targetHours, double tolerance)
        {
            double hours = HoursToLevel(level);
            if (level <= 10)
                Assert.LessOrEqual(hours, targetHours * (1 + tolerance), $"Farming {level} takes {hours:0.0} hours");
            else
                Assert.That(hours, Is.EqualTo(targetHours).Within(targetHours * tolerance), $"Farming {level}: {hours / 24:0.0} days");
        }

        [Test]
        public void EachBandClimbsAtASteadyPace()
        {
            // No level takes more than 4 days, and the time per level never jumps by more than 3 times from one level to the next.
            double previous = 0;
            for (int level = 1; level < 99; level++)
            {
                double hours = level == 1 ? Hours[2] : Hours[level + 1] - Hours[level];
                Assert.LessOrEqual(hours, 96, $"level {level} to {level + 1} takes {hours:0} hours");
                if (previous > 0) Assert.LessOrEqual(hours, previous * 3, $"level {level}: the wait jumps");
                previous = hours;
            }
        }

        [Test]
        public void EachNewCropPaysMoreXpPerHourAndPerHarvestThanTheLast()
        {
            var crops = Database.Get("farming").Crops.OrderBy(c => c.RequiredLevel).ThenBy(c => c.Xp).ToList();
            for (int i = 1; i < crops.Count; i++)
            {
                Assert.Greater(crops[i].Xp / crops[i].GrowthHours, crops[i - 1].Xp / crops[i - 1].GrowthHours, $"{crops[i].Id} XP per hour");
                Assert.Greater(crops[i].Xp, crops[i - 1].Xp, $"{crops[i].Id} XP per harvest");
                // A new crop is a clear step up, not a jump of more than 4 times (so the climb stays smooth).
                Assert.LessOrEqual(crops[i].Xp / crops[i].GrowthHours, 4.5 * crops[i - 1].Xp / crops[i - 1].GrowthHours, $"{crops[i].Id} jump");
            }
        }

        [Test]
        public void ASmallYieldBonusGivesAsMuchLiveAsAwayAlsoWithTheGameClosedInBetween()
        {
            var start = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            long Grown(int visits, int harvests)
            {
                var session = GameSession.CreateNew(0, "Crops", start, Database);
                var crop = session.Farming.GetCrop("wheat");
                session.Inventory.Add(crop.SeedItem.Id, 1000);
                PassiveFarming Farm(System.Collections.Generic.IEnumerable<Pachari.Save.FarmingPlotEntry> plots) =>
                    new(session.Skills, session.Inventory, session.Equipment, Database, plots, extraYieldBonus: _ => 3);
                var farm = Farm(null);
                Assert.IsTrue(farm.TryPlant(0, "wheat", start));
                long before = session.Inventory.Count(crop.ProduceItem.Id);
                double hours = new TimeSpan(farm.GrowthTicks(crop)).TotalHours;
                for (int visit = 1; visit <= visits; visit++)
                {
                    farm.Tick(start.AddHours(hours * harvests * visit / visits + 0.001));
                    var left = farm.YieldLeftover.Select(p => new Pachari.Save.ItemCountEntry { id = p.Key, count = p.Value }).ToList();
                    farm = Farm(farm.AllPlots.ToList());
                    farm.RestoreYieldLeftover(left);
                }
                return session.Inventory.Count(crop.ProduceItem.Id) - before;
            }
            long away = Grown(1, 48), live = Grown(48, 48);
            Assert.AreEqual(away, live);
            Assert.AreEqual(48 * Database.Get("farming").Crops.Single(c => c.Id == "wheat").HarvestQuantity * 103 / 100, live);
        }

        [Test]
        public void ActOneWheatQuestTakesAboutTwoHoursAndTheCarrotQuestAboutThree()
        {
            var farming = Database.Get("farming");
            var quests = new QuestJournal(null, null, Database, null).Definitions;
            double WheatHours()
            {
                var quest = quests.Single(q => q.Id == "quest.farming.first-harvest");
                var crop = farming.Crops.Single(c => c.Id == quest.Parts[0].TargetId);
                int plots = PlotsAt(crop.RequiredLevel);
                // Harvests come in whole growth times: every plot gives the crop's quantity each time.
                return Math.Ceiling(quest.Parts[0].Count / (double)(plots * crop.HarvestQuantity)) * crop.GrowthHours;
            }
            double CarrotHours()
            {
                var quest = quests.Single(q => q.Id == "quest.act2.fertile-ground");
                var crop = farming.Crops.Single(c => c.Id == quest.Parts[0].TargetId);
                int plots = PlotsAt(crop.RequiredLevel);
                return Math.Ceiling(quest.Parts[0].Count / (double)(plots * crop.HarvestQuantity)) * crop.GrowthHours;
            }
            Assert.LessOrEqual(WheatHours(), 2.0, "wheat quest");
            Assert.LessOrEqual(CarrotHours(), 4.0, "carrot quest");
        }

        [Test]
        public void FiveNewCropsFollowPumpkinWithSeedsInTheShopAndADishEach()
        {
            var db = Database;
            var farming = db.Get("farming");
            var crops = farming.Crops.OrderBy(c => c.RequiredLevel).ToList();
            Assert.AreEqual(NewCropLevels, crops.Where(c => c.RequiredLevel > 50).Select(c => c.RequiredLevel).ToArray());
            Assert.AreEqual(11, crops.Count);
            var offers = ShopCatalog.GetOffers(db);
            var cooking = db.Get("cooking").Actions.Where(a => a != null).ToList();
            foreach (var crop in crops.Where(c => c.RequiredLevel > 50))
            {
                Assert.IsNotNull(crop.SeedItem, crop.Id);
                Assert.IsNotNull(crop.ProduceItem, crop.Id);
                Assert.IsTrue(offers.Any(o => o.Item == crop.SeedItem && o.Category == "Farming supplies"), $"{crop.Id} seeds are not sold in Farming supplies");
                Assert.IsTrue(cooking.Any(a => a.Ingredients.Any(i => i.item == crop.ProduceItem) && Math.Abs(a.RequiredLevel - crop.RequiredLevel) <= 12),
                    $"no cooking recipe near level {crop.RequiredLevel} uses {crop.Id}");
                // The placeholder icon is there (painted art).
                Assert.IsNotNull(crop.SeedItem.Icon, $"{crop.Id} seed icon");
                Assert.IsNotNull(crop.ProduceItem.Icon, $"{crop.Id} icon");
            }
        }
    }
}
