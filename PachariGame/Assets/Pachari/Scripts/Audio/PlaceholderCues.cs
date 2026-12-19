using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>The small sounds that mark moments in the game.</summary>
    public enum Cue { RareDrop, QuestDone, Coins, Hit, Block, Fall, Harvest, Error }

    /// <summary>
    /// PLACEHOLDER sounds, made from simple tones in code when the game starts (see PlaceholderCues.txt).
    /// Each is short and quiet: a soft tone with a quick fade in and a smooth fade out, so nothing clicks or startles.
    /// The level up sound already exists as a recorded clip and is not made here.
    /// </summary>
    public static class PlaceholderCues
    {
        public const int SampleRate = 22050;
        /// <summary>No cue is longer than this, so they never pile up.</summary>
        public const float MaxSeconds = 0.6f;
        /// <summary>Peak loudness before the player's volume is applied. Kept low on purpose.</summary>
        public const float Peak = 0.35f;

        // One note: pitch in hertz, start and length in seconds, and how bright it is (0 pure tone, 1 a little buzz).
        private readonly struct Note
        {
            public readonly float Hz, Start, Length, Brightness;
            public Note(float hz, float start, float length, float brightness = 0f) { Hz = hz; Start = start; Length = length; Brightness = brightness; }
        }

        private static readonly Dictionary<Cue, Note[]> Recipes = new()
        {
            { Cue.RareDrop, new[] { new Note(784f, 0f, 0.16f), new Note(1175f, 0.09f, 0.3f), new Note(1568f, 0.18f, 0.34f) } },
            { Cue.QuestDone, new[] { new Note(523f, 0f, 0.14f), new Note(659f, 0.12f, 0.14f), new Note(784f, 0.24f, 0.32f) } },
            { Cue.Coins, new[] { new Note(1320f, 0f, 0.07f, 0.2f), new Note(1760f, 0.06f, 0.16f, 0.2f) } },
            { Cue.Hit, new[] { new Note(150f, 0f, 0.09f, 0.6f) } },
            { Cue.Block, new[] { new Note(330f, 0f, 0.1f, 0.5f), new Note(495f, 0.01f, 0.1f) } },
            { Cue.Fall, new[] { new Note(330f, 0f, 0.18f), new Note(247f, 0.15f, 0.2f), new Note(165f, 0.3f, 0.3f) } },
            { Cue.Harvest, new[] { new Note(392f, 0f, 0.1f), new Note(587f, 0.08f, 0.2f) } },
            { Cue.Error, new[] { new Note(196f, 0f, 0.12f, 0.5f), new Note(165f, 0.1f, 0.14f, 0.5f) } },
        };

        /// <summary>The sound samples of one cue (mono, between -1 and 1).</summary>
        public static float[] Samples(Cue cue)
        {
            var notes = Recipes[cue];
            float total = 0f;
            foreach (var note in notes) total = Mathf.Max(total, note.Start + note.Length);
            total = Mathf.Min(total, MaxSeconds);
            var data = new float[Mathf.CeilToInt(total * SampleRate)];
            foreach (var note in notes)
            {
                int first = Mathf.RoundToInt(note.Start * SampleRate);
                int count = Mathf.Min(Mathf.RoundToInt(note.Length * SampleRate), data.Length - first);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)SampleRate, progress = i / (float)Mathf.Max(1, count);
                    // Quick fade in (no click), then a smooth fade out.
                    float envelope = Mathf.Min(1f, i / (0.006f * SampleRate)) * Mathf.Pow(1f - progress, 1.6f);
                    float wave = Mathf.Sin(2f * Mathf.PI * note.Hz * t);
                    if (note.Brightness > 0f) wave = Mathf.Lerp(wave, Mathf.Sign(Mathf.Sin(2f * Mathf.PI * note.Hz * t)) * 0.7f, note.Brightness * 0.5f);
                    data[first + i] += wave * envelope * Peak * 0.6f;
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -Peak, Peak);
            return data;
        }

        public static AudioClip Build(Cue cue)
        {
            var data = Samples(cue);
            var clip = AudioClip.Create("cue_" + cue.ToString().ToLowerInvariant(), data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static string KeyOf(Cue cue) => "cue_" + cue.ToString().ToLowerInvariant();

        /// <summary>Rare moments that must always be heard, even right after a hit or a block.</summary>
        public static bool IsImportant(Cue cue) => cue == Cue.Fall || cue == Cue.QuestDone || cue == Cue.RareDrop;
    }

    /// <summary>Stops sounds from repeating too fast: at most about eight a second.</summary>
    public sealed class CueLimiter
    {
        public const float MinimumGap = 0.125f;
        private float last = float.NegativeInfinity;

        /// <summary>True if a sound may play at this time (seconds). The time is remembered when it plays. Important sounds always may.</summary>
        public bool TryPlay(float now, bool important = false)
        {
            // Important sounds are rare, so they skip the limit; they still count for the sounds that follow.
            if (!important && now - last < MinimumGap) return false;
            last = now;
            return true;
        }
    }
}
