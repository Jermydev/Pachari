using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Where the item card stands: beside the item, on the screen, and never jumping to and fro.</summary>
    public class ItemCardPlaceTests
    {
        private static readonly Vector2 Screen = new(1516f, 947f), Card = new(360f, 300f);

        [Test]
        public void ItStandsBesideTheItemAndLeavesItFree()
        {
            var row = new Rect(300f, 200f, 280f, 120f);
            var at = ItemCardPlace.Beside(row, Card, Screen);
            Assert.Greater(at.x, row.xMax);
            Assert.AreEqual(row.yMin, at.y);
            row.x = 1100f;
            Assert.Less(ItemCardPlace.Beside(row, Card, Screen).x + Card.x, row.xMin, "no room on the right: to the left");
        }

        [Test]
        public void BesideSomethingAsWideAsThePageItGoesAboveOrBelow()
        {
            Assert.GreaterOrEqual(ItemCardPlace.Beside(new Rect(10f, 60f, 1490f, 80f), Card, Screen).y, 140f);
            Assert.LessOrEqual(ItemCardPlace.Beside(new Rect(10f, 800f, 1490f, 80f), Card, Screen).y + Card.y, 800f);
        }

        [Test]
        public void ItIsAlwaysWhollyOnTheScreen()
        {
            for (float x = 0f; x <= Screen.x; x += 80f)
                for (float y = 0f; y <= Screen.y; y += 60f)
                {
                    bool left = false;
                    foreach (var at in new[] { ItemCardPlace.Beside(new Rect(x - 20f, y - 20f, 40f, 40f), Card, Screen), ItemCardPlace.BesideMouse(new Vector2(x, y), Card, Screen, ref left) })
                    {
                        Assert.GreaterOrEqual(at.x, 0f); Assert.GreaterOrEqual(at.y, 0f);
                        Assert.LessOrEqual(at.x + Card.x, Screen.x); Assert.LessOrEqual(at.y + Card.y, Screen.y);
                    }
                }
        }

        [Test]
        public void FollowingTheMouseDownTheScreenItNeverJumps()
        {
            bool left = false;
            var before = ItemCardPlace.BesideMouse(new Vector2(700f, 0f), Card, Screen, ref left);
            for (float y = 1f; y <= Screen.y; y++)
            {
                var at = ItemCardPlace.BesideMouse(new Vector2(700f, y), Card, Screen, ref left);
                Assert.AreEqual(before.x, at.x, "the same side all the way");
                Assert.LessOrEqual(Mathf.Abs(at.y - before.y), 1.5f, $"at {y}");
                before = at;
            }
        }
    }

    /// <summary>
    /// The item card on the real screens, looked at frame by frame while a mouse goes over them: it opens once for each item and is
    /// never gone, empty or in a wrong place in between. And the item window: it opens once, stays, and says the same as the card.
    /// </summary>
    public class ItemCardTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameSession session;
        private VisualElement box;
        private ItemHover hover;

        private void Begin(int level = 60)
        {
            session = Play(level, true);
            session.Fire.SawPrologue();
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { new Vector2(1516f, 947f) });
            root.Q("profile-screen").style.display = DisplayStyle.None;
            box = (VisualElement)Get("equipmentTooltip");
            hover = (ItemHover)Get("itemHover");
            hover.Clock = () => (long)(PageTime * 1000);
        }

        private void LayOut()
        {
            var validate = root.panel.GetType().GetMethod("ValidateLayout");
            validate.Invoke(root.panel, null);
        }

        // As the game does it 60 times a second: what the timers do, then the layout. After this the frame would be drawn.
        private void Frame() => Picture(16);
        private void Rest(int milliseconds) { for (int t = 0; t < milliseconds; t += 16) Frame(); Frame(); }

        // As a page that was open before: it stays where it was left. The first time it goes to its best card a moment later, in the middle of the test.
        private void Open(SkillDefinition skill)
        {
            ((Dictionary<string, float>)Get("skillScrolls"))[skill.Id] = 0f;
            Call("Select", skill);
        }

        private void Point(EventBase e, Vector2 at)
        {
            using (e)
            {
                var over = root.panel.Pick(at) ?? root;
                e.target = over;
                over.SendEvent(e);
            }
        }

        private static Event Mouse(EventType type, Vector2 at, int button = 0) => new() { type = type, mousePosition = at, button = button, clickCount = 1 };
        private void Move(Vector2 at) { Point(PointerMoveEvent.GetPooled(Mouse(EventType.MouseMove, at)), at); Frame(); }

        private bool IsUp => box.style.display == DisplayStyle.Flex;
        private string Title => ((Label)Get("equipmentTooltipName")).text;

        private void CheckTheCard(string where)
        {
            Assert.IsTrue(IsUp, $"{where}: the card is gone");
            Assert.AreEqual(hover.Item.DisplayName, Title, where);
            Assert.Greater(box.layout.width, 100f, $"{where}: it has no size yet");
            Assert.Greater(box.layout.height, 40f, $"{where}: it is empty");
            var move = box.resolvedStyle.translate;
            bool left = move.x < hover.Point.x;
            var wanted = hover.Anchor.ClassListContains("item-tooltip-anchor--cursor") ? ItemCardPlace.BesideMouse(root.WorldToLocal(hover.Point), box.layout.size, root.contentRect.size, ref left)
                : ItemCardPlace.Beside(root.WorldToLocal(hover.Place), box.layout.size, root.contentRect.size);
            Assert.AreEqual(wanted.x, move.x, 1f, $"{where}: it stands somewhere else ({hover.Item.Id})");
            Assert.AreEqual(wanted.y, move.y, 1f, $"{where}: it stands somewhere else ({hover.Item.Id})");
        }

        /// <summary>The first cards, slots or rows of a page that stand for an item and that the mouse can reach.</summary>
        private List<VisualElement> ItemsOnThePage(int most)
        {
            var found = new List<VisualElement>();
            foreach (var e in root.Query<VisualElement>().ToList())
            {
                if (found.Count == most) break;
                if (e.worldBound.width < 10f || e.worldBound.height < 10f || ItemHover.MarkedAt(e, out _) != e || ItemHover.WholeOf(e) != e) continue;
                if (ItemHover.WholeOf(ItemHover.MarkedAt(root.panel.Pick(e.worldBound.center), out _)) != e) continue;
                found.Add(e);
            }
            return found;
        }

        // Some pages scroll a little by themselves when they open.
        private void Bring(VisualElement item)
        {
            item.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(item);
            for (var before = Vector2.negativeInfinity; before != item.worldBound.position; Rest(60)) before = item.worldBound.position;
        }

        private void GoOver(string page, float step, Action meanwhile = null)
        {
            Rest(150); LayOut();
            var items = ItemsOnThePage(4);
            Assert.Greater(items.Count, 0, $"{page}: nothing to point at. " + string.Join(", ", root.Query<VisualElement>().ToList().Where(e => ItemHover.MarkedAt(e, out _) == e).Take(5).Select(e => $"{e.GetClasses().FirstOrDefault()} {e.worldBound}, on top {root.panel.Pick(e.worldBound.center)}")));
            foreach (var item in items)
            {
                Bring(item);
                var place = item.worldBound;
                int opened = 0, changed = 0, frames = 0;
                string title = null;
                bool was = false;
                hover.Close();
                IEnumerable<Vector2> Way()
                {
                    for (float y = place.yMin + 2f; y < place.yMax - 2f; y += step) yield return new Vector2(place.center.x, y);
                    for (float y = place.yMax - 3f; y > place.yMin + 2f; y -= step) yield return new Vector2(place.center.x, y);
                    for (float x = place.xMin + 2f; x < place.xMax - 2f; x += step) yield return new Vector2(x, place.center.y);
                }
                foreach (var at in Way())
                {
                    if (++frames % 7 == 0) meanwhile?.Invoke();
                    if (ItemHover.WholeOf(ItemHover.MarkedAt(root.panel.Pick(at), out _)) is not { } under || under != item && item.panel != null) continue; // something lies over this spot
                    Move(at);
                    CheckTheCard($"{page}, {place}, mouse {at}");
                    if (!was) opened++;
                    was = IsUp;
                    if (title != null && title != Title) changed++;
                    title = Title;
                }
                Assert.AreEqual(1, opened, $"{page}, {place}");
                Assert.LessOrEqual(changed, 12, $"{page}: the item changed too often");
            }
        }

        [Test] public void OnTheSkillPages() => Cases.Run(this);
        private void OnTheSkillPages([Values("smithing", "cooking", "alchemy", "mining", "woodcutting", "hunting", "fishing")] string skill, [Values(2f, 17f)] float step)
        {
            Begin();
            Open(database.Get(skill));
            GoOver(skill, step);
        }

        [Test] public void OnTheOtherPages() => Cases.Run(this);
        private void OnTheOtherPages([Values("ShowBank", "ShowShop")] string page, [Values(2f, 17f)] float step)
        {
            Begin();
            Call(page);
            if (page == "ShowShop") { Set("shopSelectedCategory", "mining"); Call("RefreshShopView"); Rest(100); Bring(root.Q(className: "shop-card")); }
            GoOver(page, step);
        }

        [Test]
        public void InTheCatchTableItFollowsTheMouse()
        {
            Begin();
            Open(database.Get("fishing"));
            Rest(150); LayOut();
            var row = root.Query(className: "item-tooltip-anchor--cursor").ToList().First(e => e.worldBound.height > 10f); // the table begins below the edge of the page
            var page = row.GetFirstAncestorOfType<ScrollView>();
            page.scrollOffset = new Vector2(0f, page.verticalScroller.highValue);
            Rest(300);
            row = ItemsOnThePage(100).First(e => e.ClassListContains("item-tooltip-anchor--cursor") && e.Contains(root.panel.Pick(e.worldBound.min + e.worldBound.size / 6f))); // the note about the water lies over the left end of some
            var place = row.worldBound;
            for (int i = 1; i < 6; i++)
            {
                Move(place.min + place.size * i / 6f);
                Assert.AreSame(row, hover.Anchor, $"step {i}: {root.panel.Pick(place.min + place.size * i / 6f)} is on top, in {row.GetFirstAncestorOfType<ScrollView>().contentViewport.worldBound}");
                CheckTheCard($"catch table, step {i}");
            }
        }

        [Test]
        public void InTheJournalAndTheGear()
        {
            Begin();
            Call("ShowRecords", "items", null);
            LayOut();
            if (ItemsOnThePage(1).Count > 0) GoOver("journal", 5f);
            Call("CloseRecords");
            Open(database.Get("melee"));
            GoOver("fighting gear", 5f);
            Open(database.Get("mining"));
            Assert.IsTrue(session.Equipment.TryEquip("mining", EquipmentSlot.Tool, database.EquipmentFor("mining").First(i => i.EquipmentSlot == EquipmentSlot.Tool && i.RequiredSkillLevel <= 60), session.Inventory, 60));
            Call("ToggleEquipmentDrawer");
            GoOver("work gear", 5f);
        }

        [Test]
        public void WhileWorkIsRunningAndNumbersChange()
        {
            Begin();
            var smithing = database.Get("smithing");
            Open(smithing);
            Assert.IsTrue(session.Runner.TryStart(smithing.Actions.First(a => a.IsUnlocked(session.Skills) && session.Runner.HasMaterials(a))));
            GoOver("smithing at work", 3f, () => { session.Runner.Tick(3f); Call("RefreshCards"); Call("RefreshCraftingPanels"); });
        }

        [Test]
        public void ACardDrawnAnewUnderARestingMouseKeepsItsBox()
        {
            Begin();
            Open(database.Get("mining"));
            Rest(150);
            Move(ItemsOnThePage(1)[0].worldBound.center);
            Rest(200);
            var (title, card) = (Title, hover.Anchor);
            for (int i = 0; i < 5; i++)
            {
                Call("BuildActionCards");
                for (int frame = 0; frame < 20; frame++) { Frame(); Assert.IsTrue(IsUp); Assert.AreEqual(title, Title); }
            }
            Assert.IsNull(card.panel);
            Assert.IsNotNull(hover.Anchor.panel, "the new card took over");
        }

        [Test]
        public void ARowInsideACardShowsItsOwnItemOnceTheMouseRestsOnIt()
        {
            bool everything = GameSettings.ShowEverything;
            GameSettings.ShowEverything = true; // the squares have no rows
            try
            {
                Begin();
                Call("Select", database.Get("cooking"));
                Rest(700); // the page still goes to its running work
                var row = root.Query(className: "action-card__need").ToList().First(r => r.worldBound.height > 5f && ItemHover.MarkedAt(root.panel.Pick(r.worldBound.center), out _) == r);
                var card = ItemHover.WholeOf(row);
                Assert.AreNotSame(row, card);
                Bring(card);
                Move(card.worldBound.min + new Vector2(6f, 6f));
                CheckTheCard("the card");
                string made = Title;
                Move(row.worldBound.center);
                Assert.AreEqual(made, Title, "only passing over it changes nothing");
                for (float x = -40f; x <= 40f; x += 4f) { Move(row.worldBound.center + new Vector2(x, 0f)); Rest(20); }
                Assert.AreEqual(made, Title, "also slowly along it");
                Rest(200);
                ItemHover.MarkedAt(row, out var needed);
                Assert.AreEqual(needed.DisplayName, Title);
                CheckTheCard("the row");
            }
            finally { GameSettings.ShowEverything = everything; }
        }

        [Test]
        public void TheCardClosesAwayFromTheItemsAndUnderAWindow()
        {
            Begin();
            Call("ShowBank");
            Rest(150);
            Move(ItemsOnThePage(1)[0].worldBound.center);
            Assert.IsTrue(IsUp);
            Move(new Vector2(3f, 940f));
            Assert.IsFalse(IsUp);
            Move(ItemsOnThePage(1)[0].worldBound.center);
            Call("ShowItemInfo", database.FindItem("pine_logs"), false);
            for (int i = 0; i < 20; i++) { Frame(); Assert.IsFalse(IsUp); }
        }

        // ---- the window -------------------------------------------------------------------------------

        [Test]
        public void ARightClickOpensTheWindowOnceAndItStays()
        {
            Begin();
            Open(database.Get("smithing"));
            ((UiFeel)Get("feel")).Moving = true;
            Rest(150);
            var at = ItemsOnThePage(1)[0].worldBound.center;
            Move(at);
            var item = hover.Item;
            Point(PointerDownEvent.GetPooled(Mouse(EventType.MouseDown, at, 1)), at);
            var window = root.Q("item-window");
            Assert.IsNotNull(window);
            Assert.AreEqual(item.DisplayName, window.Q<Label>(className: "item-window__name").text);
            Assert.IsTrue(window.ClassListContains("feel-in"), "it starts out unseen, before its first frame is drawn");
            int fades = 1;
            bool fading = true;
            void Watch(int milliseconds)
            {
                for (int t = 0; t < milliseconds; t += 16)
                {
                    Frame();
                    bool now = window.ClassListContains("feel-in");
                    if (now && !fading) fades++;
                    fading = now;
                    Assert.AreSame(window, root.Q("item-window"));
                }
            }
            Watch(120);
            Point(PointerUpEvent.GetPooled(Mouse(EventType.MouseUp, at, 1)), at);
            Watch(500);
            Assert.AreEqual(1, fades);
            Assert.IsFalse(IsUp, "the hover card made way");
            // From here to another item: the same window with other words.
            Call("ShowItemInfo", database.FindItem("copper_ore"), false);
            ((UiFeel)Get("feel")).Settle();
            Watch(300);
            Assert.AreEqual(1, fades);
            Assert.AreEqual(1, root.Query("item-window").ToList().Count);
        }

        [Test]
        public void AWindowTheGameOpenedByItselfDoesNotBlinkAtTheNextClick()
        {
            Begin();
            ((UiFeel)Get("feel")).Moving = true;
            Call("ShowRecords", "you", null);
            Rest(200);
            var at = root.Q("records-overlay").worldBound.min + Vector2.one * 3f;
            Point(PointerDownEvent.GetPooled(Mouse(EventType.MouseDown, at, 1)), at);
            for (int i = 0; i < 20; i++) { Assert.IsFalse(root.Q("records-overlay").ClassListContains("feel-in")); Frame(); }
            Point(PointerUpEvent.GetPooled(Mouse(EventType.MouseUp, at, 1)), at); // or the button counts as held in every test after this one
        }

        [Test]
        public void AnotherTabOfAWindowDoesNotBlink()
        {
            Begin();
            var feel = (UiFeel)Get("feel");
            feel.Moving = true;
            Call("ShowRecords", "you", null);
            feel.Settle();
            Assert.IsTrue(root.Q("records-overlay").ClassListContains("feel-in"));
            Rest(400);
            Call("ShowRecords", "skills", null);
            feel.Settle();
            for (int i = 0; i < 40; i++) { Assert.IsFalse(root.Q("records-overlay").ClassListContains("feel-in")); Frame(); }
        }

        [Test]
        public void TheCardSaysHowManyYouHaveAndCountsOnWhileItIsOpen()
        {
            Begin();
            session.Equipment.Restore("melee", EquipmentSlot.Tool, "copper_sword", database, 60);
            Label Count() => box.Q<Label>("card-count");
            foreach (var (page, open) in new (string, Action)[] { ("bank", () => Call("ShowBank")), ("shop", () => Call("ShowShop")),
                         ("recipes", () => Open(database.Get("cooking"))), ("gear", () => Open(database.Get("melee"))) })
            {
                Call("CloseEverythingOpen");
                open();
                Rest(700);
                if (page == "shop") { Set("shopSelectedCategory", "mining"); Call("RefreshShopView"); Rest(100); Bring(root.Q(className: "shop-card")); }
                var items = ItemsOnThePage(1);
                Assert.AreEqual(1, items.Count, $"{page}: nothing to point at");
                var place = items[0];
                Bring(place);
                Move(place.worldBound.center);
                CheckTheCard(page);
                string id = hover.Item.Id;
                bool worn = id == "copper_sword";
                session.Inventory.Set(id, 1204);
                StringAssert.StartsWith($"You have {1204:N0}", Count().text, page);
                Assert.AreEqual(worn, Count().text.EndsWith(" and you wear one"), page);
                session.Inventory.Set(id, 0);
                Assert.AreEqual(worn ? "You wear one" : "You have none", Count().text, page);
                Call("HideEquipmentTooltip");
                string before = Count().text;
                session.Inventory.Set(id, 500);
                Assert.AreEqual(before, Count().text, "nothing listens while no card is open");
            }
        }

        /// <summary>One layout for all of them: the picture and the name, what it does, and the foot with the number and the price. Nothing is cut off or lies over another part.</summary>
        [Test]
        public void EveryItemHasTheSameCard()
        {
            Begin();
            var wrong = new SortedSet<string>();
            var kinds = database.AllItems.Where(i => i != null).GroupBy(i => (Call("KindLine", i), i.IsChest, i.BaseValue > 0)).Select(g => g.First());
            var most = database.AllItems.Where(i => i != null && i.GearRarity != GearRarity.None).GroupBy(i => (i.GearRarity, i.EquipmentSlot)).Select(g => g.First());
            var items = kinds.Concat(most).Distinct().ToList();
            try
            {
                foreach (var (size, text) in new[] { (new Vector2(1920f, 1080f), 100), (new Vector2(1516f, 947f), 100), (new Vector2(1280f, 720f), 100), (new Vector2(1920f, 1080f), 140), (new Vector2(1516f, 900f), 140) })
                {
                    typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { size });
                    TextAt(text);
                    LayOut();
                    foreach (var item in text > 100 && size.y < 1000f ? database.AllItems.Where(i => i != null) : items) // the tightest page: every single one
                    {
                        string where = $"{item.Id} at {size.x}x{size.y}, text {text}";
                        Call("ShowEquipmentTooltip", item, root);
                        LayOut();
                        LayOut();
                        var parts = box.Children().Where(e => e.resolvedStyle.display != DisplayStyle.None).ToList();
                        if (parts[0].Q<Image>(className: "equipment-tooltip__icon")?.image == null) wrong.Add(where + ": no picture at the top");
                        if (!parts[^1].ClassListContains("equipment-tooltip__foot") || !parts[^2].ClassListContains("tooltip-more")) wrong.Add(where + ": the foot is not at the end");
                        if (parts[^1].Query<Label>().ToList().Any(l => string.IsNullOrEmpty(l.text)) || parts[^1].Query<Label>().ToList().Count != 2) wrong.Add(where + ": the foot says not both");
                        if (box.layout.height > size.y - 15f) wrong.Add($"{where}: {box.layout.height:0} high");
                        for (int i = 0; i < parts.Count; i++)
                        {
                            if (i > 0 && parts[i].worldBound.yMin < parts[i - 1].worldBound.yMax - 1f) wrong.Add($"{where}: part {i} lies over the one before");
                            if (parts[i].worldBound.yMax > box.worldBound.yMax + 1f || parts[i].worldBound.xMax > box.worldBound.xMax + 1f) wrong.Add($"{where}: part {i} is cut off");
                            if (parts[i].Children().Any(c => c.worldBound.yMax > parts[i].worldBound.yMax + 2f)) wrong.Add($"{where}: something in part {i} is cut off");
                        }
                    }
                }
            }
            finally { TextAt(100); }
            Assert.Greater(items.Count, 30);
            Assert.IsEmpty(wrong, $"{wrong.Count}:\n" + string.Join("\n", wrong.Take(40)));
        }

        [Test]
        public void EveryItemHasAWindowThatSaysTheSameAsItsCard()
        {
            Begin();
            Assert.IsTrue(session.Equipment.Restore("melee", EquipmentSlot.Tool, "copper_sword", database, 60));
            foreach (var item in database.AllItems.Where(i => i != null))
            {
                Call("ShowItemInfo", item, false);
                var window = root.Q("item-window");
                var said = window.Query(className: "item-fact").ToList().Select(r => r.Q<Label>(className: "item-fact__name").text + "=" + r.Q<Label>(className: "item-fact__value")?.text).ToList();
                Call("ShowEquipmentTooltip", item, window);
                foreach (var row in box.Query(className: "equipment-tooltip__stat").ToList())
                {
                    if (row.ClassListContains("equipment-tooltip__stat--drop")) continue;
                    string value = row.Q<Label>(className: "equipment-tooltip__stat-value").text, name = row.Q<Label>(className: "equipment-tooltip__stat-name").text;
                    if (name == "Gold" || name.EndsWith(" gear")) continue; // what is in a chest: the window has its own part for that
                    Assert.Contains(name + "=" + (value.Length > 0 ? value : null), said, item.Id);
                }
                foreach (var label in window.Query<Label>(className: "item-fact__name").ToList().Concat(window.Query<Label>(className: "item-fact__value").ToList()))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(label.text), $"{item.Id}: an empty line");
                Call("HideEquipmentTooltip");
            }
        }

        /// <summary>"Woodworking level 62" broke into two lines in a row that was one line high, and lay over the line below.</summary>
        [Test]
        public void NoLineOfTheItemWindowLiesOverAnother()
        {
            Begin();
            var wrong = new List<string>();
            var setSize = typeof(VisualElement).GetMethod("SetSize", Hidden);
            var before = root.panel.visualTree.layout.size;
            foreach (var item in database.AllItems.Where(i => i != null)) session.Inventory.Set(item.Id, 1_234_567_890);
            try
            {
                foreach (var (text, size, shape) in new[] { (100, new Vector2(1920, 1080), "1920x1080"), (100, new Vector2(1516, 947), "1280x800"), (140, new Vector2(1920, 1080), "1920x1080"), (140, new Vector2(1516, 947), "1280x800") })
                {
                    TextAt(text);
                    setSize.Invoke(root.panel.visualTree, new object[] { size });
                    foreach (var item in database.AllItems.Where(i => i != null))
                    {
                        Call("ShowItemInfo", item, false);
                        Picture(10);
                        foreach (var box in root.Q("item-window").Query(className: "item-facts").ToList())
                        {
                            var rows = box.Query(className: "item-fact").ToList();
                            foreach (var row in rows)
                            {
                                string where = $"{item.Id} at {text}% in {shape}: {string.Join(" = ", row.Query<Label>().ToList().Select(l => l.text))}";
                                foreach (var label in row.Query<Label>().ToList())
                                {
                                    var needs = label.MeasureTextSize(label.text, label.contentRect.width + .5f, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined);
                                    if (needs.y > label.contentRect.height + 1.5f || label.worldBound.yMin < row.worldBound.yMin - 1f || label.worldBound.yMax > row.worldBound.yMax + 1f) wrong.Add($"{where}: does not fit in its row");
                                    if (label.worldBound.xMin < row.worldBound.xMin - 1f || label.worldBound.xMax > row.worldBound.xMax + 1f) wrong.Add($"{where}: beside its row");
                                }
                                if (row.childCount > 1 && row[0].worldBound.xMax > row[1].worldBound.xMin + 1f) wrong.Add($"{where}: name and value lie over each other");
                                if (rows.Any(other => other != row && other.worldBound.Overlaps(new Rect(row.worldBound.x + 1, row.worldBound.y + 1, row.worldBound.width - 2, row.worldBound.height - 2)))) wrong.Add($"{where}: lies over another");
                                if (row.worldBound.yMax > box.worldBound.yMax + 1f) wrong.Add($"{where}: under its box");
                            }
                        }
                    }
                }
            }
            finally { TextAt(100); setSize.Invoke(root.panel.visualTree, new object[] { before }); }
            Assert.IsEmpty(wrong, $"{wrong.Count}:\n" + string.Join("\n", wrong.Take(40)));
        }

        /// <summary>A meal of 8 minutes 45 seconds said "8 min" in one line of its card and "9 min" in the other.</summary>
        [Test]
        public void EveryLineSaysTheSameLengthOfAMealAndOfABrew()
        {
            bool before = NewAnimals.IsOn;
            NewAnimals.IsOn = true;
            try
            {
                Begin();
                var meals = database.AllItems.Where(i => i.HasSkillBuff).ToList();
                Assert.IsTrue(meals.Any(m => m.SkillBuffDurationSeconds % 60 >= 30) && meals.Any(m => m.SkillBuffDurationSeconds % 60 is > 0 and < 30), "some have to be rounded up, some down");
                foreach (var meal in meals)
                {
                    string length = $"{Math.Floor(meal.SkillBuffDurationSeconds / 60.0 + .5):0} min";
                    string Last(string line) => line.Split(new[] { " · " }, StringSplitOptions.None).Last();
                    Assert.AreEqual(length, Last((string)Call("BuffText", meal)), $"{meal.Id}: the card of the recipe");
                    var facts = (List<ItemFact>)Call("FactsOf", meal, false, null);
                    Assert.AreEqual(length, Last(facts.Single(f => f.Name != null && f.Name.EndsWith(" bonus")).Value), $"{meal.Id}: the card of the item");
                    Assert.IsTrue(ItemCatalog.GetVisualProvenance(meal, database).SelectMany(g => g.Entries).SelectMany(e => e.Details).Any(d => d.EndsWith($" for {length}.")), $"{meal.Id}: what it is used for");
                }
                foreach (var brew in BrewCatalog.All)
                    Assert.IsTrue(ItemCatalog.GetVisualProvenance(database.FindItem(brew.ItemId), database).SelectMany(g => g.Entries).SelectMany(e => e.Details).Any(d => d.EndsWith(brew.Line)), brew.ItemId);
            }
            finally { NewAnimals.IsOn = before; }
        }

        [Test]
        public void TheWindowComparesWithWhatIsWorn()
        {
            Begin();
            var worn = database.FindItem("copper_sword");
            Assert.IsTrue(session.Equipment.Restore("melee", EquipmentSlot.Tool, worn.Id, database, 60));
            string Text() => string.Join("\n", root.Q("item-window").Query<Label>().ToList().Select(l => l.text));
            Call("ShowItemInfo", worn, false);
            StringAssert.Contains("You wear this now", Text());
            Assert.IsEmpty(root.Query(className: "item-fact__change").ToList());
            var better = database.EquipmentFor("melee").First(i => i.EquipmentSlot == EquipmentSlot.Tool && i.CombatPower > worn.CombatPower && !i.IsHeavy());
            Call("ShowItemInfo", better, false);
            StringAssert.Contains("Compared with your " + worn.DisplayName, Text());
            var power = root.Query(className: "item-fact").ToList().First(r => r.Q<Label>(className: "item-fact__name").text == "Combat power").Q<Label>(className: "item-fact__change");
            Assert.AreEqual($"+{better.CombatPower - worn.CombatPower}", power.text);
            Assert.IsTrue(power.ClassListContains("item-fact__change--up"));
            var helmet = database.AllItems.First(i => i.ArmourStyle == "melee" && i.EquipmentSlot == EquipmentSlot.Helmet);
            Call("ShowItemInfo", helmet, false);
            StringAssert.Contains("You wear nothing here now", Text());
            // Runes are used up, but not worn.
            Call("ShowItemInfo", database.FindItem("rune_ice_3"), false);
            StringAssert.Contains(AmmoWords.CastWith, Text());
            StringAssert.Contains(AmmoWords.RuneDamage, Text());
            StringAssert.DoesNotContain("wear", Text().ToLowerInvariant());
        }
    }
}
