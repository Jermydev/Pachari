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
    /// <summary>The raids' clock, the boss fight as the host runs it, and one player's part in it.</summary>
    public class RaidRulesTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static RaidBoss Mirejaw => RaidCatalog.Bosses[0];

        private static RaidBattle Battle(RaidBoss boss, int players, double most = 1000) =>
            new(7, boss, Enumerable.Range(1, players).Select(i => ((ulong)i, "P" + i, boss.Level, "melee", most)), new Random(3));

        private static RaidReport Report(double damage, int health = 100, int stint = 5) =>
            new() { fight = 7, stint = stint, damage = damage, health = health, maximum = 100 };

        private static void Begin(RaidBattle battle) => battle.Tick(RaidBattle.CountdownSeconds);

        [Test]
        public void RaidsAreOpenFromSaturdayToSundayNight()
        {
            var friday = new DateTime(2026, 12, 18, 23, 59, 0);
            Assert.AreEqual(DayOfWeek.Friday, friday.DayOfWeek);
            Assert.IsFalse(RaidCalendar.IsOpen(friday));
            Assert.AreEqual(1, RaidCalendar.UntilChange(friday).TotalMinutes);
            var saturday = friday.AddMinutes(1);
            Assert.IsTrue(RaidCalendar.IsOpen(saturday));
            Assert.AreEqual(48, RaidCalendar.UntilChange(saturday).TotalHours);
            var sundayNight = saturday.AddDays(2).AddMinutes(-1);
            Assert.IsTrue(RaidCalendar.IsOpen(sundayNight));
            Assert.AreEqual(1, RaidCalendar.UntilChange(sundayNight).TotalMinutes);
            var monday = saturday.AddDays(2);
            Assert.IsFalse(RaidCalendar.IsOpen(monday));
            Assert.AreEqual(5, RaidCalendar.UntilChange(monday).TotalDays);
        }

        [Test]
        public void AWeekendIsOneNumberAndTheWeekCountsWithTheNextOne()
        {
            var saturday = new DateTime(2026, 12, 19);
            int weekend = RaidCalendar.WeekendOf(saturday);
            Assert.AreEqual(weekend, RaidCalendar.WeekendOf(saturday.AddHours(47)));
            for (int day = 1; day <= 5; day++) Assert.AreEqual(weekend, RaidCalendar.WeekendOf(saturday.AddDays(-day)));
            Assert.AreEqual(weekend + 7, RaidCalendar.WeekendOf(saturday.AddDays(2)));
        }

        [Test]
        public void EveryBossHasEnoughToWorkWith()
        {
            var db = Database();
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
            {
                Assert.GreaterOrEqual(boss.Supplies.Count, 4, boss.Name);
                foreach (var supply in boss.Supplies) Assert.IsNotNull(db.FindItem(supply.ItemId), supply.ItemId);
                // Each of the three hits once in every three parts, all of them alike: no class has a better raid. A boss that dodges has one element in each part, and always
                // another one, so three of the six are right in it. Else all six are, two in each part.
                for (int from = 0; from + 3 <= boss.Phases; from += 3)
                {
                    var parts = Enumerable.Range(from, 3).SelectMany(p => boss.WeakIn(p)).ToList();
                    CollectionAssert.AreEquivalent(DamageTypes.Hits, parts.Where(DamageTypes.IsHit), boss.Name);
                    if (EnemiesDodge.IsOn)
                    {
                        CollectionAssert.AreEquivalent(DamageTypes.Hits, Enumerable.Range(from, 3).SelectMany(p => boss.SpotIn(p).Wrong).Where(DamageTypes.IsHit), $"{boss.Name}: each of them wrong once too");
                        Assert.AreEqual(3, parts.Where(DamageTypes.IsElement).Distinct().Count(), boss.Name);
                    }
                    else CollectionAssert.AreEquivalent(DamageTypes.Elements, parts.Where(DamageTypes.IsElement), boss.Name);
                    if (!EnemiesDodge.IsOn) Assert.IsTrue(Enumerable.Range(from, 3).All(p => boss.WeakIn(p).All(w => boss.SpotIn(p).Bonus(w) == WeakSpots.Strong)), boss.Name);
                }
                for (int p = 0; p < boss.Phases; p++) Assert.AreEqual(p == 3 && !boss.IsGiant ? 9 : EnemiesDodge.IsOn ? 2 : 3, boss.WeakIn(p).Count, $"{boss.Name}, part {p + 1}");
            }
            Assert.AreEqual(6, RaidCatalog.Bosses.Select(b => string.Join(" ", Enumerable.Range(0, 3).Select(p => DamageWords.Kinds(b.WeakIn(p))))).Distinct().Count(), "each boss has its own order");
            CollectionAssert.AreEqual(new[] { 30, 50, 60, 70, 90, 99 }, RaidCatalog.Bosses.Select(b => b.Level));
            Assert.AreEqual(6, RaidCatalog.Giant.Phases);
        }

        [Test]
        public void HealthIsTheSameForEveryPlayerInTheGroup()
        {
            foreach (var boss in RaidCatalog.Bosses)
                for (int players = 2; players <= 4; players++)
                    Assert.AreEqual((double)boss.HealthPerPlayer, Battle(boss, players).MaximumHealth / players);
        }

        [Test]
        public void TheWeaknessChangesAtTwoThirdsAndOneThird()
        {
            var battle = Battle(Mirejaw, 2, 1e9);
            Begin(battle);
            Assert.AreEqual(0, battle.Phase);
            double max = battle.MaximumHealth;
            battle.Hear(1, Report(max * .33));
            Assert.AreEqual(0, battle.Phase);
            battle.Hear(1, Report(max * .34));
            Assert.AreEqual(1, battle.Phase);
            battle.Hear(1, Report(max * .67));
            Assert.AreEqual(2, battle.Phase);
            Assert.AreEqual(EnemiesDodge.IsOn ? "piercing and fire" : "piercing, water and ice", DamageWords.Kinds(Mirejaw.WeakIn(battle.Phase)));
            battle.Hear(1, Report(max + 1));
            Assert.AreEqual(RaidState.Won, battle.State);
        }

        [Test]
        public void OnePlayerAloneCanNotWinHoweverStrong()
        {
            var db = Database();
            // The best there is against the easiest boss, hitting as hard as the host allows, while the other does nothing.
            var strong = RaidSimulation.Crafted(db, 99);
            double most = RaidKit.Of(strong.Skills, strong.Equipment).MostDamagePerSecond(db, Mirejaw);
            var battle = Battle(Mirejaw, 2, most);
            Begin(battle);
            double damage = 0;
            while (battle.State == RaidState.Running)
            {
                battle.Tick(1);
                battle.Hear(1, Report(damage += most));
                battle.Hear(2, Report(0));
                if (battle.Elapsed > 30 && battle.State == RaidState.Running) Assert.IsTrue(battle.IsRecovering);
            }
            Assert.AreEqual(RaidState.Lost, battle.State);
            Assert.AreEqual("Time is up.", battle.Reason);
            Assert.Greater(battle.Health, battle.MaximumHealth * .5);

            // With two hitting it, the boss doesn't recover.
            battle = Battle(Mirejaw, 2, most);
            Begin(battle);
            for (int second = 1; second < 60; second++)
            {
                battle.Tick(1);
                battle.Hear(1, Report(second * 10));
                battle.Hear(2, Report(second * 10));
                Assert.IsFalse(battle.IsRecovering);
            }
        }

        [Test]
        public void TheHostCountsNoMoreThanLevelAndGearAllow()
        {
            var battle = Battle(Mirejaw, 2, 100);
            Begin(battle);
            battle.Tick(10);
            battle.Hear(1, Report(1e12));
            Assert.LessOrEqual(battle.Find(1).Damage, 100 * 15);
            Assert.AreEqual(RaidState.Running, battle.State);
            battle.Hear(1, Report(double.NaN));
            battle.Hear(1, Report(-50));
            battle.Hear(9, Report(500)); // not in this fight
            Assert.AreEqual(battle.MaximumHealth - battle.Find(1).Damage, battle.Health, .001);
        }

        [Test]
        public void LateAndRepeatedReportsCountOnce()
        {
            var battle = Battle(Mirejaw, 2);
            Begin(battle);
            battle.Tick(5);
            battle.Hear(1, Report(300));
            battle.Hear(1, Report(300));
            battle.Hear(1, Report(200)); // an older one, late
            Assert.AreEqual(300, battle.Find(1).Damage);
            battle.Hear(1, new RaidReport { fight = 6, stint = 5, damage = 900, health = 100, maximum = 100 }); // another fight
            battle.Hear(1, Report(900, stint: 6)); // a second start in the same raid
            Assert.AreEqual(300, battle.Find(1).Damage);
            battle.Hear(1, Report(400));
            Assert.AreEqual(400, battle.Find(1).Damage);
        }

        [Test]
        public void AFallenPlayerIsOutAndTheRaidIsLostWhenAllAre()
        {
            var battle = Battle(Mirejaw, 3);
            Begin(battle);
            battle.Tick(5);
            battle.Hear(1, Report(100, 0));
            Assert.IsTrue(battle.Find(1).IsOut);
            battle.Hear(1, Report(200, 100)); // says they stand again
            Assert.IsTrue(battle.Find(1).IsOut);
            Assert.AreEqual(100, battle.Find(1).Damage);
            battle.Leave(2); // went home: the boss keeps its health
            Assert.AreEqual(3.0 * Mirejaw.HealthPerPlayer, battle.MaximumHealth);
            Assert.AreEqual(RaidState.Running, battle.State);
            battle.Hear(3, Report(0, 0));
            Assert.AreEqual(RaidState.Lost, battle.State);
            Assert.AreEqual("Everyone has fallen.", battle.Reason);
        }

        [Test]
        public void APlayerWhoseGameStopsTalkingIsOut()
        {
            var battle = Battle(Mirejaw, 2);
            Begin(battle);
            for (int second = 0; second < 40; second++)
            {
                battle.Tick(1);
                battle.Hear(1, Report(second));
            }
            Assert.IsFalse(battle.Find(1).IsOut);
            Assert.IsTrue(battle.Find(2).IsOut);
        }

        [Test]
        public void AFreezeOfTheHostsGameLosesNobody()
        {
            var battle = Battle(Mirejaw, 2);
            Begin(battle);
            battle.Hear(1, Report(10));
            battle.Hear(2, Report(10));
            battle.Tick(300); // five minutes in one go
            Assert.AreEqual(RaidState.Running, battle.State);
            Assert.IsFalse(battle.Find(1).IsOut || battle.Find(2).IsOut);
            Assert.AreEqual(10, battle.Elapsed, .01);
        }

        [Test]
        public void ComingBackToTheGiantNeitherSkipsThePauseNorAllowsDamageInIt()
        {
            double counted = 0;
            var battle = new RaidBattle(7, RaidCatalog.Giant, 1e9, 1e9, (_, damage) => counted += damage);
            battle.Join(1, "P1", 30, "melee", 100);
            battle.Join(2, "P2", 30, "melee", 100);
            battle.Tick(10);
            battle.Hear(2, Report(0));
            battle.Hear(1, Report(300));
            var down = Report(300, 0);
            down.pause = 60;
            battle.Hear(1, down);
            battle.Leave(1);
            battle.Join(1, "P1", 30, "melee", 100);
            Assert.AreEqual(0, battle.Find(1).Health, "not healed by coming back");
            battle.Tick(10);
            battle.Hear(1, Report(900, 100, stint: 6)); // says they stand and hit already
            Assert.AreEqual(300, counted);
            for (int i = 0; i < 6; i++) { battle.Tick(10); battle.Hear(1, Report(900, 100, stint: 6)); battle.Hear(2, Report(0)); }
            Assert.Greater(counted, 300, "after the pause it counts again");
        }

        [Test]
        public void FallingInARaidCostsNothingButPotions()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 20, 5);
            var xp = session.Skills.All.ToDictionary(p => p.Key, p => p.Value);
            var worn = session.Equipment.All.Select(e => e.itemId).OrderBy(i => i).ToList();
            var boss = RaidCatalog.Find("nightmaw");
            var me = new RaidFighter(session, db, boss, 1, "melee", new Random(1));
            for (int i = 0; i < 400 && !me.IsDown; i++) me.Tick(1, new RaidMoment(boss.Foe(0, 20), 1, 1));
            Assert.IsTrue(me.IsDown);
            me.Tick(120, new RaidMoment(boss.Foe(0, 20), 1, 1));
            Assert.IsTrue(me.IsDown, "out until the raid ends");
            CollectionAssert.AreEquivalent(xp, session.Skills.All.ToDictionary(p => p.Key, p => p.Value));
            CollectionAssert.AreEqual(worn, session.Equipment.All.Select(e => e.itemId).OrderBy(i => i).ToList());
            Assert.IsFalse(session.Combat.IsDead);
        }

        [Test]
        public void AtTheGiantAFallenPlayerStandsUpAfterAMinute()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 30, 0);
            var me = new RaidFighter(session, db, RaidCatalog.Giant, 1, "melee", new Random(1));
            var now = new RaidMoment(RaidCatalog.Giant.Foe(0, 30), 1, 50);
            for (int i = 0; i < 400 && !me.IsDown; i++) me.Tick(1, now);
            Assert.IsTrue(me.IsDown);
            for (int i = 0; i < 59; i++) me.Tick(1, now);
            Assert.IsTrue(me.IsDown);
            me.Tick(1, now);
            Assert.AreEqual(me.MaximumHealth, me.Health);
        }

        [Test]
        public void ChangingStyleTakesAMomentAndUsesTheOtherGear()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 30);
            var boss = Mirejaw;
            var now = new RaidMoment(boss.Foe(0, 30), 1, 0);
            var me = new RaidFighter(session, db, boss, 1, "melee", new Random(1));
            me.Tick(10, now);
            double melee = me.Damage;
            Assert.Greater(melee, 0);
            long arrows = session.Inventory.Count("yew_arrows");
            Assert.IsTrue(me.SwitchTo("ranged"));
            me.Tick(RaidCatalog.StyleSwitchSeconds, now);
            Assert.AreEqual(melee, me.Damage, "no hits while changing weapons");
            for (int i = 0; i < 4; i++) me.Tick(10, now);
            Assert.Greater(me.DamageWith("ranged"), 0);
            Assert.Less(session.Inventory.Count("yew_arrows"), arrows, "arrows are used as in any fight");
            Assert.IsFalse(me.SwitchTo("ranged"));
            // Without a staff there is no casting.
            session.Equipment.Unequip("magic", EquipmentSlot.Tool, session.Inventory);
            Assert.IsFalse(me.SwitchTo("magic"));
        }

        [Test]
        public void ASurgeDoesNotCountInARaidAndTheNormalFightIsUntouched()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 30);
            var boss = Mirejaw.Foe(0, 30);
            Assert.IsTrue(session.Combat.StartAreaCombat(db.CombatAreas[0], db.CombatAreas[0].Enemies[0], "melee"));
            double Dps(string style)
            {
                var me = new RaidFighter(session, db, Mirejaw, 1, style, new Random(1));
                for (int i = 0; i < 1000; i++) me.Tick(1, new RaidMoment(boss, 1, 0));
                return me.Damage;
            }
            double before = Dps("magic");
            session.SkillEvents.Start("magic");
            Assert.Greater(session.SkillEvents.DamageBonusFor("magic"), 0);
            Assert.AreEqual(before, Dps("magic"), before * .02);
            Assert.AreEqual("melee", session.Combat.ActiveSkillId);
            Assert.AreEqual(db.CombatAreas[0].Enemies[0], session.Combat.CurrentEnemy);
        }

        [Test]
        public void TheGiantGrowsWithEachPlayerAndMeetsThemAtTheirLevel()
        {
            Assert.Greater(RaidCatalog.GiantPool(90), RaidCatalog.GiantPool(30) * 3);
            Assert.AreEqual(30, RaidCatalog.Giant.Foe(0, 30).Level);
            Assert.AreEqual(90, RaidCatalog.Giant.Foe(0, 90).Level);
        }
    }
}
