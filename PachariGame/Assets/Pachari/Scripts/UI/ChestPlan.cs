using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.UI
{
    internal enum ChestPart { Old, Window, Dim, Closed, Stage, Keyhole, KeyLight, Body, Half, HalfLid, Open, OpenLid, Light, Glow, Rays, Flash, Item, Halo, Ring, Row, Buttons }

    internal enum ChestValue { Alpha, Front, X, Y, Turn, Scale, High }

    internal enum ChestCurve { Straight, OutQuad, InQuad, OutCubic, InOutCubic, InOutSine, OutBack }

    /// <summary>
    /// When what moves while a chest opens: it shakes, its lock clicks, the lid swings open, the finds come out toward the player, the best one last,
    /// and then the window opens over it and every find flies to its line there. Only numbers, drawn by <see cref="ChestOpeningView"/>.
    /// Places are counted from the middle of the picture of a find at (272, 280) on a field of 544 × 889.
    /// </summary>
    internal sealed class ChestPlan
    {
        /// <summary>More finds than this do not fly, they only stand in the window.</summary>
        public const int MostFlying = 10;
        public const float MiddleX = 272f, MiddleY = 280f, FindSize = 160f;

        /// <summary>One place in the window: its middle on the field, and how large the picture is there.</summary>
        public readonly struct Place
        {
            public readonly float X, Y, Size;
            public Place(float x, float y, float size) => (X, Y, Size) = (x, y, size);
        }

        /// <summary>Points of light fly out of a find when it stands large.</summary>
        public readonly struct Sparks
        {
            public readonly int Find, At, Count, Rank;
            public readonly float Far;
            public Sparks(int find, int at, int count, float far, int rank) => (Find, At, Count, Far, Rank) = (find, at, count, far, rank);
        }

        private readonly struct Move
        {
            public readonly float At, Long, From, To;
            public readonly ChestCurve Curve;
            public Move(float at, float length, float from, float to, ChestCurve curve) => (At, Long, From, To, Curve) = (at, length, from, to, curve);
        }

        private readonly Dictionary<int, List<Move>> moves = new();
        private readonly List<Sparks> sparks = new();

        /// <summary>How rare each find is (WelcomeSummary.RankOf), in the order they come out: the best one last.</summary>
        public readonly int[] Ranks;
        public readonly bool Short;
        public readonly int Best;
        /// <summary>Where each find stands large in the air.</summary>
        public readonly float[] X, Y;
        /// <summary>When everything stands still.</summary>
        public int End { get; private set; }
        /// <summary>The lid begins to open, the best find stands large, the window comes.</summary>
        public int LidAt { get; private set; }
        public int BestAt { get; private set; }
        public int WindowAt { get; private set; }
        public IReadOnlyList<Sparks> AllSparks => sparks;

        /// <param name="ranks">In the order they come out, the best one last. At most <see cref="MostFlying"/>.</param>
        /// <param name="isShort">"Open another": the same, but quicker, and a common find does not stand large first.</param>
        /// <param name="places">Where the lines of the window have their pictures, the first line first. The best find has the first line.</param>
        public ChestPlan(IReadOnlyList<int> ranks, bool isShort, IReadOnlyList<Place> places)
        {
            Ranks = ranks.ToArray();
            Short = isShort;
            int n = Ranks.Length;
            Best = n > 0 ? Ranks.Max() : 0;
            X = new float[n];
            Y = new float[n];
            bool many = n > 3;

            // 1. The closed chest.
            Add(ChestPart.Window, ChestValue.Alpha, 0, 1, 0, 0);
            int a = 0;
            if (Short)
            {
                Add(ChestPart.Old, ChestValue.Alpha, 0, 90, 1, 0);
                Add(ChestPart.Old, ChestValue.Scale, 0, 90, 1, .96f, ChestCurve.InQuad);
                Add(ChestPart.Glow, ChestValue.Alpha, 0, 90, .7f, 0);
                Add(ChestPart.Dim, ChestValue.Alpha, 0, 120, .38f, 0);
                a = 90;
            }
            Add(ChestPart.Closed, ChestValue.Alpha, a, Short ? 50 : 140, 0, 1);
            Add(ChestPart.Closed, ChestValue.Scale, a, Short ? 80 : 160, .93f, 1, ChestCurve.OutBack);

            // 2. A small shake around its feet.
            if (Short) Shake(170, (45, 0, -1.5f), (45, -1.5f, 1.5f), (40, 1.5f, 0));
            else Shake(190, (60, 0, -1.3f), (70, -1.3f, 1.8f), (70, 1.8f, -1.8f), (60, -1.8f, 0));

            // 3. The lock: its plate turns a quarter, light shines out of the keyhole, the chest ducks a little.
            float k = Short ? 250 : 450, kd = Short ? 70 : 120;
            Add(ChestPart.Keyhole, ChestValue.Turn, k, kd, 0, 90, ChestCurve.OutBack);
            Add(ChestPart.KeyLight, ChestValue.Alpha, k + kd * .4f, kd * .6f, 0, 1, ChestCurve.OutQuad);
            Add(ChestPart.KeyLight, ChestValue.Scale, k + kd * .4f, kd, .4f, 1, ChestCurve.OutCubic);
            Add(ChestPart.KeyLight, ChestValue.Alpha, k + kd + 60, 120, 1, 0);
            float d = k + kd, dd = Short ? 40 : 70;
            Add(ChestPart.Body, ChestValue.High, d, dd, 1, .965f, ChestCurve.OutQuad);

            // 4. The lid: closed, half open, open. Each step grows from the hinge, and the lock turns back.
            float h = d + dd, hd = Short ? 50 : 80, o = h + hd;
            LidAt = (int)h;
            Add(ChestPart.Keyhole, ChestValue.Turn, h, Short ? 130 : 240, 90, 0, ChestCurve.InOutCubic);
            Add(ChestPart.Half, ChestValue.Alpha, h, 1, 0, 1);
            Add(ChestPart.HalfLid, ChestValue.High, h, hd, .62f, 1.06f, ChestCurve.OutQuad);
            Add(ChestPart.Body, ChestValue.High, h, hd, .965f, 1.012f, ChestCurve.OutQuad);
            Add(ChestPart.Open, ChestValue.Alpha, o, 1, 0, 1);
            Add(ChestPart.Body, ChestValue.High, o, 120, 1.012f, 1, ChestCurve.InOutSine);
            if (Short)
            {
                Add(ChestPart.OpenLid, ChestValue.High, o, 70, .72f, 1.04f, ChestCurve.OutQuad);
                Add(ChestPart.OpenLid, ChestValue.High, o + 70, 80, 1.04f, 1, ChestCurve.InOutSine);
            }
            else
            {
                Add(ChestPart.OpenLid, ChestValue.High, o, 120, .7f, 1.055f, ChestCurve.OutQuad);
                Add(ChestPart.OpenLid, ChestValue.High, o + 120, 90, 1.055f, .985f, ChestCurve.InOutSine);
                Add(ChestPart.OpenLid, ChestValue.High, o + 210, 80, .985f, 1, ChestCurve.InOutSine);
            }

            // 5. The light grows.
            float ld = Short ? 180 : 320;
            Add(ChestPart.Light, ChestValue.Alpha, h, ld, .5f, 1, ChestCurve.OutCubic);
            Add(ChestPart.Glow, ChestValue.Alpha, h, ld, 0, By(Best, .6f, .68f, .8f, 1f), ChestCurve.OutCubic);
            Add(ChestPart.Glow, ChestValue.Scale, h, ld, .5f, By(Best, .92f, 1f, 1.08f, 1.25f), ChestCurve.OutCubic);

            // 6. The finds. Up to three stand side by side, more of them in an arch around the best one.
            float gap = many ? Math.Min(Short ? 30 : 60, (Short ? 200f : 320f) / (n - 1)) : Short ? 50 : 120;
            float s0 = o + (Short ? 50 : 120), rise = Short ? n > 8 ? 210 : 190 : many ? 270 : 300, come = Short ? 170 : many ? 220 : 260, last = o;
            var size = new float[n];
            var landed = new float[n];
            for (int i = 0; i < n; i++)
            {
                int r = Ranks[i];
                float large = By(r, .92f, 1f, 1.14f, 1.36f);
                size[i] = i == n - 1 ? large * (many ? .95f : 1f) : (many ? n > 8 ? .5f : .56f : .92f) * By(r, 1f, 1.08f, 1.16f, 1.24f);
                if (!many)
                {
                    X[i] = n == 1 ? 0 : n == 2 ? i == 0 ? -112 : 112 : i == 0 ? -162 : i == 1 ? 162 : 0;
                    Y[i] = n == 3 ? i == 2 ? 16 : 140 : 70;
                }
                else if (i == n - 1) (X[i], Y[i]) = (0, 76);
                else
                {
                    // From both ends of the arch to its top.
                    int around = n - 1, slot = i % 2 == 1 ? around - 1 - i / 2 : i / 2;
                    double angle = (-106 + 212.0 * slot / (around - 1)) * Math.PI / 180;
                    (X[i], Y[i]) = ((float)Math.Sin(angle) * 198f, 106f - (float)Math.Cos(angle) * 184f);
                }

                float at = s0 + i * gap, x = X[i], y = Y[i], up = r < 2 ? rise : rise + 30, side = x < 0 ? -1 : 1;
                Add(ChestPart.Item, i, ChestValue.Alpha, at, 50, 0, 1);
                Add(ChestPart.Item, i, ChestValue.X, at, up, x * .22f, x * .62f, ChestCurve.OutQuad);
                Add(ChestPart.Item, i, ChestValue.Y, at, up, 470, y + 44, ChestCurve.OutCubic);
                Add(ChestPart.Item, i, ChestValue.Scale, at, up, size[i] * .28f, size[i] * .6f, ChestCurve.OutCubic);
                Add(ChestPart.Item, i, ChestValue.Turn, at, up, 24 * side, 5 * side, ChestCurve.OutCubic);
                float e = at + up;
                Add(ChestPart.Item, i, ChestValue.Front, e, 1, 0, 1);
                if (!Skips(i))
                {
                    float c = r < 2 ? come : come + 50;
                    Add(ChestPart.Item, i, ChestValue.X, e, c, x * .62f, x, ChestCurve.OutCubic);
                    Add(ChestPart.Item, i, ChestValue.Y, e, c, y + 44, y, ChestCurve.OutCubic);
                    Add(ChestPart.Item, i, ChestValue.Scale, e, c, size[i] * .6f, size[i], ChestCurve.OutBack);
                    Add(ChestPart.Item, i, ChestValue.Turn, e, c, 5 * side, 0, ChestCurve.OutCubic);
                    if (r > 0) Shine(i, r, e, c, size[i] / large);
                    e += c;
                }
                landed[i] = e;
                last = Math.Max(last, e);
            }
            if (BestAt == 0) BestAt = (int)last;

            // 7. A moment of rest, then the window opens over the chest.
            float rest = Short ? By(Best, -90, 0, 130, 260) : many ? By(Best, 60, 90, 180, 260) : By(Best, 90, 130, 200, 320);
            float w = last + rest, wd = Short ? 130 : many ? 200 : 220;
            WindowAt = (int)w;
            Add(ChestPart.Window, ChestValue.Alpha, w, wd * .45f, 0, 1);
            Add(ChestPart.Window, ChestValue.Scale, w, wd, Short ? .92f : .8f, 1, ChestCurve.OutBack);
            Add(ChestPart.Window, ChestValue.Y, w, wd, Short ? 14 : 46, 0, ChestCurve.OutCubic);
            Add(ChestPart.Dim, ChestValue.Alpha, w, wd, 0, .38f);
            if (Best == 3) Add(ChestPart.Rays, ChestValue.Alpha, w, wd, .9f, .35f);

            // 8. Every find flies to its line, then the words of the line come.
            float end = w + wd, l0 = w + (Short ? 50 : 80), each = many ? 18 : Short ? 30 : 55, fly = Short ? 150 : many ? 200 : 240;
            for (int row = 0; row < n; row++)
            {
                int i = FindOf(row), r = Ranks[i];
                float at = Math.Max(l0 + row * each, landed[i]);
                bool skip = Skips(i);
                float now = skip ? size[i] * .6f : size[i], x = skip ? X[i] * .62f : X[i], y = skip ? Y[i] + 44 : Y[i];
                var place = places != null && row < places.Count ? places[row] : new Place(MiddleX, MiddleY, 60);
                Add(ChestPart.Item, i, ChestValue.X, at, fly, x, place.X - MiddleX, ChestCurve.InOutCubic);
                Add(ChestPart.Item, i, ChestValue.Y, at, fly, y, place.Y - MiddleY, ChestCurve.InOutCubic);
                Add(ChestPart.Item, i, ChestValue.Scale, at, fly, now, place.Size / FindSize, ChestCurve.InOutCubic);
                Add(ChestPart.Item, i, ChestValue.Alpha, at + fly, 1, 1, 0); // from here on the picture of the line is seen
                if (r > 0 && !skip)
                {
                    Add(ChestPart.Halo, i, ChestValue.Alpha, at, fly, r < 2 ? .8f : 1, .5f, ChestCurve.OutQuad);
                    Add(ChestPart.Halo, i, ChestValue.Scale, at, fly, By(r, 0, .72f, 1, 1.25f) * size[i] / By(r, .92f, 1f, 1.14f, 1.36f), place.Size / FindSize * By(r, 0, .75f, .85f, .9f), ChestCurve.InOutCubic);
                    Add(ChestPart.Halo, i, ChestValue.Alpha, at + fly, 1, .5f, 0);
                }
                Add(ChestPart.Row, row, ChestValue.Front, at + fly, 1, 0, 1);
                Add(ChestPart.Row, row, ChestValue.Alpha, at + fly - 50, 110, 0, 1);
                Add(ChestPart.Row, row, ChestValue.X, at + fly - 50, 140, 14, 0, ChestCurve.OutCubic);
                end = Math.Max(end, at + fly + 90);
            }
            Add(ChestPart.Buttons, ChestValue.Alpha, end - 90, 120, 0, 1);
            End = (int)Math.Round(end + 30);
        }

        /// <summary>Which find stands in this line of the window: the best one came last.</summary>
        public int FindOf(int row) => Ranks.Length - 1 - row;

        // In a hurry a common or uncommon find goes straight to its line.
        private bool Skips(int find) => Short && Ranks[find] < 2;

        // The light, the ring and the sparks of an uncommon, a rare and a legendary find. Smaller ones have less of it.
        private void Shine(int i, int r, float e, float c, float z)
        {
            float q = e + c * .45f, less = z < .8f ? .6f : 1f;
            if (i == Ranks.Length - 1) BestAt = (int)q;
            Add(ChestPart.Halo, i, ChestValue.Alpha, e - 60, c, 0, r < 2 ? .8f : 1, ChestCurve.OutQuad);
            Add(ChestPart.Halo, i, ChestValue.Scale, e - 60, c, .4f * z, By(r, 0, .72f, 1, 1.25f) * z, ChestCurve.OutCubic);
            sparks.Add(new Sparks(i, (int)q, (int)Math.Round(By(r, 0, 8, 16, 34) * (Short ? .75f : 1f) * less), By(r, 0, 130, 220, 330) * less, r));
            if (r > 1)
            {
                Add(ChestPart.Ring, i, ChestValue.Alpha, q, 340, .95f, 0, ChestCurve.InQuad);
                Add(ChestPart.Ring, i, ChestValue.Scale, q, 340, .45f * z, (r == 2 ? 1.5f : 2.3f) * z, ChestCurve.OutCubic);
            }
            if (r < 3 || i != Ranks.Length - 1) return;
            Add(ChestPart.Flash, ChestValue.Alpha, q, 70, 0, .55f, ChestCurve.OutQuad);
            Add(ChestPart.Flash, ChestValue.Alpha, q + 70, 360, .55f, 0, ChestCurve.OutQuad);
            Add(ChestPart.Rays, ChestValue.Alpha, e - 120, 260, 0, .9f, ChestCurve.OutQuad);
            Add(ChestPart.Rays, ChestValue.Scale, e - 120, 420, .35f, 1, ChestCurve.OutCubic);
            Shake(q, (40, 0, -1), (50, -1, .8f), (50, .8f, -.4f), (50, -.4f, 0));
        }

        private void Shake(float at, params (float length, float from, float to)[] swings)
        {
            foreach (var (length, from, to) in swings)
            {
                Add(ChestPart.Stage, ChestValue.Turn, at, length, from, to, ChestCurve.InOutSine);
                at += length;
            }
        }

        private static float By(int rank, float common, float uncommon, float rare, float legendary) => rank switch { 0 => common, 1 => uncommon, 2 => rare, _ => legendary };

        // ---- Reading it ----

        private static int Key(ChestPart part, int index, ChestValue value) => ((int)part * 1000 + index) * 10 + (int)value;

        private void Add(ChestPart part, ChestValue value, float at, float length, float from, float to, ChestCurve curve = ChestCurve.Straight) => Add(part, 0, value, at, length, from, to, curve);

        private void Add(ChestPart part, int index, ChestValue value, float at, float length, float from, float to, ChestCurve curve = ChestCurve.Straight)
        {
            int key = Key(part, index, value);
            if (!moves.TryGetValue(key, out var list)) moves[key] = list = new List<Move>();
            int place = list.Count;
            while (place > 0 && list[place - 1].At > at) place--;
            list.Insert(place, new Move(at, length, from, to, curve));
        }

        public float Read(ChestPart part, ChestValue value, float time) => Read(part, 0, value, time);

        /// <summary>What it is at this moment. What never moves is not to be seen, and stands straight in its own size.</summary>
        public float Read(ChestPart part, int index, ChestValue value, float time)
        {
            if (!moves.TryGetValue(Key(part, index, value), out var list)) return value is ChestValue.Scale or ChestValue.High ? 1f : 0f;
            var move = list[0];
            for (int i = 1; i < list.Count && list[i].At <= time; i++) move = list[i];
            if (time <= move.At) return move.From;
            return time >= move.At + move.Long ? move.To : move.From + (move.To - move.From) * Bend((time - move.At) / move.Long, move.Curve);
        }

        private static float Bend(float x, ChestCurve curve)
        {
            float left = 1f - x;
            switch (curve)
            {
                case ChestCurve.OutQuad: return 1f - left * left;
                case ChestCurve.InQuad: return x * x;
                case ChestCurve.OutCubic: return 1f - left * left * left;
                case ChestCurve.InOutCubic: return x < .5f ? 4f * x * x * x : 1f - 4f * left * left * left;
                case ChestCurve.InOutSine: return (1f - (float)Math.Cos(Math.PI * x)) / 2f;
                case ChestCurve.OutBack: return 1f - 2.70158f * left * left * left + 1.70158f * left * left;
                default: return x;
            }
        }
    }
}
