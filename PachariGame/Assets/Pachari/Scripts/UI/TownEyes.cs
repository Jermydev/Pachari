using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Whatever looks out of the forest at a dark town: pairs of eyes in the shadows between the trees, many over ruins, none any more when the town is lit. They blink at
    /// their own pace, and now and then one pair closes and another opens somewhere else. No sound, nothing jumps out. One small mesh, drawn again only when an eyelid
    /// moves. Without "Screen effects" or "Background motion" they stand still.
    /// </summary>
    public sealed class TownEyes : VisualElement
    {
        /// <summary>So many pairs at town level 0, and none from this level on.</summary>
        public const int Most = 15, GoneFrom = 42, StrangeFrom = 15;

        public readonly struct Place
        {
            public readonly Vector2 At;
            /// <summary>Half the width of one eye, and how far the eyes stand apart, in pixels of the ground.</summary>
            public readonly float Size, Apart;
            public readonly float Slant;
            public readonly Color Colour;
            /// <summary>Only one eye. The strange ones, this and the red ones, are the first to go.</summary>
            public readonly bool Single;
            public bool IsStrange => Single || Colour == Red;
            public Place(float x, float y, float size, float apart, float slant, Color colour, bool single = false) { At = new Vector2(x, y); Size = size; Apart = single ? 0f : apart; Slant = slant; Colour = colour; Single = single; }
            /// <summary>Both eyes with their gleam.</summary>
            public Rect Box => new(At.x - Apart / 2f - Size * 1.6f, At.y - Size * 1.4f, Apart + Size * 3.2f, Size * 2.8f);
        }

        private static readonly Color Yellow = new(.98f, .84f, .34f), Amber = new(.95f, .62f, .20f), Green = new(.56f, .92f, .38f), Red = new(.86f, .24f, .14f);

        /// <summary>Dark gaps between the trees all around the picture, chosen by hand. The test looks whether they really are dark in every ground.</summary>
        public static readonly IReadOnlyList<Place> Places = new Place[]
        {
            new(24, 184, 7, 21, .10f, Green), new(274, 246, 6, 18, .05f, Yellow), new(428, 244, 7, 21, .18f, Green), new(50, 474, 9, 27, .22f, Yellow),
            new(474, 138, 8, 25, .15f, Yellow), new(642, 108, 9, 28, .20f, Yellow), new(744, 122, 6, 17, .05f, Yellow), new(914, 38, 7, 22, .12f, Green), new(1042, 20, 6, 17, .05f, Yellow), new(1130, 22, 7, 20, .16f, Yellow),
            new(1488, 28, 6, 18, .10f, Amber), new(1714, 92, 8, 24, .18f, Yellow), new(1844, 186, 9, 0, .08f, Yellow, single: true), new(1972, 170, 6, 18, .14f, Green), new(2044, 132, 10, 31, .24f, Red),
            new(2088, 36, 7, 21, .10f, Green), new(2186, 82, 7, 21, .16f, Yellow), new(2210, 162, 6, 17, .04f, Green), new(2452, 470, 9, 27, .20f, Yellow),
            new(372, 1346, 8, 24, .16f, Green), new(678, 1348, 9, 27, .20f, Yellow), new(832, 1350, 7, 20, .08f, Green), new(1550, 1350, 8, 24, .18f, Yellow), new(1768, 1350, 6, 18, .06f, Yellow),
            new(2010, 1350, 9, 27, .22f, Red), new(2316, 1344, 8, 25, .14f, Green), new(2344, 1310, 6, 18, .08f, Yellow),
        };

        public static int CountFor(int townLevel) => townLevel >= GoneFrom ? 0 : Mathf.CeilToInt(Most * (1f - Mathf.Max(0, townLevel) / (float)GoneFrom));

        private sealed class Pair
        {
            public int Place;
            public float Open;       // how far the lids are open now
            public bool Leaves;      // it closes and is gone
            public float Waits;      // seconds until it opens for the first time
            public float NextBlink, Blink = -1f;
            public bool Twice;
        }

        private const long StepMs = 50;
        private const float LidSeconds = .28f, OpenSeconds = 1.1f, CloseSeconds = .5f;
        private readonly List<Pair> pairs = new();
        private readonly bool[] covered = new bool[Places.Count];
        private readonly IVisualElementScheduledItem timer;
        private readonly System.Random random = new(7);
        private Vector2 ground = new(2508, 1408);
        private Func<Vector2, float> lightAt = _ => 0f;
        private int wanted;
        private float last, wander = 12f;

        /// <summary>The places where eyes are open or about to open.</summary>
        internal IEnumerable<int> Watching => pairs.Where(p => !p.Leaves).Select(p => p.Place);
        internal int Drawn { get; private set; }

        public TownEyes()
        {
            name = "town-eyes";
            pickingMode = PickingMode.Ignore;
            AddToClassList("town-ground");
            generateVisualContent += Draw;
            timer = schedule.Execute(Step).Every(StepMs);
            timer.Pause();
        }

        private static bool Moves => SceneLife.IsWanted;

        /// <summary>The page is open or left.</summary>
        public void Run(bool on)
        {
            last = Time.unscaledTime;
            if (on && pairs.Count > 0) timer.Resume();
            else timer.Pause();
        }

        /// <summary>The town as it is now: so many pairs, in the darkest places.</summary>
        /// <param name="light">How bright it is at a place of the ground, 0 to 1.</param>
        /// <param name="rebuilt">Where a house was just rebuilt, while the player looks on: when the town level leaves room for fewer pairs, the one nearest to it closes for good.</param>
        public void Show(Vector2 size, int townLevel, Func<Vector2, float> light, Vector2? rebuilt = null)
        {
            (ground, lightAt, wanted) = (size, light, CountFor(townLevel));
            if (rebuilt is { } house && Moves)
            {
                int gone = Watching.Count() - wanted;
                var near = pairs.Where(p => !p.Leaves).OrderByDescending(p => Places[p.Place].IsStrange && wanted < StrangeFrom).ThenBy(p => (Places[p.Place].At - house).sqrMagnitude).Take(Mathf.Max(0, gone)).ToList();
                foreach (var pair in near) pair.Leaves = true;
            }
            else pairs.Clear();
            Fill(rebuilt != null && Moves);
            MarkDirtyRepaint();
            Run(LivelyTouches.IsShown(this));
        }

        /// <summary>What lies over the picture: names, the box at the top, the hunter's card. Nobody looks out from under them.</summary>
        /// <param name="over">Boxes in pixels of the ground.</param>
        public void KeepClear(IReadOnlyList<Rect> over)
        {
            bool changed = false;
            for (int i = 0; i < covered.Length; i++)
            {
                bool now = over.Any(Places[i].Box.Overlaps);
                changed |= now != covered[i];
                covered[i] = now;
            }
            if (!changed) return;
            pairs.RemoveAll(p => covered[p.Place]);
            Fill(false);
            MarkDirtyRepaint();
        }

        private void Fill(bool softly)
        {
            var open = pairs.Where(p => !p.Leaves).ToList();
            foreach (var pair in open.OrderByDescending(p => Score(p.Place)).Take(open.Count - wanted).ToList())
                if (softly) pair.Leaves = true; else pairs.Remove(pair);
            for (int missing = wanted - Watching.Count(); missing > 0; missing--)
            {
                int place = Free().OrderBy(Score).ThenBy(i => i * 37 % 29).DefaultIfEmpty(-1).First();
                if (place < 0) return;
                pairs.Add(Opened(place, softly ? 2f + (float)random.NextDouble() * 4f : 0f, softly ? 0f : 1f));
            }
        }

        // Who stays longest: those in the darkest places. Over ruins the strange ones are all there; they go with the first houses.
        private float Score(int place) => lightAt(Places[place].At) + (Places[place].IsStrange ? wanted >= StrangeFrom ? -1f : 1f : 0f);
        private IEnumerable<int> Free() => Enumerable.Range(0, Places.Count).Where(i => !covered[i] && pairs.All(p => p.Place != i));
        private Pair Opened(int place, float waits, float open) => new() { Place = place, Waits = waits, Open = open, NextBlink = waits + 1.5f + (float)random.NextDouble() * 7f };

        private void Step()
        {
            float now = Time.unscaledTime, dt = Mathf.Min(now - last, .2f);
            last = now;
            if (!Moves || Pachari.Game.GameSettings.InBackground)
            {
                if (!Moves) Rest();
                return;
            }
            Tick(dt);
        }

        // Everybody has the eyes open and stands still.
        private void Rest()
        {
            if (pairs.All(p => !p.Leaves && p.Open >= 1f)) return;
            pairs.RemoveAll(p => p.Leaves);
            foreach (var pair in pairs) (pair.Open, pair.Blink, pair.Waits) = (1f, -1f, 0f);
            MarkDirtyRepaint();
        }

        internal void Tick(float dt)
        {
            bool moved = false;
            wander -= dt;
            if (wander <= 0f)
            {
                wander = 9f + (float)random.NextDouble() * 12f;
                Wander();
            }
            for (int i = pairs.Count - 1; i >= 0; i--)
            {
                var pair = pairs[i];
                float before = pair.Open;
                if (pair.Leaves)
                {
                    pair.Open -= dt / CloseSeconds;
                    if (pair.Open <= 0f) { pairs.RemoveAt(i); moved = true; continue; }
                }
                else if (pair.Waits > 0f) pair.Waits -= dt;
                else if (pair.Blink >= 0f)
                {
                    pair.Blink += dt;
                    pair.Open = Mathf.Abs(1f - pair.Blink / LidSeconds);
                    if (pair.Blink >= 2f * LidSeconds)
                    {
                        (pair.Open, pair.Blink) = (1f, -1f);
                        pair.NextBlink = pair.Twice ? .12f : 3f + (float)random.NextDouble() * 8f;
                        pair.Twice = !pair.Twice && random.NextDouble() < .2;
                    }
                }
                else if (pair.Open < 1f) pair.Open = Mathf.Min(1f, pair.Open + dt / OpenSeconds);
                else if ((pair.NextBlink -= dt) <= 0f)
                {
                    if (pairs.Any(p => p.Blink >= 0f)) pair.NextBlink = .6f + (float)random.NextDouble() * 2f; // never two at once
                    else pair.Blink = 0f;
                }
                moved |= !Mathf.Approximately(before, pair.Open);
            }
            if (moved) MarkDirtyRepaint();
            if (pairs.Count == 0) timer.Pause();
        }

        // One pair has seen enough, and another one opens elsewhere, in a place that is hardly brighter.
        private void Wander()
        {
            var open = pairs.Where(p => !p.Leaves && p.Open >= 1f).ToList();
            var free = Free().Where(i => !Places[i].IsStrange).OrderBy(Score).Take(4).ToList();
            if (open.Count <= 3 || free.Count == 0) return; // the last ones have been there since the beginning, and stay
            open[random.Next(open.Count)].Leaves = true;
            pairs.Add(Opened(free[random.Next(free.Count)], 1.5f + (float)random.NextDouble() * 3f, 0f));
        }

        // ---- the picture ----

        private const int Sides = 16;
        private static readonly int[] OneEye = { 1 }, TwoEyes = { -1, 1 };

        private void Draw(MeshGenerationContext context)
        {
            Drawn++;
            var box = contentRect;
            if (pairs.Count == 0 || box.width < 8f) return;
            float scale = box.width / ground.x;
            foreach (var pair in pairs)
            {
                if (pair.Open <= .03f) continue;
                var place = Places[pair.Place];
                float dim = 1f - .75f * lightAt(place.At);
                foreach (int side in place.Single ? OneEye : TwoEyes)
                    DrawEye(context, box.position + (place.At + new Vector2(side * place.Apart / 2f, 0f)) * scale, Mathf.Max(3f, place.Size * 1.2f * scale), side, place, pair.Open, dim);
            }
        }

        private static void DrawEye(MeshGenerationContext context, Vector2 at, float size, int side, Place place, float open, float dim)
        {
            float slant = (place.Slant + .12f) * side, cos = Mathf.Cos(slant), sin = Mathf.Sin(slant), high = size * .72f * open;
            Vector2 Turn(float x, float y) => at + new Vector2(x * cos - y * sin, x * sin + y * cos);
            Vertex At(Vector2 where, Color colour, float alpha) { colour.a = Mathf.Clamp01(alpha); return new Vertex { position = new Vector3(where.x, where.y, Vertex.nearZ), tint = (Color32)colour }; }

            // The gleam around the eye, the eye itself with a soft edge, and the slit in it.
            var mesh = context.Allocate(1 + 3 * Sides + 1 + 2 * Sides + 4, Sides * 3 + 2 * Sides * 6 + Sides * 3 + Sides * 6 + 6);
            var hot = Color.Lerp(place.Colour, Color.white, .35f);
            mesh.SetNextVertex(At(at, place.Colour, .10f * dim * open));
            foreach (var (far, alpha) in new[] { (.9f, .05f), (1.7f, .014f), (2.7f, 0f) })
                for (int i = 0; i < Sides; i++) { float a = i * 2f * Mathf.PI / Sides; mesh.SetNextVertex(At(at + new Vector2(Mathf.Cos(a) * size * far, Mathf.Sin(a) * size * far * .8f), place.Colour, alpha * dim * open)); }
            mesh.SetNextVertex(At(at, hot, dim));
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < Sides; i++)
                {
                    // An almond: pointed at both ends.
                    float a = i * 2f * Mathf.PI / Sides, x = Mathf.Cos(a), y = Mathf.Sin(a) * (1f - .6f * Mathf.Abs(x)), more = ring * .9f;
                    mesh.SetNextVertex(At(Turn(x * (size + more), y * high + Mathf.Sign(y) * (Mathf.Abs(y) > .01f ? more * .8f : 0f)), Color.Lerp(place.Colour, Color.black, .15f), ring == 0 ? dim * .9f : 0f));
                }
            float slit = Mathf.Max(.7f, size * .17f);
            foreach (var (x, y) in new[] { (-slit, 0f), (0f, -high * .85f), (slit, 0f), (0f, high * .85f) }) mesh.SetNextVertex(At(Turn(x, y), new Color(.05f, .02f, .02f), dim));

            void Triangle(int a, int b, int c) { mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)b); mesh.SetNextIndex((ushort)c); }
            const int eye = 1 + 3 * Sides, inner = eye + 1, outer = inner + Sides, pupil = outer + Sides;
            for (int i = 0; i < Sides; i++)
            {
                int next = (i + 1) % Sides;
                Triangle(0, 1 + i, 1 + next);
                for (int ring = 1; ring <= Sides + 1; ring += Sides)
                {
                    Triangle(ring + i, ring + Sides + i, ring + Sides + next);
                    Triangle(ring + i, ring + Sides + next, ring + next);
                }
                Triangle(eye, inner + i, inner + next);
                Triangle(inner + i, outer + i, outer + next);
                Triangle(inner + i, outer + next, inner + next);
            }
            Triangle(pupil, pupil + 1, pupil + 2);
            Triangle(pupil, pupil + 2, pupil + 3);
        }
    }
}
