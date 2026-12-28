using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Alchemy's cauldrons: filling, brewing beside other work and away, collecting, the shop's steps and older saves.</summary>
    public class CauldronTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private SkillAction Recipe(string id) => database.FindAction("alchemy." + id);

        private GameSession New(int level = 99, params string[] steps)
        {
            var session = GameSession.CreateNew(0, "Brewer", DateTime.UtcNow, database).WithoutPetLuck();
            session.Skills.SetXp("alchemy", XpTable.XpForLevel(level));
            foreach (string step in steps) session.Tools.Grant(ToolUpgrades.Find(database, step), database);
            return session;
        }

        private static void Stock(GameSession session, SkillAction recipe, int rounds)
        {
            foreach (var input in recipe.Ingredients) session.Inventory.Set(input.item.Id, (long)rounds * input.quantity);
        }

        private static GameSession Reload(GameSession session, SkillDatabase database, DateTime? at = null) =>
            GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(session.ToSaveData(at ?? DateTime.UtcNow))), database);

        [Test]
        public void AFillingTakesEverythingAtOnceAndGivesPotionsAndXpWhenItIsCollected()
        {
            var session = New(8);
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 130);
            long had = session.Inventory.Count(recipe.Item.Id), xp = session.Skills.GetXp("alchemy");
            Assert.AreEqual(Cauldrons.StartSize, session.Cauldrons.MostPotions(recipe), "no more than it holds");
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 500));
            foreach (var input in recipe.Ingredients) Assert.AreEqual(10 * input.quantity, session.Inventory.Count(input.item.Id), input.item.Id);
            Assert.AreEqual(CauldronAnswer.Busy, session.Cauldrons.Fill(0, recipe, 10));
            Assert.AreEqual(CauldronAnswer.NotYours, session.Cauldrons.Fill(1, recipe, 10), "only one is there from the start");

            var cauldron = session.Cauldrons.All[0];
            session.Cauldrons.Tick(Cauldrons.SecondsPerPotion * 60, false);
            Assert.AreEqual(60, cauldron.PotionsDone);
            Assert.AreEqual(CauldronState.Brewing, cauldron.State);
            session.Cauldrons.Tick(Cauldrons.SecondsPerPotion * 60, false);
            Assert.AreEqual(CauldronState.Ready, cauldron.State);
            Assert.AreEqual(1, session.Cauldrons.ReadyCount);
            Assert.AreEqual(had, session.Inventory.Count(recipe.Item.Id), "nothing before it is collected");
            long expected = session.Runner.ExperienceFor(recipe, 120), potions = session.Runner.OutputQuantityFor(recipe, 120);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            Assert.AreEqual(xp + expected, session.Skills.GetXp("alchemy"));
            Assert.AreEqual(had + potions, session.Inventory.Count(recipe.Item.Id));
            Assert.AreEqual(120, session.Statistics.ForSkill("alchemy").ActionsCompleted, "it counts as brewing");
            Assert.AreEqual(CauldronState.Empty, cauldron.State);
        }

        [Test]
        public void ItBrewsBesideOtherWorkAndTwiceAsFastWhileTheHeroBrewsByHand()
        {
            var session = New(8);
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 5000);
            session.Cauldrons.Fill(0, recipe, 100);
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("mining.stone")));
            session.TickAlchemy(500, true);
            Assert.AreEqual(5, session.Cauldrons.All[0].PotionsDone);
            Assert.IsTrue(session.Runner.TryStart(recipe));
            session.TickAlchemy(500, true);
            Assert.AreEqual(15, session.Cauldrons.All[0].PotionsDone);
            session.TickAlchemy(500, false); // his own work waits in a raid, so nobody tends the fire
            Assert.AreEqual(20, session.Cauldrons.All[0].PotionsDone);
        }

        [Test]
        public void TakingItOutEarlyGivesTheDonePotionsAndTheGoodsOfTheRestBack()
        {
            var session = New(8);
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 50);
            long had = session.Inventory.Count(recipe.Item.Id), potions = session.Runner.OutputQuantityFor(recipe, 20);
            session.Cauldrons.Fill(0, recipe, 50);
            session.Cauldrons.Tick(Cauldrons.SecondsPerPotion * 20.5, false);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            foreach (var input in recipe.Ingredients) Assert.AreEqual(30 * input.quantity, session.Inventory.Count(input.item.Id), input.item.Id);
            Assert.AreEqual(had + potions, session.Inventory.Count(recipe.Item.Id));
        }

        [Test]
        public void AgainCollectsAndFillsWithTheSame()
        {
            var session = New(30);
            var recipe = Recipe("batch_medium_health_potion"); // two potions a round
            Stock(session, recipe, 35);
            Assert.AreEqual(CauldronAnswer.NoRecipe, session.Cauldrons.Again(0));
            session.Cauldrons.Fill(0, recipe, 40);
            Assert.AreEqual(20, session.Cauldrons.All[0].Rounds);
            Assert.AreEqual(CauldronAnswer.Busy, session.Cauldrons.Again(0));
            session.Cauldrons.Tick(Cauldrons.SecondsPerPotion * 40, false);
            Assert.AreEqual(CauldronState.Ready, session.Cauldrons.All[0].State);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Again(0));
            Assert.AreEqual(30, session.Cauldrons.All[0].Potions, "as many as the goods still allow");
            Assert.AreEqual(40, session.Cauldrons.All[0].LastPotions, "the next time it asks for all of them again");
            session.Cauldrons.Tick(1e6, false);
            Assert.AreEqual(CauldronAnswer.NoMaterials, session.Cauldrons.Again(0));
            Assert.AreEqual(CauldronState.Empty, session.Cauldrons.All[0].State, "the potions are out all the same");
        }

        [Test]
        public void NothingIsBrewedWithoutLevelGoodsOrRoom()
        {
            var session = New(7);
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 10);
            Assert.AreEqual(CauldronAnswer.Locked, session.Cauldrons.Fill(0, recipe, 10));
            session.Skills.SetXp("alchemy", XpTable.XpForLevel(8));
            Assert.AreEqual(CauldronAnswer.NoRecipe, session.Cauldrons.Fill(0, database.FindAction("smithing.iron_bar"), 10));
            session.Inventory.Marks.Restore(new[] { "water_bucket" }, null);
            Assert.AreEqual(CauldronAnswer.NoMaterials, session.Cauldrons.Fill(0, recipe, 10), "locked goods are never used up");
            session.Inventory.Marks.Restore(null, null);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 10));
            session.Cauldrons.Tick(1e6, false);
            foreach (var item in database.AllItems.Where(i => i != recipe.Item).ToList())
                if (!session.Inventory.IsFull) session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Inventory.IsFull);
            Assert.AreEqual(CauldronAnswer.BankFull, session.Cauldrons.Collect(0));
            Assert.AreEqual(CauldronState.Ready, session.Cauldrons.All[0].State, "the potions wait");
        }

        [Test]
        public void TheTimeAwayCountsUpToFortyEightHoursAndIsTold()
        {
            var session = New(99, "up.alchemy.size.1", "up.alchemy.size.2", "up.alchemy.size.3", "up.alchemy.size.4", "up.alchemy.size.5", "up.alchemy.size.6",
                "up.alchemy.cauldron.1");
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 1000);
            session.Cauldrons.Fill(0, recipe, 50);
            session.Cauldrons.Fill(1, recipe, 500);
            var now = DateTime.UtcNow;
            var report = session.ApplyOfflineProgress(now.AddHours(-2), now);
            Assert.AreEqual(CauldronState.Ready, session.Cauldrons.All[0].State);
            Assert.AreEqual(72, session.Cauldrons.All[1].PotionsDone);
            Assert.AreEqual(1, report.CauldronsReady.Count);
            Assert.AreEqual((recipe.Item, 50, true), report.CauldronsReady[0]);
            session.Cauldrons.All[1].Done = 0;
            session.Cauldrons.All[1].Rounds = 5000;
            var again = session.ApplyOfflineProgress(now.AddDays(-30), now);
            Assert.AreEqual(48 * 36, session.Cauldrons.All[1].PotionsDone, "48 hours and not more");
            Assert.IsFalse(again.CauldronsReady.Single().now, "the first was ready before");
        }

        [Test]
        public void ASaveKeepsWhatBubbles()
        {
            var session = New(30, "up.alchemy.cauldron.1", "up.alchemy.fire.1");
            var recipe = Recipe("minor_health_potion");
            Stock(session, recipe, 100);
            session.Cauldrons.Fill(1, recipe, 30);
            session.Cauldrons.Tick(1000, false);
            var loaded = Reload(session, database);
            var (was, now) = (session.Cauldrons.All[1], loaded.Cauldrons.All[1]);
            Assert.AreEqual((was.Recipe, was.Rounds, was.LastRecipe, was.LastPotions), (now.Recipe, now.Rounds, now.LastRecipe, now.LastPotions));
            Assert.That(now.Done, Is.EqualTo(was.Done).Within(1e-6));
            Assert.AreEqual(2, loaded.Cauldrons.Count);
        }

        // ---- The shop ----

        [Test]
        public void TheShopSellsCauldronsSizeAndFireStrictlyInOrder()
        {
            var steps = ToolUpgrades.ForSkill(database, "alchemy").Where(u => !u.IsBankSpace).ToList();
            Assert.AreEqual(16, steps.Count);
            Assert.IsFalse(steps.Any(s => s.Id.StartsWith("tools.")), "Alchemy has no tools in the shop");
            foreach (var step in steps)
            {
                Assert.LessOrEqual(step.Materials.Count, 1, step.Id);
                foreach (var cost in step.Materials) Assert.IsNotNull(database.FindItem(cost.ItemId), step.Id);
                Assert.GreaterOrEqual(step.GoldCost, 5_000, $"{step.Id}: no step is a trifle");
                if (step.PreviousId == null) continue;
                var before = ToolUpgrades.Find(database, step.PreviousId);
                Assert.Greater(step.RequiredLevel, before.RequiredLevel, step.Id);
                Assert.Greater(step.GoldCost, before.GoldCost, step.Id);
                var skipper = New();
                skipper.AddTestGold(1_000_000_000);
                foreach (var cost in step.Materials) skipper.Inventory.Set(cost.ItemId, cost.Count);
                Assert.IsFalse(skipper.BuyToolUpgrade(step.Id), $"{step.Id} needs the step before");
            }
            var all = New(99, steps.Select(s => s.Id).ToArray());
            Assert.AreEqual((5, 500, 50), (all.Cauldrons.Count, all.Cauldrons.Size, all.Cauldrons.SpeedPercent));
            Assert.That(all.Cauldrons.SecondsPerPotionNow(false), Is.EqualTo(100 / 1.5).Within(.001));
            var recipe = Recipe("divine_health_potion");
            for (int i = 0; i < 5; i++)
            {
                Stock(all, recipe, 500);
                Assert.AreEqual(CauldronAnswer.Done, all.Cauldrons.Fill(i, recipe, 500), "each brews its own");
            }
        }

        [Test]
        public void NobodyLosesTheOldToolsOfAlchemy()
        {
            GameSession Load(params string[] owned)
            {
                var data = New().ToSaveData(DateTime.UtcNow);
                data.version = 18;
                data.gold = 1000;
                data.toolUpgradeIds.AddRange(owned);
                return GameSession.FromSave(0, data, database);
            }
            var one = Load("tools.alchemy.1", "tools.mining.1");
            Assert.IsTrue(one.Tools.Owns("up.alchemy.fire.1"));
            Assert.IsTrue(one.Tools.Owns("tools.mining.1"), "the other skills keep theirs");
            Assert.AreEqual(1000 + Math.Max(0, 36_000 - ToolUpgrades.Find(database, "up.alchemy.fire.1").GoldCost), one.Gold, "what the old step had cost more came back");
            Assert.AreEqual(1, one.LoadNotes.Count(n => n.Contains("cauldrons now instead of tools")));

            string[] every = Enumerable.Range(1, 4).Select(i => $"tools.alchemy.{i}").Concat(Enumerable.Range(1, 4).Select(i => $"up.alchemy.speed.{i}"))
                .Concat(Enumerable.Range(1, 5).Select(i => $"up.alchemy.double.{i}")).Concat(Enumerable.Range(1, 4).Select(i => $"up.alchemy.third.{i}")).ToArray();
            var all = Load(every);
            Assert.AreEqual((5, 500, 50), (all.Cauldrons.Count, all.Cauldrons.Size, all.Cauldrons.SpeedPercent), "17 old steps are all 16 new ones");
            Assert.GreaterOrEqual(all.Gold, 1000);
            var next = Reload(all, database);
            Assert.AreEqual(all.Gold, next.Gold, "only once");
            Assert.IsFalse(next.LoadNotes.Any(n => n.Contains("instead of tools")), "told only once");
        }

        [Test]
        public void AnOldSaveThatWasBrewingGoesOnBrewing()
        {
            var session = New(25);
            var recipe = Recipe("medium_health_potion");
            Stock(session, recipe, 2000);
            Assert.IsTrue(session.Runner.TryStart(recipe));
            var saved = DateTime.UtcNow.AddHours(-1);
            var data = session.ToSaveData(saved);
            data.version = 18;
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = saved.Ticks;
            data.items.RemoveAll(i => i.id == "water_bucket" || i.id == "small_empty_bottle"); // it knew neither
            var loaded = GameSession.FromSave(0, data, database);
            long before = loaded.Inventory.Count(recipe.Item.Id);
            var report = loaded.ApplyOfflineProgress(saved, DateTime.UtcNow);
            Assert.AreEqual(OfflineStopReason.StillRunning, report.StopReason);
            Assert.GreaterOrEqual(report.Completions, 1190);
            Assert.Greater(loaded.Inventory.Count(recipe.Item.Id), before + 1000);
            Assert.IsTrue(loaded.LoadNotes.Any(n => n.Contains("Ysolde lent you")));
        }

        // ---- The recipes ----

        [Test]
        public void EveryPotionNeedsWaterAndTheBottleOfItsSize()
        {
            var bottles = new[] { "small_empty_vial", "small_empty_bottle", "empty_bottle", "large_empty_bottle", "great_flask" };
            string[] sizes = { "tiny", "minor", "small", "medium", "large", "greater", "superior", "grand", "royal", "divine" };
            foreach (var recipe in database.Get("alchemy").Actions.Where(a => a.Category != "Work Gear"))
            {
                Assert.AreEqual(recipe.Quantity, recipe.Ingredients.Single(i => i.item.Id == "water_bucket").quantity, recipe.Id);
                var bottle = recipe.Ingredients.Single(i => bottles.Contains(i.item.Id));
                Assert.AreEqual(recipe.Quantity, bottle.quantity, recipe.Id);
                int size = Array.FindIndex(sizes, s => recipe.Item.Id == s + "_health_potion");
                if (size >= 0) Assert.AreEqual(bottles[size / 2], bottle.item.Id, $"{recipe.Id}: one bottle for two sizes");
                Assert.LessOrEqual(database.FindSourceAction(bottle.item.Id).RequiredLevel, recipe.RequiredLevel, $"{recipe.Id}: Smithing asks for no more than Alchemy");
            }
        }

        [Test]
        public void SomethingNewComesEveryFewLevels()
        {
            var levels = database.Get("alchemy").Actions.Where(a => a.Category != "Work Gear").Select(a => a.RequiredLevel).Distinct().OrderBy(l => l).ToList();
            for (int i = 1; i < levels.Count; i++) Assert.LessOrEqual(levels[i] - levels[i - 1], 5, $"after level {levels[i - 1]}");
            Assert.GreaterOrEqual(levels[^1], 95);
        }

        [Test]
        public void SandAndWaterAreMaterialsAndNoWayToLevel()
        {
            foreach (string id in new[] { "mining.sand_bucket", "herbalism.water_bucket" })
            {
                var action = database.FindAction(id);
                Assert.AreEqual((1, 3, 1), (action.RequiredLevel, action.Quantity, action.Xp), id);
                Assert.AreEqual(0, action.Item.BaseValue, id);
            }
        }

        /// <summary>A cauldron has its own fire: gear makes nobody's cauldron faster and finds no gear beside one, so its words name the work it is for.</summary>
        [Test]
        public void AlchemyGearSaysThatItIsForBrewingByHand()
        {
            StringAssert.Contains("your own brewing 5% faster", GearPerks.Describe(GearPerk.Speed, 5, Cauldrons.SkillId));
            StringAssert.Contains("by hand", GearPerks.Describe(GearPerk.Treasure, 25, Cauldrons.SkillId));
            Assert.AreEqual("5% faster", GearPerks.Describe(GearPerk.Speed, 5, "smithing"));
            StringAssert.Contains("while working", GearPerks.Describe(GearPerk.Treasure, 25, "smithing"));
        }

        [Test]
        public void ABrewingCauldronBubblesInsideItsPictureAndNothingJumps()
        {
            var now = new System.Collections.Generic.List<Pachari.UI.CauldronBubbles.Bubble>();
            var next = new System.Collections.Generic.List<Pachari.UI.CauldronBubbles.Bubble>();
            for (float t = 0f; t < 60f; t += .31f)
            {
                Pachari.UI.CauldronBubbles.Fill(t, 2, now);
                Pachari.UI.CauldronBubbles.Fill(t + .02f, 2, next);
                Assert.AreEqual(Pachari.UI.CauldronBubbles.Slots, now.Count);
                for (int i = 0; i < now.Count; i++)
                {
                    var bubble = now[i];
                    Assert.That(bubble.At.x, Is.InRange(.2f, .8f));
                    Assert.That(bubble.At.y, Is.InRange(.02f, .32f), "from the brew up into the steam, never over the pot");
                    Assert.Less(bubble.Radius, .045f);
                    if (next[i].Burst >= bubble.Burst) Assert.Less((next[i].At - bubble.At).magnitude, .03f);
                }
            }
        }
    }
}
