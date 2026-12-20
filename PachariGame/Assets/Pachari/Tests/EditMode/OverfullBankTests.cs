using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// An old save can hold more kinds of items than the bank has slots. Nothing new fits then, but whatever only adds to
    /// stacks the bank holds already has to go on as normal.
    /// </summary>
    public class OverfullBankTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Full", DateTime.UtcNow, database);
            foreach (var skill in database.Skills.Where(s => s != null)) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            // Every kind of item there is: far more than there are slots.
            foreach (var item in database.AllItems) session.Inventory.Set(item.Id, 100);
            Assert.Greater(session.Inventory.UsedSlots, session.Inventory.Capacity);
        }

        [Test]
        public void HuntingGoesOn()
        {
            var hunt = database.Get("hunting").Actions.First(a => a != null && a.Byproducts.Count > 0 && session.Runner.HasTool(a) && session.Runner.HasMaterials(a));
            Assert.IsTrue(session.Runner.TryStart(hunt));
        }

        [Test]
        public void CropsAreHarvested()
        {
            var crop = session.Farming.Crops.First();
            var planted = DateTime.UtcNow;
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, planted));
            long before = session.Inventory.Count(crop.ProduceItem.Id);
            session.Farming.Tick(planted.AddHours(crop.GrowthHours + 1));
            Assert.Greater(session.Inventory.Count(crop.ProduceItem.Id), before);
        }

        [Test]
        public void TheLastHarvestOfAPlotComesInWithItsSeed()
        {
            var crop = session.Farming.Crops.First(c => c.SeedReturn > 0);
            var planted = DateTime.UtcNow;
            session.Farming.SetReplant(0, false);
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, planted));
            long before = session.Inventory.Count(crop.ProduceItem.Id);
            session.Farming.Tick(planted.AddHours(crop.GrowthHours + 1));
            Assert.Greater(session.Inventory.Count(crop.ProduceItem.Id), before);
        }

        [Test]
        public void TheLastChestStaysClosedWhileItsLootHasNoPlace()
        {
            var chest = database.AllItems.First(i => i.IsChest && i.ChestLoot.Count > 1);
            var loot = chest.ChestLoot.Select(d => d.item).First(i => i != null && i != chest);
            session.Inventory.Set(loot.Id, 0);
            session.Inventory.Set(chest.Id, 1);
            // Opening it frees one slot, but the bank still holds more than it has slots: the loot would be gone.
            Assert.Greater(session.Inventory.UsedSlots - 1, session.Inventory.Capacity);
            Assert.IsNull(session.Open(chest.Id));
            Assert.AreEqual(1, session.Inventory.Count(chest.Id));
        }

        [Test]
        public void QuestRewardsArePaid()
        {
            var quest = session.Quests.Definitions.First(q => q.ItemRewards.Count > 0);
            session.Quests.Restore(new[] { new Pachari.Save.QuestProgressEntry { id = quest.Id, accepted = true, progress = quest.Goal } });
            Assert.IsTrue(session.Quests.TryClaim(quest.Id), session.Quests.LastMessage);
        }

        [Test]
        public void ChestsOpen()
        {
            var chest = database.AllItems.First(i => i.IsChest);
            Assert.IsNotNull(session.Open(chest.Id));
        }

        [Test]
        public void SomethingNewStillDoesNotFit()
        {
            var crop = session.Farming.Crops.First();
            session.Inventory.Set(crop.ProduceItem.Id, 0);
            var planted = DateTime.UtcNow;
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, planted));
            session.Farming.Tick(planted.AddHours(crop.GrowthHours + 1));
            Assert.AreEqual(0, session.Inventory.Count(crop.ProduceItem.Id));
        }
    }
}
