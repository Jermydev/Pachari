using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The story prepares for its last boss: who did all it asked for wins with the armour it led to and the potions Ysolde hands out. And the
    /// card of a dungeon names the potion that is strong enough and where it comes from.
    /// </summary>
    public class LastBossTests
    {
        private const string Divine = "divine_health_potion", Grand = "grand_health_potion";
        private static readonly EquipmentSlot[] Places = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool };
        private static readonly string[] Cobalt = { "cobalt_helmet", "cobalt_chestplate", "cobalt_leggings", "cobalt_boots", "cobalt_sword" };

        private SkillDatabase database;
        private DungeonDefinition throne;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            throne = database.Dungeons.Single(d => d.Id == "hollow_throne");
        }

        private GameSession Fighter(string style, string[] gear, string potion, long potions)
        {
            var session = GameSession.CreateNew(0, "Last", DateTime.UtcNow, database);
            session.Skills.SetXp(style, XpTable.XpForLevel(95));
            session.Skills.SetXp("defence", XpTable.XpForLevel(StoryPartThree.LastBossDefence));
            for (int i = 0; i < Places.Length; i++)
            {
                session.Inventory.Add(gear[i], 1);
                Assert.IsTrue(session.Combat.TryEquipItem(style, Places[i], database.FindItem(gear[i])), $"{gear[i]}: {session.Combat.LastMessage}");
            }
            // Marla gives these two (Marla's Answer).
            session.Inventory.Add("emerald_necklace", 1);
            session.Inventory.Add("cobalt_shield", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Charm, database.FindItem("emerald_necklace")), session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.TryEquipItem("defence", EquipmentSlot.Tool, database.FindItem("cobalt_shield")), session.Combat.LastMessage);
            if (style == "ranged")
            {
                session.Inventory.Add("cedar_arrows", 5000);
                session.Combat.TryEquipItem(style, EquipmentSlot.Ammo, database.FindItem("cedar_arrows"));
            }
            session.Inventory.Add(potion, potions);
            session.Combat.TryEquipItem(style, EquipmentSlot.Potion, database.FindItem(potion));
            return session;
        }

        [TestCase("melee", "cobalt_helmet", "cobalt_chestplate", "cobalt_leggings", "cobalt_boots", "cobalt_sword")]
        [TestCase("ranged", "moose_leather_hood", "moose_leather_body", "moose_leather_chaps", "moose_leather_boots", "cedar_bow")]
        [TestCase("magic", "spidersilk_cloth_hood", "spidersilk_cloth_robe", "spidersilk_cloth_leggings", "spidersilk_cloth_shoes", "cedar_wand")]
        public void WhoFollowedTheStoryWins(string style, params string[] gear)
        {
            var session = Fighter(style, gear, Divine, StoryPartThree.LastBossPotions);
            // The story asked for the levels that make this gear.
            foreach (string piece in gear)
            {
                var (skill, level) = QuestGoods.MakerOf(database, piece).Value;
                int asked = session.Quests.Definitions.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring)
                    .Select(p => QuestGoods.MakerOf(database, p.TargetId).Value).Where(m => m.skill == skill).Max(m => m.level);
                Assert.LessOrEqual(level, asked, $"{piece}: {skill.Id}");
            }
            Assert.IsTrue(session.Quests.Definitions.SelectMany(q => q.Parts).Any(p => p.Kind == QuestPartKind.Level && p.TargetId == "defence" && p.Count == StoryPartThree.LastBossDefence));
            foreach (string gift in new[] { "emerald_necklace", "cobalt_shield" })
                Assert.IsTrue(session.Quests.Definitions.Any(q => q.ItemRewards.Any(r => r.ItemIds.Contains(gift))), gift);
            var (text, ready) = session.Combat.WhatToBring(throne, style);
            Assert.IsTrue(ready, text);
            StringAssert.StartsWith("Bring ", text);
        }

        [Test]
        public void ThePotionsForTheLastBossComeWithTheHuntAndNotBesideIt()
        {
            // A mage once drank them on the hunt that stood beside the supper, and stood before the last boss without.
            var quests = GameSession.CreateNew(0, "Last", DateTime.UtcNow, database).Quests;
            var giver = quests.Definitions.Single(q => quests.GetResolvedRewards(q).Any(r => r.item.Id == Divine && r.quantity == StoryPartThree.LastBossPotions));
            Assert.IsNotEmpty(giver.TargetEnemyId);
        }

        [Test]
        public void YsoldesPotionsComeRightBeforeTheLastBoss()
        {
            var quests = GameSession.CreateNew(0, "Last", DateTime.UtcNow, database).Quests;
            var finale = quests.Definitions.Single(q => q.Id == LastAct.Finale);
            long given = quests.Definitions.Where(q => q.Stop == finale.Stop - 1).SelectMany(q => quests.GetResolvedRewards(q)).Where(r => r.item.Id == Divine).Sum(r => r.quantity);
            Assert.GreaterOrEqual(given, StoryPartThree.LastBossPotions);
        }

        [Test]
        public void TheCardNamesThePotionThatIsStrongEnoughAndWhereItComesFrom()
        {
            var session = Fighter("melee", Cobalt, Grand, 1000);
            var (text, ready) = session.Combat.WhatToBring(throne, "melee");
            Assert.IsFalse(ready);
            Assert.AreEqual("Grand Health Potions are too weak here: you can fall at any time. Divine Health Potions are strong enough: brew them at Alchemy 88, or trade marks with Garrick.", text);

            session = Fighter("melee", Cobalt, Divine, 40);
            (text, ready) = session.Combat.WhatToBring(throne, "melee");
            Assert.IsFalse(ready);
            StringAssert.IsMatch(@"^Bring \d+ × Divine Health Potion\. You have 40", text);
            StringAssert.EndsWith("For more, brew them at Alchemy 88, or trade marks with Garrick.", text);
        }

        [Test]
        public void AnEmptyPlaceIsNotToBlameWhenAllOfTheArmourIsFarTooWeak()
        {
            var session = Fighter("melee", new[] { "copper_helmet", "copper_chestplate", "copper_leggings", "copper_boots", "cobalt_sword" }, Divine, 1000);
            Assert.AreEqual(CombatManager.CrushingText, session.Combat.WhatToBring(throne, "melee").text);
            session.Equipment.Unequip("melee", EquipmentSlot.Boots, session.Inventory);
            Assert.AreEqual(CombatManager.CrushingText, session.Combat.WhatToBring(throne, "melee").text, "with the boots they are crushed as well");
        }

        [Test]
        public void GarrickIsNamedOnlyWhenHeTrades()
        {
            // Ghelbak's Camp is for level 8, and Garrick has no work before level 10.
            foreach (int level in new[] { 8, Contracts.MinimumLevel })
            {
                var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
                session.Skills.SetXp("melee", XpTable.XpForLevel(level));
                Assert.AreEqual(level == Contracts.MinimumLevel, session.Contracts.IsOpen);
                Assert.AreEqual(session.Contracts.IsOpen, PotionPlaces.Ways(session, database, session.Contracts.Potion).Contains("Garrick"), $"level {level}");
            }
        }

        [Test]
        public void APlaceThatAFallHasEmptiedIsNamed()
        {
            var session = Fighter("melee", Cobalt, Divine, 1000);
            session.Equipment.Unequip("melee", EquipmentSlot.Chest, session.Inventory);
            Assert.IsTrue(session.Combat.CanBeCrushed(throne, "melee"));
            Assert.AreEqual("One blow can take all your health here: you wear no chest armor. Better potions do not help.", session.Combat.WhatToBring(throne, "melee").text);
            foreach (var place in Places.Take(4)) session.Equipment.Unequip("melee", place, session.Inventory);
            Assert.AreEqual(CombatManager.CrushingText, session.Combat.WhatToBring(throne, "melee").text);
        }
    }
}
