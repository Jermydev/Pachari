using NUnit.Framework;
using Pachari.Audio;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class MusicTests
    {
        private const string ClipPath = "Assets/Pachari/Resources/Music/cave_theme.ogg";

        [Test]
        public void CaveThemeIsAStreamedStereoLoop()
        {
            var clip = Resources.Load<AudioClip>(MusicPlayer.ClipResource);
            Assert.IsNotNull(clip, "Music missing: run Art/Music/build_music.py");
            Assert.AreEqual(2, clip.channels, "stereo");
            Assert.That(clip.length, Is.InRange(60f, 240f), "a loop of a minute or more");

            var importer = (AudioImporter)AssetImporter.GetAtPath(ClipPath);
            var settings = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.Streaming, settings.loadType, "streamed, not decoded into memory");
            Assert.AreEqual(AudioCompressionFormat.Vorbis, settings.compressionFormat);
        }

        [Test]
        public void MuteAndVolumeAreRememberedClampedAndAnnounced()
        {
            {
                bool original = MusicPlayer.Muted;
                bool? announced = null;
                void OnChanged(bool muted) => announced = muted;
                MusicPlayer.MutedChanged += OnChanged;
                try
                {
                    MusicPlayer.Muted = !original;
                    Assert.AreEqual(!original, MusicPlayer.Muted);
                    Assert.AreEqual(!original, announced, "listeners hear about the change");
                }
                finally
                {
                    MusicPlayer.MutedChanged -= OnChanged;
                    MusicPlayer.Muted = original;   // leave the player's setting as it was
                }
            }
            {
                float original = MusicPlayer.Volume;
                float? announced = null;
                void OnChanged(float v) => announced = v;
                MusicPlayer.VolumeChanged += OnChanged;
                try
                {
                    MusicPlayer.Volume = 0.25f;
                    Assert.AreEqual(0.25f, MusicPlayer.Volume, 1e-5f);
                    Assert.AreEqual(0.25f, announced.Value, 1e-5f, "listeners hear about the change");
                    MusicPlayer.Volume = 3f;
                    Assert.AreEqual(1f, MusicPlayer.Volume, 1e-5f, "clamped to 0-1");
                    MusicPlayer.Volume = -1f;
                    Assert.AreEqual(0f, MusicPlayer.Volume, 1e-5f);
                }
                finally
                {
                    MusicPlayer.VolumeChanged -= OnChanged;
                    MusicPlayer.Volume = original;
                }
            }
        }

        [Test]
        public void SliderLoudnessRisesSmoothlyFromSilence()
        {
            Assert.AreEqual(0f, MusicPlayer.Gain(0f));
            Assert.AreEqual(1f, MusicPlayer.Gain(1f));
            Assert.Less(MusicPlayer.Gain(0.5f), 0.2f, "the low half of the slider covers the quiet levels");
            Assert.Less(MusicPlayer.Gain(0.25f), 0.02f, "a quarter of the way up is barely there (below -34 dB)");
            Assert.Greater(MusicPlayer.Gain(0.1f), 0f, "anything above zero is still heard");
        }
    }
}
