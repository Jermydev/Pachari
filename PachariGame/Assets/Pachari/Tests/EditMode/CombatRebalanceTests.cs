using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Checks the combat rebalance against the real game data: style levels, the first fight,
    /// weapon strength, ammo and dungeon drops.</summary>
    public class CombatRebalanceTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            Random.InitState(1234);
        }

        private static string StarterWeapon(string style) => style == "melee" ? "stone_sword" : style == "ranged" ? "rough_bow" : "pine_staff";

        private GameSession NewCharacter(string style, bool potions)
        {
            var session = GameSession.CreateNew(0, "Rebalance", System.DateTime.UtcNow, database);
            if (!potions)
            {
                session.Combat.TryUnequipItem("combat", EquipmentSlot.Potion);
                session.Inventory.TryRemove(GameSession.StarterPotionId, GameSession.StarterPotionCount);
            }
            var weapon = database.FindItem(StarterWeapon(style));
            Assert.IsNotNull(weapon, StarterWeapon(style));
            session.Inventory.Add(weapon.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, weapon));
            return session;
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Scout()
        {
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (enemy.Id == "goblin_scout") return (area, enemy);
            Assert.Fail("No goblin scout");
            return (null, null);
        }

        [Test]
        public void AreasCheckTheLevelOfTheStyleBeingUsed()
        {
            var session = GameSession.CreateNew(0, "Levels", System.DateTime.UtcNow, database);
            session.Skills.SetXp("melee", XpTable.XpForLevel(40));
            session.Skills.SetXp("ranged", XpTable.XpForLevel(3));
            Assert.IsTrue(session.Combat.CanEnter(30, "melee"));
            Assert.IsFalse(session.Combat.CanEnter(30, "ranged"));
            Assert.IsFalse(session.Combat.CanEnter(30, "magic"));
            // Charm and quests still use the combat level, which follows the best style.
            Assert.GreaterOrEqual(session.Combat.CombatLevel, 40);

            var area = database.CombatAreas.First(a => a.RequiredLevel >= 20);
            var enemy = area.Enemies.OrderBy(e => e.Level).First();
            Assert.IsFalse(session.Combat.StartAreaCombat(area, enemy, "ranged"));
            StringAssert.Contains("Ranged level", session.Combat.LastMessage);
        }

        [TestCase("melee")]
        [TestCase("ranged")]
        [TestCase("magic")]
        public void ANewCharacterBeatsEightScoutsWithoutPotions(string style)
        {
            var (area, scout) = Scout();
            int total = 0;
            const int runs = 6;
            for (int run = 0; run < runs; run++)
            {
                var session = NewCharacter(style, false);
                int kills = 0;
                bool died = false;
                session.Combat.EnemyDefeated += _ => kills++;
                session.Combat.Died += (a, b) => died = true;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style));
                long xp = session.Skills.GetXp(style);
                // Hold the level at 1 so the test measures the very first fight, not levelling.
                for (float t = 0; t < 1800f && !died; t += .5f)
                {
                    session.Skills.SetXp(style, xp);
                    session.Skills.SetXp("defence", 0);
                    session.Combat.Tick(.5f);
                }
                total += kills;
            }
            Assert.GreaterOrEqual(total / (float)runs, 8f, $"{style} average scouts beaten");
        }

        [TestCase("melee")]
        [TestCase("ranged")]
        [TestCase("magic")]
        public void ANewCharacterWithStarterPotionsLastsFifteenMinutes(string style)
        {
            var (area, scout) = Scout();
            var session = NewCharacter(style, true);
            Assert.AreEqual(GameSession.StarterPotionCount, session.Inventory.Count(GameSession.StarterPotionId));
            Assert.AreEqual(GameSession.StarterPotionId, session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            bool died = false;
            session.Combat.Died += (a, b) => died = true;
            Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style));
            long xp = session.Skills.GetXp(style);
            float t = 0;
            for (; t < 900f && !died; t += .5f)
            {
                session.Skills.SetXp(style, xp);
                session.Skills.SetXp("defence", 0);
                session.Combat.Tick(.5f);
            }
            Assert.IsFalse(died, $"{style} died after {t / 60f:F1} minutes");
        }

        [Test]
        public void EarlyEnemiesAreGentlerAndMatchTodayByLevelFifteen()
        {
            var (_, scout) = Scout();
            Assert.Less(scout.MaximumHealth, 40);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Level >= CombatEnemyDefinition.EaseUntilLevel))
                Assert.AreEqual(1f, enemy.Maturity, .001f, enemy.Id);
        }

        [Test]
        public void WornGearSurvivesDeathBelowLevelFifteen()
        {
            var (area, scout) = Scout();
            var session = NewCharacter("melee", false);
            var tool = session.Equipment.GetItemId("melee", EquipmentSlot.Tool);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, "melee"));
            int died = 0;
            session.Combat.Died += (a, b) => died++;
            for (int i = 0; i < 400 && died < 3; i++)
            {
                session.Skills.SetXp("melee", 0);
                session.Combat.Tick(1f);
                if (!session.Combat.IsActive) session.Combat.StartAreaCombat(area, scout, "melee");
            }
            Assert.AreEqual(tool, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
        }

        [Test]
        public void BigWeaponsBeatSmallOnesAtTheSameLevel()
        {
            float stone = CombatManager.BaseDamage(99, 5, 0), best = CombatManager.BaseDamage(99, 41, 0);
            Assert.Less(stone, best * .5f, "a stone weapon at level 99 does less than half of the best one");
            // Every step of weapon power is worth at least 3 percent.
            for (int power = 2; power < 44; power += 2)
                Assert.Greater(CombatManager.BaseDamage(60, power + 2, 0), CombatManager.BaseDamage(60, power, 0) * 1.03f, $"power {power}");
        }

        [Test]
        public void StarwoodSpearAndWorldheartSwordAreClose()
        {
            float sword = database.FindItem("worldheart_sword").CombatPower, spear = database.FindItem("starwood_spear").CombatPower;
            Assert.LessOrEqual(sword - spear, 3f);
        }
    }
}
