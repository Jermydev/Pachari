using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the masks that say which part of a background moves how (see LivingScenes) out of Editor/SceneMasks.txt. Run it again after
    /// a change there, or when a picture was painted anew. The pictures themselves are only read.
    /// A mask holds the part's number in red (times 17), how strongly it moves there in green, and where mist or rays pass in blue
    /// (up to 127 the first veil, from 128 the second). Where its alpha is 0 nothing lies before the sky: there it rains or stars fly.
    /// Things that swing or bend are cut out: a second picture holds what is seen when they are aside (filled in from around them), and in
    /// its alpha (times 8) which piece a pixel belongs to. Both lie packed in one file, Scenes/....bytes (SceneMaskFile). To look at them:
    /// Tools > Pachari > Show scene masks.
    /// </summary>
    public static class SceneMaskPainter
    {
        public const string Folder = "Assets/Pachari/Resources/Pachari/Scenes/", Recipes = "Assets/Pachari/Editor/SceneMasks.txt";
        private static readonly string[] PictureFolders = { "Assets/Pachari/Resources/Pachari/Backdrops/", "Assets/Pachari/Art/SkillBackdrops/", "Assets/Pachari/Resources/Pachari/Frontier/", "Assets/Pachari/Resources/Pachari/Dungeons/", "Assets/Pachari/Resources/Pachari/Town/", "Assets/Pachari/TownArt/Houses/" };

        /// <summary>What lies around a house while it is looked at here: as dark as the grass of the town.</summary>
        private static readonly Color32 Nothing = new(30, 45, 25, 255);

        /// <summary>The picture before that dark ground. A picture without holes stays as it is.</summary>
        public static Color32[] Backed(Color32[] picture) => picture.Select(p => p.a == 255 ? p : (Color32)Color.Lerp(Nothing, new Color32(p.r, p.g, p.b, 255), p.a / 255f)).ToArray();

        /// <summary>One picture's lines.</summary>
        public sealed class Recipe
        {
            public string Name;
            public int Width, Height, Step;
            public readonly List<string> Lines = new();
            /// <summary>Drawn in fine soft pixels: what is behind a thing is mixed from all around, and its outline is taken as it stands here. A small picture, or one with the line "soft".</summary>
            public bool IsFine => Width <= 1000 || IsSoft;
            /// <summary>Painted without hard pixels: behind a thing the colours around it run into each other softly.</summary>
            public bool IsSoft => Lines.Contains("soft");
        }

        [MenuItem("Tools/Pachari/Paint scene masks")]
        public static void PaintAll()
        {
            foreach (var recipe in Read(File.ReadAllLines(Recipes)))
            {
                string file = PictureFolders.Select(f => f + recipe.Name + ".png").First(File.Exists);
                var picture = new Texture2D(2, 2);
                picture.LoadImage(File.ReadAllBytes(file));
                if (picture.width != recipe.Width || picture.height != recipe.Height) throw new InvalidDataException($"{recipe.Name} is {picture.width}x{picture.height} now: its mask has to be drawn again");
                var pixels = Backed(Upside(picture.GetPixels32(), recipe.Width));
                UnityEngine.Object.DestroyImmediate(picture);
                string packed = Packed(recipe.Name), stamp = Stamp(recipe);
                int across = (recipe.Width + recipe.Step - 1) / recipe.Step;
                Color32[] behind = null;
                if (recipe.Lines.Any(l => l.StartsWith("piece ")))
                {
                    // Filling in what is behind takes long: only when something changed.
                    using var old = File.Exists(packed) ? SceneMaskFile.Unpack(File.ReadAllBytes(packed)) : null;
                    behind = old != null && old.Stamp == stamp && old.BehindSize.x > 0 ? old.Behind.Reinterpret<Color32>(1).ToArray() : Upside(PaintBehind(recipe, pixels), recipe.Width);
                }
                var bytes = SceneMaskFile.Pack(stamp, Upside(Paint(recipe, pixels, behind != null && LivingScenes.For(recipe.Name).HasHoles ? Upside(behind, recipe.Width) : null), across), across, behind, recipe.Width);
                if (File.Exists(packed) && bytes.AsSpan().SequenceEqual(File.ReadAllBytes(packed))) continue;
                File.WriteAllBytes(packed, bytes);
                AssetDatabase.ImportAsset(packed);
            }
        }

        /// <summary>The file with the mask of a picture and with what is behind its pieces.</summary>
        public static string Packed(string picture) => Folder + picture + SceneMaskFile.Ending;

        /// <summary>Writes all masks as pictures into Temp/SceneMasks, to look at.</summary>
        [MenuItem("Tools/Pachari/Show scene masks")]
        public static void ShowAll()
        {
            string folder = Directory.CreateDirectory("Temp/SceneMasks").FullName;
            foreach (var recipe in Read(File.ReadAllLines(Recipes)))
            {
                using var file = SceneMaskFile.Unpack(File.ReadAllBytes(Packed(recipe.Name)));
                Write(file.MaskSize, file.Mask, recipe.Name);
                if (file.BehindSize.x > 0) Write(file.BehindSize, file.Behind, recipe.Name + "_behind");
            }
            EditorUtility.RevealInFinder(folder);

            void Write(Vector2Int size, Unity.Collections.NativeArray<byte> pixels, string name)
            {
                var picture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                picture.LoadRawTextureData(pixels);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(picture);
            }
        }

        /// <summary>What a picture of things behind was painted from. It is kept in the file, so one sees when it is out of date.</summary>
        public static string Stamp(Recipe recipe)
        {
            const int version = 14; // one more when the painting itself changes
            var scene = LivingScenes.For(recipe.Name);
            string how = string.Join(";", scene.Pieces.Select(p => FormattableString.Invariant($"{p.Turns} {p.Root.x} {p.Root.y} {p.Axis.x} {p.Axis.y} {p.Length} {p.Power} {p.By}")));
            return Hash128.Compute(FormattableString.Invariant($"{version}{(recipe.IsSoft ? " soft" : HasHardPixels(recipe) ? " threads" : "")} {scene.Cell} {how} ") + string.Join("\n", recipe.Lines.Where(l => l.Contains("piece") || l.StartsWith("behind ") || l.StartsWith("close ") || l.StartsWith("sky ") || l == "soft"))).ToString();
        }

        // The houses and grounds of the town are painted softly, thin lines in them have a look of their own (SceneGapCheck.Thin).
        public static bool HasHardPixels(Recipe recipe) => !recipe.IsSoft && LivingScenes.For(recipe.Name)?.HasHoles == false;

        // Unity counts rows from the bottom, the recipes from the top.
        private static Color32[] Upside(Color32[] pixels, int width)
        {
            var turned = new Color32[pixels.Length];
            int height = pixels.Length / width;
            for (int y = 0; y < height; y++) Array.Copy(pixels, y * width, turned, (height - 1 - y) * width, width);
            return turned;
        }

        public static List<Recipe> Read(IEnumerable<string> lines)
        {
            var all = new List<Recipe>();
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words[0] == "picture") all.Add(new Recipe { Name = words[1], Width = int.Parse(words[2]), Height = int.Parse(words[3]), Step = int.Parse(words[4]) });
                else all[^1].Lines.Add(line);
            }
            return all;
        }

        /// <summary>The mask of a picture, both from the top row down.</summary>
        /// <param name="behind">For a house: what PaintBehind made. Blue then says where nothing is behind a thing.</param>
        public static Color32[] Paint(Recipe recipe, Color32[] picture, Color32[] behind = null)
        {
            int w = recipe.Width, h = recipe.Height;
            var zone = new byte[w * h];
            var weight = new float[w * h];
            var veil = new float[w * h];
            var second = new bool[w * h];
            var near = new bool[w * h]; // "near": the mist passes behind it, up to its edge
            var plant = new byte[w * h]; // of a plant that bends: which one
            var open = new bool[w * h]; // the open sky: rain and shooting stars are seen here
            byte plants = 0;
            var feather = Enumerable.Repeat(6f, 16).ToArray();
            float veilFeather = 10f;
            foreach (string line in recipe.Lines)
            {
                int colon = line.IndexOf(':');
                var words = (colon < 0 ? line : line[..colon]).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words[0] == "feather") { feather[int.Parse(words[1])] = Number(words[2]); continue; }
                if (words[0] == "veilfeather") { veilFeather = Number(words[1]); continue; }
                if (words[0].Contains("piece") || words[0] is "soft" or "close" or "sky") continue;
                var ramp = Ramp(words);
                bool grows = words[0] == "zone" && words.Contains("plant");
                if (grows && !words.Contains("same")) plants = checked((byte)(plants + 1));
                var inside = Inside(line[(colon + 1)..], w, h);
                int rule = Array.IndexOf(words, "if");
                if (rule > 0) inside = Fits(words[(rule + 1)..], inside, picture, w, h);
                if (words[0] is "open" or "closed") { for (int i = 0; i < inside.Length; i++) if (inside[i]) open[i] = words[0] == "open"; continue; }
                if (words[0] == "near") { for (int i = 0; i < inside.Length; i++) near[i] |= inside[i]; continue; }
                for (int i = 0; i < inside.Length; i++)
                {
                    if (!inside[i]) continue;
                    if (words[0] == "zone") { zone[i] = byte.Parse(words[1]); weight[i] = ramp(i / w); plant[i] = grows ? plants : (byte)0; }
                    else (veil[i], second[i]) = (words[0].StartsWith("veil") ? ramp(i / w) : 0f, words[0] == "veil2");
                }
            }
            var edge = Distance(w, h, (a, b) => zone[a] != zone[b] || plant[a] != plant[b]);
            var veilEdge = Distance(w, h, (a, b) => veil[a] > 0f != veil[b] > 0f || second[a] != second[b]);
            var wood = InFlames(recipe, picture, zone);
            int step = recipe.Step, across = (w + step - 1) / step, down = (h + step - 1) / step; // a picture can have an odd size
            var mask = new Color32[across * down];
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    int i = y * step * w + x * step;
                    bool still = wood[i] && wood[Math.Min(y * step + step - 1, h - 1) * w + Math.Min(x * step + step - 1, w - 1)];
                    float strong = zone[i] == 0 || still ? 0f : weight[i] * Mathf.Clamp01(edge[i] / feather[zone[i]]);
                    float thick = near[i] ? 0f : veil[i] * Mathf.Clamp01(veilEdge[i] / veilFeather);
                    byte blue = plant[i] > 0 ? plant[i] : (byte)((second[i] ? 128 : 0) + Mathf.RoundToInt(127f * thick));
                    if (behind != null && behind[i].a != 0 && behind[i].r == Nothing.r && behind[i].g == Nothing.g && behind[i].b == Nothing.b) blue = 255;
                    mask[y * across + x] = new Color32((byte)(still ? 0 : zone[i] * 17), (byte)Mathf.RoundToInt(255f * strong), blue, open[i] ? (byte)0 : (byte)255);
                }
            return mask;
        }

        // Logs, coals and the bars of a basket: dark painted pixels at the foot of a fire with flame right above them. They belong to no part, so they
        // stand still and no flame takes its colour from them.
        private static bool[] InFlames(Recipe recipe, Color32[] picture, byte[] zone)
        {
            int w = recipe.Width;
            var found = new bool[zone.Length];
            var scene = LivingScenes.For(recipe.Name);
            for (int number = 1; scene != null && number <= scene.Zones.Length; number++)
            {
                var fire = scene.Zones[number - 1];
                if ((SceneMove)(int)fire.A.x != SceneMove.Flame) continue;
                float size = fire.B.w > .5f ? fire.B.w : scene.Cell, top = fire.C.x, bottom = fire.C.y;
                var begin = new Vector2(fire.C.z, fire.C.w);
                int Row(float y) => Mathf.FloorToInt((y - begin.y) / size);
                int Edge(int cell, float from) => Mathf.CeilToInt(cell * size + from);
                for (int column = Mathf.FloorToInt(-begin.x / size); column * size + begin.x < w; column++)
                {
                    int x = Mathf.FloorToInt((column + .5f) * size + begin.x);
                    bool below = false; // under a flame
                    for (int row = Row(top); row <= Row(bottom) + 2; row++)
                    {
                        int middle = Mathf.FloorToInt((row + .5f) * size + begin.y), at = middle * w + x;
                        if (x < 0 || x >= w || middle < 0 || at >= zone.Length || zone[at] != number) continue;
                        if (picture[at].r > 175 && .3f * picture[at].r + .59f * picture[at].g + .11f * picture[at].b >= 97f) { below = true; continue; }
                        if (!below || middle < Mathf.Lerp(top, bottom, .45f)) { below = false; continue; }
                        for (int py = Math.Max(0, Edge(row, begin.y)); py < Math.Min(recipe.Height, Edge(row + 1, begin.y)); py++)
                            for (int px = Math.Max(0, Edge(column, begin.x)); px < Math.Min(w, Edge(column + 1, begin.x)); px++) found[py * w + px] = true;
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// What is behind the pieces, from the top row down. Where there is no piece it is empty. It is filled in whole painted pixels ("cell" of the
        /// picture's own), each from the two clean places at both ends of its line: rows, boards and beams go on behind the thing.
        /// A painted pixel that a thing covers only in part is replaced as a whole; what of it belongs to no piece has the number 31.
        /// </summary>
        public static Color32[] PaintBehind(Recipe recipe, Color32[] picture)
        {
            int w = recipe.Width;
            var piece = Pieces(recipe, picture, out var rim);
            var scene = LivingScenes.For(recipe.Name);
            Ways(recipe, out var sides);
            var behind = Fill(recipe, picture, piece);
            if (scene == null) return behind;
            // Bits of its outline that the recipe forgot join the thing. Every bit left beside it would be seen as soon as it swings away.
            for (int round = 0; round < 4; round++)
            {
                var forgotten = SceneGapCheck.Crumbs(scene, picture, behind, w, 0f).Where(c => c.Pixels.Any(i => behind[i].a == 0) && c.Pixels.Any(i => SceneGapCheck.Beside(i, w, piece.Length, n => piece[n] == c.Piece))).ToList();
                if (forgotten.Count == 0) break;
                foreach (var crumb in forgotten) foreach (int i in crumb.Pixels) if (piece[i] == 0 && sides[i] != "keep") piece[i] = (byte)crumb.Piece;
                behind = Fill(recipe, picture, piece);
            }
            // While it hangs still, everything looks as it is painted: a bright bit beside the thing that was filled over is a bit of the thing if it is like it, otherwise it comes back.
            for (int round = 0; round < 3; round++)
                for (int i = 0; i < piece.Length; i++)
                {
                    if (piece[i] != 0 || !SceneGapCheck.Lost(picture[i], behind[i])) continue;
                    int thing = 0;
                    if (sides[i] != "keep") SceneGapCheck.Beside(i, w, piece.Length, n => { if (piece[n] != 0 && SceneGapCheck.Apart(picture[n], picture[i]) <= 2 * SceneGapCheck.Alike) thing = piece[n]; return thing != 0; });
                    if (thing != 0) { piece[i] = (byte)thing; behind[i].a = (byte)(thing * 8); }
                    else if (round == 2) behind[i] = default;
                }
            // At its rim, what looks like the wall is the wall: it must not travel along.
            for (int round = 0; round < 5; round++)
            {
                var wall = new List<int>();
                for (int i = 0; i < piece.Length; i++)
                    if (piece[i] != 0 && SceneGapCheck.Beside(i, w, piece.Length, n => piece[n] == 0) && (SceneGapCheck.Apart(picture[i], behind[i]) <= SceneGapCheck.Alike || rim[i] && SceneGapCheck.Beside(i, w, piece.Length, n => piece[n] == 0 && SceneGapCheck.Apart(picture[i], picture[n]) <= 10))) wall.Add(i);
                foreach (int i in wall) { piece[i] = 0; behind[i] = sides[i] == "keep" ? default : new Color32(behind[i].r, behind[i].g, behind[i].b, 31 * 8); }
            }
            // What the recipe keeps (hooks, rods) is written down as it is painted, so that the check knows: this stays on purpose.
            for (int i = 0; i < piece.Length; i++)
                if (sides[i] == "keep" && piece[i] == 0)
                    for (int k = 0; k < 81 && behind[i].a == 0; k++)
                        if (i % w + k % 9 - 4 is var x && i / w + k / 9 - 4 is var y && x >= 0 && x < w && y >= 0 && y * w + x < piece.Length && piece[y * w + x] != 0) behind[i] = new Color32(picture[i].r, picture[i].g, picture[i].b, 31 * 8);
            HashSet<int> only = null; // after the first look only the things that still had one, and at the end all of them once more
            bool hard = HasHardPixels(recipe);
            for (int round = 0; round < (hard ? 40 : 24); round++)
            {
                var again = new HashSet<int>();
                foreach (float way in SceneGapCheck.Ways)
                    foreach (var crumb in SceneGapCheck.Crumbs(scene, picture, behind, w, way, only).Where(c => c.Pixels.Count < Math.Max(40f, .5f * scene.Cell * scene.Cell)))
                    {
                        again.Add(crumb.Piece);
                        var beside = crumb.Beside[crumb.Beside.Count * (round % 3 == 0 ? 2 : round % 3 == 1 ? 1 : 3) / 4]; // the middle one; if that does not help, a darker or a brighter one
                        foreach (int i in crumb.Pixels)
                        {
                            if (piece[i] == 0 && sides[i] == "keep" || sides[i] is { } hand && hand.Contains(',')) continue; // kept as painted, or coloured by the recipe
                            // If it stands out against one side now and against the other side then, a colour between them.
                            var colour = round < 6 ? beside : Color32.Lerp(behind[i].a == 0 ? picture[i] : behind[i], beside, .5f);
                            behind[i] = new Color32(colour.r, colour.g, colour.b, behind[i].a == 0 ? (byte)(31 * 8) : behind[i].a);
                        }
                    }
                // A thin line that stays behind takes the colour of what lies beside it.
                if (hard)
                    foreach (var thread in SceneGapCheck.Threads(scene, picture, behind, w, only))
                    {
                        again.Add(thread.Piece);
                        foreach (var (i, one, other) in thread.Pixels)
                        {
                            if (piece[i] == 0 && sides[i] == "keep" || sides[i] is { } hand && hand.Contains(',')) continue;
                            var colour = round % 3 == 2 ? Color32.Lerp(one, other, .5f) : round % 3 == 1 ? other : one;
                            behind[i] = new Color32(colour.r, colour.g, colour.b, behind[i].a == 0 ? (byte)(31 * 8) : behind[i].a);
                        }
                    }
                if (again.Count == 0 && only == null) break;
                only = again.Count == 0 ? null : again;
            }
            return behind;
        }

        private static Color32[] Fill(Recipe recipe, Color32[] picture, byte[] piece)
        {
            var ways = Ways(recipe, out var sides);
            int w = recipe.Width, h = recipe.Height;
            float cell = LivingScenes.For(recipe.Name)?.Cell ?? 1f;
            var behind = new Color32[w * h];
            var sky = Sky(recipe, picture, out var clear);
            // Beside a thing the painting is soft and has some of its colour: such a place is not clean enough to fill from.
            var soiled = new bool[w * h];
            int rim = recipe.IsFine && !recipe.IsSoft ? 1 : 2;
            for (int i = 0; i < piece.Length; i++)
                if (piece[i] != 0) for (int dy = -rim; dy <= rim; dy++) for (int dx = -rim; dx <= rim; dx++) { int x = i % w + dx, y = i / w + dy; if (x >= 0 && x < w && y >= 0 && y < h) soiled[y * w + x] = true; }
            for (byte number = 1; number <= 30; number++)
            {
                int left = w, right = -1, top = h, bottom = -1;
                for (int i = 0; i < piece.Length; i++)
                    if (piece[i] == number) { left = Math.Min(left, i % w); right = Math.Max(right, i % w); top = Math.Min(top, i / w); bottom = Math.Max(bottom, i / w); }
                if (right < 0) continue;
                if (recipe.IsSoft)
                {
                    var place = new List<int>();
                    for (int y = Math.Max(0, top - rim); y <= Math.Min(h - 1, bottom + rim); y++)
                        for (int x = Math.Max(0, left - rim); x <= Math.Min(w - 1, right + rim); x++)
                            if (y * w + x is var i && soiled[i] && sides[i] != "keep" && (piece[i] == number || piece[i] == 0 && behind[i].a == 0)) place.Add(i);
                    // A beam goes on behind the ring that hangs on it, where it looks alike on both sides ("behind along").
                    var source = picture;
                    var beam = new HashSet<int>();
                    foreach (int i in place)
                    {
                        if (ways[i] is not { } way) continue;
                        (Color32 colour, int far) End(int sign)
                        {
                            for (int far = 1; far < 24; far++)
                                if (Mathf.RoundToInt(i % w + sign * far * way.x) is var x && Mathf.RoundToInt(i / w + sign * far * way.y) is var y && x >= 0 && x < w && y >= 0 && y < h && !soiled[y * w + x]) return (picture[y * w + x], far);
                            return (default, 0);
                        }
                        var one = End(1);
                        var other = End(-1);
                        if (one.far == 0 || other.far == 0 || SceneGapCheck.Apart(one.colour, other.colour) > 45) continue;
                        if (source == picture) source = (Color32[])picture.Clone();
                        source[i] = Color32.Lerp(one.colour, other.colour, one.far / (float)(one.far + other.far));
                        beam.Add(i);
                        behind[i] = new Color32(source[i].r, source[i].g, source[i].b, (byte)((piece[i] == 0 ? 31 : number) * 8));
                    }
                    place.RemoveAll(beam.Contains);
                    Soften(source, w, place, i => !beam.Contains(i) && (sides[i] == "keep" ? picture[i].r > 120 : soiled[i]), (i, colour) => behind[i] = new Color32(colour.r, colour.g, colour.b, (byte)((piece[i] == 0 ? 31 : number) * 8)));
                    continue;
                }
                if (sky != null)
                {
                    // Before a smooth sky: the sky goes on behind it. What else stands there (another branch) stays as it is painted, up to the thing.
                    var place = new List<int>();
                    for (int y = Math.Max(0, top - rim); y <= Math.Min(h - 1, bottom + rim); y++)
                        for (int x = Math.Max(0, left - rim); x <= Math.Min(w - 1, right + rim); x++)
                            if (y * w + x is var i && sky[i] && soiled[i] && (piece[i] == number || piece[i] == 0 && behind[i].a == 0 && clear[i])) place.Add(i);
                    Soften(picture, w, place, i => soiled[i] || !clear[i], (i, colour) => behind[i] = new Color32(colour.r, colour.g, colour.b, (byte)((piece[i] == 0 ? 31 : number) * 8)));
                }
                var columns = Lines(picture, w, h, true, left - 260, right + 261, top - 20, bottom + 21, cell);
                var rows = Lines(picture, w, h, false, top - 160, bottom + 161, left - 40, right + 41, cell);
                bool Is(int c, int r, Func<int, bool> what)
                {
                    for (int y = rows[r]; y < rows[r + 1]; y++)
                        for (int x = columns[c]; x < columns[c + 1]; x++) if (what(y * w + x)) return true;
                    return false;
                }
                int First(int c, int r)
                {
                    for (int y = rows[r]; y < rows[r + 1]; y++) for (int x = columns[c]; x < columns[c + 1]; x++) if (piece[y * w + x] == number) return y * w + x;
                    return 0;
                }
                int wide = columns.Count - 1, high = rows.Count - 1;
                var free = new bool[wide, high];
                for (int r = 0; r < high; r++) for (int c = 0; c < wide; c++) free[c, r] = !Is(c, r, i => soiled[i]);
                // Which cells are clean, and which have to be painted.
                var hole = new List<(int c, int r)>();
                for (int r = 0; r < high; r++) for (int c = 0; c < wide; c++) if (!free[c, r] && Is(c, r, i => piece[i] == number)) hole.Add((c, r));
                int[] columnAt = Numbered(columns), rowAt = Numbered(rows); // which cell a pixel belongs to
                int Middle(int c, int r) => (rows[r] + rows[r + 1]) / 2 * w + (columns[c] + columns[c + 1]) / 2;

                // The next clean cell from here in this direction, how far away it is, and a few further ones by turns, so the wall keeps its grain.
                (int c, int r, float far) Next(int c, int r, Vector2 along)
                {
                    float x = (columns[c] + columns[c + 1]) / 2f, y = (rows[r] + rows[r + 1]) / 2f;
                    (int c, int r) Cell(float far)
                    {
                        float atX = x + along.x * far * cell, atY = y + along.y * far * cell;
                        if (atX < columns[0] || atY < rows[0] || atX >= columns[^1] || atY >= rows[^1]) return (-1, -1);
                        return (columnAt[(int)atX - columns[0]], rowAt[(int)atY - rows[0]]);
                    }
                    for (int far = 1; far < 90; far++)
                    {
                        var at = Cell(far);
                        if (at.c < 0) break;
                        if (!free[at.c, at.r]) continue;
                        var next = Cell(far + (far % 4 >= 2 ? 1 : 0));
                        return next.c >= 0 && free[next.c, next.r] && SceneGapCheck.Apart(picture[Middle(at.c, at.r)], picture[Middle(next.c, next.r)]) < 24 ? (next.c, next.r, far) : (at.c, at.r, far);
                    }
                    return (-1, -1, 0f);
                }

                // In which direction does the wall go on best: where what is seen at both ends is alike and near. Neighbours decide together.
                var costs = new Dictionary<(int, int), float[]>();
                foreach (var (c, r) in hole)
                {
                    var cost = new float[Directions.Length];
                    for (int d = 0; d < Directions.Length; d++)
                    {
                        var a = Next(c, r, Directions[d]);
                        var b = Next(c, r, -Directions[d]);
                        cost[d] = a.c < 0 && b.c < 0 ? 1000f : a.c < 0 || b.c < 0 ? 60f + 4f * Math.Max(a.far, b.far) : SceneGapCheck.Apart(picture[Middle(a.c, a.r)], picture[Middle(b.c, b.r)]) + 2f * (a.far + b.far);
                    }
                    costs[(c, r)] = cost;
                }
                foreach (var (c, r) in hole)
                {
                    int middle = Middle(c, r);
                    // Is a part of this painted pixel seen beside the thing? Then its colour is known, and what is seen stays as it is.
                    var seen = new List<Color32>();
                    int whole = (rows[r + 1] - rows[r]) * (columns[c + 1] - columns[c]);
                    for (int y = rows[r]; y < rows[r + 1]; y++) for (int x = columns[c]; x < columns[c + 1]; x++) if (!soiled[y * w + x]) seen.Add(picture[y * w + x]);
                    if (seen.Count >= 3 && seen.Count * 6 >= whole && (sides[middle] is null or "keep"))
                    {
                        var own = seen.OrderBy(s => s.r + s.g + s.b).ElementAt(seen.Count / 2);
                        for (int y = rows[r]; y < rows[r + 1]; y++)
                            for (int x = columns[c]; x < columns[c + 1]; x++)
                            {
                                int i = y * w + x;
                                if (sky != null && sky[i] || !soiled[i] || piece[i] != number && (piece[i] != 0 || behind[i].a != 0 || sides[i] == "keep")) continue;
                                behind[i] = new Color32(own.r, own.g, own.b, (byte)((piece[i] == 0 ? 31 : number) * 8));
                            }
                        continue;
                    }
                    string side = sides[middle];
                    Vector2 along;
                    if (ways[middle] is { } way) along = way;
                    else
                    {
                        var sum = new float[Directions.Length];
                        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (costs.TryGetValue((c + dx, r + dy), out var cost)) for (int d = 0; d < sum.Length; d++) sum[d] += cost[d];
                        along = Directions[Array.IndexOf(sum, sum.Min())];
                    }
                    if (recipe.IsFine && (side is null or "keep") && ways[middle] == null)
                    {
                        // In the finely painted pictures the nearest clean pixels all around, the nearer the more.
                        Vector4 sum = Vector4.zero;
                        float open = 0f;
                        foreach (var d in Directions)
                            for (int sign = -1; sign <= 1; sign += 2)
                            {
                                var p = Next(c, r, d * sign);
                                if (p.c < 0) continue;
                                var s = picture[Middle(p.c, p.r)];
                                if (Same(s, Nothing)) open += 1f / (p.far * p.far);
                                else sum += new Vector4(s.r, s.g, s.b, 1f) / (p.far * p.far);
                            }
                        if (sum.w <= 0f && open <= 0f) continue;
                        if (open >= sum.w) sum = new Vector4(Nothing.r, Nothing.g, Nothing.b, 1f); // beside the house: wall or nothing, no mixture
                        for (int y = rows[r]; y < rows[r + 1]; y++)
                            for (int x = columns[c]; x < columns[c + 1]; x++)
                                if (piece[y * w + x] == number || piece[y * w + x] == 0 && behind[y * w + x].a == 0) behind[y * w + x] = new Color32((byte)(sum.x / sum.w), (byte)(sum.y / sum.w), (byte)(sum.z / sum.w), (byte)((piece[y * w + x] == 0 ? 31 : number) * 8));
                        continue;
                    }
                    var one = Next(c, r, along);
                    var other = Next(c, r, -along);
                    if (one.c < 0) one = other;
                    if (other.c < 0) other = one;
                    if (one.c < 0) continue;
                    float share = one.far / (one.far + other.far);
                    // Straight on, one colour across the whole painted pixel, as in the painting; what runs along the line stays as fine as it is drawn.
                    Color32 At((int c, int r, float far) p, int x, int y) => picture[(along.x == 0f ? (rows[p.r] + rows[p.r + 1]) / 2 : Math.Min(rows[p.r] + y - rows[r], rows[p.r + 1] - 1)) * w + (along.y == 0f ? (columns[p.c] + columns[p.c + 1]) / 2 : Math.Min(columns[p.c] + x - columns[c], columns[p.c + 1] - 1))];
                    for (int y = rows[r]; y < rows[r + 1]; y++)
                        for (int x = columns[c]; x < columns[c + 1]; x++)
                        {
                            int i = y * w + x;
                            if (sky != null && sky[i] || piece[i] != number && (piece[i] != 0 || behind[i].a != 0 || sides[i] == "keep")) continue;
                            var colour = Color32.Lerp(At(one, x, y), At(other, x, y), share);
                            behind[i] = new Color32(colour.r, colour.g, colour.b, (byte)((piece[i] == 0 ? 31 : number) * 8));
                        }
                }
            }
            // Where the recipe names a place, the wall has exactly its colour.
            for (int i = 0; i < behind.Length; i++)
                if (behind[i].a != 0 && sides[i] is { } place && place.Contains(',') && place.Split(',') is var at && picture[int.Parse(at[1]) * w + int.Parse(at[0])] is var colour) behind[i] = new Color32(colour.r, colour.g, colour.b, behind[i].a);
            return behind;
        }

        // "sky if lum .3 1 : polygon": here lies a smooth sky behind the things; "clear" is where one sees it.
        private static bool[] Sky(Recipe recipe, Color32[] picture, out bool[] clear)
        {
            clear = null;
            bool[] sky = null;
            foreach (string line in recipe.Lines.Where(l => l.StartsWith("sky ")))
            {
                int colon = line.IndexOf(':');
                var words = line[..colon].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var inside = Inside(line[(colon + 1)..], recipe.Width, recipe.Height);
                var fits = Fits(words[2..], inside, picture, recipe.Width, recipe.Height);
                sky ??= new bool[inside.Length];
                clear ??= new bool[inside.Length];
                for (int i = 0; i < inside.Length; i++) { sky[i] |= inside[i]; clear[i] |= fits[i]; }
            }
            return sky;
        }

        // Fills a place so that the colours at its edge go on into it and meet softly, without any line. The bright wood of a post or a strut
        // that is kept as it is painted ("firm") gives it no colour, its shadow does.
        private static void Soften(Color32[] picture, int w, List<int> place, Func<int, bool> firm, Action<int, Color32> paint)
        {
            if (place.Count == 0) return;
            int h = picture.Length / w;
            int left = Math.Max(0, place.Min(i => i % w) - 3), right = Math.Min(w - 1, place.Max(i => i % w) + 3), top = Math.Max(0, place.Min(i => i / w) - 3), bottom = Math.Min(h - 1, place.Max(i => i / w) + 3);
            int wide = right - left + 1, high = bottom - top + 1;
            int Whole(int i) => (top + i / wide) * w + left + i % wide;
            var inside = new bool[wide * high];
            foreach (int i in place) inside[(i / w - top) * wide + i % w - left] = true;
            var clean = new bool[inside.Length];
            var colours = new Vector3[inside.Length];
            var sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < inside.Length; i++)
            {
                if (inside[i] || firm(Whole(i))) continue;
                var c = picture[Whole(i)];
                (clean[i], colours[i]) = (true, new Vector3(c.r, c.g, c.b));
                sum += colours[i];
                count++;
            }
            if (count == 0) return;
            for (int i = 0; i < inside.Length; i++) if (inside[i]) colours[i] = sum / count;
            var beside = new int[4];
            for (int round = 0; round < 600; round++)
                for (int i = 0; i < inside.Length; i++)
                {
                    if (!inside[i]) continue;
                    var near = Vector3.zero;
                    int known = 0;
                    for (int b = SceneGapCheck.Around(i, wide, high, beside) - 1; b >= 0; b--) if (inside[beside[b]] || clean[beside[b]]) { near += colours[beside[b]]; known++; }
                    if (known > 0) colours[i] += 1.7f * (near / known - colours[i]);
                }
            for (int i = 0; i < inside.Length; i++)
                if (inside[i]) paint(Whole(i), new Color32((byte)Mathf.Clamp(colours[i].x + .5f, 0f, 255f), (byte)Mathf.Clamp(colours[i].y + .5f, 0f, 255f), (byte)Mathf.Clamp(colours[i].z + .5f, 0f, 255f), 255));
        }

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static int[] Numbered(List<int> lines)
        {
            var numbers = new int[lines[^1] - lines[0]];
            for (int n = 0; n < lines.Count - 1; n++) for (int i = lines[n]; i < lines[n + 1]; i++) numbers[i - lines[0]] = n;
            return numbers;
        }

        private static readonly Vector2[] Directions = new Vector2[] { new(1f, 0f), new(0f, 1f), new(1f, 1f), new(1f, -1f), new(1f, .5f), new(1f, -.5f), new(.5f, 1f), new(.5f, -1f) }.Select(d => d.normalized).ToArray();

        // Where the painted pixels of this part of the picture begin (columns or rows), and the end of the last one. The drawing decides: its colours change there.
        private static List<int> Lines(Color32[] picture, int w, int h, bool across, int from, int to, int sideFrom, int sideTo, float cell)
        {
            (from, to) = (Math.Max(from, 0), Math.Min(to, across ? w : h));
            (sideFrom, sideTo) = (Math.Max(sideFrom, 0), Math.Min(sideTo, across ? h : w));
            var lines = new List<int>();
            if (cell < 1.5f) { for (int i = from; i <= to; i++) lines.Add(i); return lines; }
            var change = new float[to - from + 1];
            for (int i = Math.Max(from, 1); i < to; i++)
                for (int side = sideFrom; side < sideTo; side++)
                {
                    Color32 a = across ? picture[side * w + i] : picture[i * w + side], b = across ? picture[side * w + i - 1] : picture[(i - 1) * w + side];
                    change[i - from] += Math.Min(Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b), 60);
                }
            float best = -1f, size = cell, start = 0f;
            for (float s = cell - .25f; s <= cell + .25f; s += .01f)
                for (float first = 0f; first < s; first += .25f)
                {
                    float sum = 0f; int count = 0;
                    for (float at = first; at < change.Length - 1; at += s) { sum += change[(int)(at + .5f)]; count++; }
                    if (count > 0 && sum / count > best) (best, size, start) = (sum / count, s, first);
                }
            lines.Add(from);
            for (float at = start; at < change.Length - 1; at += size)
            {
                // The drawn pixels are not all of the same size: go to the strongest change next to the line.
                int line = (int)(at + .5f);
                if (line > 0 && change[line - 1] > change[line] * 1.3f) line--;
                else if (line + 1 < change.Length && change[line + 1] > change[line] * 1.3f) line++;
                if (from + line > lines[^1] + 1 && from + line < to) lines.Add(from + line);
            }
            lines.Add(to);
            return lines;
        }

        // "behind along 6,-3 : polygon": here the wall runs in this direction. "behind from 40,20 : polygon": here it has the colour of that place. "behind keep : polygon": what stands still here stays as it is painted, up to the thing.
        private static Vector2?[] Ways(Recipe recipe, out string[] sides)
        {
            sides = new string[recipe.Width * recipe.Height];
            var ways = new Vector2?[recipe.Width * recipe.Height];
            foreach (string line in recipe.Lines.Where(l => l.StartsWith("behind ")))
            {
                int colon = line.IndexOf(':');
                var words = line[..colon].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var by = (words.Length > 2 ? words[2] : "0,0").Split(',');
                var inside = Inside(line[(colon + 1)..], recipe.Width, recipe.Height);
                for (int i = 0; i < inside.Length; i++)
                    if (inside[i])
                    {
                        ways[i] = words[1] != "along" ? null : new Vector2(Number(by[0]), Number(by[1])).normalized;
                        sides[i] = words[1] == "from" ? words[2] : words[1] == "keep" ? "keep" : null;
                    }
            }
            return ways;
        }

        /// <summary>Which piece each pixel belongs to, 0 for none.</summary>
        public static byte[] Pieces(Recipe recipe, Color32[] picture, out bool[] rim)
        {
            rim = new bool[recipe.Width * recipe.Height]; // what was only added around the drawn outline
            var piece = new byte[recipe.Width * recipe.Height];
            foreach (string line in recipe.Lines)
            {
                if (line.StartsWith("close ")) { Close(line, piece, recipe.Width, recipe.Height); continue; }
                if (!line.StartsWith("piece ") && !line.StartsWith("nopiece")) continue;
                int colon = line.IndexOf(':');
                var words = line[..colon].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var inside = Inside(line[(colon + 1)..], recipe.Width, recipe.Height);
                int rule = Array.IndexOf(words, "if"), unless = Array.IndexOf(words, "unless");
                if (rule > 0) inside = Fits(words[(rule + 1)..], inside, picture, recipe.Width, recipe.Height);
                else if (unless > 0)
                {
                    // Everything here that is not the sky.
                    var ground = Fits(words[(unless + 1)..], inside, picture, recipe.Width, recipe.Height);
                    for (int i = 0; i < inside.Length; i++) inside[i] &= !ground[i];
                    float rimmed = Array.IndexOf(words, "rim") is var at && at > 0 ? Number(words[at + 1]) : 0f;
                    if (rimmed > 0f) { var far = Distance(recipe.Width, recipe.Height, null, i => inside[i]); for (int i = 0; i < inside.Length; i++) inside[i] = far[i] <= rimmed; }
                }
                else if (words[0] == "piece" && !recipe.IsFine)
                {
                    var far = Distance(recipe.Width, recipe.Height, null, i => inside[i]); // the soft rim of its outline goes with it
                    for (int i = 0; i < far.Length; i++) if (!inside[i] && far[i] <= 3f) inside[i] = rim[i] = true;
                }
                byte number = words[0] == "piece" ? byte.Parse(words[1]) : (byte)0;
                for (int i = 0; i < inside.Length; i++) if (inside[i]) piece[i] = number;
            }
            return piece;
        }

        // "close 2 3 60": cracks in piece 2 up to twice 3 pixels wide belong to it, and holes in it of up to 60 pixels. A dark vein or a shadow in a leaf that
        // does not fit the rule for the leaf would stay behind when the leaf moves.
        private static void Close(string line, byte[] piece, int w, int h)
        {
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            byte number = byte.Parse(words[1]);
            float by = Number(words[2]);
            var far = Distance(w, h, null, i => piece[i] == number);
            var back = Distance(w, h, null, i => far[i] > by);
            for (int i = 0; i < piece.Length; i++) if (piece[i] == 0 && back[i] > by) piece[i] = number;
            var seen = new bool[piece.Length];
            var around = new int[4];
            int most = words.Length > 3 ? int.Parse(words[3]) : 0;
            for (int start = 0; start < piece.Length; start++)
            {
                if (seen[start] || piece[start] != 0 || far[start] > 40f) continue;
                var hole = new List<int> { start };
                seen[start] = true;
                bool closed = true;
                for (int k = 0; k < hole.Count; k++)
                {
                    closed &= hole[k] % w is not 0 && hole[k] % w != w - 1 && hole[k] >= w && hole[k] / w < h - 1;
                    for (int b = SceneGapCheck.Around(hole[k], w, h, around) - 1; b >= 0; b--)
                        if (piece[around[b]] == 0) { if (!seen[around[b]]) { seen[around[b]] = true; hole.Add(around[b]); } }
                        else closed &= piece[around[b]] == number;
                }
                if (closed && hole.Count <= most) foreach (int i in hole) piece[i] = number;
            }
        }

        private static float Number(string word) => float.Parse(word, CultureInfo.InvariantCulture);

        private static Func<int, float> Ramp(string[] words)
        {
            int at = Array.IndexOf(words, "ramp");
            if (at < 0) return _ => 1f;
            float y0 = Number(words[at + 1]), w0 = Number(words[at + 2]), y1 = Number(words[at + 3]), w1 = Number(words[at + 4]);
            return y => Mathf.Lerp(w0, w1, Mathf.InverseLerp(y0, y1, y));
        }

        private static bool[] Inside(string text, int w, int h)
        {
            var corners = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(c => c.Split(',')).Select(c => new Vector2(Number(c[0]), Number(c[1]))).ToArray();
            var inside = new bool[w * h];
            // Nothing is inside beyond the outermost corners.
            int left = Mathf.Max(0, (int)corners.Min(c => c.x) - 1), right = Mathf.Min(w, (int)corners.Max(c => c.x) + 2), top = Mathf.Max(0, (int)corners.Min(c => c.y) - 1), bottom = Mathf.Min(h, (int)corners.Max(c => c.y) + 2);
            for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    bool odd = false;
                    for (int a = 0, b = corners.Length - 1; a < corners.Length; b = a++)
                        if (corners[a].y > py != corners[b].y > py && px < (corners[b].x - corners[a].x) * (py - corners[a].y) / (corners[b].y - corners[a].y) + corners[a].x) odd = !odd;
                    inside[y * w + x] = odd;
                }
            return inside;
        }

        // Only the pixels whose colour fits the rule, and with "grow" some more around them.
        private static bool[] Fits(string[] rule, bool[] inside, Color32[] picture, int w, int h)
        {
            float Value(string word, int from, float otherwise) { int at = Array.IndexOf(rule, word); return at < 0 ? otherwise : Number(rule[at + from]); }
            float lum0 = Value("lum", 1, 0f), lum1 = Value("lum", 2, 1f), hue0 = Value("hue", 1, 0f) / 360f, hue1 = Value("hue", 2, 360f) / 360f, sat0 = Value("sat", 1, 0f), sat1 = Value("sat", 2, 1f), warm0 = Value("warm", 1, 0f), warm1 = Array.IndexOf(rule, "cool") < 0 ? 99f : Value("cool", 1, 99f); // red or green against blue: leaves in the night
            int grow = (int)Value("grow", 1, 0f), near = (int)Value("near", 1, 0f);
            var fits = new bool[inside.Length];
            for (int i = 0; i < inside.Length; i++)
            {
                if (!inside[i]) continue;
                Color.RGBToHSV(near > 0 ? Average(picture, w, h, i % w, i / w, near) : picture[i], out float hue, out float sat, out float lum);
                if (warm0 > 0f || warm1 < 99f) { float warm = Math.Max(picture[i].r, picture[i].g) / Math.Max(1f, picture[i].b); if (warm < warm0 || warm > warm1) continue; }
                fits[i] = lum >= lum0 && lum <= lum1 && sat >= sat0 && sat <= sat1 && hue >= hue0 && hue <= hue1;
            }
            if (grow <= 0) return fits;
            var far = Distance(w, h, null, i => fits[i]);
            for (int i = 0; i < inside.Length; i++) fits[i] = inside[i] && far[i] <= grow;
            return fits;
        }

        private static Color Average(Color32[] picture, int w, int h, int x, int y, int near)
        {
            Color sum = default;
            int count = 0;
            for (int b = Mathf.Max(0, y - near); b <= Mathf.Min(h - 1, y + near); b++)
                for (int a = Mathf.Max(0, x - near); a <= Mathf.Min(w - 1, x + near); a++, count++) sum += picture[b * w + a];
            return sum / count;
        }

        // How far each pixel is from the next border between two parts, or from the next "start". The rim of the picture is no border.
        private static float[] Distance(int w, int h, Func<int, int, bool> differ, Func<int, bool> start = null)
        {
            var far = new float[w * h];
            for (int i = 0; i < far.Length; i++)
            {
                int x = i % w, y = i / w;
                bool zero = start != null ? start(i) : x > 0 && differ(i, i - 1) || x < w - 1 && differ(i, i + 1) || y > 0 && differ(i, i - w) || y < h - 1 && differ(i, i + w);
                far[i] = zero ? start != null ? 0f : .5f : 1e6f;
            }
            void Take(int i, int x, int y, int dx, int dy, float by) { if (x + dx >= 0 && x + dx < w && y + dy >= 0 && y + dy < h) far[i] = Mathf.Min(far[i], far[i + dy * w + dx] + by); }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) { int i = y * w + x; Take(i, x, y, -1, 0, 1f); Take(i, x, y, 0, -1, 1f); Take(i, x, y, -1, -1, 1.414f); Take(i, x, y, 1, -1, 1.414f); }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--) { int i = y * w + x; Take(i, x, y, 1, 0, 1f); Take(i, x, y, 0, 1, 1f); Take(i, x, y, 1, 1, 1.414f); Take(i, x, y, -1, 1, 1.414f); }
            return far;
        }
    }
}
