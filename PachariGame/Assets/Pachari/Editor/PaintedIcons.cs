using System.IO;
using Pachari.Items;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Gives a new item its painted icon when the picture file Art/Icons/item_&lt;id&gt;.png already exists. The generators call this
    /// so that running them again keeps the painted pictures; it draws nothing itself.
    /// </summary>
    public static class PaintedIcons
    {
        private const string IconFolder = "Assets/Pachari/Art/Icons";

        /// <summary>True when the item has a picture file now (and it was set on the item).</summary>
        public static bool Assign(ItemDefinition item)
        {
            if (item == null) return false;
            string path = $"{IconFolder}/item_{item.Id}.png";
            if (!File.Exists(Path.GetFullPath(path))) return false;
            item.EditorSetIcon(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            EditorUtility.SetDirty(item);
            return true;
        }
    }
}
