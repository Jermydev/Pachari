using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>
    /// The painted town (Assets/Pachari/TownArt, made by Pachari/Take Town Pictures), assigned by Pachari/Update Main Screen Scene: the ground in five states,
    /// the layout, and the picture and outline of every house at every level, looked up by texture name.
    /// </summary>
    [Serializable]
    public class TownArt
    {
        /// <summary>The town level each ground begins at. The town level is the levels of all houses together, 0 to 50.</summary>
        public static readonly int[] GroundFrom = { 0, 10, 20, 32, 44 };

        [Tooltip("The clearing with its roads, without houses: muddy, dry earth, gravel, a paved square, all paved.")]
        public Texture2D[] grounds = Array.Empty<Texture2D>();
        [Tooltip("town_layout.json: where each house stands at each level, and where it can be clicked.")]
        public TextAsset layout;
        [Tooltip("Every house and its outline: town_<id>_<level>.png and town_<id>_<level>_outline.png.")]
        public Texture2D[] buildings = Array.Empty<Texture2D>();

        [NonSerialized] private Dictionary<string, Texture2D> byName;

        /// <summary>What stands above the town, one line for each ground: the town comes back, and the words with it.</summary>
        public static readonly string[] Lines =
        {
            "Most of the old town is rubble, but a few people have come back.",
            "The old town has neighbors again.",
            "At night there are lights in the windows again.",
            "People come here on purpose now.",
            "Nobody calls it the old town anymore."
        };
        public const string HowTo = "Click a building to see who is there and what it needs.";
        public static string LineFor(int townLevel) => Lines[GroundFor(townLevel)] + " " + HowTo;

        /// <summary>The ground that fits a town level: 0 muddy, 1 dry earth, 2 gravel, 3 a paved square and main road, 4 all paved.</summary>
        public static int GroundFor(int townLevel)
        {
            int ground = GroundFrom.Length - 1;
            while (ground > 0 && townLevel < GroundFrom[ground]) ground--;
            return ground;
        }

        /// <summary>The picture of a ground, or null.</summary>
        public Texture2D Ground(int state) => grounds != null && state >= 0 && state < grounds.Length ? grounds[state] : null;

        /// <summary>A building texture by its file name (without .png), or null.</summary>
        public Texture2D Find(string textureName)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, Texture2D>();
                if (buildings != null)
                    foreach (var texture in buildings)
                        if (texture != null) byName[texture.name] = texture;
            }
            return textureName != null && byName.TryGetValue(textureName, out var found) ? found : null;
        }
    }
}
