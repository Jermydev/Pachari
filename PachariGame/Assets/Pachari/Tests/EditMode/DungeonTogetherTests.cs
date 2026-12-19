using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>How hard the dungeons are for a group, played out with real gear (DungeonSimulation).</summary>
    public class DungeonTogetherTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void EveryDungeonWorksForTheRaidEngine()
        {
            var db = Database();
            var raids = GameSession.CreateNew(0, "Any", DateTime.UtcNow, db).Raids;
            Assert.AreEqual(db.Dungeons.Count, raids.Dungeons.Count);
            foreach (var dungeon in raids.Dungeons)
            {
                Assert.AreSame(dungeon, raids.FindBoss(dungeon.Id));
                Assert.IsTrue(dungeon.IsDungeon && !dungeon.IsGiant);
                Assert.AreEqual(dungeon.Dungeon.RecommendedLevel, dungeon.Level);
                Assert.AreEqual(0, dungeon.PhaseAt(1));
                Assert.AreEqual(dungeon.Phases - 1, dungeon.PhaseAt(0));
                for (int i = 1; i < dungeon.Phases; i++)
                {
                    double left = 1 - dungeon.HealthOfWaves(i) / dungeon.HealthPerPlayer;
                    Assert.AreEqual(i - 1, dungeon.PhaseAt(left + 1e-4), $"{dungeon.Name} wave {i}");
                    Assert.AreEqual(i, dungeon.PhaseAt(left), $"{dungeon.Name} wave {i + 1}");
                }
                Assert.AreEqual(1, RaidCatalog.BlowStrength(dungeon, RaidTemper.Steady, 600), "no rage");
            }
        }

        [TestCase("hobgoblin_camp")]
        [TestCase("sunken_mine")]
        [TestCase("ashen_sanctum")]
        [TestCase("tidal_court")]
        [TestCase("spiritwood_hollow")]
        [TestCase("void_citadel")]
        [TestCase("starfall_raid")]
        public void AGroupHasItAsHardWhateverItsSize(string id)
        {
            var db = Database();
            var dungeon = DungeonSimulation.Boss(db, id);
            int level = Math.Min(99, dungeon.Level + 2);
            var groups = new[] { 2, 3, 4 }.Select(n => DungeonSimulation.Group(db, dungeon, n, level, 20)).ToList();
            string said = string.Join(" | ", groups);
            Assert.LessOrEqual(groups.Max(g => g.WinPercent) - groups.Min(g => g.WinPercent), 15, said);
            Assert.LessOrEqual(groups.Max(g => g.Minutes) - groups.Min(g => g.Minutes), groups.Max(g => g.Minutes) * .15, said);
        }

        [TestCase("ashen_sanctum")]
        [TestCase("void_citadel")]
        public void AGroupIsNotFasterThanOnePlayer(string id)
        {
            // Everyone gets what a player alone gets, so a quicker group would earn more only for being a group.
            var db = Database();
            var dungeon = DungeonSimulation.Boss(db, id);
            double alone = DungeonSimulation.Alone(db, dungeon, dungeon.Level + 5, 5).Minutes;
            foreach (int players in new[] { 2, 4 })
                Assert.That(DungeonSimulation.Group(db, dungeon, players, dungeon.Level + 5, 5).Minutes / alone, Is.InRange(.88, 1.15), $"{players} players");
        }

        [Test, Explicit("Prints the whole table; takes some minutes.")]
        public void PrintTheGroupSizes() => TestContext.WriteLine(DungeonSimulation.Table(Database(), 40));
    }
}
