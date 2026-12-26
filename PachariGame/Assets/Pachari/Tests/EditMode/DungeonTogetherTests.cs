using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine.UIElements;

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

        [Test] public void AGroupHasItAsHardWhateverItsSize() => Cases.Run(this);
        [Case("hobgoblin_camp")]
        [Case("sunken_mine")]
        [Case("ashen_sanctum")]
        [Case("tidal_court")]
        [Case("clockwork_cellar")]
        [Case("spiritwood_hollow")]
        [Case("frostbound_crypt")]
        [Case("buried_sun")]
        [Case("void_citadel")]
        [Case("starfall_raid")]
        private void AGroupHasItAsHardWhateverItsSize(string id)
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

        [Test]
        public void TheLastDungeonIsNoHarderInAGroupAndTakesNoLonger()
        {
            var db = Database();
            var dungeon = DungeonSimulation.Boss(db, "hollow_throne");
            UnityEngine.Random.InitState(1); // the fight alone rolls with this one
            var alone = DungeonSimulation.Alone(db, dungeon, 99, 60);
            Assert.AreEqual(100, alone.WinPercent, alone.ToString());
            Assert.Greater(alone.PotionsEach, 14, "with a good stock of potions"); // 18, it was 23 before the shields of December 26, 2026
            Assert.AreEqual(0, DungeonSimulation.Alone(db, dungeon, 99, 10, potions: false).Wins, "never without potions");
            foreach (int players in new[] { 2, 4 })
            {
                var group = DungeonSimulation.Group(db, dungeon, players, 99, 60);
                Assert.AreEqual(100, group.WinPercent, $"{players} players: {group} | alone: {alone}");
                Assert.LessOrEqual(group.WinMinutes / group.Wins, alone.WinMinutes / alone.Wins * 1.1, $"{players} players: {group} | alone: {alone}");
            }
        }

        /// <summary>The card tells each class how many potions to bring. That has to be enough for a group of one class too, which can not change any more.</summary>
        [Test]
        public void TheCardOfADungeonNamesEnoughPotionsForEveryClass()
        {
            var db = Database();
            foreach (string id in new[] { "sunken_mine", "hollow_throne" })
            {
                var dungeon = DungeonSimulation.Boss(db, id);
                foreach (string style in RaidFighter.Styles)
                {
                    var one = RaidSimulation.Crafted(db, dungeon.Level, 1);
                    RightType.PrepareAs(one.Combat, dungeon, style, dungeon.Level);
                    var need = one.Combat.NeedOf(dungeon.Dungeon, style);
                    Assert.IsTrue(need.CanFinish, $"{id}, {style}");
                    var group = DungeonSimulation.Group(db, dungeon, 2, dungeon.Level, 20, only: style);
                    Assert.AreEqual(100, group.WinPercent, $"{id}, {style}");
                    Assert.LessOrEqual(group.PotionsEach, need.Potions, $"{id}, {style}");
                    Assert.IsTrue(one.Raids.UseStyle(style));
                    var view = new RaidView(db);
                    view.Bind(one);
                    view.Visible = true;
                    view.ShowPage(true);
                    one.Raids.ChooseDungeon(dungeon.Id);
                    view.Refresh();
                    StringAssert.Contains($"Bring {need.Potions:N0} to be safe.", string.Join("\n", view.Element.Query<Label>().ToList().Select(l => l.text)), $"{id}, {style}");
                }
            }
        }

        /// <summary>Archers and mages are squishier than knights, but no class is shut out of the last dungeon.</summary>
        [Test] public void EveryClassCanClearTheLastDungeonAloneInTheBestCraftedGear() => Cases.Run(this);
        private void EveryClassCanClearTheLastDungeonAloneInTheBestCraftedGear([Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "hollow_throne");
            UnityEngine.Random.InitState(3);
            int wins = 0;
            for (int i = 0; i < 10; i++)
            {
                var session = RaidSimulation.Crafted(db, 99);
                DungeonSimulation.Open(session, dungeon.Id);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                for (double t = 0; session.Combat.IsActive && t < 3600; t += .5) session.Combat.Tick(.5f);
                if (session.Combat.DefeatedCount(dungeon.Id) > 0) wins++;
            }
            Assert.AreEqual(10, wins, style);
        }

        [Test]
        public void WhenSomeoneFallsTheOthersDoTheirPartToo()
        {
            Assert.AreEqual(1, RaidCatalog.DungeonPush(4, 4));
            Assert.AreEqual(2, RaidCatalog.DungeonPush(4, 2));
            Assert.AreEqual(4, RaidCatalog.DungeonPush(4, 1));
            var dungeon = DungeonSimulation.Boss(Database(), "hollow_throne");
            var battle = new RaidBattle(1, dungeon, new[] { (1ul, "A", 99, "melee", 1000.0), (2ul, "B", 99, "melee", 1000.0) }, new Random(1));
            battle.Tick(RaidBattle.CountdownSeconds + 1);
            void Say(ulong id, double damage, int health) =>
                battle.Hear(id, new RaidReport { fight = 1, stint = 1, damage = damage, health = health, maximum = 500 });
            Say(1, 100, 500);
            Assert.AreEqual(battle.MaximumHealth - 100, battle.Health, .001);
            Say(2, 0, 0);
            Say(1, 200, 500);
            Assert.AreEqual(battle.MaximumHealth - 300, battle.Health, .001, "the second hundred counts double");
        }

        [Test, Explicit("Prints the whole table; takes some minutes.")]
        public void PrintTheGroupSizes() => TestContext.WriteLine(DungeonSimulation.Table(Database(), 40));
    }
}
