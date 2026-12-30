using NUnit.Framework;
using Pachari.Audio;

namespace Pachari.Tests
{
    /// <summary>The small sounds are never repeated too fast, and rare ones are always heard.</summary>
    public class CuesTests
    {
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
            Assert.IsTrue(limiter.TryPlay(1f, Cues.IsImportant(Cue.Hit)));
            Assert.IsFalse(limiter.TryPlay(1.01f, Cues.IsImportant(Cue.Block)), "a second hit sound is held back");
            Assert.IsTrue(limiter.TryPlay(1.01f, Cues.IsImportant(Cue.Fall)));
            Assert.IsTrue(limiter.TryPlay(1.01f, Cues.IsImportant(Cue.QuestDone)));
            Assert.IsTrue(limiter.TryPlay(1.01f, Cues.IsImportant(Cue.RareDrop)));
            Assert.IsFalse(Cues.IsImportant(Cue.Hit));
            Assert.IsFalse(Cues.IsImportant(Cue.Block));
        }
    }
}
