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
    /// <summary>The daily bounties: fixed by the date, fitted to the levels, counted while away, claimed once.</summary>
    public class DailyBountyTests
    {
        private static readonly DateTime Monday = new(2030, 1, 7, 9, 0, 0, DateTimeKind.Local);
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession Player(int level, DateTime day)
        {
            var session = GameSession.CreateNew(0, "Bounty", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            session.Bounties.Tick(day.AddDays(-30)); // anything older than the day under test
            session.Bounties.Tick(day);
            return session;
        }

        [Test]
        public void ThreeJobsAFightAGatheringAndACrafting()
        {
            var jobs = Player(1, Monday).Bounties.Today;
            Assert.AreEqual(3, jobs.Count);
            CollectionAssert.AreEqual(new[] { BountyKind.Fight, BountyKind.Gather, BountyKind.Craft }, jobs.Select(j => j.Kind).ToArray());
            Assert.AreEqual("Gathering", database.Get(jobs[1].SkillId).Group.ToString());
            Assert.AreEqual("Crafting", database.Get(jobs[2].SkillId).Group.ToString());
        }

        [Test]
        public void TheDateAloneDecidesAndEverySkillComesRound()
        {
            var gathers = new System.Collections.Generic.HashSet<string>();
            var crafts = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 30; i++)
            {
                var a = Player(40, Monday.AddDays(i)).Bounties.Today;
                var b = Player(40, Monday.AddDays(i).AddHours(5)).Bounties.Today;
                for (int k = 0; k < 3; k++) Assert.AreEqual((a[k].SkillId, a[k].Goal, a[k].Gold), (b[k].SkillId, b[k].Goal, b[k].Gold), $"day {i} job {k}");
                gathers.Add(a[1].SkillId);
                crafts.Add(a[2].SkillId);
            }
            Assert.AreEqual(5, gathers.Count, "all five gathering skills in turn");
            Assert.AreEqual(7, crafts.Count, "all seven crafting skills in turn");
        }

        [Test]
        public void EachJobTakesTwentyToFortyMinutes()
        {
            foreach (int level in new[] { 1, 10, 30, 60, 99 })
                for (int day = 0; day < 15; day++)
                {
                    var session = Player(level, Monday.AddDays(day));
                    var jobs = session.Bounties.Today;
                    double fight = jobs[0].Goal * 3600.0 / BountyCalendar.KillsPerHour(level) / 60;
                    Assert.That(fight, Is.InRange(17, 43), $"fight at level {level}");
                    foreach (var job in jobs.Skip(1))
                    {
                        var actions = database.Get(job.SkillId).Actions.Where(a => a.RequiredLevel >= job.MinLevel && a.RequiredLevel <= level).ToList();
                        // A bench job counts the time at the bench and the time to get what it uses up.
                        double each = job.Kind == BountyKind.Gather ? actions.Average(a => (double)a.Duration) : session.Bounties.AverageCraftSeconds(job.SkillId, job.MinLevel, level);
                        double minutes = job.Goal * each / 60;
                        Assert.That(minutes, Is.InRange(17, 43), $"{job.SkillId} at level {level}");
                    }
                }
        }

        /// <summary>
        /// No job asks for work that only opens later. At Fishing 4 to 7 only catches of level 4 or more counted once, and the
        /// next water opens at 8. Six days in a row bring every skill.
        /// </summary>
        [Test]
        public void EveryJobCanBeWorkedOnAtOnce()
        {
            var session = Player(1, Monday);
            int day = 1;
            for (int level = 1; level <= 99; level++)
            {
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
                for (int i = 0; i < 6; i++)
                {
                    session.Bounties.Tick(Monday.AddDays(day++));
                    foreach (var job in session.Bounties.Today.Skip(1))
                    {
                        var open = database.Get(job.SkillId).Actions.Where(a => a.RequiredLevel >= job.MinLevel && a.RequiredLevel <= level && !a.IsOneOff).OrderBy(a => a.RequiredLevel).ToList();
                        Assert.IsNotEmpty(open, $"{job.SkillId} at level {level}: only work of level {job.MinLevel} counts, and none is open");
                        StringAssert.Contains(open[0].DisplayName, BountyCalendar.Rule(job, database), $"{job.SkillId} at level {level} names work that is open");
                    }
                }
            }
        }

        /// <summary>
        /// The recipe in the middle fills most of the time of a crafting job. A relic takes a hundred shards and is made only once:
        /// with the ten of them in the average, the job of a smith was done in a third of the 20 to 40 minutes.
        /// </summary>
        [Test]
        public void PiecesThatAreMadeOnlyOnceDoNotMakeAJobSmaller()
        {
            var session = Player(1, Monday);
            var effort = new ItemEffort(database);
            int day = 1;
            foreach (int level in new[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 99 })
            {
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
                for (int i = 0; i < 6; i++)
                {
                    session.Bounties.Tick(Monday.AddDays(day++));
                    var job = session.Bounties.Today[2];
                    var seconds = database.Get(job.SkillId).Actions.Where(a => a.RequiredLevel >= job.MinLevel && a.RequiredLevel <= level && !a.IsOneOff).Select(a => effort.CraftSeconds(a)).OrderBy(s => s).ToList();
                    double part = job.Goal * seconds[seconds.Count / 2] / 60 / BountyCalendar.Minutes(session.Bounties.Day, 2);
                    Assert.That(part, Is.InRange(.55, 1.5), $"{job.SkillId} at level {level}: {job.Goal} pieces");
                }
            }
        }

        [Test]
        public void JobsFitTheLevelsAndPayMoreAsTheyRise()
        {
            var low = Player(5, Monday).Bounties.Today;
            var high = Player(90, Monday).Bounties.Today;
            for (int k = 0; k < 3; k++)
            {
                Assert.Greater(high[k].Gold, low[k].Gold * 50, "gold rises with level");
                Assert.Greater(high[k].MinLevel, low[k].MinLevel, "only work at your level counts");
                Assert.IsNotEmpty(high[k].RewardItemId);
                Assert.IsNotNull(database.FindItem(high[k].RewardItemId), high[k].RewardItemId);
                Assert.Greater(high[k].RewardItemCount, 0);
            }
            Assert.AreEqual("tiny_health_potion", low[0].RewardItemId);
            Assert.AreEqual("divine_health_potion", high[0].RewardItemId, "the best potion Alchemy 88 can brew");
            Assert.AreNotEqual(low[1].RewardItemId, high[1].RewardItemId, "a better find at a higher level");
        }

        [Test]
        public void TheDaysJobsStayPutWhenYouLevelUp()
        {
            var session = Player(10, Monday);
            long gold = session.Bounties.Today[0].Gold;
            session.Skills.SetXp("melee", XpTable.XpForLevel(90));
            session.Bounties.Tick(Monday.AddHours(8));
            Assert.AreEqual(gold, session.Bounties.Today[0].Gold);
            session.Bounties.Tick(Monday.AddDays(1));
            Assert.Greater(session.Bounties.Today[0].Gold, gold, "tomorrow's job fits the new level");
        }

        [Test]
        public void OnlyWorkAtYourLevelCountsAndOnlyInTheJobsSkill()
        {
            var session = Player(60, Monday);
            var gather = session.Bounties.Today[1];
            var skill = database.Get(gather.SkillId);
            var easy = skill.Actions.First(a => a.RequiredLevel < gather.MinLevel);
            var fit = skill.Actions.First(a => a.RequiredLevel >= gather.MinLevel && a.RequiredLevel <= 60);
            session.Bounties.RecordAction(easy, 50);
            Assert.AreEqual(0, gather.Progress, "an easy action does not count");
            session.Bounties.RecordAction(fit, 7);
            Assert.AreEqual(7, gather.Progress);
            var other = database.Skills.First(s => s.Id != gather.SkillId && s.Id != session.Bounties.Today[2].SkillId && s.Group != SkillGroup.Combat && s.Id != "farming");
            session.Bounties.RecordAction(other.Actions.First(a => a.RequiredLevel >= 30), 99);
            Assert.AreEqual(7, gather.Progress, "another skill does not count");
            session.Bounties.RecordAction(fit, 100000);
            Assert.AreEqual(gather.Goal, gather.Progress, "capped at the goal");
        }

        [Test]
        public void FightsCountEnemiesOfTheLevelOrHigher()
        {
            var session = Player(60, Monday);
            var fight = session.Bounties.Today[0];
            var enemies = database.CombatAreas.SelectMany(a => a.Enemies).ToList();
            var weak = enemies.First(e => e.Level < fight.MinLevel);
            var fit = enemies.First(e => e.Level >= fight.MinLevel);
            session.Bounties.RecordKill(weak.Id);
            Assert.AreEqual(0, fight.Progress);
            session.Bounties.RecordKill(fit.Id);
            Assert.AreEqual(1, fight.Progress);
        }

        [Test]
        public void ProgressCountsWhileTheGameIsClosed()
        {
            var day = DateTime.Now; while (BountyCalendar.GatherSkill(BountyCalendar.DayOf(day)) != "woodcutting") day = day.AddDays(1);
            var session = Player(1, day);
            var gather = session.Bounties.Today[1];
            var skill = database.Get(gather.SkillId);
            var action = skill.Actions.First(a => a.RequiredLevel <= 1 && !a.CatchesFromTool && a.Ingredients.Count == 0);
            Assert.IsTrue(session.Runner.TryStart(action));
            var start = DateTime.UtcNow;
            var report = Pachari.Save.OfflineProgress.Apply(session.Runner, session.Skills, session.Inventory, start, start.AddHours(1), session.Combat);
            Assert.Greater(report.Completions, 100);
            Assert.AreEqual(Math.Min(gather.Goal, report.Completions), gather.Progress);
        }

        private GameSession ChoppingAt(DateTime local, int toGo, out Bounty job)
        {
            var session = GameSession.CreateNew(0, "Night", DateTime.UtcNow, database).WithoutPetLuck();
            session.Bounties.Tick(local.AddDays(-30));
            session.Bounties.Tick(local);
            job = session.Bounties.Today[1];
            job.Progress = job.Goal - toGo;
            var action = database.Get(job.SkillId).Actions.First(a => a.RequiredLevel <= 1 && !a.CatchesFromTool && a.Ingredients.Count == 0);
            Assert.IsTrue(session.Runner.TryStart(action));
            return session;
        }

        [Test]
        public void WorkDoneAwayBeforeMidnightCountsForThatDay()
        {
            var evening = new DateTime(2030, 1, 7, 23, 0, 0, DateTimeKind.Local);
            while (BountyCalendar.GatherSkill(BountyCalendar.DayOf(evening)) != "woodcutting") evening = evening.AddDays(1);
            var session = ChoppingAt(evening, 5, out var job);
            long gold = job.Gold;
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(evening.ToUniversalTime())));
            var back = GameSession.FromSave(0, data, database).WithoutPetLuck();
            Assert.AreEqual(job.Goal - 5, back.Bounties.Today[1].Progress, "still last evening until the time away is played out");
            var notes = new AwayNotes(back);
            var report = back.ApplyOfflineProgress(evening.ToUniversalTime(), evening.AddHours(2).ToUniversalTime());
            notes.Finish(report);
            Assert.AreEqual((1, gold), (report.BountiesPaid, report.BountyGoldPaid));
            Assert.AreEqual(BountyCalendar.DayOf(evening) + 1, back.Bounties.Day);
            Assert.AreEqual(1, back.Stats.Get(GameStats.BountiesDone));
            // Cutting the time at midnight changes nothing about the work itself, except that levels gained by then already help.
            var whole = ChoppingAt(evening, 5, out _);
            var plain = OfflineProgress.Apply(whole.Runner, whole.Skills, whole.Inventory, evening.ToUniversalTime(), evening.AddHours(2).ToUniversalTime());
            Assert.That(report.Completions, Is.InRange(plain.Completions, plain.Completions * 1.02));
            Assert.That(report.ItemsGained, Is.InRange(plain.ItemsGained, plain.ItemsGained * 1.02));
            Assert.That(report.XpGained, Is.InRange(plain.XpGained, plain.XpGained * 1.05));
        }

        /// <summary>The same for an evening that is really over: by the time the save is opened the clock has long gone past its midnight.</summary>
        [Test]
        public void ASavedEveningIsPlayedOutBeforeTheNewDayBegins()
        {
            var evening = DateTime.Now.Date.AddHours(-1);
            while (BountyCalendar.GatherSkill(BountyCalendar.DayOf(evening)) != "woodcutting") evening = evening.AddDays(-1);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(ChoppingAt(evening, 5, out var job).ToSaveData(evening.ToUniversalTime())));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = evening.ToUniversalTime().Ticks; // written then, not now
            var back = GameSession.FromSave(0, data, database).WithoutPetLuck();
            Assert.AreEqual((data.bountyDay, job.Goal - 5), (back.Bounties.Day, back.Bounties.Today[1].Progress), "still that evening until the time away is played out");
            back.ApplyOfflineProgress(evening.ToUniversalTime(), DateTime.UtcNow);
            Assert.AreEqual(1, back.Stats.Get(GameStats.BountiesDone), "the last five logs before midnight ended the job, and it was paid");
            Assert.AreEqual(BountyCalendar.DayOf(DateTime.Now), back.Bounties.Day);
        }

        /// <summary>Two midnights on the way: the day between them has jobs of its own, and the work of that day fills and pays them.</summary>
        [Test]
        public void ADayThatPassesWholeWhileAwayHasItsOwnJobs()
        {
            var evening = DateTime.Now.Date.AddDays(-1).AddHours(-1);
            while (BountyCalendar.GatherSkill(BountyCalendar.DayOf(evening) + 1) != "woodcutting") evening = evening.AddDays(-1);
            var session = Player(60, evening);
            var action = database.Get("woodcutting").Actions.Where(a => a.RequiredLevel <= 60 && a.Ingredients.Count == 0).OrderBy(a => a.RequiredLevel).Last();
            Assert.IsTrue(session.Runner.TryStart(action));
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(evening.ToUniversalTime())));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = evening.ToUniversalTime().Ticks; // written then, not now
            var back = GameSession.FromSave(0, data, database).WithoutPetLuck();
            var notes = new AwayNotes(back);
            var report = back.ApplyOfflineProgress(evening.ToUniversalTime(), back.TimeMark.Observe(DateTime.UtcNow));
            notes.Finish(report);
            Assert.AreEqual(1, report.BountiesPaid, "the gathering job of the day in between, and no other");
            Assert.Greater(report.BountyGoldPaid, 0);
            Assert.AreEqual(1, back.Stats.Get(GameStats.BountiesDone));
            Assert.AreEqual(BountyCalendar.DayOf(DateTime.Now), back.Bounties.Day);
        }

        [Test]
        public void WorkDoneAwayAfterMidnightCountsForTheNewDay()
        {
            var evening = new DateTime(2030, 1, 7, 23, 59, 0, DateTimeKind.Local);
            while (BountyCalendar.GatherSkill(BountyCalendar.DayOf(evening)) != "woodcutting") evening = evening.AddDays(1);
            var session = ChoppingAt(evening, 1000, out var job);
            job.Progress = 0;
            session.ApplyOfflineProgress(evening.ToUniversalTime(), evening.AddHours(1).ToUniversalTime());
            Assert.Less(job.Progress, 30, "one minute of it was that day");
            Assert.AreEqual(0, session.Stats.Get(GameStats.BountiesDone));
            Assert.AreEqual(0, session.Bounties.Today[1].Progress, "today's gathering is another skill");
        }

        [Test]
        public void AFullBankAtMidnightKeepsTheRewardItemWaiting()
        {
            var session = Player(30, Monday);
            var job = session.Bounties.Today[1];
            job.Progress = job.Goal;
            foreach (var item in database.AllItems.Where(i => i.Id != job.RewardItemId))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            Assume.That(session.Inventory.CanAdd(job.RewardItemId), Is.False);
            session.Bounties.Tick(Monday.AddDays(1));
            Assert.IsTrue(session.Bounties.LastPaidItemsWait);
            Assert.AreEqual(0, session.Inventory.Count(job.RewardItemId));
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            back.Inventory.Set(back.Inventory.All.First().Key, 0);
            back.Trade.Tick(); // the next frame
            Assert.AreEqual(job.RewardItemCount, back.Inventory.Count(job.RewardItemId));
        }

        [Test]
        public void ClaimingPaysOnceAndAllThreeAddABonus()
        {
            var session = Player(30, Monday);
            var jobs = session.Bounties.Today;
            long gold = session.Gold;
            Assert.IsFalse(session.Bounties.TryClaim(0), "not finished yet");
            for (int i = 0; i < 3; i++)
            {
                jobs[i].Progress = jobs[i].Goal;
                int before = (int)session.Inventory.Count(jobs[i].RewardItemId);
                Assert.IsTrue(session.Bounties.TryClaim(i));
                Assert.IsFalse(session.Bounties.TryClaim(i), "only once");
                Assert.AreEqual(before + jobs[i].RewardItemCount, session.Inventory.Count(jobs[i].RewardItemId));
            }
            long expected = jobs.Sum(j => j.Gold);
            Assert.AreEqual(gold + expected + expected * DailyBounties.BonusPercent / 100, session.Gold);
            Assert.IsTrue(session.Bounties.AllClaimed);
            Assert.AreEqual(3, session.Stats.Get(GameStats.BountiesDone));
            Assert.AreEqual(1, session.Stats.Get(GameStats.BountyDays));
        }

        [Test]
        public void AFullBankKeepsTheRewardSafe()
        {
            var session = Player(30, Monday);
            var job = session.Bounties.Today[1];
            job.Progress = job.Goal;
            int n = 0;
            foreach (var item in database.AllItems.Where(i => i.Id != job.RewardItemId))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            Assume.That(session.Inventory.CanAdd(job.RewardItemId), Is.False);
            long gold = session.Gold;
            Assert.IsFalse(session.Bounties.TryClaim(1));
            Assert.AreEqual(gold, session.Gold);
            Assert.IsFalse(job.Claimed);
            Assert.AreEqual(0, n);
        }

        [Test]
        public void MissingADayCostsNothingAndANewDayStartsFresh()
        {
            var session = Player(30, Monday);
            session.Bounties.Today[0].Progress = 3;
            session.Bounties.Tick(Monday.AddDays(4));
            Assert.AreEqual(0, session.Bounties.Today[0].Progress);
            Assert.IsFalse(session.Bounties.Today.Any(j => j.Claimed));
            Assert.AreEqual(BountyCalendar.DayOf(Monday.AddDays(4)), session.Bounties.Day);
        }

        [Test]
        public void ASetBackClockKeepsTheDaysJobsSoTheyCannotBeDoneAgain()
        {
            var session = Player(30, Monday);
            session.Bounties.Today[1].Progress = session.Bounties.Today[1].Goal;
            Assert.IsTrue(session.Bounties.TryClaim(1));
            session.Bounties.Tick(Monday.AddDays(-2));
            Assert.IsTrue(session.Bounties.Today[1].Claimed);
            Assert.AreEqual(BountyCalendar.DayOf(Monday), session.Bounties.Day);
        }

        [Test]
        public void JobsSurviveASaveAndAnOldSaveGetsNewOnes()
        {
            var session = GameSession.CreateNew(0, "Save", DateTime.UtcNow, database);
            var jobs = session.Bounties.Today;
            jobs[2].Progress = 4;
            jobs[0].Progress = jobs[0].Goal;
            session.Bounties.TryClaim(0);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            Assert.AreEqual(session.Bounties.Day, back.Bounties.Day);
            for (int k = 0; k < 3; k++)
                Assert.AreEqual((jobs[k].Kind, jobs[k].SkillId, jobs[k].Goal, jobs[k].Progress, jobs[k].Gold, jobs[k].RewardItemId, jobs[k].Claimed),
                    (back.Bounties.Today[k].Kind, back.Bounties.Today[k].SkillId, back.Bounties.Today[k].Goal, back.Bounties.Today[k].Progress,
                     back.Bounties.Today[k].Gold, back.Bounties.Today[k].RewardItemId, back.Bounties.Today[k].Claimed));

            var old = JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":9}");
            Assert.AreEqual(3, GameSession.FromSave(0, old, database).Bounties.Today.Count(j => j != null));

            data.bountyDay -= 1; // saved yesterday
            Assert.AreEqual(0, GameSession.FromSave(0, data, database).Bounties.Today[2].Progress);
        }

        [Test]
        public void JobsAreInSkillsThePlayerHasReallyTrained()
        {
            for (int day = 0; day < 30; day++)
            {
                var session = GameSession.CreateNew(0, "Bounty", DateTime.UtcNow, database).WithoutPetLuck();
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(1));
                session.Skills.SetXp("mining", XpTable.XpForLevel(60));
                session.Skills.SetXp("fishing", XpTable.XpForLevel(31));
                session.Skills.SetXp("smithing", XpTable.XpForLevel(50));
                session.Skills.SetXp("cooking", XpTable.XpForLevel(25));
                session.Bounties.Tick(Monday.AddDays(day - 30));
                session.Bounties.Tick(Monday.AddDays(day));
                var jobs = session.Bounties.Today;
                CollectionAssert.Contains(new[] { "mining", "fishing" }, jobs[1].SkillId, $"day {day}");
                CollectionAssert.Contains(new[] { "smithing", "cooking" }, jobs[2].SkillId, $"day {day}");
            }
        }

        [Test]
        public void TheLineNamesAPlaceOrRecipeWhereTheLevelCounts()
        {
            var jobs = Player(40, Monday).Bounties.Today;
            string fight = BountyCalendar.Rule(jobs[0], database);
            StringAssert.Contains($"level {jobs[0].MinLevel} or more", fight);
            StringAssert.Contains("for example in ", fight);
            StringAssert.Contains("for example ", BountyCalendar.Rule(jobs[1], database));
            StringAssert.DoesNotContain(" - ", fight);
        }
    }
}
