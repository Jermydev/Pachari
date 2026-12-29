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
    /// <summary>Who goes far too badly armoured into a fight can lose all health with one blow, whatever potions there are. Nobody else can, and it is always said before.</summary>
    public class CrushingBlowTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private static readonly EquipmentSlot[] Armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private const string Best = "divine_health_potion";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private IEnumerable<CombatEnemyDefinition> Enemies(int level) => database.CombatAreas.Where(a => a.RequiredLevel <= level).SelectMany(a => a.Enemies).Where(e => e.Level <= level);

        private GameSession Bare(int level, string style)
        {
            var session = FightClimb.Fighter(database, level, level);
            foreach (var slot in Armour) session.Equipment.Unequip(style, slot, session.Inventory);
            return Potions(session);
        }

        private GameSession Potions(GameSession session, string id = Best)
        {
            session.Inventory.Set(id, 100000);
            session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(id), session.Inventory);
            return session;
        }

        private bool Start(GameSession session, string style, CombatEnemyDefinition foe) =>
            session.Combat.StartAreaCombat(database.CombatAreas.First(a => a.Enemies.Contains(foe)), foe, style);

        [Test] public void ArmourOfTheLevelAndUpToTwoTiersBelowIsNeverCrushed() => Cases.Run(this);
        private void ArmourOfTheLevelAndUpToTwoTiersBelowIsNeverCrushed([Values(0, 1, 2)] int older)
        {
            for (int level = 1; level <= 99; level++)
            {
                var combat = FightClimb.Fighter(database, level, level, older).Combat;
                foreach (string style in Styles) NeverCrushed(combat, style, level, older);
            }
        }

        private void NeverCrushed(CombatManager combat, string style, int level, int older)
        {
            foreach (var enemy in Enemies(level)) Assert.AreEqual(0, combat.CrushingChance(enemy, style), $"{style}, level {level}, {enemy.Id}");
            foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel <= level)) Assert.IsFalse(combat.CanBeCrushed(dungeon, style), $"{style}, level {level}, {dungeon.Id}");
            if (older > 1) return;
            foreach (var boss in RaidCatalog.Bosses.Where(b => level >= b.Level - RaidCatalog.LevelsBelow)) Assert.IsFalse(combat.CanBeCrushed(boss, style), $"{style}, level {level}, {boss.Name}");
        }

        [Test] public void WithoutArmourTheStrongEnemiesCrushAndTheFirstOnesNever() => Cases.Run(this);
        private void WithoutArmourTheStrongEnemiesCrushAndTheFirstOnesNever([ValueSource(nameof(Styles))] string style)
        {
            for (int level = 1; level <= 99; level += 7)
            {
                var combat = Bare(level, style).Combat;
                foreach (var enemy in Enemies(level))
                    Assert.AreEqual(enemy.Level >= CombatManager.CrushingFromLevel, combat.CanBeCrushed(enemy, style), $"level {level}, {enemy.Id} {enemy.Level}");
            }
            var strong = Enemies(20).OrderBy(e => e.Level).Last();
            Assert.That(Bare(20, style).Combat.CrushingChance(strong, style), Is.InRange(20, 60), "level 20 without gear");
        }

        [Test] public void TheFurtherBehindTheMoreOften() => Cases.Run(this);
        private void TheFurtherBehindTheMoreOften([ValueSource(nameof(Styles))] string style)
        {
            var enemy = Enemies(99).OrderBy(e => e.Level).Last(e => !e.IsBoss);
            int before = 0;
            for (int older = 3; older <= 8; older++)
            {
                int chance = FightClimb.Fighter(database, 99, 99, older).Combat.CrushingChance(enemy, style);
                Assert.GreaterOrEqual(chance, before, $"{older} tiers too low");
                before = chance;
            }
            Assert.AreEqual(60, before, "often, but never every blow");
            Assert.That(FightClimb.Fighter(database, 75, 75, 3).Combat.CrushingChance(Enemies(75).OrderBy(e => e.Level).Last(), style), Is.InRange(4, 25), "three tiers: sometimes");
        }

        [Test] public void OneBlowTakesAllHealthWhateverIsDrunk() => Cases.Run(this);
        private void OneBlowTakesAllHealthWhateverIsDrunk([ValueSource(nameof(Styles))] string style)
        {
            var session = Bare(20, style);
            Assert.IsTrue(Start(session, style, Enemies(20).OrderBy(e => e.Level).Last()), session.Combat.LastMessage);
            int before = session.Combat.PlayerHealth;
            for (int i = 0; i < 36000 && !session.Combat.IsDead; i++) { before = session.Combat.PlayerHealth; session.Combat.Tick(.1f); }
            Assert.IsTrue(session.Combat.IsDead, "within the hour");
            Assert.IsTrue(session.Combat.WasCrushed);
            Assert.AreEqual(session.Combat.PlayerMaximumHealth, session.Combat.LastBlow, $"from {before}");
            StringAssert.EndsWith("Crushing blow: your armor is far too weak.", session.Combat.LastMessage);
            StringAssert.Contains("Better armor does", string.Join(" ", FallAdvice.For(session, database, style, session.Combat.CurrentEnemy)));
            Assert.IsFalse(FallAdvice.NeedsPotions(session), "nobody is sent to buy potions");
        }

        /// <summary>Armour this weak can also lose to normal blows. The first fall names it then as well: somebody whose set is only too old is told at once, too.</summary>
        [Test] public void TheArmourIsNamedAlsoWhenANormalBlowEndedIt() => Cases.Run(this);
        private void TheArmourIsNamedAlsoWhenANormalBlowEndedIt([ValueSource(nameof(Styles))] string style)
        {
            for (int seed = 0; seed < 400; seed++)
            {
                var session = Bare(20, style);
                session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
                session.Combat.UseOtherPotions(false);
                UnityEngine.Random.InitState(seed);
                Assert.IsTrue(Start(session, style, Enemies(20).OrderBy(e => e.Level).Last()), session.Combat.LastMessage);
                for (int i = 0; i < 36000 && !session.Combat.IsDead; i++) session.Combat.Tick(.1f);
                Assert.IsTrue(session.Combat.IsDead, "within the hour");
                if (session.Combat.WasCrushed || session.Combat.LastDeathItemId != null) continue;
                Assert.IsTrue(session.Combat.CanBeCrushedInLastFight);
                string advice = string.Join(" ", FallAdvice.For(session, database, style, session.Combat.CurrentEnemy));
                StringAssert.Contains("armor", advice);
                StringAssert.Contains("Better armor does", advice);
                var piece = FallAdvice.Gear(GearPath.For(session, database, style), session);
                Assert.IsTrue(piece != null && ItemDefinition.IsBodyArmour(piece.Slot), "the button leads to armour");
                return;
            }
            Assert.Fail("every fall was a crushing blow");
        }

        /// <summary>No warning, no crushing blow: over all enemies, dungeons and tiers. And with a warning nothing calls the fight safe.</summary>
        [Test] public void ItIsAlwaysSaidBefore() => Cases.Run(this);
        private void ItIsAlwaysSaidBefore([ValueSource(nameof(Styles))] string style, [Values(0, 2, 3, 4, 6, 9)] int older)
        {
            var potion = database.FindItem(Best);
            foreach (int level in new[] { 20, 35, 50, 65, 80, 99 })
            {
                var session = older == 9 ? Bare(level, style) : Potions(FightClimb.Fighter(database, level, level, older));
                var combat = session.Combat;
                foreach (var enemy in Enemies(level))
                {
                    Assert.IsTrue(Start(session, style, enemy), combat.LastMessage);
                    bool can = combat.CrushingChance(enemy, style) > 0;
                    string where = $"level {level}, {older} tiers older, {enemy.Id}";
                    Assert.AreEqual(can, combat.SurvivalText == CombatManager.CrushingText, where);
                    Assert.AreEqual(can, FightOutlook.Line(combat, database, n => n.ToString()).StartsWith("One blow can take all your health"), where);
                    if (!can) continue;
                    Assert.IsFalse(combat.IsStrongEnough(potion, enemy, style), where);
                    Assert.IsTrue(FightOutlook.IsLosing(combat, database), where);
                    Assert.AreEqual("your armor is far too weak for it now", combat.WhyFightIsLost, where);
                    if (combat.EstimatedDamagePerFight > 0) Assert.Less(combat.EstimatedSecondsToFall, 4 * 3600, where); // else the enemy never gets a blow in
                }
                foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel <= level && combat.CanBeCrushed(d, style)))
                {
                    Assert.IsFalse(combat.WhatToBring(dungeon, style).isReady, dungeon.Id);
                    if (combat.NeedOf(dungeon, style).CanFinish) Assert.AreEqual(CombatManager.CrushingText, combat.WhatToBring(dungeon, style).text);
                    Assert.IsFalse(combat.IsStrongEnough(potion, dungeon, style), dungeon.Id);
                }
            }
        }

        [Test] public void AwayFromTheGameItEndsTheFightAndCostsNothing() => Cases.Run(this);
        private void AwayFromTheGameItEndsTheFightAndCostsNothing([ValueSource(nameof(Styles))] string style)
        {
            GameSession session;
            OfflineReport report;
            long xp;
            int worn, night = 0;
            do // sometimes a normal blow is quicker
            {
                UnityEngine.Random.InitState(++night);
                session = Bare(40, style);
                Assert.IsTrue(Start(session, style, Enemies(40).OrderBy(e => e.Level).Last()));
                xp = session.Skills.GetXp(style);
                worn = session.Equipment.All.Count();
                report = session.ApplyOfflineProgress(DateTime.UtcNow.AddHours(-9), DateTime.UtcNow);
            } while (!report.Fight.Crushed && night < 30);
            Assert.IsTrue(report.Fight.Crushed);
            Assert.GreaterOrEqual(session.Skills.GetXp(style), xp);
            Assert.AreEqual(worn, session.Equipment.All.Count());
            var story = WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem), new WelcomeStory.Facts());
            StringAssert.Contains("with one crushing blow. Your armor is far too weak there. You lost nothing.", string.Join(" ", story.Sentences));
            var (_, enemy) = session.Combat.BestHeldFight(style);
            Assert.IsFalse(enemy != null && session.Combat.CanBeCrushed(enemy, style), "the fight that is offered is a safe one");
        }

        /// <summary>The tower and the fights with friends know the same blow.</summary>
        [Test]
        public void ItLandsInFightsWithFriendsToo()
        {
            var boss = RaidCatalog.Bosses.First(b => b.Id == "duskwyrm");
            foreach (bool bare in new[] { true, false })
            {
                var session = bare ? Bare(99, "melee") : Potions(FightClimb.Fighter(database, 99, 99));
                Assert.AreEqual(bare, session.Combat.CanBeCrushed(boss, "melee"));
                bool crushed = false;
                for (int run = 0; run < 5; run++)
                {
                    var fighter = new RaidFighter(session, database, boss, run, "melee", new Random(run));
                    for (int i = 0; i < 240 && !fighter.IsDown; i++) { fighter.Tick(.5f, new RaidMoment(boss.Foe(0, 99), 1, 1)); crushed |= fighter.WasCrushed; }
                }
                Assert.AreEqual(bare, crushed);
            }
        }

        [Test]
        public void EveryPlaceWithoutArmourCounts()
        {
            var session = FightClimb.Fighter(database, 60, 60);
            var enemy = Enemies(60).OrderBy(e => e.Level).Last();
            int before = 0;
            foreach (var slot in Armour)
            {
                session.Equipment.Unequip("melee", slot, session.Inventory);
                int chance = session.Combat.CrushingChance(enemy, "melee");
                Assert.GreaterOrEqual(chance, before);
                before = chance;
            }
            Assert.AreEqual(60, before);
        }

        [Test, Explicit("Prints who can be crushed: chance of a blow that gets through, in percent")]
        public void PrintTheTable()
        {
            foreach (int level in new[] { 12, 20, 30, 40, 50, 60, 70, 80, 90, 99 })
            {
                var enemy = Enemies(level).OrderBy(e => e.Level).Last(e => !e.IsBoss);
                var chances = Enumerable.Range(0, 7).Select(older => FightClimb.Fighter(database, level, level, older).Combat.CrushingChance(enemy, "melee"));
                TestContext.WriteLine($"| {level} | {enemy.Id} {enemy.Level} | {string.Join(" | ", chances)} | {Bare(level, "melee").Combat.CrushingChance(enemy, "melee")} |");
            }
        }
    }
}
