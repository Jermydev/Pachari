using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>No picture waits until hundreds of dungeon runs are tried out: the shop and what is said about a run ask step by step, and get the same answer.</summary>
    public class DungeonJudgingTests
    {
        private static readonly string[] Kinds = { "tiny_health_potion", "minor_health_potion", "small_health_potion", "medium_health_potion", "large_health_potion", "greater_health_potion", "superior_health_potion", "grand_health_potion" };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        /// <summary>One look tries one run, however fast the PC is.</summary>
        private GameSession Fighter(int level, int gear, string potion)
        {
            var session = RaidSimulation.Crafted(database, gear, 0);
            session.Combat.Patience = 0;
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
            session.Inventory.Set(potion, 5000);
            session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(potion), session.Inventory, 99);
            return session;
        }

        private static int LevelOf(DungeonDefinition dungeon) => dungeon.Waves.Max(w => w.Enemy.Level);

        private const int Looks = 20;

        // Fights whose answer takes more looks than that: those that are lost only now and then, or never. None is left when one look works it all out.
        private IEnumerable<(int level, int gear, string potion, DungeonDefinition dungeon)> Slow(Func<CombatManager, DungeonDefinition, bool> isKnown = null)
        {
            foreach (var (level, gear) in new[] { (53, 41), (60, 50), (75, 60), (90, 75), (97, 90) })
                foreach (string potion in Kinds)
                    foreach (var dungeon in database.Dungeons.Where(d => LevelOf(d) <= level && LevelOf(d) > level - 30))
                        if (Fighter(level, gear, potion) is var session && session.Combat.StartDungeon(dungeon, "melee")
                            && Enumerable.Range(0, Looks).All(_ => !(isKnown?.Invoke(session.Combat, dungeon) ?? session.Combat.KnowsRun(dungeon)))) yield return (level, gear, potion, dungeon);
        }

        /// <summary>After a fall and in the welcome window: worked out a little with every picture, and then the same answer.</summary>
        [Test]
        public void WhichPotionIsTooWeakIsWorkedOutInTheMeantimeToo()
        {
            var slow = Slow((combat, _) => combat.KnowsOnlyWeakPotion).Take(2).ToList();
            Assert.IsNotEmpty(slow, "all is worked out in one long picture");
            foreach (var (level, gear, potion, dungeon) in slow)
            {
                string where = $"{dungeon.Id} at {level} with {potion}";
                var patient = Fighter(level, gear, potion);
                Assert.IsTrue(patient.Combat.StartDungeon(dungeon, "melee"), where);
                int pictures = 0;
                while (!patient.Combat.KnowsOnlyWeakPotion) Assert.Less(++pictures, 20000, where);
                Assert.GreaterOrEqual(pictures, Looks, "not in one long picture");
                var straight = Fighter(level, gear, potion);
                Assert.IsTrue(straight.Combat.StartDungeon(dungeon, "melee"));
                Assert.AreEqual(straight.Combat.OnlyWeakPotion, patient.Combat.OnlyWeakPotion, where);
                Assert.AreEqual(FallAdvice.NeedsPotions(straight), FallAdvice.NeedsPotions(patient), where);
            }
        }

        [Test]
        public void TheAnswerWorkedOutInTheMeantimeIsTheSame()
        {
            var slow = Slow().Take(2).ToList();
            Assert.IsNotEmpty(slow, "all is worked out in one long picture");
            foreach (var (level, gear, potion, dungeon) in slow)
            {
                string where = $"{dungeon.Id} at {level} in armour of {gear} with {potion}";
                var patient = Fighter(level, gear, potion);
                Assert.IsTrue(patient.Combat.StartDungeon(dungeon, "melee"), where);
                int pictures = 0;
                while (!patient.Combat.KnowsRun(dungeon)) Assert.Less(++pictures, 20000, where);
                var straight = Fighter(level, gear, potion);
                Assert.IsTrue(straight.Combat.StartDungeon(dungeon, "melee"));
                Assert.AreEqual(straight.Combat.WhatToBring(dungeon, "melee"), patient.Combat.WhatToBring(dungeon, "melee"), where);
            }
        }

        [Test]
        public void TheShopKnowsItsPotionAfterAMomentAndNamesTheSameOne()
        {
            var sold = ShopCatalog.GetOffers(database).Where(o => o.Category == ShopCatalog.PotionsCategory).ToList();
            var slow = Slow().Take(2).ToList();
            Assert.IsNotEmpty(slow, "all is worked out in one long picture");
            foreach (var (level, gear, potion, dungeon) in slow)
            {
                var (patient, straight) = (Fighter(level, gear, potion), Fighter(level, gear, potion));
                foreach (var session in new[] { patient, straight })
                {
                    session.GiveGold(1_000_000);
                    Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"));
                }
                Assert.IsFalse(patient.KnowsPotionToBuy(sold), "the shelf is shown before that");
                int pictures = 0;
                while (!patient.KnowsPotionToBuy(sold)) Assert.Less(++pictures, 100_000);
                Assert.AreEqual(straight.PotionToBuy(sold)?.Item.Id, patient.PotionToBuy(sold)?.Item.Id);
            }
        }

        /// <summary>In the game a look ends after eight thousandths of a second: half a picture at 60 a second.</summary>
        [Test]
        public void NobodyWaitsLongerThanHalfAPicture() => Assert.That(RaidSimulation.Crafted(database, 60).Combat.Patience, Is.InRange(1, 8));

        [Test]
        public void WithoutADungeonAllIsKnownAtOnce()
        {
            var session = Fighter(60, 60, Kinds[1]);
            Assert.IsTrue(session.Combat.KnowsLastFight(database.FindItem(Kinds[0])), "no fight yet");
            var area = database.CombatAreas.First(a => a.RequiredLevel <= 60);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            Assert.IsTrue(session.Combat.KnowsLastFight(database.FindItem(Kinds[0])));
        }
    }
}
