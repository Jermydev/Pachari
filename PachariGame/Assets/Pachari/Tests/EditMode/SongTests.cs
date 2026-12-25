using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Audio;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The list of songs and the rules for which one comes next. The sound itself is in MusicPlayer.</summary>
    public class SongTests
    {
        private const string NeverKey = "pachari.music.never";
        private static SongQueue Queue(HashSet<string> never = null, int seed = 1) =>
            new(() => SongBook.All, s => never == null || !never.Contains(s.Id), new System.Random(seed));

        [Test]
        public void EverySongIsListedOnceAndAMissingFileIsLeftOut()
        {
            Assert.AreEqual(SongBook.All.Count, SongBook.All.Select(s => s.Id).Distinct().Count());
            Assert.AreEqual(SongBook.All.Count, SongBook.All.Select(s => s.Title).Distinct().Count());
            Assert.AreEqual(22, SongBook.All.Count, "docs/steam_store/page_text.md says how many there are");
            CollectionAssert.AreEqual(SongBook.All.Select(s => s.Id), SongBook.Present.Select(s => s.Id), "every song has its file");
            var files = System.IO.Directory.GetFiles("Assets/Pachari/Resources/Music", "*.ogg").Select(System.IO.Path.GetFileNameWithoutExtension);
            CollectionAssert.AreEquivalent(SongBook.All.Select(s => s.Id), files, "and every file is a song");
            Assert.IsNull(SongBook.Clip(new Song("not_there", "Not there", SongMood.Cozy)));
            Assert.IsNull(SongBook.Clip(null));
        }

        [Test]
        public void SongsAreStreamedSoTheyTakeNoMemory()
        {
            foreach (var song in SongBook.Present)
                Assert.AreEqual(AudioClipLoadType.Streaming, SongBook.Clip(song).loadType, song.Title);
        }

        [Test]
        public void EverySongIsImportedTheSameWay()
        {
            foreach (var song in SongBook.All)
            {
                var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath($"Assets/Pachari/Resources/{song.Resource}.ogg");
                var settings = importer.defaultSampleSettings;
                Assert.AreEqual((AudioCompressionFormat.Vorbis, .6f, false, true, false), (settings.compressionFormat, settings.quality, settings.preloadAudioData, importer.loadInBackground, importer.forceToMono), song.Title);
                Assert.That(SongBook.Clip(song).length, Is.InRange(45f, 240f), song.Title);
                Assert.AreEqual(2, SongBook.Clip(song).channels, song.Title);
            }
        }

        [Test]
        public void ShufflePlaysEverySongBeforeOneComesBackAndNeverTheSameTwice()
        {
            var queue = Queue();
            int calm = queue.Candidates(false).Count;
            Assert.Greater(calm, 3);
            var heard = Enumerable.Range(0, calm).Select(_ => queue.Next(false, true)).ToList();
            Assert.AreEqual(calm, heard.Distinct().Count());
            for (int i = 0; i < 200; i++)
            {
                var before = queue.Current;
                Assert.AreNotSame(before, queue.Next(false, true));
            }
        }

        [Test]
        public void PlacesKeepTheirOwnThemes()
        {
            var queue = Queue();
            for (int i = 0; i < 100; i++) Assert.AreEqual(SongPlace.Anywhere, queue.Next(i % 5 == 0, true).Place);
        }

        [Test]
        public void FightsTakeEpicSongsAndTheRestOfTheGameDoesNot()
        {
            var queue = Queue();
            for (int i = 0; i < 20; i++) Assert.AreEqual(SongMood.Epic, queue.Next(true, true).Mood);
            for (int i = 0; i < 20; i++) Assert.AreNotEqual(SongMood.Epic, queue.Next(false, true).Mood);
            var noEpic = Queue(new() { "oathbreaker", "the_last_gate" });
            Assert.IsNotNull(noEpic.Next(true, true), "without an epic song a fight has another one");
        }

        [Test]
        public void WithoutShuffleTheListIsPlayedInOrderAndStartsAgain()
        {
            var queue = Queue();
            var order = queue.Candidates(false);
            foreach (var song in order.Concat(order.Take(1))) Assert.AreSame(song, queue.Next(false, false));
        }

        [Test]
        public void ASongSwitchedOffNeverComesNotEvenWithBack()
        {
            var never = new HashSet<string>();
            var queue = Queue(never);
            var first = queue.Next(false, true);
            var second = queue.Next(false, true);
            queue.Next(false, true);
            never.Add(second.Id);
            Assert.AreSame(first, queue.Previous(), "back skips the song that was switched off");
            for (int i = 0; i < 50; i++) Assert.AreNotSame(second, queue.Next(false, true));
            foreach (var song in SongBook.All) never.Add(song.Id);
            Assert.IsNull(queue.Next(false, true), "all off: silence");
            Assert.IsNull(queue.Previous());
        }

        /// <summary>"Every song is switched off. Click one in the list to hear it." Switched on and off again while it plays, it goes.</summary>
        [Test]
        public void ASongThatIsSwitchedOffPlaysWhenItIsClicked()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
            object Call(object on, string name, params object[] with) => typeof(MusicPlayer).GetMethod(name, hidden).Invoke(on, with);
            string keep = PlayerPrefs.GetString(NeverKey, "");
            bool muted = MusicPlayer.Muted;
            var where = (MusicPlayer.AtCamp, MusicPlayer.AtTitle, MusicPlayer.InSession);
            var thing = new GameObject("Music of a test");
            try
            {
                foreach (var song in SongBook.All) MusicChoices.SetMayPlay(song, false);
                (MusicPlayer.AtCamp, MusicPlayer.AtTitle, MusicPlayer.InSession) = (false, false, true);
                var player = thing.AddComponent<MusicPlayer>();
                Call(player, "SetUpDecks");
                void Pictures() { for (int i = 0; i < 3; i++) Call(player, "UpdateSongs", false, 0f, false); } // without a sound
                var clicked = SongBook.Find("market_day");
                Call(player, "Pick", clicked, true);
                Pictures();
                Assert.AreSame(clicked, MusicPlayer.NowPlaying);
                MusicChoices.SetMayPlay(clicked, true);
                Pictures();
                Assert.AreSame(clicked, MusicPlayer.NowPlaying);
                MusicChoices.SetMayPlay(clicked, false);
                Pictures();
                Assert.IsNull(MusicPlayer.NowPlaying, "switched off while it played");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(thing);
                typeof(MusicPlayer).GetProperty(nameof(MusicPlayer.NowPlaying)).SetValue(null, null);
                (MusicPlayer.AtCamp, MusicPlayer.AtTitle, MusicPlayer.InSession) = where;
                MusicPlayer.Muted = muted;
                PlayerPrefs.SetString(NeverKey, keep);
                MusicChoices.Reread();
            }
        }

        [Test]
        public void ChoicesAreKept()
        {
            string keep = PlayerPrefs.GetString(NeverKey, "");
            bool shuffle = MusicChoices.Shuffle;
            var song = SongBook.Find("market_day");
            try
            {
                MusicChoices.SetMayPlay(song, true);
                int changes = 0;
                void Count() => changes++;
                MusicChoices.Changed += Count;
                MusicChoices.SetMayPlay(song, false);
                MusicChoices.Shuffle = !shuffle;
                MusicChoices.Changed -= Count;
                MusicChoices.Reread();
                Assert.IsFalse(MusicChoices.MayPlay(song));
                Assert.AreEqual(!shuffle, MusicChoices.Shuffle);
                Assert.AreEqual(2, changes);
            }
            finally
            {
                MusicChoices.Shuffle = shuffle;
                PlayerPrefs.SetString(NeverKey, keep);
                MusicChoices.Reread();
            }
        }
    }
}
