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

        /// <summary>The clock was a year ahead, by mistake or by a trick, and is right again: nobody waits a year for the wheat.</summary>
        [Test]
        public void CropsOfAClockThatWasFarAheadAreRipeAfterThreeDaysAndTheTimeTheyGrow([Values] bool plantedThen)
        {
            var ahead = Player();
            ahead.Inventory.Add("wheat_seed", 50);
            var wrong = DateTime.UtcNow.AddYears(1);
            Assert.IsTrue(ahead.Farming.TryPlant(0, "wheat", plantedThen ? wrong : DateTime.UtcNow));
            ahead.Farming.Tick(wrong.AddMinutes(1)); // a crop from before is brought in many times here
            var data = ahead.ToSaveData(wrong.AddMinutes(1));

            var session = GameSession.FromSave(0, data, database);
            long growth = session.Farming.GetPlot(0).growthDurationTicks;
            Assert.Greater(growth, 0);
            session.ApplyOfflineProgress(data.LastSavedUtc, session.TimeMark.Observe(DateTime.UtcNow));
            session.Farming.Tick(session.CropTimeUtc);
            Assert.LessOrEqual(session.TimeUntilRipe(0, session.CropTimeUtc).Ticks, growth);
            Assert.AreEqual(ahead.Skills.GetXp("farming"), session.Skills.GetXp("farming"), "no time went by, so nothing grew");
            Assert.AreEqual("wheat", session.Farming.GetPlot(0).cropId);
            long wheat = session.Inventory.Count("wheat");
            var later = DateTime.UtcNow.AddDays(ClockMark.MaxWaitDays).AddTicks(growth).AddMinutes(1);
            session.Farming.Tick(session.TimeMark.Observe(later));
            Assert.Greater(session.Inventory.Count("wheat"), wheat);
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
