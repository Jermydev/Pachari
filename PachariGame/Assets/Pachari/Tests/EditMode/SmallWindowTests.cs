using NUnit.Framework;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Small window mode: the strip's size and place, the remembered window and the recent items.</summary>
    public class SmallWindowTests
    {
        [TestCase(2560, 1920)]
        [TestCase(1920, 1920)]
        [TestCase(1366, 1366)]
        [TestCase(1024, 1280)]
        public void TheStripIsAsWideAsTheScreenWithinLimits(int screen, int expected) =>
            Assert.AreEqual(expected, SmallWindow.StripWidth(screen));

        [Test]
        public void TheStripSitsOnTheTopOrBottomEdge()
        {
            Assert.AreEqual(0, SmallWindow.StripTop(1080, true));
            Assert.AreEqual(1080 - SmallWindow.StripHeight, SmallWindow.StripTop(1080, false));
            Assert.AreEqual(0, SmallWindow.StripTop(50, false), "never off the screen");
        }

        [Test]
        public void ThePreviousWindowIsRememberedExactly()
        {
            string saved = SmallWindow.Remember(1600, 900, FullScreenMode.Windowed);
            Assert.IsTrue(SmallWindow.TryRecall(saved, out int w, out int h, out var mode));
            Assert.AreEqual((1600, 900, FullScreenMode.Windowed), (w, h, mode));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("1,2")]
        [TestCase("abc,900,3")]
        [TestCase("100,100,3")]
        [TestCase("1600,900,99")]
        public void ASavedWindowThatMakesNoSenseIsIgnored(string saved) =>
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
