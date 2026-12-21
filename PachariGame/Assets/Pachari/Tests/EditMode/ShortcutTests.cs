using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class ShortcutTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [Test]
        public void EverySkillAndPageHasItsOwnStandardKey()
        {
            var table = new Shortcuts(database);
            Assert.AreEqual(database.Skills.Count(s => s != null), table.Actions.Count(a => a.SkillId != null));
            foreach (var action in table.Actions)
            {
                Assert.IsFalse(action.Standard.IsNone, $"{action.Name} has a key");
                Assert.IsTrue(Shortcuts.CanUse(action.Standard.Key));
                Assert.IsEmpty(table.Doubles(action.Id), $"{action.Name} shares its key");
                Assert.AreSame(action, table.ActionFor(action.Standard));
            }
            Assert.AreEqual("woodcutting", table.ActionFor(new KeyChord(KeyCode.Alpha1)).SkillId);
            Assert.AreEqual("Shift + 1", table.Actions.Where(a => a.SkillId != null).ElementAt(10).Standard.Text);
        }

        [Test]
        public void OwnKeysAreKeptAndOnlyTheChangedOnesAreWritten()
        {
            var table = new Shortcuts(database);
            Assert.AreEqual("", table.Save());
            Assert.IsTrue(table.Set(Shortcuts.Bank, new KeyChord(KeyCode.J, shift: true, ctrl: true)));
            Assert.IsTrue(table.Set(Shortcuts.Shop, default));
            var loaded = new Shortcuts(database, table.Save());
            Assert.AreEqual("Ctrl + Shift + J", loaded.KeyOf(Shortcuts.Bank).Text);
            Assert.IsTrue(loaded.KeyOf(Shortcuts.Shop).IsNone);
            Assert.IsNull(loaded.ActionFor(new KeyChord(KeyCode.S)));
            Assert.IsNull(loaded.ActionFor(new KeyChord(KeyCode.J)), "without Shift it is another key");
            loaded.Reset();
            Assert.AreEqual("", loaded.Save());
            Assert.AreEqual("B", loaded.KeyOf(Shortcuts.Bank).Text);
        }

        [Test]
        public void DoublesAreNamedOnBothAndTheFirstWins()
        {
            var table = new Shortcuts(database);
            table.Set(Shortcuts.Shop, table.KeyOf(Shortcuts.Bank));
            Assert.AreEqual(Shortcuts.Shop, table.Doubles(Shortcuts.Bank).Single().Id);
            Assert.AreEqual(Shortcuts.Bank, table.Doubles(Shortcuts.Shop).Single().Id);
            Assert.AreEqual(Shortcuts.Bank, table.ActionFor(new KeyChord(KeyCode.B)).Id);
        }

        [Test]
        public void KeysEveryWindowNeedsCanNotBeTakenAndOddTextLoads()
        {
            var table = new Shortcuts(database);
            foreach (var key in new[] { KeyCode.Escape, KeyCode.Return, KeyCode.Tab, KeyCode.Space, KeyCode.UpArrow, KeyCode.LeftShift, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.CapsLock, KeyCode.Mouse0, KeyCode.JoystickButton0 })
                Assert.IsFalse(table.Set(Shortcuts.Bank, new KeyChord(key)), key.ToString());
            Assert.AreEqual("B", table.KeyOf(Shortcuts.Bank).Text);
            var odd = new Shortcuts(database, "bank=Escape;;shop;=;nothing=K;camp=99999;town=Shift+;quests=K");
            Assert.AreEqual("K", odd.KeyOf(Shortcuts.Quests).Text);
            Assert.IsTrue(odd.KeyOf(Shortcuts.Bank).IsNone || odd.KeyOf(Shortcuts.Bank).Text == "B");
            Assert.DoesNotThrow(() => new Shortcuts(database, null));
        }

        [Test]
        public void ThePotionKeyDrinksOnePotionAndThenWaits()
        {
            var session = GameSession.CreateNew(0, "Potion", DateTime.UtcNow, database);
            session.Skills.SetXp("melee", XpTable.XpForLevel(99));
            StringAssert.Contains("full", session.Combat.DrinkNow());
            session.Skills.SetXp("defence", XpTable.XpForLevel(99));
            foreach (var (slot, piece) in new[] { (EquipmentSlot.Helmet, "helmet"), (EquipmentSlot.Chest, "chestplate"), (EquipmentSlot.Legs, "leggings"), (EquipmentSlot.Boots, "boots") })
                session.Equipment.Restore("melee", slot, "worldheart_" + piece, database, 99); // else the first blow can be a crushing one
            Assert.IsTrue(session.Tower.Enter());
            var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            long before = session.Inventory.Count(potion.Id);
            StringAssert.Contains("full", session.Tower.Fighter.DrinkNow());
            Assert.AreEqual(before, session.Inventory.Count(potion.Id), "a full player wastes nothing");
            for (int i = 0; i < 600 && session.Tower.Fighter is { } f && f.Health >= f.MaximumHealth; i++) session.Tower.Tick(.1f);
            Assert.IsNotNull(session.Tower.Fighter, "still climbing after the first blow");
            before = session.Inventory.Count(potion.Id);
            int health = session.Tower.Fighter.Health;
            StringAssert.Contains("You drank", session.Tower.Fighter.DrinkNow());
            Assert.Greater(session.Tower.Fighter.Health, health);
            Assert.AreEqual(before - 1, session.Inventory.Count(potion.Id));
            if (session.Tower.Fighter.Health < session.Tower.Fighter.MaximumHealth)
                StringAssert.Contains("Wait", session.Tower.Fighter.DrinkNow());
        }
    }
}
