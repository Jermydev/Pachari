using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Knights block, archers dodge, mages have a magic barrier: the rules, and that every kind of fight uses the same.</summary>
    public class ClassDefenceTests
    {
        private static readonly int[] Levels = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static List<ItemDefinition> Set(SkillDatabase db, string style, int level) => db.AllItems.Where(i => i.EquipmentSkillId == "defence"
            && i.ArmourStyle == style && i.GearLevel == level).ToList();

        private static GameSession Wearing(SkillDatabase db, string style, int level, int pieces = 4)
        {
            var session = GameSession.CreateNew(0, "Class", DateTime.UtcNow, db).WithoutPetLuck();
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            foreach (var piece in Set(db, style, level).Take(pieces))
                Assert.IsTrue(session.Equipment.Restore(style, piece.EquipmentSlot, piece.Id, db, level), piece.Id);
            return session;
        }

        [Test]
        public void OnlyKnightsBlockOnlyArchersDodgeOnlyMagesHaveABarrier()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 99); // the best set of every class, and a shield
            var combat = session.Combat;
            Assert.AreEqual((0, 0), (combat.BlockChanceFor("ranged"), combat.BlockChanceFor("magic")));
            Assert.AreEqual((0, 0), (combat.EvasionFor("melee"), combat.EvasionFor("magic")));
            Assert.AreEqual((0, 0), (combat.MaximumBarrierFor("melee"), combat.MaximumBarrierFor("ranged")));
            Assert.That(combat.BlockChanceFor("melee"), Is.InRange(50, ClassDefence.MostBlock));
            Assert.AreEqual(35, combat.EvasionFor("ranged"));
            Assert.AreEqual(.19 * combat.PlayerMaximumHealth, combat.MaximumBarrierFor("magic"), 1);
        }

        [Test]
        public void EverySetGivesMoreThanTheOneBeforeAndAPartOfASetGivesAPart()
        {
            var db = Database();
            foreach (var (style, of, first, last) in new (string, Func<ItemDefinition, int>, int, int)[]
                     { ("melee", ClassDefence.BlockOf, 20, 41), ("ranged", ClassDefence.EvasionOf, 5, 35), ("magic", ClassDefence.BarrierOf, 3, 19) })
            {
                var sums = Levels.Select(level => Set(db, style, level).Sum(of)).ToList();
                Assert.AreEqual((first, last), (sums[0], sums[^1]), style);
                for (int i = 1; i < sums.Count; i++)
                {
                    Assert.GreaterOrEqual(sums[i], sums[i - 1], $"{style} {Levels[i]}");
                    foreach (var piece in Set(db, style, Levels[i]))
                        Assert.GreaterOrEqual(of(piece), of(Set(db, style, Levels[i - 1]).Single(p => p.EquipmentSlot == piece.EquipmentSlot)), piece.Id);
                }
            }
            Assert.That(Wearing(db, "ranged", 95, 2).Combat.EvasionFor("ranged"), Is.InRange(16, 19), "half a set");
            Assert.AreEqual(0, Wearing(db, "ranged", 95, 0).Combat.EvasionFor("ranged"));
        }

        [Test]
        public void AShieldIsForMeleeOnlyAndIsNeverLost()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 99);
            string shield = session.Equipment.GetItemId("defence", EquipmentSlot.Tool);
            var enemy = db.CombatAreas.SelectMany(a => a.Enemies).OrderByDescending(e => e.Level).First();
            int[] With() => RaidFighter.Styles.Select(s => session.Combat.IncomingDamageFrom(enemy, s)).ToArray();
            int block = session.Combat.BlockChanceFor("melee");
            var with = With();
            Assert.IsTrue(session.Equipment.Unequip("defence", EquipmentSlot.Tool, session.Inventory));
            var without = With();
            Assert.AreEqual(block - ClassDefence.BlockOf(db.FindItem(shield)), session.Combat.BlockChanceFor("melee"));
            Assert.Less(with[0], without[0], "a knight takes less behind a shield");
            Assert.AreEqual((without[1], without[2]), (with[1], with[2]), "nobody else notices it");

            // It stays worn for melee while the player fights with a bow, also through a save, and no set of another style names it.
            Assert.IsTrue(session.Combat.TryEquipItem("defence", EquipmentSlot.Tool, db.FindItem(shield)));
            foreach (string style in RaidFighter.Styles)
                Assert.AreEqual(style == "melee", GearSets.SlotsOf(style).Contains(("defence", EquipmentSlot.Tool)), style);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.gearSets = new List<GearSetEntry> { new() { name = "Old", style = "ranged", pieces = new List<EquipmentEntry> {
                new() { skillId = "ranged", slot = EquipmentSlot.Tool, itemId = session.Equipment.GetItemId("ranged", EquipmentSlot.Tool) },
                new() { skillId = "defence", slot = EquipmentSlot.Tool, itemId = "copper_shield" } } } };
            var back = GameSession.FromSave(0, data, db);
            Assert.AreEqual(shield, back.Equipment.GetItemId("defence", EquipmentSlot.Tool));
            var report = back.GearSets.Wear(back.GearSets.All[0]);
            Assert.IsTrue(report.Complete, report.Text);
            Assert.AreEqual(shield, back.Equipment.GetItemId("defence", EquipmentSlot.Tool), "an old archer's set leaves the shield alone");
        }

        [Test]
        public void ADodgeCostsNothingAndBringsTheNextShotCloser()
        {
            var db = Database();
            var (session, area, enemy) = Fight(db, "ranged", 95, 85);
            UnityEngine.Random.InitState(5);
            int dodges = 0;
            session.Combat.AttackDodged += () => dodges++;
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "ranged"));
            for (int step = 0; step < 20000 && dodges < 20; step++)
            {
                int before = dodges, health = session.Combat.PlayerHealth, foe = session.Combat.EnemyHealth;
                float progress = session.Combat.AttackProgress;
                session.Combat.Tick(.05f);
                if (dodges == before || session.Combat.EnemyHealth != foe) continue;
                Assert.GreaterOrEqual(session.Combat.PlayerHealth, health);
                Assert.Greater(session.Combat.AttackProgress, Math.Min(.99, progress + .2), "a quarter of the wait is gone");
            }
            Assert.AreEqual(20, dodges);
        }

        [Test]
        public void TheBarrierTakesTheFirstDamageAndIsFullForTheNextEnemy()
        {
            var db = Database();
            var (session, area, enemy) = Fight(db, "magic", 95, 95);
            var combat = session.Combat;
            Assert.IsTrue(combat.StartAreaCombat(area, enemy, "magic"));
            Assert.AreEqual(combat.MaximumBarrier, combat.Barrier);
            bool used = false;
            int kills = 0;
            combat.EnemyDefeated += _ => kills++;
            for (int step = 0; step < 4000 && kills < 5; step++)
            {
                int health = combat.PlayerHealth, held = combat.Barrier, taken = 0, beforeKills = kills;
                void Held(int amount) => taken = amount;
                combat.BarrierHit += Held;
                combat.Tick(.05f);
                combat.BarrierHit -= Held;
                if (taken > 0) { used = true; if (combat.PlayerHealth < health && kills == beforeKills) Assert.LessOrEqual(combat.Barrier, 0, "health goes down only once the barrier is gone"); }
                if (kills > beforeKills) Assert.AreEqual(combat.MaximumBarrier, combat.Barrier, "full again");
            }
            Assert.IsTrue(used);

            var barrier = new MagicBarrier();
            Assert.AreEqual(60, barrier.Take(80, 60));
            barrier.Recover(ClassDefence.BarrierWaitSeconds);
            Assert.AreEqual(0, barrier.Left(60), "a short fight gives nothing back");
            barrier.Recover(ClassDefence.BarrierRefillSeconds / 2);
            Assert.AreEqual(30, barrier.Left(60));
            Assert.AreEqual(50, barrier.Left(100), "other robes change its size, they do not fill it");
        }

        private static (GameSession, CombatAreaDefinition, CombatEnemyDefinition) Fight(SkillDatabase db, string style, int level, int enemyLevel)
        {
            var session = RaidSimulation.Crafted(db, level);
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            var (area, enemy) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && x.e.Level <= enemyLevel)
                .OrderByDescending(x => x.e.Level).First();
            return (session, area, enemy);
        }

        // Plays a number of fights and gives the average health lost in each, in this way of playing.
        private static (double perFight, double perHour) Live(CombatManager combat, double hours, Action<double> play)
        {
            int kills = 0;
            combat.EnemyDefeated += _ => kills++;
            long before = combat.DamageTaken;
            play(hours * 3600);
            Assert.IsTrue(combat.IsActive, "the potions keep them standing");
            return ((combat.DamageTaken - before) / (double)kills, kills / hours);
        }

        /// <summary>The number on the fight card, live play and the time away all have to say the same.</summary>
        [Test] public void EstimatesLivePlayAndTimeAwayAgree() => Cases.Run(this);
        private void EstimatesLivePlayAndTimeAwayAgree([Values("melee", "ranged", "magic")] string style, [Values(30, 60, 95)] int level)
        {
            var db = Database();
            UnityEngine.Random.InitState(level);
            GameSession Start(out CombatManager combat)
            {
                var (session, area, enemy) = Fight(db, style, level, level);
                combat = session.Combat;
                Assert.IsTrue(combat.StartAreaCombat(area, enemy, style), combat.LastMessage);
                return session;
            }
            void Keep(GameSession s) { foreach (string id in CombatSkills.Ids) s.Skills.SetXp(id, XpTable.XpForLevel(level)); } // no levels on the way
            var live = Start(out var combatLive);
            double expected = combatLive.EstimatedDamagePerFight, expectedKills = combatLive.EstimatedKillsPerHour;
            var played = Live(combatLive, 4, seconds => { for (double t = 0; t < seconds; t += .25) { combatLive.Tick(.25f); if ((int)(t * 4) % 400 == 0) Keep(live); } });
            var gone = Start(out var combatAway);
            // As short as that: in ten minutes a level 30 fighter gains a level, and wins faster than the one whose level stands still.
            var away = Live(combatAway, 4, seconds => { for (double t = 0; t < seconds; t += 60) { combatAway.SimulateAway(60); Keep(gone); } });
            string said = $"{style} {level}: estimate {expected:0.0} and {expectedKills:0}, live {played.perFight:0.0} and {played.perHour:0}, away {away.perFight:0.0} and {away.perHour:0}";
            double close = Math.Max(style == "magic" ? 7 : 2.5, expected * .08); // a little luck stays in four hours of hits; a mage loses only what a miss lets through the barrier
            Assert.That(played.perFight, Is.EqualTo(expected).Within(close), said);
            Assert.That(away.perFight, Is.EqualTo(played.perFight).Within(close), said);
            Assert.That(played.perHour, Is.EqualTo(expectedKills).Within(expectedKills * .03), said);
            Assert.That(away.perHour, Is.EqualTo(played.perHour).Within(played.perHour * .03), said);
        }

        /// <summary>The boss alone brings the XP of a whole run, so in a dungeon the estimate counts whole runs and stays the same from the first wave to the last.</summary>
        [Test] public void ADungeonsEstimateCountsTheWholeRun() => Cases.Run(this);
        private void ADungeonsEstimateCountsTheWholeRun([Values("melee", "ranged", "magic")] string style, [Values(60, 95)] int level)
        {
            var db = Database();
            UnityEngine.Random.InitState(level);
            var session = Fight(db, style, level, level).Item1;
            var combat = session.Combat;
            var dungeon = db.Dungeons.Where(d => d.RecommendedLevel <= level && combat.WhyNotDungeon(d, style).Length == 0).OrderByDescending(d => d.RecommendedLevel).First();
            double seconds = 0, said = 0, before = session.Skills.GetXp(style);
            for (int run = 0; run < 12; run++)
            {
                Assert.IsTrue(session.EnterOnce(dungeon, style), combat.LastMessage);
                said = combat.EstimatedXpPerHour(style);
                var enemy = combat.CurrentEnemy;
                while (combat.IsActive)
                {
                    combat.Tick(.25f);
                    seconds += .25;
                    if (!combat.IsActive || combat.CurrentEnemy == enemy) continue;
                    enemy = combat.CurrentEnemy;
                    if (!double.IsInfinity(combat.EstimatedSecondsToFall)) continue; // it may say less while they can't stand for an hour
                    Assert.That(combat.EstimatedXpPerHour(style), Is.EqualTo(said).Within(said * .03), $"{dungeon.DisplayName}, wave {combat.DungeonWave}");
                }
                Assert.IsFalse(combat.IsDead, dungeon.DisplayName);
            }
            Assert.That((session.Skills.GetXp(style) - before) / seconds * 3600, Is.EqualTo(said).Within(said * .12), dungeon.DisplayName);
        }

        /// <summary>The raid engine (raids, dungeons together, the tower) takes as much off a player for each hit as the normal fight.</summary>
        [Test] public void ARaidFighterTakesAsMuchAsInANormalFight() => Cases.Run(this);
        private void ARaidFighterTakesAsMuchAsInANormalFight([Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var (session, _, enemy) = Fight(db, style, 90, 90);
            var me = new RaidFighter(session, db, RaidCatalog.Giant, 1, style, new System.Random(4));
            double lost = 0, dodged = 0, hits = 0;
            me.Struck += (strike, amount) =>
            {
                if (strike == RaidStrike.Blow) lost += amount;
                if (strike == RaidStrike.Dodged) dodged++;
                if (strike is RaidStrike.Hit or RaidStrike.Missed) hits++;
            };
            const double seconds = 20000;
            // A new enemy every 15 seconds, so five or so blows each.
            for (double t = 0; t < seconds; t += .25) me.Tick(.25f, new RaidMoment(enemy, 1, 1, (int)(t / 15)));
            double blows = seconds / enemy.AttackInterval, raw = session.Combat.IncomingDamageFrom(enemy, style);
            double expected = blows * raw * (1 - (session.Combat.BlockChanceFor(style) + session.Combat.EvasionFor(style)) / 100.0)
                - seconds / 15 * session.Combat.MaximumBarrierFor(style);
            Assert.That(lost, Is.EqualTo(expected).Within(expected * .06), style);
            if (style != "ranged") { Assert.AreEqual(0, dodged); return; }
            Assert.That(dodged / blows, Is.EqualTo(session.Combat.EvasionFor(style) / 100.0).Within(.02));
            double every = session.Combat.RaidHitSeconds("ranged");
            Assert.That(hits, Is.EqualTo(seconds / every + dodged * ClassDefence.QuickShot).Within(hits * .02), "each dodge is worth a quarter of a shot");
        }

        [Test]
        public void TheHostAllowsForAnArchersQuickShots()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 90);
            var boss = RaidCatalog.Find("nightmaw");
            double most = RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(db, boss);
            var me = new RaidFighter(session, db, boss, 1, "ranged", new System.Random(2));
            for (double t = 0; t < 2000; t += .25) me.Tick(.25f, new RaidMoment(boss.Foe(0, 90), 1 + RaidCatalog.TemperStrength, 0));
            Assert.LessOrEqual(me.Damage / 2000, most);
        }

        [Test]
        public void ItemsSayWhatTheyGiveInPlainWords()
        {
            var db = Database();
            StringAssert.Contains("Defense 57  ·  +11% block", ItemCatalog.Stats(db.FindItem("worldheart_chestplate")));
            StringAssert.Contains("+9% evasion", ItemCatalog.Stats(db.FindItem("thunderbird_leather_body")));
            StringAssert.Contains("+5% barrier", ItemCatalog.Stats(db.FindItem("worldweave_cloth_robe")));
            StringAssert.Contains("+20% block", ItemCatalog.Stats(db.FindItem("worldheart_shield")));
            Assert.AreEqual("+8 defense, +1% evasion", EquipmentCompare.Difference(
                new GearStats(0, 10, 0, 0, 0, evasion: 2), new GearStats(0, 18, 0, 0, 0, evasion: 3)));
        }
    }
}
