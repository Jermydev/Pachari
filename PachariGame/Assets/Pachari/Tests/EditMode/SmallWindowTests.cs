using NUnit.Framework;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Small window mode: the strip's size and place, the remembered window and the recent items.</summary>
    public class SmallWindowTests
    {
        [Test] public void TheStripIsAsWideAsTheScreenWithinLimits() => Cases.Run(this);
        [Case(2560, 1920)]
        [Case(1920, 1920)]
        [Case(1366, 1366)]
        [Case(1024, 1280)]
        private void TheStripIsAsWideAsTheScreenWithinLimits(int screen, int expected) =>
            Assert.AreEqual(expected, SmallWindow.StripWidth(screen));

        // Window and screen at 100, 125 and 150 % scaling: the title bar, the invisible edge and the taskbar grow, the picture does not.
        [Test] public void AllOfTheStripIsOnTheScreenAndNotUnderTheTaskbar() => Cases.Run(this);
        [Case(31, 8, 48, 0, 0, 2560, 1440)]
        [Case(38, 9, 60, 0, 0, 1920, 1080)]
        [Case(45, 11, 72, 0, 0, 3840, 2160)]
        [Case(31, 8, 48, -1920, -140, 1920, 1080)] // a second screen left of the main one and a bit higher
        [Case(31, 8, 0, 2560, -1080, 1920, 1080)] // and one without a taskbar
        private void AllOfTheStripIsOnTheScreenAndNotUnderTheTaskbar(int title, int edge, int taskbar, int left, int top, int width, int height)
        {
            var room = new RectInt(left, top, width, height - taskbar);
            var window = new RectInt(300, 200, SmallWindow.StripWidth(width) + 2 * edge, title + SmallWindow.StripHeight + edge);
            var seen = new RectInt(300 + edge, 200, window.width - 2 * edge, window.height - edge);
            foreach (bool atTop in new[] { true, false })
            {
                seen.position = SmallWindow.StripPlace(window, new RectInt(300 + edge, 200, seen.width, seen.height), room, atTop) + new Vector2Int(edge, 0);
                Assert.AreEqual(room.xMin, seen.xMin);
                Assert.AreEqual(atTop ? room.yMin : room.yMax, atTop ? seen.yMin : seen.yMax);
                Assert.IsTrue(seen.yMin >= room.yMin && seen.yMax <= room.yMax);
            }
        }

        [Test]
        public void OnATinyScreenTheTitleBarOfTheStripStays() =>
            Assert.AreEqual(new Vector2Int(-8, 0), SmallWindow.StripPlace(new RectInt(0, 0, 1296, 135), new RectInt(8, 0, 1280, 127), new RectInt(0, 0, 1280, 100), false));

        [Test]
        public void ThePreviousWindowIsRememberedExactly()
        {
            string saved = SmallWindow.Remember(1600, 900, FullScreenMode.Windowed);
            Assert.IsTrue(SmallWindow.TryRecall(saved, out int w, out int h, out var mode));
            Assert.AreEqual((1600, 900, FullScreenMode.Windowed), (w, h, mode));
        }

        [Test] public void ASavedWindowThatMakesNoSenseIsIgnored() => Cases.Run(this);
        [Case("")]
        [Case(null)]
        [Case("1,2")]
        [Case("abc,900,3")]
        [Case("100,100,3")]
        [Case("1600,900,99")]
        private void ASavedWindowThatMakesNoSenseIsIgnored(string saved) =>
            Assert.IsFalse(SmallWindow.TryRecall(saved, out _, out _, out _));

        [Test]
        public void ThePhoneLayoutNeverGetsTheStrip() => Assert.IsFalse(SmallWindow.Available(true));

        [Test]
        public void TheLastFourItemsAreKeptNewestFirstAndTheSameItemIsCountedOnce()
        {
            var gains = new RecentGains();
            gains.Add("Pine Logs", 2);
            gains.Add("Iron Ore", 1);
            gains.Add("Pine Logs", 3);
            Assert.AreEqual("+5 Pine Logs", RecentGains.Text(gains.Entries[0]));
            Assert.AreEqual(2, gains.Entries.Count);
            foreach (var name in new[] { "A", "B", "C", "D" }) gains.Add(name, 1);
            Assert.AreEqual(RecentGains.Capacity, gains.Entries.Count);
            Assert.AreEqual("D", gains.Entries[0].name);
            gains.Add("", 5);
            gains.Add("Nothing", 0);
            Assert.AreEqual("D", gains.Entries[0].name, "nothing to show adds nothing");
        }

        [Test]
        public void TheEditorNeverSavesTheChoice()
        {
            bool before = GameSettings.SmallWindow;
            GameSettings.SmallWindow = !before;
            Assert.AreEqual(before, GameSettings.SmallWindow, "the editor must not change the user's saved window");
        }
    }
}
