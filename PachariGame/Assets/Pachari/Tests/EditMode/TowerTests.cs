using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The Endless Tower: its floors, a climb, its rewards and what is saved.</summary>
    public class TowerTests
    {
        // The name of a story boss hangs on the profile that was played last. One left over from another test can vanish in the middle of this one.
        [SetUp] public void NobodyPlays() => StoryNames.For(null);

        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static (GameSession session, EndlessTower tower, TowerSimulation.Clock clock, List<string> told) Climber(int level = 70, int potions = 1000000)
        {
            var session = RaidSimulation.Crafted(Database(), level, potions);
            return Listen(session);
        }

        private static (GameSession, EndlessTower, TowerSimulation.Clock, List<string>) Listen(GameSession session)
        {
            var clock = new TowerSimulation.Clock();
            var told = new List<string>();
            session.Tower.Clock = clock;
            session.Tower.Mark = new ClockMark(); // the fake clock is earlier than the real one
            session.Tower.Told += told.Add;
            return (session, session.Tower, clock, told);
        }

        private static GameSession Reload(GameSession session) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), Database());

        // A knight's sword, a ranger's Needle points and the first of the two elements: one of the three is right on every floor.
        private static string StyleHere(EndlessTower tower) => tower.Floor.WeakTo[0] switch { CombatDamageType.Slashing => "melee", CombatDamageType.Piercing => "ranged", _ => "magic" };

        /// <summary>Climbs until this many floors are beaten, or the player has fallen.</summary>
        private static void Climb(EndlessTower tower, int floors)
        {
            for (int i = 0; i < 100000 && tower.IsRunning && tower.Floor.Number <= floors; i++)
            {
                tower.UseStyle(StyleHere(tower));
                tower.Tick(.5f);
            }
        }

        [Test]
        public void EveryFloorIsHarderThanTheOneBelowWithoutEnd()
        {
            var pool = TowerCatalog.Pool(Database());
            foreach (int week in new[] { 739000, 739007, 739014 })
            {
                TowerFloor plain = null, boss = null;
                for (int number = 1; number <= 500; number++)
                {
                    var floor = TowerCatalog.Floor(pool, week, number);
                    Assert.AreEqual(number % 10 == 0, floor.IsBoss, $"floor {number}");
                    Assert.AreEqual(floor.IsBoss, floor.Foe.IsBoss);
                    var before = floor.IsBoss ? boss : plain;
                    double Strength(TowerFloor f) => f.Foe.AttackDamage * f.BlowStrength / f.Foe.AttackInterval;
                    if (before != null)
                    {
                        Assert.Greater(floor.Health, before.Health, $"floor {number}");
                        Assert.Greater(Strength(floor), Strength(before), $"floor {number}");
                        Assert.GreaterOrEqual(floor.Foe.Level, before.Foe.Level);
                    }
                    if (floor.IsBoss) { Assert.Greater(floor.Health, plain.Health); Assert.Greater(Strength(floor), Strength(plain)); boss = floor; }
                    else plain = floor;
                }
            }
        }

        [Test]
        public void TheFloorsAreKnownEnemiesOfEveryTypeAndChangeEachWeek()
        {
            var db = Database();
            var pool = TowerCatalog.Pool(db);
            var known = db.CombatAreas.SelectMany(a => a.Enemies).Concat(db.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))).ToList();
            string Week(int week, int from = 1, int count = 30) => string.Join(" ", Enumerable.Range(from, count).Select(n => TowerCatalog.Floor(pool, week, n).Foe.Id));
            Assert.AreEqual(Week(739000), Week(739000), "the same for everyone in one week");
            Assert.AreNotEqual(Week(739000), Week(739007));
            var weeks = Enumerable.Range(0, 20).SelectMany(w => Enumerable.Range(1, 50).Select(n => TowerCatalog.Floor(pool, 739000 + 7 * w, n))).ToList();
            foreach (var kind in weeks.GroupBy(f => f.IsBoss))
                foreach (var type in DamageTypes.Hits.Concat(DamageTypes.Elements))
                    Assert.That(kind.Count(f => f.WeakTo.Contains(type)) / (double)kind.Count(), DamageTypes.IsHit(type) ? Is.InRange(.2, .47) : Is.InRange(.1, .24), $"{type}, boss {kind.Key}"); // one kind of hit and one element beat each, and every six floors have all six elements
            for (int i = 1; i < weeks.Count; i++) if (weeks[i].Number > 1) Assert.AreNotEqual(weeks[i - 1].Foe.Id, weeks[i].Foe.Id, $"floor {weeks[i].Number}, twice in a row");
            foreach (var floor in weeks)
            {
                Assert.IsNotNull(floor.Foe.Icon, floor.Foe.Id);
                if (floor.Number == TowerCatalog.KingsFloor) continue;
                Assert.IsTrue(known.Any(e => e.Id == floor.Foe.Id && e.DisplayName == floor.Foe.DisplayName && e.WeakTo.Contains(floor.WeakTo[0])), $"{floor.Foe.Id} is not weak to {floor.WeakTo[0]} elsewhere");
                Assert.AreEqual((1, 1), (floor.WeakTo.Count(DamageTypes.IsHit), floor.WeakTo.Count(DamageTypes.IsElement)));
                CollectionAssert.DoesNotContain(new[] { "antler_saint", "eclipse_queen", "hollow_sovereign" }, floor.Foe.Id, "Kester, Ansel and Veyra are met only once");
            }
        }

        [Test]
        public void TheKingStandsOnFloor20EveryWeekWithTheStrengthOfItsFloor()
        {
            var pool = TowerCatalog.Pool(Database());
            var weak = new HashSet<CombatDamageType>();
            foreach (int week in Enumerable.Range(0, 20).Select(w => 739000 + 7 * w))
            {
                var floor = TowerCatalog.Floor(pool, week, TowerCatalog.KingsFloor);
                Assert.AreEqual((TowerCatalog.KingId, true, TowerCatalog.HealthOf(20), TowerCatalog.LevelOf(20)), (floor.Foe.Id, floor.IsBoss, floor.Health, floor.Foe.Level));
                Assert.AreEqual(TowerCatalog.StrengthOf(20), floor.Foe.AttackDamage * floor.BlowStrength / floor.Foe.AttackInterval, .001);
                Assert.IsNotNull(floor.Foe.Icon);
                weak.UnionWith(floor.WeakTo);
                Assert.IsFalse(Enumerable.Range(1, 60).Where(n => n != TowerCatalog.KingsFloor).Any(n => TowerCatalog.Floor(pool, week, n).Foe.Id == TowerCatalog.KingId));
            }
            Assert.AreEqual(3, weak.Count(DamageTypes.IsHit), "every kind of hit has its weeks");
            Assert.GreaterOrEqual(weak.Count(DamageTypes.IsElement), 4, "its element is that of the enemy it stands for, so not each of the six comes in 20 weeks");
            Assert.IsNotEmpty(BossMoves.Of(TowerCatalog.KingId));
            Assert.IsTrue(StoryQuests.Build().Any(q => q.ActNumber == 9 && q.IsActFinal && q.Parts.Any(part => part.Kind == QuestPartKind.TowerFloor && part.Count == TowerCatalog.KingsFloor)));
        }

        [Test]
        public void TheTowerOpensAtLevel60InAFightingStyle()
        {
            var (session, tower, _, _) = Climber(59);
            session.Skills.SetXp("defence", XpTable.XpForLevel(80));
            StringAssert.Contains("level 60 as a Knight, Ranger or Mage. Your best is 59", tower.WhyNot());
            Assert.IsFalse(tower.Enter());
            session.Skills.SetXp("magic", XpTable.XpForLevel(60));
            Assert.IsTrue(tower.Enter(), tower.WhyNot());
            Assert.IsFalse(tower.Enter(), "already up there");
        }

        [Test]
        public void TheNextFloorIsKnownAndAStyleChangeFitsInTheRest()
        {
            var (_, tower, _, _) = Climber(80);
            tower.Enter();
            for (int number = 1; number < 12; number++)
            {
                var next = tower.Next;
                Assert.AreEqual(number + 1, next.Number);
                string nowStyle = StyleHere(tower);
                tower.UseStyle(nowStyle);
                while (tower.IsRunning && tower.Floor.Number == number) tower.Tick(.25f);
                Assert.AreEqual(next.Foe.Id, tower.Floor.Foe.Id);
                Assert.AreEqual(next.Health, tower.Floor.Health);
                tower.UseStyle(StyleHere(tower));
                while (tower.RestLeft > 0) tower.Tick(.25f);
                Assert.AreEqual(0, tower.Fighter.SwitchSecondsLeft, .01);
                Assert.AreEqual(tower.Floor.Health, tower.FloorHealth);
            }
        }

        [Test]
        public void HealthCarriesOverWithASmallRest()
        {
            var (_, tower, _, _) = Climber(65, potions: 0);
            tower.Enter();
            // Blows are by chance, so a floor can be won without a scratch: climb until one floor did cost health (the first
            // floor for most runs) and test the carry-over on that one. Never relies on a single lucky or unlucky floor.
            int before = 0, maximum = tower.Fighter.MaximumHealth;
            tower.Fighter.Struck += (strike, amount) => { if (strike is RaidStrike.Blow or RaidStrike.Cloud) before -= amount; }; // also in the moment of the win
            for (int number = 1; number <= 12 && tower.IsRunning; number++)
            {
                while (tower.IsRunning && tower.Floor.Number == number) { before = tower.Fighter.Health; tower.Tick(.25f); }
                if (tower.IsRunning && before < maximum) break;
                if (tower.IsRunning) while (tower.RestLeft > 0) tower.Tick(.25f);
            }
            Assert.IsTrue(tower.IsRunning);
            Assert.Less(before, maximum, "some floor in twelve costs health");
            Assert.AreEqual(Math.Min(maximum, before + maximum * TowerCatalog.RestHealing), tower.Fighter.Health, 1);
            int rested = tower.Fighter.Health;
            while (tower.RestLeft > 0) tower.Tick(.25f);
            Assert.AreEqual(rested, tower.Fighter.Health, "nobody hits during the rest");
        }

        [Test]
        public void FallingEndsTheClimbAndCostsNothing()
        {
            var (session, tower, _, _) = Climber(60, potions: 0);
            var gear = session.Equipment.All.Select(e => e.itemId).ToList();
            TowerResult told = null;
            tower.Ended += r => told = r;
            tower.Enter();
            var xp = new Dictionary<string, long>();
            while (tower.IsRunning)
            {
                foreach (string skill in CombatSkills.Ids) xp[skill] = session.Skills.GetXp(skill);
                tower.Tick(.5f);
            }
            Assert.IsTrue(told.Fell);
            Assert.AreSame(told, tower.Result);
            Assert.IsNotEmpty(told.LastFoe);
            foreach (string skill in CombatSkills.Ids) Assert.GreaterOrEqual(session.Skills.GetXp(skill), xp[skill], skill);
            CollectionAssert.AreEqual(gear, session.Equipment.All.Select(e => e.itemId));
            Assert.IsFalse(session.Combat.IsDead);
            Assert.AreEqual(told.Floors, tower.BestFloor);
            tower.CloseResult();
            Assert.IsNull(tower.Result);
            Assert.IsTrue(tower.Enter(), "again at once");
            Assert.AreEqual(1, tower.Floor.Number);
        }

        [Test]
        public void EveryFloorPaysAtOnceAndLeavingKeepsItAll()
        {
            var (session, tower, _, _) = Climber(90);
            long gold = session.Gold, magic = session.Skills.GetXp("magic"), defence = session.Skills.GetXp("defence");
            tower.UseStyle("magic");
            tower.Enter();
            while (tower.Floor.Number < 4) tower.Tick(.5f);
            long earned = session.Gold - gold;
            Assert.Greater(earned, 0);
            Assert.Greater(session.Skills.GetXp("magic"), magic);
            double Plain(string skillId, long before) => (session.Skills.GetXp(skillId) - before) * 100.0 / (100 + session.Combat.XpBonusElsewhere(skillId, "magic"));
            Assert.AreEqual(Plain("magic", magic) * GuardRules.DefenceXpPercent(Stance.Attack) / 100.0, Plain("defence", defence), 3, "without the bonuses of each");
            tower.Leave();
            Assert.IsFalse(tower.IsRunning);
            Assert.IsFalse(tower.Result.Fell);
            Assert.AreEqual(3, tower.Result.Floors);
            Assert.AreEqual(earned, tower.Result.Gold);
            Assert.AreEqual(3, tower.BestFloor);
            tower.Leave(); // twice does nothing
            tower.Tick(5);
            Assert.AreEqual(gold + earned, session.Gold);
        }

        [Test]
        public void EveryFifthFloorPaysOnceAlsoAfterLoadingAndWithAFullBank()
        {
            var (session, tower, _, told) = Climber(95);
            tower.Enter();
            Climb(tower, 10);
            Assert.AreEqual(10, tower.PaidFloor);
            Assert.AreEqual(2, told.Count);
            StringAssert.Contains("Floor 5 for the first time", told[0]);
            var (gold, item, count) = TowerCatalog.FirstTimeReward(5);
            StringAssert.Contains($"{gold:N0} gold", told[0]);
            Assert.GreaterOrEqual(session.Inventory.Count(item), count);

            var (again, tower2, _, told2) = Listen(Reload(session));
            Assert.AreEqual((10, 10), (tower2.BestFloor, tower2.PaidFloor));
            Assert.IsFalse(tower2.IsRunning, "closing the game ends the climb");
            again.Inventory.Set(TowerCatalog.FirstTimeReward(15).itemId, 0);
            for (int i = 0; !again.Inventory.IsFull; i++) again.Inventory.Set("filler_" + i, 1);
            tower2.Enter();
            Climb(tower2, 15);
            Assert.AreEqual(1, told2.Count, "floors 5 and 10 were paid before");
            StringAssert.Contains("Floor 15", told2[0]);
            Assert.AreEqual(TowerCatalog.FirstTimeReward(15).count, again.Combat.PendingLoot.Single().quantity, "it waits for a free slot");
            tower2.Leave();
            StringAssert.StartsWith("Floor 15 for the first time: ", tower2.Result.FirstTime.Single());
        }

        [Test]
        public void NothingIsLostWhenNobodyListens()
        {
            var session = RaidSimulation.Crafted(Database(), 95);
            session.Tower.Clock = new TowerSimulation.Clock();
            session.Tower.Enter();
            string item = TowerCatalog.FirstTimeReward(5).itemId;
            long before = session.Inventory.Count(item);
            Climb(session.Tower, 5);
            Assert.AreEqual(before + TowerCatalog.FirstTimeReward(5).count, session.Inventory.Count(item));
        }

        [Test]
        public void TheBestFloorOfAWeekPaysOnceTheWeekAfter()
        {
            var (session, tower, clock, told) = Climber(95);
            Assert.AreEqual(DayOfWeek.Wednesday, clock.LocalNow.DayOfWeek);
            tower.Enter();
            Climb(tower, 7);
            tower.Leave();
            told.Clear();
            Assert.AreEqual(7, tower.WeekBest);
            clock.LocalNow = new DateTime(2026, 12, 20, 23, 59, 0); // Sunday
            tower.Tick(1);
            Assert.IsEmpty(told);
            Assert.AreEqual(1, tower.UntilNextWeek.TotalMinutes);

            // The profile is opened again two weeks later.
            var (later, tower2, clock2, told2) = Listen(Reload(session));
            long gold = later.Gold;
            clock2.LocalNow = new DateTime(2026, 12, 30);
            tower2.Tick(1);
            tower2.Tick(1);
            StringAssert.Contains("floor 7", told2.Single());
            Assert.AreEqual(gold + TowerCatalog.WeeklyReward(7).gold, later.Gold);
            Assert.AreEqual(0, tower2.WeekBest);
            Assert.AreEqual(7, tower2.BestFloor, "the best ever stays");

            // A clock that goes back and forth pays nothing more.
            clock2.LocalNow = new DateTime(2026, 12, 16);
            tower2.Tick(1);
            clock2.LocalNow = new DateTime(2027, 1, 13);
            tower2.Tick(1);
            Assert.AreEqual(1, told2.Count);
        }

        [Test]
        public void AClimbOverMidnightKeepsItsFloors()
        {
            var (_, tower, clock, _) = Climber(90);
            clock.LocalNow = new DateTime(2026, 12, 20, 23, 59, 59);
            tower.Enter();
            var next = tower.Next;
            clock.LocalNow = clock.LocalNow.AddMinutes(5);
            while (tower.IsRunning && tower.Floor.Number == 1) tower.Tick(.5f);
            Assert.AreEqual(next.Foe.Id, tower.Floor.Foe.Id);
            Assert.AreEqual(1, tower.WeekBest, "it counts for the new week");
        }

        [Test]
        public void OldSavesHaveNeverBeenInTheTower()
        {
            string json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Pachari/Tests/EditMode/OldSaves/version11.json").text;
            var session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), Database());
            Assert.AreEqual((0, 0, 0), (session.Tower.BestFloor, session.Tower.WeekBest, session.Tower.PaidFloor));
            var (_, tower, _, told) = Listen(session);
            tower.Tick(1);
            Assert.IsEmpty(told);
        }
    }
}
