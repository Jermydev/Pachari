using System;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>
    /// Where the town's buildings sit in the backdrop, exported by Art/Town/build_town.py as
    /// town_layout.json. Rects are in backdrop texels with the origin at the top left. Each
    /// building has one entry per level (0-5): the sprite town_&lt;id&gt;_&lt;level&gt;.png covers its
    /// rect, and the mask marks which of those texels are the building itself (the rest of the
    /// sprite is its shadow on the ground), so only the building takes clicks.
    /// </summary>
    [Serializable]
    public class TownLayout
    {
        [Serializable]
        public class Level
        {
            public int level;
            /// <summary>x, y, width, height in backdrop texels (top-left origin).</summary>
            public int[] rect;
            /// <summary>Runs of the building's own texels: row, start, length, row, start, length...
            /// relative to the rect's top left, rows counted down.</summary>
            public int[] mask;

            public int X => rect != null && rect.Length >= 4 ? rect[0] : 0;
            public int Y => rect != null && rect.Length >= 4 ? rect[1] : 0;
            public int Width => rect != null && rect.Length >= 4 ? rect[2] : 0;
            public int Height => rect != null && rect.Length >= 4 ? rect[3] : 0;

            /// <summary>The mask unpacked: one bool per texel of the rect, row by row from the top.</summary>
            public bool[] DecodeMask()
            {
                int w = Width, h = Height;
                var bits = new bool[Mathf.Max(0, w * h)];
                if (mask == null) return bits;
                for (int i = 0; i + 2 < mask.Length; i += 3)
                {
                    int row = mask[i], start = mask[i + 1], length = mask[i + 2];
                    if (row < 0 || row >= h) continue;
                    int from = Mathf.Max(0, start), to = Mathf.Min(w, start + length);
                    for (int x = from; x < to; x++) bits[row * w + x] = true;
                }
                return bits;
            }
        }

        [Serializable]
        public class Building
        {
            public string id;
            public string name;
            public string kind;
            /// <summary>The level the art shows a new profile at.</summary>
            public int start;
            /// <summary>Draw order: lower first (farther away), higher on top.</summary>
            public int order;
            public Level[] levels;

            /// <summary>This building's entry for a level, or null.</summary>
            public Level Get(int level)
            {
                if (levels == null) return null;
                foreach (var entry in levels)
                    if (entry != null && entry.level == level) return entry;
                return null;
            }
        }

        /// <summary>Backdrop size in texels.</summary>
        public int[] image;
        public Building[] buildings;

        public int Width => image != null && image.Length > 1 ? image[0] : 480;
        public int Height => image != null && image.Length > 1 ? image[1] : 270;

        /// <summary>True when the buildings come as separate level sprites (the layered town art).</summary>
        public bool HasLevels
        {
            get
            {
                if (buildings == null || buildings.Length == 0) return false;
                foreach (var building in buildings)
                    if (building?.levels == null || building.levels.Length == 0) return false;
                return true;
            }
        }

        public Building Find(string id)
        {
            if (buildings == null || id == null) return null;
            foreach (var building in buildings)
                if (building != null && building.id == id) return building;
            return null;
        }

        public static TownLayout Parse(string json)
        {
            var layout = JsonUtility.FromJson<TownLayout>(json);
            if (layout == null) throw new FormatException("town_layout.json could not be read");
            return layout;
        }

        /// <summary>Sprite and outline texture names for a building at a level, as the art script writes them.</summary>
        public static string SpriteName(string id, int level) => $"town_{id}_{level}";
        public static string OutlineName(string id, int level) => $"town_{id}_{level}_outline";
    }
}
