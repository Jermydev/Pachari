using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Equipment bonuses are cached per skill; these check the cache follows every gear change.</summary>
    public class EquipmentTests
    {
        private SkillDefinition mining;
        private ItemDefinition helmet, pickaxe, betterPickaxe;
        private SkillDatabase database;
        private Inventory inventory;
        private EquipmentLoadout loadout;

        [SetUp]
        public void SetUp()
        {
            helmet = Item("mining_helmet", EquipmentSlot.Helmet, 5, 0, 0);
            pickaxe = Item("iron_pickaxe", EquipmentSlot.Tool, 0, 10, 5);
            betterPickaxe = Item("steel_pickaxe", EquipmentSlot.Tool, 0, 20, 10);
            mining = ScriptableObject.CreateInstance<SkillDefinition>();
            mining.EditorInit("mining", "Mining", SkillGroup.Gathering, "");
            mining.EditorSetEquipment(new[] { helmet, pickaxe, betterPickaxe });
            database = ScriptableObject.CreateInstance<SkillDatabase>();
            database.EditorSetSkills(new[] { mining });

            inventory = new Inventory();
            inventory.Add(helmet.Id, 1);
            inventory.Add(pickaxe.Id, 1);
            inventory.Add(betterPickaxe.Id, 1);
            loadout = new EquipmentLoadout();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(database);
            Object.DestroyImmediate(mining);
            Object.DestroyImmediate(helmet);
            Object.DestroyImmediate(pickaxe);
            Object.DestroyImmediate(betterPickaxe);
        }

        private static ItemDefinition Item(string id, EquipmentSlot slot, int xp, int speed, int yield)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.EditorInitEquipment(id, id, 10, "mining", slot, xp, speed, yield);
            return item;
        }

        [Test]
        public void BonusesFollowEquipSwapAndUnequip()
        {
            Assert.AreEqual(0, loadout.ActionSpeedBonusPercent("mining", database), "nothing equipped");

            Assert.IsTrue(loadout.TryEquip("mining", EquipmentSlot.Tool, pickaxe, inventory));
            Assert.IsTrue(loadout.TryEquip("mining", EquipmentSlot.Helmet, helmet, inventory));
            Assert.AreEqual(10, loadout.ActionSpeedBonusPercent("mining", database));
            Assert.AreEqual(5, loadout.SkillXpBonusPercent("mining", database));
            Assert.AreEqual(5, loadout.YieldBonusPercent("mining", database));

            Assert.IsTrue(loadout.TryEquip("mining", EquipmentSlot.Tool, betterPickaxe, inventory), "swap tools");
            Assert.AreEqual(20, loadout.ActionSpeedBonusPercent("mining", database));
            Assert.AreEqual(10, loadout.YieldBonusPercent("mining", database));
            Assert.AreEqual(1, inventory.Count(pickaxe.Id), "the old tool is back in the bank");

            Assert.IsTrue(loadout.Unequip("mining", EquipmentSlot.Tool, inventory));
            Assert.AreEqual(0, loadout.ActionSpeedBonusPercent("mining", database));
            Assert.AreEqual(5, loadout.SkillXpBonusPercent("mining", database), "the helmet stays on");
        }

        [Test]
        public void BonusesAreKeptPerSkill()
        {
            Assert.IsTrue(loadout.TryEquip("mining", EquipmentSlot.Tool, pickaxe, inventory));
            Assert.AreEqual(10, loadout.ActionSpeedBonusPercent("mining", database));
            Assert.AreEqual(0, loadout.ActionSpeedBonusPercent("fishing", database), "mining gear does nothing for fishing");
        }

        [Test]
        public void RestoredGearCountsTowardBonuses()
        {
            Assert.AreEqual(0, loadout.YieldBonusPercent("mining", database));
            Assert.IsTrue(loadout.Restore("mining", EquipmentSlot.Tool, betterPickaxe.Id, database));
            Assert.AreEqual(10, loadout.YieldBonusPercent("mining", database));
        }
    }
}
