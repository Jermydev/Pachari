using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Everything a save remembers about an item by its name follows the item when that name is replaced.</summary>
    public class ReplacedItemListTests
    {
        private SkillDatabase database;
        private SaveData save;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            save = GameSession.CreateNew(-1, "Old", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
        }

        private GameSession Load() => GameSession.FromSave(-1, save, database);

        [Test]
        public void ALockStaysOnTheItemThatTookOver()
        {
            save.items.Add(new ItemCountEntry { id = "silkgrass", count = 7 });
            save.lockedItemIds = new List<string> { "silkgrass", "gold_helmet" };
            var session = Load();
            Assert.AreEqual(7, session.Inventory.Count("frostlace"));
            Assert.IsTrue(session.IsLocked("frostlace"));
            Assert.IsFalse(session.SellItem("frostlace", 7, database), "a locked item never sells");
            CollectionAssert.AreEqual(new[] { "frostlace" }, session.ToSaveData(DateTime.UtcNow).lockedItemIds, "nothing is left on a name that is gone");
        }

        [Test]
        public void SellingByItselfStaysOnTheItemThatTookOverUnlessThatIsLocked()
        {
            save.autoSellItemIds = new List<string> { "hemp_twine", "flax_twine" };
            save.lockedItemIds = new List<string> { "linen_thread" };
            var marks = Load().Inventory.Marks;
            CollectionAssert.AreEqual(new[] { "hemp_thread" }, marks.AutoSellIds);
            Assert.IsTrue(marks.IsLocked("linen_thread"));
        }

        [Test]
        public void APinnedItemGoalCarriesOnWithAsManyAsItIsWorthNow()
        {
            save.pinnedGoals = new List<string> { "1|flax_twine|100|0", "1|silkgrass|50|0", "1|frostlace|10|0" };
            CollectionAssert.AreEqual(new[] { ("linen_thread", 200), ("frostlace", 50) }, Load().Pins.Goals.Select(g => (g.Id, g.Target)));
        }

        [Test]
        public void WhatWasFoundCountsForTheItemThatTookOver()
        {
            save.statistics.foundItemIds.Add("starforged_bar");
            save.statistics.skills.Add(new SkillStatisticsData { skillId = "herbalism", foundItemIds = { "silkgrass" } });
            var found = Load().Statistics;
            Assert.IsTrue(found.HasFound("worldheart_bar"));
            CollectionAssert.Contains(found.ForSkill("herbalism").FoundItemIds, "frostlace");
            Assert.IsFalse(found.HasFound("silkgrass") || found.HasFound("starforged_bar"));
        }

        [Test]
        public void AWornItemThatGoesToTheBankIsTold()
        {
            save.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "starforged_sword" });
            var session = Load();
            Assert.AreEqual(1, session.Inventory.Count("worldheart_sword"));
            CollectionAssert.AreEqual(new[] { "Your Nightfall Sword needs Knight level 95, so it is in your bank now." }, session.LoadNotes);

            foreach (string skill in new[] { "melee", "smithing" }) save.skills.Add(new SkillXpEntry { id = skill, xp = XpTable.XpForLevel(99) });
            session = Load();
            Assert.AreEqual("worldheart_sword", session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            CollectionAssert.IsEmpty(session.LoadNotes.Where(n => !n.StartsWith("Mastery gives more now")), "still worn: nothing to tell");
        }
    }
}
