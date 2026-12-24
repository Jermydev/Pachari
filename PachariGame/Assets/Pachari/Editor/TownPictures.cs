using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pachari.Game;
using Pachari.Town;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the town of the game from the painted pictures. Put ground_poor.png, ground_1.png, ground_mid.png, ground_3.png, ground_rich.png and &lt;house&gt;_0.png to &lt;house&gt;_5.png
    /// (transparent, all six of a house in one scale) into one folder and run the command: it scales every house so that it is as wide as in
    /// <see cref="TownPlan"/>, puts its door step at the end of its path, and writes the pictures, their outlines and town_layout.json (where a house stands,
    /// where it can be clicked, which one is in front). Only what is in the folder is made again; what is missing stays as it is.
    /// </summary>
    public static class TownPictures
    {
        // Beside Art, not in it: PixelArtImporter gives everything in Art hard pixels, and these are paintings. Their settings are made here and stay in the .meta files.
        public const string Folder = "Assets/Pachari/TownArt/", LayoutPath = Folder + "town_layout.json";
        // Loaded one at a time by TownArt, so they lie in Resources.
        public const string GroundFolder = "Assets/Pachari/Resources/Pachari/Town/";
        public static string[] Grounds => TownArt.GroundNames;

        /// <summary>Pixels of a house's picture for one pixel of the ground. On a screen 2560 wide the ground is drawn at 0.86 of its size, so 1 is sharp there; more would only shimmer in small windows.</summary>
        public const float Detail = 1f;
        /// <summary>The click mask has one cell for so many pixels of the ground.</summary>
        public const int MaskCell = 2;
        private const byte Solid = 178, Faint = 6; // the soft shadow under a house stays below the first, dust from cutting out below the second
        private const int Step = 16, Speck = 60, GapToFill = 14;
        private const float OutlineWidth = 2.6f;
        private const string Ours = "town"; // in the .meta file: the settings are made

        [MenuItem("Pachari/Take Town Pictures...")]
        private static void Choose()
        {
            string folder = EditorUtility.OpenFolderPanel("The folder with the painted houses and grounds", "", "");
            if (!string.IsNullOrEmpty(folder)) Debug.Log(Build(folder));
        }

        /// <summary>Takes the pictures from these folders. The same picture in a later folder wins.</summary>
        public static string Build(params string[] folders)
        {
            string From(string file) => folders.Select(f => Path.Combine(f, file)).LastOrDefault(File.Exists);
            Directory.CreateDirectory(Folder + "Houses");
            var said = new List<string>();
            var written = new List<string>();

            var old = File.Exists(LayoutPath) ? TownLayout.Parse(File.ReadAllText(LayoutPath)) : null;
            var grounds = new List<TownLayout.Ground>();
            foreach (string ground in Grounds)
            {
                if (From($"ground_{ground}.png") is not { } file)
                {
                    said.Add($"ground_{ground}: no picture, kept as it was");
                    if (old?.grounds?.FirstOrDefault(g => g.name == ground) is { } before) grounds.Add(before);
                    continue;
                }
                var picture = Painting.Load(file);
                if (picture.Width != TownPlan.Width || picture.Height < TownPlan.Height)
                    throw new InvalidDataException($"{file} is {picture.Width} x {picture.Height}, the plan is {TownPlan.Width} x {TownPlan.Height}");
                picture = picture.Cut(TownPlan.Width, TownPlan.Height); // a few rows less at the bottom: compressing needs a multiple of 4
                written.Add(Write($"town_ground_{ground}", picture, opaque: true));
                grounds.Add(new TownLayout.Ground { name = ground, brightness = picture.Brightness(), lamps = TownPlan.Lamps[Array.IndexOf(Grounds, ground)] });
                said.Add($"ground_{ground}: {grounds[^1].lamps.Length / 2} lanterns, brightness {grounds[^1].brightness:0.0}");
            }

            var houses = new List<TownLayout.Building>();
            foreach (var lot in TownPlan.Lots)
            {
                var files = Enumerable.Range(0, TownCatalog.MaxLevel + 1).Select(level => From($"{lot.Id}_{level}.png")).ToArray();
                if (files.Any(f => f == null))
                {
                    said.Add($"{lot.Id}: not all six levels are there, kept as it was");
                    if (old?.Find(lot.Id) is { } kept) houses.Add(kept);
                    continue;
                }
                var paintings = files.Select(Painting.Load).ToArray();
                foreach (var painting in paintings) painting.RemoveSpecks(Faint, Speck);
                houses.Add(Place(lot, paintings, written));
            }

            var layout = new TownLayout { image = new[] { TownPlan.Width, TownPlan.Height }, cell = MaskCell, grounds = grounds.ToArray(), buildings = houses.OrderBy(h => h.door[1]).ToArray() };
            for (int i = 0; i < layout.buildings.Length; i++) layout.buildings[i].order = i; // the nearer one, lower on the screen, stands in front
            File.WriteAllText(LayoutPath, JsonUtility.ToJson(layout));

            AssetDatabase.Refresh();
            foreach (string path in written) SetImport(path);
            AssetDatabase.ImportAsset(LayoutPath);
            said.Insert(0, $"{written.Count} pictures, {houses.Count} houses");
            return string.Join("\n", said);
        }

        // ---- one house ----------------------------------------------------------------------------

        private static TownLayout.Building Place(TownPlan.Lot lot, Painting[] paintings, List<string> written)
        {
            var bodies = paintings.Select(p => p.Bounds(Solid)).ToArray();
            float scale = lot.GrandWidth / bodies[^1].width;
            var about = TownCatalog.Find(lot.Id);
            var house = new TownLayout.Building
            {
                id = lot.Id, name = about.Name, kind = lot.Id, start = about.StartLevel,
                door = new[] { Mathf.RoundToInt(lot.PathEnd.x), Mathf.RoundToInt(lot.PathEnd.y) },
                levels = new TownLayout.Level[paintings.Length],
            };
            for (int level = 0; level < paintings.Length; level++)
            {
                var painting = paintings[level];
                var body = bodies[level];
                // The door step on the path, and the house as near to the middle of its lot as the path allows.
                float middle = lot.PathEnd.x + (body.center.x - lot.Doors[level]) * scale;
                float door = lot.PathEnd.x + Mathf.Clamp(lot.Middle - middle, -TownPlan.DoorSlack, TownPlan.DoorSlack);
                float left = door - lot.Doors[level] * scale, top = lot.PathEnd.y - TownPlan.Yards[level] - body.yMax * scale; // where the painting's corner lies on the ground

                var all = painting.Bounds(Faint);
                var place = new RectInt(Mathf.FloorToInt(left + all.xMin * scale) - 4, Mathf.FloorToInt(top + all.yMin * scale) - 4, 0, 0);
                place.width = RoundUp(Mathf.CeilToInt(left + all.xMax * scale) + 4 - place.x);
                place.height = RoundUp(Mathf.CeilToInt(top + all.yMax * scale) + 4 - place.y);
                Painting At(float detail) => painting.Scaled(Mathf.RoundToInt(place.width * detail), Mathf.RoundToInt(place.height * detail),
                    (place.x - left) / scale, (place.y - top) / scale, 1f / (scale * detail));

                written.Add(Write("Houses/" + TownLayout.SpriteName(lot.Id, level), At(Detail)));
                var shape = At(1f).Filled(Solid, GapToFill);
                written.Add(Write("Houses/" + TownLayout.OutlineName(lot.Id, level), Painting.Outline(shape, place.width, place.height, OutlineWidth)));
                house.levels[level] = new TownLayout.Level { level = level, rect = new[] { place.x, place.y, place.width, place.height }, mask = Runs(shape, place.width, place.height) };
            }
            return house;
        }

        private static int RoundUp(int pixels) => (pixels + Step - 1) / Step * Step; // so that every picture has sides that are multiples of 4 and can be compressed

        private static int[] Runs(bool[] shape, int width, int height)
        {
            var runs = new List<int>();
            int w = width / MaskCell, h = height / MaskCell;
            bool IsBody(int x, int y) => shape[y * MaskCell * width + x * MaskCell] && shape[(y * MaskCell + 1) * width + x * MaskCell + 1];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int from = x;
                    while (x < w && IsBody(x, y)) x++;
                    if (x > from) runs.AddRange(new[] { y, from, x - from });
                }
            return runs.ToArray();
        }

        // ---- files --------------------------------------------------------------------------------

        private static string Write(string name, Painting painting, bool opaque = false)
        {
            string path = (opaque ? GroundFolder : Folder) + name + ".png";
            File.WriteAllBytes(path, painting.ToPng(opaque));
            return path;
        }

        private static void SetImport(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.userData == Ours) return;
            bool isGround = path.Contains("_ground_");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = isGround ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !isGround;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false; // never drawn at less than 0.4 of its size, and with them such sides could not be compressed
            importer.isReadable = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.userData = Ours;
            importer.SaveAndReimport();
        }

        // ---- pictures -----------------------------------------------------------------------------

        /// <summary>A picture in memory, rows from the top, colors already multiplied by their alpha.</summary>
        private sealed class Painting
        {
            public int Width, Height;
            private Vector4[] pixels;

            public static Painting Load(string file)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!texture.LoadImage(File.ReadAllBytes(file))) throw new InvalidDataException(file + " is no picture");
                    var from = texture.GetPixels32();
                    var made = new Painting { Width = texture.width, Height = texture.height, pixels = new Vector4[from.Length] };
                    for (int y = 0; y < made.Height; y++)
                        for (int x = 0; x < made.Width; x++)
                        {
                            var c = from[(made.Height - 1 - y) * made.Width + x];
                            float a = c.a / 255f;
                            made.pixels[y * made.Width + x] = new Vector4(c.r * a, c.g * a, c.b * a, c.a);
                        }
                    return made;
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
            }

            public byte[] ToPng(bool opaque)
            {
                var texture = new Texture2D(Width, Height, opaque ? TextureFormat.RGB24 : TextureFormat.RGBA32, false);
                var to = new Color32[pixels.Length];
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        var p = pixels[y * Width + x];
                        float a = p.w / 255f;
                        to[(Height - 1 - y) * Width + x] = a <= 0f ? new Color32() : new Color32(Byte(p.x / a), Byte(p.y / a), Byte(p.z / a), Byte(p.w));
                    }
                texture.SetPixels32(to);
                var png = texture.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(texture);
                return png;
            }

            private static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);

            public Painting Cut(int width, int height)
            {
                var made = new Painting { Width = width, Height = height, pixels = new Vector4[width * height] };
                for (int y = 0; y < height; y++) Array.Copy(pixels, y * Width, made.pixels, y * width, width);
                return made;
            }

            public float Brightness() => pixels.Average(p => p.x * .30f + p.y * .59f + p.z * .11f);

            /// <summary>The box around everything that is at least this opaque.</summary>
            public Rect Bounds(byte alpha)
            {
                int x0 = Width, x1 = -1, y0 = Height, y1 = -1;
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                        if (pixels[y * Width + x].w >= alpha) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                if (x1 < 0) throw new InvalidDataException("an empty picture");
                return Rect.MinMaxRect(x0, y0, x1 + 1, y1 + 1);
            }

            /// <summary>Crumbs that were left when the picture was cut out: tiny spots that touch nothing.</summary>
            public void RemoveSpecks(byte alpha, int most)
            {
                for (int i = 0; i < pixels.Length; i++) if (pixels[i].w < alpha) pixels[i] = default;
                var seen = new bool[pixels.Length];
                var spot = new List<int>();
                for (int start = 0; start < pixels.Length; start++)
                {
                    if (seen[start] || pixels[start].w <= 0f) continue;
                    spot.Clear();
                    spot.Add(start);
                    seen[start] = true;
                    for (int i = 0; i < spot.Count; i++)
                    {
                        int x = spot[i] % Width, y = spot[i] / Width;
                        for (int ny = Math.Max(0, y - 1); ny <= Math.Min(Height - 1, y + 1); ny++)
                            for (int nx = Math.Max(0, x - 1); nx <= Math.Min(Width - 1, x + 1); nx++)
                            {
                                int next = ny * Width + nx;
                                if (seen[next] || pixels[next].w <= 0f) continue;
                                seen[next] = true;
                                spot.Add(next);
                            }
                    }
                    if (spot.Count < most) foreach (int at in spot) pixels[at] = default;
                }
            }

            /// <summary>A part of the picture in another size (Lanczos): the new picture starts at (x, y), and one of its pixels is this many of the old ones.</summary>
            public Painting Scaled(int width, int height, float x, float y, float step)
            {
                var across = new Vector4[width * Height];
                for (int i = 0; i < width; i++)
                {
                    var (first, weights) = Weights(x + (i + .5f) * step, step, Width);
                    for (int row = 0; row < Height; row++)
                    {
                        var sum = Vector4.zero;
                        for (int k = 0; k < weights.Length; k++) sum += pixels[row * Width + first + k] * weights[k];
                        across[row * width + i] = sum;
                    }
                }
                var made = new Painting { Width = width, Height = height, pixels = new Vector4[width * height] };
                for (int j = 0; j < height; j++)
                {
                    var (first, weights) = Weights(y + (j + .5f) * step, step, Height);
                    for (int i = 0; i < width; i++)
                    {
                        var sum = Vector4.zero;
                        for (int k = 0; k < weights.Length; k++) sum += across[(first + k) * width + i] * weights[k];
                        float a = Mathf.Clamp(sum.w, 0f, 255f);
                        made.pixels[j * width + i] = new Vector4(Mathf.Clamp(sum.x, 0f, a), Mathf.Clamp(sum.y, 0f, a), Mathf.Clamp(sum.z, 0f, a), a);
                    }
                }
                return made;
            }

            // What lies outside the picture counts as empty.
            private static (int first, float[] weights) Weights(float middle, float step, int length)
            {
                float wide = Mathf.Max(1f, step), reach = 3f * wide;
                int from = Mathf.CeilToInt(middle - reach - .5f), till = Mathf.FloorToInt(middle + reach - .5f);
                float Of(int pixel) => Lanczos((pixel + .5f - middle) / wide);
                float sum = 0f;
                for (int i = from; i <= till; i++) sum += Of(i);
                int first = Mathf.Clamp(from, 0, length), last = Mathf.Min(till, length - 1);
                var weights = new float[Math.Max(0, last - first + 1)];
                for (int i = 0; i < weights.Length; i++) weights[i] = Of(first + i) / sum;
                return (first, weights);
            }

            private static float Lanczos(float x)
            {
                if (Mathf.Abs(x) < 1e-5f) return 1f;
                if (Mathf.Abs(x) >= 3f) return 0f;
                float p = Mathf.PI * x;
                return 3f * Mathf.Sin(p) * Mathf.Sin(p / 3f) / (p * p);
            }

            /// <summary>The body of the house: what is opaque, and narrow gaps in it (between posts, under an awning), so that a click there still hits.</summary>
            public bool[] Filled(byte alpha, int gap)
            {
                var body = new bool[pixels.Length];
                for (int i = 0; i < body.Length; i++) body[i] = pixels[i].w >= alpha;
                var made = (bool[])body.Clone();
                void Fill(int lines, int length, int nextLine, int nextPixel)
                {
                    for (int line = 0; line < lines; line++)
                        for (int at = 0, last = -1; at < length; at++)
                        {
                            if (!body[line * nextLine + at * nextPixel]) continue;
                            if (last >= 0 && at - last <= gap) for (int k = last + 1; k < at; k++) made[line * nextLine + k * nextPixel] = true;
                            last = at;
                        }
                }
                Fill(Height, Width, Width, 1);
                Fill(Width, Height, 1, Width);
                return made;
            }

            /// <summary>A soft white line around the body, on its outside only.</summary>
            public static Painting Outline(bool[] body, int width, int height, float thick)
            {
                // Holes inside get no line: only what can be reached from the edge is outside.
                var outside = new bool[body.Length];
                var open = new Queue<int>();
                void Reach(int x, int y)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height) return;
                    int i = y * width + x;
                    if (outside[i] || body[i]) return;
                    outside[i] = true;
                    open.Enqueue(i);
                }
                for (int x = 0; x < width; x++) { Reach(x, 0); Reach(x, height - 1); }
                for (int y = 0; y < height; y++) { Reach(0, y); Reach(width - 1, y); }
                while (open.Count > 0) { int i = open.Dequeue(), x = i % width, y = i / width; Reach(x - 1, y); Reach(x + 1, y); Reach(x, y - 1); Reach(x, y + 1); }

                var made = new Painting { Width = width, Height = height, pixels = new Vector4[body.Length] };
                int reach = Mathf.CeilToInt(thick) + 1;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        if (!outside[y * width + x]) continue;
                        float near = float.MaxValue;
                        for (int ny = Math.Max(0, y - reach); ny <= Math.Min(height - 1, y + reach); ny++)
                            for (int nx = Math.Max(0, x - reach); nx <= Math.Min(width - 1, x + reach); nx++)
                                if (!outside[ny * width + nx]) near = Math.Min(near, (nx - x) * (nx - x) + (ny - y) * (ny - y));
                        float a = 255f * Mathf.Clamp01(thick + .5f - Mathf.Sqrt(near));
                        made.pixels[y * width + x] = new Vector4(a, a, a, a);
                    }
                return made;
            }
        }
    }
}
