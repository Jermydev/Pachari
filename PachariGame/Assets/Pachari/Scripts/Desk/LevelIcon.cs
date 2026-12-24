using System;

namespace Pachari.Desk
{
    /// <summary>What the icon on the taskbar shows: a level, how far the ring around it is, and the skill's color.</summary>
    public readonly struct LevelLook : IEquatable<LevelLook>
    {
        public readonly int Level, Step;
        public readonly byte Red, Green, Blue;

        /// <param name="progress">0 to 1 on the way to the next level.</param>
        public LevelLook(int level, float progress, byte red, byte green, byte blue)
        {
            Level = Math.Max(1, Math.Min(99, level));
            // Rounded down, so the ring is only closed when the level is there. Level 99 has nothing above it: always closed.
            Step = Level == 99 ? LevelIcon.Steps : Math.Max(0, Math.Min(LevelIcon.Steps - 1, (int)(progress * LevelIcon.Steps)));
            (Red, Green, Blue) = (red, green, blue);
        }

        public bool Equals(LevelLook other) => (Level, Step, Red, Green, Blue) == (other.Level, other.Step, other.Red, other.Green, other.Blue);
        public override bool Equals(object other) => other is LevelLook look && Equals(look);
        public override int GetHashCode() => (Level, Step, Red, Green, Blue).GetHashCode();
    }

    /// <summary>
    /// Draws the level icon in any size: large digits on dark wood and a ring in the skill's color that fills clockwise from the
    /// top. The digits are drawn for whole pixels, because a font gets blurred at 24 pixels.
    /// </summary>
    public static class LevelIcon
    {
        /// <summary>As many places as the ring can stop at. More would not be seen at 24 pixels.</summary>
        public const int Steps = 48;

        /// <summary>Four bytes a pixel (blue, green, red, alpha), the top row first.</summary>
        public static byte[] Draw(int size, LevelLook look)
        {
            var pixels = new byte[size * size * 4];
            float middle = size / 2f, ring = Math.Max(2f, (float)Math.Round(size * .115f)), filled = look.Step / (float)Steps;
            var digits = new Digits(size, look.Level);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + .5f - middle, dy = y + .5f - middle, far = (float)Math.Sqrt(dx * dx + dy * dy);
                    float disc = Cover(far - middle);
                    if (disc <= 0f) continue;
                    // Dark wood, a little lighter at the top.
                    float light = 1f - (y + .5f) / size;
                    float r = 30 + 18 * light, g = 19 + 11 * light, b = 12 + 6 * light;
                    float onRing = Cover(middle - ring - far);
                    Mix(ref r, ref g, ref b, 98, 72, 44, onRing);
                    Mix(ref r, ref g, ref b, look.Red, look.Green, look.Blue, onRing * Turned(dx, dy, far, filled));
                    Mix(ref r, ref g, ref b, 255, 236, 190, Cover(digits.Distance(x + .5f, y + .5f)));
                    int at = (y * size + x) * 4;
                    pixels[at] = (byte)(b + .5f); pixels[at + 1] = (byte)(g + .5f); pixels[at + 2] = (byte)(r + .5f); pixels[at + 3] = (byte)(disc * 255f + .5f);
                }
            return pixels;
        }

        private static float Cover(float distance) => Math.Max(0f, Math.Min(1f, .5f - distance));

        private static void Mix(ref float r, ref float g, ref float b, float toR, float toG, float toB, float share)
        {
            r += (toR - r) * share; g += (toG - g) * share; b += (toB - b) * share;
        }

        // How much of this pixel the filled part of the ring covers, clockwise from the top.
        private static float Turned(float dx, float dy, float far, float filled)
        {
            if (filled <= 0f) return 0f;
            if (filled >= 1f) return 1f;
            double angle = Math.Atan2(dx, -dy);
            if (angle < 0) angle += 2 * Math.PI;
            double end = filled * 2 * Math.PI;
            // To the nearer end of the filled part, in pixels along the ring: positive inside.
            double inside = angle <= end ? Math.Min(angle, end - angle) : -Math.Min(angle - end, 2 * Math.PI - angle);
            return Cover(-(float)(inside * far));
        }

