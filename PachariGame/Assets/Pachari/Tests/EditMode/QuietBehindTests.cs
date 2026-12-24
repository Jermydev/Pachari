using NUnit.Framework;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>"Mute when the game isn't in front".</summary>
    public class QuietBehindTests
    {
        private bool before;

        [SetUp] public void SetUp() { before = GameSettings.MuteBehind; QuietBehind.Reset(); }
        [TearDown] public void TearDown() { GameSettings.MuteBehind = before; QuietBehind.Reset(); }

        [Test]
        public void ItFadesOutBehindAndComesBackInFront()
        {
            GameSettings.MuteBehind = true;
            QuietBehind.Tick(true, 1f);
            Assert.AreEqual(1f, AudioListener.volume);
            QuietBehind.Tick(false, QuietBehind.FadeSeconds / 2);
            Assert.AreEqual(.5f, AudioListener.volume, .001f, "a fade, no cut");
            Assert.IsFalse(QuietBehind.Silent);
            QuietBehind.Tick(false, QuietBehind.FadeSeconds);
            Assert.AreEqual(0f, AudioListener.volume);
            Assert.IsTrue(QuietBehind.Silent);
            QuietBehind.Tick(true, QuietBehind.FadeSeconds / 4);
            Assert.IsFalse(QuietBehind.Silent, "the song goes on as soon as the game is in front");
            Assert.AreEqual(.25f, AudioListener.volume, .001f);
            QuietBehind.Tick(true, 1f);
            Assert.AreEqual(1f, AudioListener.volume);
        }

        [Test]
        public void ItLeavesThePlayersOwnSoundSettingsAlone()
        {
            var own = (GameSettings.MasterVolume, GameSettings.MasterMuted, MusicPlayer.Volume, MusicPlayer.Muted, SoundEffects.Volume, SoundEffects.Muted, SoundEffects.UiVolume, SoundEffects.UiMuted);
            GameSettings.MuteBehind = true;
            QuietBehind.Tick(false, 1f);
            Assert.AreEqual(own, (GameSettings.MasterVolume, GameSettings.MasterMuted, MusicPlayer.Volume, MusicPlayer.Muted, SoundEffects.Volume, SoundEffects.Muted, SoundEffects.UiVolume, SoundEffects.UiMuted));
        }

        [Test]
        public void SwitchedOffItChangesNothingAndTurnsUpAgain()
        {
            GameSettings.MuteBehind = false;
            QuietBehind.Tick(false, 1f);
            Assert.AreEqual(1f, AudioListener.volume);
            GameSettings.MuteBehind = true;
            QuietBehind.Tick(false, 1f);
            GameSettings.MuteBehind = false;
            QuietBehind.Tick(false, 1f);
            Assert.AreEqual(1f, AudioListener.volume);
        }
    }
}
