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

        /// <summary>A click on the element opens the chart beside the panel, on the page. A click on it, on the page or Escape closes it.</summary>
        [Test] public void TheChartOfTheElementsOpensAndCloses() => Cases.Run(this);
        private void TheChartOfTheElementsOpensAndCloses([Values(1080, 900)] int height, [Values(100, 140)] int text)
        {
            Size(height == 1080 ? 1920 : 1600, height, text);
            var session = Fighter("magic", true);
            Frames();
            var enemy = session.Combat.CurrentEnemy;
            var element = root.Q(className: "combat-enemy-sheet").Q<Button>("enemy-element");
            VisualElement Chart() => root.Q("element-chart");
            Assert.IsNull(Chart());
            Click(element);
            Frames();
            Assert.IsNotNull(Chart());
            Rect sheet = Chart().Q("element-chart-sheet").worldBound, panel = root.Q(className: "combat-enemy-sheet").Q<EnemyPanel>().worldBound;
            Assert.IsTrue(sheet.width > 300f && IsIn(sheet, root.worldBound), sheet.ToString());
            Assert.IsFalse(Meet(sheet, panel), $"{sheet} lies over {panel}");
            var said = Chart().Query<Label>().ToList().Select(l => l.text).ToList();
            foreach (var type in DamageTypes.Circle) CollectionAssert.Contains(said, DamageWords.Name(type));
            CollectionAssert.Contains(said, $"Weak to {DamageWords.Name(DamageTypes.WhatBeats(enemy.Spot.Element.Value))}");
            Click(Chart().Q<Button>("element-chart-sheet"));
            Assert.IsNull(Chart());
            Click(element);
            Assert.IsTrue(((CombatPanel)Get("combatPanel")).CloseTopWindow(), "Escape");
            Assert.IsNull(Chart());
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
