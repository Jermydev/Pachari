using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>What lives in a weapon or a piece of armor. The shader counts in this order.</summary>
    public enum GearGlow { Shine, Fire, Frost, Storm, Shadow, Light, Heart, Glint }

    /// <summary>What comes loose from it, in small squares (GearAir).</summary>
    public enum GearLoose { None, Embers, Crystals, Motes, Stars, Glimmers, Sand, Snow, Leaves, Sparks }

    /// <summary>
    /// What a special weapon or piece of armor does, and where: one line of gear_effects.txt. Places are counted in 256ths of the picture's height
    /// from its top left corner, so they are the pixels of an item picture.
    /// </summary>
    public sealed class GearEffect
    {
        public string Item { get; private set; }
        /// <summary>Big and alive, or only a quiet gleam. It says how a piece looks and nothing else: it is not ItemDefinition.GearRarity, which decides finds, prices and falls.</summary>
        public bool IsBig { get; private set; }
        /// <summary>The set of four this armor belongs to: in the worn slots it lives only when all four are worn. Null for all others.</summary>
        public string Set { get; private set; }

        public GearGlow Kind { get; private set; }
        public GearLoose Loose { get; private set; }
        public bool Smokes { get; private set; }
        /// <summary>How close together its wisps are; the closer, the thinner each one is.</summary>
        public float Smoke { get; private set; } = 1f;
        /// <summary>A veil of cold air under it, and a trail when it swings.</summary>
        public bool IsCold { get; private set; }
        /// <summary>Roots come out from behind its rim.</summary>
        public bool HasRoots { get; private set; }

        /// <summary>The light, and its hottest part.</summary>
        public Color Colour { get; private set; }
        public Color Bright { get; private set; }
        /// <summary>The painted colour that glows, at its brightest. How far from it a colour may be is its alpha.</summary>
        public Color Key { get; private set; }
        /// <summary>The lines the living part follows (a blade, two limbs of a bow, the veins of a feather), and how far to each side it reaches.</summary>
        public Vector2[][] Lines { get; private set; }
        public float Width { get; private set; } = Whole;
        /// <summary>From where to where the shine runs, the rime creeps or the glow climbs; for shadow the piece's one or two big stars, for a heart its middle.</summary>
        public Vector2 From { get; private set; }
        public Vector2 To { get; private set; }
        /// <summary>Shadow without a painted big star: nothing is lit as one.</summary>
        public bool IsStarless { get; private set; }
        /// <summary>Fire: how much of its glow comes from below and climbs from From to To (0 to 1). Frost and storm: how strong a light moves in it all the time. Running light: how much a hit lights up the rest of it.</summary>
        public float Climb { get; private set; }
        /// <summary>Shine: only what has the painted colour of Key takes it, not the leather beside it.</summary>
        public bool OnlyKey { get; private set; }
        /// <summary>Where mist, smoke or roots are; along the first line when nothing is said.</summary>
        public Vector2[] Rim { get; private set; }
        /// <summary>Light: where it wells up. From there it runs along whatever is painted in the colour of Key.</summary>
        public Vector2[] Wells { get; private set; }
        /// <summary>Where small stars flash up, one or two at a time.</summary>
        public Vector2[] Glints { get; private set; } = Array.Empty<Vector2>();
        /// <summary>A bow's string; without one both ends are the same.</summary>
        public Vector4 Cord { get; private set; }
        public float Strength { get; private set; } = 1f;
        /// <summary>How much stronger or weaker its light is in the small form of a bank or a list, where the one on a dark piece would not be seen.</summary>
        public float Small { get; private set; } = 1f;
        /// <summary>Size of one painted square: sparks are as large.</summary>
        public float Grain { get; private set; } = 2f;

        /// <summary>A width that takes in the whole picture, and the most that things come loose to the side of a line.</summary>
        public const float Whole = 400f, Widest = 118f;
        /// <summary>It has the veins of a leaf or a feather, not one or two long limbs.</summary>
        public bool HasVeins => Lines.Length > 2;
        /// <summary>Only what lies along its lines glows, not the same colour elsewhere: a buckle, a guard.</summary>
        public bool OnlyAlongLines => HasVeins || Kind is GearGlow.Light or GearGlow.Glint;

        /// <summary>One line: id, "rare" or "legendary", the name of the effect, then what was measured on the picture.</summary>
        internal static GearEffect Read(string line)
        {
            var words = line.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 4) throw new FormatException("too short: " + line);
            var effect = new GearEffect { Item = words[0], IsBig = words[1] == "legendary" };
            if (!effect.IsBig && words[1] != "rare") throw new FormatException($"{words[0]}: {words[1]} is no grade");
            effect.Be(words[2]);
            var lines = new List<Vector2[]>();
            for (int i = 3; i < words.Length;)
            {
                string word = words[i++];
                var n = new List<float>();
                while (i < words.Length && float.TryParse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float number)) { n.Add(number); i++; }
                switch (word)
                {
                    case "set": effect.Set = words[i++]; break;
                    case "line": lines.Add(Points(n)); break;
                    case "wide": effect.Width = n[0]; break;
                    case "runs": (effect.From, effect.To) = (new(n[0], n[1]), new(n[2], n[3])); break;
                    case "starless": effect.IsStarless = true; break;
                    case "string": effect.Cord = new(n[0], n[1], n[2], n[3]); break;
                    case "rim": effect.Rim = Points(n); break;
                    case "wells": effect.Wells = Points(n); break;
                    case "glints": effect.Glints = Points(n); break;
                    case "glows": effect.Key = new(n[0], n[1], n[2], n[3]); break;
                    case "colour": effect.Colour = new(n[0], n[1], n[2]); break;
                    case "bright": effect.Bright = new(n[0], n[1], n[2]); break;
                    case "strong": effect.Strength = n[0]; break;
                    case "small": effect.Small = n[0]; break;
                    case "climbs": effect.Climb = n[0]; break;
                    case "smoke": effect.Smoke = n[0]; break;
                    case "grain": effect.Grain = n[0]; break;
                    case "loose": effect.Loose = (GearLoose)Enum.Parse(typeof(GearLoose), words[i++], true); break;
                    default: throw new FormatException($"{effect.Item}: {word} is not known");
                }
            }
            if (lines.Count == 0) lines.Add(new Vector2[] { new(128, 30), new(128, 225) });
            effect.Lines = lines.ToArray();
            effect.Rim ??= lines[0];
            if (effect.IsStarless) effect.From = effect.To = new(-1000f, -1000f); // so far away that the shader finds no place for one
            else if (effect.To == default) (effect.From, effect.To) = (lines[0][0], lines[0][^1]);
            effect.Wells ??= effect.Kind == GearGlow.Light ? new[] { effect.From } : Array.Empty<Vector2>();
            return effect;
        }

        private static Vector2[] Points(List<float> n)
        {
            if (n.Count < 2 || n.Count % 2 != 0) throw new FormatException("points come in pairs: " + string.Join(" ", n));
            return Enumerable.Range(0, n.Count / 2).Select(i => new Vector2(n[2 * i], n[2 * i + 1])).ToArray();
        }

        private void Be(string name)
        {
            void Is(GearGlow kind, GearLoose loose, Color colour, Color bright, Color key) => (Kind, Loose, Colour, Bright, Key) = (kind, loose, colour, bright, key);
            Color violet = new(.55f, .2f, 1f), pale = new(.93f, .86f, 1f), gold = new(1f, .62f, .16f), sun = new(1f, .93f, .62f);
            switch (name)
            {
                // The quiet ones: a band of light now and then over what has the colour, or a colour that breathes faintly.
                case "shine": Is(GearGlow.Shine, GearLoose.None, new(.8f, .8f, 1f), new(.96f, .95f, 1f), Color.white); break;
                case "metal": Is(GearGlow.Shine, GearLoose.None, new(.8f, .8f, 1f), new(.96f, .95f, 1f), Color.white); OnlyKey = true; break;
                case "glint": Is(GearGlow.Glint, GearLoose.None, gold, sun, new(1f, .7f, .2f, .4f)); break;

                case "fire": Is(GearGlow.Fire, GearLoose.Embers, new(1f, .36f, .05f), new(1f, .84f, .36f), new(1f, .4f, .05f, .26f)); break;
                case "ice": Is(GearGlow.Frost, GearLoose.Crystals, new(.45f, .78f, 1f), new(.9f, .97f, 1f), new(.25f, .7f, 1f, .5f)); IsCold = true; break;
                case "frost": Is(GearGlow.Frost, GearLoose.Crystals, new(.45f, .78f, 1f), new(.9f, .97f, 1f), new(.25f, .7f, 1f, .5f)); break;
                case "snowwind": Is(GearGlow.Frost, GearLoose.Snow, new(.45f, .78f, 1f), new(.9f, .97f, 1f), new(.5f, .85f, 1f, .4f)); break;
                case "storm": Is(GearGlow.Storm, GearLoose.None, new(.2f, .5f, 1f), new(.85f, .95f, 1f), new(.15f, .45f, 1f, .5f)); break;
                case "thunder": Is(GearGlow.Storm, GearLoose.Sparks, new(.3f, .55f, 1f), new(.95f, .97f, 1f), new(1f, .75f, .25f, .33f)); break;
                // Smoke in the first colour, stars in the second.
                case "shadow": Is(GearGlow.Shadow, GearLoose.Motes, new(.36f, .23f, .58f), new(.72f, .82f, 1f), new(.25f, .45f, 1f, .5f)); Smokes = true; break;
                case "dusk": Is(GearGlow.Shadow, GearLoose.Motes, new(.34f, .16f, .56f), pale, new(.62f, .2f, 1f, .42f)); Smokes = true; break;
                case "stars": Is(GearGlow.Shadow, GearLoose.Stars, violet, pale, new(.7f, .35f, 1f, .45f)); break;
                case "light": Is(GearGlow.Light, GearLoose.Glimmers, gold, sun, new(1f, .66f, .22f, .36f)); break;
                case "starlight": Is(GearGlow.Light, GearLoose.Glimmers, violet, pale, new(.66f, .12f, 1f, .4f)); break;
                case "eclipse": Is(GearGlow.Light, GearLoose.Motes, new(.34f, .16f, .56f), pale, new(.72f, .4f, 1f, .34f)); Smokes = true; break;
                case "wind": Is(GearGlow.Light, GearLoose.Sand, new(.93f, .72f, .4f), new(1f, .93f, .75f), new(.3f, .95f, .75f, .4f)); break;
                case "thorns": Is(GearGlow.Light, GearLoose.Leaves, new(.45f, .75f, .1f), new(.9f, 1f, .4f), new(.78f, 1f, .2f, .3f)); HasRoots = true; break;
                case "blood": Is(GearGlow.Heart, GearLoose.Glimmers, new(1f, .08f, .06f), new(1f, .55f, .35f), new(1f, .08f, .1f, .34f)); break;
                default: throw new FormatException($"{Item}: there is no effect called {name}");
            }
        }

        /// <summary>The place after a share of one of its lines, and the direction across it.</summary>
        public (Vector2 at, Vector2 across) Along(int line, float share) => Along(Lines[line], share);

        public static (Vector2 at, Vector2 across) Along(Vector2[] points, float share)
        {
            float left = Mathf.Clamp01(share) * Length(points);
            for (int i = 1; ; i++)
            {
                var way = points[i] - points[i - 1];
                float length = way.magnitude;
                if (left > length && i < points.Length - 1) { left -= length; continue; }
                way /= length;
                return (points[i - 1] + way * Mathf.Min(left, length), new Vector2(-way.y, way.x));
            }
        }

        public static float Length(Vector2[] points)
        {
            float whole = 0f;
            for (int i = 1; i < points.Length; i++) whole += (points[i] - points[i - 1]).magnitude;
            return whole;
        }
    }

    /// <summary>
    /// The special weapons and pieces of armor, by the name of their picture. They stand in a text file of their own, Resources Pachari/Frontier/gear_effects.txt:
    /// a new one is one line, measured on its picture. No rule of the game reads it.
    /// </summary>
    public static class GearEffects
    {
        private const string File = "Pachari/Frontier/gear_effects", Before = "item_";
        private static Dictionary<string, GearEffect> all;

        private static Dictionary<string, GearEffect> All => all ??= Read(Resources.Load<TextAsset>(File).text);

        internal static Dictionary<string, GearEffect> Read(string text) =>
            text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').Select(GearEffect.Read).ToDictionary(e => Before + e.Item);

        public static IReadOnlyCollection<GearEffect> Everyone => NewMauls.IsOn ? All.Values : All.Values.Where(e => !NewMauls.Hides(e.Item)).ToList();

        /// <summary>What lives in this picture; null for the many that are ordinary.</summary>
        public static GearEffect For(string picture) => picture != null && All.TryGetValue(picture, out var effect) ? effect : null;

        // The name of a picture is a new string each time it is asked for, and a bank asks for hundreds.
        private static readonly Dictionary<Texture2D, GearEffect> known = new();
        /// <summary>The same for the picture itself: the answer is kept.</summary>
        public static GearEffect For(Texture2D picture)
        {
            if (picture == null) return null;
            if (!known.TryGetValue(picture, out var effect)) known[picture] = effect = For(picture.name);
            return effect;
        }

        public static GearEffect For(ItemDefinition item) => item != null ? For(item.Icon) : null;

        /// <summary>Whether a worn piece lives: the armor of the last three sets only when all four pieces of it are worn, everything else by itself.</summary>
        public static bool LivesWorn(ItemDefinition item, IEnumerable<ItemDefinition> worn) =>
            For(item) is { } effect && (effect.Set == null || worn.Select(w => For(w)).Where(e => e?.Set == effect.Set).Select(e => e.Item).Distinct().Count() == SetPieces);

        public const int SetPieces = 4;
    }
}
