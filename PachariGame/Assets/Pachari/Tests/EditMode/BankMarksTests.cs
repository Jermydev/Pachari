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
            session = GameSession.CreateNew(0, "Marks", T0, database);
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
    }
}
