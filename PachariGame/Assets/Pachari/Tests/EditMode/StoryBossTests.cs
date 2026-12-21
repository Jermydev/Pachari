using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The story prepares every style for every one of its bosses: with the levels, the armour and the potions it asked for before him nobody
    /// falls. And what the card of his dungeon says is true.
    /// </summary>
    public class StoryBossTests
    {
        public static readonly string[] Bosses = { "hobgoblin_chief", "geode_warden", "kiln_king", "drowned_crown", "clock_king", "antler_saint", "winter_king", "eclipse_queen", "sun_queen", "astral_hydra", "hollow_sovereign" };
        private const int Fights = 20, CardFights = 60;

        private SkillDatabase database;
        private IReadOnlyList<QuestDefinition> story;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            story = StoryQuests.Build();
        }

        private StoryFighter Fighter(string boss, string style) => new(database, story, story.Single(q => q.TargetEnemyId == boss), style);

        [Test]
        public void EveryBossOfTheStoryIsInTheList() =>
            CollectionAssert.AreEqual(StoryFighter.Bosses(database, story).Select(q => q.TargetEnemyId), Bosses);

        // Three ways to be ready: with what the story asked for, a potion weaker, and with armour from two sets before.
        private IEnumerable<StoryFighter> Fighters(string boss, string style)
        {
            yield return Fighter(boss, style);
            var potions = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToList();
            var weaker = Fighter(boss, style);
            weaker.Potion = potions[System.Math.Max(0, potions.IndexOf(weaker.Potion) - 1)];
            yield return weaker;
            string craft = style == "melee" ? "smithing" : style == "ranged" ? "leatherworking" : "weaving";
            var older = Fighter(boss, style);
            older.Asked[craft] = System.Math.Max(1, older.Asked[craft] - 8);
            yield return older;
        }

        /// <summary>The card once said "you are safe" to an archer who fell in one of twenty runs, and to a knight who fell in one of three.</summary>
        [Test]
        public void WhatTheCardSaysIsTrue([Values("melee", "ranged", "magic")] string style)
        {
            int warned = 0, fallsOfWarned = 0;
            foreach (string boss in Bosses)
                foreach (var fighter in Fighters(boss, style))
                {
                    var (text, isReady) = fighter.Ready().Combat.WhatToBring(fighter.Dungeon, style);
                    int fell = Enumerable.Range(20_000, CardFights).Count(luck => !fighter.Fight(luck).won);
                    if (isReady) Assert.AreEqual(0, fell, $"{boss} {style}, {fighter.Potion.Id}, {string.Join(" ", fighter.Worn)}: {text}");
                    else { warned++; if (fell > 0) fallsOfWarned++; }
                }
            Assert.Greater(warned, 3, "some of them have to be warned");
            Assert.Greater(fallsOfWarned, warned * .7, $"{fallsOfWarned} of {warned} warnings were seen to come true");
        }

        [Test]
        public void WhoDidWhatTheStoryAskedNeverFalls([ValueSource(nameof(Bosses))] string boss, [Values("melee", "ranged", "magic")] string style)
        {
            string line = Fighter(boss, style).Line(Fights);
            TestContext.WriteLine(line);
            StringAssert.Contains($"fell 0 of {Fights}", line);
            StringAssert.Contains("SAFE", line);
        }
    }
}
