using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Golden enemies: how rare they are, what they pay, and that they never become the way to farm legendary gear.</summary>
    public class GoldenEnemyTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static (GameSession, CombatEnemyDefinition) Fighting(int level, bool boss = false)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            var (area, enemy) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.IsBoss == boss && x.e.Level <= level).OrderByDescending(x => x.e.Level).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
            return (session, enemy);
        }

        [Test]
        public void AboutOneInFiveHundredIsGoldenAwayAsWell()
        {
            UnityEngine.Random.InitState(11);
            var (session, enemy) = Fighting(60);
            int golden = 0, pieces = 0;
            long carried = 0;
            session.Combat.GoldenBeaten += (_, gold) => { golden++; carried += gold; };
            session.GearFound += _ => pieces++;
            long before = session.Gold;
            CombatAwayReport report = null;
            int kills = 0, told = 0;
            for (int day = 0; day < 10; day++) { report = session.Combat.SimulateAway(48 * 3600); kills += report.Kills; told += report.Golden; }
            Assert.That(kills / (double)golden, Is.InRange(350, 700), $"{golden} of {kills}");
            Assert.AreEqual(golden, told, "the welcome back window hears of every one");
            Assert.AreEqual(golden, session.Combat.GoldenCount(enemy.Id));
            Assert.AreEqual(golden, session.Stats.Get(GameStats.Golden));
            Assert.AreEqual(kills + 1000, session.Combat.DefeatedCount(enemy.Id), "they count as normal ones too");
            Assert.That(carried / (double)golden, Is.EqualTo((session.Gold - before - carried) / (double)(kills - golden) * GoldenEnemies.GoldTimes).Within(3).Percent);
            Assert.That(pieces / (double)golden, Is.InRange(.1, .4));
        }

        [Test]
        public void StartingAgainAndAgainFindsNoneAndBossesAreNever()
        {
            var (session, _) = Fighting(60);
            session.Combat.GoldenLuckPercent = () => 1000000; // every enemy that comes back
            int came = 0;
            session.Combat.GoldenCame += _ => came++;
            var area = Database().CombatAreas.First(a => a.Enemies.Any(e => !e.IsBoss));
            for (int i = 0; i < 20; i++) session.Combat.StartAreaCombat(area, area.Enemies.First(e => !e.IsBoss), "melee");
            Assert.AreEqual(0, came);
            for (int i = 0; i < 400; i++) session.Combat.Tick(.25f);
            Assert.Greater(came, 0);

            var (hunter, boss) = Fighting(99, true);
            hunter.Combat.GoldenLuckPercent = () => 1000000;
            hunter.Combat.SimulateAway(3600);
            Assert.AreEqual(0, hunter.Combat.GoldenCount(boss.Id));
        }

        [Test]
        public void AGoldenEnemyIsStillThereAfterClosingTheGame()
        {
            var (session, _) = Fighting(60);
            session.Combat.GoldenLuckPercent = () => 1000000;
            for (int i = 0; i < 4000 && !session.Combat.IsGolden; i++) session.Combat.Tick(.25f);
            Assert.IsTrue(session.Combat.IsGolden);
            var data = new SaveData();
            session.Combat.SaveFight(data);
            Assert.IsTrue(data.fightGolden);
            var (again, _) = Fighting(60);
            again.Combat.Stop();
            Assert.IsTrue(again.Combat.RestoreFight(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data))));
            Assert.IsTrue(again.Combat.IsGolden);
            data.fightGolden = false;
            again.Combat.RestoreFight(data);
            Assert.IsFalse(again.Combat.IsGolden, "an older save has none");
        }

        /// <summary>Printed for the report too: what golden enemies add in an hour at each level, beside the best other ways.</summary>
        [Test]
        public void TheyAreAnExtraNotAFarm()
        {
            var lines = new List<string>();
            foreach (int level in new[] { 10, 30, 60, 90 })
            {
                var (session, _) = Fighting(level);
                foreach (int luck in new[] { 0, 100 })
                {
                    double perHour = session.Combat.EstimatedKillsPerHour * GoldenEnemies.ChancePercent(luck) / 100;
                    double legendary = perHour * GoldenEnemies.Gear.Legendary / 100;
                    lines.Add($"level {level} luck {luck}%: {perHour:0.00} golden an hour, a legendary every {1 / legendary:N0} hours, a rare every {100 / (perHour * GoldenEnemies.Gear.Rare):N0}");
                    Assert.Less(perHour * (GoldenEnemies.GoldTimes - 1) / session.Combat.EstimatedKillsPerHour, .05, "gold");
                    Assert.Less(legendary, 1 / 250.0, "a busy worker sees one every 60 to 100 hours");
                }
            }
            Assert.IsNotEmpty(lines);
        }

        [Test]
        public void OnlyRareDropsAreLikelier()
        {
            Assert.AreEqual(10, GoldenEnemies.DropChance(1));
            Assert.AreEqual(100, GoldenEnemies.DropChance(10));
            Assert.AreEqual(40, GoldenEnemies.DropChance(40));
        }
    }
}
