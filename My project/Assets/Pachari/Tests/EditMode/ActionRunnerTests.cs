using NUnit.Framework;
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
    }
}
