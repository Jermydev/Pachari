using NUnit.Framework;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Tests
{
    public class GameSettingsTests
    {
        // (frame cap, screen refresh rate) -> refreshes to wait for; 0 is no vsync, the cap alone.
        [Test] public void VSyncKeepsToTheFrameCap() => Cases.Run(this);
        [Case(60, 60, 1)]
        [Case(60, 59.94, 1)]
        [Case(60, 144, 2)]
        [Case(60, 239.972, 4)]
        [Case(30, 60, 2)]
        [Case(120, 240, 2)]
        [Case(144, 60, 1)]
        [Case(30, 240, 0)]
        [Case(-1, 240, 1)]
        [Case(60, 0, 1)]
        private void VSyncKeepsToTheFrameCap(int cap, double refreshRate, int expected) =>
            Assert.AreEqual(expected, GameSettings.VSyncCountFor(cap, refreshRate));

        // The numbers are those of a real computer with screens of 240, 60 and 144 refreshes.
        [Test] public void VSyncIsGivenUpOnlyWhenItLetsFarTooManyPicturesThrough() => Cases.Run(this);
        [Case(240, 1, 60, 60, true, Name = "A window on the slow screen is shown at the pace of the fast one")]
        [Case(120, 2, 60, 144, true, Name = "The same on the middle screen")]
        [Case(72, 2, 60, 144, false, Name = "72 of 144 is as near as it gets to 60")]
        [Case(75, 1, 60, 75, false, Name = "A screen with 75 shows 75")]
        [Case(60, 4, 60, 240, false, Name = "Just right")]
        [Case(6, 4, 60, 240, false, Name = "A screen that sleeps")]
        [Case(240, 1, -1, 60, false, Name = "Without a cap there is no too much")]
        [Case(90, 0, 60, 60, false, Name = "Without vsync there is nothing to repair")]
        private void VSyncIsGivenUpOnlyWhenItLetsFarTooManyPicturesThrough(double frames, int waits, int cap, double screenSays, bool expected) =>
            Assert.AreEqual(expected, ScreenPace.IsTooFast(frames, waits, cap, screenSays));

        [Test]
        public void PicturesAreCountedForTwoSecondsAndNotAcrossAPause()
        {
            var pace = new ScreenPace();
            bool Run(double from, double seconds, double frames)
            {
                bool found = false;
                for (double t = 0; t <= seconds; t += .25) found |= pace.Watch((int)((from + t) * frames), from + t, 1, 60, 60);
                return found;
            }
            Assert.IsFalse(Run(10, 1.75, 240));
            Assert.IsFalse(Run(100, 1.75, 240), "the window was behind another one in between");
            Assert.IsFalse(Run(200, 10, 60));
            Assert.IsTrue(Run(300, 2, 240));
            Assert.IsTrue(pace.TooFast);
            Assert.IsTrue(pace.CapAlone(144));
            Assert.IsFalse(pace.CapAlone(-1), "no limit: vsync stays, or it would draw without any end");
            Assert.IsFalse(Run(302.25, 5, 240), "told once");
            pace.Forget();
            Assert.IsFalse(pace.TooFast, "another screen");
        }

        [Test] public void AWindowNeverHangsOverTheScreen() => Cases.Run(this);
        [Case(1280, 720, 1904, 992, 1280, 720)]
        [Case(1920, 1080, 1904, 992, 1764, 992)]
        [Case(1366, 768, 1350, 680, 1209, 680)]
        [Case(2560, 1080, 1904, 992, 1904, 803)]
        [Case(1920, 1080, 0, 0, 1920, 1080)]
        private void AWindowNeverHangsOverTheScreen(int width, int height, int roomWidth, int roomHeight, int wide, int high) =>
            Assert.AreEqual((wide, high), GameSettings.FitWindow(width, height, roomWidth, roomHeight));

        [Test]
        public void TheChosenFrameCapCountsFromTheStart()
        {
            int cap = GameSettings.FrameRateLimit, before = Application.targetFrameRate, waits = QualitySettings.vSyncCount;
            try
            {
                GameSettings.FrameRateLimit = 30;
                Application.targetFrameRate = -1; // as Unity starts
                GameSettings.ApplyDrawing();
                Assert.AreEqual(30, Application.targetFrameRate);
            }
            finally
            {
                GameSettings.FrameRateLimit = cap;
                (Application.targetFrameRate, QualitySettings.vSyncCount) = (before, waits);
            }
        }
    }
}
