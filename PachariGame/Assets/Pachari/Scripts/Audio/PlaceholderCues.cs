using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>The small sounds that mark moments in the game.</summary>
    public enum Cue
    {
        RareDrop, QuestDone, Coins, Hit, Block, Fall, Harvest, Error,
        // The player's own clicks (MainScreenController.Feel). Selling uses Coins.
        Hover, Tab, Open, Close, SwitchOn, SwitchOff, Equip, Unequip, Eat, Plant, Buy, Donate, Claim, Pin, Chat, TradeDone,
        // A legendary piece of gear was found.
        Legendary,
        // Fights: a special attack goes off, a boss move lands, a golden enemy shows up.
        Special, BossMove, Golden,
        // Between friends, and an amount of work that is done: news of a friend, a gift, somebody wants to trade, "stop after" is reached.
        Friend, Gift, TradeAsked, Goal,
        // The journal: a piece of a map or a page of a story turns up, and a spade goes into the ground.
        Page, Dig,
    }

    /// <summary>
    /// PLACEHOLDER sounds, made from simple tones in code when the game starts (see PlaceholderCues.txt).
    /// Each is short and quiet: a soft tone with a quick fade in and a smooth fade out, so nothing clicks or startles.
    /// The level up sound already exists as a recorded clip and is not made here. Every other one has clips of its own now too
    /// (Art/Sfx/build_sounds.py): these tones are only the net under them.
    /// </summary>
    public static class PlaceholderCues
    {
        public const int SampleRate = 22050;
        /// <summary>No cue is longer than this, so they never pile up.</summary>
        public const float MaxSeconds = 0.6f;
        /// <summary>Peak loudness before the player's volume is applied. Kept low on purpose.</summary>
        public const float Peak = 0.35f;

        // One note: pitch in hertz, start and length in seconds, and how bright it is (0 pure tone, 1 a little buzz).
        // Noise turns it into a rustle around that pitch, Glide is how far the pitch moves by the end (2 = an octave up).
        private readonly struct Note
        {
            public readonly float Hz, Start, Length, Brightness, Gain, Noise, Glide;
            public Note(float hz, float start, float length, float brightness = 0f, float gain = 1f, float noise = 0f, float glide = 1f)
            { Hz = hz; Start = start; Length = length; Brightness = brightness; Gain = gain; Noise = noise; Glide = glide; }
        }

        /// <summary>Each sound is made a few times, a little higher or lower, so hearing it often doesn't tire.</summary>
        public const int Takes = 3;
        private static readonly float[] TakePitch = { 1f, 1.045f, 0.96f };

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
            // Clicks: shorter and softer than the moments above, because they are heard all the time.
            { Cue.Hover, new[] { new Note(1900f, 0f, 0.05f, gain: 0.16f) } },
            { Cue.Tab, new[] { new Note(620f, 0f, 0.05f, 0.1f, 0.5f), new Note(930f, 0.03f, 0.08f, 0f, 0.5f) } },
            { Cue.Open, new[] { new Note(380f, 0f, 0.13f, gain: 0.55f, glide: 1.6f), new Note(2600f, 0f, 0.1f, gain: 0.3f, noise: 1f) } },
            { Cue.Close, new[] { new Note(560f, 0f, 0.12f, gain: 0.5f, glide: 0.62f), new Note(1900f, 0f, 0.09f, gain: 0.3f, noise: 1f) } },
            { Cue.SwitchOn, new[] { new Note(700f, 0f, 0.05f, 0.2f, 0.6f), new Note(1050f, 0.045f, 0.09f, 0.1f, 0.6f) } },
            { Cue.SwitchOff, new[] { new Note(700f, 0f, 0.05f, 0.2f, 0.6f), new Note(470f, 0.045f, 0.09f, 0.1f, 0.6f) } },
            // A buckle and a small ring of metal; taking it off is lower and duller.
            { Cue.Equip, new[] { new Note(3000f, 0f, 0.06f, gain: 0.7f, noise: 1f), new Note(240f, 0f, 0.1f, 0.2f, 0.8f), new Note(2100f, 0.04f, 0.2f, gain: 0.28f), new Note(3170f, 0.04f, 0.14f, gain: 0.14f) } },
            { Cue.Unequip, new[] { new Note(1700f, 0f, 0.09f, gain: 0.7f, noise: 1f), new Note(190f, 0.02f, 0.11f, 0.2f, 0.8f) } },
            // Three small bites.
            { Cue.Eat, new[] { new Note(1500f, 0f, 0.07f, gain: 0.9f, noise: 1f), new Note(1250f, 0.11f, 0.07f, gain: 0.8f, noise: 1f), new Note(1050f, 0.22f, 0.08f, gain: 0.7f, noise: 1f), new Note(170f, 0f, 0.06f, gain: 0.5f) } },
            // Used only if the recorded herb rustle is missing.
            { Cue.Plant, new[] { new Note(900f, 0f, 0.14f, gain: 0.8f, noise: 1f), new Note(210f, 0.1f, 0.1f, gain: 0.8f, glide: 0.8f) } },
            // Coins going out: the selling sound turned around and softer.
            { Cue.Buy, new[] { new Note(1568f, 0f, 0.07f, 0.2f, 0.8f), new Note(1175f, 0.06f, 0.15f, 0.2f, 0.8f) } },
            { Cue.Donate, new[] { new Note(800f, 0f, 0.07f, gain: 0.6f, noise: 1f), new Note(392f, 0.02f, 0.14f, 0f, 0.8f), new Note(587f, 0.1f, 0.2f, 0f, 0.8f) } },
            { Cue.Claim, new[] { new Note(659f, 0f, 0.09f), new Note(988f, 0.06f, 0.1f), new Note(1319f, 0.12f, 0.24f) } },
            { Cue.Pin, new[] { new Note(3600f, 0f, 0.05f, gain: 0.7f, noise: 1f), new Note(1250f, 0.005f, 0.07f, 0.2f, 0.4f) } },
            { Cue.Chat, new[] { new Note(880f, 0f, 0.07f, gain: 0.5f), new Note(1175f, 0.05f, 0.11f, gain: 0.5f) } },
            { Cue.TradeDone, new[] { new Note(523f, 0f, 0.3f, 0f, 0.7f), new Note(784f, 0.02f, 0.3f, 0f, 0.7f), new Note(1047f, 0.13f, 0.36f, 0f, 0.8f) } },
            // A quick swish with a bright ring at the end.
            { Cue.Special, new[] { new Note(1400f, 0f, 0.12f, gain: 0.8f, noise: 1f, glide: 1.8f), new Note(440f, 0.05f, 0.14f, 0.3f, 0.8f, glide: 1.5f), new Note(1320f, 0.09f, 0.2f, gain: 0.45f) } },
            // A low thump with dust in it.
            { Cue.BossMove, new[] { new Note(92f, 0f, 0.3f, 0.35f, 1.2f, glide: 0.6f), new Note(500f, 0f, 0.22f, gain: 0.8f, noise: 1f) } },
            // Small gold bells going up.
            { Cue.Golden, new[] { new Note(1047f, 0f, 0.2f, 0f, 0.7f), new Note(1319f, 0.08f, 0.2f, 0f, 0.7f), new Note(1568f, 0.16f, 0.22f, 0f, 0.7f), new Note(2093f, 0.24f, 0.34f, 0f, 0.6f) } },
            { Cue.Friend, new[] { new Note(523f, 0f, 0.16f), new Note(784f, 0.1f, 0.18f), new Note(1047f, 0.24f, 0.34f) } },
            { Cue.Gift, new[] { new Note(1500f, 0f, 0.1f, gain: 0.5f, noise: 1f), new Note(784f, 0.1f, 0.12f), new Note(988f, 0.18f, 0.28f) } },
            { Cue.TradeAsked, new[] { new Note(235f, 0f, 0.09f, 0.4f), new Note(242f, 0.15f, 0.09f, 0.4f), new Note(784f, 0.28f, 0.28f, 0f, 0.6f) } },
            { Cue.Goal, new[] { new Note(784f, 0f, 0.12f), new Note(1047f, 0.11f, 0.32f) } },
            { Cue.Page, new[] { new Note(1700f, 0f, 0.14f, gain: 0.6f, noise: 1f), new Note(784f, 0.12f, 0.16f), new Note(1175f, 0.22f, 0.32f) } },
            { Cue.Dig, new[] { new Note(140f, 0f, 0.12f, 0.2f), new Note(700f, 0f, 0.14f, gain: 0.8f, noise: 1f), new Note(130f, 0.3f, 0.12f, 0.2f), new Note(600f, 0.3f, 0.14f, gain: 0.7f, noise: 1f) } },
            // A short golden fanfare: a low bell under four quick steps up, and a shimmer on top.
            { Cue.Legendary, new[] { new Note(262f, 0f, 0.6f, 0.15f, 0.8f), new Note(523f, 0f, 0.12f), new Note(659f, 0.07f, 0.12f), new Note(784f, 0.14f, 0.14f), new Note(1047f, 0.21f, 0.39f), new Note(1319f, 0.24f, 0.36f, 0f, 0.6f), new Note(2093f, 0.3f, 0.3f, 0f, 0.35f) } },
        };

        /// <summary>The sound samples of one cue (mono, between -1 and 1).</summary>
        public static float[] Samples(Cue cue, int take = 0)
        {
            var notes = Recipes[cue];
            float total = 0f;
            foreach (var note in notes) total = Mathf.Max(total, note.Start + note.Length);
            total = Mathf.Min(total, MaxSeconds);
            var data = new float[Mathf.CeilToInt(total * SampleRate)];
            float pitch = TakePitch[take % Takes];
            var random = new System.Random((int)cue * 31 + take);
            foreach (var note in notes)
            {
                int first = Mathf.RoundToInt(note.Start * SampleRate);
                float low = 0f, lower = 0f, phase = 0f, hz = note.Hz * pitch;
                // A rustle: random steps with everything far above and below the note's pitch taken out.
                float keepLow = 1f - Mathf.Exp(-2f * Mathf.PI * hz * 1.5f / SampleRate), keepLower = 1f - Mathf.Exp(-2f * Mathf.PI * hz * 0.5f / SampleRate);
                int count = Mathf.Min(Mathf.RoundToInt(note.Length * SampleRate), data.Length - first);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)SampleRate, progress = i / (float)Mathf.Max(1, count);
                    // Quick fade in (no click), then a smooth fade out.
                    float envelope = Mathf.Min(1f, i / (0.006f * SampleRate)) * Mathf.Pow(1f - progress, 1.6f);
                    phase = note.Glide == 1f ? 2f * Mathf.PI * hz * t : phase + 2f * Mathf.PI * hz * Mathf.Pow(note.Glide, progress) / SampleRate;
                    float wave = Mathf.Sin(phase);
                    if (note.Brightness > 0f) wave = Mathf.Lerp(wave, Mathf.Sign(Mathf.Sin(phase)) * 0.7f, note.Brightness * 0.5f);
                    if (note.Noise > 0f)
                    {
                        low += keepLow * ((float)random.NextDouble() * 2f - 1f - low);
                        lower += keepLower * (low - lower);
                        wave = Mathf.Lerp(wave, (low - lower) * 2.2f, note.Noise);
                    }
                    data[first + i] += wave * envelope * Peak * 0.6f * note.Gain;
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -Peak, Peak);
            return data;
        }

        public static AudioClip Build(Cue cue, int take = 0)
        {
            var data = Samples(cue, take);
            var clip = AudioClip.Create(take == 0 ? KeyOf(cue) : $"{KeyOf(cue)}_{take + 1}", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static readonly string[] Keys = Array.ConvertAll((Cue[])Enum.GetValues(typeof(Cue)), cue => "cue_" + cue.ToString().ToLowerInvariant());

        public static string KeyOf(Cue cue) => Keys[(int)cue];

        /// <summary>Rare moments that must always be heard, even right after a hit or a block.</summary>
        public static bool IsImportant(Cue cue) => cue == Cue.Fall || cue == Cue.QuestDone || cue == Cue.RareDrop || cue == Cue.TradeDone || cue == Cue.Legendary
            || cue == Cue.Friend || cue == Cue.Gift || cue == Cue.TradeAsked || cue == Cue.Goal || cue == Cue.Page;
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
