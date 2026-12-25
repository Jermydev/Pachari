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
            Quests.Restore(Quests.Definitions.TakeWhile(q => q != quest).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            Quests.TakeNext();
        }

        private static readonly string[] Styles = { "melee", "ranged", "magic" };

        [Test] public void TheStoryGivesNoGearForFighting() => Cases.Run(this);
        private void TheStoryGivesNoGearForFighting([ValueSource(nameof(Styles))] string style)
        {
            // "The story shouldn't give you armor. You should have to craft it." The lantern is the trophy of the last boss.
            Level(style, 40);
            foreach (var quest in Quests.Definitions)
                foreach (var (item, _) in Quests.GetResolvedRewards(quest).Where(r => r.item.Id != LastAct.LanternId))
                    Assert.IsFalse(item.IsEquipment && item.EquipmentSkillId is "melee" or "ranged" or "magic" or "defence" or "combat", $"{quest.Id} gives {item.Id}");
        }

        [Test]
        public void PotionsFromTheStoryAreABonusAndManyQuestsGiveWhatTheyAreBrewedFrom()
        {
            var brews = Quests.Definitions.Where(q => q.ItemRewards.Any(r => r.Brews != null)).ToList();
            Assert.Greater(brews.Count, 25);
            foreach (var quest in brews)
                foreach (var reward in quest.ItemRewards.Where(r => r.Brews != null))
                {
                    var made = QuestGoods.MadeFrom(database, reward.Brews, reward.Quantity);
                    Assert.IsNotEmpty(made, quest.Id);
                    CollectionAssert.IsSubsetOf(made, Quests.GetResolvedRewards(quest), $"{quest.Id}: all it takes for {reward.Quantity} × {reward.Brews}");
                }
            foreach (var quest in Quests.Definitions)
                Assert.LessOrEqual(Quests.GetResolvedRewards(quest).Where(r => r.item.HealingAmount > 0 && r.item.Id.EndsWith("_health_potion")).Sum(r => r.quantity), 20, quest.Id);
        }

        [Test] public void TheWardenLeavesMaterialForTheStyleThatBeatHim() => Cases.Run(this);
        [Case("melee", "iron_bar")]
        [Case("ranged", "cow_leather")]
        [Case("magic", "hemp_cloth")]
        private void TheWardenLeavesMaterialForTheStyleThatBeatHim(string style, string material)
        {
            // A better style does not matter: the one of the win does.
            Level("melee", 40); Level(style, 20);
            var finale = Quests.Definitions.Single(q => q.TargetEnemyId == "geode_warden");
            ComeTo(finale);
            Quests.RecordEnemyDefeat("geode_warden", style);
            CollectionAssert.Contains(Quests.GetResolvedRewards(finale), (database.FindItem(material), style == "melee" ? 40L : 20L), "the card shows what will be given, 20 bars for everybody included");
            Assert.IsTrue(Quests.TryClaim(finale.Id), Quests.LastMessage);
            foreach (string other in new[] { "cow_leather", "hemp_cloth" }) Assert.AreEqual(other == material ? 20 : 0, session.Inventory.Count(other), other);
            Assert.AreEqual(style == "melee" ? 40 : 20, session.Inventory.Count("iron_bar"));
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
