using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>
    /// The painted town (Assets/Pachari/TownArt, made by Pachari/Take Town Pictures), assigned by Pachari/Update Main Screen Scene: the ground in three states,
    /// the layout, and the picture and outline of every house at every level, looked up by texture name.
    /// </summary>
    [Serializable]
    public class TownArt
    {
        /// <summary>From so many levels of all houses together on, the roads are gravel, and then paved. All houses at level 3 are 30, at level 4 they are 40.</summary>
        public const int TidyFrom = 15, RichFrom = 35;

        [Tooltip("The clearing with its roads, without houses: muddy, tidy, paved.")]
        public Texture2D[] grounds = Array.Empty<Texture2D>();
        [Tooltip("town_layout.json: where each house stands at each level, and where it can be clicked.")]
        public TextAsset layout;
        [Tooltip("Every house and its outline: town_<id>_<level>.png and town_<id>_<level>_outline.png.")]
        public Texture2D[] buildings = Array.Empty<Texture2D>();

        [NonSerialized] private Dictionary<string, Texture2D> byName;

        /// <summary>The ground that fits a town with so many levels: 0 muddy, 1 tidy, 2 paved.</summary>
        public static int GroundFor(int totalLevels) => totalLevels >= RichFrom ? 2 : totalLevels >= TidyFrom ? 1 : 0;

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
