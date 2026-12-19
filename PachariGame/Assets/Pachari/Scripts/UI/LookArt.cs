using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// TEMP pictures for the outfits, drawn here in code at 32 by 32 as flat shapes with the word TEMP on them, and where each
    /// one sits on a seated character. Nothing is copied from painted art. Replace them with real art, then draw from the real
    /// texture. Dyes need no picture: the figure is tinted while the game runs and its art file stays as it is.
    /// </summary>
    public static class LookArt
    {
        private const int Size = 32;
        private static readonly Dictionary<string, Texture2D> Cache = new();
        private static readonly string[][] Temp = // T E M P, 3 by 5 pixels each
        {
            new[] { "111", "010", "010", "010", "010" }, new[] { "111", "100", "110", "100", "111" },
            new[] { "101", "111", "111", "101", "101" }, new[] { "111", "101", "111", "100", "100" },
        };

        /// <summary>Where an outfit sits, in shares of the figure's square picture, and whether it is drawn behind the figure.</summary>
        public static (Rect area, bool behind) PlaceOf(string outfitId) => outfitId switch
        {
            "wool_scarf" => (new Rect(.35f, .14f, .34f, .34f), false),
            "travel_cape" => (new Rect(.06f, .2f, .72f, .78f), true),
            "moth_wings" => (new Rect(0f, .02f, 1f, .8f), true),
            "star_halo" => (new Rect(.33f, -.13f, .4f, .34f), true),
            "stag_antlers" => (new Rect(.31f, -.18f, .42f, .32f), false),
            "flower_crown" => (new Rect(.37f, -.08f, .3f, .28f), false),
            _ => (new Rect(.33f, -.1f, .38f, .32f), false), // hats
        };

        /// <summary>The tint of a figure with this dye on (white without one).</summary>
        public static Color Tint(LookItem dye) =>
            dye == null ? Color.white : new Color(dye.Colour.r / 255f, dye.Colour.g / 255f, dye.Colour.b / 255f);

        public static Texture2D Outfit(string id)
        {
            if (Cache.TryGetValue(id, out var texture) && texture != null) return texture;
            return Cache[id] = Draw(id);
        }

        private static Texture2D Draw(string id)
        {
            var p = new Color[Size * Size];
            void Dot(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < Size && y < Size) p[y * Size + x] = c; }
            void Fill(Func<float, float, bool> inside, Color c)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        if (inside(x + .5f, y + .5f)) p[y * Size + x] = c;
            }
            void Disc(float cx, float cy, float rx, float ry, Color c) =>
                Fill((x, y) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1, c);
            void Box(float x0, float y0, float x1, float y1, Color c) => Fill((x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1, c);
            // A triangle standing on its base, or hanging down when the tip is below it.
            void Peak(float x0, float x1, float baseY, float tipX, float tipY, Color c) => Fill((x, y) =>
            {
                float t = (y - baseY) / (tipY - baseY);
                return t >= 0 && t <= 1 && x >= Mathf.Lerp(x0, tipX, t) && x <= Mathf.Lerp(x1, tipX, t);
            }, c);
            void Word(int left, int bottom, Color c)
            {
                for (int letter = 0; letter < 4; letter++)
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            if (Temp[letter][row][col] == '1') Dot(left + letter * 4 + col, bottom + 4 - row, c);
            }
            Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);
            Color dark = Rgb(36, 30, 34), light = Rgb(255, 250, 236), gold = Rgb(250, 200, 60), red = Rgb(196, 50, 52), brown = Rgb(122, 80, 46);

            int wordY = 11;
            Color word = light;
            switch (id)
            {
                case "straw_hat":
                    Disc(16, 9, 15, 4.5f, Rgb(226, 190, 96)); Disc(16, 14, 9, 8, Rgb(240, 208, 118));
                    word = dark; break;
                case "flower_crown":
                    Disc(16, 12, 14, 5, Rgb(60, 120, 56));
                    foreach (int x in new[] { 3, 10, 22, 29 }) { Disc(x, 18, 3, 3, Rgb(240, 130, 170)); Dot(x, 18, gold); }
                    Disc(16, 20, 3.2f, 3.2f, light); Dot(16, 20, gold);
                    wordY = 9; break;
                case "wool_scarf":
                    Disc(16, 18, 14, 6, Rgb(58, 128, 176)); Box(20, 2, 27, 18, Rgb(58, 128, 176)); Box(20, 2, 27, 4, light);
                    wordY = 16; break;
                case "feather_cap":
                    Disc(15, 11, 13, 6, Rgb(54, 106, 60)); Peak(4, 22, 12, 10, 24, Rgb(76, 140, 82)); Peak(21, 26, 14, 30, 31, red);
                    wordY = 8; break;
                case "red_bandana":
                    Disc(16, 13, 13, 8, red); Peak(0, 7, 10, 1, 2, red);
                    break;
                case "cook_hat":
                    Box(7, 5, 25, 16, light); Disc(9, 21, 7, 6, light); Disc(16, 23, 8, 7, light); Disc(23, 21, 7, 6, light);
                    wordY = 8; word = dark; break;
                case "stag_antlers":
                    foreach (int side in new[] { -1, 1 })
                    {
                        for (int i = 0; i < 22; i++) Disc(16 + side * (4 + i * .42f), 8 + i, 1.6f, 1.6f, brown);
                        for (int i = 0; i < 8; i++) Disc(16 + side * (8 + i * .9f), 15 + i * .5f, 1.2f, 1.2f, brown);
                        for (int i = 0; i < 8; i++) Disc(16 + side * (9 - i * .7f), 20 + i * .9f, 1.2f, 1.2f, brown);
                    }
                    Box(7, 3, 25, 10, brown);
                    wordY = 4; break;
                case "horned_helm":
                    Disc(16, 11, 11, 11, Rgb(140, 148, 160)); Box(4, 5, 28, 8, Rgb(96, 102, 116));
                    Peak(1, 8, 12, 1, 29, light); Peak(24, 31, 12, 31, 29, light);
                    wordY = 11; word = dark; break;
                case "travel_cape":
                    Peak(0, 32, 0, 16, 60, Rgb(120, 44, 60)); Disc(16, 29, 8, 3, Rgb(150, 60, 74));
                    wordY = 3; break;
                case "moth_wings":
                    Disc(7, 20, 7, 11, Rgb(206, 178, 130)); Disc(25, 20, 7, 11, Rgb(206, 178, 130));
                    Disc(8, 7, 5, 6, Rgb(168, 138, 96)); Disc(24, 7, 5, 6, Rgb(168, 138, 96));
                    Disc(6, 23, 3, 3, dark); Disc(26, 23, 3, 3, dark); Box(8, 12, 24, 18, Rgb(140, 110, 74));
                    wordY = 13; break;
                case "golden_crown":
                    Box(4, 5, 28, 15, gold);
                    foreach (int x in new[] { 4, 13, 22 }) { Peak(x, x + 6, 15, x + 3, 26, gold); Disc(x + 3, 25, 2, 2, red); }
                    wordY = 8; word = dark; break;
                case "star_halo":
                    Disc(16, 14, 15, 12, gold); Disc(16, 12, 11, 7, Color.clear); Box(8, 19, 24, 26, gold);
                    foreach (var (x, y) in new[] { (16, 27), (3, 20), (29, 20) }) { Disc(x, y, 3, 1.2f, light); Disc(x, y, 1.2f, 3, light); }
                    wordY = 20; word = dark; break;
                default:
                    Box(6, 6, 26, 26, Rgb(200, 60, 200));
                    break;
            }
            Word(9, wordY, word);

            var outlined = (Color[])p.Clone();
            bool Solid(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && p[y * Size + x].a > 0;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (!Solid(x, y) && (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1))) outlined[y * Size + x] = dark;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                { name = $"TEMP {id}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels(outlined);
            texture.Apply();
            return texture;
        }
    }
}
