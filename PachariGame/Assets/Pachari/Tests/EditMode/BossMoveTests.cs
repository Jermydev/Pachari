using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The named moves of the bosses. That they can never beat a prepared player is in FairFightTests.</summary>
    public class BossMoveTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static List<CombatEnemyDefinition> Bosses()
        {
            var db = Database();
            return db.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.IsBoss)
                .Concat(db.Dungeons.Select(d => d.Waves[^1].Enemy))
                .Concat(RaidCatalog.Bosses.Append(RaidCatalog.Giant).Select(b => b.Foe(0, 50)))
                .GroupBy(e => e.Id).Select(g => g.First()).ToList();
        }

        [Test]
        public void EveryBossHasTwoOrThreeMovesOfItsOwn()
        {
            var names = new HashSet<string>();
            foreach (var boss in Bosses())
            {
                var moves = BossMoves.Of(boss.Id);
                Assert.That(moves.Count, Is.InRange(2, 3), boss.Id);
                foreach (var move in moves)
                {
                    Assert.IsTrue(names.Add(move.Name), $"{move.Name} is used twice");
                    StringAssert.EndsWith(".", move.Text);
                }
                Assert.AreEqual(moves.Count, moves.Select(m => m.Kind).Distinct().Count(), $"{boss.Id}: each does something else");
            }
            Assert.IsEmpty(BossMoves.Of("training_dummy"));
        }

        /// <summary>The moves are something to see, not more damage.</summary>
        [Test]
        public void OverAFightABossHitsAsHardAsWithoutMoves()
        {
            foreach (var boss in Bosses())
            {
                var clock = new BossMoveClock();
                clock.Start(boss);
                double dealt = 0;
                const int turns = 2000;
                for (int i = 0; i < turns; i++)
                {
                    clock.Wait(boss.AttackInterval);
                    while (clock.CloudDue >= 0) dealt += clock.Cloud();
                    var blow = clock.Next(0);
                    dealt += blow.Hits * blow.Strength;
                }
                Assert.That(dealt / turns, Is.InRange(.93, 1.03), boss.Id);
            }
        }

        [Test]
        public void TheWarningFillsAndTheMoveFollows()
        {
            foreach (var boss in Bosses())
            {
                var clock = new BossMoveClock();
                clock.Start(boss);
                var landed = new List<BossMove>();
                clock.Landed += landed.Add;
                BossMove warned = null;
                double since = 0;
                for (double t = 0; t < 240; t += .25)
                {
                    since += .25;
                    if (since >= boss.AttackInterval)
                    {
                        since -= boss.AttackInterval;
                        int before = landed.Count;
                        clock.Next(since);
                        if (landed.Count > before) Assert.AreSame(warned, landed[^1], boss.Id);
                    }
                    var (move, seconds, _) = clock.Warning(since);
                    Assert.That(seconds, Is.InRange(0, BossMoves.WarnSeconds));
                    warned = move;
                }
                Assert.Greater(landed.Distinct().Count(), 1, boss.Id);
            }
        }

        [Test] public void BossesAreTheSameWhileAway() => Cases.Run(this);
        private void BossesAreTheSameWhileAway([Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            (double kills, double hurt) Play(bool away)
            {
                UnityEngine.Random.InitState(1);
                var session = RaidSimulation.Crafted(db, 99);
                foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                    session.Combat.Records[id] = 1000;
                session.Combat.Note("summit_map");
                var (area, boss) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(x => x.e.Id == "ancient_dragon");
                Assert.IsTrue(session.Combat.StartAreaCombat(area, boss, style), session.Combat.LastMessage);
                int kills = 0;
                session.Combat.EnemyDefeated += _ => kills++;
                for (int t = 0; t < 8 * 3600; t += 600)
                    if (away) session.Combat.SimulateAway(600);
                    else for (double s = 0; s < 600; s += .25) session.Combat.Tick(.25f);
                Assert.IsTrue(session.Combat.IsActive, "the potions keep them standing");
                return (kills, session.Combat.DamageTaken);
            }
            var live = Play(false);
            var gone = Play(true);
            Assert.That(gone.kills, Is.EqualTo(live.kills).Within(4).Percent);
            Assert.That(gone.hurt, Is.EqualTo(live.hurt).Within(6).Percent);
        }

        [Test]
        public void NothingMovesWhereNobodyCanSeeIt()
        {
            var scene = new VisualElement();
            var foe = new VisualElement();
            var move = BossMoves.Of("mirejaw")[0];
            var effects = new BossMoveFx(scene, foe, () => (move, 1), () => true);
            effects.Land(move); // not on a screen
            effects.Warn();
            var bar = scene.Q("boss-warning");
            Assert.AreEqual(DisplayStyle.Flex, bar.style.display.value);
            Assert.AreEqual($"{move.Name} in 1 s", bar.Q<Label>().text);
            effects.Stop();
            Assert.AreEqual(DisplayStyle.None, bar.style.display.value);
        }
    }
}
