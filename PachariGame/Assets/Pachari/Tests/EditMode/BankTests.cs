using System;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pachari.Tests
{
    public class BankTests
    {
        private SkillDefinition mining;
        private ItemDefinition stone;
        private SkillAction mineStone;

        [SetUp]
        public void SetUp()
        {
            mining = ScriptableObject.CreateInstance<SkillDefinition>();
            mining.EditorInit("mining", "Mining", SkillGroup.Gathering, "");
            stone = ScriptableObject.CreateInstance<ItemDefinition>();
            stone.EditorInit("stone", "Stone", 1);
            mineStone = ScriptableObject.CreateInstance<SkillAction>();
            mineStone.EditorInit("mining.stone", "Mine Stone", mining, 1, 3f, 5, stone);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(mineStone);
            Object.DestroyImmediate(stone);
            Object.DestroyImmediate(mining);
        }

        private static Inventory FullBank(int capacity = 3)
        {
            var bank = new Inventory(capacity);
            for (int i = 0; i < capacity; i++) bank.Add($"junk{i}", 1);
            return bank;
        }

        [Test]
        public void BankHas60SlotsByDefault()
        {
            Assert.AreEqual(60, new Inventory().Capacity);
        }

        [Test]
        public void EachDifferentItemUsesOneSlotAndStacksAreUnlimited()
        {
            var bank = new Inventory();
            bank.Add("stone", 1_000_000);
            bank.Add("stone", 5);
            bank.Add("coal", 1);
            Assert.AreEqual(2, bank.UsedSlots);
            Assert.AreEqual(1_000_005, bank.Count("stone"));
        }

        [Test]
        public void FullBankRefusesNewItemsButStacksExisting()
        {
            var bank = FullBank();
            Assert.IsTrue(bank.IsFull);
            Assert.IsFalse(bank.Add("stone", 1));
            Assert.AreEqual(0, bank.Count("stone"));
            Assert.IsTrue(bank.Add("junk0", 10));
            Assert.AreEqual(11, bank.Count("junk0"));
        }

        [Test]
        public void SlotsKeepTheOrderItemsWereFirstGained()
        {
            var bank = new Inventory();
            bank.Add("coal", 1);
            bank.Add("stone", 1);
            bank.Add("coal", 1);
            CollectionAssert.AreEqual(new[] { "coal", "stone" }, bank.Slots);
        }

        [Test]
        public void RemovingTheLastOfAnItemFreesItsSlot()
        {
            var bank = FullBank();
            Assert.IsTrue(bank.TryRemove("junk1", 1));
            Assert.IsFalse(bank.IsFull);
            Assert.IsTrue(bank.Add("stone", 1));
        }

        [Test]
        public void CannotStartGatheringANewItemWhenBankIsFull()
        {
            var bank = FullBank();
            var runner = new ActionRunner(new PlayerSkills(), bank);
            Assert.IsFalse(runner.HasRoomFor(mineStone));
            Assert.IsFalse(runner.TryStart(mineStone));
        }

        [Test]
        public void ActionStopsWhenBankFillsUp()
        {
            var bank = new Inventory(2);
            var runner = new ActionRunner(new PlayerSkills(), bank);
            Assert.IsTrue(runner.TryStart(mineStone));
            bank.Add("junk0", 1);
            bank.Add("junk1", 1);

            SkillAction blocked = null;
            runner.BankFull += a => blocked = a;
            Assert.AreEqual(0, runner.Tick(3));
            Assert.IsNull(runner.Current);
            Assert.AreEqual(mineStone, blocked);
        }

        [Test]
        public void OfflineReportsAFullBank()
        {
            var skills = new PlayerSkills();
            var bank = new Inventory(1);
            var runner = new ActionRunner(skills, bank);
            runner.TryResume(mineStone, 0);
            bank.Add("junk0", 1);
            var t0 = new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc);
            var report = OfflineProgress.Apply(runner, skills, bank, t0, t0.AddHours(1));
            Assert.IsTrue(report.BankFull);
            Assert.AreEqual(0, report.Completions);
        }

        [Test]
        public void LoadingKeepsItemsEvenPastTheLimit()
        {
            var bank = new Inventory(1);
            bank.Set("a", 1);
            bank.Set("b", 2);
            Assert.AreEqual(2, bank.UsedSlots);
            Assert.AreEqual(2, bank.Count("b"));
        }

        [Test]
        public void ShortCountsFitInASlot()
        {
            Assert.AreEqual("9,999", BankView.ShortCount(9_999));
            Assert.AreEqual("74.1K", BankView.ShortCount(74_057));
            Assert.AreEqual("1.25M", BankView.ShortCount(1_250_000));
        }
    }
}
