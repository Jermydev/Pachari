using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>"Enough iron ore for 3 h 20 min": the maths behind the will-last line.</summary>
    public class WillLastTests
    {
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        private GameSession session;
        private SkillAction recipe;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Last", T0, database);
            recipe = database.Skills.SelectMany(s => s.Actions).First(a => a != null && a.Ingredients.Count == 1 && a.Ingredients[0].item != null && a.Ingredients[0].fishTier == 0 && a.Skill.Id == "smithing");
        }

        [Test]
        public void AGatheringActionNeedsNothingSoSaysNothing()
        {
            var chop = database.FindAction("woodcutting.pine");
            Assert.IsNull(WillLast.Line(session.Runner, chop));
        }

        [Test]
        public void NothingInTheBankSaysNothing()
        {
            Assert.IsNull(WillLast.Line(session.Runner, recipe));
        }

        [Test]
        public void TimeIsWholeRoundsTimesTheRoundLength()
        {
            var ingredient = recipe.Ingredients[0];
            session.Inventory.Add(ingredient.item.Id, ingredient.quantity * 10 + 1); // a leftover that is not enough for round 11
            var time = WillLast.Time(session.Runner, recipe, out string name);
            Assert.AreEqual(10 * session.Runner.DurationFor(recipe), time.Value.TotalSeconds, 0.01);
            Assert.AreEqual(ingredient.item.DisplayName.ToLowerInvariant(), name);
            StringAssert.StartsWith("Enough " + name + " for ", WillLast.Line(session.Runner, recipe));
        }

        [Test]
        public void ASpeedBonusShortensTheRoundSoMoreRoundsFitTheSameTime()
        {
            var ingredient = recipe.Ingredients[0];
            session.Inventory.Add(ingredient.item.Id, ingredient.quantity * 100);
            double plain = WillLast.Time(session.Runner, recipe, out _).Value.TotalSeconds;
            Assert.AreEqual(100 * recipe.Duration, plain, 0.01);
            Assert.IsTrue(session.SkillEvents.Start(recipe.Skill.Id, 600f));
            double fast = WillLast.Time(session.Runner, recipe, out _).Value.TotalSeconds;
            Assert.Less(fast, plain, "a speed surge makes the same materials last for less time");
        }

        [Test]
        public void TheRunningActionCountsWhatItHasAlreadyDone()
        {
            var ingredient = recipe.Ingredients[0];
            session.Inventory.Add(ingredient.item.Id, ingredient.quantity * 5);
            session.Skills.AddXp(recipe.Skill.Id, XpTable.XpForLevel(99));
            double idle = WillLast.Time(session.Runner, recipe, out _).Value.TotalSeconds;
            if (session.Runner.TryStart(recipe))
            {
                session.Runner.Tick(recipe.Duration / 2.0);
                double running = WillLast.Time(session.Runner, recipe, out _).Value.TotalSeconds;
                Assert.Less(running, idle);
            }
        }

        [Test] public void TimesReadInPlainWords() => Cases.Run(this);
        [Case(30, "30 s")]
        [Case(45 * 60, "45 min")]
        [Case(3 * 3600 + 20 * 60, "3 h 20 min")]
        [Case(2 * 3600, "2 h")]
        [Case(28 * 3600, "1 d 4 h")]
        private void TimesReadInPlainWords(int seconds, string expected) =>
            Assert.AreEqual(expected, WillLast.Format(TimeSpan.FromSeconds(seconds)));
    }
}
