using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Looks behind everything that swings or bends in the pictures of LivingScenes: each thing is put at its farthest left, in the middle and at its
    /// farthest right, and what it uncovers must look like its surroundings. The rows of all pictures here go from the top down.
    /// </summary>
    public static class SceneGapCheck
    {
        public readonly struct Fault
        {
            public readonly int Piece, X, Y, Size; public readonly string What;
            public Fault(int piece, int x, int y, int size, string what) { Piece = piece; X = x; Y = y; Size = size; What = what; }
            public override string ToString() => $"piece {Piece} at {X}, {Y}: {What} ({Size})";
        }

        /// <summary>A small group of pixels of one colour that touches nothing like it, and the colours beside it, from dark to bright.</summary>
        public readonly struct Crumb
        {
            public readonly int Piece; public readonly List<int> Pixels; public readonly List<Color32> Beside; public readonly float Contrast;
            public Crumb(int piece, List<int> pixels, List<Color32> beside, float contrast) { Piece = piece; Pixels = pixels; Beside = beside; Contrast = contrast; }
        }

        public const int Alike = 14;
        private const int Clear = 26;
        /// <summary>Farthest left, halfway, in the middle, halfway, farthest right.</summary>
        public static readonly float[] Ways = { -1f, -.5f, 0f, .5f, 1f };

        public static int Apart(Color32 a, Color32 b) => Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));

        public static List<Fault> Look(LivingScene scene, Color32[] picture, Color32[] behind, int w, bool soft)
        {
            var faults = new List<Fault>();
            for (int number = 1; number <= scene.Pieces.Length; number++)
            {
                int all = 0, rim = 0, wall = 0, at = 0;
                for (int i = 0; i < behind.Length; i++)
                {
                    if (behind[i].a / 8 != number) continue;
                    all++;
                    if (!Beside(i, w, behind.Length, n => behind[n].a / 8 is 0 or 31)) continue;
                    rim++;
                    if (Apart(picture[i], behind[i]) <= Alike && Math.Max(picture[i].r, Math.Max(picture[i].g, picture[i].b)) > 60) { wall++; at = i; }
                }
                if (all == 0) faults.Add(new Fault(number, 0, 0, 0, "has no pixels"));
                else if (wall * 5 > rim) faults.Add(new Fault(number, at % w, at / w, wall, "the wall travels along at its rim"));
            }
            foreach (float way in Ways)
                foreach (var crumb in Crumbs(scene, picture, behind, w, way))
                {
                    if (crumb.Pixels.Count < 3 && crumb.Pixels.All(i => behind[i].a == 0)) continue; // painted like that, and nothing moved it
                    var fault = new Fault(crumb.Piece, crumb.Pixels[0] % w, crumb.Pixels[0] / w, crumb.Pixels.Count, "a crumb where it was");
                    if (!faults.Any(f => f.Piece == fault.Piece && Math.Abs(f.X - fault.X) + Math.Abs(f.Y - fault.Y) < 6)) faults.Add(fault);
                }
            faults.AddRange(Loose(scene, picture, behind, w));
            faults.AddRange(Changed(scene, picture, behind, w));
            if (soft) faults.AddRange(Thin(scene, picture, behind, w));
            else if (!scene.HasHoles)
                foreach (var thread in Threads(scene, picture, behind, w))
                {
                    int at = thread.Pixels[thread.Pixels.Count / 2].at;
                    if (!faults.Any(f => f.Piece == thread.Piece && Math.Abs(f.X - at % w) + Math.Abs(f.Y - at / w) < 10)) faults.Add(new Fault(thread.Piece, at % w, at / w, thread.Length, thread.IsDark ? "a thin dark line" : "a thin bright line"));
                }
            return faults;
        }

        /// <summary>
        /// Lines that begin or end somewhere in the filled place or exactly at its edge: boards that break off, stripes that hang in the air. A line of
        /// the wall may do that too, so what counts is that the fill has clearly more loose ends than the wall around it has on the same area.
        /// </summary>
        public static List<Fault> Loose(LivingScene scene, Color32[] picture, Color32[] behind, int w)
        {
            var faults = new List<Fault>();
            int h = picture.Length / w, cell = Mathf.Max(1, Mathf.RoundToInt(scene.Cell)), least = 3 * cell, many = scene.Pieces.Length;
            var wall = new Color32[picture.Length];
            var thing = new int[picture.Length]; // which thing the filled place belongs to, 0: painted wall
            for (int i = 0; i < wall.Length; i++) { thing[i] = behind[i].a / 8; wall[i] = thing[i] == 0 ? picture[i] : behind[i]; }
            var boxes = new RectInt[many + 1];
            var area = new int[many + 1];
            for (int n = 1; n <= many; n++)
            {
                int left = w, right = -1, top = h, bottom = -1;
                for (int i = 0; i < thing.Length; i++) if (thing[i] == n) { area[n]++; left = Math.Min(left, i % w); right = Math.Max(right, i % w); top = Math.Min(top, i / w); bottom = Math.Max(bottom, i / w); }
                if (right >= 0) boxes[n] = new RectInt(Math.Max(0, left - 8 * cell), Math.Max(0, top - 8 * cell), 0, 0) { xMax = Math.Min(w, right + 8 * cell), yMax = Math.Min(h, bottom + 8 * cell) };
            }
            var ends = new List<(int x, int y, float strength)>();
            foreach (bool down in new[] { true, false })
                for (int a = 1; a < (down ? w : h); a++)
                {
                    int run = 0; float strong = 0f;
                    for (int b = 0; b <= (down ? h : w); b++)
                    {
                        float step = b == (down ? h : w) ? 0f : Step(a, b, down);
                        if (step > 18f) { run++; strong += step; continue; }
                        // A long straight line that stops at once, with nothing beside it that takes it further.
                        if (run >= least)
                            foreach (int end in new[] { b - run, b - 1 })
                            {
                                int beyond = end == b - 1 ? 1 : -1;
                                bool goesOn = false;
                                for (int side = -cell - 1; side <= cell + 1 && !goesOn; side++)
                                {
                                    float most = 0f;
                                    for (int k = 1; k <= cell; k++) if (a + side > 0 && a + side < (down ? w : h) && end + beyond * k >= 0 && end + beyond * k < (down ? h : w)) most += Step(a + side, end + beyond * k, down) / cell;
                                    goesOn = most > 9f;
                                }
                                if (!goesOn) ends.Add(down ? (a, end, strong / run) : (end, a, strong / run));
                            }
                        (run, strong) = (0, 0f);
                    }
                }
            for (int n = 1; n <= many; n++)
            {
                if (area[n] == 0) continue;
                var mine = ends.Where(e => thing[e.y * w + e.x] == n).ToList();
                int outside = 0;
                for (int y = boxes[n].yMin; y < boxes[n].yMax; y++) for (int x = boxes[n].xMin; x < boxes[n].xMax; x++) if (thing[y * w + x] == 0) outside++;
                float natural = ends.Count(e => thing[e.y * w + e.x] == 0 && boxes[n].Contains(new Vector2Int(e.x, e.y))) * area[n] / (float)Math.Max(1, outside);
                if (mine.Count > 2f + 1.5f * natural) faults.Add(new Fault(n, mine[0].x, mine[0].y, mine.Count, "lines that begin or end behind it, more than the wall has"));
            }
            return faults;

            float Step(int a, int b, bool down) => down ? Apart(wall[b * w + a], wall[b * w + a - 1]) : Apart(wall[a * w + b], wall[(a - 1) * w + b]);
        }

        /// <summary>
        /// While everything hangs still it has to look like the painting. What the fill changed beside a thing (a chain that lost a link, a post that lost
        /// its edge) is a fault; only the soft dark rim of the thing itself may be gone.
        /// </summary>
        public static List<Fault> Changed(LivingScene scene, Color32[] picture, Color32[] behind, int w)
        {
            var faults = new List<Fault>();
            int high = picture.Length / w, most = Mathf.Max(18, Mathf.RoundToInt(scene.Cell * scene.Cell));
            var seen = new bool[picture.Length];
            var around = new int[4];
            for (int start = 0; start < picture.Length; start++)
            {
                if (seen[start] || !Lost(picture[start], behind[start])) continue;
                var group = new List<int> { start };
                seen[start] = true;
                for (int k = 0; k < group.Count; k++)
                    for (int b = Around(group[k], w, high, around) - 1; b >= 0; b--)
                        if (!seen[around[b]] && Lost(picture[around[b]], behind[around[b]])) { seen[around[b]] = true; group.Add(around[b]); }
                if (group.Count >= most) faults.Add(new Fault(0, start % w, start / w, group.Count, "not as it is painted, although nothing moved"));
            }
            return faults;
        }

        /// <summary>A bright place beside a thing that was filled over. The thin dark outline that is left around a thing is meant to go.</summary>
        public static bool Lost(Color32 painted, Color32 behind) => behind.a / 8 == 31 && Apart(painted, behind) > 40 && Math.Max(painted.r, Math.Max(painted.g, painted.b)) > 80;

        /// <summary>What stands out in the places that the things uncover when each is "way" (-1 to 1) of its farthest swing aside.</summary>
        public static List<Crumb> Crumbs(LivingScene scene, Color32[] picture, Color32[] behind, int w, float way, ICollection<int> only = null)
        {
            int h = picture.Length / w, many = scene.Pieces.Length;
            int[] left = Enumerable.Repeat(w, many + 1).ToArray(), right = Enumerable.Repeat(-1, many + 1).ToArray(), top = Enumerable.Repeat(h, many + 1).ToArray(), bottom = Enumerable.Repeat(-1, many + 1).ToArray();
            for (int i = 0; i < behind.Length; i++)
            {
                int n = behind[i].a / 8, x = i % w, y = i / w;
                if (n == 0 || n > many) continue;
                if (x < left[n]) left[n] = x;
                if (x > right[n]) right[n] = x;
                if (y < top[n]) top[n] = y;
                if (y > bottom[n]) bottom[n] = y;
            }
            var crumbs = new List<Crumb>();
            for (int n = 1; n <= many; n++)
            {
                if (right[n] < 0 || only != null && !only.Contains(n)) continue;
                int x0 = Math.Max(left[n] - 60, 0), y0 = Math.Max(top[n] - 40, 0);
                crumbs.AddRange(At(scene, n, way, picture, behind, w, x0, y0, Math.Min(right[n] + 60, w - 1) - x0 + 1, Math.Min(bottom[n] + 40, h - 1) - y0 + 1));
            }
            return crumbs;
        }

        // Which place of the painting is seen here: the same way back as in the shader.
        private static Vector2 From(ScenePiece piece, float by, float sin, float cos, int x, int y)
        {
            var far = new Vector2(x, y) - piece.Root;
            if (piece.Turns) return piece.Root + new Vector2(cos * far.x + sin * far.y, cos * far.y - sin * far.x);
            float along = Vector2.Dot(far, piece.Axis);
            return along < 0f ? piece.Root + far : piece.Root + far - new Vector2(-piece.Axis.y, piece.Axis.x) * (by * Mathf.Pow(Mathf.Clamp01(along / piece.Length), piece.Power));
        }

        /// <summary>
        /// Thin lines in the uncovered place of a softly painted picture: one or two pixels wide, darker or brighter than what lies on both sides, and at
        /// least five long. Soft grass and stones have none there. (In a picture of hard pixels a thin line is a normal thing: Loose looks at those.)
        /// </summary>
        public static List<Fault> Thin(LivingScene scene, Color32[] picture, Color32[] behind, int w)
        {
            var faults = new List<Fault>();
            int h = picture.Length / w, many = scene.Pieces.Length;
            Color32 Wall(int i) => behind[i].a == 0 ? picture[i] : behind[i];
            var boxes = new (int left, int top, int right, int bottom)[many + 1];
            for (int n = 0; n <= many; n++) boxes[n] = (w, h, -1, -1);
            for (int i = 0; i < behind.Length; i++)
                if (behind[i].a / 8 is var n && n > 0 && n <= many) boxes[n] = (Math.Min(boxes[n].left, i % w), Math.Min(boxes[n].top, i / w), Math.Max(boxes[n].right, i % w), Math.Max(boxes[n].bottom, i / w));
            foreach (var (x1, y1) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) }) // straight across the line
                for (int n = 1; n <= many; n++)
                {
                    var piece = scene.Pieces[n - 1];
                    var seen = new HashSet<int>();
                    foreach (float way in new[] { -1f, 1f })
                    {
                        float by = way * piece.By * (piece.Turns ? 1f : 1.15f), sin = Mathf.Sin(by * Mathf.Deg2Rad), cos = Mathf.Cos(by * Mathf.Deg2Rad);
                        for (int y = Math.Max(3, boxes[n].top - 3); y <= Math.Min(h - 4, boxes[n].bottom + 3); y++)
                            for (int x = Math.Max(3, boxes[n].left - 3); x <= Math.Min(w - 4, boxes[n].right + 3); x++)
                            {
                                int i = y * w + x;
                                if (behind[i].a == 0 || Apart(behind[i], picture[i]) == 0) continue; // painted like that
                                var from = From(piece, by, sin, cos, x, y);
                                int at = Mathf.RoundToInt(from.y) * w + Mathf.RoundToInt(from.x);
                                if (at < 0 || at >= behind.Length || behind[at].a / 8 != n) seen.Add(i);
                            }
                    }
                    foreach (int sign in new[] { -1, 1 })
                    {
                        var line = new HashSet<int>(seen.Where(i => Stands(i, y1 * w + x1) * sign > 0));
                        while (line.Count > 0)
                        {
                            var group = new List<int> { line.First() };
                            line.Remove(group[0]);
                            for (int k = 0; k < group.Count; k++)
                                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (line.Remove(group[k] + dy * w + dx)) group.Add(group[k] + dy * w + dx);
                            int length = Math.Max(group.Max(i => i % w) - group.Min(i => i % w), group.Max(i => i / w) - group.Min(i => i / w)) + 1;
                            int from = group[0];
                            // The edges of the beam it hangs on go on behind its ring: they belong there.
                            if (group.All(i => (new Vector2(i % w, i / w) - piece.Root).magnitude < 12f)) continue;
                            if (length >= 5 && !faults.Any(f => f.Piece == n && Math.Abs(f.X - from % w) + Math.Abs(f.Y - from / w) < 10)) faults.Add(new Fault(n, from % w, from / w, length, sign < 0 ? "a thin dark line" : "a thin bright line"));
                        }
                    }
                }
            return faults;

            // How much this pixel stands out against both sides; 0 if it does not.
            int Stands(int i, int step)
            {
                int Light(Color32 c) => (c.r + c.g + c.b) / 3;
                int here = Light(Wall(i)), most = 0;
                foreach (var (a, b) in new[] { (1, 1), (2, 1), (1, 2) })
                {
                    int one = here - Light(Wall(i - a * step)), other = here - Light(Wall(i + b * step));
                    if (Math.Sign(one) == Math.Sign(other) && Math.Min(Math.Abs(one), Math.Abs(other)) > Math.Abs(most)) most = Math.Sign(one) * Math.Min(Math.Abs(one), Math.Abs(other));
                }
                return Math.Abs(most) >= 9 ? most : 0;
            }
        }

        /// <summary>A thin line in a place that a thing uncovers, and what lies on both sides of each of its pixels.</summary>
        public readonly struct Thread
        {
            public readonly int Piece, Length, Contrast; public readonly bool IsDark; public readonly List<(int at, Color32 one, Color32 other)> Pixels;
            public Thread(int piece, int length, int contrast, bool dark, List<(int, Color32, Color32)> pixels) { Piece = piece; Length = length; Contrast = contrast; IsDark = dark; Pixels = pixels; }
        }

        /// <summary>
        /// Thin lines in the uncovered place of a picture painted in hard pixels: one or two painted pixels wide, three or more long, darker or brighter than
        /// what lies on both sides. A bit of outline that stays behind in the sky looks like that. It does not count when it goes on outside (a line of the
        /// painting), or when the painting is full of such lines just there (leaves, stones, boards).
        /// </summary>
        public static List<Thread> Threads(LivingScene scene, Color32[] picture, Color32[] behind, int w, ICollection<int> only = null)
        {
            var found = new List<Thread>();
            int h = picture.Length / w, cell = Mathf.Max(1, Mathf.RoundToInt(scene.Cell)), least = Math.Max(5, 3 * cell), reach = 2 * cell + 1;
            var pairs = new HashSet<(int a, int b)>();
            foreach (int wide in new[] { 1, 2, cell, 2 * cell }) foreach (int a in new[] { 1, (wide + 1) / 2, wide / 2 + 1, wide }) pairs.Add((a, wide + 1 - a));
            var boxes = Boxes(scene, behind, w);
            for (int n = 1; n < boxes.Length; n++)
            {
                if (boxes[n].width == 0 || only != null && !only.Contains(n)) continue;
                int margin = 40, left = Math.Max(0, boxes[n].xMin - margin), top = Math.Max(0, boxes[n].yMin - margin), wide = Math.Min(w, boxes[n].xMax + margin) - left, high = Math.Min(h, boxes[n].yMax + margin) - top;
                foreach (float way in Ways)
                {
                    var view = View.Of(scene, n, way, picture, behind, w, left, top, wide, high);
                    var stands = new int[wide * high];
                    foreach (int step in new[] { 1, wide, wide + 1, wide - 1 }) // straight across the line
                        for (int y = reach; y < high - reach; y++)
                            for (int x = reach; x < wide - reach; x++)
                            {
                                int i = y * wide + x;
                                if (view.Covered[i] || view.Other[i]) continue;
                                foreach (var (a, b) in pairs)
                                {
                                    int p = i - a * step, q = i + b * step;
                                    if (view.Covered[p] || view.Covered[q] || view.Other[p] || view.Other[q]) continue; // the gap between two things is no line
                                    int one = Light(view.Shown[i]) - Light(view.Shown[p]), other = Light(view.Shown[i]) - Light(view.Shown[q]);
                                    if (Math.Sign(one) == Math.Sign(other) && Math.Min(Math.Abs(one), Math.Abs(other)) > Math.Abs(stands[i])) stands[i] = Math.Sign(one) * Math.Min(Math.Abs(one), Math.Abs(other));
                                }
                            }
                    var seen = new bool[stands.Length];
                    var mine = new List<(List<int> group, int length, int contrast)>();
                    var usual = new List<(int x, int y, int contrast)>();
                    for (int start = 0; start < stands.Length; start++)
                    {
                        if (seen[start] || Math.Abs(stands[start]) < Slight) continue;
                        var group = new List<int> { start };
                        seen[start] = true;
                        int x0 = wide, x1 = 0, y0 = high, y1 = 0, outside = 0, sum = 0;
                        for (int k = 0; k < group.Count; k++)
                        {
                            int i = group[k], x = i % wide, y = i / wide;
                            (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
                            if (!view.Near[i]) outside++;
                            sum += Math.Abs(stands[i]);
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                    if (x + dx >= 0 && x + dx < wide && y + dy >= 0 && y + dy < high && (y + dy) * wide + x + dx is var next && !seen[next] && Math.Abs(stands[next]) >= Slight && Math.Sign(stands[next]) == Math.Sign(stands[start])) { seen[next] = true; group.Add(next); }
                        }
                        int length = Math.Max(x1 - x0, y1 - y0) + 1;
                        if (outside > 2) foreach (int i in group) if (!view.Near[i]) usual.Add((i % wide, i / wide, Math.Abs(stands[i])));
                        if (outside <= 2 && length >= least) mine.Add((group, length, sum / group.Count));
                    }
                    foreach (var (group, length, contrast) in mine)
                    {
                        // How much of the painting around it is lines like this one?
                        int round = 8 * cell + 8, gx = group[group.Count / 2] % wide, gy = group[group.Count / 2] / wide, open = 0;
                        for (int y = Math.Max(0, gy - round); y <= Math.Min(high - 1, gy + round); y++) for (int x = Math.Max(0, gx - round); x <= Math.Min(wide - 1, gx + round); x++) if (y * wide + x is var i && !view.Near[i] && !view.Covered[i]) open++;
                        int alike = usual.Count(u => Math.Abs(u.x - gx) <= round && Math.Abs(u.y - gy) <= round && u.contrast * 3 >= contrast * 2);
                        if (alike > open * .05f) continue;
                        bool dark = stands[group[0]] < 0;
                        var pixels = new List<(int, Color32, Color32)>();
                        foreach (int i in group)
                        {
                            // The nearest place on each side that is not a part of the line itself.
                            Color32 one = view.Shown[i], other = one;
                            int best = 0;
                            foreach (int step in new[] { 1, wide, wide + 1, wide - 1 })
                                foreach (var (a, b) in pairs)
                                {
                                    int p = i - a * step, q = i + b * step;
                                    if (p < 0 || q < 0 || p >= stands.Length || q >= stands.Length || view.Covered[p] || view.Covered[q] || view.Other[p] || view.Other[q]) continue;
                                    int here = Math.Min(Math.Abs(Light(view.Shown[i]) - Light(view.Shown[p])), Math.Abs(Light(view.Shown[i]) - Light(view.Shown[q])));
                                    if (here > best) (best, one, other) = (here, view.Shown[p], view.Shown[q]);
                                }
                            pixels.Add(((top + i / wide) * w + left + i % wide, one, other));
                        }
                        found.Add(new Thread(n, length, contrast, dark, pixels));
                    }
                }
            }
            return found;
        }

        private const int Slight = 12;
        private static int Light(Color32 c) => (c.r + c.g + c.b) / 3;

        private static RectInt[] Boxes(LivingScene scene, Color32[] behind, int w)
        {
            var boxes = new RectInt[scene.Pieces.Length + 1];
            for (int i = 0; i < behind.Length; i++)
            {
                int n = behind[i].a / 8, x = i % w, y = i / w;
                if (n == 0 || n >= boxes.Length) continue;
                if (boxes[n].width == 0) { boxes[n] = new RectInt(x, y, 1, 1); continue; }
                if (x < boxes[n].xMin) boxes[n].xMin = x;
                if (x >= boxes[n].xMax) boxes[n].xMax = x + 1;
                if (y >= boxes[n].yMax) boxes[n].yMax = y + 1;
            }
            return boxes;
        }

        // A part of the picture with one thing swung aside.
        private sealed class View
        {
            public Color32[] Shown;
            /// <summary>The thing itself is there; the uncovered place and the pixels beside it; another thing.</summary>
            public bool[] Covered, Near, Other;

            public static View Of(LivingScene scene, int number, float way, Color32[] picture, Color32[] behind, int w, int left, int top, int wide, int high)
            {
                var piece = scene.Pieces[number - 1];
                float by = way * piece.By * (piece.Turns ? 1f : 1.15f);
                const int most = 3; // so far beside it lies what may be left of its outline
                var view = new View { Shown = new Color32[wide * high], Covered = new bool[wide * high], Near = new bool[wide * high], Other = new bool[wide * high] };
                float sin = Mathf.Sin(by * Mathf.Deg2Rad), cos = Mathf.Cos(by * Mathf.Deg2Rad);
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        int i = (top + y) * w + left + x, here = y * wide + x, whose = behind[i].a / 8;
                        var from = From(piece, by, sin, cos, left + x, top + y);
                        int fx = Mathf.RoundToInt(from.x), fy = Mathf.RoundToInt(from.y);
                        view.Other[here] = whose != 0 && whose != 31 && whose != number;
                        view.Covered[here] = fx >= 0 && fx < w && fy >= 0 && fy * w + fx < picture.Length && behind[fy * w + fx].a / 8 == number;
                        view.Shown[here] = view.Covered[here] ? picture[fy * w + fx] : whose == number || whose == 31 ? behind[i] : picture[i];
                        if (whose == 31) view.Near[here] = true;
                        if (whose == number)
                            for (int dy = Math.Max(-most, -y); dy <= Math.Min(most, high - 1 - y); dy++)
                                for (int dx = Math.Max(-most, -x); dx <= Math.Min(most, wide - 1 - x); dx++) view.Near[(y + dy) * wide + x + dx] = true;
                    }
                // A hook or a rod that the recipe keeps as it is painted (the painter copies it) is on purpose.
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        int i = (top + y) * w + left + x;
                        if (behind[i].a / 8 == 31 && Apart(picture[i], behind[i]) == 0) view.Near[y * wide + x] = false;
                    }
                return view;
            }
        }

        private static IEnumerable<Crumb> At(LivingScene scene, int number, float way, Color32[] picture, Color32[] behind, int w, int left, int top, int wide, int high)
        {
            float cell = Math.Max(scene.Cell, 1f);
            var view = View.Of(scene, number, way, picture, behind, w, left, top, wide, high);
            var (shown, covered, near, other) = (view.Shown, view.Covered, view.Near, view.Other);

            // Groups of pixels of one colour. One that lies only in the uncovered place and touches nothing of its colour outside of it is a crumb,
            // if it stands out more than such groups do in the picture around it (many pictures are dithered).
            var group = new int[shown.Length];
            var crumbs = new List<(List<int> pixels, List<Color32> beside, float contrast)>();
            var usual = new List<float>();
            var queue = new List<int>();
            var around = new int[4];
            int count = 0;
            for (int start = 0; start < shown.Length; start++)
            {
                if (group[start] != 0 || covered[start]) continue;
                queue.Clear();
                queue.Add(start);
                group[start] = ++count;
                bool allNear = true, noneNear = true, edge = false; // "edge": goes on where nobody looks, or is a part of another thing
                for (int q = 0; q < queue.Count; q++)
                {
                    int i = queue[q], x = i % wide, y = i / wide;
                    allNear &= near[i];
                    noneNear &= !near[i];
                    edge |= other[i] || x == 0 || y == 0 || x == wide - 1 || y == high - 1;
                    for (int b = Around(i, wide, high, around) - 1; b >= 0; b--)
                        if (around[b] is var n && group[n] == 0 && !covered[n] && Apart(shown[i], shown[n]) <= Alike) { group[n] = count; queue.Add(n); }
                }
                if (edge || !allNear && !noneNear || queue.Count > 6f * cell * cell + 6f) continue;
                float sum = 0f;
                int pairs = 0;
                var beside = new List<Color32>();
                foreach (int i in queue)
                    for (int b = Around(i, wide, high, around) - 1; b >= 0; b--)
                        if (around[b] is var n && group[n] != count && !covered[n]) { sum += Apart(shown[i], shown[n]); pairs++; beside.Add(shown[n]); }
                if (pairs < 3) continue;
                if (allNear) crumbs.Add((queue.Select(i => (top + i / wide) * w + left + i % wide).ToList(), beside.OrderBy(c => c.r + c.g + c.b).ToList(), sum / pairs));
                else usual.Add(sum / pairs);
            }
            usual.Sort();
            float limit = usual.Count > 10 ? Math.Max(Clear, usual[(int)(usual.Count * .97f)]) : Clear;
            foreach (var (pixels, beside, contrast) in crumbs)
                if (contrast > (pixels.Count * 2 < cell * cell ? Clear : limit)) yield return new Crumb(number, pixels, beside, contrast);
        }

        /// <summary>The up to four pixels beside this one, into a list that is used again and again; how many there are.</summary>
        public static int Around(int i, int wide, int high, int[] beside)
        {
            int count = 0;
            if (i % wide > 0) beside[count++] = i - 1;
            if (i % wide < wide - 1) beside[count++] = i + 1;
            if (i >= wide) beside[count++] = i - wide;
            if (i / wide < high - 1) beside[count++] = i + wide;
            return count;
        }

        /// <summary>Is one of the four beside it like that?</summary>
        public static bool Beside(int i, int wide, int length, Func<int, bool> like) =>
            i % wide > 0 && like(i - 1) || i % wide < wide - 1 && like(i + 1) || i >= wide && like(i - wide) || i + wide < length && like(i + wide);
    }
}