        /// <summary>One or two digits as strokes with round ends, whose edges lie on whole pixels.</summary>
        private readonly struct Digits
        {
            private readonly float[][] lines; // each: x, y, x, y, ...
            private readonly float half;

            public Digits(int size, int level)
            {
                string text = level.ToString();
                bool two = text.Length > 1;
                int width = Whole(size * (two ? .29f : .38f)), height = Whole(size * (two ? .45f : .56f)), gap = Math.Max(1, Whole(size * .05f));
                float thick = size < 20 ? 1.5f : Whole(size * (two ? .16f : .2f)) / 2f;
                half = thick / 2f;
                int all = -gap;
                foreach (char c in text) all += WidthOf(c, width, thick) + gap;
                float left = (float)Math.Floor((size - all) / 2f), top = (float)Math.Floor((size - height) / 2f);
                var found = new System.Collections.Generic.List<float[]>();
                foreach (char c in text)
                {
                    int own = WidthOf(c, width, thick);
                    Add(found, c, left + half, top + half, left + own - half, top + height - half, half);
                    left += own + gap;
                }
                lines = found.ToArray();
            }

            private static int Whole(float value) => (int)Math.Round(value);
            private static int WidthOf(char c, int width, float thick) => c == '1' ? Whole(Math.Max(thick + 1.5f, width * .55f)) : width;

            private static void Add(System.Collections.Generic.List<float[]> to, char c, float l, float t, float r, float b, float half)
            {
                float m = t + (float)Math.Round((b - t) / 2f), k = half * 1.3f, w = r - l, h = b - t;
                switch (c)
                {
                    case '0': to.Add(new[] { l + k, t, r - k, t, r, t + k, r, b - k, r - k, b, l + k, b, l, b - k, l, t + k, l + k, t }); break;
                    case '1': to.Add(new[] { l, t + h * .22f, r, t, r, b }); break;
                    case '2': to.Add(new[] { l, t + k, l + k, t, r - k, t, r, t + k, r, t + h * .36f, l, b, r, b }); break;
                    case '3': to.Add(new[] { l, t, r - k, t, r, t + k, r, m - k, r - k, m, l + w * .3f, m }); to.Add(new[] { r - k, m, r, m + k, r, b - k, r - k, b, l, b }); break;
                    case '4': { float s = r - (float)Math.Round(w * .2f), bar = t + (float)Math.Round(h * .68f); to.Add(new[] { s, b, s, t, l, bar, r, bar }); break; }
                    case '5': to.Add(new[] { r, t, l, t, l, m, r - k, m, r, m + k, r, b - k, r - k, b, l, b }); break;
                    case '6': to.Add(new[] { r, t, l + k, t, l, t + k, l, b - k, l + k, b, r - k, b, r, b - k, r, m + k, r - k, m, l, m }); break;
                    case '7': to.Add(new[] { l, t, r, t, l + w * .3f, b }); break;
                    case '8': to.Add(new[] { l + k, t, r - k, t, r, t + k, r, m - k, r - k, m, r, m + k, r, b - k, r - k, b, l + k, b, l, b - k, l, m + k, l + k, m, l, m - k, l, t + k, l + k, t }); to.Add(new[] { l + k, m, r - k, m }); break;
                    case '9': to.Add(new[] { l, b, r - k, b, r, b - k, r, t + k, r - k, t, l + k, t, l, t + k, l, m - k, l + k, m, r, m }); break;
                }
            }

            /// <summary>From this point to the edge of the nearest stroke; negative inside.</summary>
            public float Distance(float x, float y)
            {
                float best = float.MaxValue;
                foreach (var line in lines)
                    for (int i = 0; i + 3 < line.Length; i += 2)
                    {
                        float ax = line[i], ay = line[i + 1], bx = line[i + 2] - ax, by = line[i + 3] - ay, px = x - ax, py = y - ay;
                        float along = Math.Max(0f, Math.Min(1f, (px * bx + py * by) / Math.Max(1e-6f, bx * bx + by * by)));
                        px -= bx * along; py -= by * along;
                        best = Math.Min(best, px * px + py * py);
                    }
                return (float)Math.Sqrt(best) - half;
            }
        }
    }
}
