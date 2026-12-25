using System;
using System.Collections.Generic;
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
    /// <summary>
    /// "Run it again" for dungeons. What matters most: a run that began by itself is never lost because the potions ran out,
    /// for every class, also where the boss's rule makes the fight longer or every drink cost two potions.
    /// </summary>
    public class DungeonRunsTests
    {
        private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<string> DungeonIds => Database().Dungeons.Select(d => d.Id);
        private static DungeonDefinition Dungeon(string id) => Database().Dungeons.Single(d => d.Id == id);

        private static ItemDefinition PotionOf(SkillDatabase db, int level) => db.Get("alchemy").Actions
            .Where(a => a.Item != null && a.RequiredLevel <= level).Select(a => a.Item).OrderByDescending(i => i.HealingAmount).First();

        /// <summary>A player of the dungeon's level in crafted gear of it, or of one tier lower, with the potion of the level and none of its boss's needs seen to.</summary>
        private static GameSession Player(DungeonDefinition dungeon, long potions, int gearBelow = 0, int potionLevel = 0)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, Math.Max(1, dungeon.RecommendedLevel - gearBelow), 0);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(dungeon.RecommendedLevel));
            var potion = PotionOf(db, potionLevel > 0 ? potionLevel : dungeon.RecommendedLevel);
            session.Inventory.Set(potion.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory));
            session.Inventory.Set(potion.Id, potions);
            DungeonSimulation.Open(session, dungeon.Id);
            return session;
        }

        private static void Enter(GameSession session, DungeonDefinition dungeon, string style) =>
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);

        private static string IdOf(DungeonDefinition dungeon) => WorkGoals.DungeonId(dungeon.Id);
        private static string PotionIn(GameSession session) => session.Equipment.GetItemId("combat", EquipmentSlot.Potion);

        private static void Live(GameSession session, float step = .25f, double most = 48 * 3600)
        {
            for (double t = 0; session.Combat.IsActive && t < most; t += step) session.Combat.Tick(step);
        }

        [Test] public void ARunWithJustEnoughPotionsIsNeverLost() => Cases.Run(this);
        private void ARunWithJustEnoughPotionsIsNeverLost([ValueSource(nameof(DungeonIds))] string id, [Values("melee", "ranged", "magic")] string style)
        {
            var dungeon = Dungeon(id);
            foreach (int below in new[] { 0, 10 })
            {
                var look = Player(dungeon, 1000, below);
                Enter(look, dungeon, style);
                var need = look.Combat.NeedOf(dungeon);
                Assert.IsTrue(need.CanFinish);
                Assert.IsFalse(need.CanFall, "decent armour and the right potion never lose, whatever the luck");
                for (int seed = 0; seed < 6; seed++) // each length of a step twice
                {
                    var session = Player(dungeon, need.Potions, below);
                    Enter(session, dungeon, style);
                    if (seed == 0) Assert.IsTrue(session.Combat.HasEnoughForARun(dungeon)); // it tries hundreds of runs out
                    UnityEngine.Random.InitState(seed);
                    float step = seed % 3 == 0 ? CombatManager.AwayStepSeconds : seed % 3 == 1 ? .25f : .05f;
                    Live(session, step, 7200);
                    Assert.AreEqual(1, session.Combat.DefeatedCount(id), $"seed {seed}, gear {below} levels lower, {need.Potions} potions, steps of {step}: {session.Combat.LastMessage}");
                }
            }
        }

        [Test]
        public void EveryRunKnowsWhenItEndsWhetherAnotherFollows()
        {
            var dungeon = Dungeon("hobgoblin_camp");
            foreach (var (runs, follows) in new[] { (0, "no"), (3, "yes yes no") })
            {
                var session = Player(dungeon, 100_000);
                Enter(session, dungeon, "melee");
                if (runs > 0) session.WorkGoals.SetAmount(IdOf(dungeon), "melee", runs);
                var said = new List<string>();
                session.Combat.DungeonCleared += _ => said.Add(session.Combat.AnotherRunFollows(dungeon) ? "yes" : "no");
                Live(session);
                Assert.AreEqual(follows, string.Join(" ", said));
            }
            var poor = Player(dungeon, 100_000);
            Enter(poor, dungeon, "melee");
            poor.WorkGoals.SetRunsUntilPotionsLow(IdOf(dungeon), "melee");
            Assert.IsTrue(poor.Combat.AnotherRunFollows(dungeon));
            if (poor.Combat.NeedOf(dungeon).Potions == 0) return;
            poor.Inventory.Set(PotionIn(poor), 0);
            Assert.IsFalse(poor.Combat.AnotherRunFollows(dungeon));
        }

        [Test] public void TheWorstRunIsReallyTheWorst() => Cases.Run(this);
        private void TheWorstRunIsReallyTheWorst([ValueSource(nameof(DungeonIds))] string id, [Values("melee", "ranged", "magic")] string style)
        {
            var dungeon = Dungeon(id);
            var session = Player(dungeon, 1_000_000);
            Enter(session, dungeon, style);
            Live(session);
            for (int seed = 0; seed < 10; seed++)
            {
                int need = session.Combat.NeedOf(dungeon, style).Potions; // with the health that the last run left
                UnityEngine.Random.InitState(1000 + seed);
                long had = session.Inventory.Count(PotionIn(session));
                Enter(session, dungeon, style);
                Live(session, seed % 2 == 0 ? .25f : CombatManager.AwayStepSeconds);
                Assert.LessOrEqual(had - session.Inventory.Count(PotionIn(session)), need, $"seed {seed}");
            }
        }

        [Test] public void ItStopsBeforeTheRunThatCouldGoWrongLiveAndAway() => Cases.Run(this);
        private void ItStopsBeforeTheRunThatCouldGoWrongLiveAndAway([Values("melee", "ranged", "magic")] string style, [Values(false, true)] bool away)
        {
            foreach (string id in new[] { "ashen_sanctum", "clockwork_cellar", "hollow_throne" })
            {
                var dungeon = Dungeon(id);
                var session = Player(dungeon, 400);
                UnityEngine.Random.InitState(7);
                Enter(session, dungeon, style);
                int need = session.Combat.NeedOf(dungeon).Potions;
                session.Inventory.Set(PotionIn(session), need * 5);
                Assert.IsTrue(session.WorkGoals.SetRunsUntilPotionsLow(IdOf(dungeon), style));
                WorkGoal ended = null;
                session.WorkGoals.Reached += g => ended = g;
                CombatAwayReport report = null;
                if (away) report = session.ApplyOfflineProgress(T0, T0.AddHours(48)).Fight; else Live(session);
                if (session.Combat.IsActive)
                {
                    // Two days of fighting teach so much that the lighter dungeons need no potions any more.
                    Assert.AreNotEqual("hollow_throne", id);
                    Assert.IsTrue(session.Combat.HasEnoughForARun(dungeon));
                    continue;
                }
                long runs = session.Combat.DefeatedCount(id), left = session.Inventory.Count(PotionIn(session)), chests = session.Inventory.Count(dungeon.Chest.Id);
                Assert.IsFalse(session.Combat.IsDead);
                Assert.Greater(runs, 1, id);
                Assert.AreEqual(runs, chests, "a chest for every run");
                Assert.AreEqual(runs, ended.done);
                // Whoever is hurt at the end of a run needs more for the next one, and has rested by now when the game was closed.
                int hurt = (int)Math.Ceiling(session.Combat.PlayerMaximumHealth / (double)Database().FindItem(PotionIn(session)).HealingAmount);
                Assert.Less(left, Math.Max(need, session.Combat.NeedOf(dungeon).Potions) + 1 + hurt, "not before it had to");
                Assert.Greater(left, 0);
                Assert.AreEqual("Your potions run low, and the next run could go wrong.", ended.why);
                Assert.IsEmpty(session.WorkGoals.All);
                if (!away) continue;
                Assert.AreEqual((CombatAwayStop.PotionsLow, runs), (report.Stop, (long)report.Runs));
                Assert.AreEqual(runs, report.Loot.Single(l => l.item == dungeon.Chest).quantity);
                Assert.AreSame(ended, report.Goal);
            }
        }

        [Test]
        public void TheRuleOfTheBossIsCounted()
        {
            // Karn boils weak potions away: the same dungeon with a potion he can't boil needs far fewer.
            var ashen = Dungeon("ashen_sanctum");
            var rule = BossRules.Of(ashen);
            int Need(int potionLevel, out int healing)
            {
                var session = Player(ashen, 1000, potionLevel: potionLevel);
                Enter(session, ashen, "melee");
                healing = Database().FindItem(PotionIn(session)).HealingAmount;
                return session.Combat.NeedOf(ashen).Potions;
            }
            int strong = Need(ashen.RecommendedLevel, out int strongHeals), weak = Need(ashen.RecommendedLevel - 10, out int weakHeals);
            Assert.GreaterOrEqual(strongHeals, rule.Needs);
            Assert.Less(weakHeals, rule.Needs);
            Assert.Greater(weak * weakHeals, strong * strongHeals * 1.2, $"{weak} of {weakHeals} against {strong} of {strongHeals}");

            // And a stance that answers a rule makes the fight shorter, so the number changes with it.
            var mine = Dungeon("sunken_mine");
            Assert.AreEqual(RuleAnswer.Stance, BossRules.Of(mine).Answer);
            var player = Player(mine, 1000);
            Enter(player, mine, "ranged");
            int without = player.Combat.NeedOf(mine).Potions;
            player.Combat.ToggleStance("ranged");
            Assert.LessOrEqual(player.Combat.NeedOf(mine).Potions, without);
        }

        [Test]
        public void ThreeTimesAgainIsFourRunsAndTheLastOneSaysSo([Values(false, true)] bool away)
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            Assert.IsNull(session.WorkGoals.For(IdOf(camp)), "once, unless it is asked for");
            Assert.IsTrue(session.WorkGoals.SetRunsAgain(IdOf(camp), "melee", 3));
            WorkGoal ended = null;
            session.WorkGoals.Reached += g => ended = g;
            CombatAwayReport report = null;
            if (away) report = session.ApplyOfflineProgress(T0, T0.AddHours(20)).Fight; else Live(session);
            Assert.AreEqual((4L, 4L), (session.Combat.DefeatedCount(camp.Id), session.Inventory.Count(camp.Chest.Id)));
            Assert.AreEqual(4, ended.done);
            Assert.IsNull(ended.why, "all of them were made");
            Assert.IsNull(session.Combat.ActiveDungeon);
            if (away) Assert.AreEqual((CombatAwayStop.GoalReached, 4), (report.Stop, report.Runs));
            // Without asking it is one run, as ever.
            Enter(session, camp, "melee");
            Live(session);
            Assert.AreEqual(5, session.Combat.DefeatedCount(camp.Id));
        }

        [Test]
        public void ANumberOfRunsAlsoEndsEarlyWhenThePotionsRunLow()
        {
            var dungeon = Dungeon("hollow_throne");
            var session = Player(dungeon, 150);
            Enter(session, dungeon, "magic");
            session.WorkGoals.SetRunsAgain(IdOf(dungeon), "magic", 10);
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(48)).Fight;
            Assert.AreEqual(CombatAwayStop.PotionsLow, report.Stop);
            Assert.That(report.Runs, Is.InRange(1, 10));
            Assert.AreEqual(report.Runs, session.Inventory.Count(dungeon.Chest.Id));
        }

        [Test]
        public void WithoutAPotionOnlyASafeRunIsMadeAgain()
        {
            // Far above the dungeon nothing can go wrong. At its level it can.
            var camp = Dungeon("hobgoblin_camp");
            foreach (bool high in new[] { true, false })
            {
                var session = high ? RaidSimulation.Crafted(Database(), 90, 0) : Player(camp, 0);
                session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
                DungeonSimulation.Open(session, camp.Id);
                Enter(session, camp, "melee");
                var need = session.Combat.NeedOf(camp);
                Assert.AreEqual(high, session.Combat.HasEnoughForARun(camp), $"{need.Potions}");
                if (!high) StringAssert.Contains("no potion", session.Combat.WhyNoOtherRun(camp));
                session.WorkGoals.SetRunsUntilPotionsLow(IdOf(camp), "melee");
                if (!high) continue;
                var report = session.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight;
                Assert.AreEqual(CombatAwayStop.StillFighting, report.Stop, "they never run low");
                Assert.Greater(report.Runs, 20);
            }
        }

        [Test]
        public void AskingWhatARunCostsChangesNothing()
        {
            var dungeon = Dungeon("tidal_court");
            var session = Player(dungeon, 300);
            Enter(session, dungeon, "ranged");
            for (int i = 0; i < 40; i++) session.Combat.Tick(.5f);
            string before = JsonUtility.ToJson(session.ToSaveData(T0));
            var records = session.Combat.Records.ToList();
            UnityEngine.Random.InitState(5);
            var luck = JsonUtility.ToJson(UnityEngine.Random.state);
            Assert.Greater(session.Combat.NeedOf(dungeon).Potions, 0);
            Assert.AreEqual(luck, JsonUtility.ToJson(UnityEngine.Random.state));
            CollectionAssert.AreEqual(records, session.Combat.Records);
            Assert.AreEqual(before, JsonUtility.ToJson(session.ToSaveData(T0)));
        }

        [Test]
        public void ArrowsThatRunOutMakeARunCostMore()
        {
            var dungeon = Dungeon("frostbound_crypt");
            var session = Player(dungeon, 1000);
            Enter(session, dungeon, "ranged");
            string arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
            int full = session.Combat.NeedOf(dungeon).Potions;
            session.Inventory.Set(arrows, 1);
            int without = session.Combat.NeedOf(dungeon).Potions;
            Assert.Greater(without, full);
            session.Inventory.Set(arrows, 100000);
            Assert.AreEqual(full, session.Combat.NeedOf(dungeon).Potions);
        }

        [Test]
        public void AFullBankWaitsAndThenGoesOnWithTheNextRun()
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            session.Inventory.Set(camp.Chest.Id, 0);
            Enter(session, camp, "melee");
            session.WorkGoals.SetRunsAgain(IdOf(camp), "melee", 3);
            for (int i = 0; !session.Inventory.IsFull; i++) session.Inventory.Set("filler" + i, 1);
            foreach (var drop in camp.Waves.SelectMany(w => w.Enemy.Drops)) session.Inventory.Set(drop.Item.Id, 1); // only the chest has no place
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(5)).Fight;
            Assert.AreEqual((CombatAwayStop.BankFull, 1), (report.Stop, report.Runs));
            for (int i = 0; session.Inventory.IsFull; i++) session.Inventory.Set("filler" + i, 0);
            session.Combat.Tick(.1f);
            Assert.IsTrue(session.Combat.FightAgain(), session.Combat.LastMessage);
            Live(session);
            Assert.AreEqual(4, session.Inventory.Count(camp.Chest.Id), "every chest, the one that waited too");
        }

        [Test]
        public void ItIsSavedInTheMiddleAndAnOldSaveHasNone()
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            session.WorkGoals.SetRunsAgain(IdOf(camp), "melee", 3);
            for (int i = 0; i < 100_000 && session.Combat.DefeatedCount(camp.Id) < 2; i++) session.Combat.Tick(.25f);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0))), Database());
            Assert.AreEqual((4L, 2L), (loaded.WorkGoals.For(IdOf(camp)).amount, loaded.WorkGoals.For(IdOf(camp)).done));
            var report = loaded.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight;
            Assert.AreEqual((CombatAwayStop.GoalReached, 2), (report.Stop, report.Runs), "only the runs made while away");
            Assert.AreEqual(4, loaded.Combat.DefeatedCount(camp.Id));

            session.WorkGoals.SetRunsUntilPotionsLow(IdOf(camp), "melee");
            loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0))), Database());
            Assert.IsTrue(loaded.WorkGoals.For(IdOf(camp)).untilPotionsLow);

            var old = JsonUtility.FromJson<WorkGoal>("{\"id\":\"mining.iron\",\"amount\":50,\"level\":0,\"done\":7,\"skill\":\"mining\"}");
            Assert.IsFalse(old.untilPotionsLow || old.IsRuns);
        }

        [Test]
        public void AFallEndsTheRuns()
        {
            var dungeon = Dungeon("hollow_throne");
            foreach (bool away in new[] { false, true })
            {
                var session = Player(dungeon, 0);
                foreach (string style in RaidFighter.Styles)
                    foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots }) session.Equipment.Unequip(style, slot, session.Inventory);
                Enter(session, dungeon, "melee");
                session.WorkGoals.SetRunsAgain(IdOf(dungeon), "melee", 10);
                if (away) Assert.AreEqual(CombatAwayStop.Defeated, session.ApplyOfflineProgress(T0, T0.AddHours(9)).Fight.Stop); else Live(session);
                Assert.AreEqual(!away, session.Combat.IsDead);
                Assert.IsEmpty(session.WorkGoals.All);
            }
        }

        [Test]
        public void ASurgeThatEndsDuringTheRunIsNotCountedOn()
        {
            var dungeon = Dungeon("void_citadel");
            var session = Player(dungeon, 1000);
            Enter(session, dungeon, "melee");
            int calm = session.Combat.NeedOf(dungeon).Potions;
            session.SkillEvents.Start("melee", 600);
            Assert.IsTrue(session.SkillEvents.IsActive);
            Assert.AreEqual(calm, session.Combat.NeedOf(dungeon).Potions);
        }

        /// <summary>For a look at the numbers: what a run costs on average and at worst.</summary>
        [Test, Explicit]
        public void Table()
        {
            var text = new System.Text.StringBuilder();
            foreach (var dungeon in Database().Dungeons)
                foreach (string style in RaidFighter.Styles)
                {
                    var session = Player(dungeon, 1_000_000);
                    Enter(session, dungeon, style);
                    var need = session.Combat.NeedOf(dungeon);
                    long before = session.Inventory.Count(PotionIn(session));
                    session.WorkGoals.SetRunsAgain(IdOf(dungeon), style, 9);
                    double t = 0;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (; session.Combat.IsActive; t += 2) session.Combat.Tick(2);
                    text.AppendLine($"{dungeon.DisplayName} {style}: worst {need.Potions}, usual {(before - session.Inventory.Count(PotionIn(session))) / 10.0:0.0}, {t / 600:0.0} min a run, {watch.ElapsedMilliseconds / 10.0:0.0} ms");
                }
            Assert.Pass(text.ToString());
        }
    }
}
