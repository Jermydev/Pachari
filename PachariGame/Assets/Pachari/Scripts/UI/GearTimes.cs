using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// When something happens in a living piece, and where on it: a shine that runs, rime that creeps, sparks that jump, roots that grow, stars that flash.
    /// All of it follows from the time alone; LivingGear hands the numbers to the shader.
    /// </summary>
    internal sealed class GearTimes
    {
        public const float FlareSeconds = .55f;
        /// <summary>Four sparks or roots of so many joints each.</summary>
        public const int Arcs = 4, Bends = 11;
        private const float ShineEvery = 4.6f, SmallShineEvery = 3f, SmallStarEvery = 2.2f, SmallStarLasts = 1.1f, ShineRuns = 1.05f, GlintEnds = 1.5f, RimeEvery = 6.5f, StarEvery = 2.6f, QuietStarEvery = 5.2f, StarLasts = .7f, RootLives = 13f;

        // Where on the rim a root comes out, how long it gets (below 0: against the clock), where along it something grows from its side, and 1 when that is a shoot.
        private static readonly Vector4[] Roots = { new(.05f, 122f, .5f, 1f), new(.46f, -118f, .45f, 1f), new(.57f, 92f, .55f, 0f), new(.95f, -112f, .48f, 1f) };

        private readonly GearEffect effect;
        private readonly bool onlyGlow, isSmall;

        public readonly Vector4[] Joints = new Vector4[Arcs * Bends], Stars = new Vector4[2], Leaves = new Vector4[2 * Arcs];

        /// <summary>A small one, in a list, has shorter rests between its moments: nobody looks at one square for long.</summary>
        public GearTimes(GearEffect effect, bool onlyGlow = false, bool isSmall = false) { this.effect = effect; this.onlyGlow = onlyGlow; this.isSmall = isSmall; }

        private static float Chance(int a, int b, int c) => SceneLife.Chance(a, b, c);

        /// <summary>How strong the flare is so many seconds after a hit: there at once, then calm again.</summary>
        public static float Flare(float sinceHit)
        {
            if (sinceHit < 0f || sinceHit >= FlareSeconds) return 0f;
            float rise = Mathf.Clamp01(sinceHit / .07f), fall = 1f - Mathf.Clamp01((sinceHit - .1f) / (FlareSeconds - .1f));
            return rise * fall * fall * (3f - 2f * fall);
        }

        /// <summary>Where the shine or the rime is at this time and how strong; it also sets the stars.</summary>
        public Vector4 At(float t)
        {
            var now = effect.Kind == GearGlow.Shine ? ShineAt(t) : RimeAt(t);
            FlashStars(t, effect.Kind == GearGlow.Shine ? now.z : 0f);
            return now;
        }

        // Where the shine is, how strong, and how strong the glint at the tip.
        private Vector4 ShineAt(float t)
        {
            float at = Mathf.Repeat(t, isSmall ? SmallShineEvery : ShineEvery);
            if (at > GlintEnds) return Vector4.zero;
            float run = Mathf.Clamp01(at / ShineRuns), star = Mathf.InverseLerp(ShineRuns * .8f, ShineRuns, at) * Mathf.InverseLerp(GlintEnds, ShineRuns, at);
            return new Vector4(Mathf.Lerp(-.15f, 1.15f, run * run * (3f - 2f * run)), run < 1f ? 1f : 0f, onlyGlow ? 0f : star);
        }

        // Small Stars at the measured places: at the tip when a shine arrives, else one after the other, at the big pieces two at a time.
        private void FlashStars(float t, float arrives)
        {
            float every = isSmall ? SmallStarEvery : effect.IsBig ? StarEvery : QuietStarEvery, lasts = isSmall ? SmallStarLasts : StarLasts;
            for (int i = 0; i < Stars.Length; i++)
            {
                Stars[i] = Vector4.zero;
                if (onlyGlow || i > 0 && !effect.IsBig) continue;
                if (effect.Kind == GearGlow.Shine) { if (effect.Glints.Length > 0) Stars[i] = new Vector4(effect.Glints[0].x, effect.Glints[0].y, 4f, arrives); continue; }
                if (effect.Glints.Length == 0) continue;
                float turn = t / every + i * .5f + .13f;
                int round = Mathf.FloorToInt(turn);
                float at = (turn - round) * every / (lasts * (effect.IsBig ? 1.3f : 1f));
                if (at >= 1f) continue;
                var place = effect.Glints[(round * 2 + i) % effect.Glints.Length];
                Stars[i] = new Vector4(place.x, place.y, effect.IsBig ? 6f : 4f, Mathf.Sin(Mathf.PI * at) * (effect.IsBig ? 1f : .8f));
            }
        }

        private static Vector4 RimeAt(float t)
        {
            float at = Mathf.Repeat(t, RimeEvery) / RimeEvery;
            return new Vector4(Mathf.Lerp(-.2f, 2f, at), 1f - Mathf.InverseLerp(.85f, 1f, at));
        }

        // Three arcs jump along the lines at uneven times; the fourth is the string that swings after a hit.
        public Vector4 Jump(float t, float sinceHit, float flare)
        {
            var bright = Vector4.zero;
            int shape = Mathf.FloorToInt(t * 14f);
            for (int i = 0; i < Arcs - 1; i++)
            {
                float slot = effect.HasVeins ? .34f + .15f * i : .62f + .23f * i;
                int round = Mathf.FloorToInt(t / slot + i * .37f);
                float lasts = .16f + .16f * Chance(round, i, 21), at = (t / slot + i * .37f - round) * slot - (slot - lasts) * Chance(round, i, 22);
                bool jumps = Chance(round, i, 23) < .62f && at >= 0f && at < lasts, hit = flare > .03f;
                if (!jumps && !hit) continue;
                int line = hit ? i % effect.Lines.Length : effect.HasVeins ? Mathf.FloorToInt(Chance(round, i, 24) * effect.Lines.Length) : Chance(round, i, 24) < .7f ? 0 : effect.Lines.Length - 1;
                float u = hit ? 0f : at / lasts, from = hit ? (i == 2 ? .4f : 0f) : .65f * Chance(round, i, 25) + .12f * u, to = hit ? 1f : Mathf.Min(1f, from + .2f + .22f * Chance(round, i, 26));
                if (effect.HasVeins && !hit) (from, to) = (.35f * Chance(round, i, 25) * u, Mathf.Clamp01(.35f + 1.6f * u)); // it runs through the whole vein
                bright[i] = Mathf.Max(jumps ? 1f - .65f * u * u : 0f, Mathf.Clamp01(flare * 1.5f));
                for (int j = 0; j < Bends; j++)
                {
                    float share = j / (Bends - 1f);
                    var (place, across) = effect.Along(line, Mathf.Lerp(from, to, share));
                    float off = (Chance(shape * 31 + j, i, round) - .5f) * 2f * (effect.HasVeins ? 5f : hit ? 13f : 9f) * Mathf.Sqrt(Mathf.Sin(Mathf.PI * share));
                    Joints[i * Bends + j] = place + across * off;
                }
            }
            if (effect.HasVeins && flare <= .03f) Leap(t, shape, ref bright);
            if (effect.Cord.x != effect.Cord.z && flare > .03f)
            {
                Vector2 a = new(effect.Cord.x, effect.Cord.y), b = new(effect.Cord.z, effect.Cord.w), across = Vector2.Perpendicular((b - a).normalized);
                bright.w = Mathf.Clamp01(flare * 1.2f);
                for (int j = 0; j < Bends; j++)
                {
                    float share = j / (Bends - 1f);
                    Joints[(Arcs - 1) * Bends + j] = Vector2.Lerp(a, b, share) + across * (9f * flare * Mathf.Sin(sinceHit * 70f) * Mathf.Sin(Mathf.PI * share));
                }
            }
            return bright;
        }

        // Now and then one leaps through the air, from the tip of a vein to the nearest other one.
        private void Leap(float t, int shape, ref Vector4 bright)
        {
            const float Every = 1.3f, Lasts = .2f;
            int round = Mathf.FloorToInt(t / Every);
            float at = t - round * Every - (Every - Lasts) * Chance(round, 3, 22);
            if (at < 0f || at >= Lasts) return;
            int from = Mathf.FloorToInt(Chance(round, 3, 24) * effect.Lines.Length);
            Vector2 a = effect.Lines[from][^1], b = a;
            float near = float.MaxValue;
            for (int i = 0; i < effect.Lines.Length; i++)
                foreach (var end in new[] { effect.Lines[i][0], effect.Lines[i][^1] })
                    if (i != from && (end - a).magnitude is > 20f and var far && far < near) (near, b) = (far, end);
            Vector2 across = Vector2.Perpendicular((b - a).normalized);
            float side = Chance(round, 4, 25) < .5f ? -1f : 1f;
            bright.w = 1f - .6f * at / Lasts;
            for (int j = 0; j < Bends; j++)
            {
                float share = j / (Bends - 1f), arch = Mathf.Sin(Mathf.PI * share);
                Joints[(Arcs - 1) * Bends + j] = Vector2.Lerp(a, b, share) + across * (arch * (side * 12f + (Chance(shape * 31 + j, 3, round) - .5f) * 14f));
            }
        }

        // Four roots that come out from under the rim and lie close around it, each on a way of its own that never moves: only their ends grow on along it and draw
        // back a little, so nothing crawls. A joint also has its half thickness (z) and 1 where a side shoot begins (w).
        public void Grow(float t)
        {
            float around = GearEffect.Length(effect.Rim);
            for (int i = 0; i < Arcs; i++)
            {
                var root = Roots[i];
                float most = Mathf.Abs(root.y), way = Mathf.Sign(root.y), reach = most * (.84f + .16f * Mathf.Sin(t * 2f * Mathf.PI / RootLives + i * 1.9f));
                (Vector2 at, Vector2 outwards, Vector2 along) Place(float far)
                {
                    var (rim, across) = GearEffect.Along(effect.Rim, Mathf.Repeat(root.x + way * far / around, 1f)); // a rim runs clockwise
                    float lifts = Mathf.Max(0f, far - most + 40f) / 40f, off = Mathf.Lerp(-9f, 7f, Mathf.SmoothStep(0f, 1f, far / 36f)) + 2.5f * Mathf.Sin(far * .1f + i * 2f) + 9f * lifts * lifts;
                    return (rim - across * off, -across, new Vector2(across.y, -across.x) * way);
                }
                const int Main = Bends - 3;
                for (int j = 0; j < Main; j++)
                {
                    float share = Mathf.Pow(j / (Main - 1f), 1.35f); // close together where it bends most
                    float far = reach * share;
                    Vector4 joint = Place(far).at;
                    joint.z = Mathf.Lerp(7.6f, 1.3f, share) * (1f + .1f * Mathf.Sin(far * .23f + i * 2f)); // its knots stay where they are
                    Joints[i * Bends + j] = joint;
                }
                var (tip, _, _) = Place(reach);
                Leaves[i * 2] = Leaf(tip, tip - Place(reach - 7f).at, 23f, 9f * Mathf.Sin(t * .9f + i * 2f));

                // A side shoot, or a second leaf, where the root was long enough for it a while ago.
                float from = most * root.z, size = Mathf.SmoothStep(0f, 1f, (reach - from) / (most * .34f));
                var (foot, outwards, along) = Place(from);
                Vector2 middle = foot + (along * .95f + outwards * .3f) * (12f * size), end = middle + (along * .5f + outwards * .85f) * (9f * size);
                bool shoots = root.w > 0f;
                Joints[i * Bends + Main] = new Vector4(foot.x, foot.y, shoots ? 3.4f * size : 0f, 1f);
                Joints[i * Bends + Main + 1] = new Vector4(middle.x, middle.y, shoots ? 2.6f * size : 0f, 0f);
                Joints[i * Bends + Main + 2] = new Vector4(end.x, end.y, shoots ? 1.2f * size : 0f, 0f);
                Leaves[i * 2 + 1] = shoots ? Leaf(end, end - middle, 18f * size, 9f * Mathf.Sin(t * 1.1f + i)) : Leaf(foot, along * .6f + outwards, 18f * size, 9f * Mathf.Sin(t * 1.1f + i));
            }
        }

        // Where it hangs, and from there to its point.
        private static Vector4 Leaf(Vector2 at, Vector2 way, float size, float turned)
        {
            float angle = Mathf.Atan2(way.y, way.x) + turned * Mathf.Deg2Rad;
            return new Vector4(at.x, at.y, size * Mathf.Cos(angle), size * Mathf.Sin(angle));
        }
    }
}
