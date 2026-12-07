using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Town
{
    /// <summary>
    /// The rendered town art (Art/Town/build_town.py), assigned by Pachari/Update Main Screen
    /// Scene: the backdrop without buildings, the layout, and every building sprite and outline
    /// (Assets/Pachari/Art/Town/Buildings), looked up by texture name.
    /// </summary>
    [Serializable]
    public class TownArt
    {
        [Tooltip("The town and its forest, without the buildings.")]
        public Texture2D backdrop;
        [Tooltip("town_layout.json: where each building's level sprites go, and their click masks.")]
        public TextAsset layout;
        [Tooltip("Every building sprite and outline: town_<id>_<level>.png and town_<id>_<level>_outline.png.")]
        public Texture2D[] buildings = Array.Empty<Texture2D>();

        [NonSerialized] private Dictionary<string, Texture2D> byName;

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
