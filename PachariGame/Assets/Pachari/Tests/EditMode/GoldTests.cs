using System;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Gold: selling bank items for their value, and keeping the balance in the save.</summary>
    public class GoldTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private SkillDatabase database;
        private ItemDefinition sellable;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, $"No skill database at {DatabasePath}");
            database.ClearIndex();
            sellable = null;
            foreach (var skill in database.Skills)
            {
                if (skill == null) continue;
                foreach (var action in skill.Actions)
                    if (action?.Item != null && action.Item.BaseValue > 0) { sellable = action.Item; break; }
                if (sellable != null) break;
            }
            Assert.IsNotNull(sellable, "No item with a sale value in the database");
        }

        private GameSession NewSession() => GameSession.CreateNew(0, "Gold test", DateTime.UtcNow, database);

        [Test]
        public void SellingAStackPaysItsValueAndEmptiesTheSlot()
        {
            var session = NewSession();
            session.Inventory.Add(sellable.Id, 7);
            long reported = -1;
            session.GoldChanged += gold => reported = gold;

            Assert.IsTrue(session.SellItem(sellable.Id, 7, database));
            Assert.AreEqual(7 * sellable.BaseValue, session.Gold);
            Assert.AreEqual(session.Gold, reported, "The gold display wasn't told about the sale");
            Assert.AreEqual(0, session.Inventory.Count(sellable.Id));
        }

        [Test]
        public void ASaleThatCantBeMadeChangesNothing()
        {
            var session = NewSession();
            session.Inventory.Add(sellable.Id, 3);

            Assert.IsFalse(session.SellItem(sellable.Id, 4, database), "Sold more than the bank holds");
            Assert.IsFalse(session.SellItem(sellable.Id, 0, database), "Sold nothing for gold");
            Assert.IsFalse(session.SellItem("no.such.item", 1, database), "Sold an unknown item");
            Assert.AreEqual(0, session.Gold);
            Assert.AreEqual(3, session.Inventory.Count(sellable.Id));
        }

        [Test]
        public void GoldIsKeptInTheSave()
        {
            var session = NewSession();
            session.Inventory.Add(sellable.Id, 5);
            Assert.IsTrue(session.SellItem(sellable.Id, 5, database));

            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(session.Gold, loaded.Gold);
        }
    }
}
