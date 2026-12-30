using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Beside how long potions, arrows and bolts last stands the item that is used next: the player's own, at once after a change, and the empty slot when there is none.</summary>
    public class SupplyIconTests : PageTests
    {
        private const string Arrows = "wood_arrow", Potion = "minor_health_potion", BetterPotion = "large_health_potion";
        private string BetterArrows => database.GearFor("ranged", EquipmentSlot.Ammo).Where(i => !i.IsBoltAmmo && i.RequiredSkillLevel <= 80).OrderByDescending(i => i.AmmoDamagePercent).First().Id;

        private CombatPanel Panel => (CombatPanel)Get("combatPanel");
        private GameSession session;
        private CombatManager Combat => session.Combat;

        /// <summary>A strong fighter with two kinds of potions and two kinds of arrows, on the page of the class.</summary>
        private void OpenPage(string style)
        {
            session = RaidSimulation.Crafted(database, 80, 0);
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            foreach (var item in database.AllItems.Where(i => i.IsAmmo || i.HealingAmount > 0)) session.Inventory.Set(item.Id, 0);
            foreach (string id in new[] { Arrows, BetterArrows, Potion, BetterPotion }) session.Inventory.Set(id, 1000);
            foreach (string id in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) Combat.Records[id] = 1000;
            Call("Bind", session);
            Put("combat", EquipmentSlot.Potion, Potion);
            Put("ranged", EquipmentSlot.Ammo, Arrows);
            Call("Select", database.Get(style));
            Hard = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.Level <= 80 && x.a.RequiredLevel <= 80 && !x.e.IsBoss).OrderByDescending(x => x.e.Level)
                .First(x => Combat.OutlookSoon(x.e, style, 60000)?.supplies.Count > 0); // one that is not lost with the first blow
            Panel.ShowArea(Hard.area.Id, Hard.enemy.Id);
            Pictures();
        }

        private void Put(string owner, EquipmentSlot slot, string id) => Assert.IsTrue(Combat.TryEquipItem(owner, slot, database.FindItem(id)), id + ": " + Combat.LastMessage);
        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Hard;
        private void Pictures()
        {
            Panel.UpdateAnimation(0, .05f, false); // as every picture of the game: what changed is drawn anew
            // The estimates come bit by bit, for a few milliseconds with each picture. Here they may take their time.
            typeof(CombatPanel).GetField("cardPatience", Hidden).SetValue(Panel, 60000d);
            typeof(CombatPanel).GetMethod("RefreshSafety", Hidden).Invoke(Panel, null);
            for (int i = 0; i < 4; i++) Picture(50);
        }

        private static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }

        // Each time that is shown there, with the item whose picture stands beside it; "" is the pale picture of the empty slot.
        private List<(string name, string item)> Lines(VisualElement place) => place.Query(className: "supply").ToList().Where(l => l.style.display != DisplayStyle.None && IsShown(l)).Select(line =>
        {
            var icon = line.Q<Image>(className: "supply__icon");
            Assert.IsNotNull(icon.image, "always a picture");
            var item = database.AllItems.FirstOrDefault(i => i.Icon == icon.image && (i.IsAmmo || i.HealingAmount > 0));
            string time = line.Q<Label>(className: "supply__time").text;
            return (time.Substring(0, time.IndexOf(':')), icon.ClassListContains("supply__icon--empty") ? "" : item != null ? item.Id : icon.image.name);
        }).ToList();
        private List<(string name, string item)> Card => Lines(root.Q(className: "enemy-card"));
        private List<(string name, string item)> Stage => Lines(root.Q(className: "combat-scene"));

        [Test]
        public void ThePotionIsTheOneInTheSlotAndChangesWithIt()
        {
            OpenPage("melee");
            CollectionAssert.AreEqual(new[] { ("Potions", Potion) }, Card, "a knight uses nothing else up");
            Put("combat", EquipmentSlot.Potion, BetterPotion);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", BetterPotion) }, Card);
            session.Inventory.Set(BetterPotion, 0);
            Combat.UseOtherPotions(true);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion) }, Card, "the kind in the slot is used up, so the next one is drunk, as the slot shows it");
            Combat.UseOtherPotions(false);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", "") }, Card, "nothing is drunk any more");
            session.Inventory.Set(BetterPotion, 10);
            Combat.UseOtherPotions(true);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", BetterPotion) }, Card);
            Assert.IsTrue(Combat.TryUnequipItem("combat", EquipmentSlot.Potion), Combat.LastMessage);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", "") }, Card, "no potion in the slot");
        }

        [Test]
        public void TheArrowsAreTheOnesThatAreShotNext()
        {
            OpenPage("ranged");
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Arrows", Arrows) }, Card);
            Put("ranged", EquipmentSlot.Ammo, BetterArrows);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Arrows", BetterArrows) }, Card);
            session.Inventory.Set(BetterArrows, 0);
            Panel.ShowArea(Hard.area.Id, Hard.enemy.Id);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Arrows", Arrows) }, Card, "the others come next");
            session.Inventory.Set(Arrows, 0);
            Panel.ShowArea(Hard.area.Id, Hard.enemy.Id);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Arrows", "") }, Card, "makeshift ones");
            StringAssert.Contains("Arrows: none", string.Join("\n", root.Q(className: "enemy-card").Query<Label>().ToList().Select(l => l.text)));
        }

        [Test]
        public void TheBoltsOfACrossbowToo()
        {
            OpenPage("ranged");
            var bolts = database.GearFor("ranged", EquipmentSlot.Ammo).Where(i => i.IsBoltAmmo && i.RequiredSkillLevel <= 80).OrderBy(i => i.RequiredSkillLevel).First();
            var crossbow = database.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow && i.RequiredSkillLevel <= 80).OrderBy(i => i.RequiredSkillLevel).First();
            foreach (var item in new[] { bolts, crossbow }) session.Inventory.Set(item.Id, 500);
            Put("ranged", EquipmentSlot.Tool, crossbow.Id);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Bolts", bolts.Id) }, Card);
        }

        /// <summary>During the fight, where the times run down and are only counted anew once a second.</summary>
        [Test]
        public void InTheFightItChangesAtOnceToo()
        {
            OpenPage("ranged");
            Assert.IsTrue(Combat.StartAreaCombat(Hard.area, Hard.enemy, "ranged"), Combat.LastMessage);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", Potion), ("Arrows", Arrows) }, Stage);
            Put("ranged", EquipmentSlot.Ammo, BetterArrows);
            Put("combat", EquipmentSlot.Potion, BetterPotion);
            Pictures();
            CollectionAssert.AreEqual(new[] { ("Potions", BetterPotion), ("Arrows", BetterArrows) }, Stage);
            // The slots of the gear say the same.
            var slots = root.Q("combat-equipment-slots").Query<Image>().ToList().Select(i => i.image).ToList();
            foreach (string id in new[] { BetterPotion, BetterArrows }) CollectionAssert.Contains(slots, database.FindItem(id).Icon);
        }

        [Test]
        public void TheCardOfADungeonShowsThemInItsColourOfAWarning()
        {
            session = RaidSimulation.Crafted(database, 80);
            var dungeon = database.Dungeons.Single(d => d.Id == "frostbound_crypt");
            DungeonSimulation.Open(session, dungeon.Id);
            string best = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), drinks = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            foreach (long arrows in new[] { 1_000_000L, 30 })
            {
                foreach (var kind in database.AllItems.Where(i => i.IsAmmo)) session.Inventory.Set(kind.Id, 0);
                session.Inventory.Set(best, arrows);
                var (text, isReady) = Combat.WhatToBring(dungeon, "ranged");
                Assert.IsTrue(isReady, text);
                var line = new SupplyText("dungeon-bring");
                CombatPanel.ShowBring(line, Combat, dungeon, "ranged", text, true, true);
                CollectionAssert.AreEqual(new[] { ("Potions", drinks), ("Arrows", best) }, Lines(line));
                CollectionAssert.AreEqual(new[] { false, arrows == 30 }, line.Query(className: "supply").ToList().Select(l => l.ClassListContains("supply--lacks")));
                CombatPanel.ShowBring(line, Combat, dungeon, "ranged", text, true, false);
                Assert.IsEmpty(Lines(line), "no times for a dungeon that can't be done at all");
            }
        }

        /// <summary>The words and then the times of such a text, one below the other, a time in the colour of a warning marked as the words are.</summary>
        internal static string[] Said(CombatManager combat, DungeonDefinition dungeon, string style, string text)
        {
            var line = new SupplyText("dungeon-bring");
            CombatPanel.ShowBring(line, combat, dungeon, style, text, true, true);
            return line.Query<Label>().ToList().Select(l => l.parent.ClassListContains("supply--lacks") ? $"<color=#ffb278>{l.text}</color>" : l.text).ToArray();
        }

        private sealed class Clock : IRaidClock { public DateTime LocalNow => RaidSimulation.ComingSaturday; }

        /// <summary>There only the kind in the slot is drunk, so no other one may stand there.</summary>
        [Test] public void RaidsDungeonsTogetherAndTheTowerShowTheKindInTheSlot() => Cases.Run(this);
        private void RaidsDungeonsTogetherAndTheTowerShowTheKindInTheSlot([Values("melee", "ranged", "magic")] string style)
        {
            session = FightClimb.Fighter(database, 90, 90);
            session.Raids.Clock = new Clock();
            session.Raids.Mark = new ClockMark();
            session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan") });
            session.Raids.Tick(1);
            foreach (var item in database.AllItems.Where(i => i.HealingAmount > 0)) session.Inventory.Set(item.Id, 0);
            foreach (string id in new[] { Potion, BetterPotion }) session.Inventory.Set(id, 1000);
            Put("combat", EquipmentSlot.Potion, BetterPotion);
            string ammo = Combat.AmmoFor(style)?.Id;
            Assert.AreEqual(style != "melee", ammo != null, "arrows or runes");
            void Is(VisualElement place, string potion, string where) => CollectionAssert.AreEqual(new[] { potion }.Concat(ammo != null ? new[] { ammo } : new string[0]), Lines(place).Select(l => l.item), where);

            var raid = new RaidView(database);
            raid.Bind(session);
            raid.Visible = true;
            foreach (bool inDungeon in new[] { false, true })
            {
                raid.ShowPage(inDungeon);
                if (inDungeon) session.Raids.ChooseDungeon(session.Raids.Dungeons.OrderBy(d => d.Level).First().Id); else raid.LookAt(RaidCatalog.Bosses[0].Id);
                session.Raids.UseStyle(style);
                raid.Refresh();
                Is(raid.Element, BetterPotion, inDungeon ? "together" : "raid");
            }

            var climb = new TowerView(database, () => { });
            climb.Bind(session);
            climb.Visible = true;
            session.Tower.UseStyle(style);
            Assert.IsTrue(session.Tower.Enter());
            for (int i = 0; i < 60 && session.Tower.IsRunning && session.Tower.Fighter.Supplies.Count == 0; i++) session.Tower.Tick(.5f);
            climb.Refresh();
            Is(climb.Element, BetterPotion, "tower");
            session.Inventory.Set(BetterPotion, 0);
            climb.Refresh();
            Is(climb.Element, "", "the slot is empty: the other kind is not drunk here");
        }

        /// <summary>One line of a time is as high as a line of words, at every size of the text, and one with an empty slot too.</summary>
        [Test]
        public void ALineWithAPictureIsNoHigherThanALineOfText()
        {
            OpenPage("ranged");
            root.Q("profile-screen").style.display = DisplayStyle.None;
            typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(1920f, 1080f) });
            foreach (int percent in GameSettings.TextPercents)
            {
                TextAt(percent);
                Pictures();
                var card = root.Q(className: "enemy-card");
                float Height() => card.Query(className: "supply").ToList().Where(IsShown).Sum(l => l.layout.height);
                float full = Height();
                Assert.Greater(full, 20f, "it is on the screen");
                Assert.AreEqual(2 * card.Q<Label>(className: "supply__time").layout.height, full, 1f, $"{percent}%");
                foreach (string id in new[] { Arrows, BetterArrows }) session.Inventory.Set(id, 0);
                Panel.ShowArea(Hard.area.Id, Hard.enemy.Id);
                Pictures();
                Assert.AreEqual("", Card[1].item);
                Assert.AreEqual(full, Height(), .5f, $"{percent}%: nothing jumps");
                foreach (string id in new[] { Arrows, BetterArrows }) session.Inventory.Set(id, 1000);
                Panel.ShowArea(Hard.area.Id, Hard.enemy.Id);
            }
        }
    }
}
