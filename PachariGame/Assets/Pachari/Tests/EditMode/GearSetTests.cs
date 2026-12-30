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
    /// <summary>Saved gear sets: one click puts everything on, nothing is ever lost, and what is missing is named.</summary>
    public class GearSetTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New(int level = 99)
        {
            var session = GameSession.CreateNew(0, "Sets", DateTime.UtcNow, database);
            foreach (string skill in new[] { "melee", "ranged", "magic", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            return session;
        }

        // One for both hands would leave no room for the shield (GreatswordTests).
        private ItemDefinition Gear(string owner, EquipmentSlot slot, int number = 0) =>
            database.AllItems.Where(i => i.IsEquipment && i.Fits(owner, slot) && i.RequiredSkillLevel <= 99 && !i.IsHeavy()).OrderBy(i => i.Id, StringComparer.Ordinal).ElementAt(number);

        private void Put(GameSession session, string owner, EquipmentSlot slot, ItemDefinition item)
        {
            session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(owner, slot, item), $"{item.Id} goes on");
        }

        /// <summary>Everything the player has, worn and banked together: it may never change by putting on a set.</summary>
        private static Dictionary<string, long> Owned(GameSession session)
        {
            var all = session.Inventory.All.ToDictionary(p => p.Key, p => p.Value);
            foreach (var worn in session.Equipment.All)
                if (worn.slot != EquipmentSlot.Potion && worn.slot != EquipmentSlot.Bait && worn.slot != EquipmentSlot.Ammo)
                    all[worn.itemId] = (all.TryGetValue(worn.itemId, out long n) ? n : 0) + 1;
            return all;
        }

        [Test]
        public void ASetHoldsEverythingWornForItsStyleAndGoesOnWithOneClick()
        {
            var session = New();
            ItemDefinition first = Gear("melee", EquipmentSlot.Tool), second = Gear("melee", EquipmentSlot.Tool, 3), shield = Gear("defence", EquipmentSlot.Tool), charm = Gear("combat", EquipmentSlot.Charm);
            Put(session, "melee", EquipmentSlot.Tool, first);
            Put(session, "defence", EquipmentSlot.Tool, shield);
            Put(session, "combat", EquipmentSlot.Charm, charm);
            var set = session.GearSets.SaveNew("melee");
            Assert.AreEqual("Knight 1", set.Name);
            Assert.AreEqual(4, set.Pieces.Count, "weapon, shield, charm and the starter potion");
            Put(session, "melee", EquipmentSlot.Tool, second);
            session.Equipment.Unequip("defence", EquipmentSlot.Tool, session.Inventory);
            session.Equipment.Unequip("combat", EquipmentSlot.Charm, session.Inventory);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            Assert.IsFalse(session.GearSets.IsWorn(set));

            var owned = Owned(session);
            var report = session.GearSets.Wear(set);
            Assert.IsTrue(report.Complete, report.Text);
            Assert.AreEqual(4, report.Changed);
            Assert.IsTrue(session.GearSets.IsWorn(set));
            Assert.AreEqual(1, session.Inventory.Count(second.Id), "the other weapon is back in the bank");
            CollectionAssert.AreEquivalent(owned, Owned(session));
            Assert.AreEqual("You already wear Knight 1.", session.GearSets.Wear(set).Text);
        }

        [Test]
        public void SixSetsAtMostAndNamesAreCleaned()
        {
            var session = New();
            Put(session, "magic", EquipmentSlot.Tool, Gear("magic", EquipmentSlot.Tool));
            for (int i = 0; i < GearSets.MostSets; i++) Assert.IsNotNull(session.GearSets.SaveNew("magic"));
            Assert.IsNull(session.GearSets.SaveNew("magic"), "six is the most");
            var set = session.GearSets.All[0];
            Assert.IsTrue(session.GearSets.Rename(set, "  My boss gear that is far too long  "));
            Assert.LessOrEqual(set.Name.Length, GearSets.LongestName);
            Assert.IsFalse(session.GearSets.Rename(set, "   "), "a name can't be empty");
            Assert.IsTrue(session.GearSets.Delete(set));
            Assert.AreEqual("Mage 1", session.GearSets.SaveNew("magic").Name, "the free number again");
            Assert.IsNull(session.GearSets.SaveNew("farming"), "only fighting styles");
        }

        [Test]
        public void SoldLockedOutAndElsewhereWornPiecesAreNamedAndTheRestIsWorn()
        {
            var session = New();
            ItemDefinition weapon = Gear("melee", EquipmentSlot.Tool), helmet = Gear("melee", EquipmentSlot.Helmet), ring = Gear("melee", EquipmentSlot.Ring1), charm = Gear("combat", EquipmentSlot.Charm);
            var boots = database.AllItems.Where(i => i.Fits("melee", EquipmentSlot.Boots)).OrderByDescending(i => i.RequiredSkillLevel).First();
            Put(session, "melee", EquipmentSlot.Tool, weapon);
            Put(session, "melee", EquipmentSlot.Helmet, helmet);
            Put(session, "melee", EquipmentSlot.Boots, boots);
            Put(session, "melee", EquipmentSlot.Ring1, ring);
            Put(session, "combat", EquipmentSlot.Charm, charm);
            var set = session.GearSets.SaveNew("melee");
            foreach (var (owner, slot) in GearSets.SlotsOf("melee")) session.Equipment.Unequip(owner, slot, session.Inventory);
            session.Inventory.Set(helmet.Id, 0);                                                         // sold
            Assert.IsTrue(session.Equipment.TryEquip("magic", EquipmentSlot.Ring1, ring, session.Inventory, 99)); // worn elsewhere
            session.Skills.SetXp("melee", XpTable.XpForLevel(boots.RequiredSkillLevel - 1));             // a level lost

            var report = session.GearSets.Wear(set);
            Assert.AreEqual(3, report.Problems.Count, report.Text);
            StringAssert.Contains($"You have no {helmet.DisplayName}.", report.Text);
            StringAssert.Contains($"You wear your only {ring.DisplayName} as a Mage.", report.Text);
            StringAssert.Contains($"{boots.DisplayName} needs Knight level {boots.RequiredSkillLevel}.", report.Text);
            Assert.AreEqual(weapon.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(charm.Id, session.Equipment.GetItemId("combat", EquipmentSlot.Charm));
            Assert.AreEqual(ring.Id, session.Equipment.GetItemId("magic", EquipmentSlot.Ring1), "never taken from another style");
        }

        [Test]
        public void TwoRingsTradePlacesWithAFullBank()
        {
            var session = New();
            ItemDefinition one = Gear("melee", EquipmentSlot.Ring1), two = Gear("melee", EquipmentSlot.Ring1, 1);
            Put(session, "melee", EquipmentSlot.Ring1, one);
            Put(session, "melee", EquipmentSlot.Ring2, two);
            var set = session.GearSets.SaveNew("melee");
            session.Equipment.Unequip("melee", EquipmentSlot.Ring1, session.Inventory);
            session.Equipment.Unequip("melee", EquipmentSlot.Ring2, session.Inventory);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring1, two));
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring2, one));
            FillBank(session);
            var owned = Owned(session);
            Assert.IsTrue(session.GearSets.Wear(set).Complete);
            Assert.IsTrue(session.GearSets.IsWorn(set));
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        private void FillBank(GameSession session)
        {
            foreach (var item in database.AllItems.Where(i => !i.IsEquipment))
                if (!session.Inventory.IsFull) session.Inventory.Add(item.Id, 1);
            Assert.IsTrue(session.Inventory.IsFull);
        }

        [Test]
        public void WithAFullBankNothingIsLostAndWhatHasNoRoomStaysOn()
        {
            var session = New();
            Put(session, "melee", EquipmentSlot.Tool, Gear("melee", EquipmentSlot.Tool));
            var set = session.GearSets.SaveNew("melee");
            // Now with a helmet and a ring that the set does not have: they would have to go to the bank.
            var helmet = Gear("melee", EquipmentSlot.Helmet);
            Put(session, "melee", EquipmentSlot.Helmet, helmet);
            Put(session, "melee", EquipmentSlot.Ring1, Gear("melee", EquipmentSlot.Ring1));
            FillBank(session);
            session.Inventory.TryRemove(session.Inventory.Slots.Last(), 1); // room for exactly one
            var owned = Owned(session);
            var report = session.GearSets.Wear(set);
            Assert.AreEqual(1, report.Changed);
            Assert.AreEqual(1, report.Problems.Count);
            StringAssert.Contains("Your bank is full, so you keep your ", report.Text);
            Assert.LessOrEqual(session.Inventory.UsedSlots, session.Inventory.Capacity);
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        [Test]
        public void WithAFullBankPiecesThatOnlyTradePlacesStillGoOn()
        {
            var session = New();
            EquipmentSlot[] armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
            foreach (var slot in armour.Skip(1)) Put(session, "melee", slot, Gear("melee", slot));
            var sparse = session.GearSets.SaveNew("melee"); // no helmet and no weapon in this one
            foreach (var slot in armour) Put(session, "melee", slot, Gear("melee", slot, 1));
            Put(session, "melee", EquipmentSlot.Tool, Gear("melee", EquipmentSlot.Tool));
            FillBank(session);
            var owned = Owned(session);
            var report = session.GearSets.Wear(sparse);
            Assert.AreEqual(3, report.Changed, report.Text);
            Assert.AreEqual(2, report.Problems.Count, report.Text);
            foreach (var slot in armour.Skip(1)) Assert.AreEqual(sparse.ItemIn("melee", slot), session.Equipment.GetItemId("melee", slot));
            Assert.IsNotNull(session.Equipment.GetItemId("melee", EquipmentSlot.Helmet));
            Assert.AreEqual(session.Inventory.Capacity, session.Inventory.UsedSlots);
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        [Test]
        public void ASwapThatLeavesMoreOfThePieceInTheBankNeedsRoomToo()
        {
            var session = New();
            ItemDefinition wanted = Gear("melee", EquipmentSlot.Chest), worn = Gear("melee", EquipmentSlot.Chest, 1);
            Put(session, "melee", EquipmentSlot.Chest, wanted);
            var set = session.GearSets.SaveNew("melee");
            Put(session, "melee", EquipmentSlot.Chest, worn);
            session.Inventory.Add(wanted.Id, 1); // two of them, so taking one frees no slot
            FillBank(session);
            var owned = Owned(session);
            var report = session.GearSets.Wear(set);
            Assert.AreEqual(0, report.Changed, report.Text);
            StringAssert.Contains("Your bank is full", report.Text);
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        [Test]
        public void RandomSetsOverRandomGearNeverLoseOrMakeAnything()
        {
            var random = new Random(5);
            var session = New();
            var pieces = new List<ItemDefinition>();
            foreach (string style in RaidFighter.Styles)
                foreach (var (owner, slot) in GearSets.SlotsOf(style))
                    if (slot != EquipmentSlot.Potion && slot != EquipmentSlot.Ammo)
                        pieces.AddRange(database.AllItems.Where(i => i.IsEquipment && i.Fits(owner, slot)).OrderBy(i => i.Id, StringComparer.Ordinal).Take(2));
            foreach (var item in pieces) if (session.Inventory.CanAdd(item.Id)) session.Inventory.Add(item.Id, 1);
            session.Combat.TookWeapon = null; // the arrows of the first bow and the runes of the first staff are a gift (ArrowTests, RuneTests) and would count here
            var owned = Owned(session);
            for (int round = 0; round < 400; round++)
            {
                string style = RaidFighter.Styles[random.Next(3)];
                foreach (var (owner, slot) in GearSets.SlotsOf(style))
                {
                    var fits = session.Inventory.All.Select(p => database.FindItem(p.Key)).Where(i => i != null && slot != EquipmentSlot.Potion && i.Fits(owner, slot)).ToList();
                    if (fits.Count > 0 && random.Next(2) == 0) session.Combat.TryEquipItem(owner, slot, fits[random.Next(fits.Count)]);
                    else if (random.Next(3) == 0) session.Equipment.Unequip(owner, slot, session.Inventory);
                }
                if (session.GearSets.IsFull) session.GearSets.Delete(session.GearSets.All[random.Next(GearSets.MostSets)]);
                session.GearSets.SaveNew(style);
                if (session.GearSets.All.Count > 0) session.GearSets.Wear(session.GearSets.All[random.Next(session.GearSets.All.Count)]);
                Assert.LessOrEqual(session.Inventory.UsedSlots, session.Inventory.Capacity);
            }
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        [Test]
        public void SetsAreSavedAndOldOrDamagedSavesLoad()
        {
            var session = New();
            Put(session, "ranged", EquipmentSlot.Tool, Gear("ranged", EquipmentSlot.Tool));
            session.GearSets.Rename(session.GearSets.SaveNew("ranged"), "Boss bow");
            string json = UnityEngine.JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            var loaded = GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>(json), database);
            Assert.AreEqual("Boss bow", loaded.GearSets.All.Single().Name);
            Assert.IsTrue(loaded.GearSets.IsWorn(loaded.GearSets.All[0]));

            var data = session.ToSaveData(DateTime.UtcNow);
            data.gearSets = null;
            Assert.AreEqual(0, GameSession.FromSave(0, data, database).GearSets.All.Count);
            data.gearSets = new List<GearSetEntry>
            {
                null, new GearSetEntry { style = "fishing" }, new GearSetEntry { style = "melee", pieces = null },
                new GearSetEntry { style = "melee", name = null, pieces = new List<EquipmentEntry> { new() { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "gone_sword" }, new() { skillId = "mining", slot = EquipmentSlot.Tool, itemId = "x" } } },
            };
            var odd = GameSession.FromSave(0, data, database);
            Assert.AreEqual(1, odd.GearSets.All.Single().Pieces.Count, "only the slots a set has");
            StringAssert.Contains("no longer in the game", odd.GearSets.Wear(odd.GearSets.All[0]).Text);
        }

        [Test]
        public void InTheTowerASetTakesTheSameTimeAsAnotherStyle()
        {
            var session = New();
            Put(session, "melee", EquipmentSlot.Tool, Gear("melee", EquipmentSlot.Tool));
            var melee = session.GearSets.SaveNew("melee");
            Put(session, "magic", EquipmentSlot.Tool, Gear("magic", EquipmentSlot.Tool));
            foreach (var (slot, piece) in new[] { (EquipmentSlot.Helmet, "hood"), (EquipmentSlot.Chest, "robe"), (EquipmentSlot.Legs, "leggings"), (EquipmentSlot.Boots, "shoes") })
                session.Equipment.Restore("magic", slot, "worldweave_cloth_" + piece, database, 99); // else the first blow can be a crushing one
            var magic = session.GearSets.SaveNew("magic");
            session.Tower.UseStyle("melee");
            Assert.IsTrue(session.Tower.Enter());
            session.GearSets.Wear(magic, fightWithIt: true);
            Assert.AreEqual("magic", session.Tower.Style);
            Assert.AreEqual(RaidCatalog.StyleSwitchSeconds, session.Tower.Fighter.SwitchSecondsLeft);
            session.Tower.Tick(TowerCatalog.RestSeconds + 5);
            Assert.AreEqual(0, session.Tower.Fighter?.SwitchSecondsLeft ?? 0);
            // Other gear of the same style costs the same time; the same gear costs nothing.
            if (session.Tower.Fighter == null) Assert.Fail("still climbing");
            session.GearSets.Wear(magic, fightWithIt: true);
            Assert.AreEqual(0, session.Tower.Fighter.SwitchSecondsLeft);
            session.Inventory.Add(Gear("magic", EquipmentSlot.Helmet).Id, 1);
            Put(session, "magic", EquipmentSlot.Helmet, Gear("magic", EquipmentSlot.Helmet));
            session.GearSets.Wear(magic, fightWithIt: true);
            Assert.AreEqual(RaidCatalog.StyleSwitchSeconds, session.Tower.Fighter.SwitchSecondsLeft);
            Assert.IsNotNull(melee);
        }

        [Test]
        public void OnAFightingPageOnlyASetOfTheStyleInUseShowsAsOn()
        {
            var session = New();
            Put(session, "melee", EquipmentSlot.Tool, Gear("melee", EquipmentSlot.Tool));
            Put(session, "magic", EquipmentSlot.Tool, Gear("magic", EquipmentSlot.Tool));
            session.GearSets.SaveNew("melee");
            session.GearSets.SaveNew("magic");
            string style = "magic";
            var fight = new Pachari.UI.GearSetStrip(_ => { }, () => { }, () => style);
            bool IsOn(Pachari.UI.GearSetStrip strip, int i) => strip.Root[i].ClassListContains("gear-sets__button--on");
            fight.Refresh(session.GearSets);
            Assert.IsFalse(IsOn(fight, 0), "worn, but the fight is in another style");
            Assert.IsTrue(IsOn(fight, 1));
            style = "melee";
            fight.Refresh(session.GearSets);
            Assert.IsTrue(IsOn(fight, 0));
            Assert.IsFalse(IsOn(fight, 1));
            var elsewhere = new Pachari.UI.GearSetStrip(_ => { }, () => { });
            elsewhere.Refresh(session.GearSets);
            Assert.IsTrue(IsOn(elsewhere, 0) && IsOn(elsewhere, 1), "both are worn");
        }

        [Test] public void GearNamesFitTheirSlot() => Cases.Run(this);
        [Case("Silver Sword", "Silver\nSword", "Silver")]
        [Case("Thunderbird Leather Helmet", "Thunderbird\nHelmet", "Thunderbird")]
        [Case("Moonfang", "Moonfang", "Moonfang")]
        private void GearNamesFitTheirSlot(string name, string twoLines, string oneLine)
        {
            Assert.AreEqual(twoLines, Pachari.UI.CombatPanel.SlotItemName(name, false));
            Assert.AreEqual(oneLine, Pachari.UI.CombatPanel.SlotItemName(name, true));
        }
    }
}
