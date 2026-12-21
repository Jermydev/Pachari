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
        private const int Fights = 20, CardFights = 40;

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

        /// <summary>The hunts between the bosses go on for hours: with the goods that are asked up to then, and beside them, every style can hold out.</summary>
        [Test]
        public void EveryHuntOfTheStoryCanBeHeldInEveryStyle([Values("melee", "ranged", "magic")] string style)
        {
            var weak = new List<string>();
            foreach (var quest in story.Where(q => q.TargetEnemyId != null))
            {
                var enemy = database.CombatAreas.SelectMany(a => a.Enemies).FirstOrDefault(e => e.Id == quest.TargetEnemyId);
                if (enemy == null) continue;
                var fighter = new StoryFighter(database, story, quest, style, true);
                var combat = fighter.Ready().Combat;
                if (!combat.IsStrongEnough(fighter.Potion, enemy, style)) weak.Add($"stop {quest.Stop} {enemy.Id}: {combat.FallsPerHour(fighter.Potion, enemy, style):0.##} falls an hour, crushed {combat.CanBeCrushed(enemy, style)}, {string.Join(" ", fighter.Worn)}");
            }
            Assert.IsEmpty(weak, string.Join("\n", weak));
        }

        /// <summary>Act 9 has no boss of its own but the tower: its story floor, with the potions that were handed out at the foot of it.</summary>
        [Test]
        public void TheFloorOfTheStoryIsReachedWithThePotionsFromTheFootOfTheTower([Values("melee", "ranged", "magic")] string style)
        {
            var quest = story.Single(q => q.Parts.Any(p => p.Kind == QuestPartKind.TowerFloor));
            var gifts = story.Where(q => q.Stop == quest.Stop - 1).SelectMany(q => q.ItemRewards).ToList();
            var fighter = new StoryFighter(database, story, quest, style) { Potion = database.FindItem(gifts[0].ItemIds[0]) };
            long given = gifts.Where(r => r.ItemIds[0] == fighter.Potion.Id).Sum(r => r.Quantity);
            for (int luck = 0; luck < Fights; luck++)
            {
                var session = fighter.Ready(given);
                var tower = new EndlessTower(session, database, _ => { }, new System.Random(luck));
                tower.UseStyle(style);
                Assert.IsTrue(tower.Enter(), tower.WhyNot());
                for (double t = 0; tower.IsRunning && tower.BestFloor < quest.Goal && t < 7200; t += .25) tower.Tick(.25f);
                Assert.GreaterOrEqual(tower.BestFloor, quest.Goal, $"{style}, climb {luck}: {string.Join(" ", fighter.Worn)}, {session.Inventory.Count(fighter.Potion.Id)} of {given} potions left");
            }
        }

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
