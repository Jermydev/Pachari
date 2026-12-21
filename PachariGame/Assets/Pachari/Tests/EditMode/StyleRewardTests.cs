using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The story gives gear that its player can use, and tells who has no bow or staff yet where the first one comes from.</summary>
    public class StyleRewardTests
    {
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Style", DateTime.UtcNow, database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));

        private void ComeTo(QuestDefinition quest)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < quest.Stop).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            Quests.TakeNext();
        }

        private static readonly string[] Styles = { "melee", "ranged", "magic" };

        [Test]
        public void EveryPieceOfGearTheStoryGivesSuitsTheStyle([ValueSource(nameof(Styles))] string style)
        {
            Level(style, 40);
            foreach (var quest in Quests.Definitions)
                foreach (var (item, _) in Quests.GetResolvedRewards(quest).Where(r => r.item.IsEquipment && r.item.EquipmentSkillId is "melee" or "ranged" or "magic" or "defence"))
                {
                    string worn = item.ArmourStyle ?? (item.IsShield ? "melee" : item.EquipmentSkillId);
                    Assert.AreEqual(style, worn, $"{quest.Id} gives {item.Id}");
                }
        }

        [TestCase("melee", "moonfang_blade")]
        [TestCase("ranged", "briarstring")]
        [TestCase("magic", "boglight_wand")]
        public void TheWardenLeavesAWeaponForTheStyleThatBeatHim(string style, string weapon)
        {
            // A better style does not matter: the one of the win does.
            Level("melee", 40); Level(style, 20);
            var finale = Quests.Definitions.Single(q => q.TargetEnemyId == "geode_warden");
            ComeTo(finale);
            Quests.RecordEnemyDefeat("geode_warden", style);
            CollectionAssert.Contains(Quests.GetResolvedRewards(finale).Select(r => r.item.Id), weapon, "the card shows what will be given");
            Assert.IsTrue(Quests.TryClaim(finale.Id), Quests.LastMessage);
            foreach (string other in new[] { "moonfang_blade", "briarstring", "boglight_wand" }) Assert.AreEqual(other == weapon ? 1 : 0, session.Inventory.Count(other), other);
            Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, database.FindItem(weapon)), session.Combat.LastMessage);
        }

        [TestCase("ranged", "To fight with Ranged you need a bow or a crossbow. Make a Roughwood Bow with Woodworking (level 1, from 5 × Pine Logs), then start the fight again.", "rough_bow")]
        [TestCase("magic", "To fight with Magic you need a staff or a wand. Make a Pine Staff with Woodworking (level 1, from 6 × Pine Logs), then start the fight again.", "pine_staff")]
        public void TheFirstFightSaysWhereAWeaponComesFrom(string style, string words, string weapon)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            var scout = area.Enemies.First(e => e.Id == "goblin_scout");
            Assert.IsFalse(session.Combat.StartAreaCombat(area, scout, style));
            Assert.AreEqual(words, session.Combat.LastMessage);
            session.Inventory.Add(weapon, 1);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style), "once it is made the fight begins: it is put on by itself");
        }

        [Test]
        public void ADungeonSaysItToo()
        {
            foreach (string style in Styles) Level(style, 50);
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            Assert.IsFalse(session.Combat.StartDungeon(database.Dungeons[0], "ranged"));
            StringAssert.Contains("Make a Roughwood Bow with Woodworking", session.Combat.LastMessage);
        }
    }
}
