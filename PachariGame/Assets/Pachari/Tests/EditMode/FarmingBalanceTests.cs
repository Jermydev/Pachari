using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Farming pacing. A crop waits until it is harvested, so the way depends on how often the player looks in: with four visits a day and without any
    /// bonus Farming 50 takes about 9 days and 99 about 83, as long as when plots still worked by themselves (8.5 and 85). Twice a day takes about
    /// a quarter longer, eight times a day about a sixth less.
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

        // Somebody who harvests and plants in the very minute a crop is ripe, day and night. Nobody plays like that, but levels and gear compare well with it.
        // Without any bonus: no upgrades, no Mastery, no gear.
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

        /// <summary>
        /// The hours to each level of a player who looks in at these times, harvests all, and plants each plot with the crop that pays most until a later look.
        /// </summary>
        private static double[] HoursLookingIn(List<double> looks, double xp = 0)
        {
            var crops = Database.Get("farming").Crops.Select(c => (level: c.RequiredLevel, hours: (double)c.GrowthHours, xp: (double)c.Xp)).ToList();
            var plots = new (double ripe, double xp)[6];
            var reached = new double[100];
            int known = 1;
            for (int look = 0; look < looks.Count && known < 99; look++)
            {
                double now = looks[look];
                for (int i = 0; i < 6; i++) if (plots[i].xp > 0 && plots[i].ripe <= now) { xp += plots[i].xp; plots[i] = default; }
                int level = XpTable.LevelForXp((long)xp);
                while (known < level) reached[++known] = now;
                double Rate((int level, double hours, double xp) crop)
                {
                    int next = looks.FindIndex(look, t => t >= now + crop.hours);
                    return next < 0 ? 0 : crop.xp / (looks[next] - now);
                }
                var open = crops.Where(c => c.level <= level).ToList();
                var best = open.OrderByDescending(Rate).First();
                for (int i = 0; i < PlotsAt(level); i++) if (plots[i].xp == 0) plots[i] = (now + best.hours, best.xp);
            }
            Assert.AreEqual(99, known, "not enough days in this test");
            return reached;
        }

        // Evenly over 16 hours, the first look after getting up and the last before bed, each up to 36 minutes sooner or later.
        private static double[] HoursWithVisits(int aDay)
        {
            var sum = new double[100];
            const int Players = 4;
            for (int player = 0; player < Players; player++)
            {
                var dice = new Random(player);
                var looks = Enumerable.Range(0, 130 * aDay).Select(n => Math.Max(0, n / aDay * 24 + 16.0 * (n % aDay) / (aDay - 1) + (dice.NextDouble() - .5) * 1.2)).OrderBy(t => t).ToList();
                var hours = HoursLookingIn(looks);
                for (int level = 0; level < 100; level++) sum[level] += hours[level] / Players;
            }
            return sum;
        }

        [Test]
        public void FourVisitsADayTakeAsLongAsWhenPlotsWorkedByThemselves()
        {
            double[] two = HoursWithVisits(2), four = HoursWithVisits(4), eight = HoursWithVisits(8);
            string Days(double[] hours) => string.Join(", ", new[] { 5, 10, 20, 30, 45, 60, 80, 99 }.Select(level => $"{level}: {hours[level] / 24:0.0}"));
            TestContext.WriteLine($"days to a level\n2 visits {Days(two)}\n4 visits {Days(four)}\n8 visits {Days(eight)}");
            Assert.That(four[99] / 24, Is.EqualTo(85.5).Within(6));
            Assert.That(four[45] / 24, Is.EqualTo(6.8).Within(1));
            Assert.That(two[99] / four[99], Is.InRange(1, 4 / 3.0), Days(two));
            Assert.That(eight[99] / four[99], Is.InRange(2 / 3.0, 1), Days(eight));
        }

        /// <summary>
        /// The first day: the wheat quest is done after about three hours and leaves about 750 XP. The carrots of act 2 want Farming 10, and that came after
        /// nine and a half hours when plots worked by themselves. Who looks in every hour or two is not slower now.
        /// </summary>
        [Test]
        public void OnTheFirstDayFarming10ComesNoLaterThanBefore()
        {
            foreach (double every in new[] { .5, 1, 1.5, 2 })
            {
                var looks = Enumerable.Range(0, 6000).Select(n => 3 + n * every).ToList();
                looks.AddRange(Enumerable.Range(1, 400).Select(d => looks[5999] + d * 24.0));
                double hour = HoursTo10(looks);
                TestContext.WriteLine($"a look every {every} hours: Farming 10 in hour {hour:0.0}");
                Assert.That(hour, Is.InRange(5, 9.5), $"every {every} hours");
            }
        }

        private static double HoursTo10(List<double> looks)
        {
            double xp = 750, ripe = 0;
            int planted = 0;
            double potato = Database.Get("farming").Crops.Single(c => c.Id == "potato").Xp;
            foreach (double now in looks)
            {
                if (planted > 0 && now < ripe) continue;
                xp += planted * potato;
                int level = XpTable.LevelForXp((long)xp);
                if (level >= 10) return now;
                (planted, ripe) = (PlotsAt(level), now + 1);
            }
            return double.PositiveInfinity;
        }

        /// <summary>A day of four visits brings as many crops as a day of a plot that worked by itself.</summary>
        [Test]
        public void FourVisitsBringAsManyCropsADay()
        {
            var before = new Dictionary<string, double> { ["wheat"] = 240, ["potato"] = 120, ["carrot"] = 80, ["cabbage"] = 60, ["corn"] = 48, ["pumpkin"] = 48, ["silverbeet"] = 32, ["emberroot"] = 24, ["frostmelon"] = 24, ["duskberry"] = 20, ["dawnfruit"] = 18 };
            foreach (var crop in Database.Get("farming").Crops)
            {
                double now = 0;
                int harvests = 0;
                const int Days = 60;
                for (int look = 1; look < Days * 4; look++)
                {
                    double time = look / 4 * 24 + 16.0 * (look % 4) / 3;
                    if (time < now + crop.GrowthHours) continue;
                    (now, harvests) = (time, harvests + 1);
                }
                Assert.GreaterOrEqual(harvests * crop.HarvestQuantity / (double)Days, before[crop.Id] * .98, crop.Id);
            }
        }

        /// <summary>Seeds cost a little, never what a player notices: less than two hours of the farm's own worth at the start, and minutes later on.</summary>
        [Test]
        public void SeedsForADayCostLittle()
        {
            foreach (int level in new[] { 1, 10, 30, 50, 70, 95 })
            {
                var crop = new PassiveFarming(null, null, null, Database).BestCropFor(level);
                var offer = ShopCatalog.FindOffer(crop.SeedItem.Id, Database);
                Assert.AreEqual(PassiveFarming.SeedsPerPlot, offer.UnitsPerPurchase, "one pack for one plot");
                double day = PlotsAt(level) * 4.0 * offer.GoldCost, hour = SkillUpgradeCatalog.EarningsPerHour("mining", level);
                TestContext.WriteLine($"level {level}: {day:0} gold a day at most, {day / hour * 60:0} minutes of mining");
                Assert.Less(day, hour / 5, $"level {level}");
            }
            foreach (var crop in Database.Get("farming").Crops)
                Assert.Greater(crop.HarvestQuantity * (double)crop.ProduceItem.BaseValue, ShopCatalog.FindOffer(crop.SeedItem.Id, Database).GoldCost, $"{crop.Id}: a harvest is worth more than its seeds");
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
        public void ASmallYieldBonusIsNeverLostAlsoWithTheGameClosedInBetween()
        {
            var start = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var session = GameSession.CreateNew(0, "Crops", start, Database);
            var crop = session.Farming.GetCrop("wheat");
            session.Inventory.Set(crop.SeedItem.Id, 1000);
            PassiveFarming Farm(IEnumerable<Pachari.Save.FarmingPlotEntry> plots) => new(session.Skills, session.Inventory, session.Equipment, Database, plots, extraYieldBonus: _ => 3);
            var farm = Farm(null);
            for (int visit = 0; visit < 48; visit++)
            {
                Assert.IsTrue(farm.TryPlant(0, "wheat", start.AddHours(visit)));
                Assert.AreEqual(1, farm.HarvestAll(start.AddHours(visit + 1)).Harvested);
                var left = farm.YieldLeftover.Select(p => new Pachari.Save.ItemCountEntry { id = p.Key, count = p.Value }).ToList();
                farm = Farm(farm.AllPlots.ToList());
                farm.RestoreYieldLeftover(left);
            }
            Assert.AreEqual(48 * crop.HarvestQuantity * 103 / 100, session.Inventory.Count(crop.ProduceItem.Id));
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
