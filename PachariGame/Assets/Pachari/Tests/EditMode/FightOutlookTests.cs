using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The number in the bar at the bottom during a fight: per hour at the pace of now, and never until a fall.</summary>
    public class FightOutlookTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private string Line(GameSession session) => FightOutlook.Line(session.Combat, database, n => n.ToString("0"));

        private void Fight(GameSession session, string style)
        {
            var area = database.CombatAreas.Single(a => a.Id == BeginnerGuide.FirstAreaId);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.Single(e => e.Id == BeginnerGuide.FirstEnemyId), style), session.Combat.LastMessage);
        }

        [Test]
        public void WhoFallsInAMomentIsOnlyToldThatItIsTooStrong()
        {
            var session = GameSession.CreateNew(0, "Bare", DateTime.UtcNow, database);
            Assert.AreEqual("", Line(session), "no fight, no line");
            foreach (string potion in database.HealingItems.Select(i => i.Id)) session.Inventory.Set(potion, 0);
            session.Combat.RestoreHealth(new Pachari.Save.SaveData { healthLost = .9, healthUtcTicks = DateTime.UtcNow.Ticks });
            Fight(session, "melee");
            Assert.Less(session.Combat.EstimatedSecondsToFall, 300);
            Assert.AreEqual("This enemy is too strong for you right now", Line(session));
            Assert.IsTrue(FightOutlook.IsLosing(session.Combat, database));
        }

        [Test]
        public void PotionsThatDoNotLastTheHourChangeNothingOnTheNumber()
        {
            var area = database.CombatAreas.OrderByDescending(a => a.RequiredLevel).First(a => a.RequiredLevel <= 60);
            string Said(int potions, out double lasts)
            {
                var session = RaidSimulation.Crafted(database, 60, potions);
                foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
                foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.Where(e => e.Level <= 60).OrderByDescending(e => e.Level).First(), "melee"), session.Combat.LastMessage);
                lasts = session.Combat.EstimatedSecondsToFall;
                return Line(session);
            }
            string many = Said(1000000, out double enough), few = Said(8, out double tooFew);
            Assert.Greater(enough, 3600);
            Assert.Less(tooFew, 3600);
            Assert.AreEqual(many, few);
            StringAssert.IsMatch(@"^\d+ Knight XP / hr$", few);
        }

        [Test]
        public void AFightThatLastsSaysTheHourlyNumber()
        {
            var session = RaidSimulation.Crafted(database, 20, 1000);
            Fight(session, "melee");
            Assert.AreEqual($"{session.Combat.EstimatedXpPerHour("melee"):0} Knight XP / hr", Line(session));
            Assert.IsFalse(FightOutlook.IsLosing(session.Combat, database));
        }

        [Test]
        public void ADungeonSaysWhatOneRunGivesAsLongAsThePlayerGetsThrough()
        {
            var dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).First();
            var strong = RaidSimulation.Crafted(database, 40, 100000);
            DungeonSimulation.Open(strong, dungeon.Id);
            Assert.IsTrue(strong.Combat.StartDungeon(dungeon, "melee"), strong.Combat.LastMessage);
            string line = Line(strong);
            StringAssert.IsMatch(@"^About \d+ Knight XP for the whole dungeon$", line);
            double said = double.Parse(new string(line.Where(char.IsDigit).ToArray()));

            long before = strong.Skills.GetXp("melee");
            for (int i = 0; i < 4 * 7200 && strong.Combat.IsActive; i++) strong.Combat.Tick(.25f);
            Assert.AreEqual(1, strong.Combat.DefeatedCount(dungeon.Id), "the run is won");
            Assert.That(strong.Skills.GetXp("melee") - before, Is.EqualTo(said).Within(said * .1), "and pays what the bar said");
        }
    }
}
