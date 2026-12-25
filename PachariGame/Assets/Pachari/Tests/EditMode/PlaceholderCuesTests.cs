using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Audio;

namespace Pachari.Tests
{
    /// <summary>The made-up placeholder sounds: short, quiet, clean, and never repeated too fast.</summary>
    public class PlaceholderCuesTests
    {
        private static Cue[] All => (Cue[])Enum.GetValues(typeof(Cue));

        [Test]
        public void NoSoundRepeatsFasterThanAboutEightAtASecond()
        {
            var limiter = new CueLimiter();
            int played = 0;
            for (float t = 0f; t < 1f; t += 0.01f) if (limiter.TryPlay(t)) played++;
            Assert.LessOrEqual(played, 8);
            Assert.GreaterOrEqual(played, 7);
        }

        [Test]
        public void ImportantSoundsAlwaysPlayEvenRightAfterAHit()
        {
            var limiter = new CueLimiter();
            Assert.IsTrue(limiter.TryPlay(1f, PlaceholderCues.IsImportant(Cue.Hit)));
            Assert.IsFalse(limiter.TryPlay(1.01f, PlaceholderCues.IsImportant(Cue.Block)), "a second hit sound is held back");
            Assert.IsTrue(limiter.TryPlay(1.01f, PlaceholderCues.IsImportant(Cue.Fall)));
            Assert.IsTrue(limiter.TryPlay(1.01f, PlaceholderCues.IsImportant(Cue.QuestDone)));
            Assert.IsTrue(limiter.TryPlay(1.01f, PlaceholderCues.IsImportant(Cue.RareDrop)));
            Assert.IsFalse(PlaceholderCues.IsImportant(Cue.Hit));
            Assert.IsFalse(PlaceholderCues.IsImportant(Cue.Block));
        }
    }
}
