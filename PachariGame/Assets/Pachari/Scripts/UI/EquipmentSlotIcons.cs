using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// Pixel art markers for empty equipment slots.
    /// </summary>
    public static class EquipmentSlotIcons
    {
        private static readonly Dictionary<string, Texture2D> Cache = new();

        public static Texture2D For(EquipmentSlot slot, bool combat = false)
        {
            string file = ItemDefinition.IsRingSlot(slot) ? "ring" : slot.ToString().ToLowerInvariant();
            if (combat && slot == EquipmentSlot.Tool) file = "weapon";
            if (Cache.TryGetValue(file, out var texture) && texture != null) return texture;
            return Cache[file] = Resources.Load<Texture2D>($"Pachari/EquipmentSlots/{file}");
        }
    }
}
