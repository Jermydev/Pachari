using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The monster hunter's contracts: what is offered, how they count and pay, the shop, and that a save keeps it all.</summary>
    public class ContractTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static GameSession Hunter(int level)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            session.Contracts.Look();
            return session;
        }

        private static void Start(GameSession session)
        {
            var job = session.Contracts.Current;
            Assert.IsTrue(session.Combat.StartAreaCombat(session.Contracts.AreaOf(job), session.Contracts.EnemyOf(job), session.Contracts.BestStyle), session.Combat.LastMessage);
        }

        [Test] public void ThreeDifferentJobsTheHunterCanFightFromHalfAnHourToThreeHours() => Cases.Run(this);
        private void ThreeDifferentJobsTheHunterCanFightFromHalfAnHourToThreeHours([Values(10, 25, 45, 70, 99)] int level)
        {
            UnityEngine.Random.InitState(level);
            var session = Hunter(level);
            var contracts = session.Contracts;
            for (int round = 0; round < 10; round++)
            {
                Assert.AreEqual(3, contracts.Offered.Count);
                Assert.AreEqual(3, contracts.Offered.Select(o => o.EnemyId).Distinct().Count());
                foreach (var job in contracts.Offered)
                {
                    var enemy = contracts.EnemyOf(job);
                    Assert.IsFalse(enemy.IsBoss);
                    Assert.LessOrEqual(Math.Max(enemy.Level, contracts.AreaOf(job).RequiredLevel), level, enemy.DisplayName);
                    Assert.AreEqual(0, job.Goal % 5);
                    Assert.That(contracts.HoursLeft(job), Is.InRange(.5, 3.0), enemy.DisplayName);
                    Assert.Greater(job.Gold, 0); Assert.Greater(job.Xp, 0); Assert.Greater(job.Marks, 0);
                }
                session.AddTestGold(contracts.RerollCost);
                long gold = session.Gold;
                Assert.IsTrue(contracts.Reroll());
                Assert.AreEqual(gold - 25L * level, session.Gold);
            }
        }

        [Test]
        public void ABeginnerHasNoneAndAnyStyleOpensThem()
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, Database());
            session.Contracts.Look();
            Assert.IsFalse(session.Contracts.IsOpen);
            Assert.IsEmpty(session.Contracts.Offered);
            session.AddTestGold(10000);
            Assert.IsFalse(session.Contracts.Reroll());
            session.Skills.SetXp("ranged", XpTable.XpForLevel(10));
            Assert.IsTrue(session.Contracts.IsOpen);
            Assert.AreEqual("ranged", session.Contracts.BestStyle);
            session.Contracts.Look();
            Assert.IsNotEmpty(session.Contracts.Offered);
        }

        [Test]
        public void ItCountsAndPaysByItselfOpenAndAwayJustTheSame([Values(false, true)] bool away)
        {
            UnityEngine.Random.InitState(5);
            var session = Hunter(60);
            var contracts = session.Contracts;
            var job = contracts.Offered[0];
            Assert.IsTrue(contracts.Take(job));
            Assert.IsFalse(contracts.Take(contracts.Offered[0]), "one at a time");
            Start(session);
            session.Combat.GoldenLuckPercent = () => -100;
            int finished = 0;
            contracts.Finished += _ => finished++;
            long gold = session.Gold, xp = session.Skills.GetXp(contracts.BestStyle);
            double hours = contracts.HoursLeft(job);
            if (away) session.Combat.SimulateAway(hours * 3 * 3600);
            else for (double s = 0; s < hours * 3 * 3600 && finished == 0; s += .25) session.Combat.Tick(.25f);
            Assert.AreEqual(1, finished);
            Assert.IsNull(contracts.Current);
            Assert.AreEqual(job.Marks, contracts.Marks);
            Assert.AreEqual(1, session.Stats.Get(GameStats.Contracts));
            Assert.GreaterOrEqual(session.Gold - gold, job.Gold);
            Assert.GreaterOrEqual(session.Skills.GetXp("melee") - xp, job.Xp);
            StringAssert.Contains("marks", contracts.LastMessage);
            contracts.Look();
            Assert.AreEqual(3, contracts.Offered.Count);
            Assert.IsFalse(contracts.Offered.Any(o => o.EnemyId == job.EnemyId), "something else next");
        }

        [Test]
        public void TheWelcomeBackWindowTellsOfIt()
        {
            UnityEngine.Random.InitState(6);
            var session = Hunter(60);
            session.Contracts.Take(session.Contracts.Offered[0]);
            Start(session);
            var then = DateTime.UtcNow;
            var data = session.ToSaveData(then);
            var back = GameSession.FromSave(0, data, Database()).WithoutPetLuck();
            var notes = new AwayNotes(back);
            var report = back.ApplyOfflineProgress(then, then.AddHours(6));
            notes.Finish(report);
            Assert.AreEqual(1, report.ContractsFinished.Count);
            Assert.Greater(back.Contracts.Marks, 0);
        }

        [Test]
        public void SavingLoadingAndSavingAgainChangesNothing()
        {
            var session = Hunter(45);
            var contracts = session.Contracts;
            contracts.Take(contracts.Offered[1]);
            contracts.Current.Progress = 7;
            Give(session, 1000);
            Assert.IsTrue(contracts.Buy(Contracts.Find("golden_eye_1")));
            Assert.IsTrue(contracts.Buy(Contracts.Find(Contracts.SecondSet)));
            var now = DateTime.UtcNow;
            var first = session.ToSaveData(now);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(first)), Database());
            // The clocks move on and loading fills in what a new profile has not written yet, so the second and third save are compared.
            string Text(GameSession s) => System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(s.ToSaveData(now)), "Ticks\":\\d+", "Ticks\":0");
            string second = Text(loaded);
            Assert.AreEqual(second, Text(GameSession.FromSave(0, loaded.ToSaveData(now), Database())));
            string Jobs(SaveData d) => string.Join(" ", d.contractJobs.Select(j => JsonUtility.ToJson(j))) + string.Join(",", d.contractGoods) + d.contractMarks + d.contractLast;
            Assert.AreEqual(Jobs(first), Jobs(loaded.ToSaveData(now)));
            Assert.AreEqual(7, loaded.Contracts.Current.Progress);
            Assert.AreEqual(2, loaded.Contracts.Offered.Count);
            Assert.AreEqual(25, loaded.Contracts.GoldenLuck);
            Assert.AreEqual(25, loaded.Combat.GoldenLuckPercent());
            Assert.IsTrue(loaded.Combat.Specials.HasSecondSet);
        }

        [Test]
        public void AnOldSaveAndABrokenOneOpen()
        {
            var data = Hunter(45).ToSaveData(DateTime.UtcNow);
            data.contractGoods = null; data.contractJobs = null; data.contractLast = null; data.contractMarks = 0;
            var old = GameSession.FromSave(0, data, Database());
            old.Contracts.Look();
            Assert.AreEqual(3, old.Contracts.Offered.Count);
            data.contractMarks = -5;
            data.contractGoods = new() { "nothing_like_this" };
            data.contractJobs = new() { new ContractEntry { enemyId = "gone", goal = 5 }, new ContractEntry { enemyId = "marsh_wolf", goal = 10, progress = 900, taken = true } };
            var broken = GameSession.FromSave(0, data, Database());
            Assert.AreEqual(0, broken.Contracts.Marks);
            Assert.AreEqual(9, broken.Contracts.Current.Progress);
        }

        /// <summary>From before the new numbers of fighting: what is only offered pays by them now, what was agreed is paid as agreed.</summary>
        [Test]
        public void OldOffersPayByTheNewNumbersAndTheJobThatWasTakenAsAgreed()
        {
            var session = Hunter(45);
            session.Contracts.Look();
            session.Contracts.Take(session.Contracts.Offered[0]);
            var data = session.ToSaveData(DateTime.UtcNow);
            var right = data.contractJobs.Where(j => !j.taken).Select(j => (j.gold, j.xp)).ToList();
            data.contractJobs = data.contractJobs.Select(j => { j.gold *= 4; j.xp *= 3; return j; }).ToList();
            long agreed = data.contractJobs.Single(j => j.taken).gold;
            data.fightNumbersTold = false;
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), Database()).Contracts;
            CollectionAssert.AreEqual(right, old.Offered.Select(o => (o.Gold, o.Xp)));
            Assert.AreEqual(agreed, old.Current.Gold);
        }

        [Test]
        public void AJobWarnsWhenTheEnemyCanCrushThePlayer()
        {
            var session = Hunter(70);
            var strong = Database().CombatAreas.SelectMany(a => a.Enemies).Where(e => !e.IsBoss && e.Level <= 70).OrderByDescending(e => e.Level).First();
            var job = session.Contracts.Make(strong, 80);
            Assert.AreEqual(session.Combat.CanBeCrushed(strong, session.Contracts.BestStyle), session.Contracts.IsRisky(job));
            foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots }) session.Equipment.Unequip(session.Contracts.BestStyle, slot, session.Inventory);
            Assert.IsTrue(session.Contracts.IsRisky(job));
        }

        [Test]
        public void OffersThatAreFarTooEasyMakeRoomForNewOnes()
        {
            var session = Hunter(20);
            var first = session.Contracts.Offered.ToList();
            session.Contracts.Look();
            CollectionAssert.AreEqual(first, session.Contracts.Offered, "looking again changes nothing");
            session.Skills.SetXp("melee", XpTable.XpForLevel(80));
            session.Contracts.Look();
            Assert.AreEqual(3, session.Contracts.Offered.Count);
            foreach (var job in session.Contracts.Offered) Assert.GreaterOrEqual(session.Contracts.EnemyOf(job).Level, 72);
        }

        /// <summary>From 90% of the level on, and with too few of those the hardest of the others. Whoever is ready for their level can beat each of them.</summary>
        [Test]
        public void TheJobsAreNearTheLevelAndHaveAChoiceOfFourEnemies()
        {
            var db = Database();
            var enemies = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (enemy: e, needs: Math.Max(a.RequiredLevel, e.Level)))).Where(e => !e.enemy.IsBoss)
                .GroupBy(e => e.enemy.Id).Select(g => g.OrderBy(e => e.needs).First()).ToList();
            for (int level = Contracts.MinimumLevel; level <= 99; level += level < 30 ? 1 : 3)
            {
                UnityEngine.Random.InitState(level);
                var session = Hunter(level);
                var contracts = session.Contracts;
                var open = enemies.Where(e => e.needs <= level).Select(e => e.enemy.Level).OrderByDescending(l => l).ToList();
                int least = Math.Min(level * 9 / 10, open[Contracts.Offers]);
                session.AddTestGold(contracts.RerollCost * 12);
                for (int round = 0; round < 12; round++)
                {
                    Assert.AreEqual(Contracts.Offers, contracts.Offered.Count, $"level {level}");
                    foreach (var job in contracts.Offered)
                    {
                        var enemy = contracts.EnemyOf(job);
                        Assert.GreaterOrEqual(enemy.Level, least, $"level {level}: {enemy.Id}");
                        var potion = db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
                        Assert.IsTrue(session.Combat.IsStrongEnough(potion, enemy, contracts.BestStyle), $"level {level}: {enemy.Id} with {potion.Id}");
                    }
                    Assert.IsTrue(contracts.Reroll());
                }
            }
        }

        /// <summary>A save from before: what is only offered and pays too little is replaced once, the job that was taken goes on for the pay that was agreed.</summary>
        [Test]
        public void OldOffersThatAreTooEasyAreReplacedOnceAndTheJobThatWasTakenGoesOn()
        {
            var easy = Database().CombatAreas.SelectMany(a => a.Enemies).Where(e => !e.IsBoss && e.Level is >= 48 and < 70).Take(3).ToList();
            var data = Hunter(80).ToSaveData(DateTime.UtcNow);
            data.contractJobs = easy.Select((e, i) => new ContractEntry { enemyId = e.Id, goal = 200, marks = 7 * (i + 1), gold = 1000, xp = 5000, taken = i == 1, progress = i == 1 ? 90 : 0 }).ToList();
            var contracts = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), Database()).Contracts;
            contracts.Look();
            Assert.AreEqual((easy[1].Id, 200, 90, 14, 1000L, 5000L), (contracts.Current.EnemyId, contracts.Current.Goal, contracts.Current.Progress, contracts.Current.Marks, contracts.Current.Gold, contracts.Current.Xp));
            Assert.IsTrue(contracts.GiveBack());
            contracts.Look();
            var offers = contracts.Offered.ToList();
            Assert.AreEqual(3, offers.Count);
            foreach (var job in offers) Assert.GreaterOrEqual(contracts.EnemyOf(job).Level, 72);
            for (int i = 0; i < 20; i++) contracts.Look();
            CollectionAssert.AreEqual(offers, contracts.Offered, "looking again is no free roll");
        }

        /// <summary>With only the first places open there are fewer enemies: the jobs are the hardest of them, and looking again changes nothing.</summary>
        [Test]
        public void WithFewPlacesOpenThereAreStillJobs()
        {
            foreach (int level in new[] { 10, 15, 30, 60 })
            {
                UnityEngine.Random.InitState(level);
                var session = RaidSimulation.Crafted(Database(), level); // no kills, so most places are closed
                var contracts = session.Contracts;
                contracts.Look();
                Assert.AreEqual(3, contracts.Offered.Count, $"level {level}");
                Assert.AreEqual(3, contracts.Offered.Select(o => o.EnemyId).Distinct().Count());
                var offers = contracts.Offered.ToList();
                for (int i = 0; i < 20; i++) contracts.Look();
                CollectionAssert.AreEqual(offers, contracts.Offered, $"level {level}");
            }
        }

        [Test]
        public void GivingItBackLosesWhatWasDone()
        {
            var contracts = Hunter(45).Contracts;
            var job = contracts.Offered[2];
            contracts.Take(job);
            job.Progress = 20;
            Assert.IsTrue(contracts.GiveBack());
            Assert.IsNull(contracts.Current);
            Assert.AreEqual(0, job.Progress);
            CollectionAssert.Contains(contracts.Offered.ToList(), job);
        }

        [Test]
        public void WeakGearNeverMakesMarksCheaper()
        {
            var strong = Hunter(70);
            var weak = Hunter(70);
            weak.Equipment.Unequip("melee", EquipmentSlot.Tool, weak.Inventory);
            var enemy = Database().CombatAreas.SelectMany(a => a.Enemies).Where(e => !e.IsBoss && e.Level <= 70).OrderByDescending(e => e.Level).First();
            double PerHour(GameSession s) { var job = s.Contracts.Make(enemy, 80); return job.Marks / s.Contracts.HoursLeft(job); }
            Assert.Less(PerHour(weak), PerHour(strong));
            Assert.That(PerHour(strong), Is.InRange(8, 24), "marks an hour");
        }

        private static void Give(GameSession session, int marks)
        {
            var data = new SaveData { contractMarks = marks, contractGoods = new(), contractJobs = new() };
            session.Contracts.Restore(data);
        }

        [Test]
        public void EverythingInTheShopCanBeBoughtOnceAndPotionsAlways()
        {
            var session = Hunter(70);
            var contracts = session.Contracts;
            Assert.IsFalse(contracts.Buy(Contracts.Goods[0]), "no marks yet");
            Give(session, 5000);
            Assert.IsFalse(contracts.Buy(Contracts.Find("golden_eye_2")), "the first one first");
            long spent = 0;
            foreach (var good in Contracts.Goods)
            {
                Assert.IsNotEmpty(contracts.TextOf(good), good.Id);
                var item = contracts.ItemOf(good);
                long had = item != null ? session.Inventory.Count(item.Id) : 0;
                Assert.IsTrue(contracts.Buy(good), good.Id + ": " + contracts.WhyNot(good));
                spent += good.Price;
                Assert.AreEqual(5000 - spent, contracts.Marks);
                if (item != null) Assert.Greater(session.Inventory.Count(item.Id), had, good.Id);
                if (good.Id != Contracts.Potions) { Assert.IsTrue(contracts.Owns(good), good.Id); Assert.IsFalse(contracts.Buy(good), good.Id); }
            }
            Assert.IsTrue(contracts.Buy(Contracts.Find(Contracts.Potions)), "potions again and again");
            Assert.AreEqual(100, contracts.GoldenLuck);
            Assert.IsTrue(session.Wardrobe.Owns("monster_hunter_hat") && session.Wardrobe.Owns("hunter_green"));
        }

        [Test]
        public void TheCharmsAreNoBetterThanOthersOfTheirLevelAndSayWhereTheyComeFrom()
        {
            var db = Database();
            var session = Hunter(99);
            foreach (var (id, other) in new[] { ("hunters_compass", "gloamward_charm"), ("trophy_necklace", "emerald_necklace") })
            {
                var charm = db.FindItem(id);
                Assert.IsNotNull(charm, id);
                Assert.LessOrEqual(charm.CombatPower + charm.CombatGuard, db.FindItem(other).CombatPower + db.FindItem(other).CombatGuard, id);
                Assert.AreEqual(db.FindItem(other).RequiredSkillLevel, charm.RequiredSkillLevel);
                Assert.IsTrue(ItemRoutes.Sources(session, db, charm).Any(r => r.Text.Contains(Contracts.HunterName)), id);
            }
        }

        [Test]
        public void TheHunterLooksAreNeverSoldForGold()
        {
            var session = GameSession.CreateNew(0, "Rich", DateTime.UtcNow, Database());
            session.AddTestGold(1_000_000_000);
            foreach (var look in Wardrobe.HunterItems)
            {
                Assert.IsFalse(session.BuyLook(look.Id), look.Id);
                Assert.IsNotNull(Contracts.Find(look.Id));
                Assert.AreEqual(look, Wardrobe.Find(look.Id));
                if (look.IsDye) continue;
                Assert.IsNotNull(LookArt.Outfit(look.Id));
                for (int character = 0; character < 12; character++)
                    foreach (bool behind in new[] { false, true })
                        Assert.AreNotEqual(LookArt.FitOf("nothing", character, behind).Area, LookArt.FitOf(look.Id, character, behind).Area, "it sits on the head");
            }
        }

        [Test] public void AGuessOfTimeReadsWell() => Cases.Run(this);
        [Case(.02, "5 minutes")]
        [Case(.58, "35 minutes")]
        [Case(1, "1 hour")]
        [Case(1.34, "1 hour 20 minutes")]
        [Case(2.66, "2 hours 40 minutes")]
        private void AGuessOfTimeReadsWell(double hours, string text) => Assert.AreEqual(text, MainScreenController.AboutTime(hours));
    }
}
