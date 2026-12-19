using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pachari.Tests
{
    public class ItemSetTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Sets", DateTime.UtcNow, database);

        [Test]
        public void SetsAreMadeFromTheGameAndEveryItemInThemIsObtainable()
        {
            var sets = ItemSetCatalog.Build(database);
            Assert.That(sets.Count, Is.InRange(60, 140));
            CollectionAssert.AllItemsAreUnique(sets.Select(s => s.Id));
            CollectionAssert.AllItemsAreUnique(sets.Select(s => s.Name));
            // The item library files every item that has no known source under "needs review".
            var review = new HashSet<string>(ItemCatalog.Build(database).First(c => c.Key == ItemCatalog.ReviewKey).Items.Select(i => i.Id));
            foreach (var set in sets)
            {
                Assert.GreaterOrEqual(set.ItemIds.Count, 2, set.Id);
                StringAssert.DoesNotContain("-", set.Name, "no dashes as punctuation in " + set.Id);
                foreach (string id in set.ItemIds)
                {
                    Assert.IsNotNull(database.FindItem(id), $"{set.Id}: {id} exists");
                    Assert.IsFalse(review.Contains(id), $"{set.Id}: {id} has no known source");
                }
            }
        }

        [Test]
        public void RewardsGrowWithLevelAndOnlyBigSetsGiveATitle()
        {
            var sets = ItemSetCatalog.Build(database);
            foreach (var set in sets)
            {
                Assert.That(set.GoldReward, Is.InRange(100, 120000), set.Id);
                Assert.AreEqual(set.ItemIds.Count >= ItemSet.TitleSize, set.Title != null, set.Id);
            }
            Assert.Less(sets.First(s => s.Id == "armour.10").GoldReward, sets.First(s => s.Id == "armour.90").GoldReward);
        }

        [Test]
        public void ANewProfileHasNoFinishedSetAndAFinishedOneIsPaidOnce()
        {
            var session = New();
            session.ItemSets.Check(); // the quiet first check
            Assert.AreEqual(0, session.ItemSets.DoneCount);
            var set = session.ItemSets.All.First(s => s.Id == "woodcutting.main");
            foreach (string id in set.ItemIds.Take(set.ItemIds.Count - 1)) session.Inventory.Add(id, 1);
            session.ItemSets.Check();
            Assert.AreEqual(0, session.ItemSets.DoneCount, "One short");
            IReadOnlyList<ItemSet> told = null;
            session.ItemSets.Finished += (finished, _) => told = finished;
            long gold = session.Gold;
            session.Inventory.Add(set.ItemIds.Last(), 1);
            session.ItemSets.Check();
            session.ItemSets.Check();
            Assert.IsTrue(session.ItemSets.IsDone(set.Id));
            Assert.AreEqual(gold + set.GoldReward, session.Gold, "Paid once");
            Assert.AreEqual(set.Id, told.Single().Id);
            Assert.Contains(set.Title, session.ItemSets.Titles.ToList());
        }

        [Test]
        public void TheCheckEverySecondMakesNoGarbage()
        {
            var session = New();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(60));
            foreach (var skill in database.Skills)
                foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                    if (database.AllItems.FirstOrDefault(i => i.IsEquipment && i.Fits(skill.Id, slot) && i.RequiredSkillLevel <= 60) is { } item)
                    { session.Inventory.Set(item.Id, 1); session.Equipment.TryEquip(skill.Id, slot, item, session.Inventory, 99); }
            Assert.Greater(session.Equipment.All.Count(), 20);
            for (int i = 0; i < 2; i++) { session.ItemSets.Check(); session.Titles.Check(); }
            Assert.That(() => { session.ItemSets.Check(); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { for (int i = 0; i < 60; i++) _ = session.CampStyle; }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AWornItemCountsAsFoundForItsSet()
        {
            var session = New();
            var item = database.AllItems.First(i => i.IsEquipment && i.Fits("melee", EquipmentSlot.Tool) && i.RequiredSkillLevel <= 1);
            Assert.IsFalse(session.Equipment.Wears(item.Id));
            session.Inventory.Set(item.Id, 1); // as from an old save: never noted as found
            Assert.IsTrue(session.Equipment.TryEquip("melee", EquipmentSlot.Tool, item, session.Inventory, 99));
            Assert.IsTrue(session.Equipment.Wears(item.Id) && session.ItemSets.Has(item.Id));
            Assert.IsTrue(session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory));
            Assert.IsFalse(session.Equipment.Wears(item.Id));
        }

        [Test]
        public void SetsFinishedAtTheSameTimeShareOneMessage()
        {
            var session = New();
            session.ItemSets.Check();
            int messages = 0, total = 0;
            session.ItemSets.Finished += (finished, _) => { messages++; total = finished.Count; };
            foreach (var set in session.ItemSets.All.Where(s => s.Id.StartsWith("armour.1", StringComparison.Ordinal)))
                foreach (string id in set.ItemIds) session.Inventory.Add(id, 1);
            session.ItemSets.Check();
            Assert.AreEqual(1, messages);
            Assert.Greater(total, 1);
        }

        [Test]
        public void AnOlderProfileGetsWhatItEarnedInOneQuietSummary()
        {
            var old = New();
            var set = old.ItemSets.All.First(s => s.Id == "farming.seeds");
            foreach (string id in set.ItemIds) { old.Inventory.Add(id, 1); old.Inventory.TryRemove(id, 1); } // found once, gone now
            var save = old.ToSaveData(DateTime.UtcNow);
            Assert.IsEmpty(save.itemSetsDone, "Nothing was ever marked finished");

            var loaded = GameSession.FromSave(0, save, database);
            int summaries = 0, finishedMessages = 0; long paid = 0; int counted = 0;
            loaded.ItemSets.CaughtUp += (n, gold) => { summaries++; counted = n; paid = gold; };
            loaded.ItemSets.Finished += (_, _) => finishedMessages++;
            long before = loaded.Gold;
            loaded.ItemSets.Check();
            loaded.ItemSets.Check();
            Assert.AreEqual(1, summaries);
            Assert.AreEqual(0, finishedMessages);
            Assert.GreaterOrEqual(counted, 1);
            Assert.AreEqual(before + paid, loaded.Gold);
            Assert.IsTrue(loaded.ItemSets.IsDone(set.Id));
        }

        [Test]
        public void FinishedSetsSurviveASaveAndAnOldSaveLoadsWithNone()
        {
            var session = New();
            var set = session.ItemSets.All.First(s => s.Id == "mining.gems");
            foreach (string id in set.ItemIds) session.Inventory.Add(id, 1);
            session.ItemSets.Check();
            var save = session.ToSaveData(DateTime.UtcNow);
            CollectionAssert.Contains(save.itemSetsDone, set.Id);
            var loaded = GameSession.FromSave(0, save, database);
            Assert.IsTrue(loaded.ItemSets.IsDone(set.Id));
            long gold = loaded.Gold;
            loaded.ItemSets.Check();
            Assert.AreEqual(gold, loaded.Gold, "Not paid twice");

            save.itemSetsDone = null; // a file from before this feature
            Assert.DoesNotThrow(() => GameSession.FromSave(0, save, database));
        }
    }
}
