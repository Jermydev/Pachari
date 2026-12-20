using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Audio;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The background sounds: every place has one, long and streamed, and every skill and fighting area belongs to a place.</summary>
    public class PlaceSoundsTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void EveryPlaceHasALongStreamedStereoLoop()
        {
            long bytes = 0;
            foreach (SoundPlace place in Enum.GetValues(typeof(SoundPlace)))
            {
                if (place == SoundPlace.None) { Assert.IsNull(SoundPlaces.ClipOf(place)); continue; }
                var clip = Resources.Load<AudioClip>(SoundPlaces.ClipOf(place));
                Assert.IsNotNull(clip, $"{place}: run Art/Sfx/build_ambience.py");
                Assert.AreEqual(2, clip.channels, $"{place}: stereo");
                Assert.That(clip.length, Is.InRange(60f, 120.1f), $"{place}: 60 to 120 seconds");
                string path = AssetDatabase.GetAssetPath(clip);
                Assert.AreEqual(AudioClipLoadType.Streaming, ((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings.loadType, $"{place}: read while it plays");
                bytes += new System.IO.FileInfo(path).Length;
            }
            Assert.Less(bytes, 12_000_000, "all together a few MB");
        }

        [Test]
        public void EverySkillAndFightingAreaSoundsLikeAPlace()
        {
            foreach (var skill in Database.Skills)
                Assert.AreEqual(skill.Group == SkillGroup.Combat, SoundPlaces.OfSkill(skill.Id) == SoundPlace.None, skill.Id);
            Assert.AreEqual(SoundPlace.Forest, SoundPlaces.OfFight(null, null));
            Assert.AreEqual(SoundPlace.Forest, SoundPlaces.OfFight("goblin_forest", ""));
            Assert.AreEqual(SoundPlace.Dungeon, SoundPlaces.OfFight("an_area_of_next_year", null));
            foreach (var dungeon in Database.Dungeons)
                Assert.AreEqual(DungeonScenes.Of(dungeon.Id) != null, SoundPlaces.OfFight(null, dungeon.Id) != SoundPlace.Dungeon, $"{dungeon.Id}: a dungeon with its own picture has its own sound");
        }

        [Test]
        public void TheCrossfadeStaysEvenlyLoud()
        {
            Assert.AreEqual(0f, PlaceSounds.Shape(0f), .001f);
            Assert.AreEqual(1f, PlaceSounds.Shape(1f), .001f);
            for (float x = 0; x <= 1f; x += .1f)
            {
                float a = PlaceSounds.Shape(x), b = PlaceSounds.Shape(1f - x);
                Assert.AreEqual(1f, a * a + b * b, .001f);
            }
            Assert.Less(MusicPlayer.Gain(PlaceSounds.DefaultVolume), MusicPlayer.Gain(MusicPlayer.DefaultVolume) * .5f, "well under the music");
        }

        /// <summary>Every moment and click has recorded takes now; the tones made by code are only the net under them.</summary>
        [Test]
        public void EverySmallSoundHasRecordedTakes()
        {
            var names = Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder).Select(c => c.name).ToList();
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                if (cue == Cue.Plant) continue; // uses the herb rustle
                int takes = names.Count(n => n.StartsWith("cue_" + cue.ToString().ToLowerInvariant() + "_"));
                Assert.That(takes, Is.InRange(2, 5), $"{cue}: run Art/Sfx/build_cues.py");
            }
            Assert.That(names.Count(n => n.StartsWith("weaving_")), Is.InRange(3, 5));
            Assert.That(names.Count(n => n.StartsWith("levelup_")), Is.InRange(3, 5));
        }

        [Test]
        public void TheFanfareIsThere()
        {
            var clip = Resources.Load<AudioClip>(SoundEffects.MomentFolder + SoundEffects.Level99);
            Assert.IsNotNull(clip);
            Assert.That(clip.length, Is.InRange(5f, 9f));
        }
    }
}
