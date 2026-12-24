using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The story goes on by itself: the next quest begins with the claim, at the start of a profile, or when the level it waits for is reached.</summary>
    public class QuestStoryTests
    {
        private const string First = "quest.woodcutting.first-chips", Second = "quest.mining.first-vein", Cooking = "quest.cooking.first-supper";
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New() => GameSession.CreateNew(0, "Story", DateTime.UtcNow, database);
        private SkillAction Chop => database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1);

        // A save in which everything before this quest is done and nothing is running.
        private GameSession OldSave(string upTo, Action<SaveData> change = null)
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            data.version = 14;
            data.quests = new List<QuestProgressEntry>();
            foreach (var quest in New().Quests.Definitions)
            {
                if (quest.Id == upTo) break;
                data.quests.Add(new QuestProgressEntry { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal });
            }
            change?.Invoke(data);
            return GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database);
        }

        [Test]
        public void ANewProfileStartsWithTheFirstQuestAndSaysSo()
        {
            var session = New();
            var told = new List<string>();
            session.Quests.Began += quests => told.AddRange(quests.Select(q => q.Id));
            session.TickContent(.02f);
            session.TickContent(2);
            CollectionAssert.AreEqual(new[] { First }, told);
            StringAssert.Contains("New quest", session.Quests.LastMessage);
            Assert.IsTrue(session.Runner.TryStart(Chop));
            session.Runner.Tick(Chop.Duration * 5 + .1);
            Assert.IsTrue(session.Quests.HandOver(First));
            Assert.AreEqual(5, session.Quests.GetProgress(First).progress, "the first tree counts already");
        }

        [Test]
        public void ClaimingOneBeginsTheNextAtNothingDone()
        {
            var session = New();
            session.TickContent(.02f);
            for (int i = 0; i < 5; i++) session.Quests.RecordEnemyDefeat("goblin_scout");
            session.Inventory.Add(Chop.Item.Id, 20);
            Assert.IsTrue(session.Quests.HandOver(First));
            var told = new List<string>();
            session.Quests.Began += quests => told.AddRange(quests.Select(q => q.Id));
            Assert.IsTrue(session.Quests.TryClaim(First));
            CollectionAssert.AreEqual(new[] { Second }, told);
            Assert.IsNull(session.Quests.GetProgress("quest.act1.first-fight"), "one at a time");
            StringAssert.Contains("Rewards claimed", session.Quests.LastMessage);
            StringAssert.Contains("New quest: The Smithy in the Rain.", session.Quests.LastMessage);
            session.Inventory.Add("stone", 25);
            Assert.IsTrue(session.Quests.HandOver(Second) && session.Quests.TryClaim(Second));
            var next = session.Quests.GetProgress("quest.act1.first-fight");
            Assert.AreEqual((true, false, 0), (next.accepted, next.claimed, next.progress), "the wins from before do not count");
        }

        [Test]
        public void AQuestThatNeedsALevelBeginsWhenTheLevelIsReached()
        {
            var session = OldSave(Cooking);
            session.TickContent(2);
            Assert.IsNull(session.Quests.GetProgress(Cooking), "Cooking 5 first");
            session.Skills.AddXp("cooking", XpTable.XpForLevel(5));
            Assert.IsTrue(session.Quests.GetProgress(Cooking)?.accepted);
            Assert.AreEqual(0, session.Quests.GetProgress(Cooking).progress);
        }

        [Test]
        public void AnOldSaveWithNoQuestTakenGetsTheNextOneWithoutTheWorkFromBefore()
        {
            var session = OldSave(First);
            Assert.IsNull(session.Quests.GetProgress(First));
            // The hours away are from before it began.
            Assert.IsTrue(session.Runner.TryStart(Chop));
            var now = DateTime.UtcNow;
            session.ApplyOfflineProgress(now.AddHours(-2), now);
            Assert.IsNull(session.Quests.GetProgress(First));
            session.TickContent(.02f);
            Assert.AreEqual((true, 0), (session.Quests.GetProgress(First).accepted, session.Quests.GetProgress(First).progress));
        }

        [Test]
        public void ARunningOrFinishedQuestInAnOldSaveIsLeftAlone()
        {
            var session = OldSave(Second, data => data.quests.Add(new QuestProgressEntry { id = Second, accepted = true, progress = 7 }));
            session.TickContent(2);
            Assert.AreEqual(1, session.Quests.ActiveCount);
            Assert.AreEqual(7, session.Quests.GetProgress(Second).progress);
            var ready = OldSave(Second, data => data.quests.Add(new QuestProgressEntry { id = Second, accepted = true, progress = 25 }));
            ready.TickContent(2);
            Assert.AreEqual(1, ready.Quests.ActiveCount, "the next quest waits for the claim");
            Assert.AreEqual(1, ready.Quests.GetReadyToClaim().Count());
        }

        [Test]
        public void TheWholeStoryRunsFromTheFirstQuestToTheLastWithoutAccepting()
        {
            var session = New();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.MaxXp);
            session.TickContent(.02f);
            int claimed = 0;
            foreach (var quest in session.Quests.Definitions)
            {
                session.Quests.BeginLastAct(); // the player opens it when it waits
                Assert.AreEqual((1, quest), (session.Quests.ActiveCount, session.Quests.Current), quest.Id);
                Assert.IsTrue(session.Quests.GetProgress(quest.Id)?.accepted, quest.Id);
                session.Quests.Restore(session.Quests.AllProgress.Select(p => { if (p.id == quest.Id) { p.progress = Math.Max(quest.Goal, quest.OldGoal); p.parts.Clear(); } return p; }).ToList(), 0);
                Assert.IsTrue(session.Quests.TryClaim(quest.Id), quest.Id + ": " + session.Quests.LastMessage);
                claimed++;
            }
            Assert.AreEqual(session.Quests.Definitions.Count, claimed);
            Assert.AreEqual(0, session.Quests.ActiveCount);
            Assert.IsNull(session.Quests.TakeNext(), "nothing is left");
        }

        [Test]
        public void BountiesAndContractsAreStillTheirOwn()
        {
            var session = New();
            session.TickContent(2);
            Assert.IsNull(session.Contracts.Current, "Garrick's contracts are taken by hand");
            Assert.AreEqual(DailyBounties.Count, session.Bounties.Today.Count);
        }
    }
}
