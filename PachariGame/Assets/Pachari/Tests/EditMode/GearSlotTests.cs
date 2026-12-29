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
    /// <summary>Worn gear: the picture fills its slot, and one whole word lies over it.</summary>
    public class GearSlotTests : PageTests
    {
        private void Frames() { for (int i = 0; i < 4; i++) Picture(300); }

        private static Label Word(VisualElement slot) => slot.Q<Label>(className: "gear-slot__word");
        private static Label Count(VisualElement slot) => slot.Q<Label>(className: "gear-slot__count");
        private static bool Seen(VisualElement e) => e.resolvedStyle.display != DisplayStyle.None;

        /// <summary>On the gear board of the fight the things hang without a word: the name is on the card one gets by pointing at it.</summary>
        private static void AllAreRight(List<VisualElement> slots, string where, bool withWords = true)
        {
            Assert.IsNotEmpty(slots, where);
            foreach (var slot in slots)
            {
                var (word, count, room) = (Word(slot), Count(slot), slot.contentRect);
                string which = $"{where}: {word.text}";
                Assert.AreEqual(room.height - 4f, slot.Q(className: "gear-slot__picture").layout.height, 1f, which);
                Assert.IsTrue(word.text.Length > 0, which);
                if (!withWords && !Seen(word)) continue;
                Assert.IsTrue(Seen(word), which);
                float Wide(Label label) => label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                bool beside = count.text.Length > 0 && count.worldBound.yMax > word.worldBound.yMin + 3f;
                Assert.LessOrEqual(Wide(word) + (beside ? Wide(count) + 4f : 0f), room.width, which);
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
                AllAreRight(slots, $"fight at {percent}%", false);
                Assert.IsTrue(slots.Where(s => !s.ClassListContains("gear-slot--empty")).All(s => !Seen(Word(s))), "what one wears is a picture");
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

        [Test] public void TheWordInASlotSaysWhichPieceItIs() => Cases.Run(this);
        [Case("Silver Sword", "Silver")]
        [Case("Harbor Hand Cap", "Harbor")]
        [Case("Moonfang", "Moonfang")]
        [Case("Cloak of Falling Stars", "Cloak")]
        [Case("Horn Bow of the Wild Hunt", "Bow")]
        [Case("Karn's Ember Staff", "Staff")]
        [Case("Elite Boglight Wand", "Boglight")]
        [Case("Elite Rootwall", "Rootwall")]
        [Case("Master Joiner Cap", "Joiner")]
        [Case("Two-Man Saw", "Saw")]
        [Case("Flour-Dusted Apron", "Apron")]
        [Case("Burr-Covered Boots", "Burr")]
        [Case("Last Word Maul", "Maul")]
        private void TheWordInASlotSaysWhichPieceItIs(string name, string word) => Assert.AreEqual(word, CombatPanel.SlotWord(name));

        [Test]
        public void WorkGearSaysWhatIsWornAndWhatBelongsInAnEmptySlot()
        {
            var session = Play(99, true);
            var skill = database.Get("fishing");
            Call("Select", skill);
            var tool = skill.EquipmentItems.First(i => i != null && i.EquipmentSlot == EquipmentSlot.Tool);
            var bait = database.AllItems.Where(i => i.IsBait).OrderByDescending(i => CombatPanel.SlotWord(i.DisplayName).Length).First();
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
                var words = slots.Select(s => Word(s).text).ToList();
                CollectionAssert.Contains(words, CombatPanel.SlotWord(tool.DisplayName));
                Assert.AreEqual(2, words.Count(w => w == "Ring"));
                Assert.AreEqual("500", slots.Select(s => Count(s).text).Single(t => t.Length > 0));
            }
        }

        /// <summary>The page in its own units: 1920x1080 and 1280x720, then the Steam Deck, and both again with "Text and button size" at its largest.</summary>
        private static readonly (Vector2 size, float larger)[] Pages = { (new(1920, 1080), 1f), (new(1821, 1138), 1f), (new(1600, 900), 1.2f), (new(1517, 948), 1.2f) };

        [Test]
        public void TheWorkGearWindowIsSeenWholeAtEverySizeWithTheTipAndTwoSets()
        {
            var session = Play(99, true);
            var setSize = typeof(VisualElement).GetMethod("SetSize", Hidden);
            var wrong = new List<string>();
            foreach (var skill in database.Skills.Where(s => SkillSets.All.Any(set => set.SkillId == s.Id)))
            {
                // Three pieces of each of its two sets: more sets nobody can wear.
                var pieces = database.AllItems.Where(i => i != null && i.IsEquipment && SkillSets.Of(i) is { IsOfFinds: false } set && set.SkillId == skill.Id).ToLookup(i => SkillSets.Of(i).IsLegendary);
                var of = pieces[true].OrderBy(i => i.EquipmentSlot).Take(3).ToList();
                of.AddRange(pieces[false].Where(i => of.All(o => o.EquipmentSlot != i.EquipmentSlot)).Take(3));
                foreach (var item in of) session.Equipment.Restore(skill.Id, item.EquipmentSlot, item.Id, database, 99);
                Call("Select", database.Get(skill.Id == "mining" ? "woodcutting" : "mining")); // the page that is open already would stay as it is
                bool longest = skill.Id is "fishing" or "smithing" or "cooking"; // the longest words; the others only where it is tightest
                foreach (var (size, larger) in Pages)
                    foreach (int percent in GameSettings.TextPercents)
                    {
                        if (!longest && (size.y > 900f || percent < 140)) continue;
                        string where = $"{skill.Id}, {size.x}x{size.y}, {percent}%";
                        PixelsPerPoint(larger);
                        setSize.Invoke(root.panel.visualTree, new object[] { size });
                        TextAt(percent);
                        Call("Select", skill);
                        Call("ToggleEquipmentDrawer");
                        Call("RefreshBetterGear");
                        var window = root.Q("equipment-drawer");
                        var tip = window.Q(className: "next-gear");
                        tip.style.display = DisplayStyle.Flex;
                        tip.Q<Label>(className: "next-gear__title").text = "Better: " + skill.EquipmentItems.Where(i => i != null).OrderByDescending(i => i.DisplayName.Length).First().DisplayName;
                        Frames();
                        Assert.AreEqual(2, window.Query(className: "equipment__set").ToList().Count, $"{where}, {string.Join(" ", of.Select(i => i.Id + "/" + session.Equipment.GetItemId(skill.Id, i.EquipmentSlot)))}, {BonusOverview.Sets(session, database, skill.Id).Count} worn, {root.Query(className: "equipment__set").ToList().Count} on the screen, page {((SkillDefinition)Get("selected"))?.Id}");
                        wrong.AddRange(CutOff(window).Select(fault => $"{where}: {fault}"));
                        // Over a slot the line under them is longer, and the window stays as it is.
                        var before = window.layout;
                        foreach (var slot in window.Query<Button>(className: "gear-slot").ToList())
                        {
                            using (var over = PointerEnterEvent.GetPooled()) { over.target = slot; slot.SendEvent(over); }
                            Picture(0);
                            wrong.AddRange(CutOff(window).Select(fault => $"{where}, over {Word(slot).text}: {fault}"));
                            if (window.layout != before) wrong.Add($"{where}, over {Word(slot).text}: the window changes its size");
                        }
                        Call("ToggleEquipmentDrawer");
                    }
            }
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        // Every word and every button in the window is whole, inside it and clear of the others; the window is on the page and leaves the page's own buttons free.
        private IEnumerable<string> CutOff(VisualElement window)
        {
            var all = window.worldBound;
            if (window.layout.yMax > window.parent.layout.height + .5f) yield return $"ends at {window.layout.yMax} of {window.parent.layout.height}";
            if (all.xMin < root.Q("skill-list").worldBound.xMax) yield return "covers the list of skills";
            foreach (string name in new[] { "equipment-toggle", "skill-mastery-button", "skill-bonus-button", "next-goal" })
                if (root.Q(name) is { } button && IsSeen(button) && button.worldBound.Overlaps(all)) yield return "covers " + name;
            var seen = window.Query<VisualElement>().Where(e => (e is Button || e is TextElement { text: { Length: > 0 } }) && IsSeen(e)).ToList();
            foreach (var e in seen)
            {
                string which = e is TextElement { text: { Length: > 0 } } said ? said.text.Replace('\n', ' ') : Word(e)?.text ?? e.name;
                var box = e.worldBound;
                if (box.xMin < all.xMin - 1f || box.xMax > all.xMax + 1f || box.yMin < all.yMin - 1f || box.yMax > all.yMax + 1f) yield return $"stands out: {which}";
                if (e is TextElement { text: { Length: > 0 } } text)
                {
                    bool wraps = text.resolvedStyle.whiteSpace is WhiteSpace.Normal or WhiteSpace.PreWrap;
                    var need = text.MeasureTextSize(text.text, text.contentRect.width + 1f, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (need.y > text.contentRect.height + 2f || !wraps && need.x > text.contentRect.width + 1.5f) yield return $"cut off: {which}";
                }
                foreach (var other in seen)
                    if (other != e && !other.Contains(e) && !e.Contains(other) && !(e is Label && other is Label && e.parent == other.parent && e.parent.ClassListContains("gear-slot"))
                        && Mathf.Min(box.xMax, other.worldBound.xMax) - Mathf.Max(box.xMin, other.worldBound.xMin) > 2f && Mathf.Min(box.yMax, other.worldBound.yMax) - Mathf.Max(box.yMin, other.worldBound.yMin) > 2f)
                        yield return $"lies over something: {which}";
            }
        }

        private static bool IsSeen(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }
    }
}
