using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What comes loose from a special weapon or piece of armor: embers, crystals, stars, sand, leaves, sparks of a hit, wisps of smoke. Each remembers where in the
    /// air it was set free and rises or sinks from there, so nothing turns with a weapon that swings. Only the veil of cold air under an ice blade is
    /// part of the blade: it is there while the blade is calm, and a swing draws one thin trail instead that is gone at once. The air is any element that does not
    /// move with the weapon; all places here are its places. Drawn as a few dozen squares and wisps, the size of the picture's own pixels.
    /// </summary>
    internal sealed class GearAir
    {
        private const int HitSparks = 16, VeilAcross = 28, VeilDown = 14, SmokeWisps = 20, HitWisps = 14, Ribbons = 3;
        private const float HitLasts = 1.5f, TrailLasts = .38f, TrailWide = 14f, VeilLong = 34f, VeilAbove = 16f, VeilBlade = 100f;

        private struct Loose { public int Round; public bool IsFree; public Vector2 At; }
        private struct Trace { public Vector2 At; public float Time, Long, Alpha; }
        private struct Wisp { public Vector2 At; public float Alpha, Stage; public int Shape; public bool Mirrored; }

        private readonly GearEffect effect;
        private readonly float grain; // the size of a square
        private readonly bool isSmall;
        private readonly Color light; // of the smoke, and of a square when it goes out
        private readonly Loose[] small, wisps;
        private readonly Vector2[] hitSmall = new Vector2[HitSparks], hitWisps = new Vector2[HitWisps];
        private readonly List<(Rect box, Color colour)> squares = new(64);
        private readonly List<Wisp> seen = new(SmokeWisps + HitWisps);
        private readonly (Vector2 at, float alpha)[] veil;
        private readonly List<Trace> trail = new(16);
        private Vector2 edge;    // where the edge of the blade was at the last moment
        private float moment = float.NaN, calm = 1f;
        private float hitSince = float.NaN; // the hit whose sparks are flying
        private Vector2 hitMiddle;
        private float unit = 1f;
        private Vector2 down = Vector2.up;

        /// <summary>For tests: every small thing that is seen now, and the middle of every wisp.</summary>
        internal IReadOnlyList<(Rect box, Color colour)> Squares => squares;
        internal IEnumerable<Vector2> Wisps { get { foreach (var wisp in seen) yield return wisp.At; } }

        internal int TrailPoints => trail.Count;
        internal IEnumerable<Vector2> Veil { get { if (calm > 0f) foreach (var (at, alpha) in veil) if (alpha > .003f) yield return at; } }

        private bool Fire => effect.Loose == GearLoose.Embers;
        private bool Frost => effect.Kind == GearGlow.Frost;

        // How many there are, and how long each lives.
        private static (int count, float life) Of(GearLoose loose) => loose switch
        {
            GearLoose.Embers => (13, 2.1f), GearLoose.Crystals => (12, 3.4f), GearLoose.Motes => (5, 3.4f), GearLoose.Stars => (14, 4.4f), GearLoose.Glimmers => (9, 3.2f),
            GearLoose.Sand => (84, 1.9f), GearLoose.Snow => (16, 2.8f), GearLoose.Leaves => (6, 4.4f), GearLoose.Sparks => (10, .9f), _ => (0, 1f)
        };

        /// <summary>Null for a piece nothing comes loose from.</summary>
        public static GearAir For(GearEffect effect) => !effect.IsBig ? null : new GearAir(effect, effect.Grain, false);

        /// <summary>For a small picture in a list: larger squares, and brighter ones, or they would be lost on its dark square.</summary>
        public static GearAir Small(GearEffect effect, float grain) => !effect.IsBig ? null : new GearAir(effect, grain, true);

        private GearAir(GearEffect effect, float grain, bool isSmall)
        {
            this.isSmall = isSmall;
            light = isSmall ? Color.Lerp(effect.Colour, effect.Bright, .25f) : effect.Colour;
            this.effect = effect;
            this.grain = grain;
            small = new Loose[Of(effect.Loose).count];
            if (effect.IsCold) veil = new (Vector2, float)[(VeilAcross + 1) * (VeilDown + 1)];
            wisps = new Loose[effect.Smokes ? Mathf.RoundToInt(Mathf.Clamp(Mathf.RoundToInt(GearEffect.Length(effect.Rim) / 36f), 8, SmokeWisps) * effect.Smoke) : 0];
        }

        private static float Chance(int a, int b, int c) => SceneLife.Chance(a, b, c);

        /// <summary>
        /// Where everything is at this moment. "Pose" brings a place on the picture (in the units of GearEffect) into the air, as the weapon is held now;
        /// "falls" is where down is there.
        /// </summary>
        public void Move(float time, float hitAt, Matrix4x4 pose, Vector2 falls)
        {
            squares.Clear();
            seen.Clear();
            unit = ((Vector2)pose.MultiplyVector(Vector3.up)).magnitude;
            down = falls.sqrMagnitude > .0001f ? falls.normalized : Vector2.up;
            var side = new Vector2(down.y, -down.x);
            float half = grain * .5f;
            float gust = .35f + .65f * Hills(time * .5f, 3f, 61);
            for (int i = 0; i < small.Length; i++)
            {
                float life = Of(effect.Loose).life * (.8f + .5f * Chance(i, 1, 0)), turn = time / life + Chance(i, 2, 0);
                int round = Mathf.FloorToInt(turn);
                float u = turn - round, shown = Mathf.Min(1f, Mathf.Min(u * 6f, (1f - u) * 2.5f));
                if (!small[i].IsFree || small[i].Round != round)
                {
                    float share = effect.Loose == GearLoose.Sand ? (i % Ribbons + .35f + .3f * Chance(i, 3, round)) / Ribbons : .06f + .9f * Chance(i, 3, round);
                    var (at, across) = effect.Along(effect.HasVeins ? (int)(Chance(i, 6, round) * effect.Lines.Length) : 0, share);
                    if (!effect.HasVeins) at += across * ((Chance(i, 4, round) - .5f) * (effect.Loose == GearLoose.Sand ? .16f : effect.Width > 60f ? .9f : .7f) * Mathf.Min(effect.Width, GearEffect.Widest));
                    small[i] = new Loose { Round = round, IsFree = true, At = pose.MultiplyPoint3x4(at) };
                }
                float sway = Mathf.Sin(time * (1.6f + Chance(i, 5, 0)) + i * 2.4f);
                switch (effect.Loose)
                {
                    case GearLoose.Embers:
                        Add(small[i].At, -(8f + 34f * u * (1.6f - .6f * u)), sway * 5f * u, u < .5f && i % 2 == 0 ? half * 2f : half, .95f * shown, Color.Lerp(effect.Bright, light, u * 1.7f), false);
                        break;
                    case GearLoose.Motes:
                        Add(small[i].At, -24f * u, sway * 5f * u, half, .8f * shown, Color.Lerp(effect.Bright, light, u * 1.4f), false);
                        break;
                    case GearLoose.Crystals:
                        Add(small[i].At, 34f * u, sway * 4f * u, half, .95f * shown * Twinkle(time, i), effect.Bright, i % 3 == 0);
                        break;
                    case GearLoose.Stars: // they sink and go out
                        Add(small[i].At, 46f * u * u, sway * 3f * u, half, shown * (.45f + .55f * Twinkle(time, i)), Color.Lerp(effect.Bright, light, u * .5f), i % 5 < 3); // they pale, they do not darken: dark ones look like dirt
                        break;
                    case GearLoose.Glimmers:
                        Add(small[i].At, -34f * u, sway * 7f * u, i % 3 == 0 && u < .5f ? half * 2f : half, .9f * shown * (.5f + .5f * Twinkle(time, i)), Color.Lerp(effect.Bright, light, u * 1.3f), false);
                        break;
                    case GearLoose.Sand: // blown past it in a few winding ribbons, each grain with a short tail
                        float wave = i % Ribbons * 2.1f - time * 1.3f;
                        if (isSmall && i % 2 > 0) break; // larger grains, fewer of them and without a tail
                        for (int k = 0; k < (isSmall ? 1 : 3); k++)
                        {
                            float before = (u - .3f) * 120f - k * 1.8f;
                            Add(small[i].At, 7f * (Mathf.Sin(before * .055f + wave) - Mathf.Sin(wave)) + .06f * before, before, half, shown * gust * (1f - .3f * k), Color.Lerp(effect.Bright, light, Chance(i, 8, 0)), false);
                        }
                        break;
                    case GearLoose.Snow:
                        Add(small[i].At, 22f * u + 3f * sway, (u - .25f) * (45f + 40f * Chance(i, 7, 0)), half, .95f * shown * (.55f + .45f * gust), effect.Bright, i % 5 < 2);
                        break;
                    case GearLoose.Leaves: // they rock while they fall, now seen from the side and now from above
                        float lean = Mathf.Sin(time * 2.2f + i * 1.7f);
                        Color leaf = Color.Lerp(effect.Colour, effect.Bright, .15f + .5f * Mathf.Abs(lean));
                        Add(small[i].At, 56f * u, lean * 11f, half, shown, leaf, false);
                        Add(small[i].At, 56f * u - 2f * half * Mathf.Sign(lean), lean * 11f + 2f * half, half, shown, leaf, false);
                        if (Mathf.Abs(lean) < .7f) Add(small[i].At, 56f * u, lean * 11f + 2f * half, half, shown, leaf, false);
                        break;
                    case GearLoose.Sparks: // a short crackle, then a pause
                        if (Chance(i, 9, round) < .45f || u > .55f) break;
                        float v = u / .55f, angle = Chance(i, 10, round) * 2f * Mathf.PI;
                        Add(small[i].At, Mathf.Sin(angle) * 17f * v + 9f * v * v, Mathf.Cos(angle) * 17f * v, i % 2 == 0 && v < .5f ? half * 2f : half, Mathf.Min(1f, (1f - v) * 2f), Color.Lerp(effect.Bright, light, v * 1.3f), false);
                        break;
                }
            }
            for (int i = 0; i < wisps.Length; i++)
            {
                float life = 2.7f * (.7f + .8f * Chance(i, 41, 0)), turn = time / life + Chance(i, 42, 0);
                int round = Mathf.FloorToInt(turn);
                if (!wisps[i].IsFree || wisps[i].Round != round)
                {
                    var (at, _) = GearEffect.Along(effect.Rim, Mathf.Repeat((i + round * 5) * .618f + .15f * Chance(i, 43, round), 1f));
                    wisps[i] = new Loose { Round = round, IsFree = true, At = pose.MultiplyPoint3x4(at) };
                }
                if (Chance(i, 45, round) < .18f) continue; // sometimes none comes: the edge is never evenly full
                Puff(wisps[i].At, turn - round, i * 7 + round * 13, -42f, 13f, .8f / Mathf.Sqrt(effect.Smoke) * (.55f + .45f * Chance(i, 46, round)), side);
            }
            if (effect.IsCold) Cold(time, pose, side);
            Hit(time - hitAt, hitAt, pose, side);
        }

        private static float Twinkle(float time, int i) => .45f + .55f * Mathf.Pow(.5f + .5f * Mathf.Sin(time * 3.1f + i * 1.9f), 2f);

        // The veil sinks from whatever edge of the blade is the lower one now, and the trail is the way its outermost point has gone.
        private void Cold(float time, Matrix4x4 pose, Vector2 side)
        {
            Vector2 now = pose.MultiplyPoint3x4(Vector2.Lerp(effect.From, effect.To, .15f)); // a little inside, so that the end of the trail lies behind the ice
            float passed = time - moment, speed = passed > .001f && passed < .15f ? (now - edge).magnitude / unit / passed : 0f;
            if (passed < 0f || passed >= .15f) trail.Clear();
            float swing = Mathf.InverseLerp(700f, 1700f, speed); // in units a second: only a blow is as fast, not the arm that is raised or comes back
            calm = passed >= 0f && passed < .15f ? Mathf.MoveTowards(calm, speed > 260f || trail.Count > 0 ? 0f : 1f, passed * (speed > 260f || trail.Count > 0 ? 14f : 1.6f)) : 1f;
            if (swing > 0f || trail.Count > 0)
            {
                if (trail.Count == 0) trail.Add(new Trace { At = edge, Time = moment, Alpha = 0f });
                var before = trail[^1];
                if (swing > 0f) trail.Add(new Trace { At = now, Time = time, Long = before.Long + (now - before.At).magnitude / unit, Alpha = swing });
                trail.RemoveAll(t => time - t.Time > TrailLasts);
                if (trail.Count == 1) trail.Clear();
            }
            edge = now;
            moment = time;
            if (calm <= 0f) return;

            float low = float.MinValue, high = float.MaxValue;
            foreach (var point in effect.Rim)
            {
                float depth = Vector2.Dot(pose.MultiplyPoint3x4(point), down);
                low = Mathf.Max(low, depth);
                high = Mathf.Min(high, depth);
            }
            float longest = VeilLong * Mathf.Min(1f, (low - high) / (unit * VeilBlade)); // a small blade has little cold air
            // One curtain from end to end: it begins softly behind the ice, is brightest at the edge, thinner the deeper it sinks, and goes a little further on both sides than the edge is long.
            Vector2 first = pose.MultiplyPoint3x4(effect.Rim[0]), last = pose.MultiplyPoint3x4(effect.Rim[^1]);
            float way = Mathf.Sign(Vector2.Dot(last - first, side));
            for (int i = 0; i <= VeilAcross; i++)
            {
                float s = Mathf.Lerp(-.12f, 1.2f, i / (float)VeilAcross), over = s - Mathf.Clamp01(s);
                Vector2 top = (Vector2)pose.MultiplyPoint3x4(GearEffect.Along(effect.Rim, Mathf.Clamp01(s)).at) + side * (way * over * 110f * unit);
                float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, Mathf.InverseLerp(high, low, Vector2.Dot(top, down))));
                share *= Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(over) / (over < 0f ? .12f : .2f));
                float length = longest * (.45f + .55f * Hills(s * 5f + time * .13f, time * .45f, 41)) * (.4f + .6f * share);
                for (int k = 0; k <= VeilDown; k++)
                {
                    float deep = k / (float)VeilDown * (length + VeilAbove) - VeilAbove, v = Mathf.Max(0f, deep / length), drift = Hills(s * 7f - time * .1f, v * 1.6f - time * .55f, 43);
                    Vector2 at = top + (down * deep + side * (5f * v * (Hills(s * 3f, v - time * .4f, 47) - .5f))) * unit;
                    veil[i * (VeilDown + 1) + k] = (at, .62f * share * share * Mathf.Pow(Mathf.Clamp01(1f - v), 2.2f) * Mathf.Pow(Mathf.Clamp01(1f + deep / VeilAbove), 2.2f) * (.55f + .75f * drift) * calm);
                }
            }
        }

        private void Hit(float since, float hitAt, Matrix4x4 pose, Vector2 side)
        {
            if (since < 0f || since > HitLasts) return;
            if (hitAt != hitSince)
            {
                hitSince = hitAt;
                hitMiddle = Vector2.zero;
                for (int i = 0; i < HitSparks; i++)
                {
                    var (at, across) = effect.Along(i % effect.Lines.Length, .1f + .88f * Chance(i, 12, 7));
                    hitSmall[i] = pose.MultiplyPoint3x4(at + across * ((Chance(i, 15, 7) - .5f) * (effect.HasVeins ? 16f : Mathf.Min(effect.Width, GearEffect.Widest) * .6f)));
                    hitMiddle += hitSmall[i] / HitSparks;
                }
                int seed = Mathf.RoundToInt(hitAt * 10f);
                for (int i = 0; i < HitWisps; i++) hitWisps[i] = pose.MultiplyPoint3x4(GearEffect.Along(effect.Rim, Mathf.Repeat((i + seed) * .618f + .09f * Chance(i, 51, seed), 1f)).at);
            }
            float half = grain * .5f;
            for (int i = 0; i < HitSparks; i++)
            {
                float u = since / (.45f + .35f * Chance(i, 11, 7));
                if (u >= 1f) continue;
                float angle = Chance(i, 13, 7) * 2f * Mathf.PI, far = 38f * (1f - (1f - u) * (1f - u)) * (.5f + .5f * Chance(i, 14, 7));
                bool star = Frost && i % 3 == 0;
                Add(hitSmall[i], Mathf.Sin(angle) * far + (Fire ? -8f : 8f) * u * u, Mathf.Cos(angle) * far, i % 4 == 0 && !star ? half * 2f : half, Mathf.Min(1f, (1f - u) * 1.8f), Color.Lerp(effect.Bright, effect.Colour, u * 1.3f), star);
            }
            if (!effect.Smokes) return;
            for (int i = 0; i < HitWisps; i++)
            {
                // Torn off by the blow: outwards, one after the other.
                float u = (since - .16f * Chance(i, 52, 3)) / (.7f + .6f * Chance(i, 53, 3));
                if (u <= 0f || u >= 1f) continue;
                var away = (hitWisps[i] - hitMiddle).normalized;
                float far = 26f * (1f - (1f - u) * (1f - u)) * (.4f + .6f * Chance(i, 54, 3));
                Puff(hitWisps[i] + away * (far * unit), .1f + .9f * u, i * 11 + 5, -24f, 8f, .85f * (.6f + .4f * Chance(i, 55, 3)), side);
            }
        }

        // "Falls" and "aside" in the units of the picture, from where it was set free.
        private void Add(Vector2 from, float falls, float aside, float half, float alpha, Color colour, bool star)
        {
            if (alpha < .02f) return;
            var at = from + (down * falls + new Vector2(down.y, -down.x) * aside) * unit;
            at = new Vector2(Mathf.Round(at.x / unit), Mathf.Round(at.y / unit)) * unit;
            half *= unit;
            if (isSmall && effect.Loose != GearLoose.Sand && half < grain * unit && !star) half *= Mathf.Repeat(from.x * .37f + from.y * .61f, 1f) < .55f ? 2f : 1f; // more large ones, always the same ones
            colour.a = Mathf.Round(Mathf.Clamp01(alpha) * 8f) / 8f;
            if (!star) { squares.Add((new Rect(at.x - half, at.y - half, half * 2f, half * 2f), colour)); return; }
            squares.Add((new Rect(at.x - half * 3f, at.y - half, half * 6f, half * 2f), colour));
            squares.Add((new Rect(at.x - half, at.y - half * 3f, half * 2f, half * 2f), colour));
            squares.Add((new Rect(at.x - half, at.y + half, half * 2f, half * 2f), colour));
        }

        private void Puff(Vector2 from, float u, int seed, float falls, float aside, float alpha, Vector2 side)
        {
            float lean = Chance(seed, 47, 0) * 2f - 1f, way = u * (1.25f - .25f * u); // steady, a little slower in the end
            var at = from + (down * (falls * (.6f + .7f * Chance(seed, 48, 0)) * way) + side * (aside * lean * u + 3f * Mathf.Sin(u * 5f + seed) * u)) * unit;
            at = new Vector2(Mathf.Round(at.x / unit), Mathf.Round(at.y / unit)) * unit;
            alpha *= Mathf.Min(1f, u * 5f) * Mathf.Min(1f, (1f - u) * 2.2f);
            if (alpha > .01f) seen.Add(new Wisp { At = at, Alpha = alpha, Stage = u * (Stages - 1), Shape = (int)(Chance(seed, 49, 0) * Shapes), Mirrored = Chance(seed, 50, 0) < .5f });
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>The wisps: whole behind the piece, and thinner once more in front of it, so they creep over its edge.</summary>
        public void DrawWisps(MeshGenerationContext context, Matrix4x4 toElement, bool inFront)
        {
            if (seen.Count == 0 || Pictures == null) return;
            var mesh = context.Allocate(seen.Count * 8, seen.Count * 12, Pictures);
            var region = mesh.uvRegion;
            var colour = effect.Colour;
            Vector2 side = new(down.y, -down.x);
            float half = Tile * effect.Grain * .5f * unit, share = inFront ? .4f : 1f;
            for (int i = 0; i < seen.Count; i++)
            {
                var wisp = seen[i];
                int stage = Mathf.Min((int)wisp.Stage, Stages - 2);
                float later = wisp.Stage - stage;
                Vector2 right = side * half, ahead = -down * half; // always the same way round: Unity does not draw the back of a shape
                for (int k = 0; k < 2; k++) // from one shape softly into the next
                {
                    colour.a = wisp.Alpha * share * (k == 0 ? 1f - later : later);
                    Color32 tint = colour;
                    float u0 = (stage + k) / (float)Stages, u1 = (stage + k + 1) / (float)Stages, v0 = wisp.Shape / (float)Rows, v1 = (wisp.Shape + 1) / (float)Rows;
                    if (wisp.Mirrored) (u0, u1) = (u1, u0);
                    Corner(wisp.At - right - ahead, u0, v0);
                    Corner(wisp.At - right + ahead, u0, v1);
                    Corner(wisp.At + right + ahead, u1, v1);
                    Corner(wisp.At + right - ahead, u1, v0);
                    void Corner(Vector2 at, float u, float v)
                    {
                        Vector3 place = toElement.MultiplyPoint3x4(at);
                        place.z = Vertex.nearZ;
                        mesh.SetNextVertex(new Vertex { position = place, tint = tint, uv = region.position + Vector2.Scale(new Vector2(u, v), region.size) });
                    }
                }
            }
            Indices(mesh, seen.Count * 2, toElement);
        }

        /// <summary>The cold air that sinks from an ice blade while it is calm.</summary>
        public void DrawVeil(MeshGenerationContext context, Matrix4x4 toElement)
        {
            if (!effect.IsCold || calm <= 0f) return;
            const int Row = VeilDown + 1;
            var mesh = context.Allocate(veil.Length, VeilAcross * VeilDown * 6);
            var colour = Color.Lerp(effect.Colour, effect.Bright, .65f);
            foreach (var (at, alpha) in veil)
            {
                Vector3 place = toElement.MultiplyPoint3x4(at);
                place.z = Vertex.nearZ;
                colour.a = alpha;
                mesh.SetNextVertex(new Vertex { position = place, tint = colour });
            }
            // Seen from above every piece must run the same way round, whichever way the blade lies.
            Vector2 A(int i) => toElement.MultiplyPoint3x4(veil[i].at);
            for (int i = 0; i < VeilAcross; i++)
                for (int k = 0; k < VeilDown; k++)
                {
                    int o = i * Row + k;
                    Three(o, o + Row, o + Row + 1);
                    Three(o, o + Row + 1, o + 1);
                }
            void Three(int a, int b, int c)
            {
                Vector2 one = A(b) - A(a), two = A(c) - A(a);
                if (one.x * two.y - one.y * two.x < 0f) (b, c) = (c, b);
                mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)b); mesh.SetNextIndex((ushort)c);
            }
        }

        /// <summary>The trail of a blow: a thin band, thinnest where it is oldest, smooth also when only a few points of the way are known.</summary>
        public void DrawTrail(MeshGenerationContext context, Matrix4x4 toElement)
        {
            const int Between = 6;
            if (trail.Count < 2 || Pictures == null) return;
            int points = (trail.Count - 1) * Between + 1;
            var mesh = context.Allocate(points * 2, (points - 1) * 6, Pictures);
            var region = mesh.uvRegion;
            float first = trail[0].Long, v0 = Shapes / (float)Rows, v1 = v0 + TrailCells / (float)(Tile * Rows);
            for (int i = 0; i < points; i++)
            {
                int k = Mathf.Min(i / Between, trail.Count - 2);
                float u = i / (float)Between - k;
                Trace b = trail[k], c = trail[k + 1];
                Vector2 from = Way(k), to = Way(k + 1);
                float far = (c.At - b.At).magnitude, u2 = u * u, u3 = u2 * u;
                Vector2 at = (2f * u3 - 3f * u2 + 1f) * b.At + (u3 - 2f * u2 + u) * far * from + (3f * u2 - 2f * u3) * c.At + (u3 - u2) * far * to;
                Vector2 way = Vector2.Lerp(from, to, u).normalized, across = new(-way.y, way.x);
                float young = Mathf.Clamp01(1f - (moment - Mathf.Lerp(b.Time, c.Time, u)) / TrailLasts), along = i / (points - 1f);
                float half = TrailWide * .5f * unit * Mathf.Lerp(.35f, 1f, along) * Mathf.Lerp(.6f, 1f, young);
                var colour = Color.Lerp(effect.Colour, effect.Bright, .7f);
                colour.a = .5f * young * young * Mathf.Lerp(b.Alpha, c.Alpha, u) * Mathf.SmoothStep(0f, 1f, along * 2.5f);
                Color32 tint = colour;
                float x = Mathf.Min((Mathf.Lerp(b.Long, c.Long, u) - first) / (effect.Grain * Tile * Stages), 1f);
                Corner(at - across * half, v0);
                Corner(at + across * half, v1);
                void Corner(Vector2 corner, float v)
                {
                    Vector3 place = toElement.MultiplyPoint3x4(corner);
                    place.z = Vertex.nearZ;
                    mesh.SetNextVertex(new Vertex { position = place, tint = tint, uv = region.position + Vector2.Scale(new Vector2(x, v), region.size) });
                }
            }
            // Which way the blade went at a point: between the pieces before and after it, the shorter one counts more. At both ends it goes on bending.
            Vector2 Way(int i)
            {
                if (trail.Count == 2) return Piece(0);
                if (i == 0) return (2f * Piece(0) - Way(1)).normalized;
                if (i == trail.Count - 1) return (2f * Piece(i - 1) - Way(i - 1)).normalized;
                return Vector2.Lerp(Piece(i - 1), Piece(i), Mathf.InverseLerp(trail[i - 1].Long, trail[i + 1].Long, trail[i].Long)).normalized;
            }
            Vector2 Piece(int i) => (trail[i + 1].At - trail[i].At).normalized;
            // "Across" is to the right of the way: seen from above every piece runs the same way round.
            bool turned = toElement.m00 * toElement.m11 - toElement.m01 * toElement.m10 < 0f;
            for (int i = 0; i < points - 1; i++)
            {
                int o = i * 2;
                mesh.SetNextIndex((ushort)o); mesh.SetNextIndex((ushort)(turned ? o + 3 : o + 2)); mesh.SetNextIndex((ushort)(turned ? o + 2 : o + 3));
                mesh.SetNextIndex((ushort)o); mesh.SetNextIndex((ushort)(turned ? o + 1 : o + 3)); mesh.SetNextIndex((ushort)(turned ? o + 3 : o + 1));
            }
        }

        public void DrawSquares(MeshGenerationContext context, Matrix4x4 toElement)
        {
            if (squares.Count == 0) return;
            var mesh = context.Allocate(squares.Count * 4, squares.Count * 6);
            foreach (var (box, colour) in squares)
            {
                Color32 tint = colour;
                Corner(box.xMin, box.yMax);
                Corner(box.xMin, box.yMin);
                Corner(box.xMax, box.yMin);
                Corner(box.xMax, box.yMax);
                void Corner(float x, float y)
                {
                    Vector3 place = toElement.MultiplyPoint3x4(new Vector3(x, y));
                    place.z = Vertex.nearZ;
                    mesh.SetNextVertex(new Vertex { position = place, tint = tint });
                }
            }
            Indices(mesh, squares.Count, toElement);
        }

        // ---------------------------------------------------------------- small, into a shared texture

        private const int Behind = 5, InFront = 6;
        private static Material plain, smoke;

        /// <summary>All of it into the place of a small picture (SmallGear), where Move was given no pose. It fades towards the rim of the place and never leaves it.</summary>
        public void DrawInto(Rect place, LivingGear gear)
        {
            var (whole, room) = gear.Drawing;
            void Corner(float x, float y, float u, float v)
            {
                var at = new Vector2((x + room) / whole.x, (y + room) / whole.y);
                GL.MultiTexCoord2(0, u, v);
                GL.MultiTexCoord2(1, x + room, y + room);
                GL.Vertex3(place.x + at.x * place.width, place.y + (1f - at.y) * place.height, 0f);
            }
            void Begin(ref Material material, Texture2D picture, int pass)
            {
                if (material == null) material = new Material(Resources.Load<Shader>(LivingGear.ShaderFile)) { hideFlags = HideFlags.HideAndDontSave };
                material.mainTexture = picture;
                material.SetVector("_Size", new Vector4(whole.x, whole.y, 0f, 0f));
                material.SetPass(pass);
                GL.Begin(GL.QUADS);
            }
            if (seen.Count > 0 && Pictures != null)
            {
                Begin(ref smoke, Pictures, Behind);
                var colour = light;
                float half = Tile * effect.Grain * .5f;
                foreach (var wisp in seen)
                {
                    int stage = Mathf.Min((int)(wisp.Stage + .5f), Stages - 1);
                    float u0 = stage / (float)Stages, u1 = (stage + 1) / (float)Stages, v0 = wisp.Shape / (float)Rows, v1 = (wisp.Shape + 1) / (float)Rows;
                    if (wisp.Mirrored) (u0, u1) = (u1, u0);
                    colour.a = Mathf.Min(1f, wisp.Alpha * 1.5f);
                    GL.Color(colour);
                    Corner(wisp.At.x - half, wisp.At.y + half, u0, v0);
                    Corner(wisp.At.x - half, wisp.At.y - half, u0, v1);
                    Corner(wisp.At.x + half, wisp.At.y - half, u1, v1);
                    Corner(wisp.At.x + half, wisp.At.y + half, u1, v0);
                }
                GL.End();
            }
            if (effect.IsCold && calm > 0f)
            {
                Begin(ref plain, Texture2D.whiteTexture, Behind);
                var colour = Color.Lerp(effect.Colour, effect.Bright, .65f);
                void Mist(int i, int k)
                {
                    var (at, alpha) = veil[i * (VeilDown + 1) + k];
                    colour.a = alpha;
                    GL.Color(colour);
                    Corner(at.x, at.y, .5f, .5f);
                }
                for (int i = 0; i < VeilAcross; i += 2) for (int k = 0; k < VeilDown; k += 2) { Mist(i, k); Mist(i + 2, k); Mist(i + 2, k + 2); Mist(i, k + 2); }
                GL.End();
            }
            if (squares.Count == 0) return;
            Begin(ref plain, Texture2D.whiteTexture, InFront);
            foreach (var (box, colour) in squares)
            {
                GL.Color(colour);
                // On whole points of the texture, or a square would be a pale spot over four of them.
                float x = Mathf.Round((box.xMin + room) / grain) * grain - room, y = Mathf.Round((box.yMin + room) / grain) * grain - room;
                Corner(x, y + box.height, .5f, .5f);
                Corner(x, y, .5f, .5f);
                Corner(x + box.width, y, .5f, .5f);
                Corner(x + box.width, y + box.height, .5f, .5f);
            }
            GL.End();
        }

        // In a mirrored element (a bow held the other way round) the corners run backwards, and Unity would not draw them.
        private static void Indices(MeshWriteData mesh, int quads, Matrix4x4 toElement)
        {
            int second = toElement.m00 * toElement.m11 - toElement.m01 * toElement.m10 < 0f ? 2 : 1, third = 3 - second;
            for (int i = 0; i < quads; i++)
            {
                int first = i * 4;
                mesh.SetNextIndex((ushort)first); mesh.SetNextIndex((ushort)(first + second)); mesh.SetNextIndex((ushort)(first + third));
                mesh.SetNextIndex((ushort)first); mesh.SetNextIndex((ushort)(first + 1 + second)); mesh.SetNextIndex((ushort)(first + 1 + third));
            }
        }

        // ---------------------------------------------------------------- the shapes of the wisps

        private const int Tile = 32, Stages = 8, Shapes = 3, Rows = Shapes + 1, TrailCells = 7;
        private static Texture2D pictures;
        private static Task<Color32[]> painting;

        /// <summary>Three tall wisps of smoke, from left to right as they grow and fade, and below them the band of the trail: made once beside the game, shared by all, 128 KB. Null until then.</summary>
        private static Texture2D Pictures
        {
            get
            {
                if (pictures != null) return pictures;
                painting ??= Task.Run(Paint);
                if (!painting.IsCompleted) return null;
                pictures = new Texture2D(Tile * Stages, Tile * Rows, TextureFormat.RGBA32, false) { name = "gear wisps", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                pictures.SetPixels32(painting.Result);
                pictures.Apply(false, true);
                painting = null;
                return pictures;
            }
        }

        private static Color32[] Paint()
        {
            var pixels = new Color32[Tile * Stages * Tile * Rows];
            for (int shape = 0; shape < Shapes; shape++)
                for (int stage = 0; stage < Stages; stage++)
                    for (int y = 0; y < Tile; y++)
                        for (int x = 0; x < Tile; x++)
                            pixels[(shape * Tile + y) * Tile * Stages + stage * Tile + x] = Cell(shape, stage / (Stages - 1f), (x + .5f) / Tile * 2f - 1f, (y + .5f) / Tile * 2f - 1f);
            for (int y = 0; y < TrailCells; y++)
                for (int x = 0; x < Tile * Stages; x++)
                {
                    float off = Mathf.Abs((y + .5f) / TrailCells * 2f - 1f);
                    pixels[(Shapes * Tile + y) * Tile * Stages + x] = new Color32(255, 255, 255, (byte)(255f * (1f - off * off) * (1f - off) * (.7f + .3f * Hills(x * .12f, y * .4f, 97))));
                }
            return pixels;
        }

        private static Color32 Cell(int shape, float age, float x, float y)
        {
            float size = .7f + .3f * age, px = x / size * 1.6f, py = y / size * .9f;
            // Pushed aside by slow currents: that bends it and draws threads out of it.
            float aside = (Hills(px * .9f + shape * 7f + 3f, py * 1.3f - age * .8f, 81 + shape) - .5f) * 1.25f, ahead = (Hills(px * 1.2f + shape * 5f + 9f, py * .9f + age * .6f, 91 + shape) - .5f) * .95f;
            px += aside;
            py += ahead * .5f;
            float body = Mathf.Clamp01(1f - Mathf.Sqrt(px * px + py * py));
            body = body * body * (3f - 2f * body);
            float full = Hills(px * 1.7f + shape * 17f, py * 1.3f - age * .8f, 63 + shape) * .6f + Hills(px * 3.6f + 9f, py * 2.8f - age * 1.2f, 71 + shape) * .4f;
            float edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 4f);
            float thick = Mathf.Round(Mathf.Clamp01(body * 2.2f) * Mathf.Clamp01((full - .08f - .3f * age) / .58f) * edge * 18f) / 18f;
            byte light = (byte)(255f * (.6f + .08f * Mathf.Round(Mathf.Clamp01((full - .3f) / .4f) * 5f)));
            return new Color32(light, light, light, (byte)(255f * thick));
        }

        private static float Hills(float x, float y, int seed)
        {
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float fx = x - cx, fy = y - cy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Chance(cx, cy, seed), Chance(cx + 1, cy, seed), fx), Mathf.Lerp(Chance(cx, cy + 1, seed), Chance(cx + 1, cy + 1, seed), fx), fy);
        }
    }
}
