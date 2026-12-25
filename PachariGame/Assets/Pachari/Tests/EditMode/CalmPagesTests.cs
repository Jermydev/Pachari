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
        private static readonly string[] Crafts = { "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving" };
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

        private static void Click(Button button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        [Test]
        public void ARecipeIsASquareThatSaysHowManyThereAreAndWhatIsMissing()
        {
            var session = Play(40, false);
            Call("Select", database.Get("smithing"));
            Show();
            Assert.IsTrue(Cards.All(c => c.ClassListContains("action-card--small")));
            var iron = Card("Iron Bar");
            Assert.IsFalse(Shown(iron.Q(className: "action-card__info-row")) || Shown(iron.Q(className: "action-card__needs")) || Shown(iron.Q(className: "action-card__time")));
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

            // Nothing is lost: the item card says it.
            var notes = ((IEnumerable<(string name, string value)>)Call("WorkNotesFor", iron)).ToDictionary(n => n.name, n => n.value);
            Assert.AreEqual("20", notes["Level"]);
            StringAssert.Contains("2 × Iron Ore (you have 50), 1 × Coal (you have 50)", notes["Uses"]);
            Assert.IsTrue(notes.ContainsKey("XP") && notes.ContainsKey("Time"));

            var locked = Cards.Where(c => c.ClassListContains("action-card--mystery")).ToList();
            Assert.IsNotEmpty(locked);
            Assert.IsTrue(locked.All(c => c.Q(className: "action-card__corner") == null && c.Q<Label>(className: "action-card__mystery-level").text.StartsWith("Level ")));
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
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--small")));
            Assert.IsTrue(Shown(Card("Iron Bar").Q(className: "action-card__needs")) && Shown(Card("Iron Bar").Q(className: "action-card__time")));
            root.Q<Toggle>("settings-show-everything").value = false;
            Show();
            Assert.IsNull(Gold().resolvedStyle.backgroundImage.texture);
            Assert.IsTrue(Cards.All(c => c.ClassListContains("action-card--small")));
            Assert.IsTrue(Pachari.Game.GamePages.All.Any(p => p.Id.EndsWith("settings-show-everything")), "the search finds it");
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
                CollectionAssert.AreEquivalent(database.Get(skill).Actions.Where(a => a != null).Select(a => a.Category).Append("Secret").Distinct(), named, skill);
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
            CollectionAssert.AreEqual(new[] { "Swords", "Greatswords", "Shields" }, Kinds.Select(TabName));
            Assert.IsTrue(Chosen(Tab("Weapons")) && Chosen(Kind("Swords")));
            Click(Kind("Shields"));
            Assert.IsTrue(Chosen(Tab("Weapons")) && Chosen(Kind("Shields")) && !Chosen(Kind("Swords")));
            Click(Tab("Armor"));
            Picture(100);
            Assert.IsFalse(Shown(root.Q("station-kinds")));
            Assert.IsTrue(Shown(root.Q("armor-set-tabs")));
            Assert.IsFalse(Cards.Any(c => c.ClassListContains("action-card--small")), "an armor set stays as it was");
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

        /// <summary>A potion is ready in Alchemy while a friend works there: both marks of the row can be read.</summary>
        [Test]
        public void TheReadyMarkAndThePartyMarkStandBesideEachOther()
        {
            foreach (int text in new[] { 100, 140 })
            {
                TextAt(text);
                Play(60, true);
                Show();
                object row = ((System.Collections.IDictionary)Get("rows"))["alchemy"];
                Call("RefreshCauldronMark");
                var ready = root.Q<Label>("cauldron-mark");
                var line = ready.parent;
                while (line.Q(className: "skill-row__camp") == null) line = line.parent;
                var tags = line.Q(className: "skill-row__camp");
                foreach (int count in new[] { 1, 4 })
                {
                    tags.Clear();
                    for (int i = 0; i < count; i++)
                    {
                        var tag = new Label($"P{4 - i}");
                        tag.AddToClassList("skill-row__camp-tag");
                        tags.Add(tag);
                    }
                    tags.style.display = ready.style.display = DisplayStyle.Flex;
                    ready.text = "1 ready";
                    Call("PlaceCampTags", row);
                    Picture(50);
                    foreach (var tag in tags.Children())
                    {
                        Assert.IsFalse(tag.worldBound.Overlaps(ready.worldBound), $"{count} at {text}%: over the ready mark");
                        Assert.IsFalse(tag.worldBound.Overlaps(line.Q(className: "skill-row__level").worldBound), $"{count} at {text}%: over the level");
                    }
                    Assert.LessOrEqual(ready.worldBound.xMax, line.Q(className: "skill-row__level").worldBound.xMin + 1f);
                }
            }
        }

        /// <summary>Every recipe of every tab: its name fits in its square, and no square lies over another.</summary>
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
                        if (!cards[i].ClassListContains("action-card--small")) continue; // also the pieces of an armor set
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
    }
}
