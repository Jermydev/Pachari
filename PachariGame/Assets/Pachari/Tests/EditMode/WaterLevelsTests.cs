using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The second water of a rod opens four levels later than it did. Nobody who had it open loses it.</summary>
    public class WaterLevelsTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static SaveData Copy(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

        /// <summary>A save from before the change, eight hours old, with the rod of that level in the hand and this water being fished.</summary>
        private static SaveData Old(SkillDatabase db, SkillAction water, int level)
        {
            var session = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
            session.Skills.SetXp("fishing", XpTable.XpForLevel(level));
            var rod = db.Get("fishing").EquipmentItems.First(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit") && i.ToolTier == water.RequiredToolTier);
            session.Equipment.Unequip("fishing", EquipmentSlot.Tool, session.Inventory);
            Assert.IsTrue(session.Equipment.Restore("fishing", EquipmentSlot.Tool, rod.Id, db, 99), rod.Id);
            var data = session.SaveDataAsOf(DateTime.UtcNow.AddHours(-8).Ticks);
            (data.currentActionId, data.keptRecipes) = (water.Id, null);
            return data;
        }

        private static IEnumerable<string> Waters => new[] { "creek", "millpond", "pond", "river", "falls", "coast", "grotto", "kelp", "sea", "reef", "lagoon" };

        [Test]
        public void WhoFishesThereGoesOnFishingAndKeepsTheWater([ValueSource(nameof(Waters))] string id)
        {
            var db = Database();
            var water = db.FindAction("fishing." + id + ".deep");
            int before = water.RequiredLevel - WaterLevels.Later;
            var data = Old(db, water, before);
            var session = GameSession.FromSave(0, Copy(data), db);
            Assert.AreEqual(water.Id, session.Runner.Current?.Id, "the line is still in the water");
            var report = session.ApplyOfflineProgress(data.LastSavedUtc, DateTime.UtcNow);
            Assert.Greater(report.Completions, 1000, "the whole night was fished");
            // For good, also after the next start; and nothing else opened.
            var again = GameSession.FromSave(0, Copy(session.ToSaveData(DateTime.UtcNow)), db);
            Assert.IsTrue(water.IsUnlocked(again.Skills));
            CollectionAssert.AreEqual(new[] { water.Id }, again.Skills.KeptRecipes);
            // A new player gets there four levels later, also after a start in between.
            var fresh = GameSession.CreateNew(0, "New", DateTime.UtcNow, db);
            fresh.Skills.SetXp("fishing", XpTable.XpForLevel(before));
            Assert.IsFalse(water.IsUnlocked(GameSession.FromSave(0, Copy(fresh.ToSaveData(DateTime.UtcNow)), db).Skills));
        }

        [Test]
        public void BaitOfTheFishFromThereComesWithTheWaterAndStaysWithWhoHadIt()
        {
            var db = Database();
            foreach (var (id, before, fish) in new[] { ("cooking.chum.perch", 16, "fishing.millpond.deep"), ("cooking.chum.barracuda", 78, "fishing.reef.deep") })
            {
                var chum = db.FindAction(id);
                Assert.AreEqual(db.FindAction(fish).RequiredLevel, chum.RequiredLevel, id);
                foreach (var (level, had) in new[] { (before - 1, false), (before, true), (chum.RequiredLevel - 1, true) })
                {
                    var session = GameSession.CreateNew(0, "Cook", DateTime.UtcNow, db);
                    session.Skills.SetXp("cooking", XpTable.XpForLevel(level));
                    Assert.IsFalse(chum.IsUnlocked(session.Skills), $"{id}, {level}: a new player");
                    Assert.IsFalse(chum.IsUnlocked(GameSession.FromSave(0, Copy(session.ToSaveData(DateTime.UtcNow)), db).Skills), $"{id}, {level}: after a start in between");
                    var old = session.ToSaveData(DateTime.UtcNow);
                    old.keptRecipes = null;
                    var again = GameSession.FromSave(0, Copy(GameSession.FromSave(0, Copy(old), db).ToSaveData(DateTime.UtcNow)), db);
                    Assert.AreEqual(had, chum.IsUnlocked(again.Skills), $"{id}, {level}: from before");
                }
            }
        }

        [Test]
        public void ANewPlayerFindsSomethingNewTwiceAsOften()
        {
            var levels = Database().Get("fishing").Actions.Where(a => a != null && a.CatchesFromTool).Select(a => a.RequiredLevel).OrderBy(l => l).ToList();
            CollectionAssert.AllItemsAreUnique(levels);
            for (int i = 1; i < levels.Count; i++) Assert.LessOrEqual(levels[i] - levels[i - 1], i == 1 ? 7 : 5, $"{levels[i - 1]} to {levels[i]}");

        }
    }
}
