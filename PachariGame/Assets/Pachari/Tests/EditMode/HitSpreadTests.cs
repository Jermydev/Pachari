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
    /// <summary>The player's normal hits differ by up to a fifth, and nobody is faster, slower or in more danger for it.</summary>
    public class HitSpreadTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [Test]
        public void HitsDifferByAFifthAtMostAndEvenOut()
        {
            var random = new Random(3);
            var spread = new HitSpread(random.NextDouble);
            double sum = 0, least = 0, most = 0;
            var hits = new List<double>();
            for (int i = 0; i < 20000; i++)
            {
                hits.Add(spread.Next());
                sum += hits[i] - 1;
                (least, most) = (Math.Min(least, sum), Math.Max(most, sum));
            }
            Assert.That(hits.Min(), Is.InRange(.8, .81));
            Assert.That(hits.Max(), Is.InRange(1.19, 1.2));
            Assert.LessOrEqual(most - least, 4 * HitSpread.Most + 1e-6, "never more than four fifths of a hit away, however long it goes on");

            var worst = HitSpread.Worst();
            Assert.That(Enumerable.Range(0, 30).Sum(_ => worst.Next()), Is.EqualTo(30 - 4 * HitSpread.Most).Within(1e-6), "the softest there can be");
            for (int hit = 0; hit < 20; hit++)
                Assert.That(Enumerable.Range(0, HitSpread.Enemies).Average(enemy => HitSpread.Even(enemy, hit)), Is.EqualTo(1).Within(.02), "a forecast hits as hard as a fight");
        }

        /// <summary>What was the point of it: with hits that are always the same, 5% more damage often made no fight shorter.</summary>
        [Test]
        public void EveryBitOfDamageMakesFightsShorter()
        {
            var none = new SpecialLoadout(new PlayerSkills()); // level 1: no special attacks
            double Seconds(double hit) => SpecialForecast.PerEnemy(none, false, "melee", 1, hit, 100, 2, 0, new CombatEnemyFacts(1000, 3, false), 100).Seconds;
            int places = 0, nothing = 0;
            double gain = 0;
            for (double hit = 100; hit < 320; hit += 1.7, places++)
            {
                Assert.LessOrEqual(Seconds(hit * 1.01), Seconds(hit), $"{hit:0}: a stronger hit is never slower");
                double faster = Seconds(hit) / Seconds(hit * 1.05) - 1;
                gain += faster;
                if (faster < .003) nothing++;
            }
            Assert.That(gain / places, Is.InRange(.04, .055), "5% more damage is worth about 5% on average");
            Assert.LessOrEqual(nothing, places / 20, "and hardly anywhere nothing. It was nothing at every fourth place");
        }

        [Test] public void TheForecastSaysWhatIsPlayed() => Cases.Run(this);
        private void TheForecastSaysWhatIsPlayed([Values("melee", "ranged", "magic")] string style, [Values(20, 55, 90)] int level)
        {
            var session = FightClimb.Fighter(database, level, level);
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && x.a.RequiredLevel <= level && x.e.Level <= level).OrderByDescending(x => x.e.Level).First();
            var potion = database.FindItem("divine_health_potion");
            session.Inventory.Set(potion.Id, 1000000);
            Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory));
            foreach (var item in database.AllItems.Where(i => i.IsAmmo && session.Inventory.Count(i.Id) > 0)) session.Inventory.Set(item.Id, 1000000);
            if (session.Equipment.GetItemId(style, EquipmentSlot.Ammo) is { } ammo) session.Inventory.Set(ammo, 1000000);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);

            int hits = 0;
            double damage = 0, hit = session.Combat.PlayerDamage(), lucky = 1 + session.Combat.GearPerkFor(style, GearPerk.Critical) / 100.0, forecast = session.Combat.EstimatedKillsPerHour;
            var seen = new HashSet<int>();
            session.Combat.Hit += mine => { if (mine) { hits++; damage += session.Combat.LastHit; seen.Add(session.Combat.LastHit); } };
            const int hours = 8;
            UnityEngine.Random.InitState(level);
            for (int second = 0; second < hours * 3600; second++)
            {
                session.Combat.Tick(1);
                if (second % 60 == 0) foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            }
            Assert.That(session.Combat.DefeatedCount(enemy.Id) - 1000, Is.EqualTo(forecast * hours).Within(forecast * hours * .02), $"{enemy.Id}: wins");
            Assert.That(damage / hits, Is.EqualTo(hit * lucky).Within(hit * .015), "the same on average");
            Assert.Greater(seen.Count, 5, "other numbers fly up");
        }

        /// <summary>
        /// This knight fell about once in 80 hours with the weakest potion: three of the longest fights one after the other, and hardly a blow blocked. The forecast only saw fights
        /// that come after each other as evenly as its pattern, and said never.
        /// </summary>
        [Test]
        public void LongFightsOneAfterTheOtherAreSeenComing()
        {
            var knight = FightClimb.Fighter(database, 32, 32);
            var spear = database.GearFor("melee", EquipmentSlot.Tool).Where(i => i.IsSpear() && i.RequiredSkillLevel <= 32 && database.FindSourceAction(i.Id) != null).OrderByDescending(i => i.CombatPower).First();
            knight.Equipment.Unequip("melee", EquipmentSlot.Tool, knight.Inventory);
            Assert.IsTrue(knight.Equipment.Restore("melee", EquipmentSlot.Tool, spear.Id, database, 32), spear.Id);
            var drake = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "ash_drake");
            Assert.IsFalse(knight.Combat.IsStrongEnough(database.FindItem("tiny_health_potion"), drake, "melee"));
            Assert.IsTrue(knight.Combat.IsStrongEnough(database.FindItem("minor_health_potion"), drake, "melee"));
        }

        /// <summary>The number that flies up is what the enemy lost, and in a raid it is the same way.</summary>
        [Test]
        public void TheNumberThatFliesUpIsWhatTheEnemyLost()
        {
            var session = RaidSimulation.Crafted(database, 10); // no special attack goes off with the first hits
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
            int before = session.Combat.EnemyHealth, checkedHits = 0;
            session.Combat.Hit += mine =>
            {
                if (!mine) return;
                Assert.AreEqual(before - session.Combat.LastHit, session.Combat.EnemyHealth);
                checkedHits++;
            };
            for (int i = 0; i < 40 && checkedHits == 0; i++) session.Combat.Tick(.1f);
            Assert.AreEqual(1, checkedHits);

            var boss = RaidCatalog.Bosses[0];
            var fighter = new RaidFighter(session, database, boss, 1, "melee", new Random(2));
            var foe = boss.Foe(0, 10);
            double one = session.Combat.RaidHit(foe, "melee");
            var struck = new List<int>();
            fighter.Struck += (strike, amount) => { if (strike == RaidStrike.Hit) struck.Add(amount); };
            for (int i = 0; i < 400 && !fighter.IsDown; i++) fighter.Tick(.25f, new RaidMoment(foe, 1, 0));
            Assert.Greater(struck.Count, 5);
            Assert.That(struck.Min(), Is.GreaterThanOrEqualTo(Math.Floor(one * .8)));
            Assert.That(struck.Average(), Is.EqualTo(one).Within(one * .1 + .5));
        }
    }
}
