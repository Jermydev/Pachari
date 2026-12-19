using System.Collections.Generic;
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
                    $"{skill.Id} has actions but no sound: add one to Art/Sfx/build_sfx.py");
                Assert.GreaterOrEqual(count, 2, $"{skill.Id}: more than one take, so repeats vary");
            }
        }

        [Test]
        public void ActionSoundsAreShortMonoAndReadyToPlay()
        {
            var clips = Resources.LoadAll<AudioClip>(SoundEffects.ClipFolder);
            Assert.IsNotEmpty(clips, "No action sounds: run Art/Sfx/build_sfx.py");
            foreach (var clip in clips)
            {
                Assert.AreEqual(1, clip.channels, $"{clip.name}: mono");
                Assert.Less(clip.length, 2f, $"{clip.name}: a short sound");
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
            float before = Peak(Resources.Load<AudioClip>(SoundEffects.ClipFolder + "/ui_1"));
            for (int i = 1; i <= 3; i++)
            {
                var clip = Resources.Load<AudioClip>($"{SoundEffects.ClipFolder}/{SoundEffects.WoodClick}_{i}");
                Assert.IsNotNull(clip, "take " + i);
                Assert.Less(clip.length, .2f, "a click is over before the next one");
                Assert.Less(Peak(clip), before * .7f, "softer at its loudest than the sharp tick before it");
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
    }
}
