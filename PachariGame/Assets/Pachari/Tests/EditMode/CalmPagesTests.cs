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
    /// <summary>What was made calmer: recipes as squares, the right side of the top bar, and the setting that brings everything back.</summary>
    public class CalmPagesTests : PageTests
    {
        private static readonly string[] Crafts = { "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving", "runecarving" };
        private bool everything, folded;

        [SetUp] public void Keep() { (everything, folded) = (GameSettings.ShowEverything, GameSettings.SkillListCollapsed); GameSettings.ShowEverything = GameSettings.SkillListCollapsed = false; }
        [TearDown] public void PutBack() => (GameSettings.ShowEverything, GameSettings.SkillListCollapsed) = (everything, folded);

        private VisualElement List => root.Q("action-list");
        private List<VisualElement> Cards => List.Children().Where(c => c.ClassListContains("action-card")).ToList();
        private static string Name(VisualElement card) => card.Q<Label>(className: "action-card__name")?.text;
        private VisualElement Card(string name) => Cards.Single(c => Name(c) == name);
        private static bool Shown(VisualElement part) => part != null && part.resolvedStyle.display == DisplayStyle.Flex;

        private void Show(int width = 1920, int height = 1080)
        {
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            root.Q("main-screen").style.display = DisplayStyle.Flex;
            root.Q("profile-screen").style.display = DisplayStyle.None;
            for (int i = 0; i < 3; i++) Picture(300);
        }

        private static bool IsDrawn(VisualElement part)
        {
            for (var e = part; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private static void Click(Button button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        [Test]
        public void ARecipeSaysWhatItNeedsWhatItGivesAndTheLevelWithoutAClick()
        {
            var session = Play(40, false);
            Call("Select", database.Get("smithing"));
            Show();
            Assert.IsTrue(Cards.All(c => c.ClassListContains("action-card--recipe")));
            var iron = Card("Iron Bar");
            foreach (string part in new[] { "action-card__info", "action-card__time", "action-card__needs" }) Assert.IsTrue(Shown(iron.Q(className: part)), part);
            StringAssert.StartsWith("Level 16  ·  ", iron.Q<Label>(className: "action-card__info").text);
            StringAssert.Contains(" XP", iron.Q<Label>(className: "action-card__info").text);
            StringAssert.IsMatch("^·  [0-9.]+s$", iron.Q<Label>(className: "action-card__time").text);
            string Needs() => string.Join(", ", iron.Query(className: "action-card__need").ToList().Select(n => n.Q<Label>(className: "action-card__need-have").text + " " + n.Q<Label>(className: "action-card__need-name").text));
            Assert.AreEqual("0/2 Iron Ore, 0/1 Coal", Needs());
            Assert.AreEqual(2, iron.Query(className: "action-card__need--missing").ToList().Count);
            Assert.IsTrue(iron.ClassListContains("action-card--missing"), "no ore yet");
            var count = iron.Q<Label>(className: "action-card__corner-count");
            Assert.AreEqual("0", count.text);
            Assert.IsNotNull(count.parent.Q<Image>(className: "action-card__bank-symbol").image, "the chest of the bank stands before the number");

            session.Inventory.Set("iron_bar", 12_400);
            session.Inventory.Set("iron_ore", 50);
            session.Inventory.Set("coal", 50);
            Call("RefreshCards");
            Assert.AreEqual(BankView.ShortCount(12_400), count.text);
            Assert.IsFalse(iron.ClassListContains("action-card--missing"));

            Assert.AreEqual("50/2 Iron Ore, 50/1 Coal", Needs());
            Assert.IsEmpty(iron.Query(className: "action-card__need--missing").ToList());

            // The item card says it with the names in full.
            var notes = ((IEnumerable<(string name, string value)>)Call("WorkNotesFor", iron)).ToDictionary(n => n.name, n => n.value);
            Assert.AreEqual("16", notes["Level"]);
            StringAssert.Contains("2 × Iron Ore (you have 50), 1 × Coal (you have 50)", notes["Uses"]);
            Assert.IsTrue(notes.ContainsKey("XP") && notes.ContainsKey("Time"));

            var locked = Cards.Where(c => c.ClassListContains("action-card--mystery")).ToList();
            Assert.IsNotEmpty(locked);
            Assert.IsTrue(locked.All(c => c.Q(className: "action-card__corner") == null && c.Q<Label>(className: "action-card__mystery-level").text.StartsWith("Requires Smithing level ")));
        }

        [Test]
        public void TheChosenSquareIsMarkedAndThePanelShowsIt()
        {
            Play(40, true);
            Call("Select", database.Get("smithing"));
            Show();
            foreach (string name in new[] { "Copper Bar", "Steel Bar" })
            {
                var card = Card(name);
                var order = Cards.Select(Name).ToList();
                using (var click = ClickEvent.GetPooled()) { click.target = card; card.SendEvent(click); }
                CollectionAssert.AreEqual(new[] { card }, Cards.Where(c => c.ClassListContains("action-card--selected")));
                Assert.AreEqual(name, root.Q<Label>("crafting-selected-name").text);
                CollectionAssert.AreEqual(order, Cards.Select(Name).ToList(), "no square moves");
            }
        }

        [Test]
        public void ShowEverythingBringsTheLargeCardsAndTheFramesBackAtOnce()
        {
            PlayerPrefs.DeleteKey("pachari.settings.show-everything");
            Assert.IsFalse(GameSettings.ShowEverything, "off for everybody");
            Play(40, true);
            Call("Select", database.Get("smithing"));
            Show();
            VisualElement Gold() => root.Q("header").Q(className: "gold-wallet");
            Assert.IsNull(Gold().resolvedStyle.backgroundImage.texture, "quiet: no frame");
            root.Q<Toggle>("settings-show-everything").value = true;
            Show();
            Assert.IsTrue(GameSettings.ShowEverything);
            Assert.IsNotNull(Gold().resolvedStyle.backgroundImage.texture);
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--recipe")));
            Assert.IsTrue(Shown(Card("Iron Bar").Q(className: "action-card__needs")) && Shown(Card("Iron Bar").Q(className: "action-card__time")));
            root.Q<Toggle>("settings-show-everything").value = false;
            Show();
            Assert.IsNull(Gold().resolvedStyle.backgroundImage.texture);
            Assert.IsTrue(Cards.All(c => c.ClassListContains("action-card--recipe")));
            Assert.IsTrue(Pachari.Game.GamePages.All.Any(p => p.Id.EndsWith("settings-show-everything")), "the search finds it");
        }

        [Test]
        public void TheMessagesMoveWhenTheCardAtTheRightComesOrGoes()
        {
            Play(40, true);
            Call("Select", database.Get("smithing"));
            Show();
            bool Beside() => ((VisualElement)Get("itemToastStack")).ClassListContains("item-toast-stack--beside");
            Assert.IsTrue(Beside(), "the panel stands at the right");
            root.Q<Toggle>("settings-show-everything").value = true;
            Show();
            Call("Select", database.Get("mining"));
            root.Q<Toggle>("settings-show-everything").value = false;
            Show();
            Assert.IsFalse(Beside(), "a gathering page has no panel at the right");
            Call("Select", database.Get("smithing"));
            Show();
            Assert.IsTrue(Beside());
        }

        private List<Button> Row => root.Q("station-tabs").Children().OfType<Button>().ToList();
        private List<Button> Kinds => root.Q("station-kinds").Children().OfType<Button>().ToList();
        private List<Button> Sets => root.Q("armor-set-tabs").Children().OfType<Button>().ToList();
        private static string TabName(Button tab) => tab.Q<Label>(className: "station-tab__name").text;
        private static bool Chosen(Button tab) => tab.ClassListContains("station-tab--selected");

        // Opens one tab after the other, with every kind and every armor set in it.
        private IEnumerable<string> EveryTab(string skill)
        {
            for (int t = 0; t < Row.Count; t++)
            {
                Click(Row[t]);
                Picture(100);
                bool kinds = Shown(root.Q("station-kinds")), sets = Shown(root.Q("armor-set-tabs"));
                int count = kinds ? Kinds.Count : sets ? Sets.Count : 1;
                for (int k = 0; k < count; k++)
                {
                    var inside = kinds ? Kinds[k] : sets ? Sets[k] : null;
                    if (inside != null) Click(inside);
                    for (int i = 0; i < 2; i++) Picture(100);
                    yield return $"{skill}, {TabName(Row[t])}{(inside == null ? "" : " / " + TabName(inside))}";
                }
            }
        }

        [Test]
        public void EveryKindHasItsPlaceInAGroupAndNoneIsLost()
        {
            foreach (var (skill, groups) in MainScreenController.CraftingGroups)
            {
                var named = groups.SelectMany(g => g.kinds).ToList();
                CollectionAssert.AllItemsAreUnique(named);
                // With what waits behind a switch, so that no kind is without a place on the day it comes.
                var all = database.Get(skill);
                CollectionAssert.AreEquivalent(all.Actions.Concat(all.LaterActions).Concat(all.LaterJewelry).Concat(all.LaterMaces).Where(a => a != null).Select(a => a.Category).Append("Secret").Distinct(), named, skill);
            }
        }

        [Test]
        public void AGroupOpensWhereOneWasLastAndALinkOpensTheRightOne()
        {
            Play(60, true);
            Call("Select", database.Get("smithing"));
            Show();
            CollectionAssert.IsSubsetOf(new[] { "Smelting", "Ammunition", "Weapons", "Armor", "Jewelry", "Tools" }, Row.Select(TabName).ToList());
            Assert.LessOrEqual(Row.Count, 7);
            CollectionAssert.AreEqual(new[] { "Bars", "Glassware" }, Kinds.Select(TabName));
            Button Tab(string name) => Row.Single(t => TabName(t) == name);
            Button Kind(string name) => Kinds.Single(t => TabName(t) == name);

            Click(Tab("Weapons"));
            CollectionAssert.AreEqual(NewMaces.IsOn ? new[] { "Swords", "Greatswords", "Maces", "Shields" } : new[] { "Swords", "Greatswords", "Shields" }, Kinds.Select(TabName));
            Assert.IsTrue(Chosen(Tab("Weapons")) && Chosen(Kind("Swords")));
            Click(Kind("Shields"));
            Assert.IsTrue(Chosen(Tab("Weapons")) && Chosen(Kind("Shields")) && !Chosen(Kind("Swords")));
            Click(Tab("Armor"));
            Picture(100);
            Assert.IsFalse(Shown(root.Q("station-kinds")));
            Assert.IsFalse(Shown(root.Q("armor-set-tabs")), "the sets stand below each other");
            Click(Tab("Weapons"));
            Assert.IsTrue(Chosen(Kind("Shields")), "where one was last");

            foreach (string category in new[] { "Bolt Heads", "Rings", "Work Gear", "Relics" })
            {
                var recipe = database.Get("smithing").Actions.First(a => a != null && a.Category == category);
                Set("wantedRecipe", recipe);
                Call("BuildActionCards"); // what a link and the search do
                Assert.IsTrue(Chosen(Kind(category)), category);
                Assert.AreEqual(1, Row.Count(Chosen), category);
            }
        }

        [Test]
        public void EveryTabOfEveryCraftHasItsBoxesAndTheArmorStandsInSets()
        {
            Play(60, true);
            Show();
            foreach (string skill in Crafts)
            {
                Call("Select", database.Get(skill));
                foreach (string tab in EveryTab(skill))
                {
                    Assert.IsNotEmpty(Cards, tab);
                    Assert.IsTrue(Cards.All(c => c.ClassListContains("action-card--recipe")), tab);
                }
            }

            foreach (string skill in new[] { "smithing", "leatherworking", "weaving" })
            {
                Call("Select", database.Get(skill));
                Click(Row.Single(t => TabName(t) == "Armor"));
                for (int i = 0; i < 6; i++) Picture(100);
                var chosen = (SkillAction)Get("selectedCraftingRecipe");
                Assert.AreEqual("Armor", chosen.Category, skill);
                Assert.IsTrue(chosen.RequiredLevel <= 60 && !database.Get(skill).Actions.Any(a => a != null && a.Category == "Armor" && a.RequiredLevel <= 60 && a.Item.GearLevel > chosen.Item.GearLevel), $"{skill}: the best set one can make, not {chosen.Id}");
                var view = root.Q<ScrollView>("skill-detail").contentViewport.worldBound;
                var card = Cards.Single(c => c.ClassListContains("action-card--selected"));
                Assert.IsTrue(card.worldBound.yMin >= view.yMin - 8f && card.worldBound.yMax <= view.yMax + 8f, $"{skill}: {card.worldBound} in {view}");

                var heads = List.Children().Where(c => c.ClassListContains("armor-set-head")).ToList();
                var sets = database.Get(skill).Actions.Where(a => a != null && a.Category == "Armor").GroupBy(a => a.Item.GearLevel).ToList();
                Assert.AreEqual(sets.Count, heads.Count, skill);
                Assert.AreEqual(sets.Sum(s => s.Count()), Cards.Count, $"{skill}: nothing is lost");
                foreach (var head in heads)
                {
                    var row = List.Children().SkipWhile(c => c != head).Skip(1).TakeWhile(c => !c.ClassListContains("armor-set-head")).ToList();
                    Assert.IsTrue(row.Count >= 2 && row.All(c => c.layout.y >= head.layout.yMax - 1f) && row[0].layout.y < head.layout.yMax + 40f, $"{skill}, {head.Q<Label>().text}: its pieces stand below its name, beside each other");
                }
            }

            GameSettings.ShowEverything = true;
            Call("Select", database.Get("smithing"));
            Click(Row.Single(t => TabName(t) == "Armor"));
            Assert.IsTrue(Shown(root.Q("armor-set-tabs")), "everything is shown: one set at a time, with large cards");
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--recipe")));
        }

        // ---- Gathering and hunting: everything far away on the ridge, and one thing large in front ----

        private static readonly string[] Places = { "woodcutting", "mining", "herbalism", "hunting" };
        private static int InAnArea => NewAnimals.IsOn ? 6 : 5; // animals

        private static void WithTheNewAnimals(Action look)
        {
            bool before = NewAnimals.IsOn;
            NewAnimals.IsOn = true;
            try { look(); }
            finally { NewAnimals.IsOn = before; }
        }
        private VisualElement Side => root.Q("gather-panel");
        private List<Button> Areas => root.Q("action-tabs").Children().OfType<Button>().ToList();
        private Button Area(string name) => Areas.Single(t => TabName(t).StartsWith(name));
        private SkillAction Of(string skill, string id) => database.Get(skill).Actions.Single(a => a != null && a.Id == $"{skill}.{id}");
        private static void ClickCard(VisualElement card) { using var click = ClickEvent.GetPooled(); click.target = card; card.SendEvent(click); }

        [Test]
        public void EveryAnimalAndEveryPlantHasItsTab()
        {
            List<string> In(string skill, string area) => database.Get(skill).Actions.Where(a => a != null && GatherAreas.AreaOf(database, a) == area).OrderBy(a => a.RequiredLevel).Select(GatherAreas.Species).ToList();
            foreach (var (area, animals) in new (string, string[])[]
            {
                ("Pasture", new[] { "chicken", "sheep", "rabbit", "pig", "turkey", "cow" }), ("Forest", new[] { "deer", "boar", "fox", "owl", "bear", "badger" }),
                ("Wetlands", new[] { "duck", "goose", "snapping_turtle", "elk", "moose", "basilisk" }), ("Highlands", new[] { "goat", "ibex", "hawk", "eagle", "lynx", "direwolf" }),
                ("Caldera", new[] { "griffin", "wyvern", "manticore", "salamander", "phoenix", "thunderbird" }),
            })
                WithTheNewAnimals(() => CollectionAssert.AreEqual(animals, In("hunting", area)));
            if (!NewAnimals.IsOn) CollectionAssert.AreEqual(new[] { "chicken", "rabbit", "pig", "turkey", "cow" }, In("hunting", "Pasture"));
            if (!NewAnimals.IsOn) CollectionAssert.AreEqual(new[] { "deer", "boar", "fox", "owl", "bear" }, In("hunting", "Forest"));
            if (!NewAnimals.IsOn) CollectionAssert.AreEqual(new[] { "duck", "goose", "elk", "moose", "basilisk" }, In("hunting", "Wetlands"));
            if (!NewAnimals.IsOn) CollectionAssert.AreEqual(new[] { "goat", "hawk", "eagle", "lynx", "direwolf" }, In("hunting", "Highlands"));
            if (!NewAnimals.IsOn) CollectionAssert.AreEqual(new[] { "griffin", "wyvern", "manticore", "phoenix", "thunderbird" }, In("hunting", "Caldera"));
            Assert.AreEqual(17, In("herbalism", GatherAreas.PotionPlants).Count);
            Assert.AreEqual(10, In("herbalism", GatherAreas.ThreadPlants).Count);
            foreach (string id in new[] { "hunting", "herbalism" })
                Assert.AreEqual(database.Get(id).Actions.Count(a => a != null), GatherAreas.Of(id).Sum(area => In(id, area).Count), $"{id}: nothing is lost");
        }

        [Test]
        public void TheLargeCardShowsWhatRunsAndNothingMoves()
        {
            var session = Play(40, false);
            Call("Select", database.Get("mining"));
            Show();
            Assert.IsTrue(Shown(Side));
            Assert.AreEqual("Mine", Side.Q<Button>("gather-start").text, "nothing runs: the best ore stands in front, and one button starts it");
            Assert.AreEqual(Name(Cards.Last(c => !c.ClassListContains("action-card--mystery"))), Side.Q<Label>(className: "action-card__name").text);
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--active")));
            var rows = Cards.GroupBy(c => Mathf.Round(c.layout.y)).Select(r => r.Count()).ToList();
            Assert.IsTrue(rows.Count <= 2 && rows.All(r => r <= 9), "one or two even rows: " + string.Join(", ", rows));
            Assert.AreEqual("Level 42", Name(Cards.First(c => c.ClassListContains("action-card--mystery"))));
            var before = Cards.Select(c => (Name(c), c.layout.position)).ToList();

            foreach (string ore in new[] { "Copper Ore", "Silver Ore" })
            {
                ClickCard(Card(ore));
                Show();
                Assert.AreEqual(ore, session.Runner.Current.Item.DisplayName);
                CollectionAssert.AreEqual(new[] { ore }, Cards.Where(c => c.ClassListContains("action-card--active")).Select(Name));
                Assert.AreEqual(ore, Side.Q<Label>(className: "action-card__name").text);
                Assert.IsTrue(Shown(Side.Q(className: "action-card__needs")) && Shown(Side.Q(className: "action-card__time")), "the finds and the time");
                CollectionAssert.AreEqual(before, Cards.Select(c => (Name(c), c.layout.position)).ToList());
            }
            Click(Side.Q<Button>("gather-stop"));
            Show();
            Assert.IsNull(session.Runner.Current);
            Assert.AreEqual("Silver Ore", Side.Q<Label>(className: "action-card__name").text, "what was done last stays in front");
            Click(Side.Q<Button>("gather-start"));
            Show();
            Assert.AreEqual("Silver Ore", session.Runner.Current?.Item.DisplayName, "one click goes on");
            session.Runner.Stop();
            Show();
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--active")));

            Call("Select", database.Get("smithing"));
            Show();
            Assert.IsFalse(Shown(Side), "a crafting page has its own panel");
        }

        [Test]
        public void TheHuntOpensInTheRightAreaAndTheTabsTell()
        {
            var session = Play(60, true);
            var hunting = database.Get("hunting");
            bool Dot(string area, bool isNew = false) { var dot = Area(area).Q(className: "area-tab__dot"); return dot.style.display == DisplayStyle.Flex && dot.ClassListContains("area-tab__dot--new") == isNew; }
            string Open() => TabName(Areas.Single(Chosen));
            Call("Select", hunting);
            Show();
            CollectionAssert.AreEqual(new[] { "Pasture", "Forest", "Wetlands", "Highlands", "Caldera  ·  Lv 72" }, Areas.Select(TabName));
            Assert.AreEqual("Highlands", Open(), "the eagle is the best one now");
            Assert.AreEqual(InAnArea, Cards.Count);
            Assert.AreEqual("Level 61", Name(Cards[InAnArea - 2]));

            Assert.IsTrue(session.Runner.TryStart(Of("hunting", "eagle")));
            Click(Area("Pasture"));
            Assert.IsTrue(Dot("Highlands") && !Dot("Pasture"));
            Assert.AreEqual("Eagle", Side.Q<Label>(className: "action-card__name").text, "it still runs, so the large card still shows it");
            Call("Select", database.Get("mining"));
            Call("Select", hunting);
            Assert.AreEqual("Highlands", Open(), "back to what runs");
            session.Runner.Stop();
            Click(Area("Forest"));
            Call("Select", database.Get("mining"));
            Call("Select", hunting);
            Assert.AreEqual("Forest", Open(), "nothing runs: where one was last");

            session.Skills.SetXp("hunting", XpTable.XpForLevel(72));
            Call("MarkNewAreas", hunting, 60, 72);
            Call("BuildActionCards");
            Assert.IsTrue(Dot("Caldera", true) && Dot("Wetlands", true) && !Dot("Pasture", true));
            Assert.AreEqual("Caldera", TabName(Area("Caldera")));
            Click(Area("Caldera"));
            Assert.IsFalse(Dot("Caldera", true), "seen");
        }

        [Test]
        public void TheLargeCardsKeepTheTabsAndNeedNoSideCard()
        {
            GameSettings.ShowEverything = true;
            Play(99, true);
            Call("Select", database.Get("hunting"));
            Show();
            Assert.IsFalse(Shown(Side));
            Assert.AreEqual(5, Areas.Count);
            Assert.AreEqual(InAnArea, Cards.Count(c => Shown(c.Q(className: "action-card__needs"))));
        }

        /// <summary>Make, Stop and Stop after are always in sight, also at the end of a long page.</summary>
        [Test] public void TheButtonsOfThePanelAreInSight() => Cases.Run(this);
        [Case(1920, 1080, 100)]
        [Case(1920, 1080, 125)]
        [Case(1920, 1080, 140)]
        [Case(1516, 947, 125)]
        private void TheButtonsOfThePanelAreInSight(int width, int height, int text)
        {
            TextAt(text);
            var session = Play(99, true);
            var scroll = root.Q<ScrollView>("skill-detail");
            var wrong = new List<string>();
            foreach (string skill in Places.Concat(Crafts))
            {
                bool place = Places.Contains(skill);
                Call("Select", database.Get(skill));
                if (place) Assert.IsTrue(session.Runner.TryStart(database.Get(skill).Actions.Last(a => a != null && a.RequiredLevel <= 65)));
                Show(width, height);
                foreach (float at in new[] { 0f, 99999f })
                {
                    if (skill == "alchemy" && at == 0f) continue; // its cauldrons come first, brewing by hand is below them
                    scroll.scrollOffset = new Vector2(0f, at);
                    for (int i = 0; i < 3; i++) Picture(100);
                    var view = place ? scroll.parent.worldBound : scroll.contentViewport.worldBound; // the front of a page does not scroll
                    foreach (string name in place ? new[] { "gather-stop", "gather-stop-after" } : new[] { "crafting-create", "crafting-stop-after" })
                    {
                        var box = root.Q<Button>(name).worldBound;
                        if (box.height < 20f || box.yMin < view.yMin - 1f || box.yMax > view.yMax + 1f) wrong.Add($"{skill} at {at}: {name} {box} in {view}");
                    }
                    if (!place) continue;
                    var last = Side.Q<Button>("gather-stop-after").worldBound;
                    if (last.yMax > Side.worldBound.yMax - 4f || last.xMax > Side.worldBound.xMax) wrong.Add($"{skill}: the large card is too small for its words");
                }
                scroll.scrollOffset = Vector2.zero;
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void StopAfterIsOnTheCardAndTheBarOnlySaysIt()
        {
            var session = Play(60, true);
            Button Bar() => root.Q<Button>("stop-after");
            Label Words() => root.Q<Label>("stop-after-words");
            void Start(string skill)
            {
                var action = database.Get(skill).Actions.First(a => a != null && a.RequiredLevel <= 40);
                foreach (var part in action.Ingredients) session.Inventory.Set(part.item.Id, 1000);
                Assert.IsTrue(session.Runner.TryStart(action), skill);
            }
            foreach (string skill in Places.Concat(Crafts).Where(s => s != "alchemy"))
                foreach (string page in new[] { skill, "fishing" })
                {
                    session.Runner.Stop();
                    Call("Select", database.Get(page));
                    Start(skill);
                    Show();
                    Call("RefreshStopAfter");
                    Assert.IsFalse(Shown(Bar()) || Shown(Words()), $"{skill} on {page}: no goal, nothing in the bar");
                    session.WorkGoals.SetAmount(session.Runner.Current.Id, skill, 1200);
                    Assert.IsTrue(Shown(Words()) && !Shown(Bar()), $"{skill} on {page}");
                    Assert.AreEqual($"Stops after {1200:N0} (0 so far)", Words().text);
                    session.WorkGoals.SetLevel(session.Runner.Current.Id, skill, 77);
                    Assert.AreEqual("Stops at level 77", Words().text);
                    session.WorkGoals.Clear(session.Runner.Current.Id);
                }

            // No card, so the button stays in the bar.
            Start("alchemy");
            Call("RefreshStopAfter");
            Assert.IsTrue(Shown(Bar()));
            Start("mining");
            GameSettings.ShowEverything = true;
            Call("RefreshStopAfter");
            Assert.IsTrue(Shown(Bar()), "every card is large: the page has no button of its own");
        }

        /// <summary>Every tab of the gathering pages at level 99 with one card at work: nothing is covered, every name fits, nine in a row at most.</summary>
        [Test] public void ThePlacesFit() => Cases.Run(this);
        [Case(1920, 1080, 100)]
        [Case(1920, 1080, 140)]
        [Case(2580, 1080, 100)] // a very wide window
        [Case(1516, 947, 125)]
        private void ThePlacesFit(int width, int height, int text) => Fits(width, height, text, Places);

        /// <summary>Six animals in every area (see NewAnimals): one full row.</summary>
        [Test] public void TheThirtyAnimalsFit() => Cases.Run(this);
        [Case(1920, 1080, 100)]
        [Case(1920, 1080, 140)]
        [Case(2580, 1080, 100)]
        [Case(1516, 947, 125)]
        [Case(1280, 720, 100)]
        private void TheThirtyAnimalsFit(int width, int height, int text) => WithTheNewAnimals(() => Fits(width, height, text, "hunting"));

        private void Fits(int width, int height, int text, params string[] places)
        {
            TextAt(text);
            var session = Play(99, true);
            foreach (var item in database.AllItems) session.Inventory.Set(item.Id, 12_400);
            var wrong = new List<string>();
            foreach (string skill in places)
                for (int t = 0; t < Math.Max(1, GatherAreas.Of(skill).Count); t++)
                {
                    session.Runner.Stop();
                    Call("Select", database.Get(skill));
                    if (GatherAreas.Of(skill).Count > 0) Click(Areas[t]);
                    var shown = ((System.Collections.IDictionary)Get("cards")).Keys.Cast<SkillAction>().ToList();
                    Assert.IsTrue(session.Runner.TryStart(shown[shown.Count / 2]));
                    Show(width, height);
                    var cards = Cards;
                    if (cards.Count(c => Mathf.Abs(c.layout.y - cards[0].layout.y) < 1f) > 9) wrong.Add($"{skill}: more than nine in a row");
                    var ridge = root.Q<ScrollView>("skill-detail").contentViewport.worldBound;
                    if (ridge.yMax > Side.worldBound.yMin + 1f) wrong.Add($"{skill}: the front covers the ridge");
                    if (width >= 1900 && text == 100 && cards.Any(c => c.worldBound.yMax > ridge.yMax + 1f)) wrong.Add($"{skill}: one has to scroll to see all");
                    // Two rows of tabs are fine on a small screen, as long as nothing is cut off or covered.
                    if (GatherAreas.Of(skill).Count > 0 && Areas.Select(a => Mathf.Round(a.worldBound.y)).Distinct().Count() > (width < 1900 ? 2 : 1)) wrong.Add($"{skill}: too many rows of tabs");
                    foreach (var tab in Areas.Where(_ => GatherAreas.Of(skill).Count > 0))
                    {
                        var label = tab.Q<Label>(className: "station-tab__name");
                        if (label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > label.contentRect.width + 1.5f) wrong.Add($"{skill}: the tab {label.text} is cut off");
                        if (cards.Any(c => c.worldBound.Overlaps(tab.worldBound)) || root.Q("low-cards-button") is { } low && low.worldBound.Overlaps(tab.worldBound) || Areas.Any(t => t != tab && t.worldBound.Overlaps(tab.worldBound))) wrong.Add($"{skill}: the tab {label.text} is covered");
                    }
                    for (int i = 0; i < cards.Count; i++)
                    {
                        var box = cards[i].worldBound;
                        var name = cards[i].Q<Label>(className: "action-card__name");
                        if (box.xMin < ridge.xMin - 1f || box.xMax > ridge.xMax + 1f) wrong.Add($"{skill}: {name.text} stands outside the page");
                        for (int k = 0; k < i; k++) if (cards[k].worldBound.Overlaps(box)) wrong.Add($"{skill}: {name.text} touches {Name(cards[k])}");
                        float widest = name.text.Split(' ').Max(word => name.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);
                        if (widest > name.contentRect.width + 1.5f || name.worldBound.yMax > box.yMax - 2f) wrong.Add($"{skill}: the name {name.text} does not fit");
                        if (cards[i].Q(className: "landscape").worldBound.height < 60f) wrong.Add($"{skill}: the picture of {name.text} is too small");
                        var star = cards[i].Q(className: "best-xp");
                        if (star != null && star.worldBound.Overlaps(cards[i].Q(className: "action-card__corner").worldBound)) wrong.Add($"{skill}: the star lies over the number");
                    }
                }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void ASurgeCanBeSeenInTheSkillList()
        {
            Play(40, false);
            Show();
            Call("SetSurgeRow", "mining");
            Picture(50);
            var row = root.Q(className: "skill-row--surge");
            Assert.Greater(row.resolvedStyle.borderTopWidth, 0f);
            Call("SetSurgeRow", new object[] { null });
        }

        /// <summary>A potion is ready in Alchemy while a friend works there: both marks of the row can be read, also with the list folded away.</summary>
        [Test]
        public void TheGreenDotAndThePartyMarkStandBesideEachOther()
        {
            foreach (int text in new[] { 100, 140 })
                foreach (bool narrow in new[] { false, true })
                {
                    GameSettings.SkillListCollapsed = narrow;
                    TextAt(text);
                    Play(60, true);
                    Call("ApplySkillListCollapsed");
                    Show();
                    var line = ListRow("alchemy");
                    var dot = line.Q(className: "ready-dot");
                    var tags = line.Q(className: "skill-row__camp");
                    string how = $"at {text}%{(narrow ? ", folded" : "")}";
                    foreach (int count in new[] { 1, 4 })
                    {
                        tags.Clear();
                        for (int i = 0; i < count; i++)
                        {
                            var tag = new Label($"P{4 - i}");
                            tag.AddToClassList("skill-row__camp-tag");
                            tags.Add(tag);
                        }
                        tags.EnableInClassList("skill-row__camp--many", count > 1);
                        tags.style.display = dot.style.display = DisplayStyle.Flex;
                        Picture(50);
                        var parts = tags.Children().Append(line.Q(className: "skill-row__level")).Append(line.Q(className: "skill-row__percent")).Append(line.Q(className: "bar"));
                        if (!narrow) parts = parts.Append(line.Q(className: "skill-row__name"));
                        foreach (var part in parts) Assert.IsFalse(part.worldBound.Overlaps(dot.worldBound), $"{count} {how}: the dot {dot.worldBound} lies over {string.Join(" ", part.GetClasses())} {part.worldBound}");
                        // The number stands at the right end of its box.
                        var level = line.Q<Label>(className: "skill-row__level");
                        float digits = level.MeasureTextSize("99", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                        if (!narrow) foreach (var tag in tags.Children()) Assert.IsFalse(tag.worldBound.Overlaps(new Rect(level.worldBound.xMax - digits, level.worldBound.y, digits, level.worldBound.height)), $"{count} {how}: over the level");
                    }
                }
        }

        private VisualElement ListRow(string skill) => (VisualElement)((System.Collections.IDictionary)Get("rows"))[skill].GetType().GetField("Root").GetValue(((System.Collections.IDictionary)Get("rows"))[skill]);

        /// <summary>No message over the page any more: a dot on Alchemy's picture, in every look of the list, until all cauldrons are empty.</summary>
        [Test]
        public void AGreenDotSaysThatACauldronIsReady()
        {
            var session = Play(99, true);
            foreach (var step in ToolUpgrades.All(database).Where(u => u.SkillId == "alchemy")) session.Tools.Grant(step, database);
            Show();
            var dot = ListRow("alchemy").Q(className: "ready-dot");
            Assert.IsFalse(Shown(dot), "nothing brews");
            var recipe = database.FindAction("alchemy.minor_health_potion");
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 1));
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(1, recipe, 1));
            Picture(50);
            Assert.IsFalse(Shown(dot), "not yet");
            session.Cauldrons.Tick(100_000, false);
            Assert.AreEqual(2, session.Cauldrons.ReadyCount);
            Assert.IsEmpty(root.Query(className: "content-toast").ToList(), "no message over the page");
            foreach (bool all in new[] { false, true })
                foreach (bool narrow in new[] { false, true })
                {
                    GameSettings.ShowEverything = all;
                    GameSettings.SkillListCollapsed = narrow;
                    Call("ApplySkillListCollapsed");
                    Show();
                    dot = ListRow("alchemy").Q(className: "ready-dot");
                    Assert.IsTrue(Shown(dot) && dot.worldBound.width > 10f, $"everything {all}, folded {narrow}");
                    Assert.IsTrue(root.Q("skill-list").worldBound.Overlaps(dot.worldBound));
                }
            Assert.AreEqual(1, root.Q("skill-list").Query(className: "ready-dot").ToList().Count(Shown), "only Alchemy");

            var hover = root.Q<Label>("skill-hover-ready");
            Call("ShowSkillHoverTooltip", database.Get("alchemy"), ListRow("alchemy"));
            Assert.AreEqual("2 cauldrons are ready", hover.text);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            Picture(50);
            Assert.AreEqual("1 cauldron is ready", hover.text);
            Assert.IsTrue(Shown(dot), "one is still full");
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(1));
            Picture(50);
            Assert.IsFalse(Shown(dot) || Shown(hover), "all are empty");
        }

        /// <summary>A ripe crop waits for the player, and Farming says so in the list.</summary>
        [Test]
        public void AGreenDotSaysThatCropsAreRipe()
        {
            var session = Play(99, true);
            Show();
            var crop = database.Get("farming").Crops.First(c => c != null && c.RequiredLevel <= 1);
            var dot = ListRow("farming").Q(className: "ready-dot");
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, session.CropTimeUtc));
            session.Farming.Tick(session.CropTimeUtc);
            Picture(50);
            Assert.IsFalse(Shown(dot), "it only grows");
            session.Inventory.Set(crop.ProduceItem.Id, 0); // the bank is full of everything else
            Assert.IsFalse(session.Inventory.CanAdd(crop.ProduceItem.Id));
            var later = session.CropTimeUtc.AddHours(crop.GrowthHours + 1);
            session.Farming.Tick(later);
            Picture(50);
            Assert.IsTrue(Shown(dot));
            Call("ShowSkillHoverTooltip", database.Get("farming"), ListRow("farming"));
            Assert.AreEqual("1 crop is ripe", root.Q<Label>("skill-hover-ready").text);
            session.Farming.HarvestAll(later);
            Picture(50);
            Assert.IsTrue(Shown(dot), "no room for it, so it stays");
            Assert.IsTrue(session.Farming.TryPlant(1, crop.Id, session.CropTimeUtc.AddHours(-crop.GrowthHours - 1)), "one that is ripe at the time the page shows");
            Assert.IsFalse(session.Inventory.CanAdd(crop.ProduceItem.Id));
            Call("Select", database.Get("farming"));
            Show();
            Assert.IsTrue(root.Query<Label>(className: "farm-plot__supplies").ToList().Any(l => l.text == "Your bank is full. The crop waits here until you make room."), "the page says why");
            session.Inventory.Set(crop.ProduceItem.Id, 1);
            session.Farming.HarvestAll(later);
            Picture(50);
            Assert.IsFalse(Shown(dot), "it is in the bank");
        }

        /// <summary>Every recipe of every tab: all its words fit in its box, and no box lies over another.</summary>
        [Test] public void TheSquaresFit() => Cases.Run(this);
        [Case(1920, 1080, 100, false)]
        [Case(1920, 1080, 140, false)]
        [Case(1516, 947, 125, false)] // a Steam Deck
        [Case(1920, 1080, 100, true)]
        [Case(1516, 947, 125, true)]
        private void TheSquaresFit(int width, int height, int text, bool all)
        {
            GameSettings.ShowEverything = all;
            TextAt(text);
            Play(99, true);
            var wrong = new List<string>();
            foreach (string skill in Crafts)
            {
                Call("Select", database.Get(skill));
                Show(width, height);
                foreach (string tab in EveryTab(skill))
                {
                    if (!all && Row.Select(t => Mathf.Round(t.worldBound.y)).Distinct().Count() > 1) wrong.Add($"{skill}: the tabs need two rows");
                    var cards = Cards;
                    for (int i = 0; i < cards.Count; i++)
                    {
                        var box = cards[i].worldBound;
                        if (box.xMax > List.worldBound.xMax + 1f) wrong.Add($"{tab}: {Name(cards[i])} is outside");
                        for (int k = 0; k < i; k++) if (cards[k].worldBound.Overlaps(new Rect(box.x + 1f, box.y + 1f, box.width - 2f, box.height - 2f))) wrong.Add($"{tab}: {Name(cards[i])} lies over {Name(cards[k])}");
                        if (all || cards[i].ClassListContains("action-card--mystery")) continue;
                        // Everything on it ends inside of it, and nothing on it lies over something else.
                        var parts = cards[i].Query<Label>().ToList().Where(l => l.text.Length > 0 && IsDrawn(l)).ToList();
                        foreach (var part in parts)
                        {
                            if (part.worldBound.yMax > box.yMax - 2f || part.worldBound.xMax > box.xMax - 2f || part.worldBound.yMin < box.yMin) wrong.Add($"{tab}, {Name(cards[i])}: {part.text} ends outside its box, {part.worldBound} in {box}");
                            foreach (var other in parts) if (other != part && other.worldBound.Overlaps(new Rect(part.worldBound.x + 1f, part.worldBound.y + 2f, part.worldBound.width - 2f, part.worldBound.height - 4f))) wrong.Add($"{tab}, {Name(cards[i])}: {part.text} lies over {other.text}");
                        }
                        var name = cards[i].Q<Label>(className: "action-card__name");
                        float need = name.MeasureTextSize(name.text, name.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                        if (need > name.contentRect.height + 1.5f || name.worldBound.yMax > box.yMax - 2f) wrong.Add($"{tab}: the name {name.text} does not fit");
                        float widest = name.text.Split(' ').Max(word => name.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);
                        if (widest > name.contentRect.width + 1.5f) wrong.Add($"{tab}: a word of {name.text} is cut");
                        if (cards[i].Q(className: "action-card__icon").worldBound.height < 40f) wrong.Add($"{tab}: the picture of {name.text} is too small");
                    }
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void ThePanelSaysAtOnceHowLongTheMaterialsLastNow()
        {
            var session = Play(99, true);
            Call("Select", database.Get("smithing"));
            Show();
            var bar = database.FindAction("smithing.worldheart_bar");
            session.Inventory.Set("coal", 5000);
            session.Inventory.Set("worldheart_ore", 1800);
            Call("SelectCraftingRecipe", bar);
            var status = root.Q<Label>("crafting-selected-status");
            string Right() => WillLast.Line(session.Runner, bar);
            string first = Right();
            StringAssert.Contains(first, status.text);

            // All of this in less than half a second, as with a set of gear or a quick start.
            session.Inventory.Set("worldheart_ore", 900);
            Assert.IsTrue(session.Runner.TryStart(bar));
            Assert.AreNotEqual(first, Right());
            StringAssert.Contains("Making one after another. " + Right(), status.text, "half of the ore is gone");

            string slow = Right();
            Assert.IsTrue(session.SkillEvents.Start("smithing", 600f));
            Assert.AreNotEqual(slow, Right());
            Call("UpdateActionTimes");
            StringAssert.Contains(Right(), status.text, "a surge makes the work faster");
        }
    }
}
