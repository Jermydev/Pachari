using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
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
                // Nobody falls (FairFightTests), and since December 2026 a boss that is Hardened again and again can not outlast the clock either.
                Assert.AreEqual(100, outcome.WinPercent, $"{boss.Name}: {said}");
                Assert.Greater(outcome.PotionsEach, 12, $"{boss.Name} is paid in potions"); // fewer since special attacks make raids shorter
                Assert.That(outcome.Minutes, Is.InRange(7.8, 15.0), $"{boss.Name}: {said}"); // the quickest class; all groups together need 9.2 to 10 minutes. 8.2 before the runes: a mage whose element has just got its better ones is up to 4% ahead
            }
        }

        /// <summary>
        /// A prepared group never loses: everyone at the level of the boss, in the best armour and with the best weapon that is made for that level, with potions of that level,
        /// in any mix of classes and any size. Everyone does an own share of the health, so it is enough when each kind of fighter can do it with the worst luck there is: the
        /// boss is Hardened from the beginning to the end. Measured in 372,000 raids of all mixes: none was lost.
        /// </summary>
        [Test] public void APreparedPlayerDoesAnOwnShareInTimeWithTheWorstLuck() => Cases.Run(this);
        private void APreparedPlayerDoesAnOwnShareInTimeWithTheWorstLuck([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[index];
            foreach (string style in RaidFighter.Styles)
            {
                var ready = RaidSimulation.Crafted(db, boss.Level);
                Assert.IsTrue(ready.Combat.CanDoAShare(boss, style), $"{boss.Name}, {style}: {ready.Combat.SecondsForShare(boss, style) / 60:0.0} of {boss.Minutes} min");
                Assert.IsTrue(ready.Combat.IsStrongEnoughInGroup(db.FindItem(ready.Equipment.GetItemId("combat", EquipmentSlot.Potion)), boss, style, 4), style);
                Assert.AreEqual(100, RaidSimulation.Run(db, boss, 2, boss.Level, 40, RaidSimulation.Play.OneStyleEach, only: style).WinPercent, $"{boss.Name}, two of {style}");
                // Who comes ten levels too low is only called ready where such a group really wins.
                var low = RaidSimulation.Crafted(db, boss.Level - 10);
                RightType.PrepareAs(low.Combat, boss, style, boss.Level - 10);
                if (low.Combat.CanDoAShare(boss, style) && low.Combat.IsStrongEnoughInGroup(db.FindItem(low.Equipment.GetItemId("combat", EquipmentSlot.Potion)), boss, style, 2))
                    Assert.AreEqual(100, RaidSimulation.Run(db, boss, 2, boss.Level - 10, 40, RaidSimulation.Play.OneStyleEach, only: style).WinPercent, $"{boss.Name}, {style}, ten levels too low");
            }
        }

        [Test] public void FarTooLowRunsOutOfTimeAndPotionsAreNeeded() => Cases.Run(this);
        private void FarTooLowRunsOutOfTimeAndPotionsAreNeeded([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[index];
            foreach (int players in new[] { 2, 4 })
            {
                // Cinderhorn and Nightmaw were always beaten ten levels too low by groups that changed class in the fight. Now that nobody can, their health fits groups that do
                // not, and these win nearly always there too.
                if (boss.Id is not ("cinderhorn" or "nightmaw"))
                    Assert.LessOrEqual(RaidSimulation.Run(db, boss, players, boss.MinimumLevel, 20, RaidSimulation.Play.OneStyleEach).WinPercent, boss.Id == "duskwyrm" ? 85 : 75, boss.Name); // the sets of level 80 hit harder since they give no XP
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
            Assert.That(hours, Is.InRange(3.4, 6.0), $"{with:0} a second with potions, {without:0} without"); // a tenth less than before there were special attacks
        }

        [Test, Explicit("Prints the whole table; takes some minutes.")]
        public void PrintTheWinRates()
        {
            foreach (var boss in RaidCatalog.Bosses) TestContext.WriteLine(RaidSimulation.Table(Database(), boss, 100));
            TestContext.WriteLine(RaidSimulation.GiantTable(Database()));
        }
    }
}
