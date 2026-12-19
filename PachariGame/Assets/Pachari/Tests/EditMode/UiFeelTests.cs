using System.IO;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The shared movement helper: what counts as a button, a tab and a closing click.</summary>
    public class UiFeelTests
    {
        private static Button Tab(string text, params string[] classes)
        {
            var button = new Button { text = text };
            foreach (var name in classes) button.AddToClassList(name);
            return button;
        }

        [Test]
        public void AClickOnAPictureInsideAButtonPressesTheButton()
        {
            var button = new Button();
            var icon = new Image();
            button.Add(icon);
            Assert.AreSame(button, UiFeel.ClickTarget(icon));
            var card = new VisualElement();
            card.AddToClassList("action-card");
            var name = new Label();
            card.Add(name);
            Assert.AreSame(card, UiFeel.ClickTarget(name));
            Assert.IsNull(UiFeel.ClickTarget(new Label()));
            Assert.IsNull(UiFeel.ClickTarget(null));
        }

        [Test]
        public void TabsAreKnownByTheirClassOnEveryScreen()
        {
            foreach (var name in new[] { "quest-tab", "bank__tab", "station-tab", "combat-panel-tab", "shop-category", "dungeon-tab", "tab" })
                Assert.IsTrue(UiFeel.IsTab(Tab("x", "button", name)), name);
            Assert.IsFalse(UiFeel.IsTab(Tab("x", "button", "button--primary")));
            Assert.IsFalse(UiFeel.IsTab(new VisualElement()));
        }

        [Test]
        public void TheChosenTabIsFound()
        {
            var strip = new VisualElement();
            var first = Tab("Active", "quest-tab");
            var second = Tab("All", "quest-tab", "quest-tab--selected");
            strip.Add(first); strip.Add(second);
            Assert.AreSame(second, UiFeel.ChosenTab(strip));
            second.RemoveFromClassList("quest-tab--selected");
            Assert.IsNull(UiFeel.ChosenTab(strip));
            first.AddToClassList("bank__tab--active");
            Assert.AreSame(first, UiFeel.ChosenTab(strip));
        }

        [Test]
        public void EachClickHasItsKind()
        {
            Assert.AreEqual(ClickKind.Close, UiFeel.KindOf(new Button { text = "×" }));
            Assert.AreEqual(ClickKind.Close, UiFeel.KindOf(new Button { text = "Continue", name = "welcome-close" }));
            Assert.AreEqual(ClickKind.Tab, UiFeel.KindOf(Tab("All", "quest-tab")));
            Assert.AreEqual(ClickKind.Button, UiFeel.KindOf(new Button { text = "Create" }));
            Assert.AreEqual(ClickKind.Card, UiFeel.KindOf(new VisualElement()));
            Assert.AreEqual(ClickKind.None, UiFeel.KindOf(null));
        }

        [Test]
        public void EscapeClosesWindowsButNeverThrowsAGoalOrEventAway()
        {
            Assert.IsTrue(UiFeel.IsWindowClose(new Button { text = "Close", name = "raid-result-close" }));
            Assert.IsTrue(UiFeel.IsWindowClose(new Button { text = "×" }));
            Assert.IsFalse(UiFeel.IsWindowClose(new Button { text = "Close camp" }));
            Assert.IsFalse(UiFeel.IsWindowClose(new Button { text = "Give up" }));
            var goal = new Button { text = "×" };
            goal.AddToClassList(UiFeel.TakesAway);
            Assert.IsFalse(UiFeel.IsWindowClose(goal));
        }

        [Test]
        public void ScreenEffectsTellsWhoeverListensWhenItChanges()
        {
            bool before = GameSettings.ScreenEffects;
            int told = 0;
            void Count() => told++;
            GameSettings.ScreenEffectsChanged += Count;
            try
            {
                GameSettings.ScreenEffects = !before;
                Assert.AreEqual(!before, GameSettings.ScreenEffects);
                GameSettings.ScreenEffects = !before;
                Assert.AreEqual(1, told, "setting the same value again is not a change");
            }
            finally
            {
                GameSettings.ScreenEffectsChanged -= Count;
                GameSettings.ScreenEffects = before;
            }
        }

        [Test]
        public void EveryMovementInTheStylesheetStopsWithScreenEffectsOff()
        {
            // The rules that move buttons must all start with ".feel ", the class the switch removes.
            foreach (var line in File.ReadAllLines("Assets/Pachari/UI/Feel.uss"))
                if (line.Contains(".unity-button:active") || line.Contains(".is-pressed"))
                    StringAssert.StartsWith(".feel ", line);
        }
    }
}
