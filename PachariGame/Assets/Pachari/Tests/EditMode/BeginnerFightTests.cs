using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// A new player who does what the beginner tips say wins the first fight, as a knight, an archer and a mage. Played with the
    /// game's own fight, crafting and gathering, from the starter kit: nothing is given.
    /// </summary>
    public class BeginnerFightTests
    {
        private const float Frame = .1f;
        private SkillDatabase database;

        [SetUp]
        public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New() => GameSession.CreateNew(0, "First", DateTime.UtcNow, database);
        private static string WeaponOf(GameSession session, string style) => session.Equipment.GetItemId(style, EquipmentSlot.Tool);

        private static double Work(GameSession session, SkillAction action, Func<bool> done)
        {
            Assert.IsTrue(session.Runner.TryStart(action), action.Id);
            double seconds = 0;
            for (; !done() && seconds < 600; seconds += Frame) session.Runner.Tick(Frame);
            Assert.IsTrue(done(), action.Id);
            session.Runner.Stop();
            return seconds;
        }

        /// <summary>Follows the box on the combat page that the weapon tip points at, until a weapon is worn. The seconds it took.</summary>
        private double GetWeapon(GameSession session, string style)
        {
            double seconds = 0;
            for (int guard = 0; string.IsNullOrEmpty(WeaponOf(session, style)) && guard < 20; guard++)
            {
                var piece = GearPath.Next(GearPath.For(session, database, style));
                Assert.AreEqual(EquipmentSlot.Tool, piece.Slot, $"{style}: the box says weapon first");
                if (piece.Step == GearStep.Wear) Assert.IsTrue(session.Combat.TryEquipItem(style, piece.Slot, piece.Next), piece.Next.Id);
                else if (piece.Step == GearStep.Make) seconds += Work(session, piece.Recipe, () => session.Inventory.Count(piece.Next.Id) > 0);
                else
                {
                    Assert.AreEqual(GearStep.Materials, piece.Step, $"{style}: no training is needed for the first weapon");
                    var place = ItemPlaces.Find(session, database, piece.Missing.Id);
                    Assert.IsTrue(place.Open && place.Link.Group == SearchGroup.Recipes, $"{piece.Missing.Id} is gathered: {place.Text}");
                    int needed = piece.Recipe.Ingredients.Single(i => i.item == piece.Missing).quantity;
                    seconds += Work(session, database.FindAction(place.Link.Id), () => session.Inventory.Count(piece.Missing.Id) >= needed);
                }
            }
            Assert.IsNotEmpty(WeaponOf(session, style) ?? "", style);
            return seconds;
        }

        /// <summary>Fights the enemy the tip names. How long it went well (at most so many seconds), the wins and the potions drunk.</summary>
        private (double seconds, int wins, long potions) Fight(GameSession session, string style, int luck, double most)
        {
            UnityEngine.Random.InitState(1000 + luck);
            var area = database.CombatAreas.Single(a => a.Id == BeginnerGuide.FirstAreaId);
            long potions = session.Inventory.Count(GameSession.StarterPotionId);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.Single(e => e.Id == BeginnerGuide.FirstEnemyId), style), session.Combat.LastMessage);
            double seconds = 0;
            for (; session.Combat.IsActive && seconds < most; seconds += Frame) session.Combat.Tick(Frame);
            return (seconds, (int)session.Combat.DefeatedCount(BeginnerGuide.FirstEnemyId), potions - session.Inventory.Count(GameSession.StarterPotionId));
        }

        [Test] public void WhoFollowsTheTipsHoldsTheFirstFightForHours() => Cases.Run(this);
        private void WhoFollowsTheTipsHoldsTheFirstFightForHours([Values("melee", "ranged", "magic")] string style)
        {
            for (int luck = 0; luck < 20; luck++)
            {
                var session = New();
                double made = GetWeapon(session, style);
                Assert.Less(made, 120, "the first weapon takes two minutes at most");
                var fight = Fight(session, style, luck, 3 * 3600);
                Assert.IsTrue(session.Combat.IsActive, $"{style} with {WeaponOf(session, style)} fell after {fight.seconds / 60:0} min and {fight.wins} wins (luck {luck})");
                Assert.Less(fight.potions, GameSession.StarterPotionCount / 2, $"{style}: most of the starter potions are left");
                Assert.GreaterOrEqual(session.Skills.GetLevel(style), 5, "and it was worth it");
            }
        }

        [Test]
        public void WithBareHandsTheSameFightCostsThePotionsAndSometimesTheFight()
        {
            // The reason for the order of the tips, and what the tip says. If this fails one day, bare hands are enough.
            const int tries = 60;
            var fights = Enumerable.Range(0, tries).Select(luck => Fight(New(), "melee", luck, 3600)).ToList();
            Assert.Greater(fights.Average(f => f.potions), GameSession.StarterPotionCount * .9, "potions");
            Assert.Greater(fights.Count(f => f.seconds < 3600 - Frame), tries / 20, "falls within the hour");
        }

        [Test]
        public void TheTipNamesTheOnlyEnemyThatIsOpen()
        {
            var session = New();
            var open = database.CombatAreas.Where(a => session.Combat.CanEnter(a.RequiredLevel, "melee") && session.Combat.Gate(a.Id).Length == 0)
                .SelectMany(a => a.Enemies.Where(e => session.Combat.CanEnter(e.Level, "melee")).Select(e => (a.Id, e.Id, e.DisplayName))).Single();
            Assert.AreEqual((BeginnerGuide.FirstAreaId, BeginnerGuide.FirstEnemyId), (open.Item1, open.Item2));
            StringAssert.Contains(open.DisplayName, BeginnerGuide.Tips.Single(t => t.Id == "fight").Text);
        }
    }
}
