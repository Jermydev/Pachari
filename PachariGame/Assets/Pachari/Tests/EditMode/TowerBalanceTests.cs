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

        [Test] public void EachLevelGetsAboutThisFar() => Cases.Run(this);
        [Case(60, false, 7, 14)]
        [Case(90, false, 30, 42)] // 40 on average since every element comes equally often
        [Case(99, true, 45, 58)] // 56 on average since mages hit a little harder
        private void EachLevelGetsAboutThisFar(int level, bool bestGear, int from, int to)
        {
            var climbs = TowerSimulation.Run(Database(), level, 12, bestGear);
            Assert.That(climbs.Floors, Is.InRange(from, to), $"from {climbs.Lowest} to {climbs.Highest}");
        }

        [Test] public void ItPaysALittleLessThanTheBestArea() => Cases.Run(this);
        private void ItPaysALittleLessThanTheBestArea([Values(60, 63, 75, 90, 99)] int level)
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
