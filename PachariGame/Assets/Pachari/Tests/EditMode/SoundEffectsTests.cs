using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Audio;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class SoundEffectsTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const string SfxFolder = "Assets/Pachari/Resources/Sfx/";

        [Test]
        public void EverySkillWithActionsHasSeveralTakes()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");

            var takes = new Dictionary<string, int>();
            foreach (var clip in Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder))
            {
                string skill = SoundEffects.SkillOf(clip.name);
                takes[skill] = takes.TryGetValue(skill, out int n) ? n + 1 : 1;
            }

            foreach (var skill in database.Skills)
            {
                if (skill.Actions.Count == 0) continue;     // farming runs on plots, not actions
                Assert.IsTrue(takes.TryGetValue(skill.Id, out int count),
                    $"{skill.Id} has actions but no sound: add one to Art/Sfx/build_sounds.py");
                Assert.GreaterOrEqual(count, 2, $"{skill.Id}: more than one take, so repeats vary");
            }
        }

        [Test]
        public void ActionSoundsAreShortMonoAndReadyToPlay()
        {
            var clips = Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder);
            Assert.IsNotEmpty(clips, "No action sounds: run Art/Sfx/build_sounds.py");
            foreach (var clip in clips)
            {
                Assert.AreEqual(1, clip.channels, $"{clip.name}: mono");
                Assert.Less(clip.length, IsBossFall(clip.name) ? 2.4f : 2f, $"{clip.name}: a short sound");
                var importer = (AudioImporter)AssetImporter.GetAtPath(SfxFolder + clip.name + ".ogg");
                Assert.IsNotNull(importer, $"{clip.name}: expected {SfxFolder}{clip.name}.ogg");
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType,
                    $"{clip.name}: decoded on load, so it plays the instant an action completes");
            }
        }

        [Test]
        public void TheWoodenClickHasThreeSoftTakes()
        {
            float Peak(AudioClip clip) { var data = new float[clip.samples]; clip.GetData(data, 0); float most = 0; foreach (float v in data) most = Mathf.Max(most, Mathf.Abs(v)); return most; }
            const float before = .856f; // the loudest point of the sharp tick that was here first (a downloaded sound, taken out)
            for (int i = 1; i <= 3; i++)
            {
                var clip = Resources.Load<AudioClip>($"{SoundEffects.ClipFolder}/{SoundEffects.WoodClick}_{i}");
                Assert.IsNotNull(clip, "take " + i);
                Assert.Less(clip.length, .2f, "a click is over before the next one");
                Assert.Less(Peak(clip), before * .7f, "a click heard all day stays softer than the sharp tick that was here first");
                Assert.Greater(Peak(clip), .2f, "but heard");
            }
        }

        [Test]
        public void ClipNamesMapToSkills()
        {
            Assert.AreEqual("mining", SoundEffects.SkillOf("mining_2"));
            Assert.AreEqual("woodcutting", SoundEffects.SkillOf("woodcutting_10"));
            Assert.AreEqual("magic", SoundEffects.SkillOf("magic"));
        }

        [Test]
        public void EffectsMuteAndVolumeAreRememberedAndAnnounced()
        {
            bool originalMuted = SoundEffects.Muted;
            float originalVolume = SoundEffects.Volume;
            bool? muted = null;
            float? volume = null;
            void OnMuted(bool m) => muted = m;
            void OnVolume(float v) => volume = v;
            SoundEffects.MutedChanged += OnMuted;
            SoundEffects.VolumeChanged += OnVolume;
            try
            {
                SoundEffects.Muted = !originalMuted;
                Assert.AreEqual(!originalMuted, SoundEffects.Muted);
                Assert.AreEqual(!originalMuted, muted);

                SoundEffects.Volume = originalVolume > 0.5f ? 0.2f : 0.8f;
                Assert.AreEqual(SoundEffects.Volume, volume.Value, 1e-5f);
                SoundEffects.Volume = 4f;
                Assert.AreEqual(1f, SoundEffects.Volume, 1e-5f, "clamped to 0-1");
            }
            finally
            {
                SoundEffects.MutedChanged -= OnMuted;
                SoundEffects.VolumeChanged -= OnVolume;
                SoundEffects.Muted = originalMuted;
                SoundEffects.Volume = originalVolume;
            }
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
                Assert.That(takes, Is.InRange(2, 5), $"{cue}: run Art/Sfx/build_sounds.py");
            }
            Assert.That(names.Count(n => n.StartsWith("weaving_")), Is.InRange(3, 5));
            Assert.That(names.Count(n => n.StartsWith("levelup_")), Is.InRange(3, 5));
        }

        /// <summary>The storm bird and the dragon of night have a voice of their own; every other boss uses the common blow.</summary>
        [Test] public void TheNewRaidBossesHaveTheirOwnSounds() => Cases.Run(this);
        private void TheNewRaidBossesHaveTheirOwnSounds([Values("galeshriek", "duskwyrm")] string boss, [Values] BossSound sound)
        {
            Assert.IsNotNull(Pachari.Game.RaidCatalog.Find(boss), "the name is the one the raids use");
            string key = SoundEffects.BossKey(boss, sound);
            var takes = Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder).Where(c => SoundEffects.SkillOf(c.name) == key).ToList();
            foreach (string version in new[] { "a", "b" })
                Assert.That(takes.Count(c => c.name.StartsWith($"{key}_{version}")), Is.InRange(2, 3), $"{key} {version}: run Art/Sfx/build_boss_sounds.py");
            foreach (var clip in takes)
            {
                Assert.That(clip.length, sound == BossSound.Fall ? Is.InRange(1.9f, 2.4f) : Is.InRange(.5f, 2f), clip.name);
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                Assert.Greater(data.Max(Mathf.Abs), .4f, clip.name + " is heard next to a song");
                Assert.Less(Mathf.Abs(data[0]), .03f, clip.name + " starts without a click");
                Assert.Less(Mathf.Abs(data[data.Length - 1]), .03f, clip.name + " ends without a click");
            }
        }

        private static bool IsBossFall(string clip) => clip.StartsWith("cue_galeshriek_fall_") || clip.StartsWith("cue_duskwyrm_fall_");

        [Test] public void NoTakePlaysTwiceInARowAndEveryOneIsUsed() => Cases.Run(this);
        private void NoTakePlaysTwiceInARowAndEveryOneIsUsed([Values(2, 4, 6)] int count)
        {
            var played = new int[count];
            for (int i = 0, last = -1; i < 2000; i++)
            {
                int take = SoundEffects.NextTake(count, last);
                Assert.That(take, Is.InRange(0, count - 1));
                Assert.AreNotEqual(last, take, "the same take twice in a row");
                played[last = take]++;
            }
            // Half of the takes are version a and half are b, so this also says that both versions are heard about equally.
            foreach (int times in played) Assert.That(times, Is.InRange(2000 / count * .7, 2000 / count * 1.3));
            Assert.AreEqual(0, SoundEffects.NextTake(1, 0), "a sound with one take still plays");
        }

        /// <summary>The jingle is laid under every fall as the same samples, so the last second of all of them has to be alike.</summary>
        [Test]
        public void EveryFallEndsWithTheSameJingle()
        {
            var falls = Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder).Where(c => IsBossFall(c.name)).ToList();
            Assert.AreEqual(8, falls.Count);
            // From here the harp plays: .32 s after the body has landed (build_boss_sounds.py).
            float StartOf(string name) => (name.Contains("galeshriek_fall_a") ? .88f : name.Contains("galeshriek_fall_b") ? .68f : name.Contains("_a") ? .9f : .66f) + .324f;
            const int length = 30000;
            float[] JingleOf(AudioClip clip)
            {
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                return data.Skip(Mathf.RoundToInt(StartOf(clip.name) * clip.frequency)).Take(length).ToArray();
            }
            float Product(float[] x, float[] y) { double sum = 0; for (int i = 0; i < length; i++) sum += x[i] * y[i]; return (float)sum; }
            var first = JingleOf(falls[0]);
            foreach (var clip in falls)
            {
                var other = JingleOf(clip);
                Assert.Greater(Product(first, other) / Mathf.Sqrt(Product(first, first) * Product(other, other)), .95f, clip.name + ": the same notes at the same moment");
                Assert.That(Mathf.Sqrt(Product(other, other) / Product(first, first)), Is.InRange(.85f, 1.18f), clip.name + ": as loud");
            }
        }

        [Test]
        public void ABossWithoutAVoiceDoesNoHarm()
        {
            Assert.AreEqual("cue_galeshriek_move", SoundEffects.BossKey("galeshriek", BossSound.Move));
            foreach (var sound in (BossSound[])Enum.GetValues(typeof(BossSound)))
            {
                Assert.DoesNotThrow(() => SoundEffects.PlayBoss("mirejaw", sound));
                Assert.DoesNotThrow(() => SoundEffects.PlayBoss(null, sound));
            }
        }

        [Test]
        public void TheFanfareIsThere()
        {
            var clip = Resources.Load<AudioClip>(SoundEffects.MomentFolder + SoundEffects.Level99);
            Assert.IsNotNull(clip);
            Assert.That(clip.length, Is.InRange(2f, 5f), "a quick moment, not a piece of music");
        }

        [Test]
        public void NoSteadyNoiseLoopsPlayUnderTheMusic()
        {
            // The background loops made in code were mostly hiss and were taken out. Only real recordings may come back.
            Assert.IsEmpty(Resources.LoadAll<AudioClip>("Ambience"));
        }
    }
}
