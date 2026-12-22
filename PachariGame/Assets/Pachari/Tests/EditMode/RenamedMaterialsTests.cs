using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The top tree is World Heartwood and the top metal Nightfall (22 December 2026). The ids stay starwood_* and worldheart_*, so saves, trades and quests lose nothing.</summary>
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


        private static readonly (string id, string name)[] Metal =
        {
            ("worldheart_ore", "Nightfall Ore"), ("worldheart_bar", "Nightfall Bar"), ("worldheart_sword", "Nightfall Sword"),
            ("worldheart_helmet", "Nightfall Helmet"), ("worldheart_chestplate", "Nightfall Chestplate"), ("worldheart_leggings", "Nightfall Leggings"),
            ("worldheart_boots", "Nightfall Boots"), ("worldheart_shield", "Nightfall Shield"), ("worldheart_arrowheads", "Nightfall Arrowheads"),
            ("worldheart_arrows", "Nightfall Arrows"), ("worldheart_bolt_heads", "Nightfall Bolt Heads"), ("worldheart_bolts", "Nightfall Bolts"),
            ("worldheart_codex", "Nightfall Codex"),
        };

        [Test]
        public void TheMetalAndItsThingsHaveTheNewNameAndTheOldIds()
        {
            foreach (var (id, name) in Metal) Assert.AreEqual(name, database.FindItem(id).DisplayName, id);
            Assert.AreEqual("Mine Nightfall Ore", database.FindAction("mining.worldheart_ore").DisplayName);
            Assert.AreEqual("Forge Nightfall Sword", database.FindAction("smithing.worldheart_sword").DisplayName);
        }

        [Test]
        public void TheSetIsCalledNightfallAndKeepsItsPieces()
        {
            var set = Pachari.Skills.SmithingArmourSet.ForPiece("worldheart_helmet");
            Assert.AreEqual("Nightfall", set.Name);
            CollectionAssert.AreEqual(new[] { "worldheart_helmet", "worldheart_chestplate", "worldheart_leggings", "worldheart_boots" }, set.Pieces);
        }

        [Test]
        public void TheShownNameComesFromTheOldWord()
        {
            Assert.AreEqual("World Heartwood Logs", ShownNames.Of("Starwood Logs"));
            Assert.AreEqual("Shape World Heartwood Crossbow", ShownNames.Of("Shape Starwood Crossbow"));
            Assert.AreEqual("Nightfall Bar", ShownNames.Of("Worldheart Bar"));
            Assert.AreEqual("Silver Bar", ShownNames.Of("Silver Bar"));
        }

        [Test]
        public void NoOldWordStandsInAnyNameOrTextAPlayerSees()
        {
            var seen = new List<string>();
            foreach (var item in database.AllItems) { seen.Add(item.DisplayName); seen.Add(item.Description); }
            foreach (var skill in database.Skills) foreach (var action in skill.Actions) if (action != null) seen.Add(action.DisplayName);
            foreach (string text in seen) { StringAssert.DoesNotContain("Starwood", text ?? ""); StringAssert.DoesNotContain("Worldheart", text ?? ""); }
        }
    }
}
