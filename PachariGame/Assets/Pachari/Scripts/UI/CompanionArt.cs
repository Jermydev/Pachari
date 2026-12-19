using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// TEMP pictures for the companions, drawn here in code at 32 by 32: a flat little animal in the pet's colour with the
    /// word TEMP under it. Not copied from any painted art. Replace them with real art, then draw from the real texture.
    /// </summary>
    public static class CompanionArt
    {
        private const int Size = 32;
        private static readonly Dictionary<string, Texture2D> Cache = new();

        // A 3 by 5 pixel font for the four letters of TEMP.
        private static readonly Dictionary<char, string[]> Font = new()
        {
            ['T'] = new[] { "111", "010", "010", "010", "010" },
            ['E'] = new[] { "111", "100", "110", "100", "111" },
            ['M'] = new[] { "101", "111", "111", "101", "101" },
            ['P'] = new[] { "111", "101", "111", "100", "100" },
        };

        /// <summary>The picture of a companion; a plain dark silhouette while it is not found yet.</summary>
        public static Texture2D Icon(Companion pet, bool silhouette)
        {
            string key = pet.Id + (silhouette ? "!" : "");
            if (Cache.TryGetValue(key, out var texture) && texture != null) return texture;
            return Cache[key] = Draw(pet, silhouette);
        }

        private static bool Disc(float x, float y, float cx, float cy, float rx, float ry) =>
            (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1f;

        private static bool InShape(int shape, float x, float y)
        {
            bool body, head, extra;
            switch (shape)
            {
                case 3: // long and low: an otter or a newt
                    body = Disc(x, y, 14, 12, 12, 5); head = Disc(x, y, 6, 16, 5, 4);
                    extra = Disc(x, y, 5, 20, 1.5f, 2) || Disc(x, y, 9, 20, 1.5f, 2) || (x > 24 && x < 31 && y > 10 && y < 14 + (x - 24) * .3f);
                    break;
                case 2: // a bird: round body, a beak and a wing
                    body = Disc(x, y, 15, 13, 8, 8); head = Disc(x, y, 18, 22, 5, 5);
                    extra = (x > 22 && x < 28 && Mathf.Abs(y - 22) < (28 - x) * .6f) || Disc(x, y, 9, 12, 3, 5);
                    break;
                case 1: // pointed ears: a fox, a cat, a wolf
                    body = Disc(x, y, 16, 12, 9, 6); head = Disc(x, y, 16, 21, 6, 5);
                    extra = (y > 24 && y < 31 && Mathf.Abs(x - 11.5f) < (31 - y) * .4f) || (y > 24 && y < 31 && Mathf.Abs(x - 20.5f) < (31 - y) * .4f) || (x > 24 && x < 30 && Mathf.Abs(y - 14) < 2);
                    break;
                case 4: // spiky back: a hedgehog, a beaver, a spider
                    body = Disc(x, y, 16, 13, 10, 7); head = Disc(x, y, 6, 14, 4, 4);
                    extra = (y > 18 && y < 23 && x > 9 && x < 25 && ((int)x) % 3 == 0);
                    break;
                default: // round ears: a mole, a mouse, a frog
                    body = Disc(x, y, 16, 12, 9, 7); head = Disc(x, y, 16, 21, 6, 5);
                    extra = Disc(x, y, 11, 26, 2.2f, 2.2f) || Disc(x, y, 21, 26, 2.2f, 2.2f);
                    break;
            }
            return body || head || extra;
        }

        private static Texture2D Draw(Companion pet, bool silhouette)
        {
            var colour = new Color32(pet.Colour.r, pet.Colour.g, pet.Colour.b, 255);
            Color body = silhouette ? new Color(.12f, .13f, .16f) : colour;
            Color belly = silhouette ? body : Color.Lerp(colour, Color.white, .3f);
            Color outline = silhouette ? new Color(.05f, .05f, .07f) : new Color(.11f, .12f, .15f);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (InShape(pet.Shape, x + .5f, y + .5f)) pixels[y * Size + x] = (x + y) % 7 == 0 ? belly : body;
            if (!silhouette)
            {
                // An eye on each side of the head (or one, for a head seen from the side), and TEMP along the bottom.
                int ey = pet.Shape == 3 || pet.Shape == 4 ? 15 : pet.Shape == 2 ? 23 : 22;
                int[] eyeX = pet.Shape == 3 || pet.Shape == 4 || pet.Shape == 2 ? new[] { pet.Shape == 2 ? 19 : pet.Shape == 3 ? 5 : 5 } : new[] { 14, 18 };
                foreach (int ex in eyeX) pixels[ey * Size + ex] = outline;
                const string word = "TEMP";
                for (int letter = 0; letter < word.Length; letter++)
                {
                    var rows = Font[word[letter]];
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            if (rows[row][col] == '1') pixels[(1 + (4 - row)) * Size + 8 + letter * 4 + col] = Color.white;
                }
            }
            var outlined = (Color[])pixels.Clone();
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (pixels[y * Size + x].a == 0 && (Solid(pixels, x - 1, y) || Solid(pixels, x + 1, y) || Solid(pixels, x, y - 1) || Solid(pixels, x, y + 1)))
                        outlined[y * Size + x] = outline;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels(outlined);
            texture.Apply();
            return texture;
        }

        private static bool Solid(Color[] pixels, int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && pixels[y * Size + x].a > 0;
    }
}
