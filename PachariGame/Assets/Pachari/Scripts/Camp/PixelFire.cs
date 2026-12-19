using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// A pixel-art camp fire: a heat-diffusion flame with licking tongues, flare-ups and rising
    /// sparks, written into a point-filtered texture one frame at a time. Driven by a
    /// <see cref="FireFlicker"/> so the flame, the ground light and the lit players all pulse
    /// and sway together. Uses the fire colours of the camp palette (Art/Camp/build_camp.py).
    /// </summary>
    public class PixelFire : IDisposable
    {
        public const int MaxHeat = 64;

        // Fire ramp from the camp palette: ember red, burnt orange, orange, pale flame.
        public static readonly Color32 Ember = new(0x6e, 0x24, 0x16, 255);
        public static readonly Color32 Burnt = new(0xb3, 0x56, 0x1f, 255);
        public static readonly Color32 Orange = new(0xe0, 0x92, 0x3a, 255);
        public static readonly Color32 Pale = new(0xf5, 0xcf, 0x78, 255);
        private static readonly Color32 Clear = new(0, 0, 0, 0);

        // The fine flame has more steps between red and a pale heart, for the painted camp picture.
        private static readonly Color32[] FineRamp = BuildFineRamp();
        private readonly bool fine;
        private readonly float[] row; // one row of heat between two steps, for the fine flame

        private struct Spark
        {
            public float X, Y, PrevX, PrevY, Drift;
            public int Life, MaxLife;
        }

        private readonly int width, height;
        private float flamePhase;
        private readonly int[] heat;
        private readonly int[] prevHeat; // the state one simulation step ago, for in-between frames
        private readonly int[] columnFuel; // slowly wandering fuel per column: flame tongues
        private readonly Color32[] pixels;
        private readonly List<Spark> sparks = new();
        private readonly List<int> sparkPixels = new(); // pixels the sparks were drawn on last frame
        private readonly bool[] baseMask; // rounded-off bottom rows of the flame (BaseRows x width)
        private readonly System.Random rng;

        /// <summary>Rows (from the bottom) the flames can reach; sparks rise above them.</summary>
        public int FlameHeight { get; }
        public Texture2D Texture { get; }
        public int Width => width;
        public int Height => height;

        /// <param name="fine">Draws the same flame with dots half as large and more colours.</param>
        public PixelFire(int width = 52, int height = 176, int seed = 1, bool fine = false)
        {
            this.fine = fine;
            int detail = fine ? 2 : 1;
            row = new float[width];
            this.width = width;
            this.height = height;
            FlameHeight = Mathf.Min(height, 104);
            heat = new int[width * height];
            prevHeat = new int[width * height];
            columnFuel = new int[width];
            pixels = new Color32[width * height * detail * detail];
            baseMask = new bool[BaseRows * width];
            for (int y = 0; y < BaseRows; y++)
            for (int x = 0; x < width; x++)
                baseMask[y * width + x] = InsideBase(x, y);
            rng = new System.Random(seed);
            Texture = new Texture2D(width * detail, height * detail, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "PixelFire",
            };
            // Warm up so the first visible frame already has flames.
            for (int i = 0; i < 100; i++) Simulate(0.8f, 0f);
            Draw(1f);
        }

        /// <summary>Seconds between simulation steps: how fast the flames rise and change.</summary>
        public float StepInterval { get; set; } = 0.12f;
        private float sinceStep;

        /// <summary>
        /// Advances the fire by real time and redraws. The simulation steps every
        /// <see cref="StepInterval"/>; frames drawn in between blend the last two steps, so it
        /// can be drawn at a high frame rate while the flames still move slowly.
        /// </summary>
        public void Advance(float deltaTime, float intensity, float sway)
        {
            sinceStep += Mathf.Max(0f, deltaTime);
            int steps = 0;
            while (sinceStep >= StepInterval && steps++ < 4)
            {
                sinceStep -= StepInterval;
                Simulate(Mathf.Clamp01(intensity), Mathf.Clamp(sway, -1f, 1f));
            }
            sinceStep = Mathf.Min(sinceStep, StepInterval);
            Draw(sinceStep / StepInterval);
        }

        public void Step() => Step(0.8f, 0f);

        /// <param name="intensity">0-1: how hard the fire is burning this frame (flame height, sparks).</param>
        /// <param name="sway">-1 (left) to 1 (right): which way the flames lean.</param>
        public void Step(float intensity, float sway)
        {
            Simulate(Mathf.Clamp01(intensity), Mathf.Clamp(sway, -1f, 1f));
            sinceStep = 0f;
            Draw(1f);
        }

        /// <summary>Colour of a heat value; transparent below the visible threshold.</summary>
        public static Color32 HeatColor(int h)
        {
            if (h < 10) return Clear;
            if (h < 20) return Ember;
            if (h < 32) return Burnt;
            if (h < 46) return Orange;
            return Pale;
        }

        private void Simulate(float intensity, float sway)
        {
            Array.Copy(heat, prevHeat, heat.Length);
            flamePhase = (flamePhase + .24f) % (Mathf.PI * 2f);
            float cx = (width - 1) / 2f + sway; // the base shifts a little with the sway
            float halfBase = width * 0.4f;

            // Fuel row (texture row 0 is the bottom): a mound of heat over the embers. Each column's
            // fuel wanders so tongues of flame rise and fall instead of a steady wall.
            for (int x = 0; x < width; x++)
            {
                columnFuel[x] = Mathf.Clamp(columnFuel[x] + rng.Next(-3, 4), -8, 6);
                float d = Mathf.Abs(x - cx) / halfBase;
                int fuel = d >= 1 ? 0 : (int)((MaxHeat - 6 + 10 * intensity) * (1 - d * d)) + columnFuel[x];
                heat[x] = Mathf.Clamp(fuel - rng.Next(0, 4), 0, MaxHeat);
            }

            // Heat rises between simulation steps, drifting sideways (biased by the sway) and cooling; the
            // sides cool faster so the flame tapers to tips.
            float lean = sway * 0.22f; // gentle: tongues lean, the whole flame does not slant
            for (int y = 1; y < FlameHeight; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Each pixel pulls heat from below in the previous simulation step.
                    // (Pulling instead of pushing keeps it unbiased: pushing let later writes
                    // overwrite earlier ones, which made the flame drift to one side.)
                    int shift = rng.Next(-1, 2); // which way the heat moved
                    if (rng.NextDouble() < Mathf.Abs(lean)) shift = lean > 0 ? 1 : -1;
                    int sx = Mathf.Clamp(x - shift, 0, width - 1);
                    // Sample the previous step so heat travels upward over time rather than
                    // filling the entire flame in one update. Three texels per step keeps
                    // the rise lively at the existing simulation interval.
                    int sourceY = Math.Max(0, y - 3);
                    int src = sourceY == 0 ? heat[sx] : prevHeat[sourceY * width + sx];
                    float side = Mathf.Abs(x - cx) / (width * 0.5f) + .24f * y / FlameHeight;
                    // Core cools ~0.7 heat per row (tall flame); the sides cool much faster.
                    int cool = 1 + rng.Next(0, 3) + (rng.Next(0, 6) == 0 ? 1 : 0);
                    if (side > 0.3f) cool += rng.Next(1, 5);
                    heat[y * width + x] = Math.Max(0, src - cool);
                }
            }

            // Sparks: born near the flame tips, more of them when the fire flares, rising with drift.
            double sparkChance = 0.2 + 0.5 * intensity;
            int bursts = intensity > 0.9f ? 3 : 1;
            for (int b = 0; b < bursts; b++)
            {
                if (rng.NextDouble() >= sparkChance) continue;
                int life = rng.Next(40, 72); // long-lived: embers drift well above the flames
                sparks.Add(new Spark
                {
                    X = cx + rng.Next(-7, 8),
                    Y = FlameHeight * 0.5f + rng.Next(0, 12),
                    Drift = (float)(rng.NextDouble() - 0.5) * 0.3f + sway * 0.15f, // gentle, so they stay in frame
                    PrevX = float.NaN, // born this step: drawn where it is, not blended
                    Life = life,
                    MaxLife = life,
                });
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.PrevX = s.X;
                s.PrevY = s.Y;
                s.Y += 0.9f + (float)rng.NextDouble() * 0.7f;
                s.X += s.Drift + (rng.Next(0, 4) == 0 ? rng.Next(-1, 2) : 0);
                s.Life--;
                if (s.Life <= 0 || s.Y >= height || s.X < 0 || s.X >= width) sparks.RemoveAt(i);
                else sparks[i] = s;
            }
        }

        /// <summary>Rows at the bottom that are rounded off, so the flame rises out of the wood
        /// instead of starting at a flat edge.</summary>
        private const int BaseRows = 8;

        private bool InsideBase(int x, int y)
        {
            if (y >= BaseRows) return true;
            float half = width * 0.4f * (0.3f + 0.7f * (y + 1) / BaseRows);
            return Mathf.Abs(x - (width - 1) / 2f) <= half;
        }

        /// <param name="t">0-1: how far between the previous and the latest simulation step.</param>
        private void Draw(float t)
        {
            if (fine) { DrawFine(t); return; }
            // Flame rows. (Everything above them is empty sky apart from the sparks, so only the
            // pixels the sparks used last frame are cleared there, not the whole area.)
            int flamePixels = FlameHeight * width, basePixels = BaseRows * width;
            bool blend = t < 1f;
            for (int y = 0; y < FlameHeight; y++)
            {
                float rise = y / (float)FlameHeight;
                float phase = flamePhase + t * .24f - y * .085f;
                int bend = Mathf.RoundToInt(width * rise * (.12f * Mathf.Sin(phase) + .055f * Mathf.Sin(2f * phase)));
                for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                if (i < basePixels && !baseMask[i]) continue;
                int sample = y * width + Mathf.Clamp(x - bend, 0, width - 1);
                int h = blend ? (int)(prevHeat[sample] + (heat[sample] - prevHeat[sample]) * t + 0.5f) : heat[sample];
                pixels[i] = HeatColor(h);
                }
            }
            foreach (int i in sparkPixels)
                if (i >= flamePixels || (i < basePixels && !baseMask[i])) pixels[i] = Clear;
            sparkPixels.Clear();

            foreach (var s in sparks)
            {
                bool fresh = float.IsNaN(s.PrevX);
                int x = (int)(fresh ? s.X : Mathf.Lerp(s.PrevX, s.X, t));
                int y = (int)(fresh ? s.Y : Mathf.Lerp(s.PrevY, s.Y, t));
                if (x < 0 || x >= width || y < 0 || y >= height) continue;
                float life = s.Life / (float)s.MaxLife;
                pixels[y * width + x] = life > 0.7f ? Pale : life > 0.4f ? Orange : life > 0.15f ? Burnt : Ember;
                sparkPixels.Add(y * width + x);
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        private static Color32[] BuildFineRamp()
        {
            var stops = new (int heat, Color32 colour)[]
            {
                (10, new(0x58, 0x18, 0x10, 170)), (14, new(0x7c, 0x24, 0x12, 235)), (19, new(0xa2, 0x3a, 0x14, 255)), (25, new(0xc8, 0x58, 0x18, 255)),
                (31, new(0xe2, 0x7a, 0x22, 255)), (38, new(0xf2, 0x9e, 0x34, 255)), (46, new(0xfa, 0xc2, 0x56, 255)), (54, new(0xff, 0xe4, 0x98, 255)),
            };
            var ramp = new Color32[MaxHeat + 1];
            for (int h = 0; h <= MaxHeat; h++)
                foreach (var (heat, colour) in stops) if (h >= heat) ramp[h] = colour;
            return ramp;
        }

        // The same heat at twice the dots: what lies between four cells is worked out, so the edges are smooth and small.
        private void DrawFine(float t)
        {
            int w = width * 2, flameRows = FlameHeight * 2;
            for (int y = 0; y < flameRows; y++)
            {
                float cell = Mathf.Max(0f, y * .5f - .25f);
                int low = (int)cell, high = Math.Min(low + 1, FlameHeight - 1);
                float up = cell - low, rise = cell / FlameHeight, phase = flamePhase + t * .24f - cell * .085f;
                float bend = width * rise * (.12f * Mathf.Sin(phase) + .055f * Mathf.Sin(2f * phase));
                for (int x = 0; x < width; x++)
                {
                    int a = low * width + x, b = high * width + x;
                    float from = prevHeat[a] + (prevHeat[b] - prevHeat[a]) * up, to = heat[a] + (heat[b] - heat[a]) * up;
                    row[x] = from + (to - from) * t;
                }
                float half = cell < BaseRows ? width * (.4f * (.3f + .7f * (cell + 1) / BaseRows)) : width;
                float rooted = Mathf.Clamp01((cell + 1.5f) / 6f); // red and thin at the embers, so it has no edge at the bottom
                for (int x = 0; x < w; x++)
                {
                    float at = x * .5f - .25f;
                    if (Mathf.Abs(at - (width - 1) / 2f) > half) { pixels[y * w + x] = Clear; continue; }
                    at = Mathf.Clamp(at - bend, 0f, width - 1.001f);
                    int left = (int)at;
                    var colour = FineRamp[Mathf.Clamp((int)((row[left] + (row[left + 1] - row[left]) * (at - left)) * (.4f + .6f * rooted) + .5f), 0, MaxHeat)];
                    colour.a = (byte)(colour.a * rooted);
                    pixels[y * w + x] = colour;
                }
            }
            foreach (int i in sparkPixels) if (i >= flameRows * w) pixels[i] = Clear;
            sparkPixels.Clear();
            foreach (var s in sparks)
            {
                bool fresh = float.IsNaN(s.PrevX);
                int x = (int)(2f * (fresh ? s.X : Mathf.Lerp(s.PrevX, s.X, t))), y = (int)(2f * (fresh ? s.Y : Mathf.Lerp(s.PrevY, s.Y, t)));
                float life = s.Life / (float)s.MaxLife;
                int size = life > .45f ? 2 : 1; // a spark burns down to a dot
                for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++)
                {
                    if (x + dx < 0 || x + dx >= w || y + dy < 0 || y + dy >= height * 2) continue;
                    int i = (y + dy) * w + x + dx;
                    pixels[i] = life > .7f ? Pale : life > .4f ? Orange : life > .15f ? Burnt : Ember;
                    sparkPixels.Add(i);
                }
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        /// <summary>Number of visible (non-transparent) pixels in a row, counted from the bottom.</summary>
        public int VisiblePixelsInRow(int row)
        {
            int count = 0;
            for (int x = 0; x < width; x++)
                if (pixels[row * width + x].a > 0) count++;
            return count;
        }

        /// <summary>Highest row (from the bottom) that has flame in it, ignoring sparks.</summary>
        public int FlameTop()
        {
            for (int y = FlameHeight - 1; y >= 0; y--)
            for (int x = 0; x < width; x++)
                if (HeatColor(heat[y * width + x]).a > 0) return y;
            return -1;
        }

        public void Dispose()
        {
            if (Texture == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(Texture);
            else UnityEngine.Object.DestroyImmediate(Texture);
        }
    }
}
