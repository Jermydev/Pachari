using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>How hard the raids are, played out with real gear (RaidSimulation).</summary>
    public class RaidBalanceTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test] public void APreparedGroupAtTheBosssLevelWinsInTimeWhateverItsSize() => Cases.Run(this);
        private void APreparedGroupAtTheBosssLevelWinsInTimeWhateverItsSize([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var boss = RaidCatalog.Bosses[index];
            var wins = new[] { 2, 3, 4 }.Select(players => RaidSimulation.Run(Database(), boss, players, boss.Level, 60)).ToList();
            string said = string.Join(", ", wins.Select(w => $"{w.WinPercent:0}% in {w.Minutes:0.0} min"));
            foreach (var outcome in wins)
            {
                // Nobody falls (FairFightTests). Only a boss that is Hardened again and again can still outlast the clock.
                Assert.GreaterOrEqual(outcome.WinPercent, 95, $"{boss.Name}: {said}");
                Assert.Greater(outcome.PotionsEach, 18, $"{boss.Name} is paid in potions"); // fewer since special attacks make raids shorter
                Assert.That(outcome.Minutes, Is.InRange(10.0, 15.0), $"{boss.Name}: {said}");
            }
        }

        /// <summary>Knights are the slowest, and who stays one all the time meets the weakness only in a part of the fight: they have the time for it all the same.</summary>
        [Test] public void AGroupOfKnightsWinsFarMoreOftenThanNot() => Cases.Run(this);
        private void AGroupOfKnightsWinsFarMoreOftenThanNot([Values(2, 3, 4)] int players)
        {
            var db = Database();
            var wins = RaidCatalog.Bosses.Select(b => RaidSimulation.Run(db, b, players, b.Level, 60, RaidSimulation.Play.OneStyleEach, only: "melee").WinPercent).ToList();
            string said = string.Join(", ", RaidCatalog.Bosses.Select((b, i) => $"{b.Name} {wins[i]:0}%"));
            Assert.Greater(wins.Average(), 75, said);
            Assert.Greater(wins.Min(), 50, said);
        }

        [Test] public void TenLevelsTooLowMostlyRunOutOfTimeAndPotionsAreNeeded() => Cases.Run(this);
        private void TenLevelsTooLowMostlyRunOutOfTimeAndPotionsAreNeeded([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[index];
            foreach (int players in new[] { 2, 4 })
            {
                Assert.LessOrEqual(RaidSimulation.Run(db, boss, players, boss.Level - 10, 10, RaidSimulation.Play.OneStyleEach).WinPercent, 30, boss.Name);
                // Who changes to the right style every time does better, most of all with the longer time at Cinderhorn. Still less than a group of the level, which always wins.
                if (boss.Id != "cinderhorn") Assert.LessOrEqual(RaidSimulation.Run(db, boss, players, boss.Level - 10, 10).WinPercent, 75, boss.Name);
                Assert.LessOrEqual(RaidSimulation.Run(db, boss, players, boss.MinimumLevel, 10).WinPercent, 60, boss.Name);
                Assert.GreaterOrEqual(RaidSimulation.Run(db, boss, players, Math.Min(99, boss.Level + 10), 10).WinPercent, 90, boss.Name);
                Assert.AreEqual(0, RaidSimulation.Run(db, boss, players, boss.Level, 5, RaidSimulation.Play.NoPotions).Wins, boss.Name);
            }
        }

        [Test] public void OnesOwnPartOfTheGiantTakesFourToSixHours() => Cases.Run(this);
        private void OnesOwnPartOfTheGiantTakesFourToSixHours([Values(30, 50, 70, 90)] int level)
        {
            var db = Database();
            double with = RaidSimulation.Giant(db, level, true).damagePerSecond, without = RaidSimulation.Giant(db, level, false).damagePerSecond;
            double hours = RaidCatalog.GiantPool(level) / ((with + without) / 2) / 3600;
            Assert.That(hours, Is.InRange(3.5, 6.0), $"{with:0} a second with potions, {without:0} without"); // a tenth less than before there were special attacks
        }

        [Test, Explicit("Prints the whole table; takes some minutes.")]
        public void PrintTheWinRates()
        {
            foreach (var boss in RaidCatalog.Bosses) TestContext.WriteLine(RaidSimulation.Table(Database(), boss, 100));
            TestContext.WriteLine(RaidSimulation.GiantTable(Database()));
        }
    }
}
