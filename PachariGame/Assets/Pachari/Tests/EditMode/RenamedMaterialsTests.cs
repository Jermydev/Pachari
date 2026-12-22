using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The top tree is World Heartwood (22 December 2026). The ids stay starwood_*, so saves, trades and quests lose nothing.</summary>
    public class RenamedMaterialsTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private static readonly (string id, string name)[] Wood =
        {
            ("starwood_logs", "World Heartwood Logs"), ("starwood_sticks", "World Heartwood Sticks"),
            ("starwood_longbow", "World Heartwood Longbow"), ("starwood_crossbow", "World Heartwood Crossbow"),
            ("starwood_spear", "World Heartwood Spear"), ("starwood_staff", "World Heartwood Staff"), ("starwood_wand", "World Heartwood Wand"),
        };

        [Test]
        public void TheTreeAndItsThingsHaveTheNewNameAndTheOldIds()
        {
            foreach (var (id, name) in Wood) Assert.AreEqual(name, database.FindItem(id).DisplayName, id);
            Assert.AreEqual("Chop World Heartwood", database.FindAction("woodcutting.starwood").DisplayName);
            Assert.AreEqual("Shape World Heartwood Crossbow", database.FindAction("woodworking.starwood_crossbow").DisplayName);
            Assert.AreEqual("Carve World Heartwood Wand", database.FindAction("woodworking.starwood_wand").DisplayName);
        }

        [Test]
        public void TheShownNameComesFromTheOldWord()
        {
            Assert.AreEqual("World Heartwood Logs", ShownNames.Of("Starwood Logs"));
            Assert.AreEqual("Shape World Heartwood Crossbow", ShownNames.Of("Shape Starwood Crossbow"));
            Assert.AreEqual("Silver Bar", ShownNames.Of("Silver Bar"));
        }

        [Test]
        public void NoOldWordStandsInAnyNameOrTextAPlayerSees()
        {
            var seen = new List<string>();
            foreach (var item in database.AllItems) { seen.Add(item.DisplayName); seen.Add(item.Description); }
            foreach (var skill in database.Skills) foreach (var action in skill.Actions) if (action != null) seen.Add(action.DisplayName);
            foreach (string text in seen) StringAssert.DoesNotContain("Starwood", text ?? "");
        }
    }
}
