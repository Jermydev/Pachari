using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The player's own bank tabs: they only say where an item is shown, so nothing is ever lost.</summary>
    public class BankTabsTests
    {
        private static SkillDatabase Database() { var d = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); d.ClearIndex(); return d; }

        private static (Inventory bank, BankTabs tabs) New(params string[] items)
        {
            var bank = new Inventory();
            foreach (string id in items) bank.Add(id, 5);
            return (bank, new BankTabs(bank));
        }

        [Test]
        public void AnItemIsInOneOwnTabAndTheBankStaysAsItWas()
        {
            var (bank, tabs) = New("logs", "ore", "fish");
            var (a, b) = (tabs.Add("Wood"), tabs.Add("  Stone   things  "));
            Assert.AreEqual("Stone things", b.name);
            tabs.Move("logs", a);
            tabs.Move("logs", b);
            Assert.AreSame(b, tabs.TabOf("logs"));
            Assert.IsEmpty(a.items);
            Assert.IsNull(tabs.TabOf("ore"), "new finds stay in the automatic tabs");
            CollectionAssert.AreEqual(new[] { "logs", "ore", "fish" }, bank.Slots);
            tabs.Move("logs", null);
            Assert.IsNull(tabs.TabOf("logs"));
        }

        [Test]
        public void DeletingATabLosesNothing()
        {
            var (bank, tabs) = New("logs", "ore");
            var tab = tabs.Add(null);
            tabs.MoveAll(bank.Slots, tab);
            Assert.AreEqual(2, tab.items.Count);
            tabs.Remove(tab);
            Assert.IsEmpty(tabs.All);
            Assert.IsNull(tabs.TabOf("logs"));
            Assert.AreEqual((5L, 5L), ((long)bank.Count("logs"), (long)bank.Count("ore")));
        }

        [Test]
        public void TenTabsAtMostWithNamesOfTheirOwn()
        {
            var (_, tabs) = New();
            for (int i = 0; i < BankTabs.Most; i++) Assert.IsNotNull(tabs.Add(null));
            Assert.IsNull(tabs.Add("one more"));
            CollectionAssert.AllItemsAreUnique(tabs.All.Select(t => t.name));
            CollectionAssert.AllItemsAreUnique(tabs.All.Select(t => t.id));
            var first = tabs.All[0];
            tabs.Rename(first, "   ");
            Assert.AreEqual("My tab 1", first.name, "an empty name changes nothing");
            tabs.Rename(first, "A very long name for a small tab");
            Assert.LessOrEqual(first.name.Length, BankTabs.LongestName);
        }

        [Test]
        public void TabsChangePlaces()
        {
            var (_, tabs) = New();
            foreach (string name in new[] { "a", "b", "c" }) tabs.Add(name);
            Assert.IsFalse(tabs.Shift(tabs.All[0], -1));
            Assert.IsTrue(tabs.Shift(tabs.All[0], 1));
            Assert.IsTrue(tabs.Shift(tabs.All[2], -1));
            Assert.AreEqual("b,c,a", string.Join(",", tabs.All.Select(t => t.name)));
        }

        [Test]
        public void ThePlaceIsKeptWhenAnItemRunsOutUnlessItIsSwitchedOff()
        {
            var (bank, tabs) = New("logs", "ore");
            var tab = tabs.Add(null);
            tabs.MoveAll(bank.Slots, tab);
            bank.TryRemove("logs", 5);
            bank.Add("logs", 1);
            Assert.AreSame(tab, tabs.TabOf("logs"), "it lands where it was");
            bank.TryRemove("logs", 1);
            tabs.SetForgets(tab, true);
            Assert.IsNull(tabs.TabOf("logs"), "switched off: what is gone loses its place");
            Assert.AreSame(tab, tabs.TabOf("ore"));
            bank.TryRemove("ore", 5);
            bank.Add("ore", 1);
            Assert.IsNull(tabs.TabOf("ore"));
        }

        [Test]
        public void TabsAreSavedAndOldSavesHaveNone()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Tabs", DateTime.UtcNow, database);
            session.Inventory.Add("pine_logs", 3);
            var tab = session.BankTabs.Add("Wood");
            session.BankTabs.Move("pine_logs", tab);
            session.BankTabs.SetIcon(tab, "pine_logs");
            session.BankTabs.SetForgets(session.BankTabs.Add("Second"), true);
            string Text(GameSession s) => JsonUtility.ToJson(new SaveData { bankTabs = s.ToSaveData(DateTime.UtcNow).bankTabs });
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual("Wood", loaded.BankTabs.TabOf("pine_logs").name);
            Assert.IsTrue(loaded.BankTabs.All[1].forgets);
            Assert.AreEqual(Text(session), Text(loaded), "saving again changes nothing");

            var data = session.ToSaveData(DateTime.UtcNow);
            data.bankTabs[0].items.Add("gold_sword"); // sold for good when the save is opened (RetiredItems)
            data.bankTabs[0].items.Add("an_item_of_a_later_game"); // this one keeps its place (LaterGoodsTests)
            data.bankTabs[1].items.Add("pine_logs"); // twice: the first place counts
            loaded = GameSession.FromSave(0, data, database);
            CollectionAssert.AreEqual(new[] { "pine_logs", "an_item_of_a_later_game" }, loaded.BankTabs.All[0].items);
            Assert.IsEmpty(loaded.BankTabs.All[1].items);

            Assert.IsEmpty(GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":12}"), database).BankTabs.All);
        }
    }
}
