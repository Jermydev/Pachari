using NUnit.Framework;
using Pachari.Desk;

namespace Pachari.Tests
{
    /// <summary>When a Windows message goes out, and how little the game draws when nobody looks.</summary>
    public class DeskTests
    {
        private static DeskMessages New() => new() { Wants = _ => true };

        [Test]
        public void OneAMinuteAndWhatWaitsGoesOutTogether()
        {
            var news = New();
            news.Add(DeskNews.WorkStopped, "a", 100);
            Assert.AreEqual("a", news.Take(100, false).text);
            news.Add(DeskNews.WorkStopped, "b", 110);
            news.Add(DeskNews.WorkStopped, "c", 120);
            news.Add(DeskNews.FriendsFight, "d", 130);
            Assert.IsNull(news.Take(159, false).text);
            Assert.AreEqual((DeskMessages.Title(DeskNews.FriendsFight), "d\nc"), news.Take(160, false), "the newest of each kind, friends first");
            Assert.IsNull(news.Take(1000, false).text);
        }

        [Test]
        public void ALegendaryFindDoesNotWait()
        {
            var news = New();
            news.Add(DeskNews.WorkStopped, "a", 0);
            news.Take(0, false);
            news.Add(DeskNews.BigFind, "companion", 5);
            Assert.IsNull(news.Take(5, false).text);
            news.Add(DeskNews.BigFind, "legendary", 6, legendary: true);
            Assert.AreEqual("legendary", news.Take(6, false).text);
            news.Add(DeskNews.WorkStopped, "b", 7);
            Assert.IsNull(news.Take(60, false).text, "its minute counts again");
        }

        [Test]
        public void NothingIsSaidInFrontOrAgainstASwitch()
        {
            var news = New();
            news.Add(DeskNews.WorkStopped, "a", 0);
            Assert.IsNull(news.Take(0, true).text);
            Assert.IsNull(news.Take(1, false).text, "the player has seen it");
            news.Wants = kind => kind != DeskNews.CropsReady;
            news.Add(DeskNews.CropsReady, "wheat", 2);
            Assert.AreEqual(0, news.Waiting);
            news.Add(DeskNews.WorkStopped, "a", 3);
            news.Wants = _ => false;
            Assert.IsNull(news.Take(3, false).text, "switched off while it waited");
        }

        [Test]
        public void CropsOnlyNowAndThen()
        {
            var news = New();
            news.Add(DeskNews.CropsReady, "wheat", 0);
            Assert.AreEqual("wheat", news.Take(0, false).text);
            news.Add(DeskNews.CropsReady, "wheat", 600);
            Assert.IsNull(news.Take(600, false).text);
            news.Add(DeskNews.CropsReady, "flax", 1800);
            Assert.AreEqual("flax", news.Take(1800, false).text);
        }

        [Test]
        public void OnlyAMarkThatIsThereOrRefusedMeansThatTheGameRuns()
        {
            Assert.IsFalse(SecondStart.IsTaken(true, 0), "the first start");
            Assert.IsTrue(SecondStart.IsTaken(true, 183), "a game runs");
            Assert.IsTrue(SecondStart.IsTaken(false, 5), "a game runs as administrator");
            foreach (int other in new[] { 0, 6, 8, 87, 1450 }) Assert.IsFalse(SecondStart.IsTaken(false, other), $"error {other} keeps nobody out");
        }

        [Test]
        public void LittleIsDrawnWhenNobodyLooks()
        {
            Assert.AreEqual(144, QuietDrawing.FramesFor(WindowPlace.Front, 144));
            Assert.AreEqual(0, QuietDrawing.FramesFor(WindowPlace.Front, 0));
            Assert.AreEqual(QuietDrawing.StripFrames, QuietDrawing.FramesFor(WindowPlace.Strip, 60));
            Assert.AreEqual(QuietDrawing.BehindFrames, QuietDrawing.FramesFor(WindowPlace.Behind, 0));
            Assert.GreaterOrEqual(QuietDrawing.BehindFrames, QuietDrawing.StripFrames, "a window beside other work is seen as well as the strip");
            Assert.AreEqual(QuietDrawing.HiddenFrames, QuietDrawing.FramesFor(WindowPlace.Hidden, 60));
            // A frame counts for a third of a second at most (Maximum Allowed Timestep): slower, and the game's clock would lose time.
            Assert.Greater(QuietDrawing.HiddenFrames, 1f / 0.3333f);
            Assert.AreEqual(1, QuietDrawing.DrawEvery(WindowPlace.Behind));
            Assert.GreaterOrEqual(QuietDrawing.DrawEvery(WindowPlace.Hidden) / QuietDrawing.HiddenFrames, 600);
        }
    }
}
