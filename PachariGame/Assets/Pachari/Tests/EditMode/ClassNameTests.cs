using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Knight, Ranger and Mage are names on the screen only: the ids in the saves are the old ones, and damage has its own words.</summary>
    public class ClassNameTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [TestCase("melee", "Knight")]
        [TestCase("ranged", "Ranger")]
        [TestCase("magic", "Mage")]
        public void AClassHasOneName(string id, string name)
        {
            Assert.AreEqual(name, database.Get(id).DisplayName);
            Assert.AreEqual(name, CombatManager.StyleName(id));
        }

        [Test]
        public void ASetWithTheOldNameOfTheGameIsShownWithTheNewOneAndSavedAsItWas()
        {
            var session = GameSession.CreateNew(0, "Sets", DateTime.UtcNow, database);
            var save = session.ToSaveData(DateTime.UtcNow);
            var sword = new List<EquipmentEntry> { new() { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "copper_sword" } };
            save.gearSets = new List<GearSetEntry> { new() { name = "Melee 2", style = "melee", pieces = sword }, new() { name = "Melee for Karn", style = "melee", pieces = sword } };
            session.GearSets.Restore(save);
            CollectionAssert.AreEqual(new[] { "Knight 2", "Melee for Karn" }, session.GearSets.All.Select(s => s.Name));
            Assert.IsFalse(session.GearSets.Rename(session.GearSets.All[0], "Knight 2"), "looking at it changes nothing");
            session.GearSets.Save(save);
            CollectionAssert.AreEqual(new[] { "Melee 2", "Melee for Karn" }, save.gearSets.Select(s => s.name));
        }

        [TestCase("melee", "melee")]
        [TestCase("archer", "ranged")]
        [TestCase("magic", "magic")]
        [TestCase("ranger", "ranged")]
        public void TheSearchStillKnowsTheOldWords(string typed, string id)
        {
            var found = new EverythingSearch(GameSession.CreateNew(0, "Search", DateTime.UtcNow, database), database).Find(typed);
            Assert.IsTrue(found.Groups.Any(g => g.group == SearchGroup.Skills && g.entries.Any(e => e.Id == id)), typed);
        }
    }
}
