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
    /// <summary>The latest time seen on the clock: a clock put back and forward again pays nothing twice, and never locks anyone out for long.</summary>
    public class ClockMarkTests
    {
        private static readonly DateTime Start = new(2030, 3, 6, 10, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [Test]
        public void ABackwardsClockStandsStillInsteadOfRunningTwice()
        {
            var mark = new ClockMark();
            Assert.AreEqual(Start, mark.Observe(Start));
            Assert.AreEqual(Start.AddHours(5), mark.Observe(Start.AddHours(5)));
            Assert.AreEqual(Start.AddHours(5), mark.Observe(Start.AddHours(1)), "behind: it waits");
            Assert.AreEqual(Start.AddHours(5), mark.Observe(Start.AddDays(-2)));
            Assert.AreEqual(Start.AddHours(6), mark.Observe(Start.AddHours(6)), "and goes on once the clock has caught up");
        }

        [Test] public void AClockOnceFarAheadWaitsAtMostThreeDays() => Cases.Run(this);
        private void AClockOnceFarAheadWaitsAtMostThreeDays([Values(4, 40, 4000)] int daysAhead)
        {
            var mark = new ClockMark();
            mark.Observe(Start.AddDays(daysAhead));
            var seen = mark.Observe(Start);
            Assert.LessOrEqual((seen - Start).TotalDays, ClockMark.MaxWaitDays + 1e-9);
            Assert.AreEqual(Start.AddDays(ClockMark.MaxWaitDays + 1), mark.Observe(Start.AddDays(ClockMark.MaxWaitDays + 1)), "after the limit it runs normally");
            var again = new ClockMark();
            again.Restore(mark.Ticks);
            Assert.AreEqual(mark.Ticks, again.Ticks);
        }

        private GameSession Player()
        {
            var session = GameSession.CreateNew(0, "Clock", Start, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(30));
            session.Bounties.Tick(Start.ToLocalTime());
            return session;
        }

        private static void Finish(GameSession session, int index)
        {
            var job = session.Bounties.Today[index];
            job.Progress = job.Goal;
        }

        [Test] public void AClaimedDayStaysClaimedWhenTheClockGoesBackAndComesAgain() => Cases.Run(this);
        private void AClaimedDayStaysClaimedWhenTheClockGoesBackAndComesAgain([Values(1, 3, 9, 4000)] int daysBack)
        {
            var session = Player();
            Finish(session, 1);
            long before = session.Gold;
            Assert.IsTrue(session.Bounties.TryClaim(1));
            long paid = session.Gold - before;
            Assert.Greater(paid, 0);
            long day = session.Bounties.Day;

            session.Bounties.Tick(Start.ToLocalTime().AddDays(-daysBack));
            session.Bounties.Tick(Start.ToLocalTime().AddHours(1));
            Assert.AreEqual(day, session.Bounties.Day);
            Finish(session, 1);
            Assert.IsTrue(session.Bounties.Today[1].Claimed);
            Assert.IsFalse(session.Bounties.TryClaim(1));
            Assert.AreEqual(before + paid, session.Gold, "paid once");
        }

        [Test]
        public void ADayShownAgainByAClockFarBackKeepsWhatWasPaidAndSurvivesASave()
        {
            var session = Player();
            Finish(session, 1);
            session.Bounties.TryClaim(1);
            // The clock goes years back (the limit forgets the high-water mark) and returns.
            session.Bounties.Tick(Start.ToLocalTime().AddDays(-4000));
            session.Bounties.Tick(Start.ToLocalTime().AddHours(2));
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(Start.AddHours(2)))), database);
            Assert.IsTrue(again.Bounties.Today[1].Claimed);
            Assert.IsFalse(again.Bounties.Today[0].Claimed);
        }

        [Test]
        public void TheSaveKeepsTheMarkAndTimeAwayNeverCountsTwice()
        {
            var session = Player();
            session.ToSaveData(Start.AddHours(10));
            var data = session.ToSaveData(Start.AddHours(4)); // the clock was put back four hours
            Assert.AreEqual(Start.AddHours(10).Ticks, data.lastSavedUtcTicks);
            Assert.AreEqual(Start.AddHours(10).Ticks, data.clockMarkUtcTicks);
            // An old save without the field still loads, and takes its save time as the mark (at most three days ahead).
            data.clockMarkUtcTicks = 0;
            var old = GameSession.FromSave(0, data, database);
            Assert.Greater(old.TimeMark.Ticks, 0);
            Assert.LessOrEqual(old.TimeMark.Ticks, DateTime.UtcNow.AddDays(ClockMark.MaxWaitDays).Ticks, "a stamp years ahead waits three days at most");
        }

        [Test]
        public void CropsPlantedAfterTheClockWasPutBackDoNotRipenByOpeningTheGameAgain()
        {
            // The clock was two days ahead once, the profile was played and saved, and then the clock was put right.
            var ahead = Player();
            ahead.Inventory.Add("wheat_seed", 50);
            var data = ahead.ToSaveData(DateTime.UtcNow.AddDays(2));
            for (int opened = 0; opened < 3; opened++)
            {
                var session = GameSession.FromSave(0, data, database);
                session.ApplyOfflineProgress(data.LastSavedUtc, session.TimeMark.Observe(DateTime.UtcNow));
                Assert.AreEqual(ahead.Skills.GetXp("farming"), session.Skills.GetXp("farming"), "no time went by, so nothing grew");
                session.Farming.ClearPlot(0);
                Assert.IsTrue(session.Farming.TryPlant(0, "wheat", session.CropTimeUtc));
                Assert.Greater(session.TimeUntilRipe(0, session.CropTimeUtc).TotalMinutes, 1);
                data = session.ToSaveData(DateTime.UtcNow);
            }
        }

        /// <summary>
        /// A farmer with wheat on the first plot, who harvests it and plants it again at every look, at a PC whose clock is put where the test wants it. The game stays open all the while, or it is closed
        /// each time before the clock changes and opened again after it.
        /// </summary>
        private sealed class FarmPc
        {
            private readonly ClockMarkTests tests;
            private readonly bool closes;
            private DateTime clock;
            public GameSession Session { get; private set; }
            public long Harvests => Session.Statistics.ForSkill("farming").ActionsCompleted;
            public FarmingPlotEntry Plot => Session.Farming.GetPlot(0);

            public FarmPc(ClockMarkTests tests, DateTime clock, bool closes)
            {
                (this.tests, this.clock, this.closes) = (tests, clock, closes);
                Session = tests.Player().WithoutPetLuck();
                Session.TimeMark.Restore(0); // Player() lives in 2030
                // A new planting grows at the speed of now. At the highest level and without a new companion no harvest changes that speed, so two farmers can be compared.
                Session.Skills.SetXp("farming", XpTable.XpForLevel(99));
                Session.Inventory.Add("wheat_seed", 100_000);
                Assert.IsTrue(Session.Farming.TryPlant(0, "wheat", Session.TimeMark.Observe(clock)));
                Session.TickFarming(clock); // the next frame
            }

            public void Go(DateTime to)
            {
                if (closes)
                {
                    var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Session.ToSaveData(clock)));
                    Session = GameSession.FromSave(0, data, tests.database).WithoutPetLuck();
                    Session.TimeMark.Restore(data.lastSavedUtcTicks); // FromSave looked at the real clock
                    var now = Session.TimeMark.Observe(to);
                    Session.ApplyOfflineProgress(data.AwaySince(now), now);
                }
                clock = to;
                Session.TickFarming(to);
                var seen = Session.TimeMark.Observe(to);
                if (Session.Farming.Harvest(0, seen).Harvested > 0) Assert.IsTrue(Session.Farming.TryPlant(0, "wheat", seen));
            }

            public void PlantAgain()
            {
                Assert.IsTrue(Session.Farming.ClearPlot(0));
                Assert.IsTrue(Session.Farming.TryPlant(0, "wheat", Session.TimeMark.Observe(clock)));
            }
        }

        /// <summary>The clock was a year ahead, by mistake or by a trick, and is right again: nobody waits a year for the wheat.</summary>
        [Test] public void AfterAClockThatWasFarAheadTheCropsAreRipeInThreeDaysAndTheTimeTheyGrow() => Cases.Run(this);
        private void AfterAClockThatWasFarAheadTheCropsAreRipeInThreeDaysAndTheTimeTheyGrow([Values] bool closes, [Values] bool plantedThen)
        {
            DateTime right = DateTime.UtcNow, ahead = right.AddYears(1);
            var pc = new FarmPc(this, plantedThen ? ahead : right, closes);
            pc.Go(ahead.AddMinutes(1)); // a crop from before is ripe here
            long harvests = pc.Harvests, growth = pc.Plot.growthDurationTicks;
            for (int hour = 0; hour <= 70; hour += 5)
            {
                pc.Go(right.AddHours(hour));
                Assert.AreEqual(harvests, pc.Harvests, "no time went by, so nothing grew");
                Assert.LessOrEqual(pc.Session.TimeUntilRipe(0, pc.Session.TimeMark.Observe(right.AddHours(hour))).Ticks, growth, "what the page says");
            }
            var believed = right.AddDays(ClockMark.MaxWaitDays).AddMinutes(10);
            pc.Go(believed);
            Assert.AreEqual(harvests, pc.Harvests);
            Assert.AreEqual("wheat", pc.Plot.cropId);
            Assert.LessOrEqual(pc.Plot.nextHarvestUtcTicks, believed.Ticks + growth);
            pc.Go(believed.AddTicks(growth).AddMinutes(1));
            Assert.AreEqual(harvests + 1, pc.Harvests);
        }

        /// <summary>A PC with an empty battery starts in an old year and has the right time a few minutes later, ten times.</summary>
        [Test] public void AClockThatIsFarBehindForAWhilePaysNoHarvestOfThoseYears() => Cases.Run(this);
        private void AClockThatIsFarBehindForAWhilePaysNoHarvestOfThoseYears([Values] bool closes, [Values(2, 40, 2200)] int daysBehind)
        {
            var start = DateTime.UtcNow;
            FarmPc pc = new(this, start, closes), other = new(this, start, false); // the other one's clock is never wrong
            for (int time = 1; time <= 10; time++)
            {
                var right = start.AddMinutes(47 * time);
                for (int minute = 0; minute < 5; minute++) pc.Go(right.AddDays(-daysBehind).AddMinutes(minute));
                pc.Go(right.AddMinutes(5));
                other.Go(right.AddMinutes(5));
                Assert.AreEqual(other.Harvests, pc.Harvests, $"time {time}");
                Assert.AreEqual(other.Plot.nextHarvestUtcTicks, pc.Plot.nextHarvestUtcTicks, 6 * TimeSpan.TicksPerMinute, $"time {time}: this farmer looks up to five minutes sooner");
            }
            Assert.Greater(pc.Harvests, 5, "and the wheat did grow");
        }

        [Test] public void ACropPlantedWhileTheClockIsFarBehindGrowsLikeAnyOther() => Cases.Run(this);
        private void ACropPlantedWhileTheClockIsFarBehindGrowsLikeAnyOther([Values] bool closes, [Values(4, 40, 2200)] int daysBehind)
        {
            var start = DateTime.UtcNow;
            FarmPc pc = new(this, start, closes), other = new(this, start, false);
            foreach (var one in new[] { pc, other }) one.Go(start.AddMinutes(1));
            pc.Go(start.AddMinutes(2).AddDays(-daysBehind));
            foreach (var one in new[] { pc, other }) one.PlantAgain();
            for (int minute = 3; minute <= 300; minute += 9)
            {
                foreach (var one in new[] { pc, other }) one.Go(start.AddMinutes(minute));
                Assert.AreEqual(other.Harvests, pc.Harvests, 1, $"minute {minute}");
            }
            Assert.Greater(pc.Harvests, 5);
        }

        /// <summary>Two weeks on a PC whose clock is a year behind, then a day at the right one, five times: every day is paid once.</summary>
        [Test] public void WeeksOnAClockThatIsFarBehindArePaidOnce() => Cases.Run(this);
        private void WeeksOnAClockThatIsFarBehindArePaidOnce([Values] bool closes)
        {
            var time = DateTime.UtcNow;
            FarmPc pc = new(this, time, closes), other = new(this, time, false);
            for (int round = 0; round < 5; round++)
                for (int look = 0; look < 45; look++)
                {
                    time = time.AddHours(8);
                    bool wrong = look < 42;
                    pc.Go(wrong ? time.AddDays(-365) : time);
                    other.Go(time);
                    if (!wrong) Assert.That(pc.Harvests, Is.InRange(other.Harvests - 11 * (round + 1), other.Harvests), $"round {round}: never more, and less only for the three days in which the clock is not believed");
                }
            Assert.Greater(pc.Harvests, 5 * 33, "one at nearly every look");
        }

        [Test] public void AClockPutAYearAheadAndBackTenTimesPaysOneCropATime() => Cases.Run(this);
        private void AClockPutAYearAheadAndBackTenTimesPaysOneCropATime([Values] bool closes, [Values(0, 4)] int daysBetween)
        {
            var right = DateTime.UtcNow;
            var pc = new FarmPc(this, right, closes);
            long year = 0;
            for (int time = 0; time < 10; time++)
            {
                var now = right.AddDays(daysBetween * time).AddMinutes(time);
                pc.Go(now.AddYears(1));
                if (time == 0) year = pc.Harvests;
                pc.Go(now);
            }
            Assert.AreEqual(1, year, "a whole year ripens what stands there, once");
            Assert.LessOrEqual(pc.Harvests, daysBetween == 0 ? 10 : 20);
        }

        /// <summary>Being away right after the clock was put right is paid, less the three days of waiting.</summary>
        [Test] public void TimeAwayAfterAClockThatWasFarAheadIsPaid() => Cases.Run(this);
        private void TimeAwayAfterAClockThatWasFarAheadIsPaid([Values] bool closes)
        {
            var right = DateTime.UtcNow;
            FarmPc pc = new(this, right, closes), other = new(this, right, false);
            pc.Go(right.AddYears(1));
            pc.Go(right);
            long before = pc.Harvests;
            pc.Go(right.AddDays(10));
            other.Go(right.AddDays(10 - ClockMark.MaxWaitDays));
            Assert.AreEqual((1L, 1L), (other.Harvests, pc.Harvests - before));
        }

        /// <summary>Opened again and again within a few minutes, each second time on a clock that is far behind: hardly any time away, and the meal lasts.</summary>
        [Test] public void EachChangeToAClockFarBehindAndBackPaysNoTimeAway() => Cases.Run(this);
        private void EachChangeToAClockFarBehindAndBackPaysNoTimeAway([Values(4, 10, 2200)] int daysBehind)
        {
            var start = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Clock", start, database);
            Assert.IsTrue(session.Runner.TryStart(database.Get("mining").Actions.First(a => a != null && a.RequiredLevel == 1)));
            var data = session.ToSaveData(start);
            (data.foodBuffSkillId, data.foodBuffXpPercent, data.foodBuffRemainingSeconds) = ("mining", 10, 1800);
            double paid = 0;
            for (int time = 1; time <= 20; time++)
            {
                var clock = start.AddSeconds(20 * time).AddDays(time % 2 == 1 ? -daysBehind : 0);
                var opening = new ProfileOpening(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database, clock, null);
                Assert.IsTrue(opening.Count(clock, null));
                paid += opening.Report.TimeApplied.TotalMinutes;
                data = opening.Session.ToSaveData(clock);
            }
            Assert.LessOrEqual(paid, 7);
            Assert.Greater(data.foodBuffRemainingSeconds, 1200);
        }

        /// <summary>Older versions left crops months away when the clock had been far ahead. They come closer once the clock has caught up.</summary>
        [Test] public void ACropThatAnOlderVersionLeftMonthsAwayComesCloser() => Cases.Run(this);
        private void ACropThatAnOlderVersionLeftMonthsAwayComesCloser([Values(0, 2)] int daysToWait)
        {
            var now = DateTime.UtcNow;
            var data = new FarmPc(this, now, false).Session.ToSaveData(now);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = now.AddDays(daysToWait).Ticks;
            var plot = data.farmingPlots[0];
            long growth = plot.growthDurationTicks;
            plot.nextHarvestUtcTicks = now.AddDays(300).Ticks;
            data.farmingPlots[0] = plot;
            var session = GameSession.FromSave(0, data, database);
            long Left(DateTime at)
            {
                session.TickFarming(at);
                return session.Farming.GetPlot(0).nextHarvestUtcTicks - at.Ticks;
            }
            for (int day = 0; day < daysToWait; day++) Assert.Greater(Left(now.AddDays(day)), growth, "the clock is behind, so nobody knows which time was wrong");
            Assert.LessOrEqual(Left(now.AddDays(daysToWait).AddMinutes(1)), growth);
        }

        /// <summary>However long the player is away, or however wrong the clock was: a plot is ripe once.</summary>
        [Test] public void AYearAwayGivesOneHarvest() => Cases.Run(this);
        private void AYearAwayGivesOneHarvest([Values] bool closes)
        {
            var start = DateTime.UtcNow;
            FarmPc hour = new(this, start, closes), year = new(this, start, closes);
            hour.Go(start.AddHours(1));
            year.Go(start.AddYears(1));
            Assert.AreEqual((1L, 1L), (hour.Harvests, year.Harvests));
            Assert.AreEqual(hour.Session.Skills.GetXp("farming"), year.Session.Skills.GetXp("farming"));
        }

        [Test]
        public void AWeekSavedFarAheadByAWrongClockIsTakenAsCorrectedWithoutPaying()
        {
            var session = RaidSimulation.Crafted(database, 95);
            var clock = new TowerSimulation.Clock { LocalNow = new DateTime(2026, 12, 16, 12, 0, 0) };
            session.Tower.Clock = clock;
            var data = session.ToSaveData(DateTime.UtcNow);
            data.towerWeek = TowerCatalog.WeekOf(clock.LocalNow) + 365; // a year ahead
            data.towerBest = 12;
            var later = GameSession.FromSave(0, data, database);
            later.Tower.Clock = clock;
            long gold = later.Gold;
            later.Tower.Enter();
            Assert.AreEqual(gold, later.Gold, "nothing paid for a week that never came");
            later.Tower.Leave();
            clock.LocalNow = clock.LocalNow.AddDays(8);
            later.Tower.Enter(); // the next real week works again: week bookkeeping follows the clock
            Assert.AreEqual(0, later.Tower.WeekBest);
        }
    }
}
