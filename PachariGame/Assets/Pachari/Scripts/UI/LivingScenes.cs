using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>What a part of a picture does. The numbers are the ones the shader knows.</summary>
    public enum SceneMove { Still = 0, Sway = 1, Water = 2, Drift = 3, Flame = 4, Flow = 5, Shine = 6, Bend = 7, Clouds = 8, Bubbles = 9, Spin = 10, Gleam = 11, Swell = 12 }

    /// <summary>How one part of a picture moves. Which part it is stands in the picture's mask. Lengths are pixels of the picture, times seconds.</summary>
    public readonly struct MoveZone
    {
        public readonly Vector4 A, B, C, D;
        private MoveZone(SceneMove kind, Vector3 how, Vector4 b, Vector4 c, Vector4 d) { A = new Vector4((float)kind, how.x, how.y, how.z); B = b; C = c; D = d; }

        /// <summary>The same movement calmer (below 1) or livelier (above 1): how far things go and how much their light plays, for what passes by also how fast.</summary>
        public MoveZone Stronger(float by)
        {
            var kind = (SceneMove)(int)A.x;
            Vector4 a = A, b = B, d = D;
            if (kind is SceneMove.Sway or SceneMove.Water or SceneMove.Flame) (a.y, a.z) = (a.y * by, a.z * by);
            if (kind is SceneMove.Bend or SceneMove.Clouds) a.y *= by;
            if (kind is SceneMove.Drift or SceneMove.Flow) a.w *= by;
            if (kind == SceneMove.Drift) b.y *= by;
            if (kind == SceneMove.Water) d.w *= by;
            if (kind is not SceneMove.Bubbles) b.z *= by;
            return new MoveZone(kind, new Vector3(a.y, a.z, a.w), b, C, d);
        }

        /// <summary>Plants: "side" and "up" are the farthest they bend, "wide" and "high" how long a wave is through them, "wind" how much of it comes in gusts.</summary>
        public static MoveZone Sway(float side, float up, float speed, float wide, float high, float light = .05f, float wind = .4f) =>
            new(SceneMove.Sway, new Vector3(side, up, speed), new Vector4(6.2832f / wide, 6.2832f / high, light, 0f), new Vector4(0f, 0f, wind, 0f), default);

        /// <summary>Plants that bend as a whole from their root: "side" pixels at the tip, once there and back in "seconds". Each "plant" line in SceneMasks.txt is one of them, with a beat of its own.</summary>
        public static MoveZone Bend(float side, float seconds, float light = .03f) => new(SceneMove.Bend, new Vector3(side, 0f, seconds), new Vector4(0f, 0f, light, 0f), default, default);

        /// <summary>Water seen from the side, from its far shore (top) to the front (bottom). "wide" and "high" is a wave in front, "current" how fast its light travels.</summary>
        public static MoveZone Water(float top, float bottom, float side, float up, float speed, float wide, float high, float current, float light, float glitter, Color shine) =>
            new(SceneMove.Water, new Vector3(side, up, speed), new Vector4(wide, high, light, 0f), new Vector4(top, bottom, current, 0f), new Vector4(shine.r, shine.g, shine.b, glitter));

        /// <summary>A sea with painted waves. They stand still; light comes over them towards the eye, "wide" and "high" is one patch of it in front, foam and glints twinkle, and light "crest" pixels long runs along the painted crests, "run" pixels a second in front.</summary>
        public static MoveZone Swell(float top, float bottom, float speed, float wide, float high, float light, float glitter, float foam, Color shine, float run = 22f, float crest = 46f) =>
            new(SceneMove.Swell, new Vector3(1f / crest, run / crest, speed), new Vector4(wide, high, light, foam), new Vector4(top, bottom, 1.2f, 0f), new Vector4(shine.r, shine.g, shine.b, glitter));

        /// <summary>Clouds and mist that pass: "x" and "y" is the way they go before they begin again unseen, "speed" pixels a second, "roll" how much they curl.</summary>
        public static MoveZone Drift(float x, float y, float speed, float curl = 40f, float roll = 2f, float light = .25f) =>
            new(SceneMove.Drift, new Vector3(x, y, speed), new Vector4(1f / curl, roll, light, 0f), default, default);

        /// <summary>A fire between its highest tip and its coals. "side" and "up" are painted pixels, "wide" and "high" a tongue in them.</summary>
        public static MoveZone Flame(float top, float bottom, float side, float up, float speed, float wide = 3f, float high = 7f, float light = .3f) =>
            new(SceneMove.Flame, new Vector3(side, up, speed), new Vector4(1f / wide, 1f / high, light, 0f), new Vector4(top, bottom, 0f, 0f), default);

        /// <summary>For a fire: how large its painted pixels are and where one of them begins. So it burns in whole painted pixels.</summary>
        public MoveZone On(float size, float x, float y) => new((SceneMove)(int)A.x, new Vector3(A.y, A.z, A.w), new Vector4(B.x, B.y, B.z, size), new Vector4(C.x, C.y, x, y), D);

        /// <summary>Falling or rushing water: "x" and "y" is the way, "speed" pixels a second.</summary>
        public static MoveZone Flow(float x, float y, float speed, float wide, float high, float light, Color foam) =>
            new(SceneMove.Flow, new Vector3(x, y, speed), new Vector4(1f / wide, 1f / high, light, 0f), default, new Vector4(foam.r, foam.g, foam.b, 0f));

        /// <summary>Things with a light of their own. The light wanders with "x" and "y" (waves a second); it takes only what is brighter than "from".</summary>
        public static MoveZone Shine(float x, float y, float wide, float high, float light, float from = .05f, float full = .3f) =>
            new(SceneMove.Shine, new Vector3(x, y, .8f), new Vector4(1f / wide, 1f / high, light, 0f), new Vector4(from, full, 0f, 0f), default);

        /// <summary>The light behind the glass of a lantern or a window: it climbs and trembles a little, and swings along when the lantern does.</summary>
        public static MoveZone Glass(float size = 14f, float light = .32f) => new(SceneMove.Shine, new Vector3(.1f, -.9f, 2.6f), new Vector4(1f / size, 1f / size, light, 2f), new Vector4(.08f, .35f, 0f, 0f), default);

        /// <summary>Smoke: the painted wisp stays, light and dark climb through it. "x" and "y" is their way in waves a second.</summary>
        public static MoveZone Smoke(float x, float y, float wide, float high, float light) => new(SceneMove.Shine, new Vector3(x, y, .5f), new Vector4(1f / wide, 1f / high, light, 0f), new Vector4(0f, .01f, 0f, 0f), default);

        /// <summary>A painted sky: it glides as one stiff sheet, "reach" pixels to each side, once there and back in "seconds". Light passes over it with "speed" pixels a second,
        /// "wide" and "high" is one patch of it; what is brighter than "from" (the sun behind the clouds) comes and goes by "glow".</summary>
        public static MoveZone Clouds(float reach, float seconds, float speed, float wide, float high, float light, float glow = 0f, float from = .25f, float full = .6f) =>
            new(SceneMove.Clouds, new Vector3(reach, seconds, speed), new Vector4(1f / wide, 1f / high, light, glow), new Vector4(from, full, 0f, 0f), default);

        /// <summary>Bubbles that climb from the bottom of a bottle to the surface of what is in it and burst there. "size", "x" and "y": how large its painted pixels are and
        /// where one begins. "speed" is painted pixels a second, one row of bubbles every "wide" of them, "many" how soon the next one comes, "glow" how much the light in it wanders.</summary>
        public static MoveZone Bubbles(float surface, float bottom, float size, float x, float y, Color colour, float speed = 4f, float wide = 3f, float many = 1f, float glow = .2f, float clear = .85f) =>
            new(SceneMove.Bubbles, new Vector3(speed, wide, many), new Vector4(size, x, y, glow), new Vector4(surface, bottom, clear, 0f), new Vector4(colour.r, colour.g, colour.b, 0f));

        /// <summary>Turns around x, y, once in so many seconds, in painted pixels; "gridX" and "gridY" is where one of them begins. Rings of light, "ring" pixels apart, run into the middle.</summary>
        public static MoveZone Spin(float x, float y, float seconds, float ring, float size, float gridX, float gridY, float light = .15f, float heart = .3f) =>
            new(SceneMove.Spin, new Vector3(seconds, ring, .3f), new Vector4(size, 0f, light, heart), new Vector4(x, y, gridX, gridY), default);

        /// <summary>Crystals: their light wanders, and every so many seconds a gleam "wide" pixels across runs over them from the upper left. "x", "y" is their upper left corner.</summary>
        public static MoveZone Gleam(float x, float y, float seconds, float speed, float wide, float light, float gleam, float from = .05f, float full = .3f) =>
            new(SceneMove.Gleam, new Vector3(seconds, speed, wide), new Vector4(1f / 40f, 1f / 40f, light, gleam), new Vector4(from, full, x * .8f + y * .6f, 0f), default);
    }

    /// <summary>How a light burns: a fire is restless, a candle quick and small, a lamp quiet, a glow (moon, crystals) only breathes.</summary>
    public enum LightKind { Fire, Lamp, Glow, Candle }

    /// <summary>A light in a picture, in the picture's pixels. Its coming and going falls on everything around it.</summary>
    public readonly struct SceneLight
    {
        public readonly Vector2 At; public readonly float Radius, Strength, Haze; public readonly Color Colour; public readonly LightKind Kind;
        /// <summary>The number of the piece this light hangs in, or 0: it swings along.</summary>
        public readonly int Piece;
        public SceneLight(LightKind kind, float x, float y, float radius, float strength, Color colour, float haze = .02f, int piece = 0)
        { Kind = kind; Piece = piece; At = new Vector2(x, y); Radius = radius; Strength = strength; Colour = colour; Haze = haze; Painted = default; Reach = Inner = 0f; Curve = 1f; }
        private SceneLight(SceneLight of, Vector3 painted, float reach, float inner, float curve) { this = of; Painted = painted; Reach = reach; Inner = inner; Curve = curve; }

        /// <summary>The light that was painted on the wall around a lantern: how much brighter it made it (red, green, blue, 0 is not at all) and how far it reaches. "inner" is
        /// the lantern itself. It swings along with the lantern. The numbers are measured in the picture (HANDOVER: rings).</summary>
        public readonly Vector3 Painted; public readonly float Reach, Inner, Curve;
        public SceneLight On(float red, float green, float blue, float reach, float inner, float curve = 2f) => new(this, new Vector3(red, green, blue), reach, inner, curve);

        /// <summary>How bright it is at this moment, around 0: below, its surroundings get darker than they were painted. Seen by the eye, a fire of strength 1
        /// changes what lies near it by up to a fifth, a candle by an eighth and a lamp by a tenth. No two lights are in step.</summary>
        public float Now(float t, int seed)
        {
            // Slow, quick and quickest, each around 0. All of them are soft: even the quickest takes a sixth of a second from low to high.
            float beat = 1f + .13f * (seed % 5), a = 2f * Wander(t * .7f * beat, seed) - 1f, b = 2f * Wander(t * 2.3f * beat, seed + 50) - 1f, c = 2f * Wander(t * 5.7f * beat, seed + 90) - 1f;
            float breath = Mathf.Sin(t * 1.25f + seed * 1.9f);
            return Strength * Kind switch
            {
                LightKind.Fire => .26f * a + .26f * b + .17f * c,
                LightKind.Candle => .1f * a + .2f * b + .15f * c,
                LightKind.Lamp => .14f * a + .13f * b + .05f * c,
                _ => .5f * breath + .15f * a
            };
        }

        // A number that wanders softly between 0 and 1.
        internal static float Wander(float x, int seed)
        {
            int whole = Mathf.FloorToInt(x);
            return Mathf.SmoothStep(SceneLife.Chance(whole, seed, 77), SceneLife.Chance(whole + 1, seed, 77), x - whole);
        }
    }

    /// <summary>
    /// A thing that is cut out of the picture and moves as one: around a hook (lanterns, pans, signs) or bent from its root (plants, cloth,
    /// herbs that hang). What it covers was filled in once (Scenes/..._behind). It never moves inside itself, so it keeps its shape.
    /// </summary>
    public readonly struct ScenePiece
    {
        public readonly bool Turns; public readonly Vector2 Root, Axis, Aside; public readonly float Length, Half, Power, By, Seconds;
        /// <summary>For a ship: the height of the water line, and the last row of its hull. Under the line the water covers it.</summary>
        public readonly float Water, Keel;
        /// <summary>The number of the piece whose mirror image in the water this is, or 0.</summary>
        public readonly int MirrorOf;
        private ScenePiece(bool turns, Vector2 root, Vector2 axis, float length, float half, float power, float by, float seconds, Vector2 aside)
        { Turns = turns; Root = root; Axis = axis.normalized; Length = length; Half = half; Power = power; By = by; Seconds = seconds; Aside = aside; Water = Keel = 0f; MirrorOf = 0; }
        private ScenePiece(ScenePiece of, float water, float keel, int mirrorOf = 0) { this = of; Water = water; Keel = keel; MirrorOf = mirrorOf; }

        /// <summary>Stiff, on a hook at x, y: chain and lantern turn together, "degrees" to each side, once there and back in "seconds". "length" reaches past its farthest corner.</summary>
        public static ScenePiece Swing(float x, float y, float length, float degrees, float seconds) => new(true, new Vector2(x, y), Vector2.up, length, 0f, 1f, degrees, seconds, default);

        /// <summary>Hangs from its upper edge, at the height y: "by" pixels to each side at its lower end. "half" is half its width.</summary>
        public static ScenePiece Hang(float x, float y, float length, float half, float by, float seconds, float power = 1.2f) => new(false, new Vector2(x, y), Vector2.up, length, half, power, by, seconds, default);

        /// <summary>Grows up from the ground at the height y.</summary>
        public static ScenePiece Plant(float x, float y, float length, float half, float by, float seconds, float power = 1.5f) => new(false, new Vector2(x, y), Vector2.down, length, half, power, by, seconds, default);

        /// <summary>A branch from x, y to its tip.</summary>
        public static ScenePiece Branch(float x, float y, float tipX, float tipY, float half, float by, float seconds, float power = 1.4f)
        { var way = new Vector2(tipX - x, tipY - y); return new(false, new Vector2(x, y), way, way.magnitude, half, power, by, seconds, default); }

        /// <summary>Rides on water or hovers: "aside" and "up" pixels around its place, and tilts by some degrees.</summary>
        public static ScenePiece Float(float x, float y, float radius, float aside, float up, float seconds, float degrees = 0f) =>
            new(true, new Vector2(x, y), Vector2.up, radius, 0f, 1f, degrees, seconds, new Vector2(aside, up));

        /// <summary>The mirror image of what hovers over water: goes along to the side, but down when that goes up, and turns the other way.</summary>
        public static ScenePiece Mirror(int of, float x, float y, float radius, float aside, float up) => new(Float(x, y, radius, aside, up, 1f), 0f, 0f, of);

        /// <summary>A ship: it rolls some degrees around x in the water line, with "rise" up and down, and has a mirror image in the water.</summary>
        public static ScenePiece Ship(float x, float water, float keel, float radius, float degrees, float seconds, float rise) =>
            new(new ScenePiece(true, new Vector2(x, water), Vector2.up, radius, 0f, 1f, degrees, seconds, new Vector2(0f, rise)), water, keel);

        /// <summary>Where it is at this moment: how far it has turned (degrees) or bent (pixels at the tip), and how far it was carried.</summary>
        public (float by, Vector2 aside) Now(float t, int seed)
        {
            // Each has its own beat, but the wind is the same for all: in a gust everything goes a little farther.
            float own = seed * 2.399f, beat = t * Mathf.PI * 2f / (Seconds * (1f + .07f * (seed % 4))), wind = SceneLight.Wander(t * .19f + Root.x * .0004f, 700);
            if (Water > 0f) // two swells of different length, so no roll is like the last one
                return (By * (.66f * Mathf.Sin(beat) + .34f * Mathf.Sin(beat * .57f + 1.1f)), new Vector2(0f, Aside.y * Mathf.Sin(beat * .79f + .6f)));
            float swing = Turns ? Mathf.Sin(beat + own) * (.55f + .45f * wind) : (.62f * Mathf.Sin(beat + own) + .38f * Mathf.Sin(beat * .43f + own * 1.7f)) * (.45f + .55f * wind) + .3f * (wind - .5f);
            return (By * swing, new Vector2(Aside.x * Mathf.Sin(beat * .5f + own), Aside.y * Mathf.Sin(beat + own * 1.3f)));
        }

        /// <summary>A point of the thing, where it is now.</summary>
        public Vector2 Carried(Vector2 point, float t, int seed)
        {
            if (!Turns) return point;
            var (by, aside) = Now(t, seed);
            float sin = Mathf.Sin(by * Mathf.Deg2Rad), cos = Mathf.Cos(by * Mathf.Deg2Rad);
            Vector2 far = point - Root;
            return Root + aside + new Vector2(cos * far.x - sin * far.y, sin * far.x + cos * far.y);
        }
    }

    /// <summary>Mist that passes in front of a part of the picture, or rays of light that fall through water.</summary>
    public readonly struct SceneVeil
    {
        public readonly Vector4 A, B, C;
        private SceneVeil(Vector4 a, Vector4 b, Color colour) { A = a; B = b; C = colour; }
        public static SceneVeil Mist(float speed, float wide, float strength, Color colour, float from = .42f, float full = .8f, float cell = 2f) =>
            new(new Vector4(1f, speed, 1f / wide, strength), new Vector4(from, full, 0f, cell), colour);
        public static SceneVeil Rays(float speed, float wide, float strength, Color colour, float slant = .5f, float cell = 2f) =>
            new(new Vector4(2f, speed, 1f / wide, strength), new Vector4(slant, 0f, 0f, cell), colour);
        public SceneVeil Stronger(float by) => new(new Vector4(A.x, A.y, A.z, A.w * by), B, C);
    }

    /// <summary>Rain far away that falls out of a cloud. It is seen only where SceneMasks.txt says "open", so never before a thing.</summary>
    public readonly struct SceneRain
    {
        public readonly Vector4 A, B, C;

        /// <param name="left">Where it begins and ends across, along the cloud's lower edge.</param>
        /// <param name="top">A line that lies inside of the cloud all the way: the cloud hides the beginning of the rain.</param>
        /// <param name="slant">How far it leans to the left on its way, for each pixel it falls.</param>
        /// <param name="cloud">Which zone the cloud is: the rain drifts with it.</param>
        public SceneRain(float left, float right, float top, float horizon, float slant, float speed, float strength, Color colour, int cloud)
        {
            A = new Vector4(left, right, top, horizon);
            B = new Vector4(slant, speed, strength, cloud);
            C = colour;
        }
    }

    /// <summary>
    /// What flies across a night sky. Over the lagoon a comet: every 5 to 9 seconds it crosses a good part of the sky, and some small shooting
    /// stars fly in between. Elsewhere only the small ones, every 4 to 9 seconds, now and then a second one right after the first.
    /// They are seen only where SceneMasks.txt says "open". Nothing is kept about them: when and where they fly follows from the time alone.
    /// </summary>
    public readonly struct SceneStars
    {
        /// <summary>As many can fly at once.</summary>
        public const int Most = 2;

        public readonly Rect From;
        public readonly float Horizon, Mirrored, Size;
        public readonly Color Colour;
        public readonly bool IsComet;

        /// <param name="from">Where they begin. They fly to the lower left.</param>
        /// <param name="horizon">The line at which water mirrors them; the lower edge of the picture where there is none.</param>
        /// <param name="colour">The comet's tail and glow; clear where only small white stars fly.</param>
        /// <param name="size">1 in a picture 768 pixels wide.</param>
        public SceneStars(Rect from, float horizon, float mirrored = 0f, Color colour = default, float size = 1f)
        { From = from; Horizon = horizon; Mirrored = mirrored; Colour = colour; Size = size; IsComet = colour.a > 0f; }

        /// <summary>How many fly now. For each: head and direction; length of the tail, light, size of the head and how much it glows.</summary>
        public int Now(float t, Vector4[] a, Vector4[] b)
        {
            // Each has its share of the hour and begins in the first seconds of it, so the time between two of them changes.
            float share = IsComet ? 3600f / 514f : 3600f / 554f, loose = IsComet ? 1.99f : 2.49f;
            int turn = Mathf.FloorToInt(t / share), flying = 0;
            float since = t - turn * share, begin = loose * SceneLife.Chance(turn, 1, 201);
            Fly(this, since - begin, IsComet, 0);
            if (IsComet) { if (SceneLife.Chance(turn, 2, 201) < .6f) Fly(this, since - 4.6f - 1.3f * SceneLife.Chance(turn, 3, 201), false, 1); }
            else if (SceneLife.Chance(turn, 2, 201) < .22f) Fly(this, since - begin - .35f - .45f * SceneLife.Chance(turn, 3, 201), false, 1);
            return flying;

            void Fly(in SceneStars sky, float age, bool comet, int second)
            {
                float Any(int what, float least, float most) => Mathf.Lerp(least, most, SceneLife.Chance(turn, what + 20 * second, 203));
                float life = comet ? Any(1, 1.6f, 2f) : Any(1, .8f, 1.1f), way = age / life;
                if (way <= 0f || way >= 1f) return;
                float angle = (comet ? Any(2, 34f, 37f) : Any(2, 27f, 35f)) * Mathf.Deg2Rad, far = way * sky.Size * (comet ? Any(3, 270f, 340f) : Any(3, 170f, 300f));
                var along = new Vector2(-Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 head = new Vector2(Any(4, sky.From.xMin, sky.From.xMax), Any(5, sky.From.yMin, sky.From.yMax)) + along * far;
                float light = (comet ? 1f : sky.IsComet ? Any(6, .4f, .8f) : Any(6, .65f, 1.1f)) * Mathf.SmoothStep(0f, 1f, way / .18f) * Mathf.SmoothStep(0f, 1f, (1f - way) / .35f);
                a[flying] = new Vector4(head.x, head.y, along.x, along.y);
                b[flying++] = new Vector4(Mathf.Min(far, sky.Size * (comet ? Any(7, 78f, 90f) : Any(7, 40f, 75f))), light, comet ? 1.45f * sky.Size : Mathf.Max(.7f, sky.Size) * Any(8, .7f, 1f), comet ? 1f : 0f);
            }
        }
    }

    /// <summary>All that moves inside one picture.</summary>
    public sealed class LivingScene
    {
        public const int MostZones = 11, MostLights = 24, MostPieces = 30, MostPainted = 24, Bands = 16;
        /// <summary>The one number for the whole picture: 1 as below, .5 half as lively, 1.5 livelier.</summary>
        public float Strength = 1f;
        /// <summary>A painted pixel, counted in the file's pixels.</summary>
        public float Cell = 1f;
        /// <summary>A house or another thing with nothing around it.</summary>
        public bool HasHoles;
        /// <summary>The parts 1, 2, 3 ... of the mask.</summary>
        public MoveZone[] Zones = System.Array.Empty<MoveZone>();
        /// <summary>The things that swing and bend, in the order of their numbers in SceneMasks.txt. Later ones lie in front.</summary>
        public ScenePiece[] Pieces = System.Array.Empty<ScenePiece>();
        public SceneLight[] Lights = System.Array.Empty<SceneLight>();
        /// <summary>One or two; the mask says where each passes.</summary>
        public SceneVeil[] Veils = System.Array.Empty<SceneVeil>();
        public SceneRain? Rain;
        public SceneStars? Stars;

        /// <summary>
        /// The picture in 16 bands from top to bottom, and what can reach into each: the first light and the one after the last, the same for the
        /// painted lights; then the same for the pieces. A place of the picture looks only at these, so many lanterns cost little.
        /// </summary>
        public (Vector4[] lights, Vector4[] pieces) Reaches(float height)
        {
            var lights = new Vector4[Bands];
            var pieces = new Vector4[Bands];
            const float carried = 30f; // farther than anything swings or drifts
            for (int band = 0; band < Bands; band++)
            {
                float top = band * height / Bands - carried, bottom = (band + 1) * height / Bands + carried;
                var (first, last) = Within(Lights.Length, i => (Lights[i].At.y, Lights[i].Radius));
                var painted = System.Array.FindAll(Lights, light => light.Reach > 0f);
                var (firstPainted, lastPainted) = Within(Mathf.Min(painted.Length, MostPainted), i => (painted[i].At.y, painted[i].Reach));
                var (firstPiece, lastPiece) = Within(Pieces.Length, i => (Pieces[i].Root.y, Pieces[i].Water > 0f ? height : Pieces[i].Length + Pieces[i].Half));
                lights[band] = new Vector4(first, last, firstPainted, lastPainted);
                pieces[band] = new Vector4(firstPiece, lastPiece, 0f, 0f);

                (int, int) Within(int count, System.Func<int, (float at, float far)> place)
                {
                    int from = count, to = 0;
                    for (int i = 0; i < count; i++)
                    {
                        var (at, far) = place(i);
                        if (at + far < top || at - far > bottom) continue;
                        from = Mathf.Min(from, i);
                        to = i + 1;
                    }
                    return (Mathf.Min(from, to), to);
                }
            }
            return (lights, pieces);
        }

        /// <summary>A light and a piece as the shader wants them at this moment.</summary>
        public Vector4 LightNow(int i, float t)
        {
            var light = Lights[i];
            var at = light.Piece > 0 ? Pieces[light.Piece - 1].Carried(light.At, t, light.Piece - 1) : light.At;
            return new Vector4(at.x, at.y, light.Radius, light.Now(t, i) * Strength);
        }
        /// <summary>Where the light hangs now, without its strength.</summary>
        public Vector2 PlaceNow(int i, float t) => Lights[i].Piece > 0 ? Pieces[Lights[i].Piece - 1].Carried(Lights[i].At, t, Lights[i].Piece - 1) : Lights[i].At;
        public Vector4 PieceNow(int i, float t)
        {
            int mirrored = Pieces[i].MirrorOf;
            var (by, aside) = mirrored > 0 ? Pieces[mirrored - 1].Now(t, mirrored - 1) : Pieces[i].Now(t, i);
            if (mirrored > 0) (by, aside) = (-by, new Vector2(aside.x, -aside.y));
            (by, aside) = (by * Strength, aside * Strength);
            return Pieces[i].Turns ? new Vector4(Mathf.Sin(by * Mathf.Deg2Rad), Mathf.Cos(by * Mathf.Deg2Rad), aside.x, aside.y) : new Vector4(by, 0f, 0f, 0f);
        }
    }

    /// <summary>
    /// How the big pictures of the skill pages come alive, by the picture's file name. The pictures themselves are never touched: a
    /// mask of the same name in Resources/Pachari/Scenes says which part is meant (made from Editor/SceneMasks.txt), and these are its movements.
    /// </summary>
    public static partial class LivingScenes
    {
        private static readonly Dictionary<string, LivingScene> Scenes = new();

        static LivingScenes()
        {
            foreach (var part in new[] { Examples, Waters, Skills, Town, Houses })
                foreach (var (name, scene) in part) Scenes.Add(name, scene);
        }

        // No fields: the pictures in the other files are made in no fixed order.
        private static Color Fire => new(1f, .42f, .12f);
        private static Color Lamp => new(1f, .62f, .26f);
        private static Color Teal => new(.2f, .95f, .8f);
        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f).linear;

        private static readonly Dictionary<string, LivingScene> Examples = new()
        {
            ["smithing"] = new LivingScene
            {
                Cell = 5.3333f,
                Zones = new[]
                {
                    MoveZone.Flame(286f, 390f, 2.4f, 7f, 2.6f, 2.6f, 7f, .35f),                // the forge
                    MoveZone.Flame(213f, 266f, 1.6f, 5.5f, 3.4f, 2f, 5f, .3f),                  // the torch on the left
                    MoveZone.Shine(.5f, .9f, 18f, 14f, .55f, .02f, .2f),                       // the coals under the flames
                    MoveZone.Water(655f, 760f, 0f, 0f, 1.5f, 190f, 26f, 14f, .5f, .7f, Rgb(120, 60, 24)), // the trough
                    MoveZone.Flow(0f, 60f, 70f, 36f, 60f, .9f, Rgb(52, 62, 84)),               // the water that runs over its edge
                    MoveZone.Shine(.12f, 0f, 46f, 200f, .5f, .1f, .5f),                        // the hot end of the anvil
                    MoveZone.Shine(.4f, -1.1f, 11f, 11f, .9f, .02f, .14f),                     // the sparks over it
                },
                Lights = new[]
                {
                    new SceneLight(LightKind.Fire, 1362f, 370f, 640f, 1f, Fire), new SceneLight(LightKind.Fire, 92f, 262f, 380f, .9f, Fire),
                    new SceneLight(LightKind.Fire, 380f, 960f, 300f, .5f, Fire, 0f), new SceneLight(LightKind.Fire, 1230f, 920f, 300f, .5f, Fire, 0f),
                },
            },
        };

        /// <summary>How this picture moves; null for one nobody wrote anything for.</summary>
        public static LivingScene For(string picture) => !string.IsNullOrEmpty(picture) && Scenes.TryGetValue(picture, out var scene) ? scene : null;

        public static IEnumerable<string> Pictures => Scenes.Keys;
    }
}
