using NUnit.Framework;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    public class ActionRunnerTests
    {
        private SkillDefinition mining;
        private ItemDefinition stone, coal;
        private SkillAction mineStone, mineCoal;
        private PlayerSkills skills;
        private Inventory inventory;
        private ActionRunner runner;

        [SetUp]
        public void SetUp()
        {
            mining = ScriptableObject.CreateInstance<SkillDefinition>();
            mining.EditorInit("mining", "Mining", SkillGroup.Gathering, "");
            stone = ScriptableObject.CreateInstance<ItemDefinition>();
            stone.EditorInit("stone", "Stone", 1);
            coal = ScriptableObject.CreateInstance<ItemDefinition>();
            coal.EditorInit("coal", "Coal", 3);
            mineStone = ScriptableObject.CreateInstance<SkillAction>();
            mineStone.EditorInit("mining.stone", "Mine Stone", mining, 1, 3f, 5, stone);
            mineCoal = ScriptableObject.CreateInstance<SkillAction>();
            mineCoal.EditorInit("mining.coal", "Mine Coal", mining, 10, 3.5f, 12, coal);

            skills = new PlayerSkills();
            inventory = new Inventory();
            runner = new ActionRunner(skills, inventory);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(mineStone);
            Object.DestroyImmediate(mineCoal);
            Object.DestroyImmediate(stone);
            Object.DestroyImmediate(coal);
            Object.DestroyImmediate(mining);
        }

        [Test]
        public void LockedActionCannotStart()
        {
            Assert.IsFalse(runner.TryStart(mineCoal));
            Assert.IsNull(runner.Current);
        }

        [Test]
        public void ActionUnlocksAtRequiredLevel()
        {
            skills.AddXp("mining", XpTable.XpForLevel(10));
            Assert.IsTrue(runner.TryStart(mineCoal));
            Assert.AreEqual(mineCoal, runner.Current);
        }

        [Test]
        public void NothingHappensBeforeTheDurationPasses()
        {
            runner.TryStart(mineStone);
            Assert.AreEqual(0, runner.Tick(2.9f));
            Assert.AreEqual(0, inventory.Count("stone"));
            Assert.AreEqual(0, skills.GetXp("mining"));
        }

        [Test]
        public void CompletionGivesXpAndItems()
        {
            runner.TryStart(mineStone);
            Assert.AreEqual(1, runner.Tick(3f));
            Assert.AreEqual(1, inventory.Count("stone"));
            Assert.AreEqual(5, skills.GetXp("mining"));
        }

        [Test]
        public void LeftoverTimeCarriesIntoTheNextCompletion()
        {
            runner.TryStart(mineStone);
            runner.Tick(2f);
            Assert.AreEqual(1, runner.Tick(2f));
            Assert.AreEqual(1f, runner.Elapsed, 1e-4f);
        }

        [Test]
        public void LargeTimeStepCompletesManyTimes()
        {
            runner.TryStart(mineStone);
            Assert.AreEqual(100, runner.Tick(300f));
            Assert.AreEqual(100, inventory.Count("stone"));
            Assert.AreEqual(500, skills.GetXp("mining"));
        }

        [Test]
        public void StopClearsTheAction()
        {
            runner.TryStart(mineStone);
            runner.Tick(1f);
            runner.Stop();
            Assert.IsNull(runner.Current);
            Assert.AreEqual(0, runner.Tick(10f));
        }

        [Test]
        public void InventoryRemoveFailsWhenShort()
        {
            inventory.Add("stone", 3);
            Assert.IsFalse(inventory.TryRemove("stone", 5));
            Assert.AreEqual(3, inventory.Count("stone"));
            Assert.IsTrue(inventory.TryRemove("stone", 3));
            Assert.AreEqual(0, inventory.Count("stone"));
        }

        [Test]
        public void RecipeReportsExactConsumedAndGainedItems()
        {
            var recipe = ScriptableObject.CreateInstance<SkillAction>();
            recipe.EditorInit("mining.refine", "Refine Stone", mining, 1, 2f, 7, stone, 3);
            recipe.EditorSetRecipe(new[] { new RecipeIngredient(coal, 2) });
            recipe.EditorSetByproducts(new[] { new RecipeIngredient(coal, 1) });
            inventory.Add("coal", 2);
            IReadOnlyDictionary<string, ActionResourceDelta> reported = null;
            int completed = 0;
            runner.ResourcesChanged += (_, count, changes) => { completed = count; reported = changes; };

            Assert.IsTrue(runner.TryStart(recipe));
            Assert.AreEqual(1, runner.Tick(2f));

            Assert.AreEqual(1, completed);
            Assert.AreEqual(1, inventory.Count("coal"));
            Assert.AreEqual(3, inventory.Count("stone"));
            Assert.AreEqual(2, reported["coal"].Consumed);
            Assert.AreEqual(1, reported["coal"].Gained);
            Assert.AreEqual(3, reported["stone"].Gained);
            Assert.AreEqual(7, skills.GetXp("mining"));
            Object.DestroyImmediate(recipe);
        }

        [Test]
        public void RunnerPreviewCalculationsMatchBaseRecipeData()
        {
            Assert.AreEqual(mineStone.Duration, runner.DurationFor(mineStone));
            Assert.AreEqual(mineStone.Xp, runner.ExperienceFor(mineStone));
            Assert.AreEqual(mineStone.Quantity, runner.OutputQuantityFor(mineStone, mineStone.Quantity));
        }

        [Test]
        public void SilentBankTransferDoesNotRaiseNewItemNotification()
        {
            int added = 0;
            int changed = 0;
            inventory.ItemAdded += (_, _, _) => added++;
            inventory.Changed += (_, _) => changed++;

            Assert.IsTrue(inventory.Add("stone", 2));
            Assert.IsTrue(inventory.AddSilently("stone", 1));

            Assert.AreEqual(3, inventory.Count("stone"));
            Assert.AreEqual(1, added);
            Assert.AreEqual(2, changed);
        }
    }
}
