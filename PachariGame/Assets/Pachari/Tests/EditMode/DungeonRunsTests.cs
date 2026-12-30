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
    /// A dungeon that is cleared begins again by itself, until the player does something else, leaves or falls, whatever runs out. "Stop after" ends it after some runs, and after
    /// a fall nothing begins by itself.
    /// And the number of potions that a run is said to need is enough for every class, also where the boss's rule makes the fight longer or every drink cost two potions.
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

        private static void Once(GameSession session, DungeonDefinition dungeon, string style) =>
            Assert.IsTrue(session.EnterOnce(dungeon, style), session.Combat.LastMessage);

        // Until so many runs are done, or the fight is over.
        private static void LiveFor(GameSession session, DungeonDefinition dungeon, long runs)
        {
            for (int i = 0; i < 400_000 && session.Combat.IsActive && session.Combat.DefeatedCount(dungeon.Id) < runs; i++) session.Combat.Tick(.25f);
        }

        private static GameSession Loaded(GameSession session, Func<string, string> written = null)
        {
            string json = JsonUtility.ToJson(session.ToSaveData(T0));
            return GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(written == null ? json : written(json)), Database());
        }

        // ---- Again and again ----

        [Test]
        public void AClearedDungeonBeginsAgainByItselfUntilThePlayerDoesSomethingElse([Values("mining", "another fight", "leaving")] string what)
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            LiveFor(session, camp, 3);
            Assert.AreEqual((3L, 3L), (session.Combat.DefeatedCount(camp.Id), session.Inventory.Count(camp.Chest.Id)), "a chest for every run");
            Assert.AreSame(camp, session.Combat.ActiveDungeon);
            Assert.IsEmpty(session.WorkGoals.All, "nobody has to ask for it");
            StringAssert.EndsWith("The next run begins shortly.", session.Combat.LastMessage);

            var ore = Database().Get("mining").Actions.Where(a => a.Ingredients.Count == 0).OrderBy(a => a.RequiredLevel).First();
            var (area, enemy) = Database().CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).OrderBy(x => x.e.Level).First();
            if (what == "mining") Assert.IsTrue(session.Runner.TryStart(ore), ore.DisplayName);
            else if (what == "another fight") Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
            else session.Combat.Stop();
            Assert.IsNull(session.Combat.ActiveDungeon);
            for (int i = 0; i < 4 * 3600; i++) session.Combat.Tick(.5f);
            Assert.AreEqual(3, session.Combat.DefeatedCount(camp.Id), "it does not come back");
            Assert.AreEqual((what == "mining", what == "another fight"), (session.Runner.Current != null, session.Combat.IsActive));
        }

        [Test]
        public void ItBeginsAgainWhileTheGameIsClosedToo()
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 100_000);
            Enter(session, camp, "melee");
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(9)).Fight;
            Assert.AreEqual((CombatAwayStop.StillFighting, 9 * 3600.0), (report.Stop, report.SecondsFought));
            Assert.Greater(report.Runs, 20);
            Assert.AreEqual(((long)report.Runs, (long)report.Runs), (session.Combat.DefeatedCount(camp.Id), session.Inventory.Count(camp.Chest.Id)));
            Assert.IsNull(report.Goal);
            Assert.AreSame(camp, session.Combat.ActiveDungeon, "and it still goes on");
        }

        /// <summary>A save of a version in which it had to be asked for: not asked, asked without a number, and asked for some runs.</summary>
        [Test]
        public void InAnOldSaveItJustGoesOnFromNow([Values("off", "without a number", "some runs")] string was)
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            session.WorkGoals.SetAmount(IdOf(camp), "melee", 4);
            const string goal = "{\"id\":\"dungeon:hobgoblin_camp\",\"amount\":4,\"level\":0,\"done\":0,\"skill\":\"melee\",\"untilPotionsLow\":false}";
            var loaded = Loaded(session, json =>
            {
                StringAssert.Contains(goal, json, "the test needs this place in the save");
                return was == "some runs" ? json : json.Replace(goal, was == "off" ? "" : goal.Replace(":4,", ":1000000000,").Replace("false", "true"));
            });
            Assert.AreSame(camp, loaded.Combat.ActiveDungeon);
            Assert.AreEqual(was == "some runs" ? 1 : 0, loaded.WorkGoals.All.Count);
            LiveFor(loaded, camp, 6);
            Assert.AreEqual(was == "some runs" ? 4 : 6, loaded.Combat.DefeatedCount(camp.Id), "whoever had asked for some gets as many");
            Assert.AreEqual(was != "some runs", loaded.Combat.IsActive);
        }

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
                    Once(session, dungeon, style);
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
            foreach (var (runs, follows) in new[] { (1, "no"), (3, "yes yes no") })
            {
                var session = Player(dungeon, 100_000);
                Enter(session, dungeon, "melee");
                session.WorkGoals.SetAmount(IdOf(dungeon), "melee", runs);
                var said = new List<string>();
                session.Combat.DungeonCleared += _ => said.Add(session.Combat.AnotherRunFollows(dungeon) ? "yes" : "no");
                Live(session);
                Assert.AreEqual(follows, string.Join(" ", said));
            }
            var poor = Player(dungeon, 100_000);
            Enter(poor, dungeon, "melee");
            Assert.IsTrue(poor.Combat.AnotherRunFollows(dungeon));
            poor.Inventory.Set(PotionIn(poor), 0);
            Assert.IsTrue(poor.Combat.AnotherRunFollows(dungeon), "also without a potion");
        }

        [Test] public void TheWorstRunIsReallyTheWorst() => Cases.Run(this);
        private void TheWorstRunIsReallyTheWorst([ValueSource(nameof(DungeonIds))] string id, [Values("melee", "ranged", "magic")] string style)
        {
            var dungeon = Dungeon(id);
            var session = Player(dungeon, 1_000_000);
            Once(session, dungeon, style);
            Live(session);
            for (int seed = 0; seed < 10; seed++)
            {
                int need = session.Combat.NeedOf(dungeon, style).Potions; // with the health that the last run left
                UnityEngine.Random.InitState(1000 + seed);
                long had = session.Inventory.Count(PotionIn(session));
                Once(session, dungeon, style);
                float step = seed % 2 == 0 ? .25f : CombatManager.AwayStepSeconds;
                Live(session, step);
                long drunk = had - session.Inventory.Count(PotionIn(session));
                if (need == 0 && drunk == 1)
                {
                    // "No potions needed" does not say that none is drunk on the way (3 of 2,940 runs, before the armor could be worn earlier as well). It must be won without any.
                    var without = Player(dungeon, 0);
                    UnityEngine.Random.InitState(1000 + seed);
                    Once(without, dungeon, style);
                    Live(without, step);
                    Assert.IsFalse(without.Combat.IsDead, $"seed {seed} without a potion");
                    continue;
                }
                Assert.LessOrEqual(drunk, need, $"seed {seed}");
            }
        }

        [Test] public void ItGoesOnWithoutPotionsUntilTheFallLiveAndAway() => Cases.Run(this);
        private void ItGoesOnWithoutPotionsUntilTheFallLiveAndAway([Values("melee", "ranged", "magic")] string style, [Values(false, true)] bool away)
        {
            foreach (string id in new[] { "ashen_sanctum", "clockwork_cellar", "hollow_throne" })
            {
                var dungeon = Dungeon(id);
                var session = Player(dungeon, 400);
                UnityEngine.Random.InitState(7);
                Enter(session, dungeon, style);
                int need = session.Combat.NeedOf(dungeon).Potions;
                session.Inventory.Set(PotionIn(session), need * 5);
                WorkGoal ended = null;
                session.WorkGoals.Reached += g => ended = g;
                CombatAwayReport report = null;
                if (away) report = session.ApplyOfflineProgress(T0, T0.AddHours(48)).Fight; else Live(session);
                if (session.Combat.IsActive)
                {
                    // Two days of fighting teach so much that the lighter dungeons need no potions any more.
                    Assert.AreNotEqual("hollow_throne", id);
                    Assert.AreEqual(0, session.Combat.NeedOf(dungeon).Potions);
                    continue;
                }
                long runs = session.Combat.DefeatedCount(id), left = session.Inventory.Count(PotionIn(session)), chests = session.Inventory.Count(dungeon.Chest.Id);
                Assert.AreEqual(!away, session.Combat.IsDead);
                Assert.Greater(runs, 1, id);
                Assert.AreEqual(runs, chests, "a chest for every run");
                Assert.AreEqual(0, left, "not before the last one was drunk");
                Assert.IsNull(ended, "a fall is no goal that was reached");
                Assert.IsEmpty(session.WorkGoals.All);
                if (!away) continue;
                Assert.AreEqual((CombatAwayStop.Defeated, runs), (report.Stop, (long)report.Runs));
                Assert.AreEqual(runs, report.Loot.Single(l => l.item == dungeon.Chest).quantity);
                Assert.IsNull(report.Goal);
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
        public void StopAfterFourRunsEndsThereAndSaysSo([Values(false, true)] bool away)
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            Assert.IsTrue(session.WorkGoals.SetAmount(IdOf(camp), "melee", 4));
            WorkGoal ended = null;
            session.WorkGoals.Reached += g => ended = g;
            CombatAwayReport report = null;
            if (away) report = session.ApplyOfflineProgress(T0, T0.AddHours(20)).Fight; else Live(session);
            Assert.AreEqual((4L, 4L), (session.Combat.DefeatedCount(camp.Id), session.Inventory.Count(camp.Chest.Id)));
            Assert.AreEqual(4, ended.done);
            Assert.IsNull(ended.why, "all of them were made");
            Assert.IsNull(session.Combat.ActiveDungeon);
            if (away) Assert.AreEqual((CombatAwayStop.GoalReached, 4), (report.Stop, report.Runs));
            // The next time it has no end again.
            Enter(session, camp, "melee");
            LiveFor(session, camp, 10);
            Assert.AreEqual((10L, true), (session.Combat.DefeatedCount(camp.Id), session.Combat.IsActive));
        }

        [Test]
        public void ANumberOfRunsOnlyEndsEarlyWithAFall()
        {
            var dungeon = Dungeon("hollow_throne");
            var session = Player(dungeon, 150);
            Enter(session, dungeon, "magic");
            session.Inventory.Set(PotionIn(session), session.Combat.NeedOf(dungeon).Potions);
            session.WorkGoals.SetAmount(IdOf(dungeon), "magic", 11);
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(48)).Fight;
            Assert.AreEqual(CombatAwayStop.Defeated, report.Stop);
            Assert.That(report.Runs, Is.InRange(1, 10));
            Assert.AreEqual(report.Runs, session.Inventory.Count(dungeon.Chest.Id));
        }

        [Test]
        public void WithoutAPotionTheRunsGoOnToo()
        {
            // Far above the dungeon nothing can go wrong. At its level the player falls.
            var camp = Dungeon("sunken_mine");
            foreach (bool high in new[] { true, false })
            {
                var session = high ? RaidSimulation.Crafted(Database(), 90, 0) : Player(camp, 0);
                session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
                DungeonSimulation.Open(session, camp.Id);
                Enter(session, camp, "melee");
                var need = session.Combat.NeedOf(camp);
                Assert.AreEqual(high, need.IsHarmless);
                Assert.IsEmpty(session.Combat.WhyNoOtherRun(camp));
                Assert.IsTrue(session.Combat.AnotherRunFollows(camp));
                var report = session.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight;
                Assert.AreEqual(high ? CombatAwayStop.StillFighting : CombatAwayStop.Defeated, report.Stop);
                if (!high) continue;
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
            session.WorkGoals.SetAmount(IdOf(camp), "melee", 4);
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
        public void TheNumberIsSavedInTheMiddle()
        {
            var camp = Dungeon("hobgoblin_camp");
            var session = Player(camp, 5000);
            Enter(session, camp, "melee");
            session.WorkGoals.SetAmount(IdOf(camp), "melee", 4);
            for (int i = 0; i < 100_000 && session.Combat.DefeatedCount(camp.Id) < 2; i++) session.Combat.Tick(.25f);
            var loaded = Loaded(session);
            Assert.AreEqual((4L, 2L), (loaded.WorkGoals.For(IdOf(camp)).amount, loaded.WorkGoals.For(IdOf(camp)).done));
            var report = loaded.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight;
            Assert.AreEqual((CombatAwayStop.GoalReached, 2), (report.Stop, report.Runs), "only the runs made while away");
            Assert.AreEqual(4, loaded.Combat.DefeatedCount(camp.Id));
            Assert.IsFalse(JsonUtility.FromJson<WorkGoal>("{\"id\":\"mining.iron\",\"amount\":50,\"level\":0,\"done\":7,\"skill\":\"mining\"}").IsRuns);
        }

        [Test]
        public void AFallEndsTheRuns()
        {
            var dungeon = Dungeon("hollow_throne");
            foreach (var (away, runs) in new[] { (false, 0), (false, 11), (true, 0), (true, 11) })
            {
                var session = Player(dungeon, 0);
                foreach (string style in RaidFighter.Styles)
                    foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots }) session.Equipment.Unequip(style, slot, session.Inventory);
                Enter(session, dungeon, "melee");
                if (runs > 0) session.WorkGoals.SetAmount(IdOf(dungeon), "melee", runs);
                if (away) Assert.AreEqual(CombatAwayStop.Defeated, session.ApplyOfflineProgress(T0, T0.AddHours(9)).Fight.Stop); else Live(session);
                Assert.AreEqual(!away, session.Combat.IsDead);
                Assert.IsEmpty(session.WorkGoals.All);
                NothingBeginsByItself(session, dungeon);
            }
        }

        /// <summary>After a fall the player begins again, nobody else: with the game open, on their feet again, after loading and while away.</summary>
        private static void NothingBeginsByItself(GameSession session, DungeonDefinition dungeon)
        {
            long runs = session.Combat.DefeatedCount(dungeon.Id), xp = session.Skills.GetXp("melee"), lost = session.Combat.LastDeathXpLoss;
            void Rests(GameSession of, string when)
            {
                for (int i = 0; i < 4 * 3600; i++) of.Combat.Tick(1f);
                Assert.IsFalse(of.Combat.IsActive, when);
                Assert.IsNull(of.Combat.GoalId, when);
                Assert.IsNull(of.Runner.Current, when);
                Assert.IsEmpty(of.WorkGoals.All, when);
                Assert.AreEqual((runs, xp, lost), (of.Combat.DefeatedCount(dungeon.Id), of.Skills.GetXp("melee"), lost), when);
            }
            Rests(session, "with the game open");
            Rests(Loaded(session), "after loading");
            var away = Loaded(session);
            Assert.IsNull(away.ApplyOfflineProgress(T0, T0.AddHours(10))?.Fight, "a night later");
            Rests(away, "a night later");
            session.Combat.Respawn();
            Rests(session, "on their feet again");
            Enter(session, dungeon, "melee");
            Assert.IsNull(session.WorkGoals.For(IdOf(dungeon)), "going in again has no end");
            session.Combat.Stop();
        }

        /// <summary>The save is made in a run whose potions are gone, so the fall comes after loading.</summary>
        [Test]
        public void AFallAfterLoadingEndsTheRunsToo()
        {
            var dungeon = Dungeon("hollow_throne");
            var session = Player(dungeon, 0);
            Enter(session, dungeon, "melee");
            for (int i = 0; i < 20; i++) session.Combat.Tick(.25f);
            Assert.IsTrue(session.Combat.IsActive);
            var loaded = Loaded(session);
            Assert.IsTrue(loaded.Combat.IsActive, "loading stops no run for its potions");
            Live(loaded);
            Assert.IsTrue(loaded.Combat.IsDead);
            NothingBeginsByItself(loaded, dungeon);
        }

        /// <summary>The only stop that is left. No dungeon of the game is like this: its enemy strikes once in a million seconds and has more health than anybody can take.</summary>
        [Test]
        public void OnlyARunThatNeverEndsIsNotBegun()
        {
            var session = Player(Dungeon("hobgoblin_camp"), 0);
            foreach (float interval in new[] { 1_000_000f, 2f })
            {
                var stone = new CombatEnemyDefinition("test_stone", "Stone", 1, 1_000_000_000, 1, 0, 0, CombatDamageType.Melee, interval, 1, null);
                var dungeon = new DungeonDefinition("test_dungeon", "Test Dungeon", 1, "", new[] { new DungeonWaveDefinition(stone, 1) }, new CombatDropDefinition[0], Dungeon("hobgoblin_camp").Chest);
                bool never = interval > 2;
                Enter(session, dungeon, "melee");
                Assert.AreEqual(never ? "Your hits are too weak for another run." : "", session.Combat.WhyNoOtherRun(dungeon));
                Assert.AreEqual(!never, session.Combat.AnotherRunFollows(dungeon), "whoever can fall in it goes on, and falls");
                session.Combat.Stop();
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
                    session.WorkGoals.SetAmount(IdOf(dungeon), style, 10);
                    double t = 0;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (; session.Combat.IsActive; t += 2) session.Combat.Tick(2);
                    text.AppendLine($"{dungeon.DisplayName} {style}: worst {need.Potions}, usual {(before - session.Inventory.Count(PotionIn(session))) / 10.0:0.0}, {t / 600:0.0} min a run, {watch.ElapsedMilliseconds / 10.0:0.0} ms");
                }
            Assert.Pass(text.ToString());
        }
    }
}
