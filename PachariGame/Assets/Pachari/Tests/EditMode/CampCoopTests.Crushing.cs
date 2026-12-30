using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.UI;
using UnityEngine.UIElements;
using Pachari.Skills;

namespace Pachari.Tests
{
    public partial class CampCoopTests
    {
        /// <summary>In a raid the class, weapon, points and element of the start stay, also after a fall, and what is chosen meanwhile waits for the end. So the page only speaks of the armour of this class.</summary>
        [Test]
        public void InARaidNothingOfWhatOneFightsWithChanges()
        {
            var (net, host, guest) = StartedRaid(60, 2);
            Pass(net, 6, host, guest);
            Assert.IsTrue(host.Raids.IsFighting);
            string style0 = host.Raids.Fighter.Style;
            var combat = host.Session.Combat;
            var (points, element) = (combat.ArrowPoints, combat.Element);
            string held = combat.GetEquippedItemId("ranged", EquipmentSlot.Tool);
            var bow = Database().GearFor("ranged", EquipmentSlot.Tool).First(i => i.Id != held && i.CombatPower > 0 && i.RequiredSkillLevel <= 60);
            host.Session.Inventory.Set(bow.Id, 1);
            void NothingChanges(string when)
            {
                foreach (string other in RaidFighter.Styles.Where(s => s != style0)) Assert.IsFalse(host.Raids.UseStyle(other), when);
                Assert.IsTrue(combat.ChooseType(CombatDamageType.Blunt), when);
                StringAssert.EndsWith(" after this fight.", combat.LastMessage);
                Assert.IsTrue(combat.ChooseType(CombatDamageType.Ice), when);
                StringAssert.StartsWith("Ice after this fight.", combat.LastMessage);
                Assert.IsTrue(combat.TryEquipItem("ranged", EquipmentSlot.Tool, bow), combat.LastMessage);
                Assert.AreEqual($"{bow.DisplayName} after this fight.", combat.LastMessage);
                Assert.AreEqual((CombatDamageType.Blunt, CombatDamageType.Ice, bow, held), (combat.NextType("ranged").GetValueOrDefault(), combat.NextType("magic").GetValueOrDefault(), combat.NextWeapon("ranged"), combat.GetEquippedItemId("ranged", EquipmentSlot.Tool)), when);
                foreach (string any in RaidFighter.Styles) Assert.IsTrue(combat.IsInTheFight(any, EquipmentSlot.Tool), when);
                Assert.AreEqual((style0, style0, points, element), (host.Raids.Style, host.Raids.Fighter.Style, combat.ArrowPoints, combat.Element), when);
            }
            NothingChanges("in the fight");
            foreach (string style in RaidFighter.Styles.Where(s => s != style0))
                foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                    host.Session.Equipment.Unequip(style, slot, host.Session.Inventory);
            var view = new RaidView(Database());
            view.Bind(host.Session);
            view.Visible = true;
            string Note() => string.Join("\n", view.Element.Query<Label>(className: "raid__why").ToList().Select(l => l.text));

            StringAssert.DoesNotContain("Do not change", Note(), "nobody can");
            StringAssert.DoesNotContain(CombatManager.CrushingText, Note());
            foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                host.Session.Equipment.Unequip(style0, slot, host.Session.Inventory);
            view.Refresh();
            StringAssert.Contains(CombatManager.CrushingText, Note());
            host.Raids.LeaveFight();
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.IsFighting, "the others fight on");
            NothingChanges("after a fall");
            guest.Raids.LeaveFight();
            Pass(net, 5, host, guest);
            Assert.IsFalse(host.Raids.IsFighting);
            Assert.AreEqual((CombatDamageType.Blunt, CombatDamageType.Ice, bow.Id), (combat.ArrowPoints, combat.Element, combat.GetEquippedItemId("ranged", EquipmentSlot.Tool)), "it is over, and all of it is on");
            Assert.AreEqual(((CombatDamageType?)null, (ItemDefinition)null, 1L), (combat.NextType("magic"), combat.NextWeapon("ranged"), host.Session.Inventory.Count(held)));
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Fire));
            Assert.AreEqual(CombatDamageType.Fire, combat.Element, "and free again");
            foreach (string other in RaidFighter.Styles) Assert.IsTrue(host.Raids.UseStyle(other));
        }

        /// <summary>The host's game keeps the class of the start too, whatever a friend's game says later.</summary>
        [Test]
        public void TheHostKeepsTheClassOfTheStart()
        {
            var battle = new RaidBattle(1, RaidCatalog.Bosses[0], new[] { (1ul, "A", 30, "magic", 10.0), (2ul, "B", 30, "magic", 10.0) }, new System.Random(1));
            battle.Tick(RaidBattle.CountdownSeconds);
            void Say(string style, double damage) => battle.Hear(1, new RaidReport { fight = 1, stint = 1, damage = damage, health = 10, maximum = 10, style = style });
            Say("ranged", 1);
            Assert.AreEqual("ranged", battle.Find(1).Style, "what the friend really went in with");
            Say("melee", 2);
            Assert.AreEqual("ranged", battle.Find(1).Style);
        }
    }
}
