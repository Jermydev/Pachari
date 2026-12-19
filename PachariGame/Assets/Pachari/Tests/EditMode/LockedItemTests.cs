using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A locked item is never used up without asking: not by shop upgrades, eating or crafting.</summary>
    public class LockedItemTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession Player() => GameSession.CreateNew(0, "Locker", DateTime.UtcNow, database);

        [Test]
        public void AShopUpgradeWillNotUseALockedStack()
        {
            var session = Player();
            session.Skills.SetXp("mining", XpTable.XpForLevel(30));
            session.AddTestGold(1_000_000);
            session.Inventory.Set("quartz", 30);
            session.Inventory.Set("crystal_shard", 10);
            var upgrade = ToolUpgrades.Find(database, "tools.mining.1");
            Assert.IsEmpty(session.MissingFor(upgrade), "all there");

            session.Inventory.Marks.SetLocked("quartz", true);
            CollectionAssert.Contains(session.MissingFor(upgrade), "Quartz is locked");
            Assert.IsFalse(session.BuyToolUpgrade("tools.mining.1"));
            Assert.AreEqual(30, session.Inventory.Count("quartz"));
            Assert.AreEqual(1_000_000, session.Gold);

            session.Inventory.Marks.SetLocked("quartz", false);
            Assert.IsTrue(session.BuyToolUpgrade("tools.mining.1"));
            Assert.AreEqual(0, session.Inventory.Count("quartz"));
        }

        [Test]
        public void ALockedMealIsNotEaten()
        {
            var session = Player();
            var meal = database.AllItems.First(i => i.HasSkillBuff);
            session.Inventory.Set(meal.Id, 3);
            session.Inventory.Marks.SetLocked(meal.Id, true);
            Assert.IsFalse(session.ConsumeFood(meal.Id, database));
            Assert.AreEqual(3, session.Inventory.Count(meal.Id));
            session.Inventory.Marks.SetLocked(meal.Id, false);
            Assert.IsTrue(session.ConsumeFood(meal.Id, database));
            Assert.AreEqual(2, session.Inventory.Count(meal.Id));
        }

        [Test]
        public void ACraftWillNotUseALockedIngredientAndSaysWhich()
        {
            var session = Player();
            var action = database.FindAction("smithing.copper_bar");
            session.Skills.SetXp("smithing", XpTable.XpForLevel(10));
            session.Inventory.Set("copper_ore", 100);
            session.Inventory.Set("coal", 100);
            Assert.IsTrue(session.Runner.HasMaterials(action));
            Assert.IsNull(session.Runner.LockedMaterial(action));

            session.Inventory.Marks.SetLocked("coal", true);
            Assert.IsFalse(session.Runner.HasMaterials(action));
            Assert.IsFalse(session.Runner.TryStart(action));
            Assert.AreEqual("Coal", session.Runner.LockedMaterial(action));
            Assert.AreEqual(0, session.Runner.CompletionsPossible(action, out _));

            // A craft already running stops instead of eating the locked stack.
            session.Inventory.Marks.SetLocked("coal", false);
            Assert.IsTrue(session.Runner.TryStart(action));
            session.Inventory.Marks.SetLocked("coal", true);
            bool stopped = false;
            session.Runner.MaterialsMissing += _ => stopped = true;
            session.Runner.Tick(action.Duration * 3);
            Assert.IsTrue(stopped);
            Assert.AreEqual(100, session.Inventory.Count("coal"));
            Assert.AreEqual(100, session.Inventory.Count("copper_ore"));
        }

        [Test]
        public void ALockedFishIsLeftAloneWhenAnyFishWillDo()
        {
            var session = Player();
            var action = database.Skills.SelectMany(s => s.Actions).First(a => a != null && a.Ingredients.Any(i => i.IsAnyFish));
            var need = action.Ingredients.First(i => i.IsAnyFish);
            var fish = database.FishOfTier(need.fishTier)[0];
            session.Inventory.Set(fish.Id, 500);
            Assert.Greater(database.CountUsable(session.Inventory, need), 0);
            session.Inventory.Marks.SetLocked(fish.Id, true);
            Assert.AreEqual(0, database.CountUsable(session.Inventory, need));
            Assert.IsFalse(database.TryTake(session.Inventory, need, 1));
            Assert.AreEqual(500, session.Inventory.Count(fish.Id));
            Assert.AreEqual(fish.DisplayName, database.LockedIngredient(session.Inventory, need));
        }
    }
}
