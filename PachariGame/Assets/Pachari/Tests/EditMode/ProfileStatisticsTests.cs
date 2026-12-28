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
    public sealed class ProfileStatisticsTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database);
        }

        private SkillAction StarterWoodcutting() => database.Get("woodcutting").Actions
            .First(action => action != null && action.RequiredLevel == 1 && action.Item != null);

        [Test]
        public void LiveAndOfflineActionsShareDiscoveriesButKeepTimeSeparateAcrossSaves()
        {
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Records", now, database).WithoutPetLuck();
            var action = StarterWoodcutting();
            Assert.IsTrue(session.Runner.TryStart(action));
            double duration = session.Runner.CurrentDuration;
            session.TrackOnlineTime(duration * 2.05);
            Assert.AreEqual(2, session.Runner.Tick(duration * 2.05));
            Assert.IsTrue(session.Inventory.TryRemove(action.Item.Id, session.Inventory.Count(action.Item.Id)));

            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(now)));
            var restored = GameSession.FromSave(0, data, database).WithoutPetLuck();
            Assert.Zero(restored.Inventory.Count(action.Item.Id));
            CollectionAssert.Contains(restored.Statistics.ForSkill("woodcutting").FoundItemIds, action.Item.Id);
            var after = now.AddSeconds(duration * 3.1);
            var away = restored.ApplyOfflineProgress(now, after);
            Assert.AreEqual(3, away.Completions);

            var stats = restored.Statistics.ForSkill("woodcutting");
            Assert.AreEqual(5, stats.ActionsCompleted);
            Assert.That(stats.OnlineSeconds, Is.EqualTo(duration * 2.05).Within(.001));
            Assert.That(stats.OfflineSeconds, Is.EqualTo((after - now).TotalSeconds).Within(.001));
            Assert.That(restored.Statistics.PlaytimeSeconds, Is.EqualTo(stats.OnlineSeconds).Within(.001));
            CollectionAssert.Contains(stats.FoundItemIds, action.Item.Id);
            CollectionAssert.Contains(restored.Statistics.FoundItemIds, action.Item.Id);
        }

        [Test]
        public void LegacySaveRestoresEvidenceWithoutInventingPerStyleActivity()
        {
            var now = DateTime.UtcNow;
            var action = StarterWoodcutting();
            var data = new SaveData { version = 10, profileName = "Old profile", createdUtcTicks = now.Ticks };
            data.items.Add(new ItemCountEntry { id = action.Item.Id, count = 4 });
            data.combatRecords.Add(new ItemCountEntry { id = "goblin_scout", count = 8 });
            data.combatRecords.Add(new ItemCountEntry { id = "summit_map", count = 1 });
            var session = GameSession.FromSave(0, data, database);

            CollectionAssert.Contains(session.Statistics.FoundItemIds, action.Item.Id);
            CollectionAssert.Contains(session.Statistics.ForSkill("woodcutting").FoundItemIds, action.Item.Id);
            Assert.AreEqual(8, session.Statistics.MonstersFought["goblin_scout"]);
            Assert.IsFalse(session.Statistics.MonstersFought.ContainsKey("summit_map"));
            Assert.IsEmpty(session.Statistics.ForSkill("melee").MonstersFought);
            Assert.Zero(session.Statistics.ForSkill("woodcutting").ActionsCompleted);
            Assert.Zero(session.Statistics.PlaytimeSeconds);
        }

        [Test]
        public void CombatEncounterIsNotCountedTwiceWhenResumingSave()
        {
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Scout records", now, database);
            var area = database.CombatAreas.Single(candidate => candidate.Id == "goblin_forest");
            var enemy = area.Enemies.Single(candidate => candidate.Id == "goblin_scout");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"));
            session.TrackOnlineTime(2);
            var resumed = GameSession.FromSave(0, session.ToSaveData(now), database);
            Assert.IsTrue(resumed.Combat.IsActive);
            Assert.AreEqual(1, resumed.Statistics.MonstersFought[enemy.Id]);
            Assert.AreEqual(1, resumed.Statistics.ForSkill("melee").MonstersFought[enemy.Id]);
            Assert.AreEqual(2, resumed.Statistics.ForSkill("defence").OnlineSeconds);
        }

        [Test]
        public void PassiveFarmingCountsHarvestCyclesAndTimeAlongsideAnotherSkill()
        {
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Harvest records", now, database).WithoutPetLuck();
            var crop = session.Farming.GetCrop("wheat");
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, now));
            Assert.IsTrue(session.Runner.TryStart(StarterWoodcutting()));
            session.TrackOnlineTime(10);
            session.Runner.Stop();
            var after = now.AddTicks(session.Farming.GrowthTicks(crop) * 2 + TimeSpan.TicksPerSecond);
            session.ApplyOfflineProgress(now, after);

            var farming = session.Statistics.ForSkill("farming");
            Assert.AreEqual(0, farming.ActionsCompleted, "ripe, and it waits");
            session.Farming.HarvestAll(after);
            Assert.AreEqual(1, farming.ActionsCompleted);
            Assert.AreEqual(10, farming.OnlineSeconds);
            Assert.AreEqual(10, session.Statistics.ForSkill("woodcutting").OnlineSeconds);
            Assert.That(farming.OfflineSeconds, Is.EqualTo(TimeSpan.FromTicks(session.Farming.GrowthTicks(crop)).TotalSeconds).Within(2), "the time it lay there ripe is no work");
            CollectionAssert.Contains(farming.FoundItemIds, crop.ProduceItem.Id);
        }
    }
}
