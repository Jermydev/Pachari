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

        [Test]
        public void BoundRelicAwardsOnePercentAfterOneHundredGainedLevels()
        {
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var session = GameSession.CreateNew(0, "Relic", DateTime.UtcNow, db);
            Assert.AreEqual(1, PachariRelic.Level(session.Skills, db));
            session.Skills.SetXp("mining", XpTable.XpForLevel(99));
            session.Skills.SetXp("fishing", XpTable.XpForLevel(2));
            Assert.AreEqual(0, PachariRelic.Bonus(session.Skills, db));
            session.Skills.SetXp("fishing", XpTable.XpForLevel(3));
            Assert.AreEqual(2, PachariRelic.Level(session.Skills, db));
            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), db);
            Assert.AreEqual(1, PachariRelic.Bonus(loaded.Skills, db));
            Assert.GreaterOrEqual(loaded.ExtraXpBonusPercent("cooking"), 1);
        }

        [Test]
        public void RelicEvolvesAtMilestonesWithReadableArt()
        {
            int[] milestones = { 0, 100, 400, 800, 1200, 1568 };
            for (int i = 0; i < milestones.Length; i++)
            {
                Assert.AreEqual(i, PachariRelic.Stage(milestones[i], 1568));
                if (i > 0) Assert.AreEqual(i - 1, PachariRelic.Stage(milestones[i] - 1, 1568));
                var tex = Resources.Load<Texture2D>($"Pachari/Relic/seal_{i}");
                Assert.IsNotNull(tex);
                Assert.IsTrue(tex.isReadable);
                Assert.AreEqual(tex.width, tex.height);
            }
        }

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
        public void SkillSurgeRollsItsXpOnceAndExpiresCleanly()
        {
            var events = new SkillEventManager(database, () => 0.5f);
            Assert.IsTrue(events.Start("mining", 1200f));
            Assert.AreEqual(25, events.XpBonusFor("mining"), "halfway between 10% and 40%");
            for (int i = 0; i < 5; i++) Assert.AreEqual(25, events.XpBonusFor("mining"), "the same for every action");
            Assert.That(events.SpeedBonusFor("mining"), Is.InRange(
                SkillEventManager.MinimumIntervalReductionPercent, SkillEventManager.MaximumIntervalReductionPercent));
            Assert.AreEqual(0, events.XpBonusFor("woodcutting"));

            events.Tick(1199f);
            Assert.IsTrue(events.IsActive);
            events.Tick(1f);
            Assert.IsFalse(events.IsActive);
            Assert.AreEqual(0, events.XpBonusFor("mining"));
        }

        [Test] public void SurgeRollsAreExactAndEndOnReload() => Cases.Run(this);
        [Case(0f, 10, 10)]
        [Case(0.3f, 19, 22)]
        [Case(1f, 40, 50)]
        private void SurgeRollsAreExactAndEndOnReload(float roll, int xp, int speed)
        {
            var events = new SkillEventManager(database, () => roll);
            events.Start("mining", 1200f);
            Assert.AreEqual(xp, events.XpBonusFor("mining"));
            Assert.AreEqual(speed, events.SpeedBonusFor("mining"));

            var session = GameSession.CreateNew(0, "Surge", System.DateTime.UtcNow, database);
            session.SkillEvents.Restore("mining", 900f, 1200f, 0d, speed, xp);
            var loaded = GameSession.FromSave(0, session.ToSaveData(System.DateTime.UtcNow), database);
            Assert.AreEqual(0, loaded.SkillEvents.XpBonusFor("mining"));
            Assert.AreEqual(0, loaded.SkillEvents.SpeedBonusFor("mining"));
        }

        [Test] public void CombatSurgeRollsExtraDamageForTheSurgingStyleOnly() => Cases.Run(this);
        [Case(0f, 10)]
        [Case(0.5f, 25)]
        [Case(1f, 40)]
        private void CombatSurgeRollsExtraDamageForTheSurgingStyleOnly(float roll, int damage)
        {
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var events = new SkillEventManager(db, () => roll);
            foreach (string style in new[] { "melee", "ranged", "magic" })
            {
                events.Start(style);
                Assert.AreEqual(damage, events.DamageBonusFor(style));
            }
            Assert.AreEqual(0, events.DamageBonusFor("melee"), "magic surges now, not melee");
            foreach (string other in new[] { "defence", "mining", "farming" })
            {
                events.Start(other);
                Assert.AreEqual(0, events.DamageBonusFor(other));
            }
        }

        [Test]
        public void CombatSurgeDamageIsDealtEndsWithTheSurgeAndEndsOnLogout()
        {
            var now = DateTime.UtcNow;
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var session = GameSession.CreateNew(0, "Fighter", now, db);
            foreach (string skill in new[] { "melee", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(60));
            var area = db.CombatAreas.First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(), "melee"));
            int normal = session.Combat.PlayerDamage();
            session.SkillEvents.Restore("magic", 600f, 600f, 0d, 30, 20, 40);
            Assert.AreEqual(normal, session.Combat.PlayerDamage(), "a magic surge does nothing for a sword");
            session.SkillEvents.Restore("melee", 600f, 600f, 0d, 30, 20, 40);
            Assert.AreEqual(normal * 1.4f, session.Combat.PlayerDamage(), 1f);

            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), db);
            Assert.AreEqual(0, loaded.SkillEvents.DamageBonusFor("melee"));
            session.TickSkillEvents(601f, null);
            Assert.AreEqual(normal, session.Combat.PlayerDamage(), "back to normal the moment it ends");
        }

        private static GameSession Farmer(DateTime now, out FarmingCropDefinition wheat)
        {
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var session = GameSession.CreateNew(0, "Farmer", now, db);
            wheat = session.Farming.GetCrop("wheat");
            return session;
        }

        /// <summary>Starts a farming surge at its top roll, so crops grow three times as fast.</summary>
        private static void TripleSpeedSurge(GameSession session, float seconds) =>
            session.SkillEvents.Restore("farming", seconds, seconds, 0d, 50, 20);

        [Test]
        public void FarmingSurgeSpeedsUpPlantedCropsOnlyWhileItRuns()
        {
            var now = DateTime.UtcNow;
            var session = Farmer(now, out _);
            var wheat = session.Farming.GetCrop("potato"); // an hour to grow: wheat now ripens inside a ten minute surge
            session.Inventory.Add("potato_seed", 15);
            Assert.IsTrue(session.Farming.TryPlant(0, "potato", now), "planted before the surge");
            long normal = session.Farming.GetPlot(0).growthDurationTicks;
            TripleSpeedSurge(session, 600f);
            Assert.IsTrue(session.Farming.TryPlant(1, "potato", now) == session.Farming.UnlockedPlotCount > 1);
            Assert.AreEqual(3d, session.CropGrowthRate, 0.001);
            var expected = session.TimeUntilRipe(0, now);
            Assert.AreEqual(wheat.GrowthHours * 3600 - 1200, expected.TotalSeconds, 1, "ten surge minutes are worth thirty");

            for (int second = 1; second <= 700; second++) session.TickSkillEvents(1f, null); // runs past the end
            now = now.AddSeconds(700);
            Assert.AreEqual(1d, session.CropGrowthRate, 0.001);
            Assert.AreEqual(expected.TotalSeconds - 700, session.TimeUntilRipe(0, now).TotalSeconds, 1, "the time shown never jumps");
            Assert.AreEqual(normal, session.Farming.GetPlot(0).growthDurationTicks);

            // The crop after this one takes the full normal time again.
            var ripe = now + session.TimeUntilRipe(0, now);
            Assert.AreEqual(1, session.Farming.Harvest(0, ripe.AddSeconds(1)).Harvested);
            Assert.IsTrue(session.Farming.TryPlant(0, "potato", ripe));
            Assert.AreEqual(TimeSpan.FromTicks(normal).TotalSeconds, session.TimeUntilRipe(0, ripe).TotalSeconds, 2);
        }

        [Test] public void FarmingSurgeRollsOneAndAHalfToThreeTimesGrowth() => Cases.Run(this);
        [Case(0f, 1.5)]
        [Case(0.5f, 2.25)]
        [Case(1f, 3)]
        private void FarmingSurgeRollsOneAndAHalfToThreeTimesGrowth(float roll, double rate)
        {
            var events = new SkillEventManager(UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"), () => roll);
            Assert.IsTrue(events.Start("farming"));
            Assert.AreEqual(rate, events.Current.GrowthRate, 0.0001);
        }

        [Test]
        public void PlantingInASurgeDoesNotKeepItsSpeed()
        {
            var now = DateTime.UtcNow;
            var session = Farmer(now, out var wheat);
            TripleSpeedSurge(session, 600f);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", now));
            Assert.AreEqual(wheat.GrowthHours, TimeSpan.FromTicks(session.Farming.GetPlot(0).growthDurationTicks).TotalHours, 0.001);
            Assert.IsTrue(session.Farming.ClearPlot(0));
            session.SkillEvents.Start("mining");
            Assert.AreEqual(1d, session.CropGrowthRate, "another skill's surge leaves crops alone");
        }

        [TestCase(600f, 300d, 0d)]
        [TestCase(600f, 2000d, 0d)]
        public void FarmingSurgeDoesNotBoostOfflineGrowth(float left, double away, double boosted)
        {
            var now = DateTime.UtcNow;
            var session = Farmer(now, out var wheat);
            var saved = now.AddSeconds(-away);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", saved));
            TripleSpeedSurge(session, left);
            var loaded = GameSession.FromSave(0, session.ToSaveData(saved), UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            double growthLeft = TimeSpan.FromTicks(loaded.Farming.GetPlot(0).nextHarvestUtcTicks - now.Ticks).TotalSeconds;
            Assert.AreEqual(wheat.GrowthHours * 3600 - away - boosted, growthLeft, 2);
        }

        [Test]
        public void OldCropsPlantedInASurgeGoBackToNormal()
        {
            var now = DateTime.UtcNow;
            var session = Farmer(now, out var wheat);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", now));
            var data = session.ToSaveData(now);
            var plot = data.farmingPlots[0];
            plot.growthDurationTicks /= 2;
            data.farmingPlots[0] = plot;
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            data.version = 9;
            Assert.AreEqual(wheat.GrowthHours, TimeSpan.FromTicks(GameSession.FromSave(0, data, db).Farming.GetPlot(0).growthDurationTicks).TotalHours, 0.001);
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
        public void SurgeRollsAreRareAndExpiredSavesWaitForActivePlay()
        {
            float roll = 1f / 180f;
            var events = new SkillEventManager(database, () => roll);
            events.Restore("mining", 60, 600, 3600);
            Assert.IsFalse(events.IsActive);
            events.Tick(60, "mining");
            Assert.IsFalse(events.IsActive);
            roll = .0055f;
            events.Tick(60, "mining");
            Assert.IsTrue(events.IsActive);
            events.Tick(2000, "mining");
            Assert.IsFalse(events.IsActive);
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
