using System;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>How far each level gets in the Endless Tower and what it pays, played out with real gear (TowerSimulation).</summary>
    public class TowerBalanceTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [TestCase(60, false, 7, 14)]
        [TestCase(90, false, 30, 40)]
        [TestCase(99, true, 45, 58)] // 56 on average since mages hit a little harder
        public void EachLevelGetsAboutThisFar(int level, bool bestGear, int from, int to)
        {
            var climbs = TowerSimulation.Run(Database(), level, 12, bestGear);
            Assert.That(climbs.Floors, Is.InRange(from, to), $"from {climbs.Lowest} to {climbs.Highest}");
        }

        [Test]
        public void ItPaysALittleLessThanTheBestArea([Values(60, 75, 90, 99)] int level)
        {
            var db = Database();
            var climbs = TowerSimulation.Run(db, level, 6);
            var area = TowerSimulation.BestArea(db, level);
            Assert.That(climbs.XpPerHour / area.xpPerHour, Is.InRange(.6, .95), $"XP, against {area.enemy}");
            Assert.That(climbs.GoldPerHour / area.goldPerHour, Is.InRange(.5, .95), $"gold, against {area.enemy}");
        }

        [Test, Explicit("Prints the whole table; takes a while.")]
        public void PrintHowFarEachLevelGets() => TestContext.WriteLine(TowerSimulation.Table(Database(), 30));
    }
}
