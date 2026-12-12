using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A tiny 5x7 bitmap font drawn into point-filtered textures, for the retro title screen.
    /// Capitals, digits and common punctuation; lower case is drawn as capitals. Each glyph gets
    /// a hard dark outline, a one-texel drop shadow and a banded top-to-bottom colour ramp.
    /// </summary>
    public static class PixelText
    {
        public const int GlyphHeight = 7;
        /// <summary>Texels around the glyphs: outline on every side, plus the shadow below-right.</summary>
        public const int Pad = 1;

        public readonly struct Palette
        {
            public readonly Color32 Top, Middle, Bottom, Outline, Shadow;

            public Palette(Color32 top, Color32 middle, Color32 bottom, Color32 outline, Color32 shadow)
            {
                Top = top;
                Middle = middle;
                Bottom = bottom;
                Outline = outline;
                Shadow = shadow;
            }
        }

        public static readonly Palette Gold = new(
            new Color32(255, 236, 160, 255), new Color32(240, 190, 90, 255), new Color32(196, 112, 42, 255),
            new Color32(28, 14, 8, 255), new Color32(10, 6, 4, 200));

        public static readonly Palette Ember = new(
            new Color32(255, 247, 140, 255), new Color32(255, 214, 72, 255), new Color32(236, 150, 40, 255),
            new Color32(34, 16, 6, 255), new Color32(10, 6, 4, 190));

        public static readonly Palette Ash = new(
            new Color32(168, 172, 150, 255), new Color32(140, 146, 128, 255), new Color32(112, 118, 104, 255),
            new Color32(14, 16, 14, 255), new Color32(6, 8, 8, 160));

        private static readonly Dictionary<char, string[]> Glyphs = new()
        {
            ['A'] = new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
            ['B'] = new[] { "#### ", "#   #", "#   #", "#### ", "#   #", "#   #", "#### " },
            ['C'] = new[] { " ### ", "#   #", "#    ", "#    ", "#    ", "#   #", " ### " },
            ['D'] = new[] { "#### ", "#   #", "#   #", "#   #", "#   #", "#   #", "#### " },
            ['E'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" },
            ['F'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " },
            ['G'] = new[] { " ### ", "#   #", "#    ", "# ###", "#   #", "#   #", " ####" },
            ['H'] = new[] { "#   #", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
            ['I'] = new[] { "###", " # ", " # ", " # ", " # ", " # ", "###" },
            ['J'] = new[] { "  ###", "   # ", "   # ", "   # ", "   # ", "#  # ", " ##  " },
            ['K'] = new[] { "#   #", "#  # ", "# #  ", "##   ", "# #  ", "#  # ", "#   #" },
            ['L'] = new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "#    ", "#####" },
            ['M'] = new[] { "#   #", "## ##", "# # #", "# # #", "#   #", "#   #", "#   #" },
            ['N'] = new[] { "#   #", "##  #", "# # #", "#  ##", "#   #", "#   #", "#   #" },
            ['O'] = new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
            ['P'] = new[] { "#### ", "#   #", "#   #", "#### ", "#    ", "#    ", "#    " },
            ['Q'] = new[] { " ### ", "#   #", "#   #", "#   #", "# # #", "#  # ", " ## #" },
            ['R'] = new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" },
            ['S'] = new[] { " ####", "#    ", "#    ", " ### ", "    #", "    #", "#### " },
            ['T'] = new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " },
            ['U'] = new[] { "#   #", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
            ['V'] = new[] { "#   #", "#   #", "#   #", "#   #", "#   #", " # # ", "  #  " },
            ['W'] = new[] { "#   #", "#   #", "#   #", "# # #", "# # #", "# # #", " # # " },
            ['X'] = new[] { "#   #", "#   #", " # # ", "  #  ", " # # ", "#   #", "#   #" },
            ['Y'] = new[] { "#   #", "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  " },
            ['Z'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", "#    ", "#####" },
            ['0'] = new[] { " ### ", "#   #", "#  ##", "# # #", "##  #", "#   #", " ### " },
            ['1'] = new[] { " # ", "## ", " # ", " # ", " # ", " # ", "###" },
            ['2'] = new[] { " ### ", "#   #", "    #", "   # ", "  #  ", " #   ", "#####" },
            ['3'] = new[] { "#####", "   # ", "  #  ", "   # ", "    #", "#   #", " ### " },
            ['4'] = new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " },
            ['5'] = new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " },
            ['6'] = new[] { "  ## ", " #   ", "#    ", "#### ", "#   #", "#   #", " ### " },
            ['7'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " },
            ['8'] = new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " },
            ['9'] = new[] { " ### ", "#   #", "#   #", " ####", "    #", "   # ", " ##  " },
            [' '] = new[] { "   ", "   ", "   ", "   ", "   ", "   ", "   " },
            ['.'] = new[] { "  ", "  ", "  ", "  ", "  ", "##", "##" },
            [','] = new[] { "  ", "  ", "  ", "  ", "  ", " #", "# " },
            ['!'] = new[] { "##", "##", "##", "##", "##", "  ", "##" },
            ['?'] = new[] { " ### ", "#   #", "    #", "   # ", "  #  ", "     ", "  #  " },
            ['\''] = new[] { "#", "#", " ", " ", " ", " ", " " },
            ['"'] = new[] { "# #", "# #", "   ", "   ", "   ", "   ", "   " },
            ['-'] = new[] { "    ", "    ", "    ", "####", "    ", "    ", "    " },
            [':'] = new[] { "  ", "##", "##", "  ", "##", "##", "  " },
            ['·'] = new[] { "  ", "  ", "  ", "##", "##", "  ", "  " },
            ['('] = new[] { " #", "# ", "# ", "# ", "# ", "# ", " #" },
            [')'] = new[] { "# ", " #", " #", " #", " #", " #", "# " },
            ['/'] = new[] { "    #", "   # ", "   # ", "  #  ", " #   ", " #   ", "#    " },
            ['&'] = new[] { " ##  ", "#  # ", "# #  ", " #   ", "# # #", "#  # ", " ## #" },
            ['+'] = new[] { "     ", "  #  ", "  #  ", "#####", "  #  ", "  #  ", "     " },
            ['%'] = new[] { "##  #", "## # ", "   # ", "  #  ", " #   ", " # ##", "#  ##" },
        };

        private static string[] GlyphFor(char c)
        {
            c = char.ToUpperInvariant(c);
            if (c == '’' || c == '‘') c = '\'';
            if (c == '“' || c == '”') c = '"';
            if (c == '…') c = '.';
            return Glyphs.TryGetValue(c, out var glyph) ? glyph : Glyphs['?'];
        }

        /// <summary>Width in texels of the text's glyphs, without the outline and shadow padding.</summary>
        public static int MeasureInk(string text)
        {
            int width = 0;
            foreach (char c in text) width += GlyphFor(c)[0].Length + 1;
            return Mathf.Max(0, width - 1);
        }

        /// <summary>Draws the text into a new point-filtered texture (the caller destroys it).</summary>
        public static Texture2D Render(string text, Palette palette)
        {
            text ??= "";
            int inkWidth = Mathf.Max(1, MeasureInk(text));
            int width = inkWidth + Pad * 2 + 1, height = GlyphHeight + Pad * 2 + 1;
            var ink = new bool[width, height];
            int x0 = Pad;
            foreach (char c in text)
            {
                var glyph = GlyphFor(c);
                for (int row = 0; row < GlyphHeight; row++)
                    for (int col = 0; col < glyph[row].Length; col++)
                        if (glyph[row][col] == '#') ink[x0 + col, Pad + row] = true;
                x0 += glyph[0].Length + 1;
            }

            var pixels = new Color32[width * height];
            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            // Texture rows run bottom to top; the glyph grid runs top to bottom.
            void Put(int x, int y, Color32 color) => pixels[(height - 1 - y) * width + x] = color;
            bool Ink(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && ink[x, y];

            // Shadow: the outlined shape, one texel down and right.
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (!Ink(x, y) && Near(x - 1, y - 1)) Put(x, y, palette.Shadow);
            // Outline: every empty texel touching ink.
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (!Ink(x, y) && Near(x, y)) Put(x, y, palette.Outline);
            // Fill: three hard bands, light on top.
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!Ink(x, y)) continue;
                    int row = y - Pad;
                    Put(x, y, row <= 1 ? palette.Top : row <= 4 ? palette.Middle : palette.Bottom);
                }

            bool Near(int x, int y)
            {
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (Ink(x + dx, y + dy)) return true;
                return false;
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "PixelText",
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

    /// <summary>A line of <see cref="PixelText"/> shown at a whole-number scale.</summary>
    public sealed class PixelLabel : VisualElement
    {
        private Texture2D texture;
        private int scale = 1;

        public int TexelWidth => texture != null ? texture.width : 0;
        public int TexelHeight => texture != null ? texture.height : 0;

        public PixelLabel()
        {
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0;
            StretchBackground(this);
        }

        /// <summary>Stretches an element's background image to fill it (the old StretchToFill scale mode).</summary>
        public static void StretchBackground(VisualElement element)
        {
            element.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            element.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        public void SetText(string text, PixelText.Palette palette)
        {
            if (texture != null) Object.Destroy(texture);
            texture = PixelText.Render(text, palette);
            style.backgroundImage = new StyleBackground(texture);
            ApplySize();
        }

        public int Scale
        {
            get => scale;
            set
            {
                scale = Mathf.Max(1, value);
                ApplySize();
            }
        }

        private void ApplySize()
        {
            if (texture == null) return;
            style.width = texture.width * scale;
            style.height = texture.height * scale;
        }

        public void Release()
        {
            if (texture != null) Object.Destroy(texture);
            texture = null;
        }
    }
}
