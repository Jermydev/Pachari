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
        public void EveryCueIsShortAndQuiet()
        {
            foreach (var cue in All)
            for (int take = 0; take < PlaceholderCues.Takes; take++)
            {
                var data = PlaceholderCues.Samples(cue, take);
                Assert.Greater(data.Length, PlaceholderCues.SampleRate / 20, cue + " is long enough to hear");
                Assert.LessOrEqual(data.Length, PlaceholderCues.MaxSeconds * PlaceholderCues.SampleRate + 1, cue + " is short");
                Assert.LessOrEqual(data.Max(Math.Abs), PlaceholderCues.Peak + 0.0001f, cue + " is quiet");
                Assert.Greater(data.Max(Math.Abs), 0.02f, cue + " is not silent");
            }
        }

        [Test]
        public void EveryCueStartsAndEndsSoftlyWithNoClick()
        {
            foreach (var cue in All)
            for (int take = 0; take < PlaceholderCues.Takes; take++)
            {
                var data = PlaceholderCues.Samples(cue, take);
                Assert.Less(Math.Abs(data[0]), 0.01f, cue + " starts at zero");
                Assert.Less(Math.Abs(data[data.Length - 1]), 0.02f, cue + " ends at zero");
            }
        }

        [Test]
        public void ACueIsBuiltIntoAMonoClipWithItsName()
        {
            var clip = PlaceholderCues.Build(Cue.Coins);
            Assert.AreEqual(1, clip.channels);
            Assert.AreEqual("cue_coins", clip.name);
            Assert.AreEqual(PlaceholderCues.KeyOf(Cue.Coins), clip.name);
            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void EachTakeDiffersALittleAndTheFirstIsTheSoundAsWritten()
        {
            foreach (var cue in All)
            {
                CollectionAssert.AreEqual(PlaceholderCues.Samples(cue), PlaceholderCues.Samples(cue, 0), cue + " sounds the same every time it is made");
                CollectionAssert.AreNotEqual(PlaceholderCues.Samples(cue, 0), PlaceholderCues.Samples(cue, 1), cue.ToString());
                CollectionAssert.AreNotEqual(PlaceholderCues.Samples(cue, 1), PlaceholderCues.Samples(cue, 2), cue.ToString());
            }
        }

        [Test]
        public void PointingAtAButtonIsTheSoftestSoundByFar()
        {
            float hover = PlaceholderCues.Samples(Cue.Hover).Max(Math.Abs);
            foreach (var cue in All)
                if (cue != Cue.Hover) Assert.Greater(PlaceholderCues.Samples(cue).Max(Math.Abs), hover * 3f, cue.ToString());
        }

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
        public void ThePlaceholderNoteIsNextToTheSounds() =>
            Assert.IsTrue(System.IO.File.Exists("Assets/Pachari/Scripts/Audio/PlaceholderCues.txt"));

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
