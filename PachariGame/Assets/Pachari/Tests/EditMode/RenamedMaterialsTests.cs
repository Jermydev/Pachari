using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The top tree is Heartwood and the top metal Nightfall (22 December 2026). The ids stay starwood_* and worldheart_*, so saves, trades and quests lose nothing.</summary>
    public class RenamedMaterialsTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private static readonly (string id, string name)[] Wood =
        {
            ("starwood_logs", "Heartwood Logs"), ("starwood_sticks", "Heartwood Sticks"),
            ("starwood_bow", "Heartwood Longbow"), ("starwood_crossbow", "Heartwood Crossbow"),
            ("starwood_spear", "Heartwood Spear"), ("starwood_staff", "Heartwood Staff"), ("starwood_wand", "Heartwood Wand"),
        };

        [Test]
        public void TheTreeAndItsThingsHaveTheNewNameAndTheOldIds()
        {
            foreach (var (id, name) in Wood) Assert.AreEqual(name, database.FindItem(id).DisplayName, id);
            Assert.AreEqual("Chop Heartwood", database.FindAction("woodcutting.starwood").DisplayName);
            Assert.AreEqual("Shape Heartwood Crossbow", database.FindAction("woodworking.starwood_crossbow").DisplayName);
            Assert.AreEqual("Carve Heartwood Wand", database.FindAction("woodworking.starwood_wand").DisplayName);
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
            Assert.AreEqual("Heartwood Logs", ShownNames.Of("Starwood Logs"));
            Assert.AreEqual("Shape Heartwood Crossbow", ShownNames.Of("Shape Starwood Crossbow"));
            Assert.AreEqual("Nightfall Bar", ShownNames.Of("Worldheart Bar"));
            Assert.AreEqual("Mine Tourmaline Vein", ShownNames.Of("Mine Jade Vein"));
            Assert.AreEqual("Silver Bar", ShownNames.Of("Silver Bar"));
            Assert.AreEqual("Prepare Miner's Hand Pie", ShownNames.Of("Prepare Miner's Handpie"));
            Assert.AreEqual("Flour-Dusted Trousers", ShownNames.Of("Flour-dusted Trousers"));
        }

        /// <summary>Jade became Tourmaline. Saves, trades and quests know it by its old ids.</summary>
        [Test]
        public void JadeIsCalledTourmalineAndKeepsItsIds()
        {
            foreach (var (id, name) in new[] { ("uncut_jade", "Uncut Tourmaline"), ("jade_ring", "Tourmaline Ring"), ("jade_necklace", "Tourmaline Necklace") })
                Assert.AreEqual(name, database.FindItem(id).DisplayName, id);
            Assert.AreEqual(("mining.jade_vein", "Mine Tourmaline Vein"), (database.FindSourceAction("uncut_jade").Id, database.FindSourceAction("uncut_jade").DisplayName));
            Assert.AreEqual("Set Tourmaline Ring", database.FindSourceAction("jade_ring").DisplayName);
            Assert.AreEqual("Set Tourmaline Necklace", database.FindSourceAction("jade_necklace").DisplayName);
        }

        [Test]
        public void NoOldWordStandsInAnyNameOrTextAPlayerSees()
        {
            var seen = new List<string>();
            foreach (var item in database.AllItems) { seen.Add(item.DisplayName); seen.Add(item.Description); }
            foreach (var skill in database.Skills) foreach (var action in skill.Actions) if (action != null) seen.Add(action.DisplayName);
            foreach (string text in seen) { StringAssert.DoesNotContain("Starwood", text ?? ""); StringAssert.DoesNotContain("Worldheart", text ?? ""); StringAssert.DoesNotContain("Jade", text ?? ""); }
        }
    }
}
