using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The controller: where the cursor goes, and that every button is there once.</summary>
    public class PadTests
    {
        private static readonly Vector2 Right = Vector2.right, Left = Vector2.left, Down = Vector2.up, Up = Vector2.down;

        // A list on the left, a grid of cards beside it, and a wide bar under both.
        private static readonly Rect[] Screen =
        {
            new(10, 100, 200, 40), new(10, 150, 200, 40), new(10, 200, 200, 40),
            new(240, 100, 100, 120), new(360, 100, 100, 120), new(480, 100, 100, 120),
            new(240, 240, 100, 120), new(360, 240, 100, 120),
            new(10, 400, 900, 60),
        };

        private static int From(int at, Vector2 way)
        {
            var ahead = PadSpots.Ahead(Screen[at], Screen, way);
            return ahead.Count > 0 ? ahead[0] : -1;
        }

        [Test]
        public void ItFollowsRowsAndColumns()
        {
            Assert.AreEqual(1, From(0, Down));
            Assert.AreEqual(2, From(1, Down));
            Assert.AreEqual(0, From(1, Up));
            Assert.AreEqual(4, From(3, Right));
            Assert.AreEqual(5, From(4, Right));
            Assert.AreEqual(3, From(4, Left));
            Assert.AreEqual(6, From(3, Down));
            Assert.AreEqual(3, From(6, Up));
            Assert.AreEqual(3, From(0, Right), "from the list into the first row of cards");
            Assert.AreEqual(1, From(3, Left), "and back, to the row level with the middle of the card");
            Assert.AreEqual(8, From(7, Down));
            Assert.AreEqual(-1, From(0, Left), "nothing there, so it stays");
            Assert.AreEqual(-1, From(8, Down));
        }

        [Test]
        public void EverythingCanBeReachedFromEverywhere()
        {
            for (int start = 0; start < Screen.Length; start++)
            {
                var seen = new System.Collections.Generic.HashSet<int> { start };
                var todo = new System.Collections.Generic.Queue<int>(seen);
                while (todo.Count > 0)
                {
                    int at = todo.Dequeue();
                    foreach (var way in new[] { Right, Left, Up, Down })
                        if (From(at, way) is var next and >= 0 && seen.Add(next)) todo.Enqueue(next);
                }
                Assert.AreEqual(Screen.Length, seen.Count, "from " + start);
            }
        }

        [Test]
        public void DownNeverJumpsAcrossTheScreen()
        {
            var onTheRight = new Rect(1300, 180, 150, 30);
            Assert.IsTrue(float.IsInfinity(PadSpots.Distance(onTheRight, new Rect(20, 220, 60, 50), Down)));
            Assert.IsFalse(float.IsInfinity(PadSpots.Distance(onTheRight, new Rect(900, 220, 60, 50), Down)));
            Assert.IsFalse(float.IsInfinity(PadSpots.Distance(new Rect(20, 900, 60, 50), new Rect(300, 300, 200, 200), Right)), "sideways it finds what there is");
        }

        [Test]
        public void WhatStandsLowerIsHardlyToTheRight()
        {
            // The last area of the fight page, the button of an enemy beside it, and one in the bar below that only reaches a little further.
            var spots = new[] { new Rect(700, 510, 150, 34), new Rect(195, 600, 130, 34) };
            Assert.AreEqual(0, PadSpots.Ahead(new Rect(0, 500, 227, 52), spots, Right)[0]);
        }

        [Test]
        public void StraightDownComesBeforeWhatIsNearerAside()
        {
            var spots = new[] { new Rect(80, 465, 40, 36), new Rect(-460, 212, 409, 109) };
            Assert.AreEqual(0, PadSpots.Ahead(new Rect(0, 165, 270, 35), spots, Down)[0]);
        }

        [Test]
        public void SomeSpotsCanCountAsFurtherAwayButAreNeverLost()
        {
            // The buttons of two cards in a shop, with the name of the second item between them.
            var spots = new[] { new Rect(0, 50, 250, 62), new Rect(0, 116, 250, 34) };
            var from = new Rect(0, 0, 250, 34);
            Assert.AreEqual(0, PadSpots.Ahead(from, spots, Down)[0]);
            CollectionAssert.AreEqual(new[] { 1, 0 }, PadSpots.Ahead(from, spots, Down, i => i == 0 ? PadSpots.ByTheWay : 0f));
        }

        [Test]
        public void TheButtonOfATipWinsAgainstTheNextSlotUnderIt()
        {
            var spots = new[] { new Rect(921, 322, 113, 118), new Rect(885, 399, 95, 34) };
            var slot = new Rect(805, 322, 111, 118);
            Assert.AreEqual(0, PadSpots.Ahead(slot, spots, Right)[0], "by place alone the next slot is a little nearer");
            Assert.AreEqual(1, PadSpots.Ahead(slot, spots, Right, i => i == 1 ? PadSpots.OnTop : 0f)[0]);
        }

        [Test]
        public void TheControllerStandsOnTheNameOfAnItemButTheMouseFeelsNoButtonThere()
        {
            var name = new VisualElement();
            Assert.IsFalse(PadNavigator.IsSpot(name));
            name.AddToClassList(UiFeel.ItemLinkClass);
            Assert.IsTrue(PadNavigator.IsSpot(name));
            Assert.IsFalse(UiFeel.IsClickable(name));
            name.AddToClassList("clickable");
            Assert.IsFalse(UiFeel.IsItemLink(name), "a card that is a link as well is a card");
        }

        [Test]
        public void AButtonOnACardIsReachedFromTheCardAndBack()
        {
            var card = new Rect(0, 0, 200, 200);
            var button = new Rect(60, 150, 80, 30);
            Assert.AreEqual(0, PadSpots.Distance(card, button, Down), 1e-3);
            Assert.AreEqual(0, PadSpots.Distance(button, card, Up), 1e-3);
            Assert.IsTrue(float.IsInfinity(PadSpots.Distance(card, button, Up)));
        }

        [Test]
        public void WhatIsScrolledAwayInAnotherListDoesNotHideUnderTheBar()
        {
            var window = new Rect(0, 0, 300, 300);
            var hidden = new Rect(50, 900, 100, 40);
            var at = PadSpots.AtEdge(hidden, window);
            Assert.AreEqual(300, at.yMax, 1e-3, "at the lower edge, all of it inside");
            Assert.AreEqual(hidden.center.x, at.center.x, 1e-3);
            Assert.AreEqual(hidden.size, at.size);
        }

        [Test]
        public void EveryActionHasOneButtonAndTheBarNamesThemAll()
        {
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(PadAction)), PadButtons.All.Select(b => b.action));
            foreach (bool playStation in new[] { false, true })
            {
                var names = PadButtons.Hints(playStation).SelectMany(h => h.button.Split(' ')).ToList();
                CollectionAssert.AllItemsAreUnique(names);
                Assert.AreEqual(PadButtons.All.Length + 1, names.Count, "all of them and A");
            }
            CollectionAssert.AreEqual(new[] { "Choose", "Back", "Tabs", "Pages", "Bank", "Search", "Settings", "Records", "Drink" }, PadButtons.Hints(false).Select(h => h.does));
        }

        [Test]
        public void EachButtonIsADifferentOneOnTheController()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                CollectionAssert.AllItemsAreUnique(PadButtons.All.Select(b => b.button(pad).name));
                Assert.IsFalse(PadButtons.IsMoving(pad));
                Assert.IsFalse(PadButtons.IsMoving(null));
                Assert.AreEqual(Vector2.zero, PadButtons.Scroll(null));
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [Test]
        public void CardsAndRowsCountAsClickable()
        {
            var row = new VisualElement();
            Assert.IsFalse(UiFeel.IsClickable(row));
            row.AddToClassList("skill-row");
            var icon = new VisualElement();
            row.Add(icon);
            Assert.IsTrue(UiFeel.IsClickable(row));
            Assert.IsFalse(UiFeel.IsClickable(icon));
            Assert.AreSame(row, UiFeel.ClickTarget(icon));
            Assert.IsTrue(UiFeel.IsClickable(new Button()));
        }

        [Test] public void RowsWithAClickOfTheirOwnCountAsClickable() => Cases.Run(this);
        [Case("raid-dungeon")]
        [Case("raid-card")]
        [Case("goal-box__row--quest")]
        private void RowsWithAClickOfTheirOwnCountAsClickable(string className)
        {
            var row = new VisualElement();
            row.AddToClassList(className);
            Assert.IsTrue(UiFeel.IsClickable(row));
        }

        [Test] public void SmallLaptopScreensGetLargerText() => Cases.Run(this);
        [Case(720, true)]
        [Case(768, true)]
        [Case(800, true)]
        [Case(900, false)]
        [Case(1080, false)]
        [Case(0, false)]
        private void SmallLaptopScreensGetLargerText(int height, bool small) => Assert.AreEqual(small, GameSettings.IsSmallScreen(height));

        [Test]
        public void ADeckStartsWithLargerTextOnlyOnce()
        {
            const string key = "pachari.settings.handheld-defaults";
            int had = PlayerPrefs.GetInt(key, 0);
            float before = GameSettings.UiScale;
            try
            {
                PlayerPrefs.DeleteKey(key);
                GameSettings.UiScale = 1f; // what a first start writes
                Assert.IsTrue(GameSettings.UseHandheldDefaults());
                Assert.AreEqual(GameSettings.HandheldUiScale, GameSettings.UiScale, 1e-4);
                GameSettings.UiScale = 1f;
                Assert.IsFalse(GameSettings.UseHandheldDefaults(), "the player's own choice stays");
                Assert.AreEqual(1f, GameSettings.UiScale, 1e-4);
            }
            finally { GameSettings.UiScale = before; PlayerPrefs.SetInt(key, had); }
        }
    }
}
