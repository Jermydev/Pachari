using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>The camp's daily goals: which are on, who they count for, what they pay, and what can't be cheated.</summary>
    public partial class CampCoopTests
    {
        /// <summary>A player with an open profile in (or out of) a pretend camp.</summary>
        private sealed class Camper
        {
            public FakeLobby Lobby;
            public CampGoalSync Sync;
            public GameSession Session;
            public int Rewards;
            public CampGoals Goals => Session.Goals;

            public void Work(int goal, int actions)
            {
                var skill = Database().Get(Goals.Goals[goal].SkillId);
                Goals.RecordAction(skill.Actions.First(a => a.RequiredLevel <= 1), actions);
            }
        }

        private static Camper JoinCamp(Net net, ulong id, GameSession session = null)
        {
            var camper = new Camper { Lobby = net.Join(id).lobby, Session = session ?? GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database()) };
            camper.Goals.Rewarded += _ => camper.Rewards++;
            camper.Sync = new CampGoalSync(camper.Lobby);
            camper.Sync.SetGoals(camper.Goals);
            return camper;
        }

        private static void Talk(Net net, params Camper[] campers)
        {
            for (int i = 0; i < 3; i++)
            {
                foreach (var camper in campers) camper.Sync.Tick(CampGoalSync.RepeatSeconds);
                net.Deliver();
            }
        }

        /// <summary>A full camp counts for the host and for every guest, as soon as the last place is taken, and it is kept.</summary>
        [Test]
        public void AFullCampIsAnAchievementForEverybodyInIt()
        {
            const string id = "camp_full";
            StringAssert.Contains("three other players", AchievementCatalog.Find(id).Text);
            Assert.AreEqual(3 + 1, CampSeats.Count, "the text says how many there are");
            bool Has(Camper camper) { camper.Session.Achievements.Check(); return camper.Session.Achievements.IsEarned(id); }

            var net = new Net();
            var campers = new List<Camper> { JoinCamp(net, 1) };
            var gone = JoinCamp(net, 9);
            net.Leave(gone.Lobby); // known from before, but not here any more
            while (campers.Count < CampSeats.Count - 1) campers.Add(JoinCamp(net, (ulong)campers.Count + 1));
            Talk(net, campers.ToArray());
            foreach (var camper in campers)
            {
                Assert.AreEqual(CampSeats.Count - 1, camper.Goals.PlayersHere);
                Assert.IsFalse(Has(camper), "one place is free");
            }
            Assert.IsFalse(Has(gone));

            campers.Add(JoinCamp(net, 4));
            Assert.AreEqual(1, campers.Count(c => c.Lobby.IsHost));
            foreach (var camper in campers) Assert.IsTrue(Has(camper), camper.Session.ProfileName);
            Assert.IsFalse(Has(gone));

            net.Leave(campers[3].Lobby);
            foreach (var camper in campers)
            {
                var data = UnityEngine.JsonUtility.FromJson<Pachari.Save.SaveData>(UnityEngine.JsonUtility.ToJson(camper.Session.ToSaveData(DateTime.UtcNow)));
                var back = GameSession.FromSave(0, data, Database());
                Assert.AreEqual(1, back.Stats.Get(GameStats.FullCamps), "still there after loading");
                Assert.IsTrue(back.Achievements.IsEarned(id));
                data.achievementsEarned.Remove(id);
                back = GameSession.FromSave(0, data, Database());
                back.Achievements.Check();
                Assert.IsTrue(back.Achievements.IsEarned(id), "by its own counter");
            }
        }

        [Test]
        public void GoalsChangeEveryDayAndCoverEverySharedSkill()
        {
            var db = Database();
            long today = CampGoalCalendar.DayOf(DateTime.UtcNow);
            var seen = new HashSet<string>();
            for (long day = today; day < today + 30; day++)
            {
                var skills = CampGoalCalendar.For(day).Select(g => g.SkillId).ToList();
                Assert.AreEqual(CampGoals.Count, skills.Distinct().Count());
                CollectionAssert.IsEmpty(skills.Intersect(CampGoalCalendar.For(day + 1).Select(g => g.SkillId)), "nothing twice in a row");
                foreach (string skill in skills)
                {
                    Assert.IsTrue(CampTraining.IsShared(skill), skill);
                    Assert.IsTrue(db.Get(skill).Actions.Any(a => a.RequiredLevel <= 1), skill + " must be open to a new player");
                    seen.Add(skill);
                }
            }
            Assert.AreEqual(db.Skills.Count(s => CampTraining.IsShared(s.Id)), seen.Count);
            var noon = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(12, CampGoalCalendar.UntilNext(noon).TotalHours, 0.001);
            Assert.AreEqual(CampGoalCalendar.DayOf(noon) + 1, CampGoalCalendar.DayOf(noon.AddHours(12)));
        }

        [Test]
        public void TheCampFinishesAGoalTogetherAndEachIsPaidOnce()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            Talk(net, host, guest);
            int target = host.Goals.Target(0), half = target / 2;
            Assert.AreEqual(host.Goals.Goals[0].PerPlayer * 2, target);
            Assert.AreEqual(target, guest.Goals.Target(0));

            host.Work(0, half);
            guest.Work(0, half - 1);
            Talk(net, host, guest);
            Assert.AreEqual(target - 1, host.Goals.Total(0));
            Assert.AreEqual(target - 1, guest.Goals.Total(0), "both see the same progress");
            Assert.AreEqual(0, host.Rewards + guest.Rewards);

            guest.Work(0, 1);
            Talk(net, host, guest);
            guest.Work(0, 500);
            Talk(net, host, guest);
            Assert.AreEqual(1, host.Rewards);
            Assert.AreEqual(1, guest.Rewards);
            foreach (var player in new[] { host, guest })
            {
                Assert.AreEqual(CampGoals.BonusXpPercent, player.Session.ExtraXpBonusPercent("mining"));
                foreach (string skill in new[] { "farming", "melee", "defence" }) Assert.AreEqual(0, player.Session.ExtraXpBonusPercent(skill), skill);
                player.Goals.Tick(CampGoals.BonusSecondsPerGoal + 1, DateTime.UtcNow);
                Assert.AreEqual(0, player.Session.ExtraXpBonusPercent("mining"), "over after an hour");
            }
        }

        [Test]
        public void APlayerWhoDoesNothingIsNotPaidUntilTheyDoTheirPart()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), idler = JoinCamp(net, 2);
            host.Work(0, 5000);
            Talk(net, host, idler);
            Assert.AreEqual(1, host.Rewards);
            Assert.IsTrue(idler.Goals.IsReached(0));
            Assert.AreEqual(0, idler.Rewards);
            int part = idler.Goals.Goals[0].OwnPart;
            idler.Work(0, part - 1);
            Talk(net, host, idler);
            Assert.AreEqual(0, idler.Rewards);
            idler.Work(0, 1);
            Assert.AreEqual(1, idler.Rewards, "late, but they did their part");
        }

        [Test]
        public void WorkDoneAloneIsNoneOfTheCamps()
        {
            var net = new Net();
            var alone = JoinCamp(net, 1);
            alone.Work(0, 5000);
            Assert.AreEqual(0, alone.Goals.Own(0), "a camp of one");
            var guest = JoinCamp(net, 2);
            alone.Work(0, 10);
            Assert.AreEqual(10, alone.Goals.Own(0));
            Assert.AreEqual(10, alone.Goals.Total(0), "the camp starts from nothing");
            net.Leave(guest.Lobby);
            alone.Work(0, 10);
            guest.Work(0, 10);
            Assert.AreEqual(10, alone.Goals.Own(0));
            Assert.AreEqual(0, guest.Goals.Own(0));
        }

        private static void Look(Camper camper) => camper.Goals.Tick(.1f, DateTime.UtcNow);

        [Test]
        public void AloneEachGoalIsOnePlayersPartForAQuarterOfTheReward()
        {
            for (long day = 0; day < 30; day++)
                foreach (var goal in CampGoalCalendar.For(day))
                    Assert.AreEqual(goal.OwnPart / (double)goal.PerPlayer, CampGoals.BonusSecondsAlone / CampGoals.BonusSecondsPerGoal, .001, "smaller by the same measure");
            var alone = JoinCamp(new Net(), 1);
            for (int i = 0; i < CampGoals.Count; i++)
            {
                int part = alone.Goals.TargetAlone(i);
                Assert.AreEqual(alone.Goals.Goals[i].OwnPart, part);
                alone.Work(i, part - 1);
                Look(alone);
                Assert.AreEqual(i, alone.Rewards);
                alone.Work(i, 1);
                Look(alone);
                Look(alone);
                Assert.AreEqual(i + 1, alone.Rewards);
                Assert.IsTrue(alone.Goals.IsRewardedAlone(i));
            }
            Assert.AreEqual(3 * CampGoals.BonusSecondsAlone, alone.Goals.BonusSecondsLeft, 1);
            Assert.AreEqual(CampGoals.BonusXpPercent, alone.Session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(3, alone.Session.Stats.Get(GameStats.CampGoalsDone));
            alone.Work(0, 5000);
            Look(alone);
            Assert.AreEqual(3, alone.Rewards, "once a day each");
        }

        [Test]
        public void WhoStartsAloneAndIsJoinedDoesTheCampsGoalInFullAndGetsTheRestOfTheReward()
        {
            var net = new Net();
            var host = JoinCamp(net, 1);
            host.Work(0, 5000);
            host.Work(1, 5);
            Look(host);
            Assert.AreEqual(1, host.Rewards);
            var guest = JoinCamp(net, 2);
            Talk(net, host, guest);
            int target = host.Goals.Goals[0].PerPlayer * 2;
            Assert.AreEqual((0, target), (host.Goals.Total(0), host.Goals.Target(0)), "as for any two players");
            Assert.AreEqual((0, target), (guest.Goals.Total(0), guest.Goals.Target(0)));
            host.Work(0, target - 1);
            Talk(net, host, guest);
            Look(host);
            Assert.AreEqual(1, host.Rewards);
            host.Work(0, 1);
            Assert.AreEqual(2, host.Rewards);
            Assert.AreEqual(CampGoals.BonusSecondsPerGoal, host.Goals.BonusSecondsLeft, 1, "never more than an hour for one goal");
            Assert.AreEqual(1, host.Session.Stats.Get(GameStats.CampGoalsDone), "one goal, counted once");
            // Alone again: what was done alone before is still there, and what is paid is paid.
            net.Leave(guest.Lobby);
            Assert.AreEqual(5, host.Goals.DoneAlone(1));
            host.Work(0, 5000);
            Look(host);
            Assert.AreEqual(2, host.Rewards);
        }

        [Test]
        public void TheOwnPartDoneWithOthersPaysTheSmallRewardWhenTheyLeaveTooEarly()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            host.Work(0, host.Goals.Goals[0].OwnPart);
            Look(host);
            Assert.AreEqual(0, host.Rewards, "together it is the camp's goal");
            net.Leave(guest.Lobby);
            Look(host);
            Assert.AreEqual(1, host.Rewards);
            Assert.AreEqual(CampGoals.BonusSecondsAlone, host.Goals.BonusSecondsLeft, 1);
        }

        [Test]
        public void WorkAloneWhileTheGameIsClosedCountsButItsBonusBeginsOnReturn()
        {
            var db = Database();
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Alone", now, db);
            var action = session.Goals.Goals.Select(g => db.Get(g.SkillId).Actions.First(a => a.RequiredLevel <= 1)).First(a => a.Ingredients.Count == 0 && !a.CatchesFromTool);
            Assert.IsTrue(session.Runner.TryStart(action));
            session.ApplyOfflineProgress(now.AddHours(-20), now);
            Assert.AreEqual(0, session.Goals.BonusSecondsLeft, "nothing over the hours away");
            session.Goals.Tick(.1f, now);
            Assert.AreEqual(CampGoals.BonusSecondsAlone, session.Goals.BonusSecondsLeft, 1);
        }

        /// <summary>
        /// Away over two of the camp's midnights: a task of the first day, or of the day in between, is finished on its own day. Its bonus
        /// begins on return.
        /// </summary>
        [Test]
        public void ATaskFinishedAwayBeforeMidnightStillGivesItsBonusOnReturn([Values(0, 1)] int daysLater)
        {
            var db = Database();
            // Gathering task 1 of a day, and 0 of the day after, do not come back within these days.
            CampGoal TaskFrom(DateTime from) => CampGoalCalendar.For(CampGoalCalendar.DayOf(from) + daysLater)[1 - daysLater];
            var evening = DateTime.UtcNow.Date.AddDays(-1).AddHours(-2);
            while (TaskFrom(evening).SkillId == "fishing") evening = evening.AddDays(-1); // it needs a rod
            var session = GameSession.CreateNew(0, "Alone", evening, db).WithoutPetLuck();
            Assert.IsTrue(session.Runner.TryStart(db.Get(TaskFrom(evening).SkillId).Actions.First(a => a.RequiredLevel <= 1)));
            var data = session.ToSaveData(evening);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = evening.Ticks; // written then, not now
            data.campGoalDay = CampGoalCalendar.DayOf(evening);
            var back = GameSession.FromSave(0, data, db).WithoutPetLuck();
            var paid = new List<string>();
            back.Goals.Rewarded += goal => paid.Add(goal.SkillId);
            var now = back.TimeMark.Observe(DateTime.UtcNow);
            back.ApplyOfflineProgress(evening, now);
            Assert.AreEqual(CampGoalCalendar.DayOf(now), back.Goals.Day);
            Assert.AreEqual((0f, 0), (back.Goals.BonusSecondsLeft, paid.Count), "nothing over the hours away");
            Assert.AreEqual(CampGoals.BonusSecondsAlone, back.ToSaveData(now).campGoalBonusSeconds, "not lost when the game closes at once");
            back.Goals.Tick(.1f, now);
            CollectionAssert.AreEqual(new[] { TaskFrom(evening).SkillId }, paid);
            Assert.AreEqual(CampGoals.BonusSecondsAlone, back.Goals.BonusSecondsLeft, 1);
            Assert.AreEqual(1, back.Stats.Get(GameStats.CampGoalsDone));
            back.Goals.Tick(.1f, now);
            Assert.AreEqual(1, paid.Count, "once");
        }

        /// <summary>The camp's day begins at the same moment for everybody, so work after it counts for the new day and work before it does not.</summary>
        [Test]
        public void WorkAwayAfterTheCampsMidnightCountsForTheNewDay()
        {
            var db = Database();
            var midnight = DateTime.UtcNow.Date.AddDays(1);
            CampGoal Task() => CampGoalCalendar.For(CampGoalCalendar.DayOf(midnight))[0];
            while (Task().SkillId == "fishing") midnight = midnight.AddDays(1);
            var session = GameSession.CreateNew(0, "Alone", DateTime.UtcNow, db).WithoutPetLuck();
            var action = db.Get(Task().SkillId).Actions.First(a => a.RequiredLevel <= 1);
            Assert.IsTrue(session.Runner.TryStart(action));
            double before = action.Duration * 30, after = action.Duration * 20.5;
            session.ApplyOfflineProgress(midnight.AddSeconds(-before), midnight.AddSeconds(after));
            Assert.AreEqual(CampGoalCalendar.DayOf(midnight), session.Goals.Day);
            Assert.AreEqual(20, session.Goals.DoneAlone(0), 1);
        }

        [Test]
        public void WorkAloneIsSavedAndAnOlderSaveHasNone()
        {
            var alone = JoinCamp(new Net(), 1);
            alone.Work(0, 5000);
            alone.Work(1, 7);
            Look(alone);
            var saved = alone.Session.ToSaveData(DateTime.UtcNow);
            string json = UnityEngine.JsonUtility.ToJson(saved);
            var loaded = GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<Pachari.Save.SaveData>(json), Database());
            Assert.AreEqual((true, 7), (loaded.Goals.IsRewardedAlone(0), loaded.Goals.DoneAlone(1)));
            Assert.IsFalse(loaded.Goals.IsRewarded(0), "the camp's own reward is still open");
            json = System.Text.RegularExpressions.Regex.Replace(json, "\"alone\":\\d+,|,\"rewardedAlone\":(true|false)", "");
            var old = GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<Pachari.Save.SaveData>(json), Database());
            Assert.AreEqual((false, 0), (old.Goals.IsRewardedAlone(0), old.Goals.DoneAlone(1)));
        }

        [Test]
        public void TheTargetGrowsWithPlayersAndHelpersWhoLeaveStillCount()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), helper = JoinCamp(net, 2), idler = JoinCamp(net, 3), last = JoinCamp(net, 4);
            int each = host.Goals.Goals[0].PerPlayer;
            Assert.AreEqual(each * 4, host.Goals.Target(0));
            helper.Work(0, 50);
            Talk(net, host, helper, idler, last);
            Assert.AreEqual(each * 4, last.Goals.Target(0));
            net.Leave(helper.Lobby);
            net.Leave(idler.Lobby);
            Talk(net, host, last);
            Assert.AreEqual(50, host.Goals.Total(0), "what they did stays");
            Assert.AreEqual(each * 3, host.Goals.Target(0), "and so does their share; the idler's goes");
            Assert.AreEqual(host.Goals.Goals[1].PerPlayer * 2, host.Goals.Target(1));
            // The helper coming back is not counted twice.
            var back = JoinCamp(net, 2, helper.Session);
            Talk(net, host, back, last);
            Assert.AreEqual(50, host.Goals.Total(0));
            Assert.AreEqual(each * 3, host.Goals.Target(0));
        }

        [Test]
        public void MadeUpMessagesAreIgnored()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2), cheat = JoinCamp(net, 3);
            Talk(net, host, guest, cheat);
            long day = host.Goals.Day;
            void Say(string text) { cheat.Lobby.SendToAll(text); net.Deliver(); }
            foreach (string bad in new[] { $"{day}:-5,0,0", $"{day}:999999999,0,0", $"{day}:99999999999999,0,0", $"{day}:5,5", $"{day + 1}:5,5,5", $"{day - 1}:5,5,5", "x:5,5,5", "", ":", $"{day}:a,b,c" })
                Say("goals:" + bad);
            for (int i = 0; i < CampGoals.Count; i++) Assert.AreEqual(0, host.Goals.Total(i));

            // Only the host says where the camp stands.
            int part = guest.Goals.Goals[0].OwnPart;
            guest.Work(0, part);
            Say($"campgoals:{day}:900/900/1,900/900/1,900/900/1");
            Assert.IsFalse(guest.Goals.IsReached(0));
            Assert.AreEqual(0, guest.Rewards);

            // A count never goes down, and a stranger's is not heard at all.
            Say($"goals:{day}:40,0,0");
            Say($"goals:{day}:10,0,0");
            Assert.AreEqual(40, host.Goals.Total(0));
            host.Lobby.Receive(77, $"goals:{day}:500,0,0");
            Assert.AreEqual(40, host.Goals.Total(0));
        }

        [Test]
        public void AnotherCampTheSameDayPaysNothingMore()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            guest.Work(0, 5000);
            Talk(net, host, guest);
            Assert.AreEqual(1, guest.Rewards);
            net.Leave(guest.Lobby);
            guest.Sync.SetGoals(null);

            var other = new Net();
            Camper otherHost = JoinCamp(other, 8), again = JoinCamp(other, 2, guest.Session);
            again.Work(0, 5000);
            Talk(other, otherHost, again);
            Assert.AreEqual(0, again.Rewards);
            Assert.AreEqual(CampGoals.BonusSecondsPerGoal, guest.Goals.BonusSecondsLeft);
        }

        [Test]
        public void ThreeGoalsAddUpToThreeHoursAtTheSameBonus()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            for (int i = 0; i < CampGoals.Count; i++) host.Work(i, 5000);
            Assert.AreEqual(3, host.Rewards);
            Assert.AreEqual(CampGoals.MaximumBonusSeconds, host.Goals.BonusSecondsLeft);
            Assert.AreEqual(CampGoals.BonusXpPercent, host.Session.ExtraXpBonusPercent("cooking"));
            Assert.AreEqual(0, guest.Rewards);
        }

        [Test]
        public void ProgressIsSavedAndTheBonusRunsOnWhileAway()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            host.Work(0, 5000);
            guest.Work(1, 33);
            Talk(net, host, guest);
            var saved = host.Session.ToSaveData(DateTime.UtcNow);
            saved.lastSavedUtcTicks = saved.clockMarkUtcTicks = saved.lastSavedUtcTicks - TimeSpan.FromMinutes(20).Ticks; // saved twenty minutes ago
            var loaded = GameSession.FromSave(0, saved, Database());
            Assert.AreEqual(2400, loaded.Goals.BonusSecondsLeft, 5);
            Assert.AreEqual(5000, loaded.Goals.Own(0));
            Assert.AreEqual(33, loaded.Goals.Total(1), "the guest's help is remembered");
            Assert.IsTrue(loaded.Goals.IsRewarded(0));
            saved.lastSavedUtcTicks = saved.clockMarkUtcTicks = saved.lastSavedUtcTicks - (TimeSpan.FromHours(2) - TimeSpan.FromMinutes(20)).Ticks; // now saved two hours ago
            Assert.AreEqual(0, GameSession.FromSave(0, saved, Database()).Goals.BonusSecondsLeft);

            // Saves from before camp goals start the day fresh.
            var old = host.Session.ToSaveData(DateTime.UtcNow);
            old.campGoalDay = 0;
            old.campGoals = null;
            old.campGoalHelpers = null;
            Assert.AreEqual(0, GameSession.FromSave(0, old, Database()).Goals.Own(0));
        }

        [Test]
        public void ANewDayStartsOverButTurningTheClockBackDoesNot()
        {
            var net = new Net();
            Camper host = JoinCamp(net, 1), guest = JoinCamp(net, 2);
            host.Work(0, 5000);
            var now = DateTime.UtcNow;
            long today = host.Goals.Day;
            host.Goals.Tick(1f, now.AddDays(-1));
            Assert.AreEqual(today, host.Goals.Day);
            Assert.IsTrue(host.Goals.IsRewarded(0), "set back a day: still done");
            host.Goals.Tick(1f, now.AddDays(1));
            Assert.AreEqual(today + 1, host.Goals.Day);
            Assert.AreEqual(0, host.Goals.Own(0));
            Assert.IsFalse(host.Goals.IsReached(0));
            Assert.Greater(host.Goals.BonusSecondsLeft, 0, "the bonus already earned carries on");
            host.Goals.Tick(1f, now);
            Assert.AreEqual(today + 1, host.Goals.Day, "and back again gives nothing");
        }
    }
}
