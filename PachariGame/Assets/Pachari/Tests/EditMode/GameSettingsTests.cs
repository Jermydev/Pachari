using NUnit.Framework;
using Pachari.Game;

namespace Pachari.Tests
{
    public class GameSettingsTests
    {
        // (frame cap, screen refresh rate) -> refreshes to wait for; 0 is no vsync, the cap alone.
        [TestCase(60, 60, 1)]
        [TestCase(60, 59.94, 1)]
        [TestCase(60, 144, 2)]
        [TestCase(60, 239.972, 4)]
        [TestCase(30, 60, 2)]
        [TestCase(120, 240, 2)]
        [TestCase(144, 60, 1)]
        [TestCase(30, 240, 0)]
        [TestCase(-1, 240, 1)]
        [TestCase(60, 0, 1)]
        public void VSyncKeepsToTheFrameCap(int cap, double refreshRate, int expected) =>
            Assert.AreEqual(expected, GameSettings.VSyncCountFor(cap, refreshRate));
    }
}
