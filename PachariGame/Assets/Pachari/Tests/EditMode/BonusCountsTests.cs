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
    /// <summary>A bonus that a card promises counts wherever that work is done: at the cauldron, on the farm, behind a shield and while the game is closed.</summary>
    public class BonusCountsTests
    {
        private static readonly DateTime T0 = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New(string skill, int level)
        {
            var session = GameSession.CreateNew(0, "Tester", T0, database).WithoutPetLuck();
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            return session;
        }

        private GameSession Reopened(GameSession session)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = T0.Ticks;
            return GameSession.FromSave(0, data, database).WithoutPetLuck();
        }

        private void Choose(GameSession session, string skill, int tier, int option)
        {
            session.AddTestGold(10_000_000);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find(skill, tier), option), $"{skill} {tier}");
        }

        // ---- the words ----

        /// <summary>The library helps every gathering and crafting skill but Farming, so its card says so.</summary>
        [Test]
        public void TheLibrarySaysThatItIsNotForFarming()
        {
            var town = New("mining", 60).Town;
            town.Restore(new[] { new TownBuildingEntry { id = "library", level = 5 } });
            Assert.AreEqual(0, TownBonuses.SkillXpPercent(town, "farming"));
            Assert.Greater(TownBonuses.SkillXpPercent(town, "mining"), 0);
            StringAssert.Contains("not Farming", TownBonuses.Describe("library", 5));
        }

        // ---- the farm ----

        private long Growth(GameSession session) => session.Farming.GetPlot(0).growthDurationTicks;

        [Test]
        public void ACropThatPlantsItselfAgainTakesTheSpeedOfNow()
        {
            var session = New("farming", 9);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            long slow = Growth(session);
            session.Skills.SetXp("farming", XpTable.XpForLevel(90)); // four steps of Mastery make crops faster
            long fast = session.Farming.GrowthTicks(session.Farming.GetCrop("wheat"));
            Assert.Less(fast, slow);
            Assert.AreEqual(slow, Growth(session), "what grows already keeps its time");
            long ripe = session.Farming.GetPlot(0).nextHarvestUtcTicks;
            session.Farming.Tick(new DateTime(ripe, DateTimeKind.Utc));
            Assert.AreEqual((fast, ripe + fast), (Growth(session), session.Farming.GetPlot(0).nextHarvestUtcTicks));
        }

        [Test]
        public void TheFarmBringsAsMuchAwayAsWithTheGameOpen()
        {
            (long xp, long next) After(bool open)
            {
                var session = New("farming", 9);
                Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
                session.Skills.SetXp("farming", XpTable.XpForLevel(90));
                long before = session.Skills.GetXp("farming");
                if (open) for (int minute = 1; minute <= 600; minute++) session.Farming.Tick(T0.AddMinutes(minute));
                else session.Farming.Tick(T0.AddMinutes(600));
                return (session.Skills.GetXp("farming") - before, session.Farming.GetPlot(0).nextHarvestUtcTicks);
            }
            Assert.AreEqual(After(true).next, After(false).next);
            Assert.AreEqual(After(true).xp, After(false).xp, 25, "each harvest is rounded for itself");
        }

        // ---- the cauldron ----

        private (long gold, Dictionary<string, long> goods, long potions) Brewed(int tier, int option)
        {
            var session = New("alchemy", 99);
            session.GearDice = new System.Random(7);
            if (tier > 0) Choose(session, "alchemy", tier, option);
            var recipe = database.FindAction("alchemy.minor_health_potion");
            foreach (var input in recipe.Ingredients) session.Inventory.Set(input.item.Id, 0);
            long gold = session.Gold, potions = session.Inventory.Count(recipe.Item.Id);
            for (int filling = 0; filling < 40; filling++)
            {
                foreach (var input in recipe.Ingredients) session.Inventory.PutBack(input.item.Id, 120L * input.quantity);
                Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 120));
                session.Cauldrons.Tick(Cauldrons.SecondsPerPotion * 121, false);
                Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            }
            return (session.Gold - gold, recipe.Ingredients.ToDictionary(i => i.item.Id, i => session.Inventory.Count(i.item.Id) / i.quantity), session.Inventory.Count(recipe.Item.Id) - potions);
        }

        [Test]
        public void TheGoldOfAGoodTraderComesFromTheCauldronToo()
        {
            var trader = MasteryChoiceCatalog.Find("alchemy", 4);
            int percent = trader.Second.Amount;
            Assert.AreEqual(GearPerk.Gold, trader.Second.Perk);
            var (gold, _, potions) = Brewed(4, 2);
            int worth = database.FindAction("alchemy.minor_health_potion").Item.BaseValue;
            Assert.AreEqual(potions * (double)worth * percent / 100, gold, 1);
            Assert.AreEqual(0, Brewed(4, 1).gold, "and nobody else is paid");
        }

        [Test]
        public void ARoundThatNeedsNoMaterialsGivesThemBackFromTheCauldron()
        {
            var saver = MasteryChoiceCatalog.Find("alchemy", 2);
            Assert.AreEqual(GearPerk.Save, saver.First.Perk);
            var goods = Brewed(2, 1).goods;
            double expected = 40 * 120 * saver.First.Amount / 100.0;
            Assert.AreEqual(1, goods.Values.Distinct().Count(), "all the goods of a round or none");
            Assert.That(goods.Values.First(), Is.EqualTo(expected).Within(expected * .35));
            Assert.IsTrue(Brewed(2, 2).goods.Values.All(n => n == 0), "without the bonus nothing comes back");
        }

        // ---- the game closed ----

        /// <summary>The bonus of the camp's tasks runs on while the game is closed. So it helps the work of that time, exactly as long as it lasts.</summary>
        [Test]
        public void TheCampBonusHelpsAwayForExactlyItsMinutes()
        {
            const double Bonus = 1800;
            long Mined(bool bonus, double seconds)
            {
                var session = New("mining", 60);
                Assert.IsTrue(session.Runner.TryStart(database.FindAction("mining.stone")));
                var data = session.ToSaveData(T0);
                data.lastSavedUtcTicks = data.clockMarkUtcTicks = T0.Ticks;
                data.campGoalBonusSeconds = bonus ? (float)Bonus : 0;
                var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database).WithoutPetLuck();
                long before = back.Skills.GetXp("mining");
                back.ApplyOfflineProgress(T0, T0.AddSeconds(seconds));
                Assert.AreEqual(bonus ? Math.Max(0, Bonus - seconds) : 0, back.Goals.BonusSecondsLeft, 1);
                return back.Skills.GetXp("mining") - before;
            }
            int others = New("mining", 60).XpBonusSources("mining").Sum(s => s.percent);
            double more = CampGoals.BonusXpPercent / (100.0 + others);
            Assert.That(Mined(true, 900) / (double)Mined(false, 900), Is.EqualTo(1 + more).Within(.005), "all of it with the bonus");
            long half = Mined(true, 1800) - Mined(false, 1800), later = Mined(true, 6000) - Mined(false, 6000);
            Assert.Greater(half, 0);
            Assert.That(later, Is.EqualTo(half).Within(half * .02 + 20), "nothing more after it is over");
        }
    }
}
