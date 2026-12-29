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

        private StoryFighter Fighter(string boss, string style, Stance stance = Stance.Attack) => new(database, story, story.Single(q => q.TargetEnemyId == boss), style, false, stance);

        [Test]
        public void EveryBossOfTheStoryIsInTheList() =>
            CollectionAssert.AreEqual(StoryFighter.Bosses(database, story).Select(q => q.TargetEnemyId), Bosses);

        /// <summary>The hunts between the bosses go on for hours: with the goods that are asked up to then, and beside them, every style can hold out, also a knight without a shield.</summary>
        [Test] public void EveryHuntOfTheStoryCanBeHeldInEveryStyle() => Cases.Run(this);
        private void EveryHuntOfTheStoryCanBeHeldInEveryStyle([Values("melee", "greatsword", "spear", "ranged", "magic")] string style, [Values] Stance stance)
        {
            bool spear = style == "spear", bothHands = spear || style == "greatsword";
            if (bothHands) style = "melee";
            var weak = new List<string>();
            foreach (var quest in story.Where(q => q.TargetEnemyId != null))
            {
                var enemy = database.CombatAreas.SelectMany(a => a.Enemies).FirstOrDefault(e => e.Id == quest.TargetEnemyId);
                if (enemy == null) continue;
                var fighter = new StoryFighter(database, story, quest, style, true, stance) { BothHands = bothHands, Spear = spear };
                var combat = fighter.Ready().Combat;
                if (!combat.IsStrongEnough(fighter.Potion, enemy, style)) weak.Add($"stop {quest.Stop} {enemy.Id}: {combat.FallsPerHour(fighter.Potion, enemy, style):0.##} falls an hour, crushed {combat.CanBeCrushed(enemy, style)}, {string.Join(" ", fighter.Worn)}");
            }
            Assert.IsEmpty(weak, string.Join("\n", weak));
        }

        [Test] public void AWeaponForBothHandsBeatsEveryBossOfTheStory() => Cases.Run(this);
        private void AWeaponForBothHandsBeatsEveryBossOfTheStory([ValueSource(nameof(Bosses))] string boss, [Values] Stance stance, [Values(false, true)] bool spear)
        {
            var fighter = Fighter(boss, "melee", stance);
            fighter.BothHands = true;
            fighter.Spear = spear;
            string line = fighter.Line(Fights);
            // The goods of the story are reckoned for a shield. Where they are too weak without one, the card says so, and the next potion is enough.
            if (!line.Contains("SAFE"))
            {
                Assert.IsTrue(boss == "drowned_crown" || (spear || EnemiesDodge.IsOn) && boss == "kiln_king", $"only there, and with a spear on the way to Karn, where most want a blade: {line}");
                fighter.Potion = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion") && i.HealingAmount > fighter.Potion.HealingAmount).OrderBy(i => i.HealingAmount).First();
                line = fighter.Line(Fights);
            }
            TestContext.WriteLine(line);
            StringAssert.Contains($"fell 0 of {Fights}", line);
            StringAssert.Contains("SAFE", line);
        }

        /// <summary>
        /// A knight without a shield and with the least gear of the story can fall to Karn and to the Drowned Crown. Then the card warns before the fight and
        /// names a potion that is strong enough, and with that one nobody falls.
        /// </summary>
        [Test] public void WhoCanFallWithoutAShieldIsWarnedAndThePotionThatIsNamedIsEnough() => Cases.Run(this);
        private void WhoCanFallWithoutAShieldIsWarnedAndThePotionThatIsNamedIsEnough([Values("kiln_king", "drowned_crown")] string boss, [Values] Stance stance, [Values(false, true)] bool spear)
        {
            const int fights = 120;
            var fighter = Fighter(boss, "melee", stance);
            (fighter.BothHands, fighter.Spear) = (true, spear);
            int Falls() => Enumerable.Range(40_000, fights).Count(luck => !fighter.Fight(luck).won);
            var (text, isReady) = fighter.Ready().Combat.WhatToBring(fighter.Dungeon, "melee");
            if (isReady) { Assert.AreEqual(0, Falls(), text); return; }
            StringAssert.Contains("you can fall at any time", text);
            fighter.Potion = database.HealingItems.SingleOrDefault(i => text.Contains($" {i.DisplayName}s are strong enough"));
            Assert.IsNotNull(fighter.Potion, text);
            Assert.AreEqual(0, Falls(), $"with {fighter.Potion.Id}, as it said: {text}");
            Assert.IsTrue(fighter.Ready().Combat.WhatToBring(fighter.Dungeon, "melee").isReady);
        }

        /// <summary>Act 9 has no boss of its own but the tower: its story floor, with a good stock of the potion that the story led to.</summary>
        [Test] public void TheFloorOfTheStoryIsReachedWithEnoughPotions() => Cases.Run(this);
        private void TheFloorOfTheStoryIsReachedWithEnoughPotions([Values("melee", "ranged", "magic")] string style, [Values] Stance stance)
        {
            const long stock = 200;
            var quest = story.Single(q => q.Parts.Any(p => p.Kind == QuestPartKind.TowerFloor));
            var fighter = new StoryFighter(database, story, quest, style, false, stance);
            for (int luck = 0; luck < Fights; luck++)
            {
                var session = fighter.Ready(stock);
                var tower = new EndlessTower(session, database, _ => { }, new System.Random(luck));
                tower.UseStyle(style);
                Assert.IsTrue(tower.Enter(), tower.WhyNot());
                for (double t = 0; tower.IsRunning && tower.BestFloor < quest.Goal && t < 7200; t += .25) tower.Tick(.25f);
                Assert.GreaterOrEqual(tower.BestFloor, quest.Goal, $"{style}, climb {luck}: {string.Join(" ", fighter.Worn)}, {session.Inventory.Count(fighter.Potion.Id)} of {stock} {fighter.Potion.Id} left");
            }
        }

        // Two ways not to be ready: a potion weaker, and armour from two sets before. With what the story asked for, WhoDidWhatTheStoryAskedNeverFalls plays.
        private IEnumerable<StoryFighter> Fighters(string boss, string style)
        {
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
        [Test] public void WhatTheCardSaysIsTrue() => Cases.Run(this);
        private void WhatTheCardSaysIsTrue([Values("melee", "ranged", "magic")] string style)
        {
            int warned = 0, fallsOfWarned = 0;
            foreach (string boss in Bosses)
                foreach (var fighter in Fighters(boss, style))
                {
                    var (text, isReady) = fighter.Ready().Combat.WhatToBring(fighter.Dungeon, style);
                    bool fell = Enumerable.Range(20_000, CardFights).Any(luck => !fighter.Fight(luck).won); // the first fall answers it
                    if (isReady) Assert.IsFalse(fell, $"{boss} {style}, {fighter.Potion.Id}, {string.Join(" ", fighter.Worn)}: {text}");
                    else { warned++; if (fell) fallsOfWarned++; }
                }
            Assert.Greater(warned, 3, "some of them have to be warned");
            Assert.Greater(fallsOfWarned, warned * .7, $"{fallsOfWarned} of {warned} warnings were seen to come true");
        }

        [Test] public void WhoDidWhatTheStoryAskedNeverFalls() => Cases.Run(this);
        private void WhoDidWhatTheStoryAskedNeverFalls([ValueSource(nameof(Bosses))] string boss, [Values("melee", "ranged", "magic")] string style, [Values] Stance stance)
        {
            string line = Fighter(boss, style, stance).Line(Fights);
            TestContext.WriteLine(line);
            StringAssert.Contains($"fell 0 of {Fights}", line);
            StringAssert.Contains("SAFE", line);
        }
    }
}
