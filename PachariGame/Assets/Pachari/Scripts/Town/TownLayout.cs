using System;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>
    /// Where the houses of the town stand on the ground picture, written as town_layout.json by Pachari/Take Town Pictures (TownPictures). Everything is in
    /// pixels of the ground, from the top left. Each house has one entry per level (0-5): the picture town_&lt;id&gt;_&lt;level&gt;.png covers its rect (it may have
    /// more pixels than that, so that it stays sharp), and the mask marks where the house itself is (the rest is its shadow on the ground), so only the house takes clicks.
    /// </summary>
    [Serializable]
    public class TownLayout
    {
        [Serializable]
        public class Level
        {
            public int level;
            /// <summary>x, y, width, height.</summary>
            public int[] rect;
            /// <summary>Runs of the house itself, in cells of the layout: row, start, length, row, start, length... from the rect's top left, rows counted down.</summary>
            public int[] mask;

            public int X => rect != null && rect.Length >= 4 ? rect[0] : 0;
            public int Y => rect != null && rect.Length >= 4 ? rect[1] : 0;
            public int Width => rect != null && rect.Length >= 4 ? rect[2] : 0;
            public int Height => rect != null && rect.Length >= 4 ? rect[3] : 0;

            /// <summary>The mask unpacked: one bool per cell of the rect, row by row from the top.</summary>
            /// <param name="cell">How many pixels wide and high a cell is (<see cref="Cell"/>).</param>
            public bool[] DecodeMask(int cell = 1)
            {
                int w = Width / cell, h = Height / cell;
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

            /// <summary>The box around the house itself, without its shadow, on the ground.</summary>
            public RectInt Body(int cell = 1)
            {
                if (mask == null || mask.Length < 3) return new RectInt(X, Y, Width, Height);
                int left = int.MaxValue, right = 0, top = mask[0], bottom = mask[^3] + 1;
                for (int i = 0; i + 2 < mask.Length; i += 3)
                {
                    left = Mathf.Min(left, mask[i + 1]);
                    right = Mathf.Max(right, mask[i + 1] + mask[i + 2]);
                }
                return new RectInt(X + left * cell, Y + top * cell, (right - left) * cell, (bottom - top) * cell);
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
            /// <summary>Where the path to its door ends: x, y.</summary>
            public int[] door;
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

        /// <summary>One state of the ground, from muddy to paved.</summary>
        [Serializable]
        public class Ground
        {
            public string name;
            /// <summary>How bright the picture is on average, 0 to 255.</summary>
            public float brightness;
            /// <summary>The burning lanterns in it: x, y, x, y ...</summary>
            public int[] lamps = Array.Empty<int>();
        }

        /// <summary>Size of the ground in pixels.</summary>
        public int[] image;
        public Ground[] grounds;
        /// <summary>How many pixels of the ground a cell of the masks is wide and high.</summary>
        public int cell = 1;
        public Building[] buildings;

        public int Width => image != null && image.Length > 1 ? image[0] : 480;
        public int Height => image != null && image.Length > 1 ? image[1] : 270;
        public int Cell => Mathf.Max(1, cell);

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

        /// <summary>Picture and outline names of a building at a level.</summary>
        public static string SpriteName(string id, int level) => $"town_{id}_{level}";
        public static string OutlineName(string id, int level) => $"town_{id}_{level}_outline";
    }
}
