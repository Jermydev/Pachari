using System.Collections.Generic;
using System.IO;
using Pachari.Items;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Obvious placeholder icons for new items that have no painted art yet: a flat shape in one colour with
    /// the word TEMP on it. They are drawn here in code (never a copy or recolour of painted art) and take the
    /// same import settings as a neighbouring icon. Replace them with real art, then remove the id from Wanted.
    /// </summary>
    public static class TempArt
    {
        private const string IconFolder = "Assets/Pachari/Art/Icons";
        private enum Shape { Seeds, Round, Fillet, Bowl, Cloth, Hood, Robe, Leggings, Shoes, Pendant }

        // Item id, its shape and colour, and the painted icon whose import settings it copies.
        private static readonly Dictionary<string, (Shape shape, Color color, string neighbour)> Wanted = new()
        {
            ["silverbeet_seed"] = (Shape.Seeds, new Color(.55f, .62f, .74f), "pumpkin_seed"),
            ["emberroot_seed"] = (Shape.Seeds, new Color(.80f, .38f, .24f), "pumpkin_seed"),
            ["frostmelon_seed"] = (Shape.Seeds, new Color(.45f, .72f, .80f), "pumpkin_seed"),
            ["duskberry_seed"] = (Shape.Seeds, new Color(.50f, .32f, .66f), "pumpkin_seed"),
            ["dawnfruit_seed"] = (Shape.Seeds, new Color(.92f, .70f, .30f), "pumpkin_seed"),
            ["silverbeet"] = (Shape.Round, new Color(.55f, .62f, .74f), "pumpkin"),
            ["emberroot"] = (Shape.Round, new Color(.80f, .38f, .24f), "pumpkin"),
            ["frostmelon"] = (Shape.Round, new Color(.45f, .72f, .80f), "pumpkin"),
            ["duskberry"] = (Shape.Round, new Color(.50f, .32f, .66f), "pumpkin"),
            ["dawnfruit"] = (Shape.Round, new Color(.92f, .70f, .30f), "pumpkin"),
            ["common_fillet"] = (Shape.Fillet, new Color(.78f, .66f, .60f), "cooked_tuna"),
            ["fine_fillet"] = (Shape.Fillet, new Color(.90f, .55f, .45f), "cooked_tuna"),
            ["prized_fillet"] = (Shape.Fillet, new Color(.95f, .80f, .40f), "cooked_tuna"),
            ["herbed_fillet_parcel"] = (Shape.Bowl, new Color(.45f, .68f, .40f), "forgefire_pie"),
            ["smoked_fillet_platter"] = (Shape.Bowl, new Color(.62f, .45f, .35f), "forgefire_pie"),
            ["hunters_fillet_skewers"] = (Shape.Bowl, new Color(.70f, .50f, .30f), "forgefire_pie"),
            ["coral_fillet_stew"] = (Shape.Bowl, new Color(.90f, .50f, .45f), "forgefire_pie"),
            ["royal_fillet_banquet"] = (Shape.Bowl, new Color(.85f, .72f, .30f), "forgefire_pie"),
            // Level 95 mage cloth (Worldweave) and the Act 4 charm.
            ["worldweave_cloth"] = (Shape.Cloth, new Color(.55f, .30f, .78f), "starsilk_cloth"),
            ["worldweave_cloth_hood"] = (Shape.Hood, new Color(.55f, .30f, .78f), "starsilk_cloth_hood"),
            ["worldweave_cloth_robe"] = (Shape.Robe, new Color(.55f, .30f, .78f), "starsilk_cloth_robe"),
            ["worldweave_cloth_leggings"] = (Shape.Leggings, new Color(.55f, .30f, .78f), "starsilk_cloth_leggings"),
            ["worldweave_cloth_shoes"] = (Shape.Shoes, new Color(.55f, .30f, .78f), "starsilk_cloth_shoes"),
            ["sealkeepers_lantern"] = (Shape.Pendant, new Color(.95f, .78f, .30f), "sunstone_pendant"),
        };

        // A 3 by 5 pixel font for the four letters of TEMP.
        private static readonly Dictionary<char, string[]> Font = new()
        {
            ['T'] = new[] { "111", "010", "010", "010", "010" },
            ['E'] = new[] { "111", "100", "110", "100", "111" },
            ['M'] = new[] { "101", "111", "111", "101", "101" },
            ['P'] = new[] { "111", "101", "111", "100", "100" },
        };

        public static bool Wants(string itemId) => itemId != null && Wanted.ContainsKey(itemId);
        public static IEnumerable<string> Ids => Wanted.Keys;

        /// <summary>Draws the placeholder (once) and gives it to the item. Safe to run again.</summary>
        public static void Ensure(ItemDefinition item)
        {
            if (item == null || !Wanted.TryGetValue(item.Id, out var want)) return;
            string path = $"{IconFolder}/item_{item.Id}.png";
            string full = Path.GetFullPath(path);
            if (!File.Exists(full))
            {
                File.WriteAllBytes(full, Draw(want.shape, want.color).EncodeToPNG());
                // Same import settings as the neighbour: start from its .meta file with a fresh guid.
                string neighbourMeta = Path.GetFullPath($"{IconFolder}/item_{want.neighbour}.png.meta");
                if (File.Exists(neighbourMeta))
                {
                    string meta = File.ReadAllText(neighbourMeta);
                    int start = meta.IndexOf("guid: ", System.StringComparison.Ordinal) + 6;
                    int end = meta.IndexOf('\n', start);
                    File.WriteAllText(full + ".meta", meta.Substring(0, start) + System.Guid.NewGuid().ToString("N") + meta.Substring(end));
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            item.EditorSetIcon(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            EditorUtility.SetDirty(item);
        }

        private static Texture2D Draw(Shape shape, Color color)
        {
            const int size = 32;
            var pixels = new Color[size * size];
            Color outline = new(.11f, .12f, .15f), ink = Color.white;
            Color Light(Color c) => Color.Lerp(c, Color.white, .35f);
            bool Inside(int x, int y)
            {
                // The shape sits in the upper part (y 13 to 30); the word TEMP under it.
                float cx = 15.5f, cy = 21.5f, dx = x - cx, dy = y - cy;
                switch (shape)
                {
                    case Shape.Cloth: return Mathf.Abs(dx) <= 11f && Mathf.Abs(dy) <= 6f;
                    case Shape.Hood: return dy >= -8f && Mathf.Abs(dx) <= (9f - dy) * .7f && dy <= 8f;
                    case Shape.Robe: return Mathf.Abs(dx) <= 4f + (8f - dy) * .45f && dy >= -8f && dy <= 8f;
                    case Shape.Leggings: return dy >= -8f && dy <= 8f && (dy > 3f ? Mathf.Abs(dx) <= 8f : Mathf.Abs(dx - 4.5f) <= 3.5f || Mathf.Abs(dx + 4.5f) <= 3.5f);
                    case Shape.Shoes: return dy >= -4f && dy <= 6f && (dx >= -9f && dx <= 2f && dy >= -4f && dy <= 6f || dx > 2f && dx <= 11f && dy <= 0f);
                    case Shape.Pendant: return (dx * dx + (dy + 2f) * (dy + 2f) <= 7.5f * 7.5f && dx * dx + (dy + 2f) * (dy + 2f) >= 3.5f * 3.5f) || (Mathf.Abs(dx) <= 1.5f && dy >= 5f && dy <= 9f);
                    case Shape.Round: return dx * dx + dy * dy <= 8.5f * 8.5f;
                    case Shape.Bowl: return dy <= 1f && dy >= -8f && (dx * dx) / (13f * 13f) + ((dy - 1f) * (dy - 1f)) / (9f * 9f) <= 1f;
                    case Shape.Fillet: return (dx * dx) / (13f * 13f) + (dy * dy) / (6f * 6f) <= 1f && !(dx > 9 && Mathf.Abs(dy) < dx - 9);
                    default: // Seeds: a small sack with a tied neck
                        if (y >= 13 && y <= 25) return Mathf.Abs(dx) <= 4f + (25 - y) * .35f;
                        return y >= 26 && y <= 29 && Mathf.Abs(dx) <= 2.5f;
                }
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (Inside(x, y)) pixels[y * size + x] = (x + y) % 9 == 0 ? Light(color) : color;
            // TEMP in 2 by 2 pixel blocks: four letters of 6 pixels, 8 apart, along the bottom.
            const string word = "TEMP";
            for (int letter = 0; letter < word.Length; letter++)
            {
                var rows = Font[word[letter]];
                for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        if (rows[row][col] != '1') continue;
                        for (int sy = 0; sy < 2; sy++)
                            for (int sx = 0; sx < 2; sx++)
                                pixels[(2 + (4 - row) * 2 + sy) * size + 1 + letter * 8 + col * 2 + sx] = ink;
                    }
            }
            // A one pixel dark outline around the shape and the letters.
            var outlined = (Color[])pixels.Clone();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (pixels[y * size + x].a == 0 && (Solid(pixels, x - 1, y, size) || Solid(pixels, x + 1, y, size) ||
                                                        Solid(pixels, x, y - 1, size) || Solid(pixels, x, y + 1, size)))
                        outlined[y * size + x] = outline;
            pixels = outlined;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static bool Solid(Color[] pixels, int x, int y, int size) =>
            x >= 0 && y >= 0 && x < size && y < size && pixels[y * size + x].a > 0;
    }
}
