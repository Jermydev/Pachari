using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// Blank grey outlines of what goes in each equipment slot, shown while the slot is empty.
    /// Drawn by Art/Icons/build_icons.py into Resources/Pachari/EquipmentSlots.
    /// </summary>
    public static class EquipmentSlotIcons
    {
        private static readonly Dictionary<EquipmentSlot, Texture2D> Cache = new();

        public static Texture2D For(EquipmentSlot slot)
        {
            if (Cache.TryGetValue(slot, out var texture) && texture != null) return texture;
            string file = ItemDefinition.IsRingSlot(slot) ? "ring" : slot.ToString().ToLowerInvariant();
            return Cache[slot] = Resources.Load<Texture2D>($"Pachari/EquipmentSlots/{file}");
        }
    }
}
