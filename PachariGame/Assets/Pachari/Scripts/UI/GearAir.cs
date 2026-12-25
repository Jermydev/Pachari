using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What comes loose from a special weapon or piece of armor: embers, crystals, sparks of a hit, wisps of mist and smoke. Each remembers where in the
    /// air it was set free and rises or sinks from there, so nothing turns with a weapon that swings. The air is any element that does not
    /// move with the weapon; all places here are its places. Drawn as a few dozen squares and wisps, the size of the picture's own pixels.
    /// </summary>
    internal sealed class GearAir
    {
        private const int Embers = 13, Crystals = 7, Motes = 5, HitSparks = 16, MistWisps = 22, SmokeWisps = 20, HitWisps = 14;
        private const float HitLasts = 1.5f;

        private struct Loose { public int Round; public bool IsFree; public Vector2 At; }
        private struct Wisp { public Vector2 At; public float Alpha, Stage; public int Shape; public bool Mirrored; }

        private readonly GearEffect effect;
        private readonly Loose[] small, wisps;
        private readonly Vector2[] hitSmall = new Vector2[HitSparks], hitWisps = new Vector2[HitWisps];
        private readonly List<(Rect box, Color colour)> squares = new(64);
        private readonly List<Wisp> seen = new(MistWisps + SmokeWisps);
        private float hitSince = float.NaN; // the hit whose sparks are flying
        private Vector2 hitMiddle;
        private float unit = 1f;
        private Vector2 down = Vector2.up;

        /// <summary>For tests: every small thing that is seen now, and the middle of every wisp.</summary>
        internal IReadOnlyList<(Rect box, Color colour)> Squares => squares;
        internal IEnumerable<Vector2> Wisps { get { foreach (var wisp in seen) yield return wisp.At; } }

        private bool Fire => effect.Kind == GearGlow.Fire;
        private bool Frost => effect.Kind == GearGlow.Frost;
        private bool Shadow => effect.Kind == GearGlow.Shadow;

        /// <summary>Null for a piece nothing comes loose from.</summary>
        public static GearAir For(GearEffect effect) => effect.Kind == GearGlow.Shine ? null : new GearAir(effect);

        private GearAir(GearEffect effect)
        {
            this.effect = effect;
            small = new Loose[Fire ? Embers : Frost ? Crystals : Shadow ? Motes : 0];
            wisps = new Loose[Frost ? MistWisps : Shadow ? SmokeWisps : 0];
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
            float half = effect.Grain * .5f;
            for (int i = 0; i < small.Length; i++)
            {
                float life = (Fire ? 2.1f : 3.4f) * (.8f + .5f * Chance(i, 1, 0)), turn = time / life + Chance(i, 2, 0);
                int round = Mathf.FloorToInt(turn);
                float u = turn - round, shown = Mathf.Min(1f, Mathf.Min(u * 6f, (1f - u) * 2.5f));
                if (!small[i].IsFree || small[i].Round != round)
                {
                    var (at, across) = effect.Along(0, .06f + .9f * Chance(i, 3, round));
                    at += across * ((Chance(i, 4, round) - .5f) * (effect.Width > 60f ? .9f : .7f) * effect.Width);
                    small[i] = new Loose { Round = round, IsFree = true, At = pose.MultiplyPoint3x4(at) };
                }
                float sway = Mathf.Sin(time * (1.6f + Chance(i, 5, 0)) + i * 2.4f);
                if (Shadow) Add(small[i].At, -24f * u, sway * 5f * u, half, .8f * shown, Color.Lerp(effect.Bright, effect.Colour, u * 1.4f), false);
                else if (Fire) Add(small[i].At, -(8f + 34f * u * (1.6f - .6f * u)), sway * 5f * u, u < .5f && i % 2 == 0 ? half * 2f : half, .95f * shown, Color.Lerp(effect.Bright, effect.Colour, u * 1.7f), false);
                else
                {
                    float twinkle = .45f + .55f * Mathf.Pow(.5f + .5f * Mathf.Sin(time * 3.1f + i * 1.9f), 2f);
                    Add(small[i].At, 34f * u, sway * 4f * u, half, .95f * shown * twinkle, effect.Bright, i % 3 == 0);
                }
            }
            for (int i = 0; i < wisps.Length; i++)
            {
                float life = (Frost ? 3.1f : 2.7f) * (.7f + .8f * Chance(i, 41, 0)), turn = time / life + Chance(i, 42, 0);
                int round = Mathf.FloorToInt(turn);
                if (!wisps[i].IsFree || wisps[i].Round != round)
                {
                    var (at, across) = GearEffect.Along(effect.Rim, Mathf.Repeat((i + round * 5) * .618f + .15f * Chance(i, 43, round), 1f));
                    if (Frost) at += across * ((Chance(i, 44, round) - .5f) * .4f * effect.Width);
                    wisps[i] = new Loose { Round = round, IsFree = true, At = pose.MultiplyPoint3x4(at) };
                }
                if (Chance(i, 45, round) < .18f) continue; // sometimes none comes: the edge is never evenly full
                Puff(wisps[i].At, turn - round, i * 7 + round * 13, Frost ? 46f : -42f, Frost ? 20f : 13f, (Frost ? .36f : .8f) * (.55f + .45f * Chance(i, 46, round)), side);
            }
            Hit(time - hitAt, hitAt, pose, side);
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
                    hitSmall[i] = pose.MultiplyPoint3x4(at + across * ((Chance(i, 15, 7) - .5f) * effect.Width * .6f));
                    hitMiddle += hitSmall[i] / HitSparks;
                }
                int seed = Mathf.RoundToInt(hitAt * 10f);
                for (int i = 0; i < HitWisps; i++) hitWisps[i] = pose.MultiplyPoint3x4(GearEffect.Along(effect.Rim, Mathf.Repeat((i + seed) * .618f + .09f * Chance(i, 51, seed), 1f)).at);
            }
            float half = effect.Grain * .5f;
            for (int i = 0; i < HitSparks; i++)
            {
                float u = since / (.45f + .35f * Chance(i, 11, 7));
                if (u >= 1f) continue;
                float angle = Chance(i, 13, 7) * 2f * Mathf.PI, far = 38f * (1f - (1f - u) * (1f - u)) * (.5f + .5f * Chance(i, 14, 7));
                bool star = Frost && i % 3 == 0;
                Add(hitSmall[i], Mathf.Sin(angle) * far + (Fire ? -8f : 8f) * u * u, Mathf.Cos(angle) * far, i % 4 == 0 && !star ? half * 2f : half, Mathf.Min(1f, (1f - u) * 1.8f), Color.Lerp(effect.Bright, effect.Colour, u * 1.3f), star);
            }
            if (wisps.Length == 0) return;
            for (int i = 0; i < HitWisps; i++)
            {
                // Torn off by the blow: outwards, one after the other.
                float u = (since - .16f * Chance(i, 52, 3)) / (.7f + .6f * Chance(i, 53, 3));
                if (u <= 0f || u >= 1f) continue;
                var away = (hitWisps[i] - hitMiddle).normalized;
                float far = 26f * (1f - (1f - u) * (1f - u)) * (.4f + .6f * Chance(i, 54, 3));
                Puff(hitWisps[i] + away * (far * unit), .1f + .9f * u, i * 11 + 5, Frost ? 22f : -24f, 8f, (Frost ? .36f : .85f) * (.6f + .4f * Chance(i, 55, 3)), side);
            }
        }

        // "Falls" and "aside" in the units of the picture, from where it was set free.
        private void Add(Vector2 from, float falls, float aside, float half, float alpha, Color colour, bool star)
        {
            if (alpha < .02f) return;
            var at = from + (down * falls + new Vector2(down.y, -down.x) * aside) * unit;
            at = new Vector2(Mathf.Round(at.x / unit), Mathf.Round(at.y / unit)) * unit;
            half *= unit;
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
            if (alpha > .01f) seen.Add(new Wisp { At = at, Alpha = alpha, Stage = u * (Stages - 1), Shape = (int)(Chance(seed, 49, 0) * Shapes / 2f) + (Frost ? Shapes / 2 : 0), Mirrored = Chance(seed, 50, 0) < .5f });
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>The wisps: whole behind the piece, and thinner once more in front of it, so they creep over its edge.</summary>
        public void DrawWisps(MeshGenerationContext context, Matrix4x4 toElement, bool inFront)
        {
            if (seen.Count == 0 || Pictures == null) return;
            var mesh = context.Allocate(seen.Count * 8, seen.Count * 12, Pictures);
            var region = mesh.uvRegion;
            var colour = Frost ? Color.Lerp(effect.Colour, effect.Bright, .3f) : effect.Colour;
            Vector2 side = new(down.y, -down.x);
            float half = Tile * effect.Grain * .5f * unit, share = inFront ? Frost ? .18f : .4f : 1f;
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
                    float u0 = (stage + k) / (float)Stages, u1 = (stage + k + 1) / (float)Stages, v0 = wisp.Shape / (float)Shapes, v1 = (wisp.Shape + 1) / (float)Shapes;
                    if (wisp.Mirrored) (u0, u1) = (u1, u0);
                    if (Frost) (v0, v1) = (v1, v0); // it sinks head first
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

        private const int Tile = 32, Stages = 8, Shapes = 6;
        private static Texture2D pictures;
        private static Task<Color32[]> painting;

        /// <summary>Three tall wisps of smoke and three flat ones of mist, from left to right as they grow, get holes and fade: made once beside the game, shared by all, 192 KB. Null until then.</summary>
        private static Texture2D Pictures
        {
            get
            {
                if (pictures != null) return pictures;
                painting ??= Task.Run(Paint);
                if (!painting.IsCompleted) return null;
                pictures = new Texture2D(Tile * Stages, Tile * Shapes, TextureFormat.RGBA32, false) { name = "gear wisps", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                pictures.SetPixels32(painting.Result);
                pictures.Apply(false, true);
                painting = null;
                return pictures;
            }
        }

        private static Color32[] Paint()
        {
            var pixels = new Color32[Tile * Stages * Tile * Shapes];
            for (int shape = 0; shape < Shapes; shape++)
                for (int stage = 0; stage < Stages; stage++)
                    for (int y = 0; y < Tile; y++)
                        for (int x = 0; x < Tile; x++)
                            pixels[(shape * Tile + y) * Tile * Stages + stage * Tile + x] = Cell(shape, stage / (Stages - 1f), (x + .5f) / Tile * 2f - 1f, (y + .5f) / Tile * 2f - 1f);
            return pixels;
        }

        private static Color32 Cell(int shape, float age, float x, float y)
        {
            bool flat = shape >= Shapes / 2;
            float size = .7f + .3f * age, px = x / size * (flat ? .9f : 1.6f), py = y / size * (flat ? 1.6f : .9f);
            if (shape == 3) shape = 7;
            // Pushed aside by slow currents: that bends it and draws threads out of it.
            float aside = (Hills(px * .9f + shape * 7f + 3f, py * 1.3f - age * .8f, 81 + shape) - .5f) * 1.25f, ahead = (Hills(px * 1.2f + shape * 5f + 9f, py * .9f + age * .6f, 91 + shape) - .5f) * .95f;
            px += aside * (flat ? .5f : 1f);
            py += ahead * (flat ? 1f : .5f);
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
