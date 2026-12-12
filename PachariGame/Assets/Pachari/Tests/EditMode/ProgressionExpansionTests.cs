using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pachari.Tests
{
    public class ProgressionExpansionTests
    {
        private SkillDatabase database;
        private SkillDefinition mining;
        private SkillAction mineStone;
        private ItemDefinition stone;

        [SetUp]
        public void SetUp()
        {
            stone = ScriptableObject.CreateInstance<ItemDefinition>();
            stone.EditorInit("stone", "Stone", 1);
            mining = ScriptableObject.CreateInstance<SkillDefinition>();
            mining.EditorInit("mining", "Mining", SkillGroup.Gathering, "Mine useful ore and stone.");
            mineStone = ScriptableObject.CreateInstance<SkillAction>();
            mineStone.EditorInit("mining.stone", "Mine Stone", mining, 1, 10f, 100, stone);
            mining.EditorSetActions(new[] { mineStone });
            database = ScriptableObject.CreateInstance<SkillDatabase>();
            database.EditorSetSkills(new[] { mining });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in new Object[] { database, mineStone, mining, stone })
                if (asset != null) Object.DestroyImmediate(asset);
        }

        [Test]
        public void SkillMasteryUnlocksAutomaticallyAtItsMilestoneWithoutSpendingItemsOrGold()
        {
            var session = GameSession.CreateNew(0, "Mastery", DateTime.UtcNow, database);
            session.AddTestGold(1000);
            session.Inventory.Add(stone.Id, 20);
            var milestone = SkillMasteryCatalog.ForSkill(database, "mining").First();

            session.Skills.SetXp("mining", XpTable.XpForLevel(milestone.RequiredLevel - 1));
            Assert.IsFalse(session.HasSkillMastery(milestone.Id));
            Assert.AreEqual(0, session.ExtraXpBonusPercent("mining"));

            session.Skills.SetXp("mining", XpTable.XpForLevel(milestone.RequiredLevel));
            Assert.IsTrue(session.HasSkillMastery(milestone.Id));
            Assert.AreEqual(20, session.Inventory.Count(stone.Id));
            Assert.AreEqual(1000, session.Gold);
            Assert.AreEqual(102, session.Runner.ExperienceFor(mineStone));
            Assert.AreEqual(9.9f, session.Runner.DurationFor(mineStone), 0.001f);
        }

        [Test]
        public void PermanentMasterySurvivesAProfileSaveAndLoad()
        {
            var session = GameSession.CreateNew(0, "Saved Mastery", DateTime.UtcNow, database);
            session.Skills.SetXp("mining", XpTable.XpForLevel(10));
            var milestone = SkillMasteryCatalog.ForSkill(database, "mining").First();
            Assert.IsTrue(session.HasSkillMastery(milestone.Id));

            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.IsTrue(loaded.HasSkillMastery(milestone.Id));
            Assert.AreEqual(2, loaded.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(1, loaded.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(1, loaded.ExtraYieldBonusPercent("mining"));
        }

        [Test]
        public void SkillSurgeRollsXpPerActionAndExpiresCleanly()
        {
            var events = new SkillEventManager(database, () => 0.5f);
            Assert.IsTrue(events.Start("mining", 1200f));
            Assert.AreEqual(25, events.XpBonusFor("mining"), "Forecasts use the midpoint of the randomized range.");
            Assert.AreEqual(10, events.Current.MinimumXpBonusPercent);
            Assert.AreEqual(40, events.Current.MaximumXpBonusPercent);
            Assert.AreEqual(25, events.RollXpBonusFor("mining"));
            Assert.AreEqual(25, events.Current.LastXpBonusPercent);
            Assert.That(events.SpeedBonusFor("mining"), Is.InRange(
                SkillEventManager.MinimumIntervalReductionPercent, SkillEventManager.MaximumIntervalReductionPercent));
            Assert.AreEqual(0, events.XpBonusFor("woodcutting"));

            events.Tick(1199f);
            Assert.IsTrue(events.IsActive);
            events.Tick(1f);
            Assert.IsFalse(events.IsActive);
            Assert.AreEqual(0, events.XpBonusFor("mining"));
        }

        [Test]
        public void RestoredSurgeAccountsForTimeAway()
        {
            var events = new SkillEventManager(database);
            events.Restore("mining", 900f, 1200f, 300d);
            Assert.AreEqual(600f, events.Current.RemainingSeconds, 0.001f);
            events.Restore("mining", 900f, 1200f, 900d);
            Assert.IsNull(events.Current);
        }

        [Test]
        public void NaturalSurgeWaitsForAnActiveSkillAndTargetsThatSkill()
        {
            var events = new SkillEventManager(database, () => 0f);
            events.Tick(SkillEventManager.RollIntervalSeconds);
            Assert.IsFalse(events.IsActive, "An idle profile must not roll a skill surge.");
            events.Tick(SkillEventManager.RollIntervalSeconds, "mining");
            Assert.IsTrue(events.IsActive);
            Assert.AreEqual("mining", events.Current.SkillId);
            Assert.AreEqual(SkillEventManager.MinimumDurationSeconds, events.Current.DurationSeconds);
            Assert.AreEqual(SkillEventManager.MinimumIntervalReductionPercent, events.Current.SpeedBonusPercent);
        }

        [Test]
        public void EveryGatheringAndCraftingSkillHasAutomaticMasteryMilestones()
        {
            var projectDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.NotNull(projectDatabase);
            foreach (var skill in projectDatabase.Skills.Where(entry => entry != null && entry.Group != SkillGroup.Combat))
                Assert.That(SkillMasteryCatalog.ForSkill(projectDatabase, skill.Id).Count, Is.GreaterThan(0),
                    $"{skill.Id} must provide automatic mastery bonuses at level milestones.");
        }
    }
}
