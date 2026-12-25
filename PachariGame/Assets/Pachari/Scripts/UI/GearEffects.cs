using System.Collections.Generic;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>What lives in a weapon or a piece of armor. The shader counts in this order.</summary>
    public enum GearGlow { Shine, Fire, Frost, Storm, Shadow }

    /// <summary>
    /// What a special weapon or piece of armor does, and where. Places are counted in 256ths of the picture's height from its top left corner,
    /// so they are the pixels of an item picture.
    /// </summary>
    public sealed class GearEffect
    {
        public GearGlow Kind { get; private set; }
        /// <summary>The light, and its hottest part.</summary>
        public Color Colour { get; private set; }
        public Color Bright { get; private set; }
        /// <summary>The painted colour that glows, at its brightest. How far from it a colour may be is its alpha.</summary>
        public Color Key { get; private set; }
        /// <summary>The lines the living part follows (a blade, two limbs of a bow), and how far to each side it reaches.</summary>
        public Vector2[][] Lines { get; private set; }
        public float Width { get; private set; }
        /// <summary>From where to where the shine runs or the rime creeps.</summary>
        public Vector2 From { get; private set; }
        public Vector2 To { get; private set; }
        /// <summary>Fire: how much of its glow comes from below and climbs from From to To (0 to 1).</summary>
        public float Climb { get; private set; }
        /// <summary>Shine: only what has the painted colour of Key takes it, not the leather beside it; and no star where it ends.</summary>
        public bool OnlyKey { get; private set; }
        public bool NoStar { get; private set; }
        /// <summary>Where mist or smoke comes loose; along the first line when nothing is said.</summary>
        public Vector2[] Rim { get; private set; }
        /// <summary>A bow's string; without one both ends are the same.</summary>
        public Vector4 Cord { get; private set; }
        public float Strength { get; private set; } = 1f;
        /// <summary>Size of one painted square: sparks are as large.</summary>
        public float Grain { get; private set; } = 2f;

        /// <summary>Only the legendary ones flare when they hit.</summary>
        public bool Flares => Kind != GearGlow.Shine;

        private static GearEffect Make(GearGlow kind, Color colour, Color bright, Color key, float width, Vector2[][] lines) => new()
        { Kind = kind, Colour = colour, Bright = bright, Key = key, Width = width, Lines = lines, Rim = lines[0], From = lines[0][0], To = lines[0][^1] };

        public static GearEffect Shine(float width, params Vector2[][] lines) => Make(GearGlow.Shine, new(.8f, .8f, 1f), new(.96f, .95f, 1f), Color.white, width, lines);
        public static GearEffect Fire(float width, params Vector2[][] lines) => Make(GearGlow.Fire, new(1f, .36f, .05f), new(1f, .84f, .36f), new(1f, .4f, .05f, .26f), width, lines);
        public static GearEffect Frost(float width, params Vector2[][] lines) => Make(GearGlow.Frost, new(.45f, .78f, 1f), new(.9f, .97f, 1f), new(.25f, .7f, 1f, .5f), width, lines);
        public static GearEffect Storm(float width, params Vector2[][] lines) => Make(GearGlow.Storm, new(.2f, .5f, 1f), new(.85f, .95f, 1f), new(.15f, .45f, 1f, .5f), width, lines);

        /// <summary>Smoke in Colour, stars in Bright; Runs begins at the piece's one big star.</summary>
        public static GearEffect Shadow(float width, params Vector2[][] lines) => Make(GearGlow.Shadow, new(.36f, .23f, .58f), new(.72f, .82f, 1f), new(.25f, .45f, 1f, .5f), width, lines);

        public GearEffect Runs(float x0, float y0, float x1, float y1) { From = new(x0, y0); To = new(x1, y1); return this; }
        public GearEffect String(float x0, float y0, float x1, float y1) { Cord = new(x0, y0, x1, y1); return this; }
        public GearEffect Colours(Color colour, Color bright, Color key) { Colour = colour; Bright = bright; Key = key; return this; }
        public GearEffect Climbs(float share) { Climb = share; return this; }
        /// <summary>For a shine over a whole piece of armor: only over its metal, and without the star at the tip.</summary>
        public GearEffect OnMetal(Color metal) { Key = metal; OnlyKey = NoStar = true; return this; }
        public GearEffect Smokes(Vector2[] rim) { Rim = rim; return this; }
        public GearEffect Strong(float strength) { Strength = strength; return this; }
        public GearEffect Squares(float grain) { Grain = grain; return this; }

        /// <summary>The place after a share of one of its lines, and the direction across it.</summary>
        public (Vector2 at, Vector2 across) Along(int line, float share) => Along(Lines[line], share);

        public static (Vector2 at, Vector2 across) Along(Vector2[] points, float share)
        {
            float whole = 0f;
            for (int i = 1; i < points.Length; i++) whole += (points[i] - points[i - 1]).magnitude;
            float left = Mathf.Clamp01(share) * whole;
            for (int i = 1; ; i++)
            {
                var way = points[i] - points[i - 1];
                float length = way.magnitude;
                if (left > length && i < points.Length - 1) { left -= length; continue; }
                way /= length;
                return (points[i - 1] + way * Mathf.Min(left, length), new Vector2(-way.y, way.x));
            }
        }
    }

    /// <summary>The special weapons and pieces of armor by the name of their picture. A new one is one line, measured on the picture.</summary>
    public static class GearEffects
    {
        private static Vector2[] Line(params float[] at)
        {
            var points = new Vector2[at.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(at[2 * i], at[2 * i + 1]);
            return points;
        }

        private static readonly Dictionary<string, GearEffect> All = new()
        {
            ["item_moonfang_blade"] = GearEffect.Shine(19f, Line(92, 169, 130, 143, 165, 115, 195, 80, 213, 50, 220, 21)).Strong(1.35f),
            ["item_cinderhorn_greatsword"] = GearEffect.Fire(36f, Line(91, 168, 150, 104, 200, 58, 247, 11)),
            ["item_winterbite"] = GearEffect.Frost(34f, Line(218, 15, 218, 45, 208, 80, 195, 108, 172, 136)).Runs(238, 75, 165, 60).Smokes(Line(240, 50, 238, 80, 222, 108, 200, 118, 170, 138, 176, 110, 183, 88)),
            ["item_galeshriek_bow"] = GearEffect.Storm(16f, Line(80, 100, 95, 66, 125, 45, 160, 38, 190, 48, 220, 34), Line(58, 154, 44, 178, 35, 200, 32, 222)).String(217, 47, 43, 223),
            ["item_phoenix_leather_body"] = GearEffect.Fire(92f, Line(128, 225, 128, 30)).Colours(new(1f, .36f, .05f), new(1f, .86f, .4f), new(1f, .62f, .1f, .36f)).Climbs(1f).Strong(.9f),
            ["item_worldheart_chestplate"] = GearEffect.Shadow(118f, Line(128, 30, 128, 225)).Runs(114, 96, 128, 225)
                .Smokes(Line(156, 32, 98, 34, 76, 35, 29, 79, 24, 133, 56, 135, 66, 162, 56, 195, 56, 219, 113, 226, 189, 219, 178, 162, 187, 133, 229, 140, 231, 81, 185, 35, 156, 32)), // Nightfall Chestplate
            ["item_silver_chestplate"] = GearEffect.Shine(118f, Line(128, 30, 128, 225)).Runs(40, 50, 215, 215).OnMetal(new(1f, .94f, .95f, .4f)).Strong(.6f),
        };

        public static IEnumerable<string> Pictures => All.Keys;

        /// <summary>What lives in this picture; null for the many that are ordinary.</summary>
        public static GearEffect For(string picture) => picture != null && All.TryGetValue(picture, out var effect) ? effect : null;
    }
}
