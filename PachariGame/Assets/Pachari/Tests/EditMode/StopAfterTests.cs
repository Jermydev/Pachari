using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>"Stop after" an amount or at a level: exact with the game open and while away.</summary>
    public class StopAfterTests
    {
        private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New(int level = 1)
        {
            var session = GameSession.CreateNew(0, "Stop", T0, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            return session;
        }
        private SkillAction First(string skill) => database.Get(skill).Actions.Where(a => a.Item != null && a.Ingredients.Count == 0).OrderBy(a => a.RequiredLevel).First();
        private SkillAction Recipe() => database.Get("smithing").Actions.Where(a => a.Category == "Smelting").OrderBy(a => a.RequiredLevel).First();

        private static void Live(GameSession session, double seconds, double frame = .25)
        {
            for (double t = 0; t < seconds && session.Runner.Current != null; t += frame) session.Runner.Tick(frame);
        }

        [Test]
        public void GatheringStopsExactlyAtTheAmountLiveAndAway()
        {
            foreach (bool away in new[] { false, true })
            {
                var session = New();
                var action = First("woodcutting");
                Assert.IsTrue(session.Runner.TryStart(action));
                Assert.IsTrue(session.WorkGoals.SetAmount(action.Id, "woodcutting", 137));
                WorkGoal reached = null;
                session.WorkGoals.Reached += g => reached = g;
                long before = session.Inventory.Count(action.Item.Id);
                OfflineReport report = null;
                if (away) report = session.ApplyOfflineProgress(T0, T0.AddHours(20)); else Live(session, 20 * 3600);
                Assert.IsNull(session.Runner.Current, $"away {away}");
                Assert.AreEqual(137, session.Inventory.Count(action.Item.Id) - before, $"away {away}");
                Assert.AreEqual(137, reached.done);
                Assert.IsEmpty(session.WorkGoals.All, "off again");
                if (!away) continue;
                Assert.AreEqual(OfflineStopReason.GoalReached, report.StopReason);
                Assert.AreEqual(137, report.Completions);
                Assert.AreEqual(137 * action.Duration, report.TimeActive.TotalSeconds, 1);
            }
        }

        [Test]
        public void DoubleItemsCountAndNoRoundIsTooMany()
        {
            for (int seed = 0; seed < 12; seed++)
            {
                var session = New(60);
                var action = First("mining");
                session.Runner.Random = new System.Random(seed);
                session.Runner.Luck = _ => new ActionLuck { DoublePercent = 40, AgainPercent = 30, BetterPercent = 10 };
                session.Runner.TryStart(action);
                session.WorkGoals.SetAmount(action.Id, "mining", 500);
                long made = 0, last = 0;
                var better = ActionRunner.NextBetter(action)?.Item.Id;
                session.Runner.ResourcesChanged += (_, _, deltas) =>
                {
                    last = made;
                    foreach (var d in deltas) if (d.Key == action.Item.Id || d.Key == better) made += d.Value.Gained;
                };
                session.ApplyOfflineProgress(T0, T0.AddHours(48));
                Assert.IsNull(session.Runner.Current);
                Assert.GreaterOrEqual(made, 500, $"seed {seed}");
                Assert.Less(last, 500, $"seed {seed}: the round before the last was not enough");
            }
        }

        [Test]
        public void CraftingStopsAtTheAmountAndKeepsTheRestOfTheMaterials()
        {
            var session = New(10);
            var recipe = Recipe();
            foreach (var ingredient in recipe.Ingredients) session.Inventory.Add(ingredient.item.Id, ingredient.quantity * 100);
            Assert.IsTrue(session.WorkGoals.SetAmount(recipe.Id, "smithing", 40), "before the work starts");
            Assert.IsTrue(session.Runner.TryStart(recipe));
            int missing = 0, reached = 0;
            session.Runner.MaterialsMissing += _ => missing++;
            session.WorkGoals.Reached += _ => reached++;
            session.Runner.Tick(48 * 3600);
            Assert.AreEqual(40, session.Inventory.Count(recipe.Item.Id));
            foreach (var ingredient in recipe.Ingredients) Assert.AreEqual(ingredient.quantity * 60, session.Inventory.Count(ingredient.item.Id));

            // Materials for exactly the amount: it is the goal that is told, not that something is missing.
            session.WorkGoals.SetAmount(recipe.Id, "smithing", 60);
            session.Runner.TryStart(recipe);
            session.Runner.Tick(48 * 3600);
            Assert.AreEqual((0, 2), (missing, reached));
        }

        [Test]
        public void ItStopsTheMomentTheLevelIsReached()
        {
            foreach (bool away in new[] { false, true })
            {
                var session = New();
                var action = First("mining");
                session.Runner.TryStart(action);
                Assert.IsFalse(session.WorkGoals.SetLevel(action.Id, "mining", 1), "that level is there already");
                Assert.IsTrue(session.WorkGoals.SetLevel(action.Id, "mining", 9));
                if (away) session.Runner.Tick(40 * 3600); else Live(session, 40 * 3600);
                Assert.IsNull(session.Runner.Current);
                Assert.AreEqual(9, session.Skills.GetLevel("mining"));
                Assert.Less(session.Skills.GetXp("mining") - XpTable.XpForLevel(9), session.Runner.ExperienceFor(action), $"away {away}: not a round more");
            }
        }

        [Test]
        public void FishCountAndJunkDoesNot()
        {
            var session = New(40);
            var cast = database.Get("fishing").Actions.Where(a => a.CatchesFromTool).OrderBy(a => a.RequiredLevel).First();
            var rod = database.AllItems.Where(i => i != null && i.IsFishingRod && i.ToolTier >= cast.RequiredToolTier).OrderBy(i => i.ToolTier).First();
            session.Inventory.Add(rod.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, session.Inventory, 40));
            Assert.IsTrue(session.Runner.TryStart(cast));
            var junk = session.Runner.CatchTableFor(cast).Where(c => c.junk && c.item != null).Select(c => c.item.Id).ToHashSet();
            session.WorkGoals.SetAmount(cast.Id, "fishing", 200);
            long fish = 0;
            session.Runner.ResourcesChanged += (_, _, deltas) => { foreach (var d in deltas) if (!junk.Contains(d.Key)) fish += d.Value.Gained; };
            session.Runner.Tick(48 * 3600);
            Assert.IsNull(session.Runner.Current);
            Assert.That(fish, Is.InRange(200, 201), "the last cast can bring in two");
        }

        [Test]
        public void AFightStopsAfterThatManyEnemiesLiveAndAway()
        {
            foreach (bool away in new[] { false, true })
            {
                var session = New(30);
                var area = database.CombatAreas.OrderBy(a => a.RequiredLevel).First();
                Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"), session.Combat.LastMessage);
                string id = WorkGoals.FightId(area.Enemies[0].Id);
                session.WorkGoals.SetAmount(id, "melee", 25);
                int kills = 0;
                session.Combat.EnemyDefeated += _ => kills++;
                if (away)
                {
                    var report = session.ApplyOfflineProgress(T0, T0.AddHours(10));
                    Assert.AreEqual(CombatAwayStop.GoalReached, report.Fight.Stop);
                    Assert.AreEqual(25, report.Fight.Goal.done);
                }
                else for (int i = 0; i < 400_000 && session.Combat.IsActive; i++) session.Combat.Tick(.1f);
                Assert.IsFalse(session.Combat.IsActive);
                Assert.AreEqual(25, kills);
                session.Combat.FightAgain();
                Assert.IsTrue(session.Combat.IsActive, "the same fight can go on");
            }
        }

        [Test]
        public void OtherWorkForgetsTheGoalAndStoppingByHandKeepsIt()
        {
            var session = New(20);
            var (wood, ore) = (First("woodcutting"), First("mining"));
            session.Runner.TryStart(wood);
            session.WorkGoals.SetAmount(wood.Id, "woodcutting", 50);
            session.Runner.Tick(wood.Duration * 3 + .1);
            session.Runner.Stop();
            session.Runner.TryStart(wood);
            Assert.AreEqual(3, session.WorkGoals.For(wood.Id).done, "goes on counting");
            session.Runner.TryStart(ore);
            Assert.IsNull(session.WorkGoals.For(wood.Id));
        }

        [Test]
        public void TheGoalIsSavedWithItsCount()
        {
            var session = New();
            var action = First("woodcutting");
            session.Runner.TryStart(action);
            session.WorkGoals.SetAmount(action.Id, "woodcutting", 50);
            session.Runner.Tick(action.Duration * 7 + .1);
            string first = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow).workGoals[0]);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(7, loaded.WorkGoals.For(action.Id).done);
            Assert.AreEqual(first, JsonUtility.ToJson(loaded.ToSaveData(DateTime.UtcNow).workGoals[0]));
            loaded.Runner.Tick(48 * 3600);
            Assert.AreEqual(50, loaded.Inventory.Count(action.Item.Id));

            var old = JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":12}");
            Assert.IsEmpty(GameSession.FromSave(0, old, database).WorkGoals.All);
        }

        [Test]
        public void TypedNumbersAreRead()
        {
            foreach (var (text, number) in new[] { ("250", 250L), ("1,000", 1000), (" 2.5k", 2500), ("2,5k", 2500), ("3 M", 3_000_000), ("1,500k", 1_500_000), ("0", 0), ("-5", 0), ("ten", 0), ("", 0), ("999999999999", WorkGoals.MostAmount) })
                Assert.AreEqual(number, TypedAmount.Read(text), text);
        }
    }
}
