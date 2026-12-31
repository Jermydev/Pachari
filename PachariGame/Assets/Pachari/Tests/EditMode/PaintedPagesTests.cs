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
    /// <summary>
    /// The pages that stand in their painting (Painted.uss): the bank on its shelves, the shop on its shelf, the gear on one board, the enemy in the open.
    /// Without boxes nothing holds a thing in its place any more, so these look whether it still stands where it belongs. The gathering pages are in CalmPagesTests.
    /// </summary>
    public class PaintedPagesTests : PageTests
    {
        private static readonly string[] Classes = { "melee", "ranged", "magic" };
        private bool everything;

        [SetUp] public void Keep() { everything = GameSettings.ShowEverything; GameSettings.ShowEverything = false; }

        [TearDown]
        public void PutBack()
        {
            GameSettings.ShowEverything = everything;
            Set("phoneLayout", false);
            root.RemoveFromClassList("phone");
        }

        private void Size(int width, int height, int text = 100)
        {
            root.Q("profile-screen").style.display = DisplayStyle.None;
            typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
            TextAt(text);
        }

        // The open game does that by itself.
        private void Redraw() { if (Get("combatPanel") is CombatPanel panel) { panel.Refresh(); panel.UpdateAnimation(0f, .1f); } }

        private void Frames(int count = 5)
        {
            Redraw();
            for (int i = 0; i < count; i++) Picture(200);
        }

        private static bool IsSeen(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity < .05f) return false;
            return true;
        }

        private static string Who(VisualElement e) => e == null ? "nothing" : $"{e.name} {string.Join(".", e.GetClasses())} in {e.parent?.name} {string.Join(".", e.parent?.GetClasses() ?? new string[0])}";

        private static bool Meet(Rect a, Rect b, float by = 2f) => Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > by && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > by;
        private static bool IsIn(Rect a, Rect all) => a.xMin >= all.xMin - 1f && a.xMax <= all.xMax + 1f && a.yMin >= all.yMin - 1f && a.yMax <= all.yMax + 1f;

        private static bool IsWhole(TextElement text)
        {
            bool wraps = text.resolvedStyle.whiteSpace is WhiteSpace.Normal or WhiteSpace.PreWrap;
            var need = text.MeasureTextSize(text.text, text.contentRect.width + 1f, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            return need.y <= text.contentRect.height + 2f && (wraps || need.x <= text.contentRect.width + 1.5f);
        }

        // ---- The bar at the top ----

        /// <summary>What can be clicked in the bar looks like a button, and only that. The open page has its golden frame instead.</summary>
        [Test] public void WhatCanBeClickedInTheBarHasTheBodyOfAButton() => Cases.Run(this);
        private void WhatCanBeClickedInTheBarHasTheBodyOfAButton([Values(1080, 956, 948, 900)] int height, [Values(100, 140)] int text)
        {
            Play(60, false);
            Size(height switch { 1080 => 1920, 956 => 1700, 948 => 1517, _ => 1600 }, height, text);
            Call("ShowBank");
            Frames();
            string Body(VisualElement e) => e.resolvedStyle.backgroundImage.texture is { } picture ? picture.name : "nothing";
            var bar = root.Q("header");
            var tiles = bar.Query(className: "nav-tile").ToList().Where(IsSeen).ToList();
            Assert.Greater(tiles.Count, 7);
            Assert.AreEqual(1, tiles.Count(t => Body(t) != "bar_button"), string.Join(", ", tiles.Select(Body)));
            Assert.AreNotEqual("bar_button", Body(tiles.Single(t => t.ClassListContains("skill-row--selected"))), "the open page looks like the others");
            var wrong = new List<string>();
            foreach (var tile in tiles)
            {
                var name = tile.Q<Label>(className: "nav-tile__name");
                if (!IsWhole(name)) wrong.Add($"{name.text} is cut off");
                if (tile.Q<Label>(className: "nav-tile__count") is { text: { Length: > 0 } } count && IsSeen(count) && !IsWhole(count)) wrong.Add($"the number of {name.text} is cut off");
                if (!IsIn(tile.worldBound, bar.worldBound)) wrong.Add($"{name.text} hangs out of the bar");
            }
            foreach (var part in new[] { root.Q("total-level-badge"), root.Q("header-more"), bar.Q(className: "goal-badge") }) if (IsSeen(part) && Body(part) != "bar_button") wrong.Add($"{part.name} has {Body(part)}");
            Assert.IsTrue(IsSeen(root.Q("total-level-badge")) && IsSeen(root.Q("header-more")));
            foreach (string quiet in new[] { "gold-wallet", "header__clock" }) if (Body(bar.Q(className: quiet)) != "nothing") wrong.Add($"{quiet} cannot be clicked and looks like a button: {Body(bar.Q(className: quiet))}");
            CollectionAssert.IsEmpty(wrong);
        }

        // ---- The bank ----

        private VisualElement Grid => root.Q("bank-view").Q(className: "bank__grid");
        private List<VisualElement> Slots => Grid.Children().Where(c => c.ClassListContains("bank-slot") && IsSeen(c)).ToList();

        private List<VisualElement> Things => Slots.Where(s => !s.ClassListContains("bank-slot--empty")).ToList();

        /// <summary>The planks are one picture that repeats, so every row of things has to be exactly as high as it.</summary>
        [Test] public void EveryRowOfTheBankStandsOnItsPlank() => Cases.Run(this);
        [Case(1920, 1080, 100)]
        [Case(1920, 1080, 125)]
        [Case(1920, 1080, 140)]
        [Case(1517, 948, 100)]
        [Case(2580, 1080, 100)]
        private void EveryRowOfTheBankStandsOnItsPlank(int width, int height, int text)
        {
            var session = Play(60, false);
            foreach (var item in database.AllItems.Take(90)) session.Inventory.Set(item.Id, 12_400);
            Size(width, height, text);
            Call("ShowBank");
            Frames();
            var slots = Slots;
            Assert.Greater(slots.Count, 60);
            float plank = Grid.resolvedStyle.backgroundSize.y.value, begins = Grid.contentRect.yMin;
            var rows = slots.GroupBy(s => Mathf.Round(s.layout.y)).OrderBy(r => r.Key).ToList();
            var wrong = new List<string>();
            for (int i = 0; i < rows.Count; i++)
                if (Mathf.Abs(rows[i].Key - begins - i * plank) > 1f) wrong.Add($"row {i} begins at {rows[i].Key}, its plank at {begins + i * plank}");
            if (rows.Count > 1 && rows[0].Count() is < 8 or > 18) wrong.Add($"{rows[0].Count()} things on a shelf");
            foreach (var row in rows)
            {
                var side = row.OrderBy(s => s.layout.x).ToList();
                for (int i = 1; i < side.Count; i++) if (side[i].layout.x < side[i - 1].layout.xMax - 1.5f) wrong.Add("two things stand in each other");
                if (side[^1].layout.xMax > Grid.contentRect.xMax + 1.5f) wrong.Add("a thing stands beside the shelf");
            }
            foreach (var words in slots.SelectMany(s => new[] { s.Q<Label>(className: "bank-slot__count"), s.Q<Label>(className: "bank-slot__name") }).Where(c => c != null && c.text.Length > 0 && IsSeen(c))) if (!IsWhole(words)) wrong.Add($"{words.text} is cut off");
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        /// <summary>The longest of them is "Ancient Lightning Rune". No name may lie on the number of the shelf above, on its own picture or on the name beside it.</summary>
        [Test] public void TheNamesOfTheRunesHaveRoomOnTheirShelf() => Cases.Run(this);
        private void TheNamesOfTheRunesHaveRoomOnTheirShelf([Values(1080, 1064, 948, 900)] int height, [Values(100, 125, 140)] int text)
        {
            var session = Play(60, false);
            var runes = database.AllItems.Where(i => i != null && i.IsRune).ToList();
            Assert.AreEqual(36, runes.Count);
            foreach (var rune in runes.Concat(database.AllItems.Where(i => i != null && !i.IsRune).Take(60))) session.Inventory.Set(rune.Id, 12_400); // so many that the page scrolls: the bar takes room too
            Grid.EnableInClassList("bank__grid--names", true);
            Size(height switch { 1080 => 1920, 1064 => 1949, 948 => 1517, _ => 1600 }, height, text);
            Call("ShowBank");
            Frames();
            Rect Words(VisualElement slot, string part) // the letters themselves, and not the box around them
            {
                var label = slot.Q<Label>(className: part);
                var (box, size) = (label.worldBound, label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined));
                return new Rect(box.center.x - size.x / 2f, part == "bank-slot__name" ? box.yMax - size.y : box.center.y - size.y / 2f, size.x, size.y);
            }
            var wrong = new List<string>();
            var things = Things;
            var ofRunes = things.Where(s => s.Q<Label>(className: "bank-slot__name").text.EndsWith(" Rune")).ToList();
            Assert.AreEqual(36, ofRunes.Count);
            foreach (var slot in ofRunes)
            {
                string name = slot.Q<Label>(className: "bank-slot__name").text;
                var words = Words(slot, "bank-slot__name");
                var label = slot.Q<Label>(className: "bank-slot__name");
                if (!IsWhole(label)) wrong.Add($"{name} is cut off");
                // On a screen of another size the letters are a hair wider, so a little room has to be left.
                float narrow = label.MeasureTextSize(name, label.contentRect.width - 4f, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined).y;
                float line = label.MeasureTextSize("Rune", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).y;
                if (narrow > 2.5f * line) wrong.Add($"{name} needs three lines with 4 less than {label.contentRect.width:0}");
                if (Meet(words, slot.Q(className: "bank-slot__icon").worldBound, 1f)) wrong.Add($"{name} lies on its picture");
                foreach (var other in things.Where(o => o != slot))
                {
                    if (Meet(words, Words(other, "bank-slot__count"), 3f)) wrong.Add($"{name} {words} lies on the number of {other.Q<Label>(className: "bank-slot__name").text} {Words(other, "bank-slot__count")}");
                    var beside = Words(other, "bank-slot__name");
                    if (Meet(new Rect(words.x - 3f, words.y, words.width + 6f, words.height), beside, 0f)) wrong.Add($"{name} {words} touches {other.Q<Label>(className: "bank-slot__name").text} {beside}");
                }
            }
            CollectionAssert.IsEmpty(wrong);
        }

        [Test]
        public void ANameInTheBankComesToTheThingOneIsAt()
        {
            var session = Play(60, false);
            foreach (var item in database.AllItems.Take(30)) session.Inventory.Set(item.Id, 3);
            Grid.EnableInClassList("bank__grid--names", false);
            Size(1920, 1080);
            Call("ShowBank");
            Frames();
            Label Name(VisualElement slot) => slot.Q<Label>(className: "bank-slot__name");
            Assert.AreEqual(0, Things.Count(s => IsSeen(Name(s))), "nobody points at anything");
            var there = Things[4];
            var pad = new PadNavigator(root);
            pad.Go(there); // what the controller and the Tab key do
            Frames();
            CollectionAssert.AreEqual(new[] { Name(there).text }, Things.Where(s => IsSeen(Name(s))).Select(s => Name(s).text));

            GameSettings.ShowEverything = true;
            Call("FrameHeader");
            Frames();
            Assert.IsTrue(Things.All(s => IsSeen(Name(s))), "the setting brings all names back");
            GameSettings.ShowEverything = false;
            Call("FrameHeader");
            Grid.EnableInClassList("bank__grid--names", true);
            Frames();
            Assert.IsTrue(Things.All(s => IsSeen(Name(s))), "names always");
        }

        // ---- The gear board ----

        private VisualElement Board => root.Q(className: "combat-loadout-panel");
        private List<VisualElement> Cells => root.Q("combat-equipment-slots").Children().Where(c => c.ClassListContains("combat-equipment-slot")).ToList();

        private GameSession Fighter(string style, bool fights)
        {
            var session = Play(98, true); // 99 would be celebrated over the page
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                if (database.AllItems.FirstOrDefault(i => i.EquipmentSkillId == style && i.Fits(style, slot)) is { } item) session.Equipment.Restore(style, slot, item.Id, database, 99);
            Call("Select", database.Get(style));
            if (!fights) return session;
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], style), session.Combat.LastMessage);
            return session;
        }

        [Test]
        public void TheGearBoardIsTheSameBeforeAndDuringAFight()
        {
            Size(1920, 1080);
            foreach (string style in Classes)
            {
                Dictionary<string, Rect> Places(bool fights)
                {
                    Fighter(style, fights);
                    Frames();
                    var all = Board.Query<Button>().Where(b => IsSeen(b) && b.name.Length > 0).ToList().ToDictionary(b => b.name, b => b.worldBound);
                    foreach (var cell in Cells) all[cell.GetClasses().First(c => c.StartsWith("gear-cell--"))] = cell.worldBound;
                    foreach (string part in new[] { "special-bar", "combat-stage-block" }) all[part] = Board.Q(part)?.worldBound ?? default;
                    return all;
                }
                var before = Places(false);
                var during = Places(true);
                CollectionAssert.IsSubsetOf(new[] { "class-defence", "combat-stance", "combat-goals-button", "special-bar", "combat-stage-block" }, before.Keys);
                CollectionAssert.AreEquivalent(before.Keys, during.Keys, style);
                foreach (var (name, place) in before)
                    Assert.Less((place.center - during[name].center).magnitude, 3f, $"{style}: {name} moves when the fight begins");
            }
        }

        [Test] public void NothingOnTheGearBoardLiesOverAnotherThing() => Cases.Run(this);
        private void NothingOnTheGearBoardLiesOverAnotherThing([ValueSource(nameof(Classes))] string style, [Values(1080, 948, 900)] int height, [Values(100, 140)] int text, [Values(false, true)] bool fights)
        {
            Size(height == 1080 ? 1920 : height == 948 ? 1517 : 1600, height, text);
            Fighter(style, fights);
            Frames();
            var board = Board.worldBound;
            var wrong = new List<string>();
            var parts = Board.Query<VisualElement>().Where(e => (e is Button || e.ClassListContains("combat-equipment-slot") || e is Label { text: { Length: > 0 } }) && IsSeen(e)).ToList();
            string Of(VisualElement e) => e.name.Length > 0 ? e.name : e is TextElement { text: { Length: > 0 } } t ? t.text : e.GetClasses().LastOrDefault();
            foreach (var e in parts)
            {
                if (!IsIn(e.worldBound, board)) wrong.Add($"{Of(e)} hangs beside the board");
                if (e is TextElement { text: { Length: > 0 } } words && !IsWhole(words)) wrong.Add($"{words.text} is cut off");
                foreach (var other in parts)
                    if (other != e && !other.Contains(e) && !e.Contains(other) && e.parent != other.parent?.parent && Meet(e.worldBound, other.worldBound, 5f)) wrong.Add($"{Of(e)} lies over {Of(other)}");
            }
            foreach (var one in root.Q("combat-classes").Children()) if (Cells.Any(c => Meet(c.worldBound, one.worldBound))) wrong.Add($"{one.name} stands on the gear");
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        /// <summary>Every potion, food, arrow, bolt and rune there is, and millions of it: its word and its number are whole and lie beside or above each other. The slots stay as they are.</summary>
        [Test] public void TheWordsAndNumbersOnTheGearBoardAreWhole() => Cases.Run(this);
        private void TheWordsAndNumbersOnTheGearBoardAreWhole([ValueSource(nameof(Classes))] string style)
        {
            const long many = 8_888_888;
            var things = database.HealingItems.Select(i => (slot: EquipmentSlot.Potion, item: i)).ToList();
            if (style != "melee") things.AddRange(database.GearFor(style, EquipmentSlot.Ammo).Where(i => i.IsAmmo).Select(i => (EquipmentSlot.Ammo, i)));
            Assert.Greater(things.Count, 20);
            foreach (var (_, item) in things) Assert.Greater(item.DisplayName.Length, 0);
            Size(1920, 1080);
            var session = Fighter(style, true);
            var counted = (List<(Button button, GearSlot look, Label name, Label shortName, EquipmentSlot slot, ItemDefinition item, ItemDefinition worn)>)typeof(CombatPanel).GetField("countedSlots", Hidden).GetValue(Get("combatPanel"));
            // What the panel itself writes for each of them.
            string WordOf(EquipmentSlot slot, ItemDefinition item) => item.IsRune ? DamageWords.Name(item.RuneElement) : CombatPanel.SlotWord(slot == EquipmentSlot.Potion ? CombatPanel.PotionKind(item) : item.DisplayName);
            var words = things.GroupBy(t => t.slot).ToDictionary(g => g.Key, g => g.Select(t => WordOf(t.slot, t.item)).Distinct().ToList());
            var potion = database.HealingItems.First();
            session.Inventory.Set(potion.Id, many);
            session.Equipment.Restore("combat", EquipmentSlot.Potion, potion.Id, database, 99);
            foreach (var item in database.GearFor(style, EquipmentSlot.Ammo).Where(i => i.IsAmmo)) session.Inventory.Set(item.Id, many);
            var wrong = new List<string>();
            foreach (var (width, height) in new[] { (1920, 1080), (1949, 1064), (1517, 948), (1600, 900) })
                foreach (int text in new[] { 100, 140 })
                {
                    Size(width, height, text);
                    Frames();
                    CollectionAssert.IsSubsetOf(words.Keys, counted.Select(c => c.slot).ToList(), style);
                    foreach (var (slot, all) in words)
                    {
                        var (button, look, _, _, _, now, _) = counted.Single(c => c.slot == slot);
                        Label word = button.Q<Label>(className: "gear-slot__word"), count = button.Q<Label>(className: "gear-slot__count");
                        Assert.AreEqual(WordOf(slot, now), word.text);
                        Rect Letters(Label label, bool atTheRight)
                        {
                            var (box, size) = (label.worldBound, label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined));
                            bool middle = label.resolvedStyle.unityTextAlign == TextAnchor.LowerCenter && !atTheRight;
                            return new Rect(middle ? box.center.x - size.x / 2f : atTheRight ? box.xMax - size.x : box.xMin, box.yMax - label.resolvedStyle.paddingBottom - size.y, size.x, size.y);
                        }
                        foreach (string say in all)
                        {
                            look.Say(say, left: many);
                            for (int i = 0; i < 4; i++) Picture(20);
                            string where = $"{width}x{height}, {text}%: {say} {count.text}";
                            var (room, chest) = (button.worldBound, Cells.First(c => c.ClassListContains("gear-cell--chest")).worldBound);
                            if (Mathf.Abs(room.width - chest.width) > 1.1f || Mathf.Abs(room.height - chest.height) > 1.1f) wrong.Add($"{where}: the slot is {room.size} and the one of the chest {chest.size}");
                            var number = Letters(count, true);
                            if (!IsWhole(count) || !IsIn(number, room)) wrong.Add($"{where}: the number is cut off, {number} in {room}");
                            if (count.resolvedStyle.fontSize < 9.5f) wrong.Add($"{where}: the number is only {count.resolvedStyle.fontSize} high");
                            if (!IsSeen(word)) continue; // too low for a word
                            var letters = Letters(word, false);
                            if (!IsWhole(word) || !IsIn(letters, room)) wrong.Add($"{where}: the word is cut off, {letters} in {room}");
                            if (word.resolvedStyle.fontSize < 11.5f) wrong.Add($"{where}: the word is only {word.resolvedStyle.fontSize} high");
                            if (Meet(new Rect(letters.x, letters.y, letters.width + 3f, letters.height), number, 1f)) wrong.Add($"{where}: the word {letters} and the number {number} lie on each other");
                        }
                        look.Say(WordOf(slot, now), left: many);
                    }
                }
            CollectionAssert.IsEmpty(wrong);
        }

        /// <summary>In a raid the gear board is not there. What is brought for it stands on a shelf, the number above the name.</summary>
        [Test]
        public void TheNamesAndNumbersOfWhatARaidNeedsAreWhole()
        {
            var session = Play(99, true);
            var wrong = new List<string>();
            foreach (var item in database.AllItems.Where(i => i != null)) if (RaidCatalog.Bosses.Any(b => b.Supplies.Any(s => s.ItemId == item.Id))) session.Inventory.Set(item.Id, 8_888_888);
            foreach (var (width, height) in new[] { (1920, 1080), (1949, 1064), (1517, 948), (1600, 900) })
                foreach (int text in new[] { 100, 140 })
                {
                    Size(width, height, text);
                    Call("OpenParty");
                    Frames();
                    var rows = root.Q("raid-view").Query(className: "raid-supply").ToList().Where(IsSeen).ToList();
                    Assert.IsNotEmpty(rows, $"{width}x{height}, {text}%");
                    var labels = rows.SelectMany(r => new[] { "raid-supply__name", "raid-supply__count", "raid-supply__own" }.Select(c => r.Q<Label>(className: c))).Where(IsSeen).ToList();
                    Assert.IsTrue(labels.Any(l => l.text.Contains("8,888,888")), string.Join(", ", labels.Select(l => l.text)));
                    foreach (var label in labels)
                    {
                        if (!IsWhole(label)) wrong.Add($"{width}x{height}, {text}%: {label.text} is cut off");
                        foreach (var other in labels) if (other != label && Meet(label.worldBound, other.worldBound, 3f)) wrong.Add($"{width}x{height}, {text}%: {label.text} lies on {other.text}");
                    }
                }
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        [Test]
        public void EveryPieceOfGearIsReachedByTheController()
        {
            Size(1920, 1080);
            Fighter("ranged", false);
            Frames();
            foreach (var window in root.Query(className: "skill-party").ToList()) window.style.display = DisplayStyle.None; // the first act of a new player begins over the page
            Frames(1);
            var pad = new PadNavigator(root);
            foreach (var part in Cells.OfType<Button>().Cast<VisualElement>().Append(root.Q("class-defence")).Append(root.Q("combat-stance")).Concat(Classes.Select(c => root.Q("class-" + c))))
                Assert.IsTrue(pad.CanReach(part), $"{part.name} {string.Join(".", part.GetClasses())} at {part.worldBound}: {Who(root.panel.Pick(part.worldBound.center))}");
        }

        [Test]
        public void APhoneKeepsItsOwnPlaces()
        {
            Fighter("melee", true);
            Set("phoneLayout", true);
            root.AddToClassList("phone");
            Redraw(); // a whole frame would see that this is no phone
            Assert.IsNull(root.Q("combat-guard"), "Defense has its own row in the menu there");
            Assert.IsNotNull(root.Q(className: "combat-scene").Q("special-bar"));
            foreach (string part in new[] { "combat-stage-block", "combat-stance" }) Assert.IsNotNull(root.Q(className: "combat-stage__footer").Q(part), part);
            Assert.IsNull(root.Q(className: "combat-scene").Q(className: "combat-enemy-sheet"));
        }

        // ---- The fight ----

        /// <summary>The panel says what the enemy is and never judges the choice of the player.</summary>
        [Test]
        public void ThePanelOfAnEnemyNamesItsElementAndNeverTheChoiceOfThePlayer()
        {
            foreach (string style in Classes)
            {
                Size(1920, 1080);
                var session = Fighter(style, true);
                Frames();
                var enemy = session.Combat.CurrentEnemy;
                var panel = root.Q(className: "combat-enemy-sheet").Q<EnemyPanel>();
                var said = panel.Query<Label>().ToList().Where(IsSeen).Select(l => l.text).ToList();
                foreach (string name in new[] { "Element", "Weak to", "Resists", "Hits you for", "Chance to hit you", "Defense", "Dodges" }) CollectionAssert.Contains(said, name, style);
                CollectionAssert.Contains(said, DamageWords.Name(enemy.Spot.Element.Value));
                CollectionAssert.Contains(said, $"{session.Combat.ChanceToHitYou(style)}%");
                CollectionAssert.Contains(said, $"{enemy.Spot.Dodge}%");
                foreach (var type in Enum.GetValues(typeof(CombatDamageType)).Cast<CombatDamageType>().Where(t => DamageTypes.Hits.Contains(t) && style == "magic"))
                    CollectionAssert.DoesNotContain(said, DamageWords.Name(type), "a mage does not need the kinds of weapons");
                foreach (var label in root.Q("combat-stage").Query<Label>().ToList().Where(IsSeen)) StringAssert.DoesNotMatch(@"\b([Ww]rong|right for)\b", label.text, style);
            }
        }

        private static void Click(Button button)
        {
            using var e = NavigationSubmitEvent.GetPooled();
            e.target = button;
            button.SendEvent(e);
        }

        private ElementWheel Wheel => root.Q<ElementWheel>();
        private Button NowElement => root.Q(className: "combat-loadout-panel").Q<Button>("element-now");
        private Button OnWheel(CombatDamageType type) => Wheel.Q<Button>("wheel-" + DamageWords.Of(type));

        // A mage who stands in front of the enemies of a place, with runes of the first three elements.
        private GameSession BeforeAFight(int level)
        {
            var session = Fighter("magic", false);
            session.Skills.SetXp("magic", XpTable.XpForLevel(level));
            foreach (string rune in database.AllItems.Where(i => i.IsRune).Select(i => i.Id)) session.Inventory.Set(rune, 0);
            foreach (string rune in new[] { "rune_fire_1", "rune_ice_1" }) session.Inventory.Set(rune, 1240);
            Assert.IsTrue(session.Combat.ChooseType(CombatDamageType.Fire));
            ((CombatPanel)Get("combatPanel")).ShowForSkill("magic");
            ((CombatPanel)Get("combatPanel")).ShowArea("goblin_forest");
            Frames();
            return session;
        }

        /// <summary>One button says what the spells are made of. It opens the wheel, a click there chooses and closes it, and everything else closes it without a change.</summary>
        [Test]
        public void AMageChoosesTheElementOnTheWheel()
        {
            Size(1920, 1080);
            var session = BeforeAFight(8);
            var combat = session.Combat;
            string Said() => string.Join(" ", NowElement.Query<Label>().ToList().Where(IsSeen).Select(l => l.text));
            Assert.IsTrue(IsSeen(NowElement));
            Assert.IsFalse(IsSeen(root.Q(className: "combat-loadout-panel").Q("element-fire")), "the six buttons are only for the phone");
            Assert.AreEqual("Fire 1,240 runes", Said());
            Assert.IsNull(Wheel);

            Click(NowElement);
            Frames();
            Assert.IsNotNull(Wheel);
            foreach (var type in DamageTypes.Circle)
                Assert.AreEqual(!combat.IsOpen(type) ? $"Level {combat.OpensAt(type)}" : combat.RunesHeld(type) > 0 ? "1,240" : "none", OnWheel(type).Q<Label>().text, type.ToString());
            CollectionAssert.AreEqual(new[] { OnWheel(CombatDamageType.Fire) }, Wheel.Query<Button>(className: "element-wheel__place--chosen").ToList());
            var spot = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.DisplayName == root.Q(className: "enemy-card__title").Q<Label>().text).Spot;
            foreach (var type in DamageTypes.Circle)
                Assert.AreEqual(spot.MatchOf(type) != TypeMatch.Plain, Wheel.Q("wheel-ring-" + DamageWords.Of(type)) != null, $"a ring round what it is weak to and what it resists: {type}");

            var closed = DamageTypes.Circle.First(e => !combat.IsOpen(e));
            Click(OnWheel(closed));
            Assert.AreEqual(CombatDamageType.Fire, combat.Element, "one that is not open yet cannot be chosen");
            Assert.AreEqual(AmmoWords.OpensAt(closed, combat.OpensAt(closed)), Wheel.Q<Label>(className: "element-wheel__why").text);
            Click(OnWheel(CombatDamageType.Ice));
            Assert.IsNull(Wheel, "it closes by itself");
            Assert.AreEqual(CombatDamageType.Ice, combat.Element);
            Frames();
            Assert.AreEqual("Ice 1,240 runes", Said());

            Click(NowElement);
            Click(OnWheel(CombatDamageType.Water));
            Frames();
            Assert.AreEqual((CombatDamageType.Water, "Water No water runes"), (combat.Element, Said()));
            Assert.IsTrue(NowElement.ClassListContains("element-now--none"));

            Click(root.Q(className: "enemy-card").Q<Button>("enemy-element"));
            Assert.IsNotNull(Wheel, "the element in the box of the enemy opens the same one");
            Assert.IsTrue((bool)Call("CloseTopWindow"), "Escape and the back button of a controller");
            Assert.IsNull(Wheel);
            Click(NowElement);
            Click(NowElement);
            Assert.IsNull(Wheel, "the button again");
            Click(NowElement);
            Frames();
            using (var down = PointerDownEvent.GetPooled()) { down.target = Wheel; Wheel.SendEvent(down); }
            Assert.IsNull(Wheel, "a click beside it");
            Assert.AreEqual(CombatDamageType.Water, combat.Element, "without a change");
        }

        /// <summary>The box of the enemy opens the same wheel. It shows what is best now, and the fight goes on.</summary>
        [Test]
        public void InAFightTheWheelShowsWhatIsBest()
        {
            Size(1920, 1080);
            var session = Fighter("magic", true);
            Frames();
            var combat = session.Combat;
            var spot = combat.CurrentEnemy.Spot;
            Click(root.Q(className: "combat-enemy-sheet").Q<Button>("enemy-element"));
            Frames();
            foreach (var type in DamageTypes.Circle) Assert.AreEqual(spot.MatchOf(type) != TypeMatch.Plain, Wheel.Q("wheel-ring-" + DamageWords.Of(type)) != null, type.ToString());
            Assert.IsTrue(combat.IsActive, "the fight goes on");
        }

        // Another weapon, chosen while the fight goes on.
        private static void Take(GameSession session, string owner, ItemDefinition next)
        {
            session.Inventory.Set(next.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(owner, EquipmentSlot.Tool, next), session.Combat.LastMessage);
            Assert.AreSame(next, session.Combat.NextWeapon(owner));
        }

        /// <summary>What was chosen in a fight stands beside what is used now, on the button, on the wheel and in the corner of the slot, and all of it can be read.</summary>
        [Test] public void WhatWaitsForTheNextEnemyStandsBesideWhatIsUsedNow() => Cases.Run(this);
        private void WhatWaitsForTheNextEnemyStandsBesideWhatIsUsedNow([Values(1080, 1064, 948, 900)] int height, [Values(100, 125, 140)] int text)
        {
            Size(height switch { 1080 => 1920, 1064 => 1949, 948 => 1517, _ => 1600 }, height, text);
            var wrong = new List<string>();
            void Whole(VisualElement part, string where)
            {
                foreach (var label in part.Query<Label>().ToList()) if (IsSeen(label) && label.text.Length > 0 && !IsWhole(label)) wrong.Add($"{where}: {label.text} is cut off");
                foreach (var label in NowElement.Query<Label>().ToList())
                    if (IsSeen(label) && !IsIn(label.worldBound, NowElement.worldBound)) wrong.Add($"{where}: {label.text} {label.worldBound} hangs out of the button {NowElement.worldBound}");
            }
            void Corner(string style, string cell, ItemDefinition next)
            {
                var slot = Cells.Single(e => e.ClassListContains(cell));
                var corner = slot.Q("slot-next");
                Assert.IsNotNull(corner, $"{style} {cell}");
                Assert.AreSame(next.Icon, corner.Q<Image>().image);
                Assert.AreEqual($"{next.DisplayName} from the next enemy on.", CombatPanel.WaitsAt(slot), "on its card");
                Whole(corner, $"{style} {cell}");
                if (!IsIn(corner.worldBound, slot.worldBound)) wrong.Add($"{style} {cell}: {corner.worldBound} is outside of the slot {slot.worldBound}");
                if (slot.Q<Label>(className: "gear-slot__word") is { } word && IsSeen(word) && Meet(corner.worldBound, word.worldBound, 4f)) wrong.Add($"{style} {cell}: it lies over the word of the slot");
            }

            // Where everything on the board stands. The words above and in the button come and go, and nothing else moves.
            Dictionary<string, Rect> Places()
            {
                var all = Board.Query<Button>().Where(b => IsSeen(b) && b.name.Length > 0).ToList().ToDictionary(b => b.name, b => b.worldBound);
                foreach (var cell in Cells) all[cell.GetClasses().First(c => c.StartsWith("gear-cell--"))] = cell.worldBound;
                foreach (string part in new[] { "special-bar", "combat-stage-block" }) all[part] = Board.Q(part)?.worldBound ?? default;
                return all;
            }
            void NothingMoves(string style, Dictionary<string, Rect> before)
            {
                foreach (var (name, place) in Places())
                    if (!before.TryGetValue(name, out var was)) wrong.Add($"{style}: {name} is new");
                    else if ((place.center - was.center).magnitude > 1.5f || (place.size - was.size).magnitude > 1.5f) wrong.Add($"{style}: {name} moves from {was} to {place}");
            }
            var hint = root.Q(className: "next-gear"); // the hint for better gear is about something else, and comes and goes by itself
            GameSession Begin(string style)
            {
                var fighter = Fighter(style, true);
                Call("RefreshNextGear");
                hint.style.display = DisplayStyle.None;
                Frames();
                return fighter;
            }
            // One line in the place of the heading. Where a sentence has no room there is a shorter one, and at last the heading: the slot shows what waits in any case.
            void Line(params string[] longestFirst)
            {
                var (heading, says) = (Board.Q<Label>("damage-type-line"), Board.Q<Label>("damage-type-switch"));
                Assert.AreNotEqual(IsSeen(heading), says.text.Length > 0, "one of them");
                string shown = says.text.Length > 0 ? says.text : heading.text;
                if (text == 100) Assert.AreEqual(longestFirst[0], shown);
                else CollectionAssert.Contains(longestFirst, shown);
            }

            var session = Begin("magic");
            session.Combat.TakeType(CombatDamageType.Water);
            Frames();
            var places = Places();
            Click(NowElement);
            Click(OnWheel(CombatDamageType.Lightning)); // the longest name
            Assert.IsNull(Wheel, "it closes by itself");
            Assert.AreEqual((CombatDamageType.Water, CombatDamageType.Lightning, true), (session.Combat.Element, session.Combat.NextType("magic").GetValueOrDefault(), session.Combat.IsActive));
            Frames();
            string Said() => string.Join(" ", NowElement.Query<Label>().ToList().Where(IsSeen).Select(l => l.text));
            StringAssert.IsMatch("^Water .* runes Switching to Lightning next$", Said());
            Line("Element");
            Whole(Board.Q("damage-type"), "magic");
            NothingMoves("magic", places);
            Click(NowElement);
            Frames();
            Assert.AreEqual("next", OnWheel(CombatDamageType.Lightning).Q<Label>().text);
            CollectionAssert.AreEqual(new[] { OnWheel(CombatDamageType.Lightning) }, Wheel.Query<Button>(className: "element-wheel__place--next").ToList());
            CollectionAssert.AreEqual(new[] { OnWheel(CombatDamageType.Water) }, Wheel.Query<Button>(className: "element-wheel__place--chosen").ToList());
            Whole(Wheel, "the wheel");
            Wheel.Close();
            var staff = database.FindItem("oak_staff");
            Take(session, "magic", staff);
            Frames();
            Line($"Switching to {staff.DisplayName} next");
            Whole(Board.Q("damage-type"), "magic, a staff too");
            NothingMoves("magic, a staff too", places);
            Corner("magic", "gear-cell--weapon", staff);
            var elsewhere = session.Combat.FightsElsewhere;
            session.Combat.FightsElsewhere = () => true;
            Frames();
            Line("Switching to Lightning after this fight"); // the button has no room for so many words, so they stand above it
            StringAssert.IsMatch("^Water .* runes$", Said());
            Whole(Board.Q("damage-type"), "magic in a raid");
            NothingMoves("magic in a raid", places);
            session.Combat.FightsElsewhere = elsewhere;

            session = Begin("ranged");
            places = Places();
            Click(Board.Q<Button>("arrow-points-blunt"));
            Frames();
            Line("Switching to Blunt tips next");
            var bow = database.FindItem("yew_bow");
            Take(session, "ranged", bow);
            Frames();
            Line("Switching to Yew Bow and Blunt tips next", "Switching to Blunt tips next");
            Assert.AreEqual("arrow-points-blunt", Board.Query<Button>(className: "damage-type__next").ToList().Single().name);
            Assert.AreEqual(("Blunt\ntips", "Needle\npiercing"), (Board.Q<Button>("arrow-points-blunt").text, Board.Q<Button>("arrow-points-piercing").text));
            Whole(Board.Q("damage-type"), "ranged");
            NothingMoves("ranged", places);
            Corner("ranged", "gear-cell--weapon", bow);
            session.Combat.FightsElsewhere = () => true;
            Frames();
            Line("Switching to Blunt tips after this fight"); // the bow has no room, and its slot shows it
            Whole(Board.Q("damage-type"), "ranged in a raid");
            NothingMoves("ranged in a raid", places);
            session.Combat.FightsElsewhere = elsewhere;

            session = Begin("melee");
            places = Places();
            var maul = database.FindItem("icebreaker_maul");
            Take(session, "melee", maul);
            Frames();
            Line("Switching to Icebreaker Maul next");
            Whole(Board.Q("damage-type"), "melee");
            NothingMoves("melee", places);
            Corner("melee", "gear-cell--weapon", maul);
            if (Cells.Single(e => e.ClassListContains("gear-cell--offhand")) is Button) Corner("melee", "gear-cell--offhand", maul); // it takes that hand too
            // The longest name of a sword, and a shield.
            var (sword, shield) = (database.FindItem("mainspring_sabre"), database.FindItem("aetherite_shield"));
            Take(session, "melee", sword);
            Take(session, "defence", shield);
            Frames();
            Line($"Switching to {sword.DisplayName} next", "Type of damage: Slashing"); // both have no room, and the slot of the shield shows it
            Whole(Board.Q("damage-type"), "melee, sword and shield");
            session.Combat.FightsElsewhere = () => true;
            Frames();
            Line("Type of damage: Slashing"); // so long a name has no room here, but both slots show what waits
            Whole(Board.Q("damage-type"), "melee in a raid");
            NothingMoves("melee in a raid", places);
            session.Combat.FightsElsewhere = elsewhere;
            CollectionAssert.IsEmpty(wrong);
        }

        // A click on the slot, and then on a piece or a button in the window that opens.
        private void Pick(string cell, string what)
        {
            Click((Button)Cells.Single(e => e.ClassListContains(cell)));
            Frames(2);
            var window = root.Q("combat-equipment-picker-items").parent;
            var choice = window.Query<Button>().ToList().First(b => IsSeen(b) && (b.text == what || b.Query<Label>().ToList().Any(l => l.text == what)));
            Assert.IsTrue(choice.enabledInHierarchy, what);
            Click(choice);
            Frames(2);
        }

        /// <summary>With real clicks on the fight page: chosen, taken back by a click on what is used now, chosen again, and in the hands when the next enemy comes.</summary>
        [Test]
        public void WhatIsChosenInAFightCanBeTakenBackAndCountsForTheNextEnemy()
        {
            Size(1920, 1080);
            void NextEnemy(CombatManager combat)
            {
                Assert.IsTrue(combat.IsActive);
                for (int i = 0; i < 40000 && RaidFighter.Styles.Append("defence").Any(o => combat.NextType(o) != null || combat.NextWeapon(o) != null); i++) combat.Tick(.25f);
                Frames();
                Assert.IsTrue(combat.IsActive, combat.LastMessage);
            }
            // A mage on the wheel.
            var session = Fighter("magic", true);
            session.Combat.TakeType(CombatDamageType.Fire);
            Frames();
            void OnTheWheel(CombatDamageType type, CombatDamageType? then)
            {
                Click(NowElement);
                Frames(2);
                Click(OnWheel(type));
                Assert.IsNull(Wheel);
                Assert.AreEqual((CombatDamageType.Fire, then), (session.Combat.Element, session.Combat.NextType("magic")));
            }
            OnTheWheel(CombatDamageType.Water, CombatDamageType.Water);
            OnTheWheel(CombatDamageType.Fire, null);
            OnTheWheel(CombatDamageType.Ice, CombatDamageType.Ice);
            NextEnemy(session.Combat);
            Assert.AreEqual(CombatDamageType.Ice, session.Combat.Element);
            StringAssert.StartsWith("Ice ", string.Join(" ", NowElement.Query<Label>().ToList().Where(IsSeen).Select(l => l.text)));

            // A ranger with other points and another bow.
            session = Fighter("ranged", true);
            Frames();
            void Points(CombatDamageType type, CombatDamageType? then)
            {
                Click(Board.Q<Button>("arrow-points-" + DamageWords.Of(type)));
                Frames(2);
                Assert.AreEqual((CombatDamageType.Piercing, then), (session.Combat.ArrowPoints, session.Combat.NextType("ranged")));
            }
            Points(CombatDamageType.Blunt, CombatDamageType.Blunt);
            Points(CombatDamageType.Piercing, null);
            Points(CombatDamageType.Slashing, CombatDamageType.Slashing);
            string held = session.Equipment.GetItemId("ranged", EquipmentSlot.Tool);
            var bow = database.FindItem("yew_bow");
            session.Inventory.Set(bow.Id, 1);
            Pick("gear-cell--weapon", bow.DisplayName);
            Assert.AreEqual((held, bow), (session.Equipment.GetItemId("ranged", EquipmentSlot.Tool), session.Combat.NextWeapon("ranged")));
            Pick("gear-cell--weapon", "Keep it");
            Assert.AreEqual((held, (ItemDefinition)null), (session.Equipment.GetItemId("ranged", EquipmentSlot.Tool), session.Combat.NextWeapon("ranged")));
            Pick("gear-cell--weapon", bow.DisplayName);
            NextEnemy(session.Combat);
            Assert.AreEqual((CombatDamageType.Slashing, bow.Id), (session.Combat.ArrowPoints, session.Equipment.GetItemId("ranged", EquipmentSlot.Tool)));

            // A knight with sword and shield takes a maul, which needs both hands.
            session = Fighter("melee", false);
            var sword = database.FindItem("iron_sword");
            session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory);
            Assert.IsTrue(session.Equipment.Restore("melee", EquipmentSlot.Tool, sword.Id, database, 99));
            var shield = database.AllItems.First(i => i.EquipmentSkillId == "defence" && i.EquipmentSlot == EquipmentSlot.Tool);
            if (string.IsNullOrEmpty(session.Equipment.GetItemId("defence", EquipmentSlot.Tool))) Assert.IsTrue(session.Equipment.Restore("defence", EquipmentSlot.Tool, shield.Id, database, 99));
            string shieldHeld = session.Equipment.GetItemId("defence", EquipmentSlot.Tool);
            Assert.IsTrue(session.Combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], "melee"), session.Combat.LastMessage);
            Frames();
            var maul = database.FindItem("icebreaker_maul");
            session.Inventory.Set(maul.Id, 1);
            Pick("gear-cell--weapon", maul.DisplayName);
            Assert.AreEqual((sword.Id, shieldHeld, maul), (session.Equipment.GetItemId("melee", EquipmentSlot.Tool), session.Equipment.GetItemId("defence", EquipmentSlot.Tool), session.Combat.NextWeapon("melee")));
            Pick("gear-cell--weapon", "Keep it");
            Assert.IsNull(session.Combat.NextWeapon("melee"));
            Click((Button)Cells.Single(e => e.ClassListContains("gear-cell--weapon")));
            Frames(2);
            var off = root.Q("combat-equipment-picker-items").parent.Query<Button>().ToList().First(b => b.text == "Take it off");
            Click(off);
            Assert.AreEqual("You can take it off after this fight.", root.Q<Label>("combat-equipment-caption").text, "it says why");
            Assert.AreEqual(sword.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            ((CombatPanel)Get("combatPanel")).CloseTopWindow();
            Pick("gear-cell--weapon", maul.DisplayName);
            long shields = session.Inventory.Count(shieldHeld);
            NextEnemy(session.Combat);
            Assert.AreEqual(maul.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.IsTrue(string.IsNullOrEmpty(session.Equipment.GetItemId("defence", EquipmentSlot.Tool)), "both hands");
            Assert.AreEqual(shields + 1, session.Inventory.Count(shieldHeld), "the shield is in the bank");
        }

        /// <summary>Nothing was in this hand: then what waits is taken back with "Leave it empty", and it lies in the bank at the next enemy too.</summary>
        [Test] public void AnEmptyHandCanStayEmpty() => Cases.Run(this);
        private void AnEmptyHandCanStayEmpty([Values("melee", "defence")] string owner)
        {
            Size(1920, 1080);
            var session = Fighter("melee", false);
            var combat = session.Combat;
            var piece = database.FindItem(owner == "melee" ? "iron_sword" : "rootwall");
            foreach (string hand in new[] { "melee", "defence" }) session.Equipment.Unequip(hand, EquipmentSlot.Tool, session.Inventory);
            session.Inventory.Set(piece.Id, 1);
            Assert.IsTrue(combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], "melee"), combat.LastMessage);
            Frames();
            string cell = owner == "melee" ? "gear-cell--weapon" : "gear-cell--offhand";
            Pick(cell, piece.DisplayName);
            Assert.AreSame(piece, combat.NextWeapon(owner));
            Pick(cell, "Leave it empty");
            Assert.AreEqual(((ItemDefinition)null, "Your hand stays empty."), (combat.NextWeapon(owner), combat.LastMessage));
            Assert.IsFalse(IsSeen(root.Q("combat-equipment-modal")), "the window closes");
            Assert.IsFalse(combat.TakeBack(owner), "nothing waits any more");
            int enemies = 0;
            void Count(string _) => enemies++;
            combat.EnemyDefeated += Count;
            for (int i = 0; i < 40000 && enemies < 2; i++) combat.Tick(.25f);
            combat.EnemyDefeated -= Count;
            Assert.AreEqual(2, enemies, combat.LastMessage);
            Assert.IsTrue(string.IsNullOrEmpty(session.Equipment.GetItemId(owner, EquipmentSlot.Tool)));
            Assert.AreEqual(1, session.Inventory.Count(piece.Id));
        }

        /// <summary>"Better gear" does not say that a weapon is on while it still waits.</summary>
        [Test]
        public void TheNoticeSaysWhatWaits()
        {
            Size(1920, 1080);
            var session = Fighter("ranged", true);
            var (bow, hood) = (database.FindItem("yew_bow"), database.AllItems.Last(i => i.Fits("ranged", EquipmentSlot.Helmet)));
            GearSwap Swap(ItemDefinition item) => new() { Skill = database.Get("ranged"), Slot = item.EquipmentSlot, New = item, Lost = Array.Empty<string>() };
            foreach (var item in new[] { bow, hood }) session.Inventory.Set(item.Id, 1);
            Call("WearChosen", new List<GearSwap> { Swap(bow), Swap(hood) });
            Assert.AreEqual(bow, session.Combat.NextWeapon("ranged"));
            CollectionAssert.Contains(((NotificationLog)Get("notifications")).Entries.Select(e => e.Text), "Put on 1 piece. Yew Bow from the next enemy on.");
        }

        /// <summary>In a raid the card says "after this fight". When it counts, the part that changed moves a little, once.</summary>
        [Test]
        public void WhatWaitedSettlesInItsPlace()
        {
            Size(1920, 1080);
            var session = Fighter("magic", true);
            var combat = session.Combat;
            var settled = new List<string>();
            ((CombatPanel)Get("combatPanel")).Settled = part => settled.Add(part.GetClasses().First(c => c is "element-now__sign" or "combat-equipment-slot__icon"));
            combat.TakeType(CombatDamageType.Fire);
            Frames();
            void NextEnemy()
            {
                Frames(1);
                for (int i = 0; i < 40000 && (combat.NextType("magic") != null || combat.NextWeapon("magic") != null); i++) combat.Tick(.25f);
                Frames();
            }

            Assert.IsTrue(combat.ChooseType(CombatDamageType.Ice));
            Frames();
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Fire));
            Frames();
            CollectionAssert.IsEmpty(settled, "taken back");
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Ice));
            NextEnemy();
            Assert.AreEqual(CombatDamageType.Ice, combat.Element);
            CollectionAssert.AreEqual(new[] { "element-now__sign" }, settled);

            var staff = database.FindItem("oak_staff");
            var elsewhere = combat.FightsElsewhere;
            combat.FightsElsewhere = () => true;
            Take(session, "magic", staff);
            Frames();
            Assert.AreEqual(staff.DisplayName + " after this fight.", CombatPanel.WaitsAt(Cells.Single(e => e.ClassListContains("gear-cell--weapon"))));
            combat.FightsElsewhere = elsewhere;
            NextEnemy();
            Assert.AreEqual(staff.Id, session.Equipment.GetItemId("magic", EquipmentSlot.Tool));
            CollectionAssert.AreEqual(new[] { "element-now__sign", "combat-equipment-slot__icon" }, settled);
        }

        [Test]
        public void OnlyAMageHasAnElement()
        {
            Size(1920, 1080);
            foreach (string style in new[] { "melee", "ranged" })
            {
                Fighter(style, true);
                Frames();
                Assert.IsFalse(IsSeen(NowElement), style);
                Assert.AreEqual(PickingMode.Ignore, root.Q(className: "combat-enemy-sheet").Q<Button>("enemy-element").pickingMode, style);
            }
        }

        /// <summary>The arrow keys and a controller go round the circle, always to the sign beside this one.</summary>
        [Test]
        public void TheArrowKeysGoRoundTheWheel()
        {
            Size(1920, 1080);
            BeforeAFight(60);
            Click(NowElement);
            Frames();
            string Go(CombatDamageType from, Vector2 way) => Wheel.Beside(OnWheel(from), way).name;
            var circle = DamageTypes.Circle;
            Vector2 up = Vector2.down, down = Vector2.up; // the screen counts downwards
            Assert.AreEqual(string.Join(" ", new[] { 1, 2, 3, 4, 5, 0 }.Select(i => "wheel-" + DamageWords.Of(circle[i]))),
                string.Join(" ", Go(circle[0], Vector2.right), Go(circle[1], down), Go(circle[2], down), Go(circle[3], Vector2.left), Go(circle[4], up), Go(circle[5], up)));
            Assert.AreEqual("wheel-" + DamageWords.Of(circle[5]), Go(circle[0], Vector2.left));
            Assert.AreEqual("wheel-" + DamageWords.Of(circle[1]), Go(circle[1], Vector2.right), "nothing lies there");
        }

        /// <summary>Where a group gets ready there is no board with gear: it stands beside its button there, inside of the page and over nobody.</summary>
        [Test] public void WhereAGroupGetsReadyTheWheelLiesOverNobody() => Cases.Run(this);
        private void WhereAGroupGetsReadyTheWheelLiesOverNobody([Values(1080, 1064, 948, 900)] int height, [Values(100, 140)] int text, [Values(true, false)] bool dungeons)
        {
            Size(height switch { 1080 => 1920, 1064 => 1949, 948 => 1517, _ => 1600 }, height, text);
            var session = Fighter("magic", false);
            session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan"), (3UL, "Hazel"), (4UL, "Marlow") });
            Assert.IsTrue(session.Raids.UseStyle("magic"));
            Call("OpenParty", dungeons, null);
            Frames();
            var view = root.Q("raid-view");
            var button = view.Q<Button>("element-now");
            Assert.IsTrue(IsSeen(button));
            Click(button);
            Frames();
            Rect stone = Wheel.Q("element-wheel-stone").worldBound;
            var wrong = new List<string>();
            if (!IsIn(stone, root.worldBound) || stone.width < ElementWheel.Smallest - 1f) wrong.Add($"the stone is {stone} on {root.worldBound}");
            if (Meet(stone, button.worldBound)) wrong.Add("it lies over its own button");
            foreach (var picture in view.Query<Image>().ToList())
                if (picture.image != null && picture.worldBound.width > 60f && !picture.ClassListContains("raid-supply__icon") && !picture.ClassListContains("raid-shards__icon") && IsSeen(picture) && Meet(stone, picture.worldBound, 12f)) wrong.Add($"it lies over {Who(picture)}");
            CollectionAssert.IsEmpty(wrong);
        }

        /// <summary>It lies on the board with the gear: never over a fighter, the enemy or its box. The signs are easy to hit and every number can be read.</summary>
        [Test] public void TheWheelLiesOnTheBoardWithTheGear() => Cases.Run(this);
        private void TheWheelLiesOnTheBoardWithTheGear([Values(1080, 1064, 948, 900)] int height, [Values(100, 125, 140)] int text, [Values(true, false)] bool fights)
        {
            // How large a unit is at the least: 1280x720, 1648x900, 1280x800 and 1280x720 with the interface at 120 %.
            var (wide, unit) = height switch { 1080 => (1920, 1280 / 1920f), 1064 => (1949, 1648 / 1949f), 948 => (1517, 1280 / 1517f), _ => (1600, 1280 / 1600f) };
            Size(wide, height, text);
            if (fights) Fighter("magic", true); else BeforeAFight(8);
            Frames();
            Click(NowElement);
            Frames();
            var wrong = new List<string>();
            Rect stone = Wheel.Q("element-wheel-stone").worldBound, board = Board.worldBound;
            if (stone.xMin < board.xMin - 1f || stone.xMax > board.xMax + 1f || !IsIn(stone, root.Q("combat-stage").worldBound)) wrong.Add($"the stone {stone} is not on the board {board}");
            foreach (string part in new[] { "combat-stage-player-portrait", "combat-stage-enemy-portrait" })
                if (root.Q(part) is { } figure && IsSeen(figure) && Meet(stone, figure.worldBound)) wrong.Add($"it lies over {part}");
            foreach (var panel in root.Query<EnemyPanel>().ToList().Where(IsSeen)) if (Meet(stone, panel.worldBound)) wrong.Add("it lies over the box of the enemy");
            var signs = Wheel.Query<Button>().ToList();
            Assert.AreEqual(6, signs.Count);
            foreach (var sign in signs)
            {
                if (sign.worldBound.width * unit < 40f) wrong.Add($"{sign.name} is {sign.worldBound.width * unit:0} pixels wide");
                if (!IsWhole(sign.Q<Label>())) wrong.Add($"{sign.Q<Label>().text} is cut off");
                foreach (var other in signs) if (other != sign && Meet(sign.Q<Label>().worldBound, other.Q<Image>().worldBound, 3f)) wrong.Add($"{sign.Q<Label>().text} of {sign.name} lies over {other.name}");
            }
            foreach (string label in new[] { "element-wheel__middle", "element-wheel__why" })
                if (Wheel.Q<Label>(className: label) is { } words && IsSeen(words) && !IsWhole(words)) wrong.Add($"{words.text} is cut off");
            if (NowElement.Query<Label>().ToList().Any(l => IsSeen(l) && !IsWhole(l))) wrong.Add("the button does not hold its words");
            CollectionAssert.IsEmpty(wrong);
        }

        [Test] public void WhatOneKnowsAboutTheEnemyStandsUnderItsHealth() => Cases.Run(this);
        private void WhatOneKnowsAboutTheEnemyStandsUnderItsHealth([Values(1080, 948, 900)] int height, [Values(100, 140)] int text)
        {
            Size(height == 1080 ? 1920 : height == 948 ? 1517 : 1600, height, text);
            Fighter("melee", true);
            Frames();
            VisualElement health = root.Q(className: "combat-health-card--enemy"), facts = root.Q(className: "combat-enemy-sheet"), picture = root.Q("combat-stage-enemy-portrait"), stage = root.Q("combat-stage");
            string said = string.Join(" | ", facts.Query<Label>().ToList().Select(l => $"{l.text}{(IsSeen(l) ? "" : " (hidden)")}"));
            Assert.IsTrue(IsSeen(facts), said);
            var wrong = new List<string>();
            var seen = facts.Query<VisualElement>().Where(e => (e is Label { text: { Length: > 0 } } || e.ClassListContains("drop-chip__icon")) && IsSeen(e)).ToList();
            Assert.IsTrue(seen.OfType<Label>().Any(l => l.text.EndsWith("%")), "what it leaves behind, with the chance: " + said);
            Assert.IsTrue(seen.OfType<Label>().Any(l => l.text == "Weak to") && seen.OfType<Label>().Any(l => l.text == "Hits you for"), said);
            foreach (var e in seen)
            {
                if (e.worldBound.yMin < health.worldBound.yMax - 1f) wrong.Add($"{(e as Label)?.text} lies over its health");
                if (e.worldBound.xMax > stage.worldBound.xMax + 1f) wrong.Add($"{(e as Label)?.text} ends outside of the page");
                if (e is Label words && !IsWhole(words)) wrong.Add($"{words.text} is cut off");
                foreach (var button in root.Q(className: "combat-stage__footer").Query<Button>().ToList()) if (IsSeen(button) && Meet(e.worldBound, button.worldBound)) wrong.Add($"{(e as Label)?.text} lies over {button.text}");
            }
            if (picture.worldBound.height < 200f) wrong.Add($"the enemy is only {picture.worldBound.height} high");
            foreach (var button in root.Q(className: "combat-stage__footer").Query<Button>().ToList()) if (IsSeen(button) && (!IsIn(button.worldBound, stage.worldBound) || Meet(button.worldBound, Board.worldBound))) wrong.Add($"{button.text} stands outside of the scene");
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        /// <summary>The shade behind the name of a place is as long as the words and a soft edge, for every place and every dungeon with its waves, and the words begin where the health bar begins.</summary>
        [Test] public void TheShadeOfAPlaceIsAsLongAsItsName() => Cases.Run(this);
        private void TheShadeOfAPlaceIsAsLongAsItsName([Values(1080, 1064, 948, 900)] int height, [Values(100, 125, 140)] int text)
        {
            Size(height switch { 1080 => 1920, 1064 => 1949, 948 => 1517, _ => 1600 }, height, text);
            var session = Fighter("melee", false);
            var place = root.Q<Label>("combat-stage-location");
            var wrong = new List<string>();
            var widths = new List<float>();
            void Look(string where)
            {
                Frames(3);
                var (box, words) = (place.worldBound, place.MeasureTextSize(place.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined));
                bool oneLine = place.contentRect.height < 1.5f * words.y;
                widths.Add(box.width);
                if (!IsWhole(place)) wrong.Add($"{where}: {place.text} is cut off, {words} in {place.contentRect}");
                if (box.width > words.x + 44f) wrong.Add($"{where}: the shade of {place.text} is {box.width} wide, the words {words.x}");
                if (oneLine && box.width < words.x + 40f) wrong.Add($"{where}: the shade of {place.text} ends with the words");
                var bar = root.Q(className: "combat-health-card__bar--player").worldBound;
                if (Mathf.Abs(box.x + place.contentRect.x - bar.x) > 2f) wrong.Add($"{where}: {place.text} begins at {box.x + place.contentRect.x} and the health bar at {bar.x}");
                foreach (var part in new[] { root.Q(className: "combat-enemy-sheet"), root.Q(className: "combat-scene__pace") })
                    if (IsSeen(part) && Meet(box, part.worldBound, 1f)) wrong.Add($"{where}: {place.text} {box} lies on {string.Join(".", part.GetClasses())} {part.worldBound}");
            }
            foreach (string id in database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[id] = 1000; // every place is open
            session.Combat.Note("summit_map");
            foreach (var area in database.CombatAreas)
            {
                session.Combat.Stop();
                Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"), session.Combat.LastMessage);
                Look(area.Id);
            }
            foreach (var dungeon in database.Dungeons)
            {
                session.Combat.Stop();
                DungeonSimulation.Open(session, dungeon.Id);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"), $"{dungeon.Id}: {session.Combat.LastMessage}");
                Look(dungeon.Id);
            }
            CollectionAssert.IsEmpty(wrong);
            Assert.Greater(widths.Max() - widths.Min(), 80f, "a long name has a longer shade than a short one");
        }

        /// <summary>The rule of a boss, its numbers, all of its moves and what it leaves behind stand there at once: nothing has to be scrolled, and nothing lies over the next blow.</summary>
        [Test] public void AllTheMovesOfABossAreSeenAtOnce() => Cases.Run(this);
        private void AllTheMovesOfABossAreSeenAtOnce([Values(1080, 1064, 948, 900)] int height, [Values(100, 125, 140)] int text)
        {
            Size(height switch { 1080 => 1920, 1064 => 1949, 948 => 1517, _ => 1600 }, height, text);
            var session = Fighter("melee", false);
            var wrong = new List<string>();
            var spawn = typeof(CombatManager).GetMethods(Hidden).Single(m => m.Name == "SpawnEnemy");
            var bosses = database.Dungeons.Select(d => d.Waves[^1].Enemy).Concat(database.CombatAreas.SelectMany(a => a.Enemies)).Where(e => BossMoves.Of(e.Id).Count == 3).ToList();
            Assert.Greater(bosses.Count, 8);
            foreach (string style in Classes)
            foreach (var boss in bosses)
            {
                foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                    if (database.AllItems.FirstOrDefault(i => i.EquipmentSkillId == style && i.Fits(style, slot)) is { } item) session.Equipment.Restore(style, slot, item.Id, database, 99);
                session.Combat.Stop();
                Call("Select", database.Get(style));
                var dungeon = database.Dungeons.FirstOrDefault(d => d.Waves[^1].Enemy == boss);
                if (dungeon != null) DungeonSimulation.Open(session, dungeon.Id);
                Assert.IsTrue(dungeon != null ? session.Combat.StartDungeon(dungeon, style) : session.Combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], style), $"{boss.Id}: {session.Combat.LastMessage}");
                typeof(CombatManager).GetField("waveIndex", Hidden).SetValue(session.Combat, dungeon == null ? 0 : dungeon.Waves.Count - 1); // the rule counts for the last one
                spawn.Invoke(session.Combat, new object[] { boss, true });
                Frames(2);
                string where = $"{style}, {boss.Id}";
                var list = root.Q<ScrollView>("combat-enemy-scroll");
                float ends = list.contentContainer.worldBound.yMax, room = list.contentViewport.worldBound.yMax;
                if (ends > room + 1f) wrong.Add($"{where}: {ends - room:0} too long");
                var rows = list.Query(className: "combat-stat-row--move").ToList();
                Assert.AreEqual(3, rows.Count, where);
                foreach (var row in rows)
                {
                    if (!IsIn(row.worldBound, list.contentViewport.worldBound)) wrong.Add($"{where}: {row.Q<Label>(className: "combat-stat-row__value").text} is not seen whole");
                    foreach (var label in row.Query<Label>().ToList()) if (IsSeen(label) && !IsWhole(label)) wrong.Add($"{where}: {label.text} is cut off");
                }
                // The line with the place and the wave, 1280x800 with a page of 120 % and letters of 140 % too (that is 1517x948).
                var place = root.Q<Label>("combat-stage-location");
                if (!IsWhole(place)) wrong.Add($"{where}: {place.text} is cut off");
                foreach (var part in new[] { root.Q(className: "combat-enemy-sheet"), root.Q(className: "combat-scene__pace") })
                    if (IsSeen(part) && Meet(place.worldBound, part.worldBound, 1f)) wrong.Add($"{where}: {place.text} {place.worldBound} lies under {part.name} {part.worldBound}");
                if (dungeon == null) continue;
                // On the way to the boss its rule stands there already.
                spawn.Invoke(session.Combat, new object[] { dungeon.Waves[0].Enemy, true });
                Frames(2);
                if (list.contentContainer.worldBound.yMax is var last && last > list.contentViewport.worldBound.yMax + 1f) wrong.Add($"{where}: {last - list.contentViewport.worldBound.yMax:0} too long at its first enemy");
            }
            CollectionAssert.IsEmpty(wrong);
        }

        // ---- The shop ----

        [Test] public void TheGoodsOfTheShopStandInRowsOnTheirShelf() => Cases.Run(this);
        private void TheGoodsOfTheShopStandInRowsOnTheirShelf([Values("woodcutting", "melee", "ranged", "potions", "alchemy")] string tab, [Values(1920, 1517)] int width, [Values(100, 140)] int text)
        {
            var session = Play(60, false);
            session.GiveGold(5_000);
            Size(width, width == 1920 ? 1080 : 948, text);
            Call("ShowShop");
            Set("shopSelectedCategory", ShopTabs.All(database).First(t => t.Key == tab || t.Kind.ToString().ToLowerInvariant() == tab).Key);
            Call("RefreshShopView");
            Frames();
            var wrong = new List<string>();
            foreach (var shelf in root.Q(className: "shop-view").Query(className: "shop-cards").ToList().Where(IsSeen))
            {
                var cards = shelf.Children().Where(IsSeen).ToList();
                foreach (var row in cards.GroupBy(c => Mathf.Round(c.layout.y)))
                {
                    var planks = row.Select(c => c.Q(className: "shop-card__body").worldBound).OrderBy(b => b.xMin).ToList();
                    if (planks.Any(p => Mathf.Abs(p.yMin - planks[0].yMin) > 1f)) wrong.Add("the shelf has a step");
                    for (int i = 1; i < planks.Count; i++) if (planks[i].xMin - planks[i - 1].xMax > 1.5f) wrong.Add("the shelf has a gap");
                }
                foreach (var card in cards)
                    foreach (var words in card.Query<TextElement>().Where(t => t.text.Length > 0).ToList().Where(IsSeen))
                    {
                        if (!IsWhole(words)) wrong.Add($"{words.text} is cut off");
                        if (words.worldBound.xMin < card.worldBound.xMin - 1f || words.worldBound.xMax > card.worldBound.xMax + 1f) wrong.Add($"{words.text} reaches over to the next thing");
                    }
            }
            CollectionAssert.IsEmpty(wrong.Distinct());
        }

        // ---- What they cost ----

        /// <summary>A part with round corners that cuts off what stands out of it needs a mask, and a mask ends the batch. There are twelve bars in the list of skills and up to
        /// fifteen places for gear, so that adds up.</summary>
        [Test]
        public void NoPageNeedsMasksForRoundCorners()
        {
            Size(1920, 1080);
            var session = Fighter("melee", true);
            var wrong = new List<string>();
            void Look(string page)
            {
                Frames();
                foreach (var e in root.Query<VisualElement>().ToList())
                {
                    // resolvedStyle does not tell the overflow.
                    if (!IsSeen(e) || e.childCount == 0 || !Cuts(e)) continue;
                    var look = e.resolvedStyle;
                    if (look.borderTopLeftRadius + look.borderTopRightRadius + look.borderBottomLeftRadius + look.borderBottomRightRadius > 0f) wrong.Add($"{page}: {e.name} {string.Join(".", e.GetClasses())}");
                }
            }
            Look("fight");
            session.Combat.Stop();
            foreach (string skill in new[] { "woodcutting", "mining", "herbalism", "hunting" }) { Call("Select", database.Get(skill)); Look(skill); }
            Call("ShowBank");
            Look("bank");
            Call("ShowShop");
            Look("shop");
            var kinds = wrong.GroupBy(w => w).Select(g => $"{g.Key} ({g.Count()} times)").ToList();
            Assert.LessOrEqual(wrong.Count, 0, string.Join("\n", kinds.Take(30)));
        }

        private static readonly System.Reflection.MethodInfo Clips = typeof(VisualElement).GetMethod("ShouldClip", Hidden);
        private static bool Cuts(VisualElement e)
        {
            Assert.IsNotNull(Clips, "Unity asks for this elsewhere now");
            return (bool)Clips.Invoke(e, null);
        }
    }
}
