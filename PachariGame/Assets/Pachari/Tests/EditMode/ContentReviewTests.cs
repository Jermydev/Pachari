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
    /// <summary>Fixes found in review of the solo content: dungeon goal, farming pet rounds, old kill counts, bounty pay at midnight, welcome back.</summary>
    public class ContentReviewTests
    {
        private static readonly DateTime Monday = new(2030, 1, 7, 23, 50, 0, DateTimeKind.Local);
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Review", DateTime.UtcNow, database);

        [Test]
        public void ClearEveryDungeonFollowsTheRealNumberOfDungeons()
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            foreach (var dungeon in database.Dungeons) data.combatRecords.Add(new ItemCountEntry { id = dungeon.Id, count = 1 });
            var session = GameSession.FromSave(0, data, database);
            var goal = AchievementCatalog.Find("all_dungeons");
            Assert.AreEqual(database.Dungeons.Count, goal.GoalFor(session));
            session.Achievements.Check();
            Assert.IsTrue(session.Achievements.IsEarned("all_dungeons"), "it can be earned");
            Assert.AreEqual(goal.GoalFor(session), Achievements.ProgressOf(goal, session));
        }

        [Test]
        public void AFarmingAbsenceCountsEveryRound()
        {
            var session = New();
            var crop = session.Farming.Crops.First(c => c?.ProduceItem != null);
            int level = session.Skills.GetLevel("farming");
            double oneRound = Companions.ChanceFor(level, crop.GrowthHours * 3600.0 * Companions.FarmingWorkMultiplier / Math.Max(1, session.Farming.UnlockedPlotCount));
            double manyRounds = Companions.ChanceFor(level, 24 * crop.GrowthHours * 3600.0 * Companions.FarmingWorkMultiplier / Math.Max(1, session.Farming.UnlockedPlotCount));
            double dice = (oneRound + manyRounds) / 2;
            session.Companions = new Companions(session.Skills, () => dice);
            session.RecordFarmRounds(crop.ProduceItem.Id, 1);
            Assert.AreEqual(0, session.Companions.FoundCount, "one round is not enough for this roll");
            session.RecordFarmRounds(crop.ProduceItem.Id, 24);
            Assert.AreEqual(1, session.Companions.FoundCount, "24 rounds are");
        }

        [Test]
        public void AnOlderProfileStartsItsKillCountFromTheCombatRecords()
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(New().ToSaveData(DateTime.UtcNow)));
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e != null && !e.IsBoss);
            var boss = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e != null && e.IsBoss);
            data.combatRecords.Add(new ItemCountEntry { id = enemy.Id, count = 40 });
            data.combatRecords.Add(new ItemCountEntry { id = boss.Id, count = 3 });
            data.gameStats.Clear(); // a profile from before the counters
            var back = GameSession.FromSave(0, data, database);
            Assert.AreEqual(43, back.Stats.Get(GameStats.Kills));
            Assert.AreEqual(3, back.Stats.Get(GameStats.BossKills));
            // Saved again, it is not counted twice.
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(back.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(43, again.Stats.Get(GameStats.Kills));
        }

        private void Finish(GameSession session, int index)
        {
            var jobs = session.Bounties.Today;
            var job = jobs[index];
            if (job.Kind == BountyKind.Fight)
            {
                string enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e != null).Id;
                while (!job.Done) session.Bounties.RecordKill(enemy);
            }
            else
            {
                var action = database.Get(job.SkillId).Actions.First(a => a != null && a.RequiredLevel >= job.MinLevel);
                session.Bounties.RecordAction(action, job.Goal);
            }
        }

        [Test]
        public void FinishedBountiesArePaidWhenTheDayChanges()
        {
            var session = New();
            session.Bounties.Tick(Monday.AddDays(-30));
            session.Bounties.Tick(Monday);
            Finish(session, 0);
            long gold = session.Gold;
            int paidJobs = 0; long paidGold = 0;
            session.Bounties.AutoPaid += (n, g) => { paidJobs = n; paidGold = g; };
            session.Bounties.Tick(Monday.AddHours(1)); // after midnight
            Assert.AreEqual(1, paidJobs);
            Assert.Greater(paidGold, 0);
            Assert.AreEqual(gold + paidGold, session.Gold);
            Assert.AreEqual(1, session.Stats.Get(GameStats.BountiesDone));
            Assert.IsFalse(session.Bounties.Today[0].Done, "a new day has fresh jobs");
        }

        [Test]
        public void FinishedBountiesArePaidWhenAnOldSaveIsOpenedOnTheNextDay()
        {
            var session = New();
            session.Bounties.Tick(Monday.AddDays(-30));
            session.Bounties.Tick(Monday);
            Finish(session, 0);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            long received = 0;
            var bounties = new DailyBounties(session.Skills, database, session.Inventory, g => received += g);
            bounties.Restore(data, Monday.AddHours(1));
            Assert.AreEqual(1, bounties.LastPaidJobs);
            Assert.Greater(received, 0);
            Assert.AreEqual(BountyCalendar.DayOf(Monday.AddHours(1)), bounties.Day);
        }

        [Test]
        public void FoesFarBelowTheFighterCountForLessTowardTheFightingPet()
        {
            var skills = new PlayerSkills();
            skills.SetXp("melee", XpTable.XpForLevel(99));
            double full = Companions.ChanceFor(99, Companions.SecondsPerDefeat), weak = Companions.ChanceFor(99, Companions.SecondsPerDefeat * .05);
            double dice = (full + weak) / 2;
            var grinder = new Companions(skills, () => dice);
            for (int i = 0; i < 1; i++) grinder.Defeat("melee", 1); // a level 1 foe
            Assert.AreEqual(0, grinder.FoundCount, "a weak foe barely counts");
            var fighter = new Companions(skills, () => dice);
            fighter.Defeat("melee", 90);
            Assert.AreEqual(1, fighter.FoundCount, "a foe near your level counts in full");
        }

        [Test]
        public void Act4ContractsPayExperienceWorthHalfAnHourOfTheirWork()
        {
            var quests = New().Quests.Definitions.Where(q => q.ActNumber == 4).ToList();
            Assert.AreEqual(6, quests.Count);
            foreach (var q in quests) Assert.GreaterOrEqual(q.XpReward, 4000000, q.Id);
            Assert.AreEqual("mining", quests.Single(q => q.Id == "quest.act4.deep-ore").XpSkillId);
            Assert.AreEqual("smithing", quests.Single(q => q.Id == "quest.act4.ward-bars").XpSkillId);
            Assert.AreEqual("alchemy", quests.Single(q => q.Id == "quest.act4.long-dark").XpSkillId);
            Assert.AreEqual(Act4Quests.FinaleDefenceXp, quests.Single(q => q.IsActFinal).ActXpReward);
        }

        [Test]
        public void EveryNewFieldSurvivesSaveAndLoad()
        {
            var session = New();
            session.Bounties.Tick(DateTime.Now);
            session.Stats.Add("raids.won", 7);
            session.Companions.Work("mining", 3600.0 * 100000);
            session.Companions.TryChoose("pet.mining");
            session.Achievements.Check();
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            Assert.AreEqual(7, back.Stats.Get("raids.won"));
            Assert.IsTrue(back.Companions.Has("pet.mining"));
            Assert.AreEqual("pet.mining", back.Companions.ActiveId);
            Assert.AreEqual(session.Bounties.Day, back.Bounties.Day);
            Assert.AreEqual(session.Bounties.Today[1].Goal, back.Bounties.Today[1].Goal);
            Assert.AreEqual(session.Achievements.EarnedCount, back.Achievements.EarnedCount);
            int pops = 0; back.Achievements.Unlocked += _ => pops++;
            back.Achievements.Check();
            Assert.AreEqual(0, pops, "no pop-ups when an old save loads");
        }

        [Test]
        public void Act3ExperienceRisesSmoothlyAndIsNeverBelowTheOldValue()
        {
            int last = 0;
            foreach (int level in new[] { 30, 45, 60, 75, 90 })
            {
                int xp = QuestJournal.Act3Xp(level);
                Assert.GreaterOrEqual(xp, level * level * 20);
                Assert.Greater(xp, last);
                last = xp;
            }
            Assert.Greater(QuestJournal.Act3Xp(90), 2000000, "worth minutes of fighting at level 90, not seconds");
        }

        [Test]
        public void TheWelcomeBackSummaryListsPetsAndBounties()
        {
            var session = New();
            session.Bounties.Tick(Monday);
            session.Companions = new Companions(session.Skills, () => 0.0);
            var notes = new AwayNotes(session);
            session.Companions.Work("mining", 3600 * 1000);
            Finish(session, 0);
            var report = new OfflineReport();
            notes.Finish(report);
            Assert.AreEqual(1, report.PetsFound.Count);
            Assert.AreEqual(1, report.BountiesFinished.Count);
            // Nothing is collected after Finish.
            session.Companions.Work("woodcutting", 3600 * 1000);
            Assert.AreEqual(1, report.PetsFound.Count);
        }
    }
}
