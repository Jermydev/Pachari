using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Worn gear: the picture fills its slot, and one whole word lies over it.</summary>
    public class GearSlotTests : PageTests
    {
        private void Frames() { for (int i = 0; i < 4; i++) Picture(300); }

        private static Label Word(VisualElement slot) => slot.Q<Label>(className: "gear-slot__word");
        private static Label Count(VisualElement slot) => slot.Q<Label>(className: "gear-slot__count");
        private static bool Seen(VisualElement e) => e.resolvedStyle.display != DisplayStyle.None;

        private static void AllAreRight(List<VisualElement> slots, string where)
        {
            Assert.IsNotEmpty(slots, where);
            foreach (var slot in slots)
            {
                var (word, count, room) = (Word(slot), Count(slot), slot.contentRect);
                string which = $"{where}: {word.text}";
                Assert.AreEqual(room.height - 4f, slot.Q(className: "gear-slot__picture").layout.height, 1f, which);
                Assert.IsTrue(Seen(word) && word.text.Length > 0, which);
                float Wide(Label label) => label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.LessOrEqual(Wide(word) + (count.text.Length > 0 ? Wide(count) + 4f : 0f), room.width, which);
                Assert.LessOrEqual(word.resolvedStyle.fontSize, room.height * .27f + .3f, which + " leaves the picture its room");
            }
        }

        [Test]
        public void InAFightThePictureFillsTheSlotAndTheWordIsWholeAtEverySizeOfText()
        {
            var session = Play(99, true);
            var worn = new[] { "worldheart_helmet", "worldheart_chestplate", "worldheart_boots", "cinderhorn_greatsword" }.Select(database.FindItem).ToList();
            foreach (var item in worn) Assert.IsTrue(session.Combat.TryEquipItem("melee", item.EquipmentSlot, item), item.Id);
            var potion = database.HealingItems.First(i => session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, i));
            session.Inventory.Set(potion.Id, 1240);
            Call("Select", database.Get("melee"));
            foreach (int percent in new[] { 100, 140 })
            {
                TextAt(percent);
                Frames();
                var slots = root.Q("combat-equipment-slots").Query(className: "gear-slot").ToList();
                AllAreRight(slots, $"fight at {percent}%");
                VisualElement Slot(string word) => slots.First(s => Word(s).text == word);
                Assert.IsTrue(Slot("Ring").ClassListContains("gear-slot--empty"));
                Assert.IsTrue(Slot("Both hands").ClassListContains("gear-slot--taken"));
                Assert.IsTrue(Slot("Cinderhorn").Query<Label>(className: "combat-equipment-slot__name").ToList().All(l => !Seen(l)), "only one word");
                Assert.AreEqual("1,240", slots.Select(s => Count(s).text).Single(t => t.Length > 0));
                Assert.LessOrEqual(slots.Max(s => s.worldBound.yMax), root.Q("combat-equipment-slots").worldBound.yMax + 1f, "the boots are whole");
            }
            // A phone has its own small slots, as before.
            root.RemoveFromClassList("big-slots");
            Frames();
            Assert.IsTrue(root.Q("combat-equipment-slots").Query(className: "gear-slot").ToList().All(s => !Seen(Word(s)) && !Seen(Count(s))));
        }

        [Test]
        public void WorkGearSaysWhatIsWornAndWhatBelongsInAnEmptySlot()
        {
            var session = Play(99, true);
            var skill = database.Get("fishing");
            Call("Select", skill);
            var tool = skill.EquipmentItems.First(i => i != null && i.EquipmentSlot == EquipmentSlot.Tool);
            var bait = database.AllItems.First(i => i.IsBait);
            session.Equipment.Restore("fishing", EquipmentSlot.Tool, tool.Id, database, 99);
            session.Equipment.Restore("fishing", EquipmentSlot.Bait, bait.Id, database, 99);
            Call("ToggleEquipmentDrawer");
            Call("RefreshEquipment");
            foreach (int percent in new[] { 100, 140 })
            {
                TextAt(percent);
                Frames();
                var slots = root.Q("equipment-drawer").Query(className: "gear-slot").ToList();
                AllAreRight(slots, $"work at {percent}%");
                // A higher slot never costs a line at the bottom of the window.
                var window = root.Q("equipment-drawer");
                Assert.IsTrue(window.layout.yMax <= window.parent.layout.height + .5f || slots[0].layout.height == MainScreenController.SmallestWorkSlot,
                    $"{percent}%: {window.layout.yMax} of {window.parent.layout.height}, slots {slots[0].layout.height}");
                var words = slots.Select(s => Word(s).text).ToList();
                CollectionAssert.Contains(words, CombatPanel.SlotItemName(tool.DisplayName, true));
                Assert.AreEqual(2, words.Count(w => w == "Ring"));
                Assert.AreEqual("500", slots.Select(s => Count(s).text).Single(t => t.Length > 0));
            }
        }
    }
}
