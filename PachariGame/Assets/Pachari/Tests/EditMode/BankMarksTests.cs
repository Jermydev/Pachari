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
    /// <summary>Lock and "sell automatically": what they stop, what they sell, and that they survive a save.</summary>
    public class BankMarksTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            session = GameSession.CreateNew(0, "Marks", T0, database).WithoutPetLuck();
        }

        private long Value(string id) => database.FindItem(id).BaseValue;

        [Test]
        public void ALockedItemCanNotBeSold()
        {
            session.Inventory.Add("pine_logs", 10);
            session.Inventory.Marks.SetLocked("pine_logs", true);
            Assert.IsTrue(session.IsLocked("pine_logs"));
            Assert.IsFalse(session.SellItem("pine_logs", 5, database));
            Assert.AreEqual(10, session.Inventory.Count("pine_logs"));
            session.Inventory.Marks.SetLocked("pine_logs", false);
            Assert.IsTrue(session.SellItem("pine_logs", 5, database));
            Assert.AreEqual(5, session.Inventory.Count("pine_logs"));
        }

        [Test]
        public void LockingTurnsOffAutoSellAndAutoSellRefusesALockedItem()
        {
            var marks = session.Inventory.Marks;
            Assert.IsTrue(marks.SetAutoSell("pine_logs", true));
            marks.SetLocked("pine_logs", true);
            Assert.IsFalse(marks.IsAutoSell("pine_logs"));
            Assert.IsFalse(marks.SetAutoSell("pine_logs", true));
            Assert.IsFalse(marks.IsAutoSell("pine_logs"));
        }

        [Test]
        public void MarkedItemsTurnIntoGoldWhenTheyArrive()
        {
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            long gold = session.Gold;
            Assert.IsTrue(session.Inventory.Add("pine_logs", 7));
            Assert.AreEqual(0, session.Inventory.Count("pine_logs"));
            Assert.AreEqual(gold + 7 * Value("pine_logs"), session.Gold);
            Assert.IsFalse(session.Inventory.Slots.Contains("pine_logs"), "a sold item takes no slot");
            var (items, total) = session.Inventory.Marks.TakeSales();
            Assert.AreEqual(7, items.Single(i => i.Key == "pine_logs").Value);
            Assert.AreEqual(7 * Value("pine_logs"), total);
            Assert.AreEqual(0, session.Inventory.Marks.TakeSales().gold, "the tally starts again");
        }

        [Test]
        public void AFullBankStillTakesAnAutoSoldItem()
        {
            for (int i = 0; session.Inventory.UsedSlots < session.Inventory.Capacity; i++) session.Inventory.Set("filler" + i, 1);
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            Assert.IsTrue(session.Inventory.CanAdd("pine_logs"));
            Assert.IsTrue(session.Inventory.Add("pine_logs", 3));
        }

        [Test]
        public void LockedAndWornItemsAreNeverSold()
        {
            session.Inventory.Marks.SetAutoSell("oak_logs", true);
            session.Inventory.Marks.SetLocked("oak_logs", true); // locking wins
            session.Inventory.Add("oak_logs", 2);
            Assert.AreEqual(2, session.Inventory.Count("oak_logs"));

            var axe = database.AllItems.First(i => i.IsEquipment && i.EquipmentSkillId == "woodcutting"
                && i.EquipmentSlot == EquipmentSlot.Tool && i.BaseValue > 0);
            session.Inventory.Add(axe.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip("woodcutting", EquipmentSlot.Tool, axe, session.Inventory, 99));
            session.Inventory.Marks.SetAutoSell(axe.Id, true);
            session.Inventory.Add(axe.Id, 1);
            Assert.AreEqual(1, session.Inventory.Count(axe.Id), "a spare of something worn stays in the bank");
        }

        [Test]
        public void ThingsYouBuyAreNotSoldAtOnce()
        {
            session.AddTestGold(100000);
            var offer = database.AllItems.Select(i => ShopCatalog.FindOffer(i.Id, database)).First(o => o != null && !o.Item.IsEquipment && o.Item.BaseValue > 0);
            session.Inventory.Marks.SetAutoSell(offer.Item.Id, true);
            Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 1, database));
            Assert.AreEqual(offer.UnitsPerPurchase, session.Inventory.Count(offer.Item.Id));
        }

        /// <summary>Shards and Garrick's marks are a price, too: what they pay for is not sold at once.</summary>
        [Test]
        public void WhatShardsAndMarksPayForIsNotSoldAtOnce()
        {
            var boss = RaidCatalog.Bosses[0];
            string gear = boss.GearIds[0];
            session.Inventory.Marks.SetAutoSell(gear, true);
            session.Inventory.Set(boss.ShardId, RaidCatalog.ShardsForGear);
            Assert.IsTrue(session.Raids.Make(gear));
            Assert.AreEqual((1L, 0L), (session.Inventory.Count(gear), session.Gold));

            var contracts = session.Contracts;
            contracts.Restore(new SaveData { contractMarks = 5000, contractGoods = new(), contractJobs = new() });
            foreach (var good in Contracts.Goods.Where(g => g.After.Length == 0 && contracts.ItemOf(g) != null))
            {
                string id = contracts.ItemOf(good).Id;
                long had = session.Inventory.Count(id);
                session.Inventory.Marks.SetAutoSell(id, true);
                Assert.IsTrue(contracts.Buy(good), good.Id);
                Assert.Greater(session.Inventory.Count(id), had, good.Id);
            }
            Assert.AreEqual(0, session.Gold);
            Assert.IsTrue(session.Inventory.Marks.IsAutoSell(gear), "the mark stays, for pieces that are found");
        }

        /// <summary>A marked item finds a place in a full bank when it is found, but not when it is bought: the marks stay with the player.</summary>
        [Test]
        public void AFullBankSaysSoBeforeMarksAreSpent()
        {
            var contracts = session.Contracts;
            contracts.Restore(new SaveData { contractMarks = 5000, contractGoods = new(), contractJobs = new() });
            var charm = Contracts.Find("hunters_compass");
            session.Inventory.Marks.SetAutoSell(charm.ItemId, true);
            FillBank();
            Assert.AreEqual(0, session.Inventory.Count(charm.ItemId));
            Assert.AreEqual("Your bank is full", contracts.WhyNot(charm));
            Assert.IsFalse(contracts.Buy(charm));
            Assert.AreEqual(5000, contracts.Marks);
        }

        [Test]
        public void MarksSurviveASaveAndAnOldSaveHasNone()
        {
            session.Inventory.Marks.SetLocked("pine_logs", true);
            session.Inventory.Marks.SetAutoSell("oak_logs", true);
            var loaded = GameSession.FromSave(0, session.ToSaveData(T0), database);
            Assert.IsTrue(loaded.IsLocked("pine_logs"));
            Assert.IsTrue(loaded.Inventory.Marks.IsAutoSell("oak_logs"));

            var old = session.ToSaveData(T0);
            old.lockedItemIds = null;
            old.autoSellItemIds = null;
            var fresh = GameSession.FromSave(0, old, database);
            Assert.IsFalse(fresh.IsLocked("pine_logs"));
        }

        [Test]
        public void ItemsThatComeInWhileAwayAreSoldAndCounted()
        {
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("woodcutting.pine")));
            session.Inventory.Marks.TakeSales();
            var report = OfflineProgress.Apply(session.Runner, session.Skills, session.Inventory, T0, T0.AddHours(1));
            Assert.AreEqual(0, session.Inventory.Count("pine_logs"));
            var (items, gold) = session.Inventory.Marks.TakeSales();
            Assert.Greater(items.Single(i => i.Key == "pine_logs").Value, 100);
            Assert.AreEqual(items.Single(i => i.Key == "pine_logs").Value * Value("pine_logs"), gold);
            Assert.Greater(session.Gold, 0);
            Assert.AreEqual(OfflineStopReason.StillRunning, report.StopReason);
        }

        private void FillBank()
        {
            for (int i = 0; session.Inventory.UsedSlots < session.Inventory.Capacity; i++) session.Inventory.Set("filler" + i, 1);
        }

        [Test]
        public void AQuestItemInProgressIsNotSoldButIsAgainOnceTheQuestIsDone()
        {
            session.Inventory.Marks.SetAutoSell("wheat", true);
            session.Quests.Restore(new[] { new QuestProgressEntry { id = "quest.farming.first-harvest", accepted = true, progress = 3 } });
            Assert.IsFalse(session.ShouldSellOnArrival("wheat"));
            long gold = session.Gold;
            session.Inventory.Add("wheat", 3);
            Assert.AreEqual(3, session.Inventory.Count("wheat"), "kept for the quest");
            Assert.AreEqual(gold, session.Gold);

            session.Quests.Restore(new[] { new QuestProgressEntry { id = "quest.farming.first-harvest", accepted = true, claimed = true, progress = 18 } });
            Assert.IsTrue(session.ShouldSellOnArrival("wheat"));
            session.Inventory.Add("wheat", 4);
            Assert.AreEqual(3, session.Inventory.Count("wheat"), "the first three stay, new ones are sold");
            Assert.AreEqual(gold + 4 * Value("wheat"), session.Gold);
        }

        [Test]
        public void AFullBankHasNoRoomForAnItemThatIsLockedOrNotMarked()
        {
            FillBank();
            Assert.IsFalse(session.Inventory.Add("pine_logs", 1));
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            Assert.IsTrue(session.Inventory.CanAdd("pine_logs"));
            session.Inventory.Marks.SetLocked("pine_logs", true);
            Assert.IsFalse(session.Inventory.CanAdd("pine_logs"), "locked: not sold, so no room");
            // A quest in progress makes a marked item need a slot too.
            session.Inventory.Marks.SetLocked("pine_logs", false);
            session.Inventory.Marks.SetAutoSell("wheat", true);
            session.Quests.Restore(new[] { new QuestProgressEntry { id = "quest.farming.first-harvest", accepted = true } });
            Assert.IsFalse(session.Inventory.CanAdd("wheat"));
        }

        [Test]
        public void GatheringContinuesWithAFullBankWhenTheItemSellsOnArrival()
        {
            FillBank();
            var action = database.FindAction("woodcutting.pine");
            Assert.IsFalse(session.Runner.HasRoomFor(action));
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            Assert.IsTrue(session.Runner.HasRoomFor(action));
            bool stopped = false;
            session.Runner.BankFull += _ => stopped = true;
            Assert.IsTrue(session.Runner.TryStart(action));
            session.Runner.Tick(action.Duration * 5 + 0.01);
            Assert.IsFalse(stopped);
            Assert.IsNotNull(session.Runner.Current);
            Assert.AreEqual(0, session.Inventory.Count("pine_logs"));
            Assert.Greater(session.Gold, 0);
        }

        [Test]
        public void FishingContinuesWithAFullBankWhenEverythingCaughtSellsOnArrival()
        {
            session.Skills.SetXp("fishing", XpTable.XpForLevel(20));
            session.Inventory.Add("wooden_rod", 1);
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("wooden_rod"), session.Inventory, 99));
            var water = database.Get("fishing").Actions.First(a => a.CatchesFromTool && a.RequiredLevel <= 1);
            FillBank();
            foreach (var entry in session.Runner.CatchTableFor(water))
                if (entry.item != null) session.Inventory.Marks.SetAutoSell(entry.item.Id, true);
            var table = session.Runner.CatchTableFor(water);
            if (table.Any(c => c.item != null && !session.Inventory.Marks.IsAutoSell(c.item.Id)))
                Assert.Inconclusive("some catches have no sell price");
            bool stopped = false;
            session.Runner.BankFull += _ => stopped = true;
            Assert.IsTrue(session.Runner.TryStart(water));
            session.Runner.Tick(100 * database.FindItem("wooden_rod").BiteSeconds);
            Assert.IsFalse(stopped, "a full bank must not stop fishing that sells everything");
            Assert.Greater(session.Gold, 0);
        }

        [Test]
        public void AQuestRewardFitsAFullBankWhenItSellsOnArrival()
        {
            FillBank();
            session.Quests.Restore(new[] { new QuestProgressEntry { id = "quest.woodcutting.first-chips", accepted = true, claimed = true, progress = 20 }, new QuestProgressEntry { id = "quest.mining.first-vein", accepted = true, progress = 25 } });
            Assert.IsFalse(session.Quests.TryClaim("quest.mining.first-vein"), "no room for the reward ore");
            session.Inventory.Marks.SetAutoSell("copper_ore", true);
            long gold = session.Gold;
            Assert.IsTrue(session.Quests.TryClaim("quest.mining.first-vein"));
            Assert.Greater(session.Gold, gold);
        }
    }
}
