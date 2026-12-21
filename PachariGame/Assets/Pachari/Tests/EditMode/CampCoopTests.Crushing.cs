using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    public partial class CampCoopTests
    {
        /// <summary>In the middle of a raid: the page warns of the styles without armour, never advises one, and asks before it changes to it.</summary>
        [Test]
        public void InARaidTheStyleWithoutArmourIsNotAdvisedAndAsksFirst()
        {
            var (net, host, guest) = StartedRaid(60, 2);
            Pass(net, 6, host, guest);
            Assert.IsTrue(host.Raids.IsFighting);
            host.Raids.UseStyle("melee");
            foreach (string style in new[] { "ranged", "magic" })
                foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                    host.Session.Equipment.Unequip(style, slot, host.Session.Inventory);
            var view = new RaidView(Database());
            view.Bind(host.Session);
            view.Visible = true;
            string Note() => string.Join("\n", view.Element.Query<Label>(className: "raid__why").ToList().Select(l => l.text));

            StringAssert.Contains("Do not change to Ranged or Magic", Note());
            StringAssert.DoesNotContain("Change style to do more damage", Note(), "Galeshriek is weak to magic first");
            view.ChooseStyle("magic");
            Assert.AreEqual("melee", host.Raids.Style);
            StringAssert.Contains("Click Magic again to change anyway.", Note());
            view.ChooseStyle("magic");
            Assert.AreEqual("magic", host.Raids.Style);
            StringAssert.Contains(CombatManager.CrushingText, Note());
            view.ChooseStyle("melee");
            Assert.AreEqual("melee", host.Raids.Style, "back to safety with one click");
        }
    }
}
