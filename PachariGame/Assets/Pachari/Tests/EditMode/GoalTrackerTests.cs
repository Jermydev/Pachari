using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    public class GoalTrackerTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Pins", DateTime.UtcNow, database);

        [Test]
        public void ThreeGoalsAtMostAndANewLevelForTheSameSkillReplacesTheOld()
        {
            var pins = New().Pins;
            Assert.IsTrue(pins.Pin(GoalKind.Level, "mining", 10));
            Assert.IsTrue(pins.Pin(GoalKind.Level, "fishing", 10));
            Assert.IsTrue(pins.Pin(GoalKind.Item, "pine_logs", 50));
            Assert.IsFalse(pins.Pin(GoalKind.Level, "cooking", 10), "The box is full");
            Assert.IsTrue(pins.Pin(GoalKind.Level, "mining", 20), "Same skill: replaced, not added");
            Assert.AreEqual(3, pins.Goals.Count);
            Assert.AreEqual(20, pins.Find(GoalKind.Level, "mining").Target);
            Assert.IsFalse(pins.Toggle(GoalKind.Level, "mining", 20), "Toggling the same goal takes it off");
            Assert.AreEqual(2, pins.Goals.Count);
        }

        [Test]
        public void ALevelGoalUsesTheForecastsWordsAndFinishesAtTheLevel()
        {
            var session = New();
            session.Skills.AddXp("mining", XpTable.XpForLevel(5));
            session.Pins.Pin(GoalKind.Level, "mining", 10);
            var status = session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.IsFalse(status.Done);
            Assert.That(status.Fraction, Is.InRange(0.001f, 0.99f));
            Assert.AreEqual("Not being worked on", status.Eta);
            session.Skills.AddXp("mining", XpTable.XpForLevel(10));
            status = session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.IsTrue(status.Done);
            Assert.AreEqual("Level 10 reached", status.Detail);
        }

        [Test]
        public void TheTimeLeftFollowsTheSpeedOfTheLastMinutesAndWithoutWorkItIsNotBeingWorkedOn()
        {
            var session = New();
            session.Pins.Pin(GoalKind.Item, "pine_logs", 100);
            for (int i = 0; i < 12; i++) session.Pins.Tick(1);
            Assert.IsNull(session.Pins.StatusOf(session.Pins.Goals[0]).SecondsLeft, "Nothing moved");
            for (int i = 0; i < 20; i++) { session.Inventory.Add("pine_logs", 1); session.Pins.Tick(1); }
            var status = session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.AreEqual(0.2f, status.Fraction, 0.001f);
            // 20 logs over the 31 s measured (12 of them idle): the other 80 take about two minutes.
            Assert.That(status.SecondsLeft.Value, Is.InRange(100, 140));
            StringAssert.StartsWith("About ", status.Eta);
            // Stand still for longer than the window: the speed is gone again.
            for (int i = 0; i < 130; i++) session.Pins.Tick(1);
            Assert.IsNull(session.Pins.StatusOf(session.Pins.Goals[0]).SecondsLeft);
        }

        [Test]
        public void AFinishedGoalStaysABriefWhileThenLeavesAndAnImpossibleOneIsDropped()
        {
            var session = New();
            session.Inventory.Add("pine_logs", 5);
            session.Pins.Pin(GoalKind.Item, "pine_logs", 5);
            session.Pins.Pin(GoalKind.Bounty, "slot", 7);
            session.Pins.Tick(1.1f);
            Assert.AreEqual(1, session.Pins.Goals.Count, "The bounty slot that does not exist is gone");
            Assert.IsTrue(session.Pins.StatusOf(session.Pins.Goals[0]).Done);
            for (int i = 0; i < 62; i++) session.Pins.Tick(1);
            Assert.AreEqual(0, session.Pins.Goals.Count);
        }

        [Test]
        public void AnUpgradeGoalAlsoWaitsForItsLevelAndTheStepBefore([Values("melee", SkillUpgradeCatalog.Everything)] string skill)
        {
            var session = New();
            session.AddTestGold(2_000_000_000);
            var steps = ToolUpgrades.ForSkill(database, skill);
            var last = steps.OrderBy(u => u.RequiredLevel).Last(u => u.PreviousId != null || u.RequiredLevel > 1);
            Assert.IsTrue(session.Pins.Pin(GoalKind.Upgrade, last.Id, 0));
            var status = session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.IsFalse(status.Done);
            Assert.Less(status.Fraction, 1, "gold alone does not buy it");
            StringAssert.Contains(skill == "melee" ? "Melee level" : "Total level", status.Detail);
            session.Tools.Grant(last, database);
            Assert.IsTrue(session.Pins.StatusOf(session.Pins.Goals[0]).Done);
        }

        [Test]
        public void TheNextTowerFloorIsAGoal()
        {
            var session = New();
            session.Skills.SetXp("melee", XpTable.XpForLevel(99));
            session.Skills.SetXp("defence", XpTable.XpForLevel(99));
            Assert.IsTrue(session.Pins.Pin(GoalKind.Tower, "tower", session.Tower.BestFloor + 1));
            GoalStatus Status() => session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.AreEqual("Start a climb.", Status().Detail);
            Assert.AreEqual(0, Status().Fraction);
            Assert.IsTrue(session.Tower.Enter());
            Assert.AreEqual("On floor 1", Status().Detail);
            for (int i = 0; i < 20000 && session.Tower.IsRunning && session.Tower.BestFloor < 1; i++) session.Tower.Tick(.1f);
            Assert.AreEqual(session.Tower.BestFloor >= 1, Status().Done);
            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(GoalKind.Tower, loaded.Pins.Goals[0].Kind);
        }

        [Test]
        public void MoreBankSpaceIsAGoalThatGetsCheaperWithEverySlotBought()
        {
            var session = New();
            Assert.IsTrue(session.Pins.Pin(GoalKind.BankSlots, "bank", 5));
            GoalStatus Status() => session.Pins.StatusOf(session.Pins.Goals[0]);
            Assert.AreEqual($"Bank space: {BankSpace.StartSlots + 5} slots", Status().Title);
            Assert.IsFalse(Status().Done);
            float before = Status().Fraction;
            session.AddTestGold(session.BankSlotPrice(1));
            Assert.Greater(Status().Fraction, before);
            session.AddTestGold(session.BankSlotPrice(5));
            Assert.IsTrue(session.BuyBankSlots(1));
            Assert.IsFalse(Status().Done);
            Assert.IsTrue(session.BuyBankSlots(4));
            Assert.IsTrue(Status().Done);
            session.Pins.Pin(GoalKind.BankSlots, "bank", BankSpace.MostExtra + 1);
            Assert.IsTrue(Status().Gone, "the bank can not grow that far");
        }

        [Test]
        public void QuestBountyTownAndShopUpgradeGoalsReadTheirOwnState()
        {
            var session = New();
            var quest = session.Quests.Definitions.First();
            session.Pins.Pin(GoalKind.Quest, quest.Id, 0);
            Assert.AreEqual("Not taken yet", session.Pins.StatusOf(session.Pins.Find(GoalKind.Quest, quest.Id)).Detail);
            session.Pins.Pin(GoalKind.Bounty, "0", 0);
            Assert.IsFalse(session.Pins.StatusOf(session.Pins.Find(GoalKind.Bounty, "0")).Gone);
            session.Pins.Unpin(session.Pins.Find(GoalKind.Quest, quest.Id));
            var building = TownCatalog.Buildings.First();
            session.Pins.Pin(GoalKind.Town, building.Id, session.Town.GetLevel(building.Id) + 1);
            Assert.IsFalse(session.Pins.StatusOf(session.Pins.Find(GoalKind.Town, building.Id)).Done);
            session.Pins.Unpin(session.Pins.Find(GoalKind.Bounty, "0"));
            var upgrade = ToolUpgrades.All(database).First();
            session.Pins.Pin(GoalKind.Upgrade, upgrade.Id, 0);
            var status = session.Pins.StatusOf(session.Pins.Find(GoalKind.Upgrade, upgrade.Id));
            Assert.IsFalse(status.Done);
            Assert.AreEqual(0f, status.Fraction, 0.0001f);
            session.AddTestGold(upgrade.GoldCost / 2);
            Assert.That(session.Pins.StatusOf(session.Pins.Find(GoalKind.Upgrade, upgrade.Id)).Fraction, Is.LessThanOrEqualTo(0.5f));
        }

        [Test]
        public void ItemGoalsAskForTheNextRoundAmountAndLongWaitsReadAsOverAHundredDays()
        {
            Assert.AreEqual(10, GoalTracker.NextAmount(0));
            Assert.AreEqual(25, GoalTracker.NextAmount(10));
            Assert.AreEqual(100, GoalTracker.NextAmount(77));
            Assert.AreEqual(250, GoalTracker.NextAmount(100));
            Assert.AreEqual("Over 100 days", new GoalStatus { SecondsLeft = 200 * 86400.0 }.Eta);
            Assert.AreEqual("Done", new GoalStatus { Done = true }.Eta);
        }

        [Test]
        public void PinnedGoalsSurviveASaveAndAnOldSaveLoadsWithNone()
        {
            var session = New();
            session.Pins.Pin(GoalKind.Level, "fishing", 30);
            session.Pins.Pin(GoalKind.Item, "iron_bar", 200);
            var save = session.ToSaveData(DateTime.UtcNow);
            var loaded = GameSession.FromSave(0, save, database);
            Assert.AreEqual(2, loaded.Pins.Goals.Count);
            Assert.AreEqual(30, loaded.Pins.Find(GoalKind.Level, "fishing").Target);
            save.pinnedGoals = null;
            Assert.AreEqual(0, GameSession.FromSave(0, save, database).Pins.Goals.Count);
            save.pinnedGoals = new System.Collections.Generic.List<string> { "garbage", "9|x|1|0", "1|iron_bar|50|0" };
            Assert.AreEqual(1, GameSession.FromSave(0, save, database).Pins.Goals.Count);
        }
    }
}
