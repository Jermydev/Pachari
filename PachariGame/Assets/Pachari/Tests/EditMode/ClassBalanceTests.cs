using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The three classes in equally good gear: the mage is the quickest and takes the most, the knight is the slowest and takes the least, the archer
    /// stands between them. Weaknesses are left out where the classes are compared, because each has as many as the others.
    /// </summary>
    public class ClassBalanceTests
    {
        private static readonly int[] Tiers = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        /// <summary>Damage and health lost a second against an even enemy of the level: the hits are played, the blows worked out with the numbers of every fight.</summary>
        private (double damage, double lost) Fight(string style, int level, bool bothHands = false)
        {
            var key = (style, level, bothHands);
            return played.TryGetValue(key, out var fight) ? fight : played[key] = Play(style, level, bothHands);
        }

        // The tests of this class look at the same fights.
        private readonly Dictionary<(string, int, bool), (double damage, double lost)> played = new();

        private (double damage, double lost) Play(string style, int level, bool bothHands)
        {
            var session = FightClimb.Fighter(database, level, level);
            if (bothHands) Assert.IsTrue(GreatswordTests.TakeUp(session, database, level));
            const float interval = 3;
            const double seconds = 240, each = 20; // another enemy every 20 seconds, for the barrier
            CombatEnemyDefinition Foe(int attack) => new("even", "Even", level, 1, attack, 10, 10, CombatDamageType.Neutral, CombatDamageType.Neutral, CombatDamageType.Neutral, interval, 1, null);
            const int rounds = 25; // fresh again after each: even the lightest blow takes a point
            double damage = 0;
            for (int round = 0; round < rounds; round++)
            {
                var me = new RaidFighter(session, database, RaidCatalog.Giant, 1, style, new Random(level * 100 + round));
                for (double t = 0; t < seconds; t += .25) me.Tick(.25f, new RaidMoment(Foe(1), 1, .001, (int)(t / each)));
                Assert.AreEqual(0, me.Falls, $"{style} {level}");
                damage += me.Damage;
            }
            var combat = session.Combat;
            // An enemy as strong as those of the level: hard for one part in so many, so that rounding does not matter.
            const int parts = 1000;
            double blow = combat.IncomingDamageFrom(Foe((8 + level * 2 / 3) * parts), style) / (double)parts;
            double lands = 1 - (combat.BlockChanceFor(style) + combat.EvasionFor(style)) / 100.0;
            return (damage / rounds / seconds, blow * lands / interval - combat.MaximumBarrierFor(style) / each);
        }

        private Dictionary<string, List<(double damage, double lost)>> All() =>
            RaidFighter.Styles.ToDictionary(s => s, s => Tiers.Select(level => Enumerable.Range(0, 3).Select(i => Fight(s, Math.Min(99, level + i * 3))).ToList()).Select(f => (f.Average(x => x.damage), f.Average(x => x.lost))).ToList());

        private static double Mean(IEnumerable<double> parts) => Math.Exp(parts.Average(Math.Log));

        [Test]
        public void TheMageIsTheQuickestAndTheKnightTheSlowestOnAverageAndInEveryTier()
        {
            var all = All();
            var knight = Tiers.Select((_, i) => all["ranged"][i].damage / all["melee"][i].damage).ToList();
            var mage = Tiers.Select((_, i) => all["ranged"][i].damage / all["magic"][i].damage).ToList();
            string table = string.Join("\n", Tiers.Select((t, i) => $"{t}: knight {knight[i]:0.000}, mage {mage[i]:0.000} of the archer's time"));
            Assert.That(Mean(knight), Is.InRange(1.05, 1.11), table);
            Assert.That(Mean(mage), Is.InRange(.92, .97), table);
            for (int i = 0; i < Tiers.Length; i++)
            {
                // In the first minutes everybody has the stone sword, which is ahead of the first bow and staff: the levels up to the copper sword go by in a quarter of an hour.
                if (Tiers[i] > 1) Assert.GreaterOrEqual(knight[i], .98, $"tier {Tiers[i]}\n{table}");
                Assert.LessOrEqual(mage[i], 1.02, $"tier {Tiers[i]}\n{table}");
                if (Tiers[i] > 1) Assert.Less(mage[i], knight[i], $"tier {Tiers[i]}\n{table}");
            }
        }

        [Test]
        public void TheKnightTakesTheLeastAndTheMageTheMost()
        {
            var all = All();
            string table = string.Join("\n", Tiers.Select((t, i) => $"{t}: {all["melee"][i].lost:0.00} / {all["ranged"][i].lost:0.00} / {all["magic"][i].lost:0.00} health a second"));
            var knight = Tiers.Select((_, i) => all["melee"][i].lost / all["ranged"][i].lost).ToList();
            var mage = Tiers.Select((_, i) => all["magic"][i].lost / all["ranged"][i].lost).ToList();
            Assert.Less(Mean(knight), .75, table);
            Assert.That(Mean(mage), Is.InRange(1.1, 1.5), table);
            for (int i = 0; i < Tiers.Length; i++)
            {
                Assert.Less(knight[i], 1, $"tier {Tiers[i]}\n{table}");
                Assert.GreaterOrEqual(mage[i], .97, $"tier {Tiers[i]}\n{table}");
            }
        }

        /// <summary>With both hands on the sword a knight is as quick as an archer, never as quick as a mage, and he pays for it with his health.</summary>
        [Test]
        public void AGreatswordIsBetweenTheShieldAndTheOthers()
        {
            var tiers = Tiers.Where(t => t >= 10).ToArray();
            List<(double damage, double lost)> Of(string style, bool both = false) => tiers.Select(t => Enumerable.Range(0, 3).Select(i => Fight(style, Math.Min(99, t + i * 3), both)).ToList()).Select(f => (f.Average(x => x.damage), f.Average(x => x.lost))).ToList();
            var (shield, great, archer, mage) = (Of("melee"), Of("melee", true), Of("ranged"), Of("magic"));
            string table = string.Join("\n", tiers.Select((t, i) => $"{t}: time {archer[i].damage / shield[i].damage:0.000} / {archer[i].damage / great[i].damage:0.000} / 1 / {archer[i].damage / mage[i].damage:0.000}, health a second {shield[i].lost:0.00} / {great[i].lost:0.00} / {archer[i].lost:0.00} / {mage[i].lost:0.00}"));
            Assert.That(Mean(tiers.Select((_, i) => archer[i].damage / great[i].damage)), Is.InRange(.97, 1.03), table);
            Assert.That(Mean(tiers.Select((_, i) => great[i].lost / archer[i].lost)), Is.InRange(.8, 1.1), table);
            for (int i = 0; i < tiers.Length; i++)
            {
                Assert.Greater(great[i].damage, shield[i].damage * 1.05, $"tier {tiers[i]}\n{table}");
                Assert.Less(great[i].damage, mage[i].damage, $"tier {tiers[i]}\n{table}");
                // Copper and iron shields only block, and the crafted fighters of the tests wear none of those.
                if (tiers[i] >= 30) Assert.Greater(great[i].lost, shield[i].lost * 1.2, $"tier {tiers[i]}\n{table}");
            }
        }

        /// <summary>Slower, but no enemy costs a knight more than the same enemy costs the others.</summary>
        [Test]
        public void ForTheSameWorkTheKnightLosesTheLeastHealth()
        {
            var all = All();
            double PerDamage(string style) => Mean(all[style].Select(x => x.lost / x.damage));
            Assert.Less(PerDamage("melee"), PerDamage("ranged") * .85);
            Assert.Less(PerDamage("ranged"), PerDamage("magic"));
        }
    }
}
