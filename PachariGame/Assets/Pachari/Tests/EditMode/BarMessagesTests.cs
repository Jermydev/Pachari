using NUnit.Framework;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>The small messages in the bottom bar: the newest that fit beside the text, which is never covered and never jumps.</summary>
    public class BarMessagesTests
    {
        private const float Wide = 1600f, Low = 1390f; // from the text to Stop after at 1920x1080, and at 1366x768 with 120 % letters

        [Test]
        public void ThreeMessagesStandBesideAShortText()
        {
            float room = BarMessages.MessageRoom(Low, 420);
            Assert.AreEqual(3, BarMessages.Fitting(new[] { 260f, 275f, 250f }, room));
            Assert.AreEqual(3, BarMessages.Fitting(new[] { 260f, 275f, 250f, 240f, 230f }, room), "and 2 more has room too");
        }

        [Test]
        public void NeverMoreThanThree() => Assert.AreEqual(3, BarMessages.Fitting(new[] { 226f, 226f, 226f, 226f }, 5000));

        [Test]
        public void OnlyTheNewestThatFitAreShown()
        {
            Assert.AreEqual(2, BarMessages.Fitting(new[] { 300f, 300f, 300f }, 710));
            Assert.AreEqual(1, BarMessages.Fitting(new[] { 300f, 300f, 300f }, 612), "the words 'and 1 more' need room as well");
            Assert.AreEqual(2, BarMessages.Fitting(new[] { 300f, 300f }, 612), "nothing waits, so there are no such words");
            Assert.AreEqual(1, BarMessages.Fitting(new[] { 300f, 400f, 230f }, 700), "a small old one does not go before a newer one");
        }

        [Test]
        public void OneMessageIsAlwaysShownWhenThereIsOne()
        {
            Assert.AreEqual(1, BarMessages.Fitting(new[] { 344f, 344f }, 0));
            Assert.AreEqual(0, BarMessages.Fitting(new float[0], 900));
        }

        [Test]
        public void ALongTextLeavesRoomForOneLongNameAndTheCount()
        {
            foreach (float bar in new[] { Low, Wide })
            {
                float room = BarMessages.MessageRoom(bar, 3000);
                Assert.GreaterOrEqual(room, BarMessages.Message + BarMessages.More + BarMessages.Gap);
                Assert.LessOrEqual(BarMessages.TextRoom(bar) + room, bar, "they never lie over each other");
            }
        }

        [Test]
        public void WhereTheTextWrapsHangsOnTheBarAlone()
        {
            // So the text stands still while messages come and go.
            Assert.AreEqual(Low - BarMessages.Message - BarMessages.More - 2 * BarMessages.Gap, BarMessages.TextRoom(Low));
            Assert.Greater(BarMessages.TextRoom(300), 0, "even on a very narrow bar");
        }

        [Test]
        public void TextAndMessagesNeverOverlap()
        {
            for (float text = 0; text < 2000; text += 25)
                Assert.LessOrEqual(System.Math.Min(text, BarMessages.TextRoom(Low)) + BarMessages.MessageRoom(Low, text), Low);
        }
    }
}
